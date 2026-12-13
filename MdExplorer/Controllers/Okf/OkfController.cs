using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MdExplorer.Features.Okf;
using MdExplorer.Features.Services;
using MdExplorer.Service.Services;
using MdExplorer.Services;
using Microsoft.AspNetCore.Mvc;

namespace MdExplorer.Controllers.Okf
{
    /// <summary>
    /// La verifica di conformità di un progetto a OKF v0.2 (sprint docs-internal/Sprints/2026-12-13-Progetti-Conformi-A-OKF.md,
    /// F0): di sola lettura. Il confine del pacchetto è tutto il progetto, escluse le cartelle che iniziano con un punto e
    /// quelle che il progetto esclude (<see cref="FoldersIgnoreService"/>). La usa lo strumento MCP <c>okf_check</c>.
    /// </summary>
    [ApiController]
    [Route("api/okf")]
    public class OkfController : ControllerBase
    {
        private readonly FoldersIgnoreService _foldersIgnore;
        private readonly IProjectMetadataService _projectMetadata;
        private readonly MdExplorer.Services.FileSystemWatcherManager.IFileSystemWatcherManager _watchers;

        public OkfController(FoldersIgnoreService foldersIgnore, IProjectMetadataService projectMetadata,
            MdExplorer.Services.FileSystemWatcherManager.IFileSystemWatcherManager watchers = null)
        {
            _foldersIgnore = foldersIgnore;
            _projectMetadata = projectMetadata;
            _watchers = watchers;
        }

        /// <summary>Il gruppo <c>okf:</c> di <c>.development.yml</c>: attivo per il team, e se il progetto è nato OKF.</summary>
        [HttpGet("settings")]
        public IActionResult Settings([FromQuery] string projectPath)
        {
            if (string.IsNullOrWhiteSpace(projectPath))
                return BadRequest(new { error = UiText.Say("projectPath è obbligatorio.", "projectPath is required.") });
            var okf = _projectMetadata.GetOkf(projectPath);
            return Ok(new { enabled = okf?.Enabled == true, native = okf?.Native == true, migrated = okf?.Migrated == true });
        }

        [HttpPost("settings")]
        public IActionResult SetSettings([FromQuery] string projectPath, [FromBody] OkfSettingsRequest request)
        {
            if (string.IsNullOrWhiteSpace(projectPath))
                return BadRequest(new { error = UiText.Say("projectPath è obbligatorio.", "projectPath is required.") });
            try
            {
                var saved = _projectMetadata.SetOkfEnabled(projectPath, request?.Enabled == true);
                return Ok(new { enabled = saved.Enabled, native = saved.Native, migrated = saved.Migrated });
            }
            catch (Exception ex) when (ex is InvalidOperationException or IOException)
            {
                // Anche il gruppo spento perché .development.yml è di un MDE più nuovo (DevelopmentConfigOffException).
                return Conflict(new { message = ex.Message, error = ex.Message });
            }
        }

        public class OkfSettingsRequest
        {
            public bool Enabled { get; set; }
        }

        /// <param name="projectPath">La cartella del progetto, percorso assoluto.</param>
        /// <param name="max">Quanti documenti non conformi e quante segnalazioni elencare; 0 = tutti.</param>
        /// <summary>
        /// La prova a secco della migrazione (F2): quanti documenti porterebbero le chiavi di MDE sotto <c>mde:</c>, quali
        /// chiavi, e quali documenti non si possono spostare da soli, con il motivo. Non scrive nulla.
        /// </summary>
        [HttpGet("migration/preview")]
        public IActionResult MigrationPreview([FromQuery] string projectPath, [FromQuery] int max = 0)
        {
            if (string.IsNullOrWhiteSpace(projectPath))
                return BadRequest(new { error = UiText.Say("projectPath è obbligatorio.", "projectPath is required.") });
            var root = projectPath.Trim().TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            if (!Directory.Exists(root))
                return BadRequest(new { error = UiText.Say($"La cartella «{root}» non esiste.", $"The folder «{root}» does not exist.") });

            var plan = OkfMigration.Plan(
                OkfConformance.BundleFiles(root, folder => _foldersIgnore.ShouldIgnoreFolderForProject(folder, root)));
            var toMigrate = plan.ToMigrate.ToList();
            var refused = plan.Refused.ToList();
            return Ok(new
            {
                documents = plan.Items.Count,
                toMigrate = toMigrate.Count,
                unchanged = plan.Unchanged,
                repaired = toMigrate.Count(i => i.Result.RepairedLines.Count > 0),
                addedTypes = toMigrate.Where(i => i.Result.AddedType != null).GroupBy(i => i.Result.AddedType, StringComparer.Ordinal)
                    .OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal).Select(g => new { type = g.Key, documents = g.Count() }),
                movedKeys = plan.MovedKeys.Select(k => new { key = k.Key, documents = k.Documents }),
                files = (max > 0 ? toMigrate.Take(max) : toMigrate).Select(i => new { path = i.Path, keys = i.Result.MovedKeys }),
                refused = (max > 0 ? refused.Take(max) : refused).Select(i => new { path = i.Path, reason = i.Result.Reason }),
                refusedTotal = refused.Count,
            });
        }

        /// <summary>
        /// La migrazione del progetto (F2c): scrive nei documenti, su un ramo nuovo e in una sola registrazione, solo se non
        /// ci sono modifiche in sospeso. O tutti i documenti o nessuno. Non pubblica il ramo.
        /// </summary>
        [HttpPost("migration/apply")]
        public IActionResult MigrationApply([FromQuery] string projectPath, [FromQuery] string connectionId = null)
        {
            if (string.IsNullOrWhiteSpace(projectPath))
                return BadRequest(new { error = UiText.Say("projectPath è obbligatorio.", "projectPath is required.") });
            var root = projectPath.Trim().TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            if (!Directory.Exists(root))
                return BadRequest(new { error = UiText.Say($"La cartella «{root}» non esiste.", $"The folder «{root}» does not exist.") });

            // Tanti file cambiano insieme: l'osservatore dei file resta fermo, come nel cambio di ramo.
            var guarded = !string.IsNullOrEmpty(connectionId) && _watchers != null && _watchers.SetWatcherEnabled(connectionId, false);
            MdExplorer.Services.Okf.OkfProjectMigrationResult result;
            try
            {
                result = MdExplorer.Services.Okf.OkfProjectMigration.Apply(root,
                    folder => _foldersIgnore.ShouldIgnoreFolderForProject(folder, root), _projectMetadata, DateTime.Now);
            }
            finally
            {
                if (guarded) _watchers.SetWatcherEnabled(connectionId, true);
            }

            var body = new
            {
                migrated = result.Migrated,
                nothingToDo = result.NothingToDo,
                error = result.Error,
                details = result.Details,
                branch = result.Branch,
                previousBranch = result.PreviousBranch,
                commit = result.Commit,
                documents = result.Documents,
                repaired = result.Repaired,
                addedTypes = result.AddedTypes.Select(a => new { type = a.Type, documents = a.Documents }),
                outsideRepository = result.OutsideRepository,
            };
            return result.Error != null ? Conflict(body) : Ok(body);
        }

        [HttpGet("check")]
        public IActionResult Check([FromQuery] string projectPath, [FromQuery] int max = 0)
        {
            if (string.IsNullOrWhiteSpace(projectPath))
                return BadRequest(new { error = UiText.Say("projectPath è obbligatorio.", "projectPath is required.") });
            var root = projectPath.Trim().TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            if (!Directory.Exists(root))
                return BadRequest(new { error = UiText.Say($"La cartella «{root}» non esiste.", $"The folder «{root}» does not exist.") });

            var report = OkfConformance.Check(
                OkfConformance.BundleFiles(root, folder => _foldersIgnore.ShouldIgnoreFolderForProject(folder, root)));

            var notConformant = report.Documents.Where(d => d.State != OkfDocumentState.Conformant).ToList();
            return Ok(new
            {
                okfVersion = "0.2",
                conformant = report.IsConformant,
                documents = report.Documents.Count,
                counts = new
                {
                    conformant = report.Count(OkfDocumentState.Conformant),
                    missingType = report.Count(OkfDocumentState.MissingType),
                    unreadableFrontMatter = report.Count(OkfDocumentState.UnreadableFrontMatter),
                    noFrontMatter = report.Count(OkfDocumentState.NoFrontMatter),
                },
                types = report.Documents.Where(d => d.Type != null)
                    .GroupBy(d => d.Type, StringComparer.Ordinal)
                    .OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal)
                    .Select(g => new { type = g.Key, documents = g.Count() }),
                notConformant = (max > 0 ? notConformant.Take(max) : notConformant)
                    .Select(d => new { path = d.Path, state = d.State.ToString(), detail = d.Detail }),
                notConformantTotal = notConformant.Count,
                findings = (max > 0 ? report.Findings.Take(max) : report.Findings)
                    .Select(f => new { path = f.Path, kind = f.Kind.ToString(), warning = f.IsWarning, message = f.Message }),
                findingsTotal = report.Findings.Count,
            });
        }

        /// <summary>
        /// Le etichette della fascia sopra il documento aperto (F4): sola lettura dei metadati, in ogni progetto. Non scrive
        /// nulla, nemmeno i metadati che l'apertura delle impostazioni del documento genera a chi non li ha.
        /// </summary>
        [HttpGet("labels")]
        public IActionResult Labels([FromQuery] string projectPath, [FromQuery] string path)
        {
            if (string.IsNullOrWhiteSpace(projectPath) || !Directory.Exists(projectPath)) return BadRequest(new { error = "projectPath" });
            var root = Path.GetFullPath(projectPath);
            var relative = (path ?? string.Empty).Replace('\\', '/').TrimStart('/');
            var empty = Array.Empty<MdExplorer.Features.Okf.DocumentLabel>();
            if (relative.Length == 0 || !relative.EndsWith(".md", StringComparison.OrdinalIgnoreCase)) return Ok(new { labels = empty });
            var full = Path.GetFullPath(Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar)));
            if (!full.StartsWith(root.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar, StringComparison.Ordinal))
                return BadRequest(new { error = "path" });
            if (!System.IO.File.Exists(full)) return Ok(new { labels = empty });
            // Fuori dal confine del pacchetto (cartelle con il punto, cartelle escluse) il documento non è un documento OKF:
            // la verifica e la migrazione non lo guardano, e la fascia non lo segnala come «senza type».
            var okfOn = _projectMetadata.GetOkf(root)?.Enabled == true
                && OkfConformance.IsInBundle(root, relative, folder => _foldersIgnore.ShouldIgnoreFolderForProject(folder, root));
            return Ok(new { labels = MdExplorer.Features.Okf.DocumentLabels.For(relative, System.IO.File.ReadAllText(full), okfOn, DateTimeOffset.Now) });
        }

        /// <summary>Gli attributi OKF del documento (type, status, description, tags) e i tipi già usati nel progetto, per proporli.</summary>
        [HttpGet("document")]
        public IActionResult Document([FromQuery] string projectPath, [FromQuery] string path)
        {
            if (!TryResolve(projectPath, path, out var root, out _, out var full) || !System.IO.File.Exists(full)) return BadRequest(new { error = "path" });
            var attributes = MdExplorer.Features.Okf.OkfAttributesEditor.Read(System.IO.File.ReadAllText(full));
            var types = OkfConformance.Check(OkfConformance.BundleFiles(root, folder => _foldersIgnore.ShouldIgnoreFolderForProject(folder, root)))
                .Documents.Where(d => d.Type != null).GroupBy(d => d.Type).OrderByDescending(g => g.Count()).ThenBy(g => g.Key).Select(g => g.Key).ToList();
            return Ok(new { type = attributes.Type, status = attributes.Status, description = attributes.Description, tags = attributes.Tags, types });
        }

        public sealed class OkfDocumentRequest
        {
            public string? Path { get; set; }
            public string? Type { get; set; }
            public string? Status { get; set; }
            public string? Description { get; set; }
            public List<string>? Tags { get; set; }
        }

        /// <summary>Scrive gli attributi OKF nel documento: solo le righe di quelle chiavi, su richiesta dalla barra degli strumenti.</summary>
        [HttpPost("document")]
        public IActionResult SaveDocument([FromQuery] string projectPath, [FromBody] OkfDocumentRequest request)
        {
            if (!TryResolve(projectPath, request?.Path, out _, out _, out var full) || !System.IO.File.Exists(full)) return BadRequest(new { error = "path" });
            try
            {
                var bytes = System.IO.File.ReadAllBytes(full);
                var bom = bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF;
                var text = new System.Text.UTF8Encoding(false, true).GetString(bytes, bom ? 3 : 0, bytes.Length - (bom ? 3 : 0));
                var updated = MdExplorer.Features.Okf.OkfAttributesEditor.Write(text,
                    new MdExplorer.Features.Okf.OkfAttributes(request.Type, request.Status, request.Description, request.Tags ?? new List<string>()));
                if (updated != text) System.IO.File.WriteAllText(full, updated, new System.Text.UTF8Encoding(bom));
                return Ok(new { changed = updated != text });
            }
            catch (InvalidOperationException ex) { return Conflict(new { error = ex.Message }); }
            catch (System.Text.DecoderFallbackException) { return Conflict(new { error = MdExplorer.Features.Services.UiText.Say("Il documento non è in UTF-8.", "The document is not UTF-8.") }); }
        }

        // Il documento dentro il progetto: solo .md, mai fuori dalla cartella del progetto.
        private static bool TryResolve(string projectPath, string path, out string root, out string relative, out string full)
        {
            root = relative = full = null;
            if (string.IsNullOrWhiteSpace(projectPath) || !Directory.Exists(projectPath)) return false;
            root = System.IO.Path.GetFullPath(projectPath);
            relative = (path ?? string.Empty).Replace('\\', '/').TrimStart('/');
            if (relative.Length == 0 || !relative.EndsWith(".md", StringComparison.OrdinalIgnoreCase)) return false;
            full = System.IO.Path.GetFullPath(System.IO.Path.Combine(root, relative.Replace('/', System.IO.Path.DirectorySeparatorChar)));
            return full.StartsWith(root.TrimEnd(System.IO.Path.DirectorySeparatorChar) + System.IO.Path.DirectorySeparatorChar, StringComparison.Ordinal);
        }
    }
}
