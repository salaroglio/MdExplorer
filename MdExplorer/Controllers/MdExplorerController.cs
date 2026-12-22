using Markdig;
using Markdig.Extensions.JiraLinks;
using MdExplorer.Abstractions.Models;
using MdExplorer.Hubs;
using MdExplorer.Models;
using MdExplorer.Service.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MdExplorer.Features.Slides;
using MdExplorer.Features.StaticSite;
using Microsoft.AspNetCore.Hosting;
using System;
using System.Net;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Xml;
using Ad.Tools.Dal.Extensions;
using MdExplorer.Features.Commands;
using MdExplorer.Service.Controllers;
using MdExplorer.Abstractions.DB;
using System.Web;
using System.Net.Http;
using System.Text.RegularExpressions;
using MdExplorer.Features.Refactoring.Analysis.Interfaces;
using MdExplorer.Features.Refactoring.Analysis;
using System.Globalization;
using System.Net.Http.Headers;
using MdExplorer.Features.Utilities;
using MdExplorer.Features.Yaml.Models;
using MdExplorer.Features.Yaml.Interfaces;
using MdExplorer.Abstractions.Entities.UserDB;
using Microsoft.AspNetCore.Http;
using MdExplorer.Features.ActionLinkModifiers.Interfaces;
using DocumentFormat.OpenXml.Wordprocessing;
using MdExplorer.Abstractions.Entities.EngineDB;
using Microsoft.Extensions.DependencyInjection;
using MdExplorer.Services.DatabaseManager;
using MdExplorer.Features.Services.SourceMapping;
using UiText = MdExplorer.Features.Services.UiText;
using MdExplorer.Features.Services.CodeGraph;
using MdExplorer.Services.CodeGraph;

namespace MdExplorer.Controllers
{
    [ApiController]
    [Route("/api/MdExplorer/{*url}")]
    public class MdExplorerController : MdControllerBase<MdExplorerController>//ControllerBase
    {
        private readonly IGoodMdRule<FileInfoNode>[] _goodRules;
        private readonly IYamlParser<MdExplorerDocumentDescriptor> _yamlDocumentDescriptor;
        private readonly IYamlDefaultGenerator _yamlDefaultGenerator;
        private readonly MarkdownSourceMapService _sourceMapService;
        private readonly MdExplorer.Services.AgentRun.IAgentWorktreeManager _worktree;
        private readonly ICodeRootService _codeRoots;

        public MdExplorerController(ILogger<MdExplorerController> logger,
            IOptions<MdExplorerAppSettings> options,
            IHubContext<MonitorMDHub> hubContext,
            IUserSettingsDB session,
            IEngineDB engineDB,
            ICommandRunnerHtml commandRunner,
            IGoodMdRule<FileInfoNode>[] GoodRules,
            IHelper helper,
            IYamlParser<MdExplorerDocumentDescriptor> yamlDocumentDescriptor,
            IYamlDefaultGenerator yamlDefaultGenerator,
            IWorkLink[] modifiers,
            MarkdownSourceMapService sourceMapService,
            MdExplorer.Services.AgentRun.IAgentWorktreeManager worktree,
            ICodeRootService codeRoots,
            IDatabaseManager databaseManager = null
            ) : base(logger, options, hubContext, session, engineDB, commandRunner,modifiers, helper, databaseManager)
        {
            _goodRules = GoodRules;

            _yamlDocumentDescriptor = yamlDocumentDescriptor;
            _yamlDefaultGenerator = yamlDefaultGenerator;
            _sourceMapService = sourceMapService;
            _worktree = worktree;
            _codeRoots = codeRoots;
        }

        /// <summary>
        /// Get all goodies available in html     
        /// It's good to get images for example
        /// </summary>
        /// <returns></returns>
        [HttpGet]
        public async Task<IActionResult> GetAsync()
        {
            var currentCultureInfo = CultureInfo.CurrentCulture;
            var test = Encoding.Default;
            
            var rootPathSystem = $"{GetProjectPath()}{Path.DirectorySeparatorChar}";
            var relativePathFile = GetRelativePathFileSystem("mdexplorer");
            var relativePathExtension = Path.GetExtension(relativePathFile);

            // Log di debug per rinominazioni
            _logger.LogInformation($"🔍 [MdExplorer] Request processing:");
            _logger.LogInformation($"🔍 [MdExplorer] rootPathSystem: {rootPathSystem}");
            _logger.LogInformation($"🔍 [MdExplorer] relativePathFile: {relativePathFile}");
            _logger.LogInformation($"🔍 [MdExplorer] relativePathExtension: {relativePathExtension}");

            // Validazione: se il path relativo è vuoto o contiene solo slash/backslash, ritorna errore
            if (string.IsNullOrWhiteSpace(relativePathFile) || 
                relativePathFile.Trim('/', '\\').Length == 0)
            {
                _logger.LogWarning($"❌ [MdExplorer] Invalid or empty relative path: '{relativePathFile}'");
                return BadRequest("Invalid file path");
            }

            // Leggere connectionId e source PRIMA per tutti i tipi di file
            var connectionId = Request.Query["ConnectionId"];
            var source = Request.Query["source"]; // "angular", "detached", or null
            var theme = Request.Query["theme"].FirstOrDefault() ?? "light";
            bool isIframeLinkClick = string.IsNullOrEmpty(source);
            // Detached standalone window: render only, no SignalR side effects so the
            // main window's navigation/state is not disturbed by a detach.
            bool isDetached = source == "detached";

            _logger.LogInformation($"🔍 [MdExplorer] Navigation source: {(isIframeLinkClick ? "iframe link click" : "Angular navigation")}");

            // Un file di una radice di codice esterna (@alias/…, aperto dall'albero in sola lettura, R9): sempre come
            // sorgente colorato, anche un .md — è codice di un altro repository, non un documento del progetto.
            if (CodeRootPaths.IsLogical(relativePathFile))
            {
                return await ShowCodeRootFile(relativePathFile, rootPathSystem, connectionId, theme, isDetached);
            }

            // A text file opened as the document (a click in the md-tree, a detached window):
            // colored source, not raw bytes. What a page asks for — an image, a link to a .json —
            // comes without "source" and stays raw, as always.
            if (!isIframeLinkClick)
            {
                var textFile = TextFileToShow(rootPathSystem, relativePathFile, relativePathExtension);
                if (textFile != null)
                {
                    return await ShowTextFile(textFile, rootPathSystem, connectionId, theme, isDetached);
                }
            }

            if (relativePathExtension != "" && relativePathExtension != ".md" && !relativePathFile.EndsWith(".md.directory"))
            {
                var responseForNotMdFile = CreateAResponseForNotMdFile(rootPathSystem,
                                                        relativePathFile,
                                                        relativePathExtension);
                if (responseForNotMdFile == null)
                {
                    return NotFound($"File not found: {relativePathFile}");
                }

                // An HTML page shown in MdExplorer's view carries the breadcrumb of the deck it came from.
                if (source == "angular" && (relativePathExtension == ".html" || relativePathExtension == ".htm"))
                {
                    responseForNotMdFile.FileContents = MdExplorer.Features.Slides.HtmlPageTrail.AddTo(responseForNotMdFile.FileContents);
                }

                // Invia documentNavigated SOLO per file HTML (non per immagini, PDF, etc.)
                if (isIframeLinkClick && !string.IsNullOrEmpty(connectionId)
                    && (relativePathExtension == ".html" || relativePathExtension == ".htm"))
                {
                    await _hubContext.Clients.Client(connectionId: connectionId)
                        .SendAsync("documentNavigated", new {
                            fullPath = Path.Combine(rootPathSystem, relativePathFile.TrimStart('/', '\\')),
                            relativePath = relativePathFile,
                            name = Path.GetFileName(relativePathFile),
                            fullDirectoryPath = Path.GetDirectoryName(Path.Combine(rootPathSystem, relativePathFile.TrimStart('/', '\\')))
                        });
                    _logger.LogInformation($"📍 [MdExplorer] Navigation history event sent for HTML file: {relativePathFile}");
                }

                return responseForNotMdFile;
            }

            string fullPathFile = ManageIfThePathContainsExtensionMdOrNot(
                    rootPathSystem,
                    relativePathFile,
                    relativePathExtension);
            
            _logger.LogInformation($"🔍 [MdExplorer] fullPathFile: {fullPathFile}");

            // Calculate relative path properly
            var projectPath = GetProjectPath();
            var calculatedRelativePath = !string.IsNullOrEmpty(projectPath)
                ? fullPathFile.Replace(projectPath, string.Empty, StringComparison.OrdinalIgnoreCase)
                : relativePathFile; // Fallback to URL-extracted path if no project context

            // Remove leading separator if present
            calculatedRelativePath = calculatedRelativePath.TrimStart(Path.DirectorySeparatorChar, '/');
            
            _logger.LogInformation($"🔍 [MdExplorer] calculatedRelativePath: {calculatedRelativePath}");
            
            var monitoredMd = new MonitoredMDModel
            {
                Path = fullPathFile,
                Name = Path.GetFileName(fullPathFile),
                RelativePath = calculatedRelativePath,
                FullPath = fullPathFile,
                FullDirectoryPath = Path.GetDirectoryName(fullPathFile)
            };

            // Se è un file .md.directory e non esiste, crealo
            if (fullPathFile.EndsWith(".md.directory") && !System.IO.File.Exists(fullPathFile))
            {
                _logger.LogInformation($"🔍 [MdExplorer] Creating new .md.directory file: {fullPathFile}");
                
                // Estrai il nome della directory dal nome del file
                // Es: "Documentation.md.directory" -> "Documentation"
                var directoryName = Path.GetFileNameWithoutExtension(Path.GetFileNameWithoutExtension(fullPathFile));
                
                // Genera il contenuto iniziale con YAML front matter e titolo
                var defaultYaml = _yamlDefaultGenerator.GenerateDefaultYaml(GetProjectPath());
                var initialContent = $"{defaultYaml}# {directoryName}\n\n";
                
                try
                {
                    // Crea il file con contenuto iniziale
                    System.IO.File.WriteAllText(fullPathFile, initialContent, Encoding.UTF8);
                    _logger.LogInformation($"✅ [MdExplorer] Created .md.directory file: {fullPathFile}");
                }
                catch (Exception ex)
                {
                    _logger.LogError($"❌ [MdExplorer] Error creating .md.directory file {fullPathFile}: {ex.Message}");
                    return StatusCode(500, $"Error creating TOC file: {ex.Message}");
                }
            }

            // Un file che non c'è nella cartella: succede con il lavoro di un agente appena approvato, che è
            // pubblicato ma arriva qui solo con un pull. Prima era la pagina d'errore di ASP.NET, senza una parola utile.
            if (!System.IO.File.Exists(fullPathFile))
            {
                _logger.LogWarning("[MdExplorer] file non trovato nella cartella del progetto: {Path}", fullPathFile);
                var shown = System.Net.WebUtility.HtmlEncode(relativePathFile);
                return new ContentResult
                {
                    StatusCode = StatusCodes.Status404NotFound,
                    ContentType = "text/html; charset=utf-8",
                    Content = "<!doctype html><html><head><meta charset=\"utf-8\"></head>" +
                              "<body style=\"font-family:sans-serif;padding:24px;line-height:1.5\">" +
                              MdExplorer.Features.Services.UiText.Say(
                                  $"<h3>Il file non c'è nella tua cartella</h3><p><code>{shown}</code></p>" +
                                  "<p>Se è il lavoro di un agente appena approvato, è già pubblicato nel repository: " +
                                  "scarica gli aggiornamenti (pull) dalla barra git e riaprilo.</p>",
                                  $"<h3>The file is not in your folder</h3><p><code>{shown}</code></p>" +
                                  "<p>If it is the work of an agent just approved, it is already published in the repository: " +
                                  "pull the updates from the git bar and open it again.</p>") +
                              "</body></html>",
                };
            }

            var markdownTxt = string.Empty;
            using (var fs = new FileStream(fullPathFile, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            using (var sr = new StreamReader(fs, Encoding.UTF8))
            {
                markdownTxt = sr.ReadToEnd();
            }

            // Legge il descriptor YAML (se presente) per determinare il tipo di documento
            // NOTA: L'auto-generazione YAML avviene on-demand in GetDocumentSettings e MdExport,
            // non più alla visualizzazione del documento
            var descriptor = _yamlDocumentDescriptor.GetDescriptor(markdownTxt);

            var textHash = _helper.GetHashString(markdownTxt, Encoding.UTF8);
            var cacheName = Path.GetFileName(fullPathFile) + textHash + ".html";
            XmlDocument doc1 = null;
            string slideDeckHtml = null;
            // parse type of document. Choose between MarkdownType: slides, MarkdownType: document
            if (IsSlideDeck(descriptor))
            {
                slideDeckHtml = await ProcessAsSlideTypeDocument(
                    markdownTxt,
                    relativePathFile,
                    fullPathFile,
                    connectionId,
                    monitoredMd,
                    theme);
            }
            else
            {
                doc1 = await ProcessAsMarkdownTypeDocument(
                    markdownTxt,
                    relativePathFile,
                    fullPathFile,
                    connectionId,
                    monitoredMd,
                    theme);
            }



            //.Replace(@"\",@"\\");
            // Skip for detached windows: they render via the main window's connectionId
            // only to resolve the project, and must not push state into that window.
            if (!isDetached)
            {
                await _hubContext.Clients.Client(connectionId:connectionId).SendAsync("markdownfileisprocessed", monitoredMd);
            }

            // If navigation comes from iframe link click, notify Angular to update navigation history
            if (isIframeLinkClick)
            {
                await _hubContext.Clients.Client(connectionId: connectionId)
                    .SendAsync("documentNavigated", new {
                        fullPath = monitoredMd.FullPath,
                        relativePath = monitoredMd.RelativePath,
                        name = monitoredMd.Name,
                        fullDirectoryPath = monitoredMd.FullDirectoryPath
                    });
                _logger.LogInformation($"📍 [MdExplorer] Navigation history event sent for: {monitoredMd.RelativePath}");
            }

            // Get HTML content - check if using fallback mode
            string htmlContent;
            if (slideDeckHtml != null)
            {
                htmlContent = slideDeckHtml;
            }
            else if (doc1.DocumentElement != null &&
                doc1.DocumentElement.GetAttribute("_html_fallback") == "true")
            {
                // Using string-based fallback
                htmlContent = doc1.DocumentElement.InnerText;
            }
            else
            {
                // Using standard XML approach
                htmlContent = doc1.InnerXml;
            }

            try
            {
                System.IO.File.WriteAllText(rootPathSystem + Path.DirectorySeparatorChar + ".md" +
                                        Path.DirectorySeparatorChar + cacheName, htmlContent, Encoding.UTF8);
            }
            catch (Exception ex)
            {
                var msg = ex.Message;

            }
            // Refresh database
            var engineDB = GetEngineDB();
            // The engine session belongs to the window's connection, and a window can ask for the same
            // document twice at once (a file changed on disk while something else refreshes the view): two
            // requests inside one NHibernate session break it, and the page comes back as an error
            // («Cannot access a disposed object», «Could not close connection»). One at a time.
            lock (engineDB)
            {
                var relDal = engineDB.GetDal<MarkdownFile>();
                var mdFile = relDal.GetList().Where(_ => _.Path == fullPathFile).FirstOrDefault();
                engineDB.BeginTransaction();
                if (mdFile == null)
                {
                    mdFile = new MarkdownFile
                    {
                        FileName = Path.GetFileName(fullPathFile),
                        Path = fullPathFile,
                        FileType = "File"
                    };
                    relDal.Save(mdFile);
                }

                SaveLinksFromMarkdown(mdFile);
                engineDB.Commit();
            }
            var toReturn = new ContentResult
            {
                ContentType = "text/html; charset=utf-8",
                Content = htmlContent,

            };
            return toReturn;
        }

        /// <summary>
        /// Fase 7h — elenco dei worktree degli agenti del progetto aperto (agente → path).
        /// Read-only: alimenta il sottomenu "Worktree" del toolbar.
        /// </summary>
        [HttpGet("/api/MdExplorerWorktree/list")]
        public async Task<IActionResult> ListAgentWorktrees()
        {
            var projectPath = GetProjectPath();
            if (string.IsNullOrEmpty(projectPath))
                return Ok(new { worktrees = Array.Empty<object>(), rounds = Array.Empty<object>() });
            // Il nome della cartella non dice più chi ci lavora: i posti si chiamano slot-1,
            // slot-2, e l'occupante lo si chiede a git (il branch in checkout).
            var slots = (await _worktree.ListSlotsAsync(projectPath)).Where(x => x.Agent != null).ToList();
            // Il giro di ogni copia: l'attività del posto (configurazione del ramo), il suo messaggio sa giro e passo.
            var executor = HttpContext.RequestServices.GetService(typeof(MdExplorer.Services.AgentRun.IAgentWorkflowExecutor))
                as MdExplorer.Services.AgentRun.IAgentWorkflowExecutor;
            var steps = executor?.RoundStepsOfActivities(projectPath, slots.Select(x => x.Activity))
                        ?? new Dictionary<string, MdExplorer.Services.AgentRun.CopyRoundStep>();
            var summaries = executor?.Rounds(projectPath) ?? Array.Empty<MdExplorer.Services.AgentRun.RoundSummary>();
            var list = slots.Select(x =>
                {
                    var activity = x.Activity;
                    steps.TryGetValue(activity ?? "", out var rs);
                    // Copia del 16/12/2026: ramo agent/<ramo del giro senza workflow/>/<agente>, attività non salvata. Il giro è
                    // quello del ramo; lo step, l'ultimo dato all'agente in quel giro.
                    if (rs == null && activity == null && x.Agent != null && x.Branch != null && x.Branch.StartsWith("agent/", StringComparison.Ordinal)
                        && x.Branch.EndsWith("/" + x.Agent, StringComparison.OrdinalIgnoreCase))
                    {
                        var target = "workflow/" + x.Branch.Substring("agent/".Length, x.Branch.Length - "agent/".Length - x.Agent.Length - 1);
                        var byBranch = summaries.FirstOrDefault(r => string.Equals(r.Branch, target, StringComparison.Ordinal));
                        if (byBranch != null) rs = executor?.LatestRoundStepOf(projectPath, x.Agent, byBranch.Id);
                    }
                    var step = rs == null ? null : summaries.FirstOrDefault(r => r.Id == rs.RoundId)?.Steps.FirstOrDefault(p => p.Step == rs.StepId);
                    return new
                    {
                        agent = x.Agent, path = x.Path, slot = x.Index, branch = x.Branch,
                        roundId = rs?.RoundId, step = rs?.StepId, stepLabel = step?.Label ?? rs?.StepId, state = step?.State,
                    };
                })
                .OrderBy(x => x.agent, StringComparer.OrdinalIgnoreCase)
                .ToList();
            var withCopy = executor?.RoundsWithCopy(projectPath) ?? Array.Empty<string>();
            var roundIds = list.Where(x => x.roundId != null).Select(x => x.roundId).Concat(withCopy).Distinct().ToList();
            var rounds = roundIds.Select(id =>
                {
                    var r = summaries.FirstOrDefault(x => x.Id == id);
                    return new
                    {
                        id, title = r?.Title ?? id, values = r?.Values ?? new List<string>(), branch = r?.Branch,
                        // Si entra nella copia del giro solo se il giro ha il suo ramo ed è ancora aperto (come «Entra nel giro»).
                        hasCopy = withCopy.Contains(id) && r != null && r.BaseBranch != null && !r.Cancelled && r.EndedHow == null,
                        startedAt = r?.StartedAt,
                    };
                })
                .OrderByDescending(r => r.startedAt)
                .ToList();
            return Ok(new { worktrees = list, rounds });
        }

        /// <summary>
        /// Fase 7h — render READ-ONLY di un documento dal worktree di un agente (review di ciò
        /// che l'agente ha prodotto). NESSUNA scrittura: né cache <c>.md/</c>, né EngineDB, né
        /// eventi SignalR, né <c>SetCurrentDirectory</c>. La root è il worktree, risolto dal
        /// progetto aperto (connectionId); il progetto principale resta intatto.
        /// </summary>
        [HttpGet("/api/MdExplorerWorktree/render/{*url}")]
        public async Task<IActionResult> GetWorktreeReadOnlyAsync(string url)
        {
            var agent = Request.Query["agent"].ToString();
            var connectionId = Request.Query["ConnectionId"].ToString();
            var theme = Request.Query["theme"].FirstOrDefault() ?? "light";
            if (string.IsNullOrWhiteSpace(agent))
                return BadRequest("Parametro 'agent' richiesto.");

            var projectPath = GetProjectPath();
            if (string.IsNullOrEmpty(projectPath))
                return NotFound(MdExplorer.Features.Services.UiText.Say("Nessun progetto aperto per risolvere il worktree.", "No project open to resolve the worktree."));

            string worktreeRoot;
            try { worktreeRoot = await _worktree.FindAgentWorktreeAsync(projectPath, agent); }
            catch (ArgumentException) { return BadRequest(MdExplorer.Features.Services.UiText.Say($"Agente '{agent}' non valido.", $"Agent '{agent}' is not valid.")); }
            if (worktreeRoot == null || !Directory.Exists(worktreeRoot))
                return NotFound(MdExplorer.Features.Services.UiText.Say($"Nessun worktree per l'agente '{agent}'.", $"No worktree for agent '{agent}'."));

            var rootPathSystem = worktreeRoot + Path.DirectorySeparatorChar;
            var relativePathFile = "/" + (url ?? string.Empty);
            var relativePathExtension = Path.GetExtension(relativePathFile);

            // Anti-traversal (§7h fix): il path risolto DEVE restare sotto la root del worktree.
            // Blocca '..%2F..' nel catch-all che altrimenti servirebbe file arbitrari dal disco.
            if (!IsUnderRoot(worktreeRoot, Path.GetFullPath(Path.Combine(rootPathSystem, relativePathFile.TrimStart('/', '\\')))))
            {
                _logger.LogWarning("❌ [MdExplorerWorktree] path traversal bloccato: '{Rel}' fuori da '{Root}'", relativePathFile, worktreeRoot);
                return BadRequest(MdExplorer.Features.Services.UiText.Say("Percorso non valido.", "Path not valid."));
            }

            // Asset non-md (immagini, ecc.): risolti dalla root del WORKTREE.
            if (relativePathExtension != "" && relativePathExtension != ".md" && !relativePathFile.EndsWith(".md.directory"))
            {
                var asset = CreateAResponseForNotMdFile(rootPathSystem, relativePathFile, relativePathExtension);
                return asset == null ? NotFound(MdExplorer.Features.Services.UiText.Say($"File non trovato nel worktree: {relativePathFile}", $"File not found in the worktree: {relativePathFile}")) : (IActionResult)asset;
            }

            var fullPathFile = ManageIfThePathContainsExtensionMdOrNot(rootPathSystem, relativePathFile, relativePathExtension);
            if (!System.IO.File.Exists(fullPathFile))
                return NotFound(MdExplorer.Features.Services.UiText.Say($"'{relativePathFile}' non presente nel worktree di '{agent}'.", $"'{relativePathFile}' is not in the worktree of '{agent}'."));

            string markdownTxt;
            using (var fs = new FileStream(fullPathFile, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            using (var sr = new StreamReader(fs, Encoding.UTF8))
                markdownTxt = sr.ReadToEnd();

            var monitoredMd = new MonitoredMDModel
            {
                Path = fullPathFile,
                Name = Path.GetFileName(fullPathFile),
                RelativePath = relativePathFile.TrimStart(Path.DirectorySeparatorChar, '/'),
                FullPath = fullPathFile,
                FullDirectoryPath = Path.GetDirectoryName(fullPathFile),
            };

            if (IsSlideDeck(_yamlDocumentDescriptor.GetDescriptor(markdownTxt)))
            {
                var deck = await ProcessAsSlideTypeDocument(
                    markdownTxt, relativePathFile, fullPathFile, connectionId, monitoredMd, theme,
                    explicitRoot: worktreeRoot, readOnly: true);
                return new ContentResult { ContentType = "text/html; charset=utf-8", Content = deck };
            }

            var doc1 = await ProcessAsMarkdownTypeDocument(
                markdownTxt, relativePathFile, fullPathFile, connectionId, monitoredMd, theme,
                explicitRoot: worktreeRoot, readOnly: true);

            var htmlContent = (doc1.DocumentElement != null &&
                doc1.DocumentElement.GetAttribute("_html_fallback") == "true")
                ? doc1.DocumentElement.InnerText
                : doc1.InnerXml;

            // NESSUNA scrittura cache/EngineDB, NESSUN evento SignalR: read-only puro.
            return new ContentResult { ContentType = "text/html; charset=utf-8", Content = htmlContent };
        }

        /// <summary>
        /// Un documento <b>com'è nella consegna di un agente</b> (la richiesta da approvare), in sola lettura:
        /// il testo viene dal commit consegnato, non dal posto di lavoro — che con due soli posti può essere
        /// già di un altro agente — ed è quindi esattamente ciò su cui la persona decide. Immagini e altri
        /// file non markdown sono quelli del progetto. Nessuna scrittura, nessun evento.
        /// </summary>
        [HttpGet("/api/MdExplorerWorktree/render-request/{id}/{*url}")]
        public async Task<IActionResult> GetDeliveredReadOnlyAsync(Guid id, string url)
        {
            var connectionId = Request.Query["ConnectionId"].ToString();
            var theme = Request.Query["theme"].FirstOrDefault() ?? "light";

            var requests = HttpContext.RequestServices.GetService(typeof(MdExplorer.Services.AgentRun.IAgentMergeRequestService))
                as MdExplorer.Services.AgentRun.IAgentMergeRequestService;
            var request = requests?.Get(id);
            if (request == null)
                return NotFound(MdExplorer.Features.Services.UiText.Say($"Richiesta '{id}' non trovata.", $"Request '{id}' not found."));

            var projectRoot = request.ProjectPath;
            var relativePathFile = "/" + (url ?? string.Empty);
            var relativePathExtension = Path.GetExtension(relativePathFile);
            var fullPathFile = Path.GetFullPath(Path.Combine(projectRoot, relativePathFile.TrimStart('/', '\\')));
            if (!IsUnderRoot(projectRoot, fullPathFile))
                return BadRequest(MdExplorer.Features.Services.UiText.Say("Percorso non valido.", "Path not valid."));

            if (relativePathExtension != ".md")
            {
                var asset = CreateAResponseForNotMdFile(projectRoot + Path.DirectorySeparatorChar, relativePathFile, relativePathExtension);
                return asset == null ? NotFound(MdExplorer.Features.Services.UiText.Say($"File non trovato nel progetto: {relativePathFile}", $"File not found in the project: {relativePathFile}")) : (IActionResult)asset;
            }

            var markdownTxt = await _worktree.ReadFileAtAsync(projectRoot, request.HeadSha, relativePathFile);
            if (markdownTxt == null)
                return NotFound(MdExplorer.Features.Services.UiText.Say($"'{relativePathFile.TrimStart('/')}' non fa parte della consegna di '{request.AgentName}'.", $"'{relativePathFile.TrimStart('/')}' is not part of the delivery of '{request.AgentName}'."));

            var monitoredMd = new MonitoredMDModel
            {
                Path = fullPathFile,
                Name = Path.GetFileName(fullPathFile),
                RelativePath = relativePathFile.TrimStart(Path.DirectorySeparatorChar, '/'),
                FullPath = fullPathFile,
                FullDirectoryPath = Path.GetDirectoryName(fullPathFile),
            };

            if (IsSlideDeck(_yamlDocumentDescriptor.GetDescriptor(markdownTxt)))
            {
                var deck = await ProcessAsSlideTypeDocument(
                    markdownTxt, relativePathFile, fullPathFile, connectionId, monitoredMd, theme,
                    explicitRoot: projectRoot, readOnly: true);
                return new ContentResult { ContentType = "text/html; charset=utf-8", Content = deck };
            }

            var doc1 = await ProcessAsMarkdownTypeDocument(
                markdownTxt, relativePathFile, fullPathFile, connectionId, monitoredMd, theme,
                explicitRoot: projectRoot, readOnly: true);
            var htmlContent = (doc1.DocumentElement != null &&
                doc1.DocumentElement.GetAttribute("_html_fallback") == "true")
                ? doc1.DocumentElement.InnerText
                : doc1.InnerXml;
            return new ContentResult { ContentType = "text/html; charset=utf-8", Content = htmlContent };
        }

        /// <summary>
        /// La mappa di un workflow con «sei qui» («Il passo in vista», F2): una pagina con il diagramma generato, resa come
        /// un documento (stessi script, stesso tema) e di sola lettura. Parametri: <c>projectPath</c>; <c>workflow</c> (il
        /// documento) oppure <c>round</c> (il giro); <c>step</c>, il passo in evidenza; <c>view=step</c> = il passo da vicino (F3).
        /// </summary>
        [HttpGet("/api/MdExplorerWorkflowMap/render")]
        public async Task<IActionResult> GetWorkflowMapAsync()
        {
            var connectionId = Request.Query["ConnectionId"].ToString();
            var theme = Request.Query["theme"].FirstOrDefault() ?? "light";
            var projectPath = Request.Query["projectPath"].ToString();
            if (string.IsNullOrWhiteSpace(projectPath)) projectPath = GetProjectPath();
            var executor = HttpContext.RequestServices.GetService<MdExplorer.Services.AgentRun.IAgentWorkflowExecutor>();
            var closeUp = string.Equals(Request.Query["view"].ToString(), "step", StringComparison.OrdinalIgnoreCase);
            MdExplorer.Services.AgentRun.WorkflowMapView map;
            try
            {
                map = executor.WorkflowMap(projectPath, Request.Query["workflow"].ToString(), Request.Query["round"].ToString(), Request.Query["step"].ToString(),
                    closeUp: closeUp, youAreHere: Request.Query["here"].ToString());
            }
            catch (InvalidOperationException ex) { return UnprocessableEntity(ex.Message); }

            // Niente titolo nella pagina: lo dice la barra di chi la mostra, e un titolo aprirebbe l'indice a lato.
            var markdown = $"```plantuml\n{map.Plantuml}```\n";
            // Il dettaglio di uno step: come si torna al workflow, e che cosa si sta guardando (22/12/2026). Si torna allo
            // step da cui si era partiti (here), non a quello appena guardato: «sei qui» deve restare vero.
            var backBar = "";
            if (closeUp)
            {
                var back = Request.Query.Where(q => q.Key != "view" && q.Key != "here" && q.Key != "step")
                    .Select(q => new KeyValuePair<string, string>(q.Key, q.Value.ToString())).ToList();
                var here = Request.Query["here"].ToString();
                back.Add(new KeyValuePair<string, string>("step", string.IsNullOrWhiteSpace(here) ? Request.Query["step"].ToString() : here));
                var href = "/api/MdExplorerWorkflowMap/render" + QueryString.Create(back).Value;
                backBar = "<style>body { padding-top: 60px !important; }"
                    + ".mde-map-back { position: fixed; top: 0; left: 0; right: 0; z-index: 50; display: flex; align-items: center; gap: 14px; padding: 10px 16px; font: 14px Roboto, sans-serif;"
                    + " background: var(--mde-bg-primary, #fff); color: var(--mde-text-primary, #202124); border-bottom: 1px solid var(--mde-border-color, rgba(0,0,0,.14)); }"
                    + ".mde-map-back a { flex: none; padding: 7px 14px; border-radius: 4px; background: #1976d2; color: #fff !important; text-decoration: none; font-weight: 500; }</style>"
                    + $"<div class=\"mde-map-back\"><a href=\"{WebUtility.HtmlEncode(href)}\">← {UiText.Say("Torna al workflow", "Back to the workflow")}</a><span>"
                    + WebUtility.HtmlEncode(UiText.Say($"Dettaglio dello step «{map.Step}»: che cosa riceve e da chi, che cosa consegna e chi lo usa.",
                        $"Details of the step «{map.Step}»: what it receives and from whom, what it delivers and who uses it."))
                    + "</span></div>";
            }
            // La pagina non è un file: i suoi indirizzi relativi partono dalla radice del progetto.
            var fullPath = Path.Combine(projectPath, "workflow-map.md");
            var monitoredMd = new MonitoredMDModel
            {
                Path = fullPath, Name = Path.GetFileName(fullPath), RelativePath = "workflow-map.md",
                FullPath = fullPath, FullDirectoryPath = projectPath,
            };
            var doc1 = await ProcessAsMarkdownTypeDocument(
                markdown, "/workflow-map.md", fullPath, connectionId, monitoredMd, theme,
                explicitRoot: projectPath, readOnly: true, generateDiagrams: true,
                // La pagina è un diagramma solo: l'indice a lato non ha niente da elencare.
                extraHtml: "<style>.mdeTocSticky-top, .mdeVerticalTab { display: none !important; }</style>" + backBar,
                viewKind: "changes");
            var htmlContent = (doc1.DocumentElement != null && doc1.DocumentElement.GetAttribute("_html_fallback") == "true")
                ? doc1.DocumentElement.InnerText
                : doc1.InnerXml;
            return new ContentResult { ContentType = "text/html; charset=utf-8", Content = htmlContent };
        }

        /// <summary>
        /// Il documento reso con le parti cambiate in evidenza (tab delle differenze, clic su un file markdown): il
        /// documento com'è adesso, e per ogni parte cambiata la stessa parte del documento com'era nel riferimento del
        /// confronto. Stessi parametri di <c>api/WorkingChanges/diff</c>, di cui è la vista resa. Sola lettura: non
        /// scrive la cache del documento, il database né avvisi; disegna solo i diagrammi che mancano in cache.
        /// <para>Qui le parti sono solo delimitate (marcatori nel markdown, righe delle voci d'elenco) e il documento
        /// vecchio è reso intero in un &lt;template&gt;: i riquadri li compone lo script della pagina (changes-review.js).</para>
        /// </summary>
        [HttpGet("/api/MdExplorerChanges/render/{*url}")]
        public async Task<IActionResult> GetChangesViewAsync(string url)
        {
            var connectionId = Request.Query["ConnectionId"].ToString();
            var theme = Request.Query["theme"].FirstOrDefault() ?? "light";
            var projectPath = Request.Query["projectPath"].ToString();
            var agent = Request.Query["agent"].ToString();
            var repo = (Request.Query["repo"].ToString() ?? string.Empty).Replace('\\', '/').Trim('/');
            var oldPath = Request.Query["oldPath"].ToString();

            var windowRoot = GetProjectPath();
            var relativePathFile = "/" + (url ?? string.Empty);
            var extension = Path.GetExtension(relativePathFile);
            if (!string.Equals(extension, ".md", StringComparison.OrdinalIgnoreCase))
            {
                // Un file che il documento richiama con un indirizzo relativo: dalla cartella della finestra.
                var assetFull = Path.GetFullPath(Path.Combine(windowRoot, relativePathFile.TrimStart('/', '\\')));
                if (!IsUnderRoot(windowRoot, assetFull)) return BadRequest(UiText.Say("Percorso non valido.", "Path not valid."));
                var asset = CreateAResponseForNotMdFile(windowRoot + Path.DirectorySeparatorChar, relativePathFile, extension);
                return asset == null ? NotFound(UiText.Say($"File non trovato: {relativePathFile}", $"File not found: {relativePathFile}")) : (IActionResult)asset;
            }

            // Il percorso nell'indirizzo parte dalla radice (così i collegamenti relativi del documento funzionano);
            // git lo vuole dal suo repository, che per un submodule è più in basso.
            var fromRoot = (url ?? string.Empty).Replace('\\', '/').TrimStart('/');
            var inRepo = fromRoot;
            if (repo.Length > 0)
            {
                if (!fromRoot.StartsWith(repo + "/", StringComparison.OrdinalIgnoreCase))
                    return BadRequest(UiText.Say($"'{fromRoot}' non sta nel repository '{repo}'.", $"'{fromRoot}' is not inside the repository '{repo}'."));
                inRepo = fromRoot.Substring(repo.Length + 1);
            }

            var changesService = HttpContext.RequestServices.GetService<MdExplorer.Services.AgentRun.IWorkingChangesService>();
            MdExplorer.Services.AgentRun.DocumentVersions versions;
            try
            {
                versions = await changesService.ReadVersionsAsync(projectPath, string.IsNullOrWhiteSpace(agent) ? null : agent,
                    inRepo, repo.Length > 0 ? repo : null, string.IsNullOrWhiteSpace(oldPath) ? null : oldPath, HttpContext.RequestAborted);
            }
            catch (ArgumentException ex) { return BadRequest(ex.Message); }
            catch (InvalidOperationException ex) { return UnprocessableEntity(ex.Message); }

            // Immagini e diagrammi della pagina arrivano dalla cartella della finestra: se il confronto è in un'altra
            // cartella (la copia di un agente guardata da fuori) la pagina sarebbe sbagliata. Lo si dice.
            if (!MdExplorer.Features.Agents.AgentPathComparer.Equals(versions.Root, windowRoot))
                return UnprocessableEntity(UiText.Say(
                    "Il documento reso con le differenze si vede da dentro la copia di lavoro: entra nella copia dell'agente, oppure usa la vista testuale.",
                    "The rendered document with its changes is shown from inside the working copy: enter the agent's copy, or use the text view."));

            if (versions.OldText == null && versions.NewText == null)
                return NotFound(UiText.Say($"'{fromRoot}' non c'è né nella cartella né in {versions.BaseRef ?? "git"}.", $"'{fromRoot}' is neither in the folder nor in {versions.BaseRef ?? "git"}."));

            var kind = versions.OldText == null ? "added" : versions.NewText == null ? "deleted" : "modified";
            var shownText = versions.NewText ?? versions.OldText;
            if (IsSlideDeck(_yamlDocumentDescriptor.GetDescriptor(shownText)))
                return UnprocessableEntity(UiText.Say("Le differenze di una presentazione si vedono nella vista testuale.", "The changes of a slide deck are shown in the text view."));

            MarkedChanges marked = null;
            if (kind == "modified")
            {
                try
                {
                    marked = MarkdownChangeMarkup.Build(
                        MarkdownChangeRegions.Compute(versions.OldText, versions.NewText, BuildDocumentViewPipeline()));
                }
                catch (InvalidOperationException ex) { return UnprocessableEntity(ex.Message); }
                shownText = marked.NewText;
            }

            var documentPath = "/" + versions.RelativeToRoot;
            var requestInfo = new RequestInfo
            {
                CurrentQueryRequest = documentPath,
                CurrentRoot = versions.Root,
                AbsolutePathFile = versions.FullPath,
                RootQueryRequest = documentPath,
                ConnectionId = connectionId,
                BaseUrl = $"{Request.Scheme}://{Request.Host}{Request.PathBase}",
                ReadOnly = true,
                GenerateMissingDiagrams = true,
            };
            var oldBody = marked != null && marked.Regions.Count > 0 ? RenderMarkdownBody(marked.OldText, requestInfo) : string.Empty;

            var data = new
            {
                kind,
                path = fromRoot,
                baseRef = versions.BaseRef,
                hiddenChanges = marked?.HiddenChanges ?? false,
                // 10/12/2026: le righe che nella pagina non si vedono (intestazione YAML, definizioni di link, note), come testo.
                hiddenParts = (marked?.HiddenParts ?? new List<MarkdownHiddenPart>()).Select(h => new { kind = h.Kind, oldText = h.OldText, newText = h.NewText }),
                regions = (marked?.Regions ?? new List<MarkedChangeRegion>()).Select(r => new
                {
                    id = r.Id, kind = r.Kind, listItems = r.ListItems, oldItems = r.OldItems, newItems = r.NewItems,
                    newBeforeItem = r.NewBeforeItem, newAfterItem = r.NewAfterItem,
                }),
                labels = new
                {
                    before = UiText.Say("Prima", "Before"),
                    after = UiText.Say("Dopo", "After"),
                    notThere = UiText.Say("Prima non c'era.", "It was not there before."),
                    removed = UiText.Say("Tolto.", "Removed."),
                    added = UiText.Say("Documento nuovo: non c'è un prima.", "New document: there is no before."),
                    deleted = UiText.Say("Documento tolto: lo vedi com'era.", "Document removed: you see it as it was."),
                    none = UiText.Say("Nessuna parte cambiata da mostrare.", "No changed part to show."),
                    count = UiText.Say("parti cambiate", "changed parts"),
                    one = UiText.Say("parte cambiata", "changed part"),
                    previous = UiText.Say("Precedente", "Previous"),
                    next = UiText.Say("Successiva", "Next"),
                    asText = UiText.Say("Vedi come testo", "See as text"),
                    hidden = UiText.Say("Sono cambiate anche righe che nella pagina non si vedono (intestazione, definizioni di link, note): eccole come testo.",
                        "Lines that do not show on the page changed too (front matter, link definitions, footnotes): here they are as text."),
                    comparedWith = UiText.Say("Confronto con", "Compared with"),
                },
            };
            var json = System.Text.Json.JsonSerializer.Serialize(data);
            // Il <template> non resta mai vuoto: vuoto verrebbe scritto <template/>, che in HTML è un tag aperto.
            var extraHtml =
                $"<template id=\"mdeChangesOld\"><div class=\"mde-chg-old-root\">{oldBody}</div></template>" +
                $"<div id=\"mdeChangesData\" style=\"display:none\" data-changes=\"{System.Net.WebUtility.HtmlEncode(json)}\">.</div>";

            var monitoredMd = new MonitoredMDModel
            {
                Path = versions.FullPath,
                Name = Path.GetFileName(versions.FullPath),
                RelativePath = versions.RelativeToRoot,
                FullPath = versions.FullPath,
                FullDirectoryPath = Path.GetDirectoryName(versions.FullPath),
            };
            var doc1 = await ProcessAsMarkdownTypeDocument(
                shownText, documentPath, versions.FullPath, connectionId, monitoredMd, theme,
                explicitRoot: versions.Root, readOnly: true, generateDiagrams: true, extraHtml: extraHtml,
                // «changes»: le funzioni della pagina che scrivono nel documento (modifica nel rendering, incolla) restano spente.
                viewKind: "changes");
            var htmlContent = (doc1.DocumentElement != null && doc1.DocumentElement.GetAttribute("_html_fallback") == "true")
                ? doc1.DocumentElement.InnerText
                : doc1.InnerXml;
            return new ContentResult { ContentType = "text/html; charset=utf-8", Content = htmlContent };
        }

        /// <summary>
        /// Dal markdown al corpo HTML del documento, con gli stessi passi di <see cref="ProcessAsMarkdownTypeDocument"/>
        /// (comandi prima, Markdig con le righe del sorgente, comandi dopo) e senza la pagina attorno. Serve alla vista
        /// delle differenze per il documento com'era.
        /// </summary>
        private string RenderMarkdownBody(string markdown, RequestInfo requestInfo)
        {
            var transformed = _commandRunner.TransformInNewMDFromMD(markdown, requestInfo);
            var pipeline = BuildDocumentViewPipeline();
            string html;
            try { html = _sourceMapService.RenderHtmlWithSourceMap(markdown, transformed, pipeline); }
            catch (Exception ex)
            {
                _logger.LogError(ex, "[Changes] mappa delle righe non riuscita per {File}: il documento com'era si rende senza.", requestInfo.AbsolutePathFile);
                html = Markdown.ToHtml(transformed, pipeline);
            }
            return _commandRunner.TransformAfterConversion(html, requestInfo);
        }

        /// <summary>Il path risolto <paramref name="candidate"/> è dentro <paramref name="root"/>? (anti-traversal).</summary>
        private static bool IsUnderRoot(string root, string candidate)
        {
            var normRoot = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar, '/');
            var normCand = Path.GetFullPath(candidate);
            return string.Equals(normCand, normRoot, StringComparison.OrdinalIgnoreCase)
                || normCand.StartsWith(normRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsSlideDeck(MdExplorerDocumentDescriptor descriptor)
            => descriptor?.DocumentType == "slides";

        /// <summary>
        /// A markdown slide deck as a reveal.js page (<see cref="SlideDeckRenderer"/>). The markdown
        /// goes through the document view's Markdig pipeline and MdExplorer's commands, as a document
        /// does. A deck that cannot be rendered as written shows what to change instead.
        /// </summary>
        private async Task<string> ProcessAsSlideTypeDocument(string markdownTxt,
                        string relativePathFile, string fullPathFile, string connectionId,
                        MonitoredMDModel monitoredMd, string theme,
                        string explicitRoot = null, bool readOnly = false,
                        bool staticExport = false, string katexBase = null)
        {
            var root = string.IsNullOrEmpty(explicitRoot) ? GetProjectPath() : explicitRoot;
            var requestInfo = new RequestInfo()
            {
                CurrentQueryRequest = relativePathFile,
                CurrentRoot = root,
                AbsolutePathFile = fullPathFile,
                RootQueryRequest = relativePathFile,
                ConnectionId = connectionId,
                BaseUrl = $"{Request.Scheme}://{Request.Host}{Request.PathBase}",
                ReadOnly = readOnly,
                SlideDeck = true,
                StaticExport = staticExport,
            };
            var isPlantuml = markdownTxt.Contains("```plantuml") && !readOnly;
            if (isPlantuml)
            {
                await _hubContext.Clients.Client(connectionId: connectionId).SendAsync("plantumlWorkStart", monitoredMd);
            }
            try
            {
                return SlideDeckRenderer.Render(markdownTxt, new SlideDeckRenderOptions
                {
                    Pipeline = BuildDocumentViewPipeline(),
                    DarkTheme = theme == "dark" || theme == "milan",
                    // What the service needs to find the deck's own files (images written in HTML,
                    // backgrounds): the project, and for a worktree the agent too.
                    DocumentPath = fullPathFile,
                    ProjectPath = root,
                    ConnectionId = connectionId,
                    // The file as read: a text correction made on the slides is refused if it has
                    // changed since. Not in a read-only review, where nothing is corrected.
                    SourceHash = readOnly ? null : MarkdownFileEditor.SourceHash(markdownTxt),
                    // [Costi](vendite.md?pages=2,6-9): the pages the link asks for. In an export the page
                    // reads them itself (slide-export-pages.js): the whole deck is written.
                    Pages = staticExport ? null : Request.Query["pages"].ToString(),
                    StaticExport = staticExport,
                    KatexBase = katexBase,
                    // An export keeps relative addresses as written: the zip has the project's folders.
                    ResourceQuery = staticExport ? null : readOnly
                        ? $"agent={Uri.EscapeDataString(Request.Query["agent"].ToString())}&connectionId={Uri.EscapeDataString(connectionId ?? string.Empty)}"
                        : $"connectionId={Uri.EscapeDataString(connectionId ?? string.Empty)}",
                    BeforeMarkdown = body => _commandRunner.TransformInNewMDFromMD(body, requestInfo),
                    AfterMarkdown = html =>
                    {
                        // The commands read the diagrams from ".md/" relative to the project, as for
                        // a document (and, as there, not in a read-only render).
                        if (!readOnly) Directory.SetCurrentDirectory(root);
                        return _commandRunner.TransformAfterConversion(html, requestInfo);
                    },
                });
            }
            catch (SlideDeckException ex)
            {
                _logger.LogWarning("⚠️ [Slides] {File}: {Message}", fullPathFile, ex.Message);
                return SlideDeckErrorPage(fullPathFile, ex.Message);
            }
            finally
            {
                // What the deck shows besides its own file: a change to one of them draws it again.
                if (!readOnly && !staticExport)
                    MdExplorer.Features.Commands.IncludedFilesRegistry.Set(fullPathFile, requestInfo.IncludedFiles);
                if (isPlantuml)
                {
                    await _hubContext.Clients.Client(connectionId: connectionId).SendAsync("plantumlWorkStop", monitoredMd);
                }
            }
        }

        private static string SlideDeckErrorPage(string fullPathFile, string message)
        {
            var file = WebUtility.HtmlEncode(Path.GetFileName(fullPathFile));
            return $@"<!DOCTYPE html>
<html><head><meta charset=""utf-8""><title>{file}</title></head>
<body style=""font-family: sans-serif; padding: 2em; line-height: 1.5"">
<h2>The slides of {file} cannot be shown</h2>
<p>{WebUtility.HtmlEncode(message)}</p>
</body></html>";
        }

        /// <summary>What the toolbar's «Esporta HTML» sends.</summary>
        public sealed class StaticSiteExportRequestDto
        {
            /// <summary>The deck on screen, relative to the project.</summary>
            public string? RelativePath { get; set; }

            /// <summary>The theme MdExplorer shows (light, dark, milan): the pages are written with it.</summary>
            public string? Theme { get; set; }
        }

        /// <summary>
        /// «Esporta HTML»: the deck on screen and everything its links reach, as a local web site in a zip
        /// (sprint docs-internal/Sprints/2026-09-30-Slide-Export-HTML.md). Pages are rendered as for a read-only
        /// review — no SignalR, no cache, no database, PlantUML from the SVGs already in <c>.md/</c>. The zip
        /// comes back as a download (the browser, or Electron, asks where to save it): the service never writes
        /// where a request says. The numbers of the report travel in <c>X-Mde-*</c> headers; the report itself
        /// is <c>_mde/resoconto.html</c> inside the zip.
        /// </summary>
        [HttpPost("/api/MdStaticSite/Export")]
        public IActionResult ExportStaticSite([FromBody] StaticSiteExportRequestDto request)
        {
            var projectPath = GetProjectPath();
            if (string.IsNullOrEmpty(projectPath))
            {
                return BadRequest(new { error = "No project is open for this window (ConnectionId)." });
            }
            if (string.IsNullOrWhiteSpace(request?.RelativePath))
            {
                return BadRequest(new { error = "Which deck to export: RelativePath is empty." });
            }

            var connectionId = Request.Query["ConnectionId"].ToString();
            var theme = string.IsNullOrWhiteSpace(request.Theme) ? "light" : request.Theme;
            var webRoot = HttpContext.RequestServices.GetRequiredService<IWebHostEnvironment>().WebRootPath;
            try
            {
                var site = StaticSiteExporter.Export(new StaticSiteRequest
                {
                    ProjectRoot = projectPath,
                    WebRoot = webRoot,
                    Entry = request.RelativePath.Replace('\\', '/').TrimStart('/'),
                    Render = (path, katexBase) => RenderForStaticExport(projectPath, path, connectionId, theme, katexBase),
                });

                // A temporary file, not memory: a deck with videos makes a big zip. Deleted when the response is sent.
                var zip = new FileStream(Path.Combine(Path.GetTempPath(), $"mde-export-{Guid.NewGuid():N}.zip"),
                    FileMode.Create, FileAccess.ReadWrite, FileShare.None, 81920, FileOptions.DeleteOnClose);
                site.WriteZip(zip);
                zip.Position = 0;
                _logger.LogInformation("📦 [StaticSite] {Entry}: {Pages} pages, {Files} files, {Issues} issues, {Bytes} bytes zipped",
                    request.RelativePath, site.Report.Pages, site.Report.Files, site.Report.Issues.Count, zip.Length);

                Response.Headers["X-Mde-Pages"] = site.Report.Pages.ToString();
                Response.Headers["X-Mde-Files"] = site.Report.Files.ToString();
                Response.Headers["X-Mde-Issues"] = site.Report.Issues.Count.ToString();
                return File(zip, "application/zip", Path.GetFileNameWithoutExtension(request.RelativePath) + ".zip");
            }
            catch (StaticSiteException ex)
            {
                _logger.LogWarning("⚠️ [StaticSite] {Entry}: {Message}", request.RelativePath, ex.Message);
                return BadRequest(new { error = ex.Message });
            }
        }

        /// <summary>A markdown file of the project as the static export writes it: deck or document, read-only.</summary>
        private RenderedMarkdown RenderForStaticExport(string root, string path, string connectionId, string theme, string katexBase)
        {
            var relativePathFile = path.Replace('/', Path.DirectorySeparatorChar);
            var fullPathFile = Path.Combine(root, relativePathFile);
            string markdownTxt;
            using (var fs = new FileStream(fullPathFile, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            using (var sr = new StreamReader(fs, Encoding.UTF8))
            {
                markdownTxt = sr.ReadToEnd();
            }
            var monitoredMd = new MonitoredMDModel
            {
                Path = fullPathFile,
                Name = Path.GetFileName(fullPathFile),
                RelativePath = relativePathFile,
                FullPath = fullPathFile,
                FullDirectoryPath = Path.GetDirectoryName(fullPathFile),
            };

            if (IsSlideDeck(_yamlDocumentDescriptor.GetDescriptor(markdownTxt)))
            {
                var deck = ProcessAsSlideTypeDocument(markdownTxt, relativePathFile, fullPathFile, connectionId, monitoredMd, theme,
                    explicitRoot: root, readOnly: true, staticExport: true, katexBase: katexBase).GetAwaiter().GetResult();
                return new RenderedMarkdown { Html = deck, IsDeck = true };
            }

            var doc1 = ProcessAsMarkdownTypeDocument(markdownTxt, relativePathFile, fullPathFile, connectionId, monitoredMd, theme,
                explicitRoot: root, readOnly: true, staticExport: true).GetAwaiter().GetResult();
            var html = doc1.DocumentElement != null && doc1.DocumentElement.GetAttribute("_html_fallback") == "true"
                ? doc1.DocumentElement.InnerText
                : doc1.InnerXml;
            return new RenderedMarkdown { Html = html, IsDeck = false };
        }

        /// <summary>The scripts and styles of an exported document, read from wwwroot/common.js.</summary>
        private string StaticExportDocumentHead()
        {
            var webRoot = HttpContext.RequestServices.GetRequiredService<IWebHostEnvironment>().WebRootPath;
            return DocumentViewAssets.HeadTags(System.IO.File.ReadAllText(Path.Combine(webRoot, "common.js")));
        }

        private string ManageIfThePathContainsExtensionMdOrNot(string rootPathSystem, string relativePathFile, string relativePathExtension)
        {
            // Se il file finisce con .md.directory, non aggiungere .md
            if (relativePathFile.EndsWith(".md.directory"))
            {
                return string.Concat(rootPathSystem, relativePathFile);
            }
            
            var fullPathFile = string.Concat(rootPathSystem, relativePathFile, ".md");
            if (relativePathExtension == ".md")
            {
                fullPathFile = string.Concat(rootPathSystem, relativePathFile);
            }

            return fullPathFile;
        }

        // Shown as the browser renders them, never as source: an HTML page opened from a link
        // comes back through the navigation history (source=angular) and must stay a page.
        private static readonly HashSet<string> RenderedByTheBrowser =
            new(StringComparer.OrdinalIgnoreCase) { ".html", ".htm", ".svg" };

        /// <summary>
        /// The full path of the text file to show as colored source, or null when the request is
        /// for something else: a markdown document (also asked without ".md"), a page or image the
        /// browser renders, a binary file, a path outside the project.
        /// </summary>
        private string TextFileToShow(string rootPathSystem, string relativePathFile, string extension)
        {
            if (extension == ".md" || relativePathFile.EndsWith(".md.directory") || RenderedByTheBrowser.Contains(extension))
            {
                return null;
            }

            var fullPath = Path.GetFullPath(Path.Combine(rootPathSystem, relativePathFile.TrimStart(Path.DirectorySeparatorChar, '/', '\\')));
            if (!MdExplorer.Features.Utilities.PathContainment.IsInside(rootPathSystem, fullPath))
            {
                return null;
            }
            // Without extension the app asks for "doc" meaning "doc.md": the document wins.
            if (extension == "" && System.IO.File.Exists(fullPath + ".md"))
            {
                return null;
            }
            if (!System.IO.File.Exists(fullPath))
            {
                return null;
            }
            return TextFileView.IsText(fullPath) ? fullPath : null;
        }

        /// <summary>
        /// The document page for a text file: the same box as <c>```text(path)</c>, colored by
        /// Prism, with the app's theme. Read-only: nothing is cached, indexed or written.
        /// </summary>
        /// <summary>
        /// Un file di una radice esterna: risolto dal risolutore unico (radice non collegata, <c>..</c> che esce, file
        /// binario = pagina che dice perché, mai un file a caso).
        /// </summary>
        private async Task<IActionResult> ShowCodeRootFile(string relativePathFile, string rootPathSystem, string connectionId, string theme, bool isDetached)
        {
            var logicalPath = relativePathFile.Replace('\\', '/');
            string fullPath;
            try
            {
                var resolver = await _codeRoots.CreateResolverAsync(GetProjectPath(), HttpContext.RequestAborted);
                // remota o locale, il file si legge con le regole delle radici: codifica riconosciuta (UTF-8, CP-850…)
                if ((resolver.RemoteOf(logicalPath) ?? resolver.LocalOf(logicalPath)) is { } target)
                    return await ShowRemoteCodeRootFile(target.Root, target.Relative, logicalPath, rootPathSystem, connectionId, theme, isDetached);
                fullPath = resolver.Resolve(logicalPath);
            }
            catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or FormatException)
            {
                return CodeRootMessagePage(ex.Message, rootPathSystem, connectionId, theme);
            }
            if (!System.IO.File.Exists(fullPath))
            {
                return CodeRootMessagePage(MdExplorer.Features.Services.UiText.Say($"{logicalPath}: il file non c'è ({fullPath}).", $"{logicalPath}: the file is not there ({fullPath})."), rootPathSystem, connectionId, theme);
            }
            if (!TextFileView.IsText(fullPath))
            {
                return CodeRootMessagePage(MdExplorer.Features.Services.UiText.Say($"{logicalPath}: non è un file di testo, qui non si può mostrare.", $"{logicalPath}: it is not a text file, it cannot be shown here."), rootPathSystem, connectionId, theme);
            }
            return await ShowTextFile(fullPath, rootPathSystem, connectionId, theme, isDetached, logicalPath);
        }

        /// <summary>
        /// Un file di una radice remota (sprint 2026-10-21-Cartella-Remota-Via-SSH, F2): il testo arriva da MDE Remote.
        /// Binario, non UTF-8, sparito, server irraggiungibile → la pagina dice perché.
        /// </summary>
        private async Task<IActionResult> ShowRemoteCodeRootFile(CodeRootState root, string relative, string logicalPath, string rootPathSystem, string connectionId, string theme, bool isDetached)
        {
            var location = root.IsRemote ? root.Remote.Combine(relative).ToString() : Path.Combine(root.RootPath, relative.Replace('/', Path.DirectorySeparatorChar));
            var files = HttpContext.RequestServices.GetRequiredService<MdExplorer.Services.RemoteFolders.RemoteCodeRootFiles>();
            var request = new MdExplorer.RemoteProtocol.RemoteRequest { Op = MdExplorer.RemoteProtocol.RemoteOps.Read, Path = relative };
            MdExplorer.RemoteProtocol.RemoteResponse read;
            try
            {
                read = root.IsRemote
                    ? await files.ReadAsync(root, relative, HttpContext.RequestAborted)
                    : MdExplorer.Services.RemoteFolders.RemoteCodeRootFiles.OperateLocal(root, request);
            }
            catch (MdExplorer.Services.RemoteFolders.RemoteOperationException ex) when (ex.Code is MdExplorer.RemoteProtocol.RemoteErrorCodes.Binary or MdExplorer.RemoteProtocol.RemoteErrorCodes.NotUtf8)
            {
                return CodeRootMessagePage(MdExplorer.Features.Services.UiText.Say($"{logicalPath}: non è un file di testo, qui non si può mostrare.", $"{logicalPath}: it is not a text file, it cannot be shown here."), rootPathSystem, connectionId, theme);
            }
            var text = read.Text ?? string.Empty;
            var parent = root.IsRemote ? location.Substring(0, location.LastIndexOf('/')) : Path.GetDirectoryName(location);
            // la codifica si dice quando non è UTF-8: chi guarda sa come è stato letto (e come verrà riscritto)
            var label = read.Encoding is null or MdExplorer.RemoteProtocol.TextDecoding.Utf8 ? null : MdExplorer.RemoteProtocol.TextDecoding.DisplayName(read.Encoding);
            return await ShowText(location, System.Text.Encoding.UTF8.GetByteCount(text), () => text, rootPathSystem, parent, rootPathSystem, connectionId, theme, isDetached, logicalPath, label);
        }

        private ContentResult CodeRootMessagePage(string message, string fullPathForBase, string connectionId, string theme)
        {
            var body = $@"<div class=""mde-text-file-view""><p class=""mde-text-file-too-big"">{HttpUtility.HtmlEncode(message)}</p></div>";
            var doc = new XmlDocument();
            CreateHTMLBody(body, doc, fullPathForBase, connectionId, GetProjectPath(), theme, sourceHash: "", viewKind: "text");
            var html = doc.DocumentElement != null && doc.DocumentElement.GetAttribute("_html_fallback") == "true"
                ? doc.DocumentElement.InnerText
                : doc.InnerXml;
            return new ContentResult { ContentType = "text/html; charset=utf-8", Content = html };
        }

        private Task<IActionResult> ShowTextFile(string fullPath, string rootPathSystem, string connectionId, string theme, bool isDetached, string logicalPath = null)
            => ShowText(fullPath, new FileInfo(fullPath).Length, () => TextFileView.ReadText(fullPath), Path.GetDirectoryName(fullPath), fullPath, rootPathSystem, connectionId, theme, isDetached, logicalPath);

        /// <param name="fullPath">Il percorso con cui il file si chiama nella pagina e nella barra (su disco, o <c>ssh://…</c>).</param>
        /// <param name="basePath">Il file da cui la pagina prende la sua base (un file remoto non ne ha una qui: il progetto).</param>
        private async Task<IActionResult> ShowText(string fullPath, long size, Func<string> readContent, string directory, string basePath,
            string rootPathSystem, string connectionId, string theme, bool isDetached, string logicalPath, string label = null)
        {
            string body;
            if (size > TextFileView.MaxBytes)
            {
                body = $@"<div class=""mde-text-file-view""><p class=""mde-text-file-too-big"">{System.Web.HttpUtility.HtmlEncode(Path.GetFileName(fullPath))}: " +
                       MdExplorer.Features.Services.UiText.Say(
                           $@"{size / 1024:N0} KB, troppo grande per mostrarlo qui (limite {TextFileView.MaxBytes / 1024} KB). Aprilo con l'editor esterno (matita nella barra).",
                           $@"{size / 1024:N0} KB, too large to show here (limit {TextFileView.MaxBytes / 1024} KB). Open it with the external editor (pencil in the bar).") +
                       "</p></div>";
            }
            else
            {
                var content = readContent();
                body = $@"<div class=""mde-text-file-view"">{TextFileView.ContainerHtml(Guid.NewGuid().ToString("N"), fullPath, TextFileView.LanguageFor(fullPath), content, label)}</div>";
            }

            var monitoredMd = new MonitoredMDModel
            {
                Path = fullPath,
                Name = Path.GetFileName(fullPath),
                // Un file di una radice esterna si chiama col suo percorso logico, non con un ../../ dal progetto.
                RelativePath = logicalPath ?? Path.GetRelativePath(rootPathSystem, fullPath),
                FullPath = fullPath,
                FullDirectoryPath = directory
            };
            // The document toolbar acts on the file the panel shows, whatever its kind.
            if (!isDetached)
            {
                await _hubContext.Clients.Client(connectionId: connectionId).SendAsync("markdownfileisprocessed", monitoredMd);
            }

            var doc1 = new XmlDocument();
            CreateHTMLBody(body, doc1, basePath, connectionId, GetProjectPath(), theme, sourceHash: "", viewKind: "text");
            var htmlContent = doc1.DocumentElement != null && doc1.DocumentElement.GetAttribute("_html_fallback") == "true"
                ? doc1.DocumentElement.InnerText
                : doc1.InnerXml;
            return new ContentResult { ContentType = "text/html; charset=utf-8", Content = htmlContent };
        }

        private FileContentResult CreateAResponseForNotMdFile(string rootPathSystem, string relativePathFile, string relativePathExtension)
        {
            // Rimuovi separatori iniziali per evitare che Path.Combine ignori il rootPath
            var cleanRelativePath = relativePathFile.TrimStart(Path.DirectorySeparatorChar, '/', '\\');
            var filePathSystem = Path.GetFullPath(Path.Combine(rootPathSystem, cleanRelativePath));

            // Se il percorso contiene .md directory (PlantUML images), cercare dalla root del progetto
            if (cleanRelativePath.Contains($"{Path.DirectorySeparatorChar}.md{Path.DirectorySeparatorChar}") ||
                cleanRelativePath.Contains("/.md/"))
            {
                // Trova la posizione di .md/ nel path
                var mdIndex = cleanRelativePath.IndexOf($"{Path.DirectorySeparatorChar}.md{Path.DirectorySeparatorChar}");
                if (mdIndex < 0) mdIndex = cleanRelativePath.IndexOf("/.md/");

                var filenameAfterMd = cleanRelativePath.Substring(mdIndex + 1); // include .md/filename
                filePathSystem = Path.GetFullPath(Path.Combine(rootPathSystem, filenameAfterMd));

                _logger.LogInformation($"🔍 [MdExplorer] PlantUML image path corrected:");
                _logger.LogInformation($"🔍 [MdExplorer] Original: {Path.Combine(rootPathSystem, relativePathFile)}");
                _logger.LogInformation($"🔍 [MdExplorer] Corrected: {filePathSystem}");
            }

            _logger.LogInformation($"🔍 [MdExplorer] CreateAResponseForNotMdFile:");
            _logger.LogInformation($"🔍 [MdExplorer]   rootPathSystem: '{rootPathSystem}'");
            _logger.LogInformation($"🔍 [MdExplorer]   relativePathFile: '{relativePathFile}'");
            _logger.LogInformation($"🔍 [MdExplorer]   cleanRelativePath: '{cleanRelativePath}'");
            _logger.LogInformation($"🔍 [MdExplorer]   filePathSystem: '{filePathSystem}'");
            _logger.LogInformation($"🔍 [MdExplorer]   File.Exists: {System.IO.File.Exists(filePathSystem)}");
            _logger.LogInformation($"🔍 [MdExplorer]   Directory.Exists: {System.IO.Directory.Exists(Path.GetDirectoryName(filePathSystem))}");

            if (!System.IO.File.Exists(filePathSystem))
            {
                _logger.LogWarning($"⚠️ [MdExplorer] File not found: '{filePathSystem}' - returning 404");
                return null; // Caller should handle null and return NotFound()
            }

            var data = System.IO.File.ReadAllBytes(filePathSystem);

            // Usa il provider standard di ASP.NET Core per i MIME types
            var provider = new Microsoft.AspNetCore.StaticFiles.FileExtensionContentTypeProvider();
            if (!provider.TryGetContentType(filePathSystem, out var contentType))
            {
                // Fallback per estensioni non riconosciute
                contentType = "application/octet-stream";
            }

            var notMdFile = new FileContentResult(data, contentType);
            return notMdFile;
        }

        /// <summary>
        /// Renderizza un documento markdown in HTML. Fase 7h: <paramref name="explicitRoot"/> e
        /// <paramref name="readOnly"/> abilitano il render <b>read-only da una root esplicita</b>
        /// (worktree di un agente). Con i default (root = <see cref="MdControllerBase{T}.GetProjectPath"/>,
        /// readOnly = false) il comportamento è IDENTICO a prima. In readonly si saltano gli effetti
        /// collaterali che muterebbero lo stato della main window / del progetto aperto: eventi
        /// SignalR, valutazione Rule#1 (che è solo un evento) e <c>SetCurrentDirectory</c> (hazard
        /// globale). Le scritture EngineDB/cache restano fuori da qui (le fa il chiamante).
        /// </summary>
        private async Task<XmlDocument> ProcessAsMarkdownTypeDocument(
                string readText,
                string relativePathFileSystem,
                string fullPathFile,
                string connectionId,
                MonitoredMDModel monitoredMd,
                string theme = "light",
                string explicitRoot = null,
                bool readOnly = false,
                bool staticExport = false,
                bool generateDiagrams = false,
                string extraHtml = null,
                string viewKind = null)
        {
            // Impronta del file COM'È su disco, prima di qualunque trasformazione: la pagina la porta
            // (data-mde-source-hash), e un'azione che punta a "riga N" viene rifiutata se il file non
            // è più quello da cui la pagina è stata costruita — le righe punterebbero altrove.
            var sourceHash = MarkdownFileEditor.SourceHash(readText);

            // Root unica per tutto il metodo: il progetto aperto (normale) o il worktree (readonly).
            var root = string.IsNullOrEmpty(explicitRoot) ? GetProjectPath() : explicitRoot;
            var requestInfo = new RequestInfo()
            {
                CurrentQueryRequest = relativePathFileSystem,
                CurrentRoot = root,
                AbsolutePathFile = fullPathFile,
                RootQueryRequest = relativePathFileSystem,
                ConnectionId = connectionId,
                BaseUrl = $"{Request.Scheme}://{Request.Host}{Request.PathBase}",
                ReadOnly = readOnly,   // Fase 7h: i comandi non scrivono su disco né cambiano cwd
                StaticExport = staticExport,
                GenerateMissingDiagrams = generateDiagrams,
            };
            var isPlantuml = false;
            if (readText.Contains("```plantuml"))
            {
                isPlantuml = true;
                if (!readOnly)
                    await _hubContext.Clients.Client(connectionId: connectionId).SendAsync("plantumlWorkStart", monitoredMd);
            }

            try
            {
            // Kept for the AI-selection source map: Markdig spans refer to the transformed
            // text, the data-mde-line-* attributes must point at the file on disk.
            var originalText = readText;
            readText = _commandRunner.TransformInNewMDFromMD(readText, requestInfo);

            // What the document shows besides its own file (text(), html(), plantuml(@…)): the watcher draws it
            // again when one of them changes. Not for a worktree review or an export: nobody watches those.
            if (!readOnly && !staticExport)
                MdExplorer.Features.Commands.IncludedFilesRegistry.Set(fullPathFile, requestInfo.IncludedFiles);

            // Check if Rule #1 is enabled for current project.
            // Readonly (worktree review): Rule#1 produce SOLO un evento SignalR verso la main
            // window e legge il ProjectDB del progetto aperto (non del worktree) → si salta.
            var isRule1Enabled = false;
            try
            {
                // Check if Rule #1 is enabled in project settings (stored in ProjectDB)
                // Get IProjectDB from services
                var projectDB = readOnly ? null : HttpContext.RequestServices.GetService<IProjectDB>();
                if (projectDB != null)
                {
                    var projectSettingsDal = projectDB.GetDal<MdExplorer.Abstractions.Entities.ProjectDB.ProjectSetting>();
                    var rule1Setting = projectSettingsDal.GetList()
                        .FirstOrDefault(s => s.Name == "Rule1_CheckH1MatchesFilename");
                    
                    isRule1Enabled = rule1Setting?.ValueBool ?? false;
                    _logger.LogInformation($"🔍 [MdExplorer] Rule #1 enabled: {isRule1Enabled}");
                }
                else
                {
                    _logger.LogWarning("⚠️ [MdExplorer] ProjectDB not available");
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error checking Rule #1 setting");
            }

            // Apply Rule #1 only if enabled and not a .md.directory file
            if (isRule1Enabled && !fullPathFile.EndsWith(".md.directory"))
            {
                _logger.LogInformation($"✅ [MdExplorer] Applying Rule #1 check to: {fullPathFile}");
                var goodMdRuleFileNameShouldBeSameAsTitle =
                        _goodRules.First(_ => _.GetType() ==
                            typeof(GoodMdRuleFileNameShouldBeSameAsTitle));

                var fileNode = new FileInfoNode
                {
                    FullPath = fullPathFile,
                    Name = Path.GetFileName(fullPathFile),
                    DataText = readText
                };
                
                (var isBroken, var theNameShouldBe) = goodMdRuleFileNameShouldBeSameAsTitle.ItBreakTheRule(fileNode);
                if (isBroken)
                {
                    monitoredMd.Message = "It breaks Rule # 1";
                    monitoredMd.Action = "Rename the File!";
                    monitoredMd.FromFileName = Path.GetFileName(fullPathFile);
                    monitoredMd.ToFileName = theNameShouldBe;
                    monitoredMd.FullPath = Path.GetDirectoryName(fullPathFile);
                    await _hubContext.Clients.Client(connectionId: connectionId).SendAsync("markdownbreakrule1", monitoredMd);
                }
            }
            else if (!isRule1Enabled)
            {
                _logger.LogInformation($"⏭️ [MdExplorer] Rule #1 is disabled for this project");
            }
            else if (fullPathFile.EndsWith(".md.directory"))
            {
                _logger.LogInformation($"⏭️ [MdExplorer] Skipping Rule #1 check for .md.directory file: {fullPathFile}");
            }

            // Shared with the corrections made on the page, which must read the file as it is rendered here.
            var pipeline = BuildDocumentViewPipeline();

            string result;
            try
            {
                try
                {
                    result = _sourceMapService.RenderHtmlWithSourceMap(originalText, readText, pipeline);
                }
                catch (Exception sourceMapEx)
                {
                    // The document must always render; the AI-selection feature degrades
                    // detectably (no data-mde-line-* attributes → no button).
                    _logger.LogError(sourceMapEx, "❌ [SourceMap] Source mapping failed for: {File} — rendering without source map, AI selection disabled on this document", fullPathFile);
                    result = Markdown.ToHtml(readText, pipeline);
                }
                // SetCurrentDirectory è un hazard GLOBALE (cwd di processo): in readonly si salta
                // per non corrompere render concorrenti del progetto aperto.
                if (!readOnly) Directory.SetCurrentDirectory(root);
                result = _commandRunner.TransformAfterConversion(result, requestInfo);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, $"⚠️ [MdExplorer] Markdown rendering failed for: {fullPathFile}");
                if (!readOnly) Directory.SetCurrentDirectory(root);
                result = BuildMarkdownRenderingErrorHtml(fullPathFile, readText, ex);
            }

            var docSettingDal = _userSettingsDB.GetDal<DocumentSetting>();
            //var currentDocSetting = docSettingDal.GetList().Where(_ => _.DocumentPath == fullPathFile).FirstOrDefault();


            var btnDraw = AddButtonOnLowerBar("toggleMdCanvas(this)", "/assets/drawStatic.png","canvas");
            var btnNavBack = AddButtonOnLowerBar("navigateBack()", "/assets/nav-back.svg", "navBack", "mdeLowerBarButton mdeNavButton");
            var btnNavForward = AddButtonOnLowerBar("navigateForward()", "/assets/nav-forward.svg", "navForward", "mdeLowerBarButton mdeNavButton");
            var btnSearch = AddButtonOnLowerBar("toggleSearch()", "/assets/magnifier.svg", "searchButton", "mdeLowerBarButton mdeSearchButton");
            var btnTOC = AddButtonTextOnVerticalBar("toggleTOC()", "TOC", "btnToc");
            // The knowledge graph asks the service: not in a static export.
            var btnRefs = staticExport ? string.Empty : AddButtonTextOnVerticalBar("openKnowledgeGraph()", "K.G.", "btnRefs");
            var resultToParse = $@"    
                   
                    <div  class=""mdeTocSticky-top"">                        
                        <div id=""TOC"" class=""tocNavigation"" mdeFullPathDocument=""{fullPathFile}"">
                            <div class=""mdeTocTitle"">Table of content</div>
                            <div class=""mdeNavigationMain"">
                                <div class=""tocSeparator"" onmousedown=""resizeToc()""></div>
                                <nav class=""tocNavNavigation"">
                                    <div class=""toc js-toc""></div>                                    
                                </nav>
                            </div>
                        </div>
                        <div id=""KGAnchor"" mdeFullPathDocument=""{fullPathFile}"" style=""display:none;""></div>
                        <div class=""mdeVerticalTab"">
                            <div class=""buttonTabToc"">
                                {btnTOC}                             
                            </div>
                            <div class=""buttonTabRefs"">
                                {btnRefs}
                            </div>
                        </div>
                    </div>
                    <div class=""mdeLowerBar"">
                             {btnDraw}
                             {btnNavBack}
                             {btnNavForward}
                             {btnSearch}
                             <div id=""searchContainer"" class=""mdeSearchContainer"" style=""display: none;"">
                                <input type=""text"" id=""searchInput"" class=""mdeSearchInput"" placeholder=""Cerca..."" />
                                <span id=""searchResultCount"" class=""mdeSearchResultCount""></span>
                                <button id=""searchPrev"" class=""mdeSearchNavButton"" onclick=""navigateSearchResult(-1)"">▲</button>
                                <button id=""searchNext"" class=""mdeSearchNavButton"" onclick=""navigateSearchResult(1)"">▼</button>
                                <button id=""searchClose"" class=""mdeSearchCloseButton"" onclick=""closeSearch()"">✕</button>
                             </div>
                    </div>
                    <div class=""mdeContainerIFrameApplciation"">
                        <div class=""mdeItemMainPageLeftMenu"" ></div>

                        <div class=""mdeItemMainPageCenter md-tocbot-content js-toc-content"">
                            {result}
                        </div>

                        <div class=""mdeItemMainPageRightMenu"" ></div>
                    </div>
                    {extraHtml}
                    ";
            XmlDocument doc1 = new XmlDocument();
            CreateHTMLBody(resultToParse, doc1, fullPathFile, connectionId, root, theme, sourceHash,
                exportHead: staticExport ? StaticExportDocumentHead() : null, viewKind: viewKind);

            try
            {
                var elementsA = doc1.FirstChild.SelectNodes("//a");
                if (elementsA != null)
                {
                    foreach (XmlNode itemElement in elementsA)
                    {
                        var href = itemElement.Attributes["href"];
                        if (href != null && href.Value.Length > 8)
                        {
                            if (Regex.Match(href.Value, "http[s]?://(?!localhost)").Success)
                            {
                                var htmltarget = doc1.CreateAttribute("target");
                                htmltarget.InnerText = "_target";
                                itemElement.Attributes.Append(htmltarget);
                            }

                        }

                        var htmlClass = doc1.CreateAttribute("class");
                        htmlClass.InnerText = "mdExplorerLink";
                        itemElement.Attributes.Append(htmlClass);
                    }
                }
            }
            catch (Exception ex)
            {
                // If link manipulation fails (e.g., due to fallback rendering), skip it
                // The content will still be displayed, just without the link enhancements
                _logger.LogWarning($"⚠️ [MdExplorer] Could not enhance links: {ex.Message}");
            }

            return doc1;
            }
            finally
            {
                if (isPlantuml && !readOnly)
                {
                    await _hubContext.Clients.Client(connectionId: connectionId).SendAsync("plantumlWorkStop", monitoredMd);
                }
            }
        }

        /// <param name="viewKind">"text" for a text file shown as source: the page scripts that edit a
        /// markdown document (paste an image, …) stay off there.</param>
        /// <param name="exportHead">For the static export: the page's scripts and styles listed one by one
        /// (<see cref="DocumentViewAssets"/>) instead of common.js, which loads them by itself.</param>
        private static void CreateHTMLBody(string resultToParse, XmlDocument doc1, string filePathSystem1, string connectionId, string projectPath = "", string theme = "light", string sourceHash = "", string viewKind = null, string exportHead = null)
        {
            var isDark = theme == "dark" || theme == "milan";
            var html = doc1.CreateElement("html");
            var htmlStyle = doc1.CreateAttribute("style");
            htmlStyle.Value = "overflow: auto; height: auto; min-height: 100%;";
            html.Attributes.Append(htmlStyle);

            doc1.AppendChild(html);
            var head = doc1.CreateElement("head");

            // Script e stili della pagina si chiedono con la loro versione: il browser li tiene finché non cambiano
            // (StaticAssetVersion). Non nell'esportazione statica, che i suoi file li copia e li riscrive da sé.
            string Versioned(string path) => exportHead == null ? MdExplorer.Utilities.StaticAssetVersion.Url(path) : path;

            var link2 = doc1.CreateElement("script");
            var link = doc1.CreateElement("link");
            var linkHref = doc1.CreateAttribute("href");
            var linkRel = doc1.CreateAttribute("rel");
            linkHref.Value = Versioned("/MdCustomCSS.css");
            linkRel.Value = "stylesheet";
            link.Attributes.Append(linkHref);
            link.Attributes.Append(linkRel);
            head.AppendChild(link);


            html.AppendChild(head);
            var body = doc1.CreateElement("body");
            var BodyId = doc1.CreateAttribute("Id");
            var ConnectionId = doc1.CreateAttribute("ConnectionId");
            var DocumentPath = doc1.CreateAttribute("DocumentPath");
            var ProjectPath = doc1.CreateAttribute("ProjectPath");
            var SourceHash = doc1.CreateAttribute("data-mde-source-hash");
            var bodyStyle = doc1.CreateAttribute("style");
            bodyStyle.Value = "overflow: visible; height: auto; min-height: 100vh; margin: 0; padding: 0;";
            BodyId.Value = "MdBody";
            ConnectionId.Value = connectionId;
            DocumentPath.Value = filePathSystem1;
            ProjectPath.Value = projectPath ?? "";
            SourceHash.Value = sourceHash ?? "";
            body.Attributes.Append(BodyId);
            body.Attributes.Append(ConnectionId);
            body.Attributes.Append(DocumentPath);
            body.Attributes.Append(ProjectPath);
            body.Attributes.Append(SourceHash);
            if (!string.IsNullOrEmpty(viewKind))
            {
                var view = doc1.CreateAttribute("data-mde-view");
                view.Value = viewKind;
                body.Attributes.Append(view);
            }
            body.Attributes.Append(bodyStyle);
            if (isDark)
            {
                var bodyClass = doc1.CreateAttribute("class");
                bodyClass.Value = "dark-theme";
                body.Attributes.Append(bodyClass);
            }
            html.AppendChild(body);

            var darkThemeLink = isDark ? $@"<link rel=""stylesheet"" href=""{Versioned("/dark-theme.css")}"" />" : "";
            var scripts = exportHead ?? $@"<script src=""{Versioned("/common.js")}""></script>";
            head.InnerXml = $@"
            <link rel=""stylesheet"" href=""{Versioned("/common.css")}"" />
            {darkThemeLink}
            {scripts}";

            try
            {
                body.InnerXml += resultToParse;
            }
            catch (XmlException ex)
            {
                // GitHub-flavored markdown may generate HTML that is not well-formed XML
                // Use string-based HTML construction as fallback
                System.Diagnostics.Debug.WriteLine($"XmlException in CreateHTMLBody: {ex.Message}");
                System.Diagnostics.Debug.WriteLine("Using string-based HTML construction as fallback");

                // Build complete HTML document as string
                var darkClass = isDark ? @" class=""dark-theme""" : "";
                var viewAttribute = string.IsNullOrEmpty(viewKind) ? "" : $@" data-mde-view=""{viewKind}""";
                var darkLink = isDark ? $@"<link rel=""stylesheet"" href=""{Versioned("/dark-theme.css")}"" />" : "";
                var htmlString = $@"<html style=""overflow: auto; height: auto; min-height: 100%;"">
<head>
    <link href=""{Versioned("/MdCustomCSS.css")}"" rel=""stylesheet"" />
    <link rel=""stylesheet"" href=""{Versioned("/common.css")}"" />
    {darkLink}
    {exportHead ?? $@"<script src=""{Versioned("/common.js")}""></script>"}
</head>
<body Id=""MdBody"" ConnectionId=""{connectionId}"" DocumentPath=""{filePathSystem1}"" ProjectPath=""{projectPath}"" data-mde-source-hash=""{sourceHash}""{viewAttribute}{darkClass} style=""overflow: visible; height: auto; min-height: 100vh; margin: 0; padding: 0;"">
{resultToParse}
</body>
</html>";

                // Load the complete HTML string into the XmlDocument
                // This will be used as a string, not parsed as XML
                doc1.LoadXml("<root></root>"); // Reset document
                doc1.PreserveWhitespace = true;

                // Store the HTML string in a special marker that will be handled differently
                var root = doc1.DocumentElement;
                root.SetAttribute("_html_fallback", "true");
                root.InnerText = htmlString;
            }
        }

       

        private string AddButtonOnLowerBar(string functionJs, string image, string Id, string cssClass = "mdeLowerBarButton")
        {
            try
            {
                var doc1 = new XmlDocument();
                var body = doc1.CreateElement("div");
                var a = doc1.CreateElement("a");
                var aAtt = doc1.CreateAttribute("onClick");
                var aAtt3 = doc1.CreateAttribute("class");
                aAtt3.Value = cssClass;
                body.Attributes.Append(aAtt3);
                a.Attributes.Append(aAtt);
                aAtt.Value = functionJs;
                var imgEl = doc1.CreateElement("img");
                a.AppendChild(imgEl);
                var srcImg = doc1.CreateAttribute("src");
                var id = doc1.CreateAttribute("id");
                srcImg.Value = image;
                id.Value = Id;
                imgEl.Attributes.Append(srcImg);
                imgEl.Attributes.Append(id);
                body.AppendChild(a);
                return body.OuterXml;
            }
            catch (Exception ex)
            {
                _logger.LogWarning($"⚠️ [MdExplorer] Could not create button {Id}: {ex.Message}");
                // Return a simple HTML fallback
                return $"<div class=\"{cssClass}\"><a onclick=\"{functionJs}\"><img src=\"{image}\" id=\"{Id}\" /></a></div>";
            }
        }

        private string AddButtonTextOnVerticalBar(string onClickJs, string text, string Id)
        {
            try
            {
                var doc1 = new XmlDocument();
                var body = doc1.CreateElement("div");
                var a = doc1.CreateElement("div");
                a.InnerText = text;
                var attClick = doc1.CreateAttribute("onClick");
                attClick.Value = onClickJs;
                var attStyle = doc1.CreateAttribute("style");
                attStyle.Value = "cursor: pointer";
                var attId = doc1.CreateAttribute("id");
                attId.Value = Id;
                a.Attributes.Append(attClick);
                a.Attributes.Append(attStyle);
                a.Attributes.Append(attId);
                body.AppendChild(a);
                return body.OuterXml;
            }
            catch (Exception ex)
            {
                _logger.LogWarning($"⚠️ [MdExplorer] Could not create text button {Id}: {ex.Message}");
                return $"<div><div onclick=\"{onClickJs}\" style=\"cursor: pointer\" id=\"{Id}\">{text}</div></div>";
            }
        }

        /// <summary>
        /// Builds an HTML error page when Markdown rendering fails.
        /// Shows the error details and a copyable AI prompt to help fix the source file.
        /// </summary>
        private static string BuildMarkdownRenderingErrorHtml(string fullPathFile, string markdownSource, Exception ex)
        {
            var fileName = Path.GetFileName(fullPathFile);
            var errorType = ex.GetType().Name;
            var errorMessage = System.Security.SecurityElement.Escape(ex.Message);

            // Identify lines that may be problematic (very long lines, or lines with complex nesting)
            var lines = markdownSource.Split('\n');
            var suspectLines = new StringBuilder();
            for (int i = 0; i < lines.Length; i++)
            {
                var line = lines[i];
                // Flag lines that are very long (likely complex table rows) or contain unescaped backticks inside tables
                if (line.TrimStart().StartsWith("|") && line.Length > 300)
                {
                    suspectLines.AppendLine($"  - Line {i + 1} ({line.Length} chars): table row with complex content");
                }
            }

            var suspectSection = suspectLines.Length > 0
                ? $"<h3>Suspect lines</h3><pre>{System.Security.SecurityElement.Escape(suspectLines.ToString())}</pre>"
                : "";

            // Build a copyable prompt for the AI
            var aiPrompt = $@"The file ""{fileName}"" cannot be rendered by MdExplorer due to a Markdown parsing error.

Error: {ex.Message}

{(suspectLines.Length > 0 ? "Suspect lines:\n" + suspectLines.ToString() : "")}
Please fix the Markdown source so that it can be parsed correctly. Common causes:
- Triple backticks (```) inside table cells create deeply nested inline elements. Escape them as \`\`\` or replace with descriptive text like ""triple backtick"".
- Very long table rows with mixed formatting (bold, code, links) can exceed parser nesting limits.
- Unbalanced formatting markers (*, **, `) inside table cells.

Keep the content and meaning identical — only fix the Markdown syntax.";

            var escapedPrompt = System.Security.SecurityElement.Escape(aiPrompt)
                .Replace("\n", "&#10;")
                .Replace("\r", "");

            var escapedPromptForJs = aiPrompt
                .Replace("\\", "\\\\")
                .Replace("\"", "\\\"")
                .Replace("\n", "\\n")
                .Replace("\r", "");

            return $@"
<div style=""font-family: -apple-system, BlinkMacSystemFont, 'Segoe UI', Roboto, sans-serif;
            max-width: 800px; margin: 40px auto; padding: 20px;"">

    <div style=""background: #fff3cd; border: 1px solid #ffc107; border-radius: 8px; padding: 20px; margin-bottom: 20px;"">
        <h2 style=""margin-top: 0; color: #856404;"">&#9888; Markdown rendering failed</h2>
        <p style=""color: #856404; margin-bottom: 0;"">
            The file <strong>{System.Security.SecurityElement.Escape(fileName)}</strong> could not be rendered.
        </p>
    </div>

    <div style=""background: #f8f9fa; border: 1px solid #dee2e6; border-radius: 8px; padding: 20px; margin-bottom: 20px;"">
        <h3 style=""margin-top: 0;"">Error details</h3>
        <p><strong>Type:</strong> {errorType}</p>
        <p><strong>Message:</strong> {errorMessage}</p>
        <p><strong>File:</strong> <code>{System.Security.SecurityElement.Escape(fullPathFile)}</code></p>
        {suspectSection}
    </div>

    <div style=""background: #e7f3ff; border: 1px solid #b6d4fe; border-radius: 8px; padding: 20px; margin-bottom: 20px;"">
        <h3 style=""margin-top: 0; color: #0a58ca;"">&#129302; AI Fix Prompt</h3>
        <p style=""color: #0a58ca;"">Copy the text below and paste it to your AI assistant to get the file fixed:</p>
        <textarea id=""aiPromptText"" readonly
                  style=""width: 100%; height: 200px; font-family: monospace; font-size: 13px;
                         padding: 12px; border: 1px solid #b6d4fe; border-radius: 4px;
                         background: #ffffff; resize: vertical;""
        >{escapedPrompt}</textarea>
        <br />
        <button onclick=""navigator.clipboard.writeText(document.getElementById('aiPromptText').value).then(function(){{ var b=event.target; b.textContent='Copied!'; setTimeout(function(){{ b.textContent='Copy to clipboard'; }}, 2000); }});""
                style=""margin-top: 10px; padding: 8px 20px; background: #0a58ca; color: white;
                       border: none; border-radius: 4px; cursor: pointer; font-size: 14px;"">
            Copy to clipboard
        </button>
    </div>

</div>";
        }

    }


}
