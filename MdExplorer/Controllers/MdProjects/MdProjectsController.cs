using Ad.Tools.Dal.Extensions;
using MdExplorer.Abstractions.DB;
using MdExplorer.Abstractions.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Ad.Tools.Dal;
using MdExplorer.Service.Utilities;
using MdExplorer.Abstractions.Entities.UserDB;
using MdExplorer;
using MdExplorer.Service;
using MdExplorer.Service.Controllers;
using MdExplorer.Service.Controllers.MdProjects;
using MdExplorer.Utilities;
using MdExplorer.Service.Controllers.MdProjects.dto;
using MdExplorer.Services;
using MdExplorer.Services.DatabaseManager;
using MdExplorer.Services.FileSystemWatcherManager;
using MdExplorer.Services.Git;
using MdExplorer.Services.Git.Interfaces;
using MdExplorer.Service.Models;
using MdExplorer.Service.Services;
using MdExplorer.Abstractions.Services;
using MdExplorer.Abstractions.Models.AI;
using MdExplorer.Features.Services.AI;

namespace MdExplorer.Service.Controllers.MdProjects
{
    [ApiController]
    [Route("api/MdProjects/{action}")]
    public class MdProjectsController : ControllerBase
    {
        private readonly IUserSettingsDB _userSettingsDB;
        private readonly IServiceProvider _services;
        private readonly ProcessUtil _processUtil;
        private readonly IDatabaseManager _databaseManager;
        private readonly IFileSystemWatcherManager _fileSystemWatcherManager;
        private readonly FoldersIgnoreService _foldersIgnoreService;
        private readonly IProjectMetadataService _projectMetadataService;
        private readonly IGitAuthorsService _gitAuthorsService;
        private readonly MdExplorer.Services.Federation.IProjectRelaySettingsService _relaySettings;
        private readonly IEnumerable<IAiProvider> _aiProviders;

        public MdProjectsController(IUserSettingsDB userSettingsDB,
                IServiceProvider services,
                ProcessUtil processUtil,
                IDatabaseManager databaseManager,
                IFileSystemWatcherManager fileSystemWatcherManager,
                FoldersIgnoreService foldersIgnoreService,
                IProjectMetadataService projectMetadataService,
                IGitAuthorsService gitAuthorsService,
                MdExplorer.Services.Federation.IProjectRelaySettingsService relaySettings,
                IEnumerable<IAiProvider> aiProviders)
        {
            _relaySettings = relaySettings;
            _userSettingsDB = userSettingsDB;
            _services = services;
            _processUtil = processUtil;
            _databaseManager = databaseManager;
            _fileSystemWatcherManager = fileSystemWatcherManager;
            _foldersIgnoreService = foldersIgnoreService;
            _projectMetadataService = projectMetadataService;
            _gitAuthorsService = gitAuthorsService;
            _aiProviders = aiProviders;
        }

        [HttpGet]
        public IActionResult GetProjects()
        {

            // check if folder exists in project table

            var projectDal = _userSettingsDB.GetDal<Project>();
            var list = projectDal.GetList().OrderByDescending(_ => _.LastUpdate).ToList();
            var listToReturn = list.Select(ProjectWithoutBookmarks.From).ToList();

            // Enrich each project with its shared description from .development.yml.
            // Participants are intentionally NOT eager-loaded here: BuildMergedParticipants
            // enumerates git commits (LibGit2Sharp) which can be slow for large repos and
            // would block the initial projects grid render. The client fetches participants
            // per-card in parallel so a single slow repo does not block the others.
            foreach (var dto in listToReturn)
            {
                dto.Description = _projectMetadataService.GetDescription(dto.Path);
                // Custom icon metadata: cheap to read (yaml + file existence check),
                // safe to keep eager — unlike participants which walk the git log.
                var icon = _projectMetadataService.GetIcon(dto.Path);
                dto.HasCustomIcon = icon != null;
                dto.IconUpdatedAt = icon?.UpdatedAt;
            }

            return Ok(listToReturn);
        }

        /// <summary>
        /// Merges participants stored in .development.yml with the fresh list of
        /// git authors. Saved overrides (ChatEmail, DisplayName) are preserved;
        /// new git authors are surfaced as non-manual entries defaulting ChatEmail
        /// to GitEmail. Ordering follows commit count desc, with manual entries last.
        /// </summary>
        private IList<ProjectParticipant> BuildMergedParticipants(string projectPath)
        {
            var saved = _projectMetadataService.GetParticipants(projectPath) ?? new List<ProjectParticipant>();
            var savedByKey = saved
                .Where(p => !string.IsNullOrWhiteSpace(p?.GitEmail))
                .GroupBy(p => p.GitEmail.Trim().ToLowerInvariant())
                .ToDictionary(g => g.Key, g => g.Last());

            var authors = _gitAuthorsService.GetAuthors(projectPath) ?? new List<GitAuthorInfo>();
            var merged = new List<(ProjectParticipant p, int commitCount, bool manual)>();
            var usedKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var author in authors)
            {
                var key = author.Email;
                usedKeys.Add(key);
                if (savedByKey.TryGetValue(key, out var storedP))
                {
                    // Refresh GitName from the latest commit but preserve overrides.
                    storedP.GitName = author.Name ?? storedP.GitName;
                    storedP.Manual = false;
                    if (string.IsNullOrWhiteSpace(storedP.ChatEmail))
                    {
                        storedP.ChatEmail = storedP.GitEmail;
                    }
                    merged.Add((storedP, author.CommitCount, false));
                }
                else
                {
                    merged.Add((new ProjectParticipant
                    {
                        GitEmail = key,
                        GitName = author.Name,
                        DisplayName = author.Name,
                        ChatEmail = key,
                        Manual = false
                    }, author.CommitCount, false));
                }
            }

            // Manual-only participants (no matching git author) go after git authors,
            // preserving their saved order.
            foreach (var stored in saved)
            {
                if (string.IsNullOrWhiteSpace(stored?.GitEmail)) continue;
                var key = stored.GitEmail.Trim().ToLowerInvariant();
                if (usedKeys.Contains(key)) continue;
                stored.Manual = true;
                merged.Add((stored, 0, true));
            }

            return merged
                .OrderBy(t => t.manual ? 1 : 0)
                .ThenByDescending(t => t.commitCount)
                .Select(t => t.p)
                .ToList();
        }

        [HttpGet]
        public IActionResult GetParticipants([FromQuery] string path)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                return BadRequest(new { message = "path is required" });
            }
            return Ok(BuildMergedParticipants(path));
        }

        [HttpPut]
        public IActionResult Participants([FromQuery] string path, [FromBody] IList<ProjectParticipant> participants)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                return BadRequest(new { message = "path is required" });
            }
            try
            {
                _projectMetadataService.SetParticipants(path, participants ?? new List<ProjectParticipant>());
                return Ok(BuildMergedParticipants(path));
            }
            catch (Exception ex)
            {
                var logger = HttpContext.RequestServices.GetService<ILogger<MdProjectsController>>();
                logger?.LogError(ex, "Failed to save participants for {Path}", path);
                return StatusCode(500, new { message = "Failed to save participants", error = ex.Message });
            }
        }

        /// <summary>
        /// Le regole delle schede degli agenti (<c>agentCards:</c> in <c>.development.yml</c>, R8 della valutazione del 07/11):
        /// con <c>requireToolsAndRuntime</c> ogni scheda deve dichiarare <c>tools:</c> e <c>runtime:</c>.
        /// </summary>
        [HttpGet]
        public IActionResult AgentCards([FromQuery] string path)
        {
            if (string.IsNullOrWhiteSpace(path))
                return BadRequest(new { message = "path is required" });
            return Ok(new { requireToolsAndRuntime = _projectMetadataService.GetAgentCards(path)?.RequireToolsAndRuntime == true });
        }

        [HttpPost]
        public IActionResult SetAgentCards([FromQuery] string path, [FromBody] AgentCardsRequest request)
        {
            if (string.IsNullOrWhiteSpace(path))
                return BadRequest(new { message = "path is required" });
            try
            {
                var saved = _projectMetadataService.SetAgentCards(path, new AgentCardsConfig { RequireToolsAndRuntime = request?.RequireToolsAndRuntime == true });
                return Ok(new { requireToolsAndRuntime = saved.RequireToolsAndRuntime });
            }
            catch (Exception ex) when (ex is InvalidOperationException or IOException)
            {
                // Anche il gruppo spento perché .development.yml è di una versione più alta (DevelopmentConfigOffException).
                return Conflict(new { message = ex.Message, error = ex.Message });
            }
        }

        public class AgentCardsRequest
        {
            public bool RequireToolsAndRuntime { get; set; }
        }

        /// <summary>
        /// Stato di attivazione della città degli agenti (§12.4). Il room secret NON è
        /// esposto (credenziale, vive nel .development.yml condiviso via git): il client
        /// sa solo se esiste.
        /// </summary>
        [HttpGet]
        public IActionResult AgentCity([FromQuery] string path)
        {
            if (string.IsNullOrWhiteSpace(path))
                return BadRequest(new { message = "path is required" });

            var cfg = _projectMetadataService.GetAgentCity(path);
            return Ok(ToAgentCityDto(cfg, path));
        }

        /// <summary>
        /// «Accendi la città» (sprint 2026-10-20-Citta-Degli-Agenti-Come-Funzione.md, C6): la parte degli agenti dei template
        /// del progetto, i file della città e le sue skill, in un commit; con la città accesa, solo la sua documentazione.
        /// 400 con il motivo se non si può; il progetto resta com'era.
        /// </summary>
        [HttpPost]
        public async Task<IActionResult> EnableAgentCity([FromBody] AgentCityEnableRequest request,
            [FromServices] MdExplorer.Services.Templates.IProjectAgentCity city, System.Threading.CancellationToken ct)
        {
            try
            {
                var notes = await city.EnableAgentCityAsync(request?.Path, request?.Language, request?.Guide == true, ct);
                // Gli strumenti degli agenti seguono la città (09/11/2026).
                ProjectsManager.RefreshMcpRegistration(request.Path, ProjectsManager.McpGroupsArgument(_services, request.Path));
                return Ok(new { notes, agentCity = ToAgentCityDto(_projectMetadataService.GetAgentCity(request.Path), request.Path) });
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { error = ex.Message });
            }
        }

        /// <summary>Attiva/disattiva la città e imposta il doc di ownership (§12.4).</summary>
        [HttpPost]
        public IActionResult SetAgentCity([FromQuery] string path, [FromBody] AgentCityRequest request)
        {
            if (string.IsNullOrWhiteSpace(path))
                return BadRequest(new { message = "path is required" });
            if (request == null)
                return BadRequest(new { message = "request body is required" });

            try
            {
                // Il flag opt-in dei worktree è booleano: non può distinguere
                // "non inviato" da "false". La UI oggi manda solo enabled+ownershipDoc, quindi
                // senza questa preservazione il primo salvataggio dalle impostazioni lo
                // SPEGNEREBBE in silenzio — stessa forma del difetto gia' chiuso su RelayUrl e
                // RoomSecret. Nullable nel DTO: null = lascia com'e'.
                var current = _projectMetadataService.GetAgentCity(path);

                var saved = _projectMetadataService.SetAgentCity(path, new AgentCityConfig
                {
                    Enabled = request.Enabled,
                    OwnershipDoc = request.OwnershipDoc,
                    // null = non toccare (chi salva solo l'interruttore non li cancella); elenco vuoto = nessun workflow.
                    WorkflowDocs = request.WorkflowDocs ?? current?.WorkflowDocs,
                    RelayUrl = request.RelayUrl,
                    // Assente resta assente (null): per i worktree vuol dire «decide l'app» (attivi se c'è git),
                    // e scrivere `false` al primo salvataggio li spegneva in modo esplicito senza che
                    // nessuno l'avesse chiesto. Così un progetto appena aperto resta a zero «in attesa di commit»
                    // per questo campo.
                    UseAgentWorktrees = request.UseAgentWorktrees ?? current?.UseAgentWorktrees,
                });
                // Gli strumenti degli agenti seguono la città (09/11/2026): la registrazione MCP si riscrive subito, non alla prossima apertura.
                if ((current?.Enabled ?? false) != saved.Enabled)
                    ProjectsManager.RefreshMcpRegistration(path, ProjectsManager.McpGroupsArgument(_services, path));
                return Ok(ToAgentCityDto(saved, path));
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { message = ex.Message, error = ex.Message });
            }
            catch (Exception ex)
            {
                var logger = HttpContext.RequestServices.GetService<ILogger<MdProjectsController>>();
                logger?.LogError(ex, "Failed to save agentCity for {Path}", path);
                return StatusCode(500, new { message = "Failed to save agent city activation", error = ex.Message });
            }
        }

        private static object ToAgentCityDto(AgentCityConfig cfg, string projectPath) => new
        {
            enabled = cfg?.Enabled ?? false,
            ownershipDoc = cfg?.OwnershipDoc,
            workflowDocs = cfg?.WorkflowDocs ?? new List<string>(),
            relayUrl = cfg?.RelayUrl,
            hasRoomSecret = !string.IsNullOrWhiteSpace(cfg?.RoomSecret),
            useAgentWorktrees = cfg?.UseAgentWorktrees ?? false,
            // La documentazione della città manca (C6): «Scarica la documentazione» si offre solo allora.
            guideMissing = (cfg?.Enabled ?? false) && !string.IsNullOrWhiteSpace(projectPath)
                           && !Directory.Exists(Path.Combine(projectPath, "citta", "guida"))
                           && !Directory.Exists(Path.Combine(projectPath, "agent-city", "guide")),
            // Senza git non esistono né worktree né merge: la UI disabilita le due opzioni
            // invece di lasciarle spuntabili e poi inerti.
            isGitRepository = !string.IsNullOrWhiteSpace(projectPath)
                              && (Directory.Exists(Path.Combine(projectPath, ".git"))
                                  || System.IO.File.Exists(Path.Combine(projectPath, ".git"))),
        };

        /// <summary>
        /// Campi nullable di proposito (memoria <c>dto_nullable_implicit_required</c>): la UI
        /// invia solo enabled+ownershipDoc — con reference type non-nullable la validazione
        /// automatica di <c>[ApiController]</c> risponderebbe 400 "RelayUrl is required" prima
        /// di entrare nell'action, rendendo l'attivazione città impossibile dalla UI.
        /// </summary>
        public class AgentCityRequest
        {
            public bool Enabled { get; set; }
            public string? OwnershipDoc { get; set; }
            /// <summary>I documenti dei workflow. <c>null</c> = non toccare, elenco vuoto = nessun workflow.</summary>
            public List<string>? WorkflowDocs { get; set; }
            public string? RelayUrl { get; set; }

            /// <summary>Opt-in isolamento worktree (Fase 7c). <c>null</c> = non toccare.</summary>
            public bool? UseAgentWorktrees { get; set; }
        }

        /// <summary>
        /// Impostazioni del relay per QUESTO progetto: indirizzo e presenza della chiave. La
        /// chiave non esce mai dal server — il client sa solo se c'è e da dove arriva.
        /// </summary>
        [HttpGet]
        public IActionResult RelaySettings([FromQuery] string path)
        {
            if (string.IsNullOrWhiteSpace(path))
                return BadRequest(new { message = "path is required" });

            var cfg = _projectMetadataService.GetAgentCity(path);
            var view = _relaySettings.Get(path, cfg?.RelayUrl);
            return Ok(ToRelayDto(view));
        }

        /// <summary>Salva indirizzo e/o chiave del relay per questo progetto.</summary>
        [HttpPost]
        public IActionResult SetRelaySettings([FromQuery] string path, [FromBody] RelaySettingsRequest request)
        {
            if (string.IsNullOrWhiteSpace(path))
                return BadRequest(new { message = "path is required" });
            if (request == null)
                return BadRequest(new { message = "request body is required" });

            try
            {
                _relaySettings.Save(path, request.RelayUrl, request.ApiKey, request.ClearApiKey);

                var cfg = _projectMetadataService.GetAgentCity(path);
                return Ok(ToRelayDto(_relaySettings.Get(path, cfg?.RelayUrl)));
            }
            catch (InvalidOperationException ex)
            {
                // Precondizione non soddisfatta (progetto non registrato): messaggio azionabile,
                // non un 500 generico.
                return UnprocessableEntity(new { message = ex.Message });
            }
            catch (Exception ex)
            {
                var logger = HttpContext.RequestServices.GetService<ILogger<MdProjectsController>>();
                logger?.LogError(ex, "Failed to save relay settings for {Path}", path);
                return StatusCode(500, new { message = "Failed to save relay settings", error = ex.Message });
            }
        }

        /// <summary>
        /// Riapre la stanza del progetto sul relay e riporta cosa ha risposto: ammessa, rifiutata
        /// (stanza non registrata, token o chiave master sbagliati) o irraggiungibile.
        /// </summary>
        [HttpPost]
        public async Task<IActionResult> TestRelaySettings([FromQuery] string path)
        {
            if (string.IsNullOrWhiteSpace(path))
                return BadRequest(new { message = "path is required" });

            var federation = HttpContext.RequestServices.GetRequiredService<MdExplorer.Services.Federation.IFederationState>();
            var status = await federation.CheckRoomAsync(path, TimeSpan.FromSeconds(20), HttpContext.RequestAborted);
            var success = status.State == MdExplorer.Services.Federation.RoomJoinState.Joined;
            if (status.State != MdExplorer.Services.Federation.RoomJoinState.NoRoom)
                _relaySettings.RecordTest(path, success);
            return Ok(new { success, state = status.State.ToString(), code = status.Code, message = Capitalize(status.Message) });
        }

        private static string Capitalize(string s)
            => string.IsNullOrEmpty(s) ? s : char.ToUpperInvariant(s[0]) + s.Substring(1);

        private static object ToRelayDto(MdExplorer.Services.Federation.RelaySettingsView view) => new
        {
            relayUrl = view.RelayUrl,
            relayUrlSource = view.RelayUrlSource.ToString(),
            hasApiKey = view.HasApiKey,
            apiKeySource = view.ApiKeySource.ToString(),
            lastTestedAt = view.LastTestedAt,
            lastTestSuccess = view.LastTestSuccess,
        };

        /// <summary>
        /// Nullable di proposito, come <see cref="AgentCityRequest"/>: la UI manda solo i campi
        /// che cambia, e un reference type non-nullable farebbe scattare il 400 automatico di
        /// <c>[ApiController]</c> prima di entrare nell'action (memoria dto_nullable_implicit_required).
        /// </summary>
        public class RelaySettingsRequest
        {
            public string? RelayUrl { get; set; }
            /// <summary>Vuoto/assente ⇒ chiave invariata (la UI non rimanda mai quella salvata).</summary>
            public string? ApiKey { get; set; }
            /// <summary>Richiesta esplicita di rimuovere la chiave salvata.</summary>
            public bool ClearApiKey { get; set; }
        }

        [HttpGet]
        public IActionResult GitAuthors([FromQuery] string path)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                return BadRequest(new { message = "path is required" });
            }
            return Ok(_gitAuthorsService.GetAuthors(path));
        }

        [HttpGet]
        public IActionResult CurrentGitUser([FromQuery] string path)
        {
            var user = _gitAuthorsService.GetCurrentUser(path);
            if (user == null)
            {
                return Ok(new { email = (string)null, name = (string)null });
            }
            return Ok(new { email = user.Email, name = user.Name });
        }

        [HttpPost]
        public IActionResult DeleteProject([FromBody] DeleteProjectRequest request)
        {
            try
            {
                _userSettingsDB.BeginTransaction();
                
                var projectDal = _userSettingsDB.GetDal<Project>();
                var projectFromDb = projectDal.GetList().Where(_ => _.Id == request.Id).FirstOrDefault();
                
                if (projectFromDb == null)
                {
                    _userSettingsDB.Rollback();
                    return NotFound(new { message = "Project not found" });
                }
                
                // Prima cancella tutti i bookmark associati al progetto
                var bookmarkDal = _userSettingsDB.GetDal<Bookmark>();
                var bookmarksToDelete = bookmarkDal.GetList().Where(b => b.Project.Id == request.Id).ToList();
                foreach (var bookmark in bookmarksToDelete)
                {
                    bookmarkDal.Delete(bookmark);
                }

                // La chiave API di Redmine del progetto (cifrata): un segreto non resta orfano nello UserDB.
                var redmineDal = _userSettingsDB.GetDal<ProjectRedmineSettings>();
                foreach (var redmine in redmineDal.GetList().Where(r => r.Project.Id == request.Id).ToList())
                    redmineDal.Delete(redmine);

                // Cancella anche le entry di TocDescriptionCache associate (ProjectId è int, non Guid)
                // Nota: ProjectId in TocDescriptionCache è int, ma Project.Id è Guid
                // Questo potrebbe essere un problema di design, ma per ora gestiamo entrambi i casi
                var tocCacheDal = _userSettingsDB.GetDal<TocDescriptionCache>();
                // Non possiamo fare un match diretto tra Guid e int, quindi rimuoviamo solo se ci sono cache orfane
                
                // Poi cancella il progetto
                projectDal.Delete(projectFromDb);
                
                _userSettingsDB.Commit();
                return Ok(new { message = "done!" });
            }
            catch (Exception ex)
            {
                _userSettingsDB.Rollback();
                var logger = HttpContext.RequestServices.GetService<ILogger<MdProjectsController>>();
                logger?.LogError(ex, "Error deleting project with ID: {ProjectId}", request.Id);
                return StatusCode(500, new { message = "Error deleting project", error = ex.Message });
            }
        }
        
        public class DeleteProjectRequest
        {
            public Guid Id { get; set; }
        }

        [HttpPost]
        public IActionResult UpdateProject([FromBody] UpdateProjectRequest request)
        {
            var logger = HttpContext.RequestServices.GetService<ILogger<MdProjectsController>>();

            if (request == null || request.Id == Guid.Empty)
            {
                return BadRequest(new { message = "Project id is required" });
            }

            var name = (request.Name ?? string.Empty).Trim();
            if (string.IsNullOrEmpty(name))
            {
                return BadRequest(new { message = "Project name is required" });
            }
            if (name.Length > 255)
            {
                return BadRequest(new { message = "Project name exceeds 255 characters" });
            }

            var description = request.Description?.Trim();
            if (!string.IsNullOrEmpty(description) && description.Length > 200)
            {
                return BadRequest(new { message = "Description exceeds 200 characters" });
            }

            try
            {
                // Name → per-user label in UserDB
                _userSettingsDB.BeginTransaction();

                var projectDal = _userSettingsDB.GetDal<Project>();
                var projectFromDb = projectDal.GetList().Where(_ => _.Id == request.Id).FirstOrDefault();

                if (projectFromDb == null)
                {
                    _userSettingsDB.Rollback();
                    return NotFound(new { message = "Project not found" });
                }

                projectFromDb.Name = name;
                projectDal.Save(projectFromDb);

                _userSettingsDB.Commit();

                // Description → shared across users in .development.yml
                try
                {
                    _projectMetadataService.SetDescription(projectFromDb.Path, description);
                }
                catch (Exception yamlEx)
                {
                    // Name was saved successfully; surface YAML failure explicitly so the user can retry.
                    logger?.LogError(yamlEx, "Failed to persist description to .development.yml for project {ProjectId}", request.Id);
                    return StatusCode(500, new { message = "Project name saved but description could not be written to .development.yml", error = yamlEx.Message });
                }

                var dto = ProjectWithoutBookmarks.From(projectFromDb);
                dto.Description = _projectMetadataService.GetDescription(projectFromDb.Path);
                return Ok(dto);
            }
            catch (Exception ex)
            {
                _userSettingsDB.Rollback();
                logger?.LogError(ex, "Error updating project with ID: {ProjectId}", request.Id);
                return StatusCode(500, new { message = "Error updating project", error = ex.Message });
            }
        }

        public class UpdateProjectRequest
        {
            public Guid Id { get; set; }
            public string Name { get; set; }
            public string Description { get; set; }
        }

        /// <summary>
        /// Serves the custom project icon as a PNG. Returns 404 when the project
        /// has no custom icon (the client falls back to the default SVG).
        /// </summary>
        [HttpGet]
        public IActionResult ProjectIcon([FromQuery] Guid id)
        {
            if (id == Guid.Empty)
            {
                return BadRequest(new { message = "Project id is required" });
            }

            var projectDal = _userSettingsDB.GetDal<Project>();
            var project = projectDal.GetList().FirstOrDefault(p => p.Id == id);
            if (project == null)
            {
                return NotFound();
            }

            var iconPath = _projectMetadataService.GetIconAbsolutePath(project.Path);
            if (string.IsNullOrEmpty(iconPath) || !System.IO.File.Exists(iconPath))
            {
                return NotFound();
            }

            // No-cache here: the client is expected to bust via ?v=updatedAt;
            // long-lived caching would defeat that.
            var bytes = System.IO.File.ReadAllBytes(iconPath);
            return File(bytes, "image/png");
        }

        public class SetProjectIconRequest
        {
            public Guid Id { get; set; }
            /// <summary>
            /// Base64-encoded PNG produced by the in-app icon editor.
            /// May include the "data:image/png;base64," prefix.
            /// </summary>
            public string PngBase64 { get; set; }
        }

        /// <summary>
        /// Persists a custom icon (PNG) for the project. The PNG lives at
        /// .md/project-icon.png and a reference is written to .development.yml
        /// so the icon follows the project across users.
        /// </summary>
        [HttpPost]
        public IActionResult SetProjectIcon([FromBody] SetProjectIconRequest request)
        {
            var logger = HttpContext.RequestServices.GetService<ILogger<MdProjectsController>>();

            if (request == null || request.Id == Guid.Empty)
            {
                return BadRequest(new { message = "Project id is required" });
            }
            if (string.IsNullOrWhiteSpace(request.PngBase64))
            {
                return BadRequest(new { message = "PngBase64 is required" });
            }

            var projectDal = _userSettingsDB.GetDal<Project>();
            var project = projectDal.GetList().FirstOrDefault(p => p.Id == request.Id);
            if (project == null)
            {
                return NotFound(new { message = "Project not found" });
            }

            var payload = request.PngBase64;
            var commaIdx = payload.IndexOf(',');
            if (commaIdx >= 0 && payload.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
            {
                payload = payload.Substring(commaIdx + 1);
            }

            byte[] pngBytes;
            try
            {
                pngBytes = Convert.FromBase64String(payload);
            }
            catch (FormatException)
            {
                return BadRequest(new { message = "PngBase64 is not a valid base64 string" });
            }

            // Sanity cap: 5 MB is way more than a 256x256 PNG should ever need;
            // anything larger almost certainly indicates a client bug.
            if (pngBytes.Length > 5 * 1024 * 1024)
            {
                return BadRequest(new { message = "Icon payload exceeds 5 MB" });
            }

            try
            {
                _projectMetadataService.SetIcon(project.Path, pngBytes);
                var icon = _projectMetadataService.GetIcon(project.Path);
                return Ok(new { hasCustomIcon = icon != null, iconUpdatedAt = icon?.UpdatedAt });
            }
            catch (Exception ex)
            {
                logger?.LogError(ex, "Failed to set icon for project {ProjectId}", request.Id);
                return StatusCode(500, new { message = "Failed to save project icon", error = ex.Message });
            }
        }

        public class RemoveProjectIconRequest
        {
            public Guid Id { get; set; }
        }

        [HttpPost]
        public IActionResult RemoveProjectIcon([FromBody] RemoveProjectIconRequest request)
        {
            var logger = HttpContext.RequestServices.GetService<ILogger<MdProjectsController>>();

            if (request == null || request.Id == Guid.Empty)
            {
                return BadRequest(new { message = "Project id is required" });
            }

            var projectDal = _userSettingsDB.GetDal<Project>();
            var project = projectDal.GetList().FirstOrDefault(p => p.Id == request.Id);
            if (project == null)
            {
                return NotFound(new { message = "Project not found" });
            }

            try
            {
                _projectMetadataService.RemoveIcon(project.Path);
                return Ok(new { hasCustomIcon = false, iconUpdatedAt = (string)null });
            }
            catch (Exception ex)
            {
                logger?.LogError(ex, "Failed to remove icon for project {ProjectId}", request.Id);
                return StatusCode(500, new { message = "Failed to remove project icon", error = ex.Message });
            }
        }

        /// <summary>
        /// Crea un progetto nuovo da un template (docs-internal/Sprints/2026-10-17-Template-Di-Progetto.md, P1). Non lo
        /// apre: lo apre il client con <see cref="SetFolderProject"/>, come dopo un clone. Un problema è un 400 che lo dice.
        /// </summary>
        [HttpPost]
        public async Task<IActionResult> CreateFromTemplate([FromBody] TemplateCreationRequest request,
            [FromServices] MdExplorer.Services.Templates.IProjectTemplateCreator creator, System.Threading.CancellationToken ct)
        {
            try
            {
                var outcome = await creator.CreateAsync(new MdExplorer.Services.Templates.TemplateCreateRequest
                {
                    Path = request?.Path,
                    TemplateUrl = request?.TemplateUrl,
                    Language = request?.Language,
                    Example = request?.Example == true,
                    OriginUrl = request?.OriginUrl,
                    MdeVersion = request?.MdeVersion,
                    Methods = request?.Methods,
                    Theory = request?.Theory,
                    AgentCity = request?.AgentCity == true,
                    AgentCityGuide = request?.AgentCityGuide == true,
                    Harness = request?.Harness,
                }, ct);
                return Ok(outcome);
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { error = ex.Message });
            }
        }

        /// <summary>
        /// La verifica di un template (<c>CheckTemplate</c>, strumento MCP <c>check_template</c>), sul suo repository: tutti i
        /// problemi in un giro, ramo per ramo. 400 solo se la cartella non è un repository git.
        /// </summary>
        /// <param name="path">La cartella del repository del template.</param>
        [HttpGet]
        public async Task<IActionResult> CheckTemplate([FromQuery] string? path,
            [FromServices] MdExplorer.Services.Templates.ITemplateChecker checker, System.Threading.CancellationToken ct)
        {
            try
            {
                var report = await checker.CheckAsync(path, ct);
                return Ok(new
                {
                    ok = report.Ok, id = report.Id, kind = report.Kind, version = report.Version,
                    errors = report.Errors, warnings = report.Warnings,
                    branches = report.Branches.Select(b => new { branch = b.Branch, from = b.From, files = b.Files }),
                    issues = report.Issues.Select(i => new { severity = i.Severity, branch = i.Branch, file = i.File, message = i.Message, fix = i.Fix }),
                });
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { error = ex.Message });
            }
        }

        /// <summary>
        /// «Aggiungi un metodo» (P2 del piano dei template): unisce un template <c>method</c> al progetto e applica il suo
        /// manifesto ai file comuni, con un commit. 400 con il motivo se non si può; il progetto resta com'era.
        /// </summary>
        [HttpPost]
        public async Task<IActionResult> AddTemplate([FromBody] TemplateAdditionRequest request,
            [FromServices] MdExplorer.Services.Templates.IProjectTemplateCreator creator, System.Threading.CancellationToken ct)
        {
            try
            {
                var outcome = await creator.AddMethodAsync(new MdExplorer.Services.Templates.TemplateAddRequest
                {
                    ProjectPath = request?.Path,
                    TemplateUrl = request?.TemplateUrl,
                    Language = request?.Language,
                    Example = request?.Example == true,
                    Theory = request?.Theory == true,
                    MdeVersion = request?.MdeVersion,
                }, ct);
                return Ok(outcome);
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { error = ex.Message });
            }
        }

        /// <summary>
        /// «Scarica la teoria» (M3 dei metodi componibili; strumento MCP <c>add_theory</c>): la teoria di un template che il
        /// progetto ha già, copiata dalla sua zona con un commit. 400 con il motivo se non si può; il progetto resta com'era.
        /// </summary>
        [HttpPost]
        public async Task<IActionResult> AddTheory([FromBody] TemplateTheoryHttpRequest request,
            [FromServices] MdExplorer.Services.Templates.IProjectTemplateTheory theory, System.Threading.CancellationToken ct)
        {
            try
            {
                return Ok(await theory.AddTheoryAsync(new MdExplorer.Services.Templates.TemplateTheoryRequest { ProjectPath = request?.Path, Id = request?.Id }, ct));
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { error = ex.Message });
            }
        }

        /// <summary>
        /// Gli aggiornamenti dei template del progetto (P3): per ognuno la versione unita, quella nuova, le voci del CHANGELOG fra
        /// le due e il perché, se non si può. <paramref name="fetch"/> interroga i repository dei template.
        /// </summary>
        [HttpGet]
        public async Task<IActionResult> TemplateUpdates([FromQuery] string path, [FromQuery] bool fetch, [FromQuery] string mdeVersion,
            [FromServices] MdExplorer.Services.Templates.IProjectTemplateUpdates updates, System.Threading.CancellationToken ct)
        {
            try
            {
                return Ok(new { templates = await updates.UpdatesAsync(path, fetch, mdeVersion, ct) });
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { error = ex.Message });
            }
        }

        /// <summary>Porta un template all'ultima versione; 400 con il motivo, e il progetto com'era, se non si può.</summary>
        [HttpPost]
        public async Task<IActionResult> UpdateTemplate([FromBody] TemplateUpdateHttpRequest request,
            [FromServices] MdExplorer.Services.Templates.IProjectTemplateUpdates updates, System.Threading.CancellationToken ct)
        {
            try
            {
                return Ok(await updates.UpdateAsync(new MdExplorer.Services.Templates.TemplateUpdateRequest
                {
                    ProjectPath = request?.Path, Id = request?.Id, AcceptIncompatible = request?.AcceptIncompatible == true, MdeVersion = request?.MdeVersion,
                }, ct));
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { error = ex.Message });
            }
        }

        /// <summary>Stacca il progetto da un template, per sempre.</summary>
        [HttpPost]
        public async Task<IActionResult> DetachTemplate([FromBody] TemplateUpdateHttpRequest request,
            [FromServices] MdExplorer.Services.Templates.IProjectTemplateUpdates updates, System.Threading.CancellationToken ct)
        {
            try
            {
                return Ok(new { message = await updates.DetachAsync(request?.Path, request?.Id, ct) });
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { error = ex.Message });
            }
        }

        /// <summary>
        /// L'elenco dei template di «Crea nuovo progetto» (P4, TD4): il file <c>project-templates.json</c> che viaggia con
        /// MdExplorer. Un elenco guasto è un errore detto (500 con il motivo), non un elenco vuoto.
        /// </summary>
        [HttpGet]
        public IActionResult TemplateCatalog()
        {
            try
            {
                return Ok(new { templates = MdExplorer.Services.Templates.TemplateCatalogResource.Entries() });
            }
            catch (InvalidOperationException ex)
            {
                return StatusCode(500, new { error = ex.Message });
            }
        }

        /// <summary>I template da cui viene il progetto: le righe <c>templates:</c> di <c>.development.yml</c>.</summary>
        [HttpGet]
        public IActionResult Templates([FromQuery] string path)
        {
            if (string.IsNullOrWhiteSpace(path) || !Directory.Exists(path)) return BadRequest(new { error = $"Project path does not exist: {path}" });
            var file = Path.Combine(path, MdExplorer.Utilities.DevelopmentConfigCleanup.FileName);
            try
            {
                var rows = (System.IO.File.Exists(file) ? MdExplorer.Utilities.DevelopmentConfigFile.Config(file).Templates : null)
                           ?? new List<MdExplorer.Service.Models.ProjectTemplateConfig>();
                // theoryAvailable: il manifesto nella zona ha la teoria nella lingua della riga, quindi «Scarica la teoria» si può (M3).
                return Ok(new
                {
                    templates = rows.Select(r =>
                    {
                        var manifest = Path.Combine(path, MdExplorer.Features.Templates.TemplateManifest.PathOf(r.Id ?? "").Replace('/', Path.DirectorySeparatorChar));
                        var theoryAvailable = System.IO.File.Exists(manifest)
                            && MdExplorer.Features.Templates.TemplateManifestReader.Read(System.IO.File.ReadAllText(manifest), r.Id, out _)?.Theory?.ContainsKey(r.Language ?? "") == true;
                        return new { r.Id, r.Url, r.Kind, r.Language, r.Example, r.Theory, r.Version, r.Detached, theoryAvailable };
                    }),
                });
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { error = ex.Message });
            }
        }

        /// <summary>
        /// Lo stato di <c>.development.yml</c> del progetto (sprint «Schema di .development.yml», F4): l'avviso sui gruppi spenti nella
        /// lingua dell'interfaccia e i loro percorsi. Il client lo chiede a ogni apertura del progetto e nelle impostazioni.
        /// </summary>
        [HttpGet]
        public IActionResult DevelopmentConfigState([FromQuery] string path, [FromServices] MdExplorer.Services.DevelopmentConfigNotices notices)
        {
            if (string.IsNullOrWhiteSpace(path) || !System.IO.Directory.Exists(path)) return BadRequest(new { message = "path is required" });
            return Ok(notices.Current(path));
        }

        [HttpPost]
        public IActionResult SetFolderProject([FromBody] ProjectCreationRequest request)
        {
            var logger = HttpContext.RequestServices.GetService<Microsoft.Extensions.Logging.ILogger<MdProjectsController>>();

            // Get ConnectionId from query parameter
            var connectionId = Request.Query["ConnectionId"].ToString();
            if (string.IsNullOrEmpty(connectionId))
            {
                logger?.LogWarning("⚠️ SetFolderProject called without ConnectionId");
                return BadRequest(new { error = "ConnectionId is required" });
            }

            logger?.LogInformation($"📁 Opening project for connection {connectionId}: {request.Path}");

            // [PERF] Temporary phase timing to localize where SetFolderProject spends its time.
            var __perfTotal = Stopwatch.StartNew();
            var __perfPhase = Stopwatch.StartNew();
            Action<string> logPhase = name =>
            {
                __perfPhase.Stop();
                logger?.LogWarning("⏱️ [SetFolderProject PERF] {Phase}: {Ms} ms", name, __perfPhase.ElapsedMilliseconds);
                __perfPhase.Restart();
            };

            // La scelta dell'harness arriva SOLO dalla finestra di creazione. Su una riapertura
            // la richiesta non la porta, e allora comanda il progetto: e' cosi' che una scelta
            // "nessun harness" smette di essere riscritta a Copilot a ogni apertura.
            HarnessTarget? requestedHarness;
            if (!string.IsNullOrWhiteSpace(request.Harness))
            {
                if (!HarnessLayout.TryParseId(request.Harness, out var parsed))
                {
                    return BadRequest(new { error = $"Unknown harness '{request.Harness}'. Allowed values: {HarnessLayout.AllowedIds}." });
                }
                requestedHarness = parsed;
            }
            else if (request.AddCopilotInstructions.HasValue)
            {
                requestedHarness = request.AddCopilotInstructions.Value ? HarnessTarget.Copilot : HarnessTarget.None;
            }
            else
            {
                requestedHarness = null;
            }

            // Un progetto che dichiara già il suo harness: è il predefinito del TEAM, in git, e aprire il
            // progetto non lo riscrive (16/10/2026, P4). Una scelta diversa nella finestra diventa la scelta
            // personale di questa macchina, salvata più sotto nel Project dello UserDB.
            MdExplorer.Utilities.MarkAgentEngine? personalEngine = null;
            HarnessTarget? declaredHarness = null;
            try { declaredHarness = HarnessSettings.Read(request.Path); }
            catch (InvalidOperationException ex)
            {
                // Valore illeggibile in harness.target: lo dice l'apertura stessa più avanti (Resolve);
                // qui vuol dire solo che non c'è un predefinito valido da proteggere.
                logger?.LogWarning("🤖 {Error}", ex.Message);
            }
            if (declaredHarness.HasValue && requestedHarness.HasValue && requestedHarness.Value != declaredHarness.Value)
            {
                personalEngine = MdExplorer.Utilities.MarkAgentEngines.FromHarness(requestedHarness.Value);
                logger?.LogInformation("🤖 Harness scelto all'apertura ({Requested}) diverso da quello del progetto ({Declared}): diventa la scelta personale, .development.yml non cambia",
                    HarnessSettings.IdOf(requestedHarness.Value), HarnessSettings.IdOf(declaredHarness.Value));
                requestedHarness = null;
            }

            try
            {
                // Le righe che MdExplorer non ha più si cancellano dal file del progetto, per nome, prima che
                // qualcuno lo legga: la lettura è rigida, e una riga ritirata non deve farla fallire.
                MdExplorer.Utilities.DevelopmentConfigCleanup.CleanFile(request.Path,
                    HttpContext.RequestServices.GetService<ILogger<MdProjectsController>>());
                logPhase("ConfigCleanup");

                // N7: con la città accesa, un MDE che gestisce una versione di .development.yml più alta la scrive nel file.
                try { MdExplorer.Utilities.DevelopmentConfigWriter.AlignForCity(MdExplorer.Utilities.DevelopmentConfigFile.PathIn(request.Path)); }
                catch (Exception alignEx) { logger?.LogWarning(alignEx, "[Config] versione di .development.yml non allineata per la città in {Path}", request.Path); }

                // Invalidate FoldersIgnore cache to pick up any changes to .mdFoldersIgnore
                _foldersIgnoreService.InvalidateCache(request.Path);
                logPhase("InvalidateCache");

                // IMPORTANT: Run migrations FIRST, before opening database sessions
                // This prevents "database is locked" errors because NHibernate holds the file open
                bool gitInitialized = ProjectsManager.SetNewProject(_services, request.Path, request.InitializeGit ?? false, requestedHarness);
                logger?.LogInformation($"✅ Database migrations completed for project: {request.Path}");
                logPhase("ProjectsManager.SetNewProject (migrations+init)");

                // F3 di OKF: «nato OKF» vale solo se i documenti che la cartella ha già sono conformi; altrimenti OKF si
                // accende soltanto, e la scheda OKF resta aperta per verificarli e migrarli.
                if (request.Okf == true && _projectMetadataService.GetOkf(request.Path)?.Native != true)
                {
                    var existing = MdExplorer.Features.Okf.OkfConformance.Check(MdExplorer.Features.Okf.OkfConformance.BundleFiles(
                        request.Path, folder => _foldersIgnoreService.ShouldIgnoreFolderForProject(folder, request.Path)));
                    if (existing.IsConformant) _projectMetadataService.SetOkfNative(request.Path);
                    else _projectMetadataService.SetOkfEnabled(request.Path, true);
                    logPhase("Okf (native or enabled)");
                }

                // NOW register database contexts (after migrations are complete)
                // C2: il watcher del progetto di prima si ferma PRIMA che il database cambi, sennò scriverebbe nel nuovo.
                if (_fileSystemWatcherManager.HasWatcher(connectionId)) _fileSystemWatcherManager.UnregisterWatcher(connectionId);
                _databaseManager.RegisterConnection(connectionId, request.Path);
                logger?.LogInformation($"✅ Database contexts registered for connection {connectionId}");
                logPhase("DatabaseManager.RegisterConnection");

                // Register FileSystemWatcher for this connection
                _fileSystemWatcherManager.RegisterWatcher(connectionId, request.Path);
                logger?.LogInformation($"✅ FileSystemWatcher registered for connection {connectionId}");
                logPhase("FileSystemWatcherManager.RegisterWatcher");

                // NOTE: We no longer modify the global FileSystemWatcher singleton
                // Each client now has its own dedicated FileSystemWatcher via FileSystemWatcherManager

                // renew project data
                _userSettingsDB.Clear(); // Ensure fresh data from DB, no stale session cache
                _userSettingsDB.BeginTransaction();
                var projectDal = _userSettingsDB.GetDal<Project>();
                var project = projectDal.GetList().Where(_ => _.Path == request.Path).FirstOrDefault();
                if (project == null)
                {
                    project = new Project
                    {
                        Path = request.Path,
                        Name = System.IO.Path.GetFileName(request.Path)
                    };
                    logger?.LogInformation($"📝 Creating new Project record for: {request.Path}");
                }
                else
                {
                    logger?.LogInformation($"📝 Loaded existing Project: LinkIndexingEnabled={project.LinkIndexingEnabled}");
                }
                project.LastUpdate = DateTime.Now;
                projectDal.Save(project);
                _userSettingsDB.Commit();
                logger?.LogInformation($"📝 Project saved. LinkIndexingEnabled={project.LinkIndexingEnabled}");
                logPhase("UserSettingsDB Project upsert");

                // Hook "project opened" (es. schedule di agenti .agent.md con trigger
                // projectOpen). Ogni handler è isolato: un hook rotto non deve mai
                // impedire l'apertura del progetto.
                foreach (var projectOpenedHandler in HttpContext.RequestServices
                             .GetServices<MdExplorer.Abstractions.Services.IProjectOpenedEventHandler>())
                {
                    try
                    {
                        projectOpenedHandler.OnProjectOpened(request.Path);
                    }
                    catch (Exception hookEx)
                    {
                        logger?.LogError(hookEx, "Project-opened hook {Handler} failed",
                            projectOpenedHandler.GetType().Name);
                    }
                }

                // Log Git initialization status
                if (gitInitialized)
                {
                    logger?.LogInformation($"✅ Git repository initialized for project: {request.Path}");
                }

                // Leggi la compatibility mode dal file .development.yml
                string compatibilityMode = "mdexplorer"; // default
                var devConfigPath = System.IO.Path.Combine(request.Path, ".development.yml");
                if (System.IO.File.Exists(devConfigPath))
                {
                    try
                    {
                        var yamlContent = MdExplorer.Features.Configuration.DevelopmentConfigText.ReadFile(devConfigPath).Text;
                        var deserializer = new YamlDotNet.Serialization.DeserializerBuilder()
                            .WithNamingConvention(YamlDotNet.Serialization.NamingConventions.CamelCaseNamingConvention.Instance)
                            .Build();
                        var fullConfig = deserializer.Deserialize<Dictionary<string, object>>(yamlContent);

                        if (fullConfig != null && fullConfig.ContainsKey("compatibility"))
                        {
                            var compatibilityYaml = new YamlDotNet.Serialization.SerializerBuilder()
                                .WithNamingConvention(YamlDotNet.Serialization.NamingConventions.CamelCaseNamingConvention.Instance)
                                .Build()
                                .Serialize(fullConfig["compatibility"]);
                            var compatConfig = deserializer.Deserialize<MdExplorer.Features.Configuration.Models.CompatibilityConfig>(compatibilityYaml);
                            compatibilityMode = compatConfig.Mode ?? "mdexplorer";
                            logger?.LogInformation($"📖 Loaded compatibility mode from .development.yml: {compatibilityMode}");
                        }
                        else
                        {
                            logger?.LogInformation($"📖 No compatibility section in .development.yml, using default: {compatibilityMode}");
                        }
                    }
                    catch (Exception ex)
                    {
                        logger?.LogWarning(ex, "Could not read compatibility mode from .development.yml, using default");
                    }
                }
                else
                {
                    logger?.LogInformation($"📖 No .development.yml file found at {devConfigPath}, using default mode: {compatibilityMode}");
                }
                logPhase("CompatibilityMode YAML parse");

                // Repository git? Il remote e il provider servono alla UI; le credenziali no: le ha git.
                var isGitRepository = Directory.Exists(Path.Combine(request.Path, ".git"));
                string detectedRemoteUrl = null;
                string detectedProvider = null;
                if (isGitRepository)
                {
                    try
                    {
                        detectedRemoteUrl = GetRemoteUrlFromRepository(request.Path);
                        if (!string.IsNullOrEmpty(detectedRemoteUrl))
                        {
                            detectedProvider = DetectProviderFromUrl(detectedRemoteUrl);
                        }
                    }
                    catch (Exception ex)
                    {
                        logger?.LogWarning(ex, "Lettura del remote origin fallita (non fatale)");
                    }
                    logPhase("GetRemoteUrlFromRepository");
                }

                // Il motore di MarkAgent: UNA scelta, risolta in un posto solo. NULL in
                // Project.MarkAgentEngine vuol dire "segue l'ambiente agentico del repository"
                // (.development.yml), un valore vuol dire che questa macchina ha scelto altro.
                // Prima erano due booleani indipendenti con la regola "se sono accesi entrambi
                // vince Claude", ripetuta qui e in MarkDiagramExplainService: due posti che
                // potevano rispondere diversamente alla stessa domanda.
                if (personalEngine.HasValue)
                {
                    var personalId = MdExplorer.Utilities.MarkAgentEngines.IdOf(personalEngine.Value);
                    if (project.MarkAgentEngine != personalId)
                    {
                        // Transazione propria: quella dell'inizio di SetFolderProject e' gia' chiusa.
                        _userSettingsDB.BeginTransaction();
                        project.MarkAgentEngine = personalId;
                        projectDal.Save(project);
                        _userSettingsDB.Commit();
                    }
                }

                var markAgentEngine = MdExplorer.Utilities.MarkAgentEngines.Resolve(
                    project.MarkAgentEngine, request.Path, out var markAgentEngineLinked);
                logger?.LogInformation("🤖 Motore di MarkAgent: {Engine} (collegato all'harness={Linked})",
                    MdExplorer.Utilities.MarkAgentEngines.IdOf(markAgentEngine), markAgentEngineLinked);

                // Una scelta personale che coincide col predefinito del progetto RESTA: e' una scelta, e
                // se domani il team cambia predefinito questa macchina resta dov'era finche' non preme
                // «usa il predefinito» (16/10/2026, P5). Prima qui la si cancellava.

                // Un motore personale diverso dal predefinito riceve le sue skill mde-* e la sua
                // registrazione MCP, fuori da git (P7).
                if (!markAgentEngineLinked)
                    ProjectsManager.ApplyPersonalEngine(_services, request.Path, markAgentEngine);

                // Sonda di disponibilita': sincrona e deterministica. Se il progetto ha un motore,
                // il client deve ricevere una disponibilita' VERA — niente valori provvisori, niente
                // riscaldamento fire-and-forget. Nel caso peggiore un `copilot --version` (~1-2 s su
                // Windows) alla prima apertura dopo un riavvio; poi vale la cache di 5 minuti dentro
                // il provider. Per Claude Code e' una scansione del PATH, quindi millisecondi.
                bool copilotCliAutoSelect = markAgentEngine == MdExplorer.Utilities.MarkAgentEngine.Copilot;
                bool copilotCliAvailable = false;
                string copilotCliDefaultModel = null;
                if (copilotCliAutoSelect)
                {
                    var copilotProvider = _aiProviders?
                        .FirstOrDefault(p => p.GetProviderType() == ProviderType.CopilotCli) as CopilotCliProvider;
                    if (copilotProvider == null)
                    {
                        throw new InvalidOperationException(
                            MdExplorer.Features.Services.UiText.Say("Il progetto ha come motore di MarkAgent Copilot CLI ma CopilotCliProvider non è stato risolto dalla DI. Controlla le registrazioni IAiProvider in Startup.cs.", "The project's MarkAgent engine is Copilot CLI but CopilotCliProvider was not resolved by DI. Check the IAiProvider registrations in Startup.cs."));
                    }
                    copilotProvider.WorkingDirectory = request.Path;
                    // Il modello scelto per questo progetto; null = lo sceglie il CLI. Letto
                    // dall'entita' gia' in memoria: nessuna query in piu' sulla sessione condivisa.
                    copilotCliDefaultModel = MdExplorer.Utilities.MarkAgentEngines.ModelOf(project, MdExplorer.Utilities.MarkAgentEngine.Copilot);
                    copilotCliAvailable = copilotProvider.IsAvailable();
                    logger?.LogInformation(
                        "🤖 CopilotCli: available={Available}, model={Model}, cwd={Cwd}",
                        copilotCliAvailable, copilotCliDefaultModel, request.Path);
                }
                logPhase("CopilotCli availability (sync probe)");

                bool claudeCodeAutoSelect = markAgentEngine == MdExplorer.Utilities.MarkAgentEngine.Claude;
                bool claudeCodeAvailable = false;
                string claudeCodeDefaultModel = null;
                if (claudeCodeAutoSelect)
                {
                    var claudeProvider = _aiProviders?
                        .FirstOrDefault(p => p.GetProviderType() == ProviderType.ClaudeCode) as ClaudeCodeProvider;
                    if (claudeProvider == null)
                    {
                        throw new InvalidOperationException(
                            MdExplorer.Features.Services.UiText.Say("Il progetto ha come motore di MarkAgent Claude Code ma ClaudeCodeProvider non è stato risolto dalla DI. Controlla le registrazioni IAiProvider in Startup.cs.", "The project's MarkAgent engine is Claude Code but ClaudeCodeProvider was not resolved by DI. Check the IAiProvider registrations in Startup.cs."));
                    }
                    claudeProvider.WorkingDirectory = request.Path;
                    // Il modello scelto per questo progetto. Mai scelto = `sonnet`, come prima che la scelta
                    // esistesse: un progetto che c'è già non deve passare in silenzio a un modello più caro.
                    claudeCodeDefaultModel = MdExplorer.Utilities.MarkAgentEngines.ModelOf(project, MdExplorer.Utilities.MarkAgentEngine.Claude);
                    claudeCodeAvailable = claudeProvider.IsAvailable();
                    logger?.LogInformation(
                        "🤖 ClaudeCode: available={Available}, model={Model}, cwd={Cwd}",
                        claudeCodeAvailable, claudeCodeDefaultModel, request.Path);
                }
                logPhase("ClaudeCode availability (sync probe)");

                // opencode: la disponibilita' e' una scansione del PATH, come per Claude Code.
                // Il server vero (`opencode serve`) non si accende qui: nasce al primo messaggio
                // della chat, e accenderlo solo per dire "c'e'" sarebbe un processo a vuoto.
                bool openCodeAutoSelect = markAgentEngine == MdExplorer.Utilities.MarkAgentEngine.OpenCode;
                bool openCodeAvailable = false;
                string openCodeDefaultModel = null;
                if (openCodeAutoSelect)
                {
                    openCodeAvailable = MdExplorer.Features.Services.AI.OpenCode.OpenCodeProcessLauncher.IsResolvable();
                    // Mai scelto = null: lo decide il server, che dichiara il proprio default in
                    // /config/providers. Un nome scritto qui sarebbe sbagliato su meta' delle
                    // installazioni, perche' i modelli dipendono dai provider collegati.
                    openCodeDefaultModel = MdExplorer.Utilities.MarkAgentEngines.ModelOf(project, MdExplorer.Utilities.MarkAgentEngine.OpenCode);
                    logger?.LogInformation(
                        "🤖 opencode: available={Available}, model={Model}, cwd={Cwd}",
                        openCodeAvailable, openCodeDefaultModel ?? "(default del server)", request.Path);
                }
                logPhase("opencode availability (PATH scan)");

                // Codex: anche qui una scansione del PATH; il `codex app-server` nasce al primo messaggio della chat.
                bool codexAutoSelect = markAgentEngine == MdExplorer.Utilities.MarkAgentEngine.Codex;
                bool codexAvailable = false;
                string codexDefaultModel = null;
                if (codexAutoSelect)
                {
                    codexAvailable = MdExplorer.Features.Services.AI.Codex.CodexProcessLauncher.IsResolvable();
                    // Mai scelto = null: vale il predefinito che Codex dichiara per l'account (D8).
                    codexDefaultModel = MdExplorer.Utilities.MarkAgentEngines.ModelOf(project, MdExplorer.Utilities.MarkAgentEngine.Codex);
                    logger?.LogInformation(
                        "🤖 Codex: available={Available}, model={Model}, cwd={Cwd}",
                        codexAvailable, codexDefaultModel ?? "(predefinito dell'account)", request.Path);
                }
                logPhase("Codex availability (PATH scan)");

                __perfTotal.Stop();
                logger?.LogWarning("⏱️ [SetFolderProject PERF] TOTAL: {Ms} ms", __perfTotal.ElapsedMilliseconds);

                return Ok(new {
                    id = project.Id,
                    name = project.Name,
                    path = project.Path,
                    sidenavWidth = project.SidenavWidth,
                    gitInitialized = gitInitialized,
                    compatibilityMode = compatibilityMode,
                    isGitRepository = isGitRepository,
                    remoteUrl = detectedRemoteUrl,
                    detectedProvider = detectedProvider,
                    copilotCliAutoSelect = copilotCliAutoSelect,
                    copilotCliAvailable = copilotCliAvailable,
                    copilotCliDefaultModel = copilotCliDefaultModel,
                    claudeCodeAutoSelect = claudeCodeAutoSelect,
                    claudeCodeAvailable = claudeCodeAvailable,
                    claudeCodeDefaultModel = claudeCodeDefaultModel,
                    openCodeAutoSelect = openCodeAutoSelect,
                    openCodeAvailable = openCodeAvailable,
                    openCodeDefaultModel = openCodeDefaultModel,
                    codexAutoSelect = codexAutoSelect,
                    codexAvailable = codexAvailable,
                    codexDefaultModel = codexDefaultModel,
                    markAgentEngine = MdExplorer.Utilities.MarkAgentEngines.IdOf(markAgentEngine),
                    markAgentEngineLinked = markAgentEngineLinked,
                });
            }
            catch (Exception ex)
            {
                // TODO: Consider cleaning up registered database and watcher on error
                throw;
            }
        }

        [HttpPost]
        public IActionResult SetSideNavWidth([FromBody] SetSideNavWidthRequest request)
        {
            _userSettingsDB.BeginTransaction();
            var projectDal = _userSettingsDB.GetDal<Project>();
            var projectDB = projectDal.GetList().Where(_=>_.Id == request.Id).FirstOrDefault();
            if (projectDB != null)
            {
                projectDB.SidenavWidth = request.SidenavWidth;
            }
            _userSettingsDB.Commit();
            return Ok();
        }

        /// <summary>
        /// Closes the current project and deallocates resources (FileSystemWatcher, database contexts).
        /// Called when the user navigates back to the projects list.
        /// </summary>
        [HttpPost]
        public IActionResult CloseProject()
        {
            var logger = HttpContext.RequestServices.GetService<ILogger<MdProjectsController>>();
            var connectionId = Request.Query["ConnectionId"].ToString();

            if (string.IsNullOrEmpty(connectionId))
            {
                logger?.LogWarning("⚠️ CloseProject called without ConnectionId");
                return BadRequest(new { error = "ConnectionId is required" });
            }

            logger?.LogInformation($"📁 Closing project for connection {connectionId}");

            try
            {
                // Unregister FileSystemWatcher for this connection
                if (_fileSystemWatcherManager.HasWatcher(connectionId))
                {
                    _fileSystemWatcherManager.UnregisterWatcher(connectionId);
                    logger?.LogInformation($"✅ FileSystemWatcher unregistered for connection {connectionId}");
                }

                // Unregister database contexts for this connection
                if (_databaseManager.HasConnection(connectionId))
                {
                    _databaseManager.UnregisterConnection(connectionId);
                    logger?.LogInformation($"✅ Database contexts unregistered for connection {connectionId}");
                }

                return Ok(new { message = "Project closed successfully" });
            }
            catch (Exception ex)
            {
                logger?.LogError(ex, $"❌ Error closing project for connection {connectionId}");
                return StatusCode(500, new { error = ex.Message });
            }
        }

        /// <summary>
        /// Gets the remote URL (origin) from a Git repository using git command
        /// </summary>
        private string GetRemoteUrlFromRepository(string repositoryPath)
        {
            try
            {
                var process = new System.Diagnostics.Process
                {
                    StartInfo = new System.Diagnostics.ProcessStartInfo
                    {
                        FileName = "git",
                        Arguments = "config --get remote.origin.url",
                        WorkingDirectory = repositoryPath,
                        UseShellExecute = false,
                        RedirectStandardOutput = true,
                        RedirectStandardError = true,
                        CreateNoWindow = true
                    }
                };

                process.Start();
                var output = process.StandardOutput.ReadToEnd().Trim();
                process.WaitForExit(5000);

                if (process.ExitCode == 0 && !string.IsNullOrEmpty(output))
                {
                    return output;
                }

                return null;
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>
        /// Detects the Git provider type from a remote URL
        /// </summary>
        private string DetectProviderFromUrl(string url)
        {
            if (string.IsNullOrEmpty(url))
                return "generic";

            var urlLower = url.ToLowerInvariant();

            if (urlLower.Contains("github.com"))
                return "github";
            if (urlLower.Contains("gitlab.com") || urlLower.Contains("gitlab"))
                return "gitlab";
            if (urlLower.Contains("dev.azure.com") || urlLower.Contains("visualstudio.com"))
                return "azure";
            if (urlLower.Contains("bitbucket.org") || urlLower.Contains("bitbucket"))
                return "bitbucket";
            if (urlLower.Contains("scm-manager") || urlLower.Contains("/scm/"))
                return "scm-manager";
            if (urlLower.Contains("gitea") || urlLower.Contains(":3000/"))
                return "gitea";

            return "generic";
        }

        [HttpPost]
        public IActionResult InitializeProjectTemplates([FromBody] FolderPath folderPath)
        {
            try
            {
                var logger = HttpContext.RequestServices.GetService<Microsoft.Extensions.Logging.ILogger<MdProjectsController>>();
                logger?.LogInformation($"🔧 [TemplateInit] Initializing templates for: {folderPath.Path}");
                
                // Chiama ConfigTemplates per creare la struttura template
                ProjectsManager.ConfigTemplates(folderPath.Path);
                
                logger?.LogInformation($"✅ [TemplateInit] Templates initialized successfully for: {folderPath.Path}");
                
                return Ok(new { message = "Templates initialized successfully", path = folderPath.Path });
            }
            catch (Exception ex)
            {
                var logger = HttpContext.RequestServices.GetService<Microsoft.Extensions.Logging.ILogger<MdProjectsController>>();
                logger?.LogError($"❌ [TemplateInit] Error initializing templates: {ex.Message}");
                
                return StatusCode(500, new { error = "Failed to initialize templates", details = ex.Message });
            }
        }
    }

    public class FolderPath
    {
        public string Path { get; set; }
    }

    public class ProjectCreationRequest
    {
        public string Path { get; set; }
        public bool? InitializeGit { get; set; }

        /// <summary>
        /// Harness scelto dalla finestra di creazione: <c>copilot</c>, <c>opencode</c> o
        /// <c>none</c>. Assente alla RIAPERTURA di un progetto: in quel caso decide il
        /// progetto stesso, che se lo porta scritto in .development.yml.
        /// <para>
        /// ⚠️ DEVE restare <c>string?</c>. Il progetto compila con
        /// <c>&lt;Nullable&gt;annotations&lt;/Nullable&gt;</c>, e una <c>string</c> non nullable in
        /// un DTO diventa un <c>[Required]</c> implicito: l'apertura di un progetto manda solo
        /// <c>path</c>, quindi il binding fallirebbe e <c>[ApiController]</c> risponderebbe 400
        /// PRIMA di entrare nel metodo — senza che nessuno possa intercettarlo.
        /// </para>
        /// </summary>
        public string? Harness { get; set; }

        /// <summary>
        /// Forma precedente della stessa scelta, quando l'unico harness era Copilot.
        /// Mantenuta per i client non ancora aggiornati; <see cref="Harness"/> ha la precedenza.
        /// </summary>
        public bool? AddCopilotInstructions { get; set; }

        /// <summary>
        /// Scelta della finestra di creazione: il progetto nasce OKF (okf.native in .development.yml), cioè i documenti che
        /// MDE crea hanno già <c>type</c> e le chiavi di MDE sotto <c>mde:</c>. Assente alla riapertura.
        /// </summary>
        public bool? Okf { get; set; }
    }

    /// <summary>La richiesta di <see cref="MdProjectsController.CreateFromTemplate"/>.</summary>
    public class TemplateCreationRequest
    {
        public string? Path { get; set; }
        public string? TemplateUrl { get; set; }
        public string? Language { get; set; }
        public bool Example { get; set; }
        /// <summary>Il repository vuoto del gruppo; vuoto = un origin locale accanto alla cartella.</summary>
        public string? OriginUrl { get; set; }
        /// <summary>La versione del client, cioè di questo MdExplorer: il manifesto può chiederne una minima.</summary>
        public string? MdeVersion { get; set; }
        /// <summary>I metodi da unire dopo il primo template, nell'ordine.</summary>
        public List<string>? Methods { get; set; }
        /// <summary>Gli indirizzi, fra il primo template e i metodi, di cui si vuole anche la teoria (MC5).</summary>
        public List<string>? Theory { get; set; }
        /// <summary>La città degli agenti di MDE, con il workflow d'esempio (CF1).</summary>
        public bool AgentCity { get; set; }
        /// <summary>Con la città, anche la sua documentazione (CF3).</summary>
        public bool AgentCityGuide { get; set; }
        /// <summary>Il motore, quando la base non lo dichiara (un progetto che parte da un metodo).</summary>
        public string? Harness { get; set; }
    }

    /// <summary>La richiesta di <see cref="MdProjectsController.EnableAgentCity"/>.</summary>
    public class AgentCityEnableRequest
    {
        public string? Path { get; set; }
        /// <summary>La lingua dell'interfaccia: vale solo per un progetto senza template.</summary>
        public string? Language { get; set; }
        public bool Guide { get; set; }
    }

    /// <summary>La richiesta di <see cref="MdProjectsController.AddTheory"/>.</summary>
    public class TemplateTheoryHttpRequest
    {
        public string? Path { get; set; }
        public string? Id { get; set; }
    }

    /// <summary>La richiesta di <see cref="MdProjectsController.UpdateTemplate"/> e <see cref="MdProjectsController.DetachTemplate"/>.</summary>
    public class TemplateUpdateHttpRequest
    {
        public string? Path { get; set; }
        public string? Id { get; set; }
        public bool AcceptIncompatible { get; set; }
        public string? MdeVersion { get; set; }
    }

    /// <summary>La richiesta di <see cref="MdProjectsController.AddTemplate"/>.</summary>
    public class TemplateAdditionRequest
    {
        public string? Path { get; set; }
        public string? TemplateUrl { get; set; }
        public string? Language { get; set; }
        public bool Example { get; set; }
        /// <summary>Anche la teoria del metodo nel progetto (MC5).</summary>
        public bool Theory { get; set; }
        public string? MdeVersion { get; set; }
    }
}


