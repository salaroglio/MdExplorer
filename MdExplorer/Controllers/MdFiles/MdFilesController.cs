using Ad.Tools.Dal.Abstractions.Interfaces;
using Ad.Tools.Dal.Extensions;
using DocumentFormat.OpenXml.Presentation;
using DocumentFormat.OpenXml.Vml.Spreadsheet;
using DocumentFormat.OpenXml.Wordprocessing;
using Markdig;
using MdExplorer;
using MdExplorer.Abstractions.DB;
using MdExplorer.Abstractions.Entities.EngineDB;
using MdExplorer.Abstractions.Entities.ProjectDB;
using MdExplorer.Abstractions.Entities.UserDB;
using MdExplorer.Abstractions.Interfaces;
using MdExplorer.Abstractions.Models;
using MdExplorer.Controllers;
using MdExplorer.Features.ActionLinkModifiers.Interfaces;
using MdExplorer.Features.Commands;
using MdExplorer.Features.ProjectBody;
using MdExplorer.Features.Refactoring;
using MdExplorer.Features.Refactoring.Analysis;
using MdExplorer.Features.Refactoring.Analysis.Interfaces;
using MdExplorer.Features.snippets;
using MdExplorer.Features.Utilities;
using MdExplorer.Features.Yaml.Interfaces;
using MdExplorer.Features.Yaml.Models;
using MdExplorer.Hubs;
using MdExplorer.Models;
using MdExplorer.Service;
using MdExplorer.Service.Controllers;
using MdExplorer.Service.Controllers.MdFiles;
using MdExplorer.Service.Controllers.MdFiles.Models;
using MdExplorer.Service.Controllers.MdFiles.ModelsDto;
using MdExplorer.Service.Models;
using MdExplorer.Service.Utilities;
using MdExplorer.Utilities;
using Microsoft.AspNetCore.Connections.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing.Template;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MySqlX.XDevAPI;
using Newtonsoft.Json.Linq;
using NHibernate.Criterion;
using NHibernate.Exceptions;
using NHibernate.Linq;
using NHibernate.Util;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using MdExplorer.Features.Services.SourceMapping;
using MdExplorer.Features.Slides;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.IO.Compression;
using System.Web;
using MdExplorer.Utilities;
using static MdExplorer.Service.Controllers.RefactoringFilesController;
using static System.Net.WebRequestMethods;
using MdExplorer.Abstractions.Services;
using MdExplorer.Service.Services;
using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;
using MdExplorer.Services.DatabaseManager;
using MdExplorer.Services.FileSystemWatcherManager;
using MdExplorer.Services.IndexingPipeline;
using MdExplorer.Features.Services;
using MdExplorer.Features.Services.AI;

namespace MdExplorer.Service.Controllers.MdFiles
{
    [ApiController]
    [Route("api/mdfiles/{action}")]
    public class MdFilesController : MdControllerBase<MdFilesController>
    {


        private readonly IHelper _helper;

        private readonly IGoodMdRule<FileInfoNode>[] _goodRules;
        private readonly IProjectDB _projectDB;
        private readonly ISnippet<DictionarySnippetParam>[] _snippets;
        private readonly ProjectBodyEngine _projectBodyEngine;
        private readonly IYamlParser<MdExplorerDocumentDescriptor> _yamlDocumentManager;
        private readonly IYamlDefaultGenerator _yamlDefaultGenerator;
        private readonly RefactoringManager _refactoringManager;
        private readonly ProcessUtil _visualStudioCode;
        private readonly IMdIgnoreService _mdIgnoreService;
        private readonly FoldersIgnoreService _foldersIgnoreService;
        private readonly IServiceScopeFactory _serviceScopeFactory;
        private readonly IModelDownloadService _downloadService;
        private readonly IEmbeddingService _embeddingService;
        private readonly IMarkdownChunkingService _chunkingService;
        private readonly IVectorSearchService _vectorSearchService;
        private readonly IIndexingPipelineService _indexingPipelineService;
        private readonly ITextIndexingService _textIndexingService;


        public MdFilesController(
            IOptions<MdExplorerAppSettings> options,
            ILogger<MdFilesController> logger,
            IEngineDB engineDB,
            IWorkLink[] getModifiers,
            IHelper helper,
            IUserSettingsDB userSettingsDB,
            IHubContext<MonitorMDHub> hubContext,
            IGoodMdRule<FileInfoNode>[] GoodRules,
            IProjectDB projectDB,
            ICommandRunnerHtml commandRunner,

            ISnippet<DictionarySnippetParam>[] snippets,
            ProjectBodyEngine projectBodyEngine,
            IYamlParser<MdExplorerDocumentDescriptor> yamlDocumentManager,
            IYamlDefaultGenerator yamlDefaultGenerator,
        RefactoringManager refactoringManager,
        ProcessUtil visualStudioCode,
        IMdIgnoreService mdIgnoreService,
        FoldersIgnoreService foldersIgnoreService,
        IServiceScopeFactory serviceScopeFactory,
        IDatabaseManager databaseManager = null,
        IFileSystemWatcherManager fileSystemWatcherManager = null,
        IModelDownloadService downloadService = null,
        IEmbeddingService embeddingService = null,
        IMarkdownChunkingService chunkingService = null,
        IVectorSearchService vectorSearchService = null,
        IIndexingPipelineService indexingPipelineService = null,
        ITextIndexingService textIndexingService = null
            ) : base(logger, options, hubContext, userSettingsDB, engineDB, commandRunner, getModifiers, helper, databaseManager, fileSystemWatcherManager)
        {

            _goodRules = GoodRules;
            _projectDB = projectDB;
            _snippets = snippets;
            _projectBodyEngine = projectBodyEngine;
            _yamlDocumentManager = yamlDocumentManager;
            _yamlDefaultGenerator = yamlDefaultGenerator;
            _refactoringManager = refactoringManager;
            _visualStudioCode = visualStudioCode;
            _mdIgnoreService = mdIgnoreService;
            _foldersIgnoreService = foldersIgnoreService;
            _serviceScopeFactory = serviceScopeFactory;
            _downloadService = downloadService;
            _embeddingService = embeddingService;
            _chunkingService = chunkingService;
            _vectorSearchService = vectorSearchService;
            _indexingPipelineService = indexingPipelineService;
            _textIndexingService = textIndexingService;
        }

        [HttpGet]
        public IActionResult GetDocumentSettings([FromQuery] string fullPath)
        {
            var text = System.IO.File.ReadAllText(fullPath);
            var document = _yamlDocumentManager.GetDescriptor(text);

            // Se YAML mancante o incompleto, generalo e salvalo (on-demand)
            if (document == null || document.WordSection == null)
            {
                _logger.LogInformation($"[GetDocumentSettings] YAML mancante per: {fullPath}, generazione automatica...");

                var defaultYaml = _yamlDefaultGenerator.GenerateDefaultYaml(GetProjectPath());
                var updatedContent = defaultYaml + text;
                // F3 di OKF: in un progetto nato OKF o migrato anche questi metadati nascono nella forma nuova.
                updatedContent = MdExplorer.Services.Okf.OkfNewDocument.Shape(
                    HttpContext.RequestServices.GetService(typeof(MdExplorer.Services.IProjectMetadataService)) as MdExplorer.Services.IProjectMetadataService,
                    GetProjectPath(), System.IO.Path.GetRelativePath(GetProjectPath(), fullPath), updatedContent);

                // Disabilita FileSystemWatcher durante la scrittura
                SetFileSystemWatcherEnabled(false);
                try
                {
                    System.IO.File.WriteAllText(fullPath, updatedContent);
                    _logger.LogInformation($"[GetDocumentSettings] YAML auto-generato per: {fullPath}");
                }
                finally
                {
                    SetFileSystemWatcherEnabled(true);
                }

                // Rileggi il documento con YAML aggiunto
                document = _yamlDocumentManager.GetDescriptor(updatedContent);
                text = updatedContent;
            }

            var (engine, _) = MdExplorer.Features.Commands.PlantumlEngineChoice.Read(text);
            document.PlantumlEngine = MdExplorer.Features.Commands.PlantumlEngineChoice.Name(engine);
            return Ok(document);
        }

        [HttpPost]
        public IActionResult SetNumberedImage([FromBody] SetNumberedImageRequest data)
        {
            return Ok(data);
        }

        [HttpPost]
        public IActionResult CreateSnapshot([FromBody] CreateSnapshtoRequest data)
        {
            return Ok(data);
        }

        /// <summary>
        /// MdLink:
        /// </summary>
        /// <param name="mdFile"></param>
        /// <returns></returns>
        [HttpPost]
        public IActionResult OpenFileInApplication([FromBody] OpenFileInApplicationcs data)
        {
            var fullpath = HttpUtility.UrlDecode(data.FullPath).Replace('/', Path.DirectorySeparatorChar);
            fullpath = CrossPlatformPath.NormalizePath(fullpath);

            // Check if file exists before trying to open it
            if (!System.IO.File.Exists(fullpath))
            {
                _logger.LogWarning($"[OpenFileInApplication] File not found: {fullpath}");
                return NotFound(new { error = "File not found", path = fullpath });
            }

            // Open file with default application
            CrossPlatformProcess.OpenFile(fullpath);
            _hubContext.Clients.Client(connectionId: data.ConnectionId).SendAsync("openingApplication", Path.GetFileName(fullpath)).Wait();
            return Ok(new { message = "done" });
        }

        [HttpPost]
        public IActionResult OpenUrlInBrowser([FromBody] OpenUrlInBrowserRequest data)
        {
            if (string.IsNullOrEmpty(data?.Url))
                return BadRequest(new { error = "URL is required" });

            CrossPlatformProcess.OpenUrl(data.Url);
            return Ok(new { message = "done" });
        }

        /// <summary>Un documento solo: è lo spostamento di più documenti con un elenco di uno.</summary>
        [HttpPost]
        public IActionResult MoveMdFile([FromBody] RequestMoveMdFile requestMoveMdFile)
        {
            if (string.IsNullOrEmpty(requestMoveMdFile?.SourceRelativePath) || string.IsNullOrEmpty(requestMoveMdFile.DestinationPath))
                return BadRequest(new { error = "Invalid request data" });
            return MoveMdFiles(new RequestMoveMdFiles
            {
                SourceRelativePaths = new List<string> { requestMoveMdFile.SourceRelativePath },
                DestinationPath = requestMoveMdFile.DestinationPath,
            });
        }

        /// <summary>
        /// Sposta i documenti scelti nell'albero (sprint 2026-11-25-Spostamento-File-E-Link): prima si controlla TUTTO
        /// l'elenco, e con un solo problema (file che manca, fuori dal progetto, nome già presente nell'arrivo o ripetuto
        /// nella scelta) non si sposta niente. Poi un documento alla volta, ognuno con il ricalcolo dei link: in quest'ordine
        /// anche i link fra i documenti spostati restano giusti. Niente sovrascritture: prima <c>File.Move(…, true)</c>
        /// cancellava in silenzio un documento con lo stesso nome nella cartella di arrivo.
        /// </summary>
        [HttpPost]
        public IActionResult MoveMdFiles([FromBody] RequestMoveMdFiles request)
        {
            if (request?.SourceRelativePaths == null || request.SourceRelativePaths.Count == 0 || string.IsNullOrEmpty(request.DestinationPath))
                return BadRequest(new { error = "Invalid request data" });

            var projectBasePath = GetProjectPath();
            var plan = MdExplorer.Features.Refactoring.DocumentMovePlanner.Plan(projectBasePath, request.SourceRelativePaths, request.DestinationPath);
            if (plan.Refusal != null)
            {
                _logger.LogWarning("[MoveMdFiles] Rifiutato: {Why}", plan.Refusal);
                return Conflict(new { error = plan.Refusal });
            }

            var moved = new List<object>();
            var carried = new List<object>();
            var done = new List<MdExplorer.Features.Agents.Workflow.ProjectMove>();
            var workflows = LocateWorkflows(projectBasePath);
            SetFileSystemWatcherEnabled(false);
            try
            {
                var documents = plan.Moves.Where(m => !m.IsFolder).ToList();
                foreach (var move in plan.Moves)
                {
                    if (move.IsFolder) MoveOneFolder(projectBasePath, move.From, move.To);
                    else carried.AddRange(MoveOneDocument(projectBasePath, move.From, move.To, documents)
                        .Select(c => new { from = c.From, to = c.To }));
                    moved.Add(new { from = move.From, to = move.To });
                    done.Add(ProjectMoveOf(projectBasePath, move.From, move.To, move.IsFolder));
                }
                _logger.LogInformation("[MoveMdFiles] Spostati {Moved}, saltati {Skipped}, file di assets portati {Carried}",
                    moved.Count, plan.Skipped.Count, carried.Count);
                var workflowDocs = FollowWorkflows(projectBasePath, workflows, done);
                return Ok(new { message = "done", moved, skipped = plan.Skipped, carried, workflowDocs });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "[MoveMdFiles] Errore dopo {Moved} documenti spostati", moved.Count);
                var notMoved = plan.Moves.Skip(moved.Count).Select(m => m.From).ToList();
                try { FollowWorkflows(projectBasePath, workflows, done); }
                catch (Exception wfEx) { _logger.LogError(wfEx, "[MoveMdFiles] elenco dei workflow non aggiornato"); }
                return StatusCode(500, new
                {
                    error = MdExplorer.Features.Services.UiText.Say(
                        $"Spostamento interrotto: {ex.Message}. Spostati {moved.Count}, non spostati {notMoved.Count}.",
                        $"Move interrupted: {ex.Message}. Moved {moved.Count}, not moved {notMoved.Count}."),
                    moved, notMoved,
                });
            }
            finally
            {
                SetFileSystemWatcherEnabled(true);
            }
        }

        /// <summary>
        /// Rinomina un documento o una cartella (sprint 2026-11-25-Spostamento-File-E-Link): uno spostamento nello stesso
        /// posto con un altro nome, quindi gli stessi link ricalcolati, lo stesso indice, nessuna sovrascrittura. Lo usano il «Rinomina»
        /// dell'albero e la finestra delle regole (nome del file come il titolo); la risposta ha anche la forma che quella
        /// finestra usava (vecchio <c>refactoringfiles/RenameFileName</c>).
        /// </summary>
        [HttpPost]
        public IActionResult RenameMdFile([FromBody] RequestRenameMdFile request)
        {
            if (string.IsNullOrEmpty(request?.SourcePath)) return BadRequest(new { error = "Invalid request data" });
            var projectBasePath = GetProjectPath();
            var plan = MdExplorer.Features.Refactoring.DocumentMovePlanner.PlanRename(projectBasePath, request.SourcePath, request.NewName);
            if (plan.Refusal != null) return Conflict(new { error = plan.Refusal });

            var move = plan.Moves[0];
            var workflows = LocateWorkflows(projectBasePath);
            IReadOnlyList<string> workflowDocs;
            SetFileSystemWatcherEnabled(false);
            try
            {
                if (move.IsFolder) MoveOneFolder(projectBasePath, move.From, move.To);
                else MoveOneDocument(projectBasePath, move.From, move.To, plan.Moves);
                workflowDocs = FollowWorkflows(projectBasePath, workflows, new[] { ProjectMoveOf(projectBasePath, move.From, move.To, move.IsFolder) });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "[RenameMdFile] {From} → {To}", move.From, move.To);
                return StatusCode(500, new { error = ex.Message });
            }
            finally { SetFileSystemWatcherEnabled(true); }

            var relativeDir = Path.GetDirectoryName(Path.GetRelativePath(projectBasePath, move.From)) ?? string.Empty;
            return Ok(new
            {
                oldName = Path.GetFileName(move.From),
                newName = Path.GetFileName(move.To),
                oldPath = move.From,
                newPath = move.To,
                oldLevel = request.Level,
                newLevel = request.Level,
                relativePath = Path.DirectorySeparatorChar + relativeDir,
                isFolder = move.IsFolder,
                workflowDocs,
            });
        }

        private MdExplorer.Services.IProjectMetadataService Metadata =>
            HttpContext?.RequestServices?.GetService(typeof(MdExplorer.Services.IProjectMetadataService)) as MdExplorer.Services.IProjectMetadataService;

        private static MdExplorer.Features.Agents.Workflow.ProjectMove ProjectMoveOf(string root, string from, string to, bool isFolder) =>
            new(Path.GetRelativePath(root, from).Replace('\\', '/'), Path.GetRelativePath(root, to).Replace('\\', '/'), isFolder);

        /// <summary>I workflow del progetto e i loro JSON, letti prima di spostare (null se il progetto non ne ha).</summary>
        private IReadOnlyDictionary<string, string> LocateWorkflows(string root)
        {
            var docs = Metadata?.GetAgentCity(root)?.WorkflowDocs;
            if (docs is not { Count: > 0 }) return null;
            return MdExplorer.Features.Agents.Workflow.WorkflowDocsFollow.Locate(MdExplorer.Features.Agents.Workflow.ProjectFiles.Disk(root), docs);
        }

        /// <summary>
        /// 09/12/2026: dopo uno spostamento o una rinomina, l'elenco dei workflow (.development.yml) e il «workflow:» dei
        /// documenti seguono i file. Restituisce le righe nuove dell'elenco, per dirlo alla persona.
        /// </summary>
        private IReadOnlyList<string> FollowWorkflows(string root, IReadOnlyDictionary<string, string> located, IReadOnlyList<MdExplorer.Features.Agents.Workflow.ProjectMove> done)
        {
            if (located == null || done.Count == 0) return Array.Empty<string>();
            var follows = MdExplorer.Features.Agents.Workflow.WorkflowDocsFollow.Plan(located, done);
            if (follows.Count == 0) return Array.Empty<string>();
            foreach (var f in follows.Where(f => f.NewWorkflowValue != null))
            {
                var full = Path.Combine(root, f.NewEntry.Replace('/', Path.DirectorySeparatorChar));
                var text = System.IO.File.ReadAllText(full);
                System.IO.File.WriteAllText(full, MdExplorer.Features.Agents.Workflow.WorkflowDocsFollow.WithWorkflowValue(text, f.NewWorkflowValue));
            }
            var city = Metadata.GetAgentCity(root);
            city.WorkflowDocs = city.WorkflowDocs.Select(d => follows.FirstOrDefault(f => f.OldEntry == d)?.NewEntry ?? d).ToList();
            Metadata.SetAgentCity(root, city);
            _logger.LogInformation("[MdFiles] workflow spostati: {Docs}", string.Join(", ", follows.Select(f => $"{f.OldEntry} → {f.NewEntry}")));
            return follows.Select(f => f.NewEntry).ToList();
        }

        /// <summary>
        /// Una cartella intera: sul disco, poi i link (dei documenti dentro verso fuori, e degli altri verso qualunque file
        /// dentro), poi l'indice come quando il watcher vede una cartella spostata.
        /// </summary>
        private void MoveOneFolder(string projectBasePath, string fromDir, string toDir)
        {
            Directory.Move(fromDir, toDir);
            var relinked = _refactoringManager.RelinkMovedFolder(projectBasePath, fromDir, toDir);
            _logger.LogInformation("[MoveMdFiles] cartella {From} → {To}: link riscritti in {Count} documenti",
                Path.GetRelativePath(projectBasePath, fromDir), Path.GetRelativePath(projectBasePath, toDir), relinked.Count);

            var connectionId = Request.Query["ConnectionId"].ToString();
            if (!_fileSystemWatcherManager.MoveFolderInIndex(connectionId, fromDir, toDir))
                _logger.LogWarning("[MoveMdFiles] nessun watcher per {Conn}: l'indice della cartella lo ripara la prossima indicizzazione", connectionId);
            if (IsLinkIndexingEnabled())
            {
                var newPrefix = Path.GetFullPath(toDir).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
                _refactoringManager.ReindexLinks(projectBasePath, relinked.Where(d => !Path.GetFullPath(d).StartsWith(newPrefix)));
            }
        }

        /// <summary>
        /// Un documento: sul disco, nell'indice dei file, i file di <c>assets</c> che usa solo lui (vanno con lui), poi i
        /// link di ogni tipo (dentro di lui e degli altri verso di lui e verso quei file). <paramref name="batch"/> sono i
        /// documenti spostati insieme: un file che usano solo loro, se vanno nella stessa cartella, li segue.
        /// </summary>
        private IReadOnlyList<MdExplorer.Features.Refactoring.DocumentMove> MoveOneDocument(string projectBasePath,
            string fromFullPathFileName, string toFullPathFileName, IReadOnlyCollection<MdExplorer.Features.Refactoring.DocumentMove> batch)
        {
            MoveFileOnFilesystem(fromFullPathFileName, toFullPathFileName);

            // NOTE: No BeginTransaction/Commit on GetEngineDB() here.
            // RefactoringManager uses its own DI-injected IEngineDB session (different from
            // GetEngineDB() which comes from DatabaseManager). Starting a transaction on
            // GetEngineDB() would lock the SQLite DB, causing "database is locked" when
            // RefactoringManager.Flush() tries to write on its separate session.
            // Each Flush() in RefactoringManager auto-commits on its own session.
            var fromRelativePathFileName = Path.GetRelativePath(projectBasePath, fromFullPathFileName);
            var toRelativePathFileName = Path.GetRelativePath(projectBasePath, toFullPathFileName);
            _refactoringManager.RenameTheMdFileIntoEngineDB(projectBasePath, fromRelativePathFileName, toRelativePathFileName);

            var refSourceAct = _refactoringManager.SaveRefactoringActionForMoveFile(Path.GetFileName(toFullPathFileName),
                Path.GetDirectoryName(fromFullPathFileName), Path.GetDirectoryName(toFullPathFileName));

            var carried = _refactoringManager.CarryDocumentAssets(projectBasePath, fromFullPathFileName, toFullPathFileName, batch);

            // Tutti i link (markdown, HTML, comandi che includono un file, PlantUML, mdShow): si leggono i documenti, non
            // l'indice, quindi valgono anche con l'indicizzazione dei link spenta.
            var relinked = _refactoringManager.RelinkMovedDocument(projectBasePath, fromFullPathFileName, toFullPathFileName, carried);
            _logger.LogInformation("[MoveMdFiles] {From} → {To}: {Carried} file di assets portati, link riscritti in {Count} documenti",
                fromRelativePathFileName, toRelativePathFileName, carried.Count, relinked.Count);

            if (IsLinkIndexingEnabled())
                _refactoringManager.ReindexLinks(projectBasePath, relinked.Append(toFullPathFileName));
            _refactoringManager.CloseAction(refSourceAct);
            return carried;
        }

        private void MoveFileOnFilesystem(string oldFullPath, string newFullPath)
        {

            // Mai sovrascrivere: il piano ha già controllato che l'arrivo sia libero, e se nel frattempo non lo è più
            // meglio un errore che un documento cancellato.
            System.IO.File.Move(oldFullPath, newFullPath, false);
            if (_visualStudioCode.CurrentVisualStudio != null)
            {
                _visualStudioCode.ReopenVisualStudioCode(newFullPath);
            }
        }

        [HttpPost]
        public IActionResult OpenInheritingTemplateWord([FromBody] RequestOpenInheritingTemplateWord request)
        {
            var templatePath = Path.Combine(GetProjectPath(), ".md", "templates", "word",
                $"{request.TemplateName}.docx");
            
            // Open Word template with default application
            CrossPlatformProcess.OpenFile(templatePath);
            return Ok(new { message = "done" });
        }

        /// <summary>
        /// L'URL di un repository negli appunti, per proporlo in «Clona progetto». Prima il corpo stava in un #if
        /// (WINDOWS_FORMS_AVAILABLE) mai definito: rispondeva sempre vuoto (07/11/2026).
        /// </summary>
        [HttpGet]
        public async Task<IActionResult> getTextFromClipboard()
        {
            string text;
            try { text = await CrossPlatformClipboard.GetTextAsync() ?? string.Empty; }
            catch (Exception ex)
            {
                _logger?.LogWarning(ex, "Appunti non leggibili per la proposta dell'URL da clonare");
                text = string.Empty;
            }
            var url = text.Trim();
            return Ok(new { url = url.Contains("http") && url.Contains("git") && !url.Contains('\n') ? url : string.Empty });
        }

        [HttpPost]
        public async Task<IActionResult> ZipAndCopyToClipboard([FromBody] ZipAndCopyRequest request)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(request?.FilePath))
                    return BadRequest(new { error = "FilePath is required" });

                if (!System.IO.File.Exists(request.FilePath))
                    return NotFound(new { error = $"File not found: {request.FilePath}" });

                // Create zip in the same folder as the source file
                var folder = Path.GetDirectoryName(request.FilePath);
                var fileNameWithoutExt = Path.GetFileNameWithoutExtension(request.FilePath);
                var zipPath = Path.Combine(folder, fileNameWithoutExt + ".zip");

                // Delete existing zip if present, then create new one
                if (System.IO.File.Exists(zipPath))
                    System.IO.File.Delete(zipPath);

                using (var archive = ZipFile.Open(zipPath, ZipArchiveMode.Create))
                {
                    archive.CreateEntryFromFile(request.FilePath, Path.GetFileName(request.FilePath), CompressionLevel.Optimal);
                }

                _logger.LogInformation("[ZipAndCopyToClipboard] Zip created: {ZipPath}", zipPath);

                // Copy zip file to clipboard as file drop list
                var result = await CrossPlatformClipboard.SetFileDropListAsync(zipPath);

                if (result.Success)
                {
                    _logger.LogInformation("[ZipAndCopyToClipboard] File copied to clipboard successfully");
                    return Ok(new { message = "Zip created and copied to clipboard", zipPath });
                }

                _logger.LogWarning("[ZipAndCopyToClipboard] Clipboard failed: {Error}", result.ErrorMessage);
                return StatusCode(500, new { error = result.ErrorMessage });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "[ZipAndCopyToClipboard] Error");
                return StatusCode(500, new { error = ex.Message });
            }
        }

        /// <summary>
        /// Avvia la conversione in markdown di un pdf (OCR) o di un Word già copiato nel progetto.
        /// Risponde subito con la conversione avviata: lo stato si legge da
        /// <c>api/DocumentConversion/jobs/{id}</c>.
        /// </summary>
        [HttpPost]
        public IActionResult ConvertDocumentToMarkdown([FromBody] RequestConvertDocumentToMarkdown request,
            [FromServices] MdExplorer.Service.Services.Ocr.IDocumentConversionJobs jobs)
        {
            try
            {
                var job = jobs.Start(new MdExplorer.Service.Services.Ocr.DocumentConversionRequest
                {
                    SourceFullPath = request.SourceFullPath,
                    MdDocumentFullPath = request.MdFile?.FullPath,
                    ProjectPath = GetProjectPath(),
                    ModelId = request.ModelId
                });
                return Ok(job);
            }
            catch (MdExplorer.Features.Services.Ocr.OcrNotReadyException ex)
            {
                // 409: la richiesta è giusta, manca il modello che l'utente può scaricare.
                return Conflict(new { error = ex.Message, needsModel = true });
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { error = ex.Message });
            }
        }

        [HttpPost]
        public IActionResult AddExistingFileToMDEProject([FromBody] RequestAddExistingFileToMdeproject request)
        {
            // Generate a function that copy the file from request.FullPath into request.MdFIle.FullPath adding the "\assets" folder,
            // creating the folder if not exists
            var folderContainintMdFile = Path.GetDirectoryName(request.MdFile.FullPath);
            var destinationDirectory = Directory.CreateDirectory(folderContainintMdFile + Path.DirectorySeparatorChar + "assets");
            
            // Il nome del file, e se c'è già «nome-2», «nome-3»: niente data attaccata, che si leggeva in ogni link.
            var sanitizedFileName = SanitizeFileName(Path.GetFileNameWithoutExtension(request.FullPath));
            var fullPathFileName = MdExplorer.Features.Utilities.FreeFileName.For(destinationDirectory.FullName, sanitizedFileName,
                Path.GetExtension(request.FullPath));
            SetFileSystemWatcherEnabled(false);
            try
            {
                System.IO.File.Copy(request.FullPath, fullPathFileName, false);
            }
            catch (IOException ex)
            {
                // Senza la copia il link porterebbe a un file che non c'è: meglio dirlo.
                _logger.LogWarning(ex, "[AddExistingFile] copia di {From} in {To} non riuscita", request.FullPath, fullPathFileName);
                return StatusCode(500, new { error = ex.Message });
            }
            finally
            {
                SetFileSystemWatcherEnabled(true);
            }
            var allText = System.IO.File.ReadAllText(request.MdFile.FullPath);
            // Normalize both paths to forward slashes before replacing to get relative path
            var projectPathNormalized = GetProjectPath().Replace("\\", "/");
            var fullPathNormalized = fullPathFileName.Replace("\\", "/");
            // Use case-insensitive replace for Windows compatibility
            var relativePathMDE = ReplaceCaseInsensitive(fullPathNormalized, projectPathNormalized, string.Empty);
            var linkText = @$"[{Path.GetFileName(request.FullPath)}]({relativePathMDE})";
            // When adding several files at once we render them as a bullet list
            if (request.AsBulletList)
            {
                linkText = "- " + linkText;
            }

            if (request.IsFirst)
            {
                // Ensure a blank line separates the new link(s) from the previous content,
                // so the first link is never glued to the existing text/paragraph.
                allText = allText.TrimEnd('\r', '\n');
                if (allText.Length > 0)
                {
                    allText += Environment.NewLine + Environment.NewLine;
                }
                allText += linkText;
            }
            else
            {
                // Subsequent bullet items: one per line, right under the first one.
                allText += Environment.NewLine + linkText;
            }
            System.IO.File.WriteAllText(request.MdFile.FullPath, allText);
            // copiedFullPath: la copia nel progetto, che il wizard passa alla conversione in markdown.
            return  Ok(new { message = "done", copiedFullPath = fullPathFileName });

        }

        [HttpPost]
        public async Task<IActionResult> PasteFromClipboard([FromBody] RequestPasteFromClipboard fileData)
        {
            _logger.LogInformation("PasteFromClipboard called with fileName: {FileName}, filePath: {FilePath}", 
                fileData?.FileName, fileData?.FileInfoNode?.FullPath);
            
            try
            {
                // Use the new cross-platform clipboard utility
                var clipboardResult = await MdExplorer.Utilities.CrossPlatformClipboard.GetImageAsync();
                
                if (!clipboardResult.Success)
                {
                    _logger.LogWarning($"PasteFromClipboard failed: {clipboardResult.ErrorMessage}");
                    return BadRequest(new 
                    { 
                        message = clipboardResult.ErrorMessage,
                        platformHint = clipboardResult.PlatformHint 
                    });
                }
                
                // Common code for all platforms to save the image
                SetFileSystemWatcherEnabled(false);
                
                try
                {
                    // Sanitize filename
                    var ruleReg = new Regex("(^(PRN|AUX|NUL|CON|COM[1-9]|LPT[1-9]|(\\.+)$)(\\..*)?$)|(([\\x00-\\x1f\\\\?*:\";‌​|/<>])+)|([\\. ]+)");
                    var sanitizedTitle = ruleReg.Replace(fileData.FileName, "-").Replace(" ", "-") + ".png";
                    
                    // Create assets directory using Path.Combine for cross-platform compatibility
                    var assetsDirectory = Path.Combine(
                        Path.GetDirectoryName(fileData.FileInfoNode.FullPath),
                        "assets"
                    );
                    Directory.CreateDirectory(assetsDirectory);
                    
                    // Save image to file system
                    var imagePath = Path.Combine(assetsDirectory, sanitizedTitle);
                    await System.IO.File.WriteAllBytesAsync(imagePath, clipboardResult.ImageData);
                    
                    // Update Markdown file
                    var mdContent = await System.IO.File.ReadAllTextAsync(fileData.FileInfoNode.FullPath);
                    
                    // Use forward slashes for the markdown path (compatible with all platforms)
                    var relativePath = fileData.FileInfoNode.Path
                        .Replace(fileData.FileInfoNode.Name, string.Empty)
                        .Replace("\\", "/");
                    var imageMarkdown = $"![{fileData.FileName}]({relativePath}assets/{sanitizedTitle})";
                    
                    mdContent = string.Concat(mdContent, Environment.NewLine, imageMarkdown);
                    await System.IO.File.WriteAllTextAsync(fileData.FileInfoNode.FullPath, mdContent);
                    
                    _logger.LogInformation($"Successfully pasted image from clipboard: {sanitizedTitle}");
                    
                    // Send SignalR notification to refresh the document (only the requesting client)
                    try
                    {
                        var connectionId = Request.Query["ConnectionId"].ToString();
                        var monitoredMd = new MonitoredMDModel
                        {
                            Path = fileData.FileInfoNode.Path.Replace("\\", "/"),
                            Name = fileData.FileInfoNode.Name,
                            RelativePath = fileData.FileInfoNode.Path,
                            FullPath = fileData.FileInfoNode.FullPath,
                            FullDirectoryPath = Path.GetDirectoryName(fileData.FileInfoNode.FullPath)
                        };

                        await _hubContext.Clients.Client(connectionId).SendAsync("markdownfileischanged", monitoredMd);
                        _logger.LogInformation($"SignalR notification 'markdownfileischanged' sent for: {fileData.FileInfoNode.Path}");
                    }
                    catch (Exception signalrEx)
                    {
                        _logger.LogWarning($"Failed to send SignalR notification: {signalrEx.Message}");
                    }
                    
                    return Ok(new { message = "Image pasted successfully", fileName = sanitizedTitle });
                }
                finally
                {
                    SetFileSystemWatcherEnabled(true);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error in PasteFromClipboard");
                return StatusCode(500, new { message = "Internal error while pasting image", error = ex.Message });
            }
        }

        /// <summary>
        /// Upload an image file from Milkdown editor.
        /// Used by the React editor when user uploads/pastes an image via the ImageBlock feature.
        /// </summary>
        [HttpPost]
        public async Task<IActionResult> UploadImage([FromForm] IFormFile file, [FromForm] string documentPath)
        {
            _logger.LogInformation("UploadImage called with documentPath: {DocumentPath}, fileName: {FileName}",
                documentPath, file?.FileName);

            try
            {
                if (file == null || file.Length == 0)
                {
                    return BadRequest(new { message = "No file provided" });
                }

                // Validate it's an image
                var allowedExtensions = new[] { ".png", ".jpg", ".jpeg", ".gif", ".webp", ".svg" };
                var extension = Path.GetExtension(file.FileName)?.ToLowerInvariant();
                if (string.IsNullOrEmpty(extension) || !allowedExtensions.Contains(extension))
                {
                    // If no extension or not allowed, default to .png
                    extension = ".png";
                }

                // Validate documentPath exists
                if (string.IsNullOrEmpty(documentPath) || !System.IO.File.Exists(documentPath))
                {
                    _logger.LogWarning("UploadImage: Invalid documentPath: {DocumentPath}", documentPath);
                    return BadRequest(new { message = "Invalid document path" });
                }

                SetFileSystemWatcherEnabled(false);

                try
                {
                    // Sanitize filename using same regex as PasteFromClipboard
                    var ruleReg = new Regex("(^(PRN|AUX|NUL|CON|COM[1-9]|LPT[1-9]|(\\.+)$)(\\..*)?$)|(([\\x00-\\x1f\\?*:\";‌​|/<>])+)|([\\\\.\\s]+)");
                    var originalName = Path.GetFileNameWithoutExtension(file.FileName) ?? "image";
                    var sanitizedName = ruleReg.Replace(originalName, "-").Replace(" ", "-");

                    // Create assets directory next to the document
                    var assetsDirectory = Path.Combine(
                        Path.GetDirectoryName(documentPath),
                        "assets"
                    );
                    Directory.CreateDirectory(assetsDirectory);

                    // Il nome dell'immagine, e se c'è già «nome-2», «nome-3»: niente data attaccata (26/11/2026).
                    var imagePath = MdExplorer.Features.Utilities.FreeFileName.For(assetsDirectory, sanitizedName, extension);

                    using (var stream = new FileStream(imagePath, FileMode.CreateNew))
                    {
                        await file.CopyToAsync(stream);
                    }

                    _logger.LogInformation("UploadImage: Saved image to {ImagePath}", imagePath);

                    // Calculate relative path from project root
                    var projectPath = GetProjectPath();
                    var relativeFromProject = imagePath
                        .Replace(projectPath, "")
                        .TrimStart(Path.DirectorySeparatorChar)
                        .Replace("\\", "/");

                    // Use MdExplorer API endpoint which resolves relative paths to project
                    // Include connectionId for project resolution
                    var connectionId = Request.Query["ConnectionId"].ToString();
                    var relativePath = "/api/MdExplorer/" + relativeFromProject;
                    if (!string.IsNullOrEmpty(connectionId))
                    {
                        relativePath += "?ConnectionId=" + Uri.EscapeDataString(connectionId);
                    }

                    _logger.LogInformation("UploadImage: API path for image: {RelativePath}", relativePath);

                    return Ok(new { relativePath = relativePath, fileName = Path.GetFileName(imagePath) });
                }
                finally
                {
                    SetFileSystemWatcherEnabled(true);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error in UploadImage");
                return StatusCode(500, new { message = "Internal error while uploading image", error = ex.Message });
            }
        }

        /// <summary>
        /// Save an annotated screenshot with marker descriptions to the document's assets folder.
        /// Creates both original (for rollback) and annotated images, then appends markdown to the document.
        /// </summary>
        [HttpPost]
        public async Task<IActionResult> SaveAnnotatedScreenshot([FromForm] SaveAnnotatedScreenshotRequest request)
        {
            _logger.LogInformation("SaveAnnotatedScreenshot called with documentPath: {DocumentPath}, imageName: {ImageName}",
                request?.DocumentPath, request?.ImageName);

            try
            {
                // Validate required fields
                if (request?.OriginalImage == null || request.OriginalImage.Length == 0)
                {
                    return BadRequest(new SaveAnnotatedScreenshotResponse
                    {
                        Success = false,
                        ErrorMessage = "Original image is required"
                    });
                }

                if (request?.AnnotatedImage == null || request.AnnotatedImage.Length == 0)
                {
                    return BadRequest(new SaveAnnotatedScreenshotResponse
                    {
                        Success = false,
                        ErrorMessage = "Annotated image is required"
                    });
                }

                if (string.IsNullOrEmpty(request.DocumentPath) || !System.IO.File.Exists(request.DocumentPath))
                {
                    _logger.LogWarning("SaveAnnotatedScreenshot: Invalid documentPath: {DocumentPath}", request.DocumentPath);
                    return BadRequest(new SaveAnnotatedScreenshotResponse
                    {
                        Success = false,
                        ErrorMessage = "Invalid document path"
                    });
                }

                // What is written is markdown (image + list of annotations). Since a text file can
                // be the document shown in the panel, a paste there would have appended markdown
                // to a .json or a .cs.
                if (!request.DocumentPath.EndsWith(".md", StringComparison.OrdinalIgnoreCase)
                    && !request.DocumentPath.EndsWith(".md.directory", StringComparison.OrdinalIgnoreCase))
                {
                    _logger.LogWarning("SaveAnnotatedScreenshot: not a markdown document: {DocumentPath}", request.DocumentPath);
                    return BadRequest(new SaveAnnotatedScreenshotResponse
                    {
                        Success = false,
                        ErrorMessage = MdExplorer.Features.Services.UiText.Say("Lo screenshot si incolla solo in un documento markdown (.md): il file aperto non lo è.", "A screenshot can only be pasted into a markdown document (.md): the open file is not one.")
                    });
                }

                // Parse marker descriptions
                var descriptions = new List<MarkerDescriptionDto>();
                if (!string.IsNullOrEmpty(request.DescriptionsJson))
                {
                    try
                    {
                        descriptions = System.Text.Json.JsonSerializer.Deserialize<List<MarkerDescriptionDto>>(
                            request.DescriptionsJson,
                            new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true }
                        );
                    }
                    catch (Exception jsonEx)
                    {
                        _logger.LogWarning("Failed to parse descriptions JSON: {Error}", jsonEx.Message);
                    }
                }

                SetFileSystemWatcherEnabled(false);

                try
                {
                    // Sanitize image name
                    var ruleReg = new Regex("(^(PRN|AUX|NUL|CON|COM[1-9]|LPT[1-9]|(\\.+)$)(\\..*)?$)|(([\\x00-\\x1f\\?*:\";‌​|/<>])+)|([\\\\.\\s]+)");
                    var baseName = string.IsNullOrEmpty(request.ImageName) ? "screenshot" : request.ImageName;
                    var sanitizedName = ruleReg.Replace(baseName, "-").Replace(" ", "-");

                    // Paths first, writes later: the markdown block needs the image path, and the
                    // document edit must be decided (and possibly refused) BEFORE anything is
                    // written — a conflict found after the images are saved would leave them
                    // orphaned in assets/.
                    var assetsDirectory = Path.Combine(
                        Path.GetDirectoryName(request.DocumentPath),
                        "assets"
                    );
                    // Originale e annotata con lo stesso nome libero, «nome-2» se c'è già: niente data attaccata (26/11/2026).
                    var freeName = MdExplorer.Features.Utilities.FreeFileName.ForAll(assetsDirectory, sanitizedName, "_original.png", "_annotated.png");
                    var originalImagePath = Path.Combine(assetsDirectory, freeName + "_original.png");
                    var annotatedImagePath = Path.Combine(assetsDirectory, freeName + "_annotated.png");

                    // Calculate path relative to project root (with leading slash for absolute reference)
                    var projectPath = GetProjectPath();
                    var imageRelativePath = annotatedImagePath
                        .Replace(projectPath, "")
                        .TrimStart(Path.DirectorySeparatorChar)
                        .Replace("\\", "/");

                    // Build markdown content with absolute path from project root (starts with /)
                    var markdownBuilder = new StringBuilder();
                    markdownBuilder.AppendLine();
                    markdownBuilder.AppendLine($"![{sanitizedName}](/{imageRelativePath})");
                    markdownBuilder.AppendLine();

                    // Add numbered list of descriptions
                    if (descriptions != null && descriptions.Count > 0)
                    {
                        foreach (var desc in descriptions.OrderBy(d => d.MarkerId))
                        {
                            markdownBuilder.AppendLine($"{desc.MarkerId}. {desc.Text}");
                        }
                    }

                    var insertedMarkdown = markdownBuilder.ToString();

                    // Where the block goes. With an anchor (right-click, or Ctrl+V with the pointer on
                    // a block) it goes before or after that block, refused if the block changed while
                    // the wizard was open; without one it goes at the end. Both through
                    // MarkdownFileEditor: the file keeps its line ending and its BOM — the old
                    // append lost the BOM and wrote the machine's newline into any file.
                    var currentContent = MarkdownFileEditor.ReadText(request.DocumentPath);
                    MarkdownEdit edit;
                    if (request.AnchorStartLine.HasValue)
                    {
                        if (!request.AnchorEndLine.HasValue || request.AnchorExpectedText == null
                            || !TryParseBlockPosition(request.AnchorPosition, out var anchorPosition))
                        {
                            return BadRequest(new SaveAnnotatedScreenshotResponse
                            {
                                Success = false,
                                ErrorMessage = "Ancora incompleta: servono AnchorStartLine, AnchorEndLine, AnchorPosition (before|after) e AnchorExpectedText"
                            });
                        }
                        edit = MarkdownFileEditor.InsertBlock(currentContent, request.AnchorStartLine.Value, request.AnchorEndLine.Value,
                            anchorPosition, request.AnchorExpectedText, insertedMarkdown);
                    }
                    else
                    {
                        edit = MarkdownFileEditor.AppendBlock(currentContent, insertedMarkdown);
                    }

                    if (edit.Status == MarkdownEditStatus.Conflict)
                    {
                        _logger.LogWarning("SaveAnnotatedScreenshot: anchor {Start}-{End} of {Doc} changed while the wizard was open — nothing written",
                            request.AnchorStartLine, request.AnchorEndLine, request.DocumentPath);
                        return Conflict(new SaveAnnotatedScreenshotResponse
                        {
                            Success = false,
                            ErrorMessage = MdExplorer.Features.Services.UiText.Say("Il punto scelto nel documento è cambiato mentre annotavi: l'immagine non è stata inserita. Ricarica il documento e riprova.", "The chosen point in the document changed while you were annotating: the image was not inserted. Reload the document and try again.")
                        });
                    }
                    if (edit.Status == MarkdownEditStatus.InvalidRange)
                    {
                        return BadRequest(new SaveAnnotatedScreenshotResponse { Success = false, ErrorMessage = edit.Error });
                    }

                    // The edit is decided: now the writes.
                    Directory.CreateDirectory(assetsDirectory);
                    using (var stream = new FileStream(originalImagePath, FileMode.CreateNew))
                    {
                        await request.OriginalImage.CopyToAsync(stream);
                    }
                    using (var stream = new FileStream(annotatedImagePath, FileMode.CreateNew))
                    {
                        await request.AnnotatedImage.CopyToAsync(stream);
                    }
                    _logger.LogInformation("SaveAnnotatedScreenshot: Saved images to {AssetsDir}", assetsDirectory);

                    var hasUtf8Bom = MarkdownFileEditor.HasUtf8Bom(request.DocumentPath);
                    await MarkdownFileEditor.WriteAsync(request.DocumentPath, edit.NewContent, hasUtf8Bom);

                    _logger.LogInformation("SaveAnnotatedScreenshot: Updated markdown document, block at lines {First}-{Last}", edit.FirstLine, edit.LastLine);

                    // Send SignalR notification to refresh the document (only the requesting client)
                    try
                    {
                        var connectionId = Request.Query["ConnectionId"].ToString();
                        var documentDirectory = Path.GetDirectoryName(request.DocumentPath);
                        var documentName = Path.GetFileName(request.DocumentPath);
                        // projectPath already declared above
                        var docRelativePath = request.DocumentPath
                            .Replace(projectPath, "")
                            .TrimStart(Path.DirectorySeparatorChar)
                            .Replace("\\", "/");

                        var monitoredMd = new MonitoredMDModel
                        {
                            Path = docRelativePath,
                            Name = documentName,
                            RelativePath = docRelativePath,
                            FullPath = request.DocumentPath,
                            FullDirectoryPath = documentDirectory
                        };

                        await _hubContext.Clients.Client(connectionId).SendAsync("markdownfileischanged", monitoredMd);
                        _logger.LogInformation("SignalR notification 'markdownfileischanged' sent for: {Path}", docRelativePath);
                    }
                    catch (Exception signalrEx)
                    {
                        _logger.LogWarning("Failed to send SignalR notification: {Message}", signalrEx.Message);
                    }

                    // Calculate original image path relative to project root
                    var originalImageRelativePath = originalImagePath
                        .Replace(projectPath, "")
                        .TrimStart(Path.DirectorySeparatorChar)
                        .Replace("\\", "/");

                    return Ok(new SaveAnnotatedScreenshotResponse
                    {
                        Success = true,
                        OriginalImagePath = originalImageRelativePath,
                        AnnotatedImagePath = imageRelativePath,
                        InsertedMarkdown = insertedMarkdown
                    });
                }
                finally
                {
                    SetFileSystemWatcherEnabled(true);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error in SaveAnnotatedScreenshot");
                return StatusCode(500, new SaveAnnotatedScreenshotResponse
                {
                    Success = false,
                    ErrorMessage = $"Internal error: {ex.Message}"
                });
            }
        }

        [HttpPost]
        public IActionResult OpenCustomWordTemplate([FromBody] FileInfoNode fileData)
        {
            // copy reference.docx
            var fromReference = GetProjectPath() +
                Path.DirectorySeparatorChar +
                ".md" +
                Path.DirectorySeparatorChar +
                "templates" +
                Path.DirectorySeparatorChar +
                "word" +
                Path.DirectorySeparatorChar +
                "reference.docx";
            var toReference = Path.GetDirectoryName(fileData.FullPath) +
                Path.DirectorySeparatorChar +
                "assets";
            Directory.CreateDirectory(toReference);
            toReference += Path.DirectorySeparatorChar +
                    fileData.Name +
                    ".reference.docx";

            if (!System.IO.File.Exists(toReference))
            {
                System.IO.File.Copy(fromReference, toReference);
            }
            
            // Open Word reference template with default application
            CrossPlatformProcess.OpenFile(toReference);

            //var p = new Process();
            //p.StartInfo.FileName = toReference;
            //p.StartInfo.FileName ="WinWord.exe" ;
            //p.Start();
            return Ok(new { message = "done" });
        }



        [HttpPost]
        public IActionResult SetDocumentSettings([FromBody] ChangeDocumentSettings data)
        {
            var descriptor = data.DocumentDescriptor;
            var mdFile = data.MdFile;
            var text = System.IO.File.ReadAllText(mdFile.FullPath);
            var textChanged = _yamlDocumentManager.SetDescriptor(descriptor, text);
            // Il motore dei diagrammi lo sceglie la persona qui: con Rust la chiave mde: render: plantuml:, con Java niente.
            if (!string.IsNullOrWhiteSpace(descriptor?.PlantumlEngine))
            {
                var engine = string.Equals(descriptor.PlantumlEngine.Trim(), "rust", StringComparison.OrdinalIgnoreCase)
                    ? MdExplorer.Features.Commands.PlantumlEngine.Rust
                    : MdExplorer.Features.Commands.PlantumlEngine.Java;
                try { textChanged = MdExplorer.Features.Commands.PlantumlEngineChoice.Write(textChanged, engine); }
                catch (InvalidOperationException ex) { return BadRequest(new { error = ex.Message }); }
            }
            System.IO.File.WriteAllText(mdFile.FullPath, textChanged);
            return Ok(new { message = "done" });
        }

        [HttpGet]
        public IActionResult GetLandingPage()
        {
            var dal = _projectDB.GetDal<ProjectSetting>();
            var landingPage = dal.GetList().Where(_ => _.Name == "LandingPageFilePath").First();

            var toReturn = landingPage.LandingPages.Count() != 0 ? new FileInfoNode
            {
                Expandable = landingPage.LandingPages.First().Expandable,
                FullPath = landingPage.LandingPages.First().FullPath,
                Level = landingPage.LandingPages.First().Level,
                Name = landingPage.LandingPages.First().Name,
                Path = landingPage.LandingPages.First().Path,
                RelativePath = landingPage.LandingPages.First().RelativePath,
                Type = landingPage.LandingPages.First().Type,
                DataText = landingPage.LandingPages.First().DataText,
            } : null;
            return Ok(toReturn);
        }


        [HttpPost]
        public async Task<IActionResult> OpenFolderOnFileExplorer()
        {
            Console.WriteLine("[MdFilesController] OpenFolderOnFileExplorer called - NO PARAMS VERSION");
            
            try
            {
                // Leggi il body manualmente
                using (var reader = new System.IO.StreamReader(Request.Body))
                {
                    var body = await reader.ReadToEndAsync();
                    Console.WriteLine($"[MdFilesController] Raw body: {body}");
                    
                    // Deserializza manualmente
                    var fileData = System.Text.Json.JsonSerializer.Deserialize<FileInfoNode>(body);
                    Console.WriteLine($"[MdFilesController] Deserialized fileData.FullPath: {fileData?.FullPath}");
                    
                    if (fileData == null || string.IsNullOrEmpty(fileData.FullPath))
                    {
                        Console.WriteLine("[MdFilesController] ERROR: fileData or FullPath is null/empty");
                        return BadRequest(new { error = "Invalid file data or path" });
                    }
            
                    // Determine the folder to open
                    string folderPath;
                    if (Directory.Exists(fileData.FullPath))
                    {
                        // It's already a directory, use it directly
                        folderPath = fileData.FullPath;
                    }
                    else
                    {
                        // It's a file, get the containing directory
                        folderPath = Path.GetDirectoryName(fileData.FullPath);
                    }
                    Console.WriteLine($"[MdFilesController] Resolved folderPath: {folderPath}");
                    
                    var result = CrossPlatformProcess.OpenFolder(folderPath);
                    Console.WriteLine($"[MdFilesController] CrossPlatformProcess.OpenFolder returned: {result}");
                    
                    if (result)
                    {
                        return Ok(new { message = "done", success = true });
                    }
                    else
                    {
                        return StatusCode(500, new { error = "Failed to open folder", path = folderPath });
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[MdFilesController] EXCEPTION: {ex.GetType().Name}: {ex.Message}");
                Console.WriteLine($"[MdFilesController] Stack: {ex.StackTrace}");
                return StatusCode(500, new { error = "Exception occurred", message = ex.Message });
            }
        }

        [HttpPost]
        public async Task<IActionResult> DeleteFile()
        {
            Console.WriteLine("[MdFilesController] DeleteFile called");
            
            try
            {
                // Leggi il body manualmente
                using (var reader = new System.IO.StreamReader(Request.Body))
                {
                    var body = await reader.ReadToEndAsync();
                    Console.WriteLine($"[MdFilesController] DeleteFile raw body: {body}");
                    
                    // Deserializza manualmente
                    var fileData = System.Text.Json.JsonSerializer.Deserialize<FileInfoNode>(body);
                    Console.WriteLine($"[MdFilesController] DeleteFile fileData.FullPath: {fileData?.FullPath}");
                    
                    if (fileData == null || string.IsNullOrEmpty(fileData.FullPath))
                    {
                        Console.WriteLine("[MdFilesController] DeleteFile ERROR: fileData or FullPath is null/empty");
                        return BadRequest(new { error = "Invalid file data or path" });
                    }
                    
                    // Un documento di workflow (o il suo JSON) esce anche dall'elenco dei workflow del progetto (09/12/2026):
                    // altrimenti .development.yml nomina un file che non c'è più e il workflow risulta rotto.
                    var forgotten = ForgetWorkflowOf(fileData.FullPath);
                    SetFileSystemWatcherEnabled(false);
                    System.IO.File.Delete(fileData.FullPath);
                    SetFileSystemWatcherEnabled(true);
                    if (forgotten.Count > 0) ForgetWorkflowDocs(fileData.FullPath, forgotten);
                    Console.WriteLine($"[MdFilesController] File deleted successfully: {fileData.FullPath}");
                    return Ok(new { message = "done", workflowDocsRemoved = forgotten });
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[MdFilesController] DeleteFile EXCEPTION: {ex.GetType().Name}: {ex.Message}");
                // In caso di errore, assicurati di riabilitare il FileSystemWatcher
                SetFileSystemWatcherEnabled(true);
                return StatusCode(500, new { message = $"Error deleting file: {ex.Message}" });
            }
        }

        /// <summary>La cartella del progetto che contiene il file: la più vicina con <c>.development.yml</c>.</summary>
        private static string ProjectRootOf(string fullPath)
        {
            var dir = System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(fullPath));
            while (!string.IsNullOrEmpty(dir))
            {
                if (System.IO.File.Exists(System.IO.Path.Combine(dir, MdExplorer.Features.Configuration.DevelopmentConfigText.FileName))) return dir;
                dir = System.IO.Path.GetDirectoryName(dir);
            }
            return null;
        }

        /// <summary>Le righe di <c>agentCity.workflowDocs</c> che il file cancellato fa sparire (prima di cancellarlo).</summary>
        private IReadOnlyList<string> ForgetWorkflowOf(string fullPath)
        {
            var name = System.IO.Path.GetFileName(fullPath) ?? "";
            if (!name.EndsWith(".md", StringComparison.OrdinalIgnoreCase) && !name.EndsWith(".json", StringComparison.OrdinalIgnoreCase)) return Array.Empty<string>();
            var root = ProjectRootOf(fullPath);
            var metadata = HttpContext?.RequestServices?.GetService(typeof(MdExplorer.Services.IProjectMetadataService)) as MdExplorer.Services.IProjectMetadataService;
            if (root == null || metadata == null) return Array.Empty<string>();
            var docs = metadata.GetAgentCity(root)?.WorkflowDocs;
            if (docs is not { Count: > 0 }) return Array.Empty<string>();
            var relative = System.IO.Path.GetRelativePath(root, fullPath).Replace('\\', '/');
            return MdExplorer.Features.Agents.Workflow.WorkflowDocument.ListedFor(MdExplorer.Features.Agents.Workflow.ProjectFiles.Disk(root), docs, relative);
        }

        private void ForgetWorkflowDocs(string fullPath, IReadOnlyList<string> forgotten)
        {
            var root = ProjectRootOf(fullPath);
            var metadata = HttpContext.RequestServices.GetService(typeof(MdExplorer.Services.IProjectMetadataService)) as MdExplorer.Services.IProjectMetadataService;
            var city = metadata.GetAgentCity(root);
            city.WorkflowDocs = city.WorkflowDocs.Where(d => !forgotten.Contains(d)).ToList();
            metadata.SetAgentCity(root, city);
            _logger.LogInformation("[MdFiles] {File} cancellato: tolto anche dai workflow del progetto ({Docs})", fullPath, string.Join(", ", forgotten));
        }

        [HttpPost]
        public async Task<IActionResult> SetLandingPage()
        {
            Console.WriteLine("[MdFilesController] SetLandingPage called");
            
            try
            {
                // Leggi il body manualmente
                using (var reader = new System.IO.StreamReader(Request.Body))
                {
                    var body = await reader.ReadToEndAsync();
                    Console.WriteLine($"[MdFilesController] SetLandingPage raw body: {body}");
                    
                    // Deserializza manualmente
                    var fileData = System.Text.Json.JsonSerializer.Deserialize<FileInfoNode>(body);
                    Console.WriteLine($"[MdFilesController] SetLandingPage fileData.FullPath: {fileData?.FullPath}");
                    
                    if (fileData == null || string.IsNullOrEmpty(fileData.FullPath))
                    {
                        Console.WriteLine("[MdFilesController] SetLandingPage ERROR: fileData or FullPath is null/empty");
                        return BadRequest(new { error = "Invalid file data or path" });
                    }
                    
                    _projectDB.BeginTransaction();

                    var dal = _projectDB.GetDal<ProjectSetting>();
                    var landingPage = dal.GetList().Where(_ => _.Name == "LandingPageFilePath").First();
                    landingPage.ValueString = fileData.FullPath;
                    dal.Save(landingPage);
                    var dalDetails = _projectDB.GetDal<ProjectFileInfoNode>();
                    var landingPageDetails = dalDetails.GetList().Where(_ => _.ProjectSetting == landingPage)
                        .FirstOrDefault();
                    if (landingPageDetails == null)
                    {
                        landingPageDetails = new ProjectFileInfoNode
                        {
                            ProjectSetting = landingPage,
                            Level = fileData.Level,
                            Expandable = fileData.Expandable,
                            Name = fileData.Name,
                            FullPath = fileData.FullPath,
                            Path = fileData.Path,
                            RelativePath = fileData.RelativePath,
                            Type = fileData.Type,
                            DataText = fileData.DataText,
                        };
                    }
                    else
                    {
                        landingPageDetails.Level = fileData.Level;
                        landingPageDetails.Expandable = fileData.Expandable;
                        landingPageDetails.Name = fileData.Name;
                        landingPageDetails.FullPath = fileData.FullPath;
                        landingPageDetails.Path = fileData.Path;
                        landingPageDetails.RelativePath = fileData.RelativePath;
                        landingPageDetails.Type = fileData.Type;
                        landingPageDetails.DataText = fileData.DataText;
                    }



                    dalDetails.Save(landingPageDetails);

                    _projectDB.Commit();
                    Console.WriteLine($"[MdFilesController] SetLandingPage completed successfully");
                    return Ok(new { message = "Done" });
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[MdFilesController] SetLandingPage EXCEPTION: {ex.GetType().Name}: {ex.Message}");
                _projectDB.Rollback();
                return StatusCode(500, new { message = $"Error setting landing page: {ex.Message}" });
            }
        }

        [HttpPost]
        public IActionResult SetDevelopmentTags([FromBody] SetDevelopmentTagsRequest request)
        {
            Console.WriteLine("[MdFilesController] SetDevelopmentTags called");
            try
            {
                Console.WriteLine($"[MdFilesController] SetDevelopmentTags request: FolderPath={request?.FolderPath}, Tags={string.Join(",", request?.Tags ?? new List<string>())}");

                if (request == null || string.IsNullOrEmpty(request.FolderPath) || string.IsNullOrEmpty(request.ProjectRoot))
                {
                    Console.WriteLine("[MdFilesController] SetDevelopmentTags ERROR: Invalid request data");
                    return BadRequest(new { error = "Invalid request data - missing FolderPath or ProjectRoot" });
                }

                // Calculate relative path from project root (normalized for consistent comparison)
                var relativePath = NormalizePath(request.FolderPath.Replace(request.ProjectRoot, "").TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
                Console.WriteLine($"[MdFilesController] Relative path (normalized): {relativePath}");

                // Path to .development.yml in project root
                var devConfigPath = Path.Combine(request.ProjectRoot, ".development.yml");
                Console.WriteLine($"[MdFilesController] Config file path: {devConfigPath}");

                // Load existing config or create new one
                DevelopmentConfig config;
                if (System.IO.File.Exists(devConfigPath))
                {
                    // Lettura rigida: le righe ritirate si tolgono per nome, ogni altra riga sconosciuta è un errore.
                    config = MdExplorer.Utilities.DevelopmentConfigFile.Config(devConfigPath);
                }
                else
                {
                    config = new DevelopmentConfig();
                }

                // Update or add folder entry (case-insensitive comparison for Windows)
                var existingFolder = config.Folders.FirstOrDefault(f =>
                    string.Equals(NormalizePath(f.Path), relativePath, StringComparison.OrdinalIgnoreCase));
                if (existingFolder != null)
                {
                    existingFolder.Tags = request.Tags ?? new List<string>();
                }
                else
                {
                    config.Folders.Add(new DevelopmentFolder
                    {
                        Path = relativePath,
                        Tags = request.Tags ?? new List<string>()
                    });
                }

                // Remove folders with no tags
                config.Folders.RemoveAll(f => f.Tags == null || f.Tags.Count == 0);

                // Save config
                // Il serializzatore comune (senza voci vuote) e solo se cambia: sprint «File di sistema di MDE», S1.
                MdExplorer.Utilities.MdeRepoWriter.WriteDevelopmentConfig(devConfigPath, config, new MdExplorer.Utilities.MdeWhy("cambiati i tag di una cartella", "folder tags changed"));

                _logger.LogInformation($"Development tags saved for folder: {relativePath}");
                Console.WriteLine($"[MdFilesController] SetDevelopmentTags completed successfully");
                return Ok(new { message = "Development tags saved successfully" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error setting development tags");
                Console.WriteLine($"[MdFilesController] SetDevelopmentTags EXCEPTION: {ex.Message}");
                return StatusCode(500, new { error = ex.Message });
            }
        }

        public class SetDevelopmentTagsRequest
        {
            public string FolderPath { get; set; }
            public string ProjectRoot { get; set; }
            public List<string> Tags { get; set; }
        }

        private string GetSystemRootPath()
        {
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                // On Windows, return C:\ or the drive where the app is running
                return Path.GetPathRoot(Directory.GetCurrentDirectory()) ?? @"C:\";
            }
            else
            {
                // On Linux/Mac, return root /
                return "/";
            }
        }

        [HttpGet]
        public IActionResult GetDynFoldersDocument([FromQuery] string path, string level)
        {
            var currentPath = path == "root" ? GetSystemRootPath() : path;
            currentPath = path == "project" ? GetProjectPath() : currentPath;
            currentPath = path == "documents" ? Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments) : currentPath;

            var currentLevel = Convert.ToInt32(level);
            var list = new List<IFileInfoNode>();

            var projectPath = GetProjectPath();
            // Ordered most-recent → oldest by last write time.
            foreach (var itemFolder in Directory.GetDirectories(currentPath)
                .Where(_=>!Path.GetFileName(_).StartsWith("."))
                .OrderByDescending(_ => SafeLastWriteTimeUtc(_)))
            {
                // Check if folder should be ignored based on .mdFoldersIgnore configuration
                if (_foldersIgnoreService.ShouldIgnoreFolderForProject(itemFolder, projectPath))
                {
                    continue;
                }

                if (!IsSymbolic(itemFolder) && !IsHidden(itemFolder))
                {
                    try
                    {
                        var node = new FileInfoNode
                        {
                            Name = Path.GetFileName(itemFolder),
                            FullPath = itemFolder,
                            Path = itemFolder,
                            Level = currentLevel,
                            Type = "folder",
                            Expandable = Directory.GetDirectories(itemFolder).Count() > 0
                        };

                        list.Add(node);
                    }
                    catch (Exception)
                    {

                        // Do nothing
                    }

                }


            }


            return Ok(list);
        }

        [HttpGet]
        public IActionResult GetDynFoldersAndFilesDocument([FromQuery] string path, string level)
        {
            var currentPath = path == "root" ? GetSystemRootPath() : path;
            var projectPath = GetProjectPath();
            currentPath = path == "project" ? projectPath : currentPath;
            currentPath = path == "documents" ? Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments) : currentPath;

            var currentLevel = Convert.ToInt32(level);
            var list = new List<IFileInfoNode>();

            // Folders group first, each ordered most-recent → oldest by last write time.
            foreach (var itemFolder in Directory.GetDirectories(currentPath)
                .Where(_ => !Path.GetFileName(_).StartsWith("."))
                .OrderByDescending(_ => SafeLastWriteTimeUtc(_)))
            {
                // Check if folder should be ignored based on .mdFoldersIgnore configuration
                if (_foldersIgnoreService.ShouldIgnoreFolderForProject(itemFolder, projectPath))
                {
                    continue;
                }

                if (!IsSymbolic(itemFolder) && !IsHidden(itemFolder))
                {
                    try
                    {
                        var node = new FileInfoNode
                        {
                            Name = Path.GetFileName(itemFolder),
                            FullPath = itemFolder,
                            Path = itemFolder,
                            Level = currentLevel,
                            Type = "folder",
                            Expandable = true //Directory.GetDirectories(itemFolder).Count() > 0
                        };

                        list.Add(node);
                    }
                    catch (Exception)
                    {

                        // Do nothing
                    }

                }


            }// End foreach for folders

            // Files group after the folders, each ordered most-recent → oldest by last write time.
            foreach (var itemFile in Directory.GetFiles(currentPath).Where(
                _ => Path.GetExtension(_) != ".dll" &&
                    Path.GetExtension(_) != ".exe" &&
                    Path.GetExtension(_) != ".sys" &&
                    Path.GetExtension(_) != ".tmp" )
                .OrderByDescending(_ => SafeLastWriteTimeUtc(_)))
            {
                var node = new FileInfoNode
                {
                    Name = Path.GetFileName(itemFile),
                    FullPath = itemFile,
                    Path = itemFile,
                    Level = currentLevel,
                    Expandable = false,
                    Type = "file"
                };


                list.Add(node);
            }

            _logger.LogWarning($"[MdFilesController.GetDynFoldersAndFilesDocument] 🏁 END - Returning {list.Count} items");
            return Ok(list);
        }

        // Reads the last-write timestamp without ever throwing: a single unreadable
        // entry (long path, OneDrive placeholder, access denied — common in the Windows
        // Downloads folder) must NOT abort the whole listing. Unreadable items sort last
        // (treated as oldest) but stay in the list.
        private DateTime SafeLastWriteTimeUtc(string path)
        {
            try
            {
                return System.IO.File.GetLastWriteTimeUtc(path);
            }
            catch (Exception ex)
            {
                _logger.LogDebug(ex, "[MdFilesController] Could not read last write time for '{Path}'", path);
                return DateTime.MinValue;
            }
        }

        private bool IsSymbolic(string path)
        {
            try
            {
                FileInfo pathInfo = new FileInfo(path);
                return pathInfo.Attributes.HasFlag(FileAttributes.ReparsePoint);
            }
            catch (Exception)
            {

                return true;
            }

        }

        private bool IsHidden(string path)
        {
            try
            {
                FileInfo pathInfo = new FileInfo(path);
                return pathInfo.Attributes.HasFlag(FileAttributes.Hidden);
            }
            catch (Exception ex)
            {
                return true;

            }
        }




        [HttpGet]
        public IActionResult GetSpecialFolders()
        {
            try
            {
                var folders = new List<object>();

                // Desktop
                var desktopPath = Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
                if (Directory.Exists(desktopPath))
                {
                    folders.Add(new { 
                        name = "Desktop", 
                        path = desktopPath,
                        icon = "desktop_windows"
                    });
                }

                // Documents
                var documentsPath = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
                if (Directory.Exists(documentsPath))
                {
                    folders.Add(new { 
                        name = "Documents", 
                        path = documentsPath,
                        icon = "folder_shared"
                    });
                }

                // Downloads (try multiple common locations)
                var downloadsPaths = new[]
                {
                    Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads"),
                    Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Descargas"), // Spanish
                    Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Téléchargements") // French
                };

                foreach (var downloadsPath in downloadsPaths)
                {
                    if (Directory.Exists(downloadsPath))
                    {
                        folders.Add(new { 
                            name = "Downloads", 
                            path = downloadsPath,
                            icon = "cloud_download"
                        });
                        break;
                    }
                }

                return Ok(folders);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting special folders");
                return Ok(new object[0]); // Return empty array on error
            }
        }

        [HttpGet]
        public IActionResult GetDrives()
        {
            try
            {
                // Docker headless mode: DriveInfo on Linux enumerates every mount
                // point (/, /proc, /workspace, /data, ...), which is meaningless
                // to the user and pollutes the project picker. Expose only the
                // bind-mounted workspace folder. Gated by MDE_DOCKER so native
                // Windows/Linux installs are unaffected.
                if (Environment.GetEnvironmentVariable("MDE_DOCKER") == "1")
                {
                    return Ok(GetDockerWorkspaceDriveEntry());
                }

                var drives = DriveInfo.GetDrives()
                    .Where(d => d.IsReady && (d.DriveType == DriveType.Fixed || d.DriveType == DriveType.Network))
                    .Select(d => new {
                        name = d.Name.TrimEnd(Path.DirectorySeparatorChar),
                        path = d.RootDirectory.FullName,
                        icon = d.DriveType == DriveType.Network ? "lan" : "storage",
                        label = string.IsNullOrEmpty(d.VolumeLabel) ? d.Name : d.VolumeLabel,
                        totalSize = d.TotalSize,
                        freeSpace = d.AvailableFreeSpace,
                        driveType = d.DriveType.ToString()
                    });
                return Ok(drives);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting drives");
                return Ok(new object[0]); // Return empty array on error
            }
        }

        /// <summary>
        /// Docker-only: returns a single synthetic "drive" entry pointing at
        /// the container workspace bind mount, so the project picker doesn't
        /// list /proc, /sys, /, etc. Returns empty if the workspace folder
        /// doesn't exist.
        /// </summary>
        private static object[] GetDockerWorkspaceDriveEntry()
        {
            var ws = Environment.GetEnvironmentVariable("MDE_CONTAINER_WORKSPACE") ?? "/workspace";
            if (!Directory.Exists(ws)) return Array.Empty<object>();
            return new object[]
            {
                new
                {
                    name = ws,
                    path = ws,
                    icon = "folder_open",
                    label = "workspace",
                    totalSize = 0L,
                    freeSpace = 0L,
                    driveType = "Fixed"
                }
            };
        }

        [HttpGet]
        public IActionResult GetNetworkShares()
        {
            try
            {
                // Docker headless mode: there's no concept of "network share" inside
                // a container; the bind-mounted folders are already surfaced by
                // GetDrives. Return empty so the "RETE" section in the picker
                // disappears entirely instead of mirroring the local mounts.
                if (Environment.GetEnvironmentVariable("MDE_DOCKER") == "1")
                {
                    return Ok(new object[0]);
                }

                var networkShares = new List<object>();

                // Get all network drives (mapped drives on Windows)
                var networkDrives = DriveInfo.GetDrives()
                    .Where(d => d.DriveType == DriveType.Network && d.IsReady);
                
                foreach (var drive in networkDrives)
                {
                    try
                    {
                        // Get the UNC path for mapped drives if possible
                        var driveLetter = drive.Name.TrimEnd(Path.DirectorySeparatorChar);
                        
                        networkShares.Add(new
                        {
                            name = string.IsNullOrEmpty(drive.VolumeLabel) ? driveLetter : $"{drive.VolumeLabel} ({driveLetter})",
                            path = drive.RootDirectory.FullName,
                            icon = "folder_shared",
                            isNetworkDrive = true,
                            driveLetter = driveLetter
                        });
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(ex, $"Could not access network drive {drive.Name}");
                    }
                }
                
                // Check for Linux mount points (typically in /mnt or /media)
                if (System.Runtime.InteropServices.RuntimeInformation.IsOSPlatform(System.Runtime.InteropServices.OSPlatform.Linux) ||
                    System.Runtime.InteropServices.RuntimeInformation.IsOSPlatform(System.Runtime.InteropServices.OSPlatform.OSX))
                {
                    // Check common mount directories
                    var mountDirs = new[] { "/mnt", "/media", "/Volumes" }; // /Volumes for macOS
                    
                    foreach (var mountDir in mountDirs)
                    {
                        if (Directory.Exists(mountDir))
                        {
                            try
                            {
                                var subdirs = Directory.GetDirectories(mountDir);
                                foreach (var dir in subdirs)
                                {
                                    var dirInfo = new DirectoryInfo(dir);
                                    // Add mounted directories as network shares
                                    // Typically network mounts on Linux are in /mnt or /media
                                    networkShares.Add(new
                                    {
                                        name = $"{dirInfo.Name} (mount)",
                                        path = dir,
                                        icon = "folder_shared",
                                        isNetworkDrive = true,
                                        mountPoint = mountDir
                                    });
                                }
                            }
                            catch (Exception ex)
                            {
                                _logger.LogWarning(ex, $"Could not access mount directory {mountDir}");
                            }
                        }
                    }
                }
                // Also check for /mnt on Windows (WSL scenarios)
                else if (System.Runtime.InteropServices.RuntimeInformation.IsOSPlatform(System.Runtime.InteropServices.OSPlatform.Windows))
                {
                    // Check if /mnt exists (could be WSL)
                    var wslMountPath = Path.Combine(Path.GetPathRoot(Environment.SystemDirectory), "mnt");
                    if (Directory.Exists(wslMountPath))
                    {
                        try
                        {
                            var subdirs = Directory.GetDirectories(wslMountPath);
                            foreach (var dir in subdirs)
                            {
                                var dirInfo = new DirectoryInfo(dir);
                                networkShares.Add(new
                                {
                                    name = $"{dirInfo.Name} (WSL mount)",
                                    path = dir,
                                    icon = "folder_shared",
                                    isNetworkDrive = true,
                                    isWslMount = true
                                });
                            }
                        }
                        catch (Exception ex)
                        {
                            _logger.LogWarning(ex, "Could not access WSL mount directory");
                        }
                    }
                }
                
                return Ok(networkShares);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting network shares");
                return Ok(new object[0]); // Return empty array on error
            }
        }

        [HttpGet]
        public IActionResult GetFoldersDocument()
        {
            var currentPath = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments); ;

            var list = new List<IFileInfoNode>();

            foreach (var itemFolder in Directory.GetDirectories(currentPath)
                    .Where(_ => !_.Contains("Immagini") &&
                    !_.Contains("Musica") &&
                    !_.Contains("Video"))
                    )
            {
                var node = CreateNodeFolderOnly(itemFolder);
                list.Add(node);

            }

            return Ok(list);
        }
        private string signalRConnectionId;
        

        /// <summary>
        /// Checks if a file is inside a folder that should be ignored according to .mdFoldersIgnore
        /// </summary>
        private bool IsInIgnoredFolder(string filePath, string projectPath)
        {
            // Get all parent folders of the file
            var directory = Path.GetDirectoryName(filePath);
            while (!string.IsNullOrEmpty(directory) && directory.Length > projectPath.Length)
            {
                // Check if this folder should be ignored
                if (_foldersIgnoreService.ShouldIgnoreFolderForProject(directory, projectPath))
                {
                    return true;
                }
                directory = Path.GetDirectoryName(directory);
            }
            return false;
        }

        private bool IsLinkIndexingEnabled()
        {
            try
            {
                var currentPath = GetProjectPath();
                if (string.IsNullOrEmpty(currentPath))
                {
                    _logger.LogWarning("[IsLinkIndexingEnabled] No project path available, defaulting to enabled");
                    return true;
                }

                // Clear NHibernate first-level cache to ensure we read fresh data from the database.
                // This prevents stale cached entities from a previous query in the same scoped session.
                _userSettingsDB.Clear();

                var projectDal = _userSettingsDB.GetDal<Project>();
                var project = projectDal.GetList()
                    .FirstOrDefault(p => p.Path == currentPath);

                if (project == null)
                {
                    // Path from DatabaseManager (normalized via Path.GetFullPath) might differ from DB value.
                    // Try case-insensitive comparison as fallback on Windows.
                    project = projectDal.GetList().ToList()
                        .FirstOrDefault(p => string.Equals(p.Path, currentPath, StringComparison.OrdinalIgnoreCase));

                    if (project != null)
                    {
                        _logger.LogWarning($"[IsLinkIndexingEnabled] Project found with case-insensitive match. DB path: '{project.Path}', Query path: '{currentPath}'");
                    }
                }

                if (project == null)
                {
                    _logger.LogWarning($"[IsLinkIndexingEnabled] Project not found for path '{currentPath}', defaulting to enabled");
                    return true;
                }

                _logger.LogInformation($"[IsLinkIndexingEnabled] Project '{project.Name}' LinkIndexingEnabled={project.LinkIndexingEnabled}");
                return project.LinkIndexingEnabled;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "[IsLinkIndexingEnabled] Could not read LinkIndexingEnabled setting, defaulting to enabled");
                return true;
            }
        }

        /// <summary>
        /// Reads the per-project text-indexing settings (IndexAllTextFiles flag +
        /// effective extension allow-list) for the current project. Defaults to OFF
        /// when the project cannot be resolved: the separate text index is strictly opt-in.
        /// </summary>
        private (bool enabled, System.Collections.Generic.HashSet<string> extensions) GetTextIndexingSettings()
        {
            try
            {
                var currentPath = GetProjectPath();
                if (string.IsNullOrEmpty(currentPath))
                {
                    return (false, null);
                }

                _userSettingsDB.Clear();
                var projectDal = _userSettingsDB.GetDal<Project>();
                var project = projectDal.GetList().FirstOrDefault(p => p.Path == currentPath)
                    ?? projectDal.GetList().ToList()
                        .FirstOrDefault(p => string.Equals(p.Path, currentPath, StringComparison.OrdinalIgnoreCase));

                if (project == null || !project.IndexAllTextFiles)
                {
                    return (false, null);
                }

                var extensions = MdExplorer.Abstractions.Services.TextFileClassifier
                    .GetEffectiveExtensions(project.TextFileExtensions);
                return (true, extensions);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "[GetTextIndexingSettings] Could not read text-indexing settings, defaulting to OFF");
                return (false, null);
            }
        }

        /// <summary>
        /// Chains the SEPARATE text-file indexing after the markdown pipeline finishes,
        /// only when the project opted in. Runs after markdown so it never steals I/O
        /// from the (fast) markdown indexing. Never throws into the caller.
        /// </summary>
        private void ChainTextIndexingAfter(System.Threading.Tasks.Task markdownRun, string connectionId, string currentPath, bool force)
        {
            if (_textIndexingService == null || markdownRun == null)
            {
                return;
            }
            var (enabled, extensions) = GetTextIndexingSettings();
            if (!enabled || extensions == null || extensions.Count == 0)
            {
                return;
            }

            _ = markdownRun.ContinueWith(_ =>
            {
                try
                {
                    return _textIndexingService.RunAsync(connectionId, currentPath, extensions, forceFullReindex: force);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "[ChainTextIndexingAfter] Text indexing failed to start for '{Path}'", currentPath);
                    return System.Threading.Tasks.Task.CompletedTask;
                }
            }, System.Threading.Tasks.TaskScheduler.Default);
        }


        /// <summary>
        /// Forza una reindicizzazione COMPLETA del progetto (ignora i fingerprint
        /// incrementali; gli Id dei MarkdownFile restano stabili). Fire-and-forget:
        /// il progresso arriva al client con gli stessi eventi SignalR della pipeline.
        /// </summary>
        [HttpPost]
        public IActionResult ReindexProject(string connectionId)
        {
            var currentPath = GetProjectPath();
            if (string.IsNullOrEmpty(currentPath) || currentPath == AppDomain.CurrentDomain.BaseDirectory)
            {
                return BadRequest(new { error = MdExplorer.Features.Services.UiText.Say("Nessun progetto aperto per questa connessione", "No project open for this connection") });
            }
            if (_indexingPipelineService == null)
            {
                return StatusCode(503, new { error = MdExplorer.Features.Services.UiText.Say("Indexing pipeline non disponibile", "Indexing pipeline not available") });
            }

            _logger.LogInformation("[ReindexProject] Forced full reindex requested for '{Path}'", currentPath);
            SetFileSystemWatcherEnabled(false); // la pipeline lo riabilita nel suo finally
            var reindexRun = _indexingPipelineService.RunAsync(connectionId, currentPath, IsLinkIndexingEnabled(), forceFullReindex: true);
            ChainTextIndexingAfter(reindexRun, connectionId, currentPath, force: true);
            return Ok(new { started = true });
        }

        /// <summary>
        /// Forces a full rebuild of the SEPARATE text-file index only (leaves the
        /// markdown index untouched). Useful after changing the allow-list. No-op
        /// with 409 when the project has IndexAllTextFiles OFF.
        /// </summary>
        [HttpPost]
        public IActionResult ReindexTextFiles(string connectionId)
        {
            var currentPath = GetProjectPath();
            if (string.IsNullOrEmpty(currentPath) || currentPath == AppDomain.CurrentDomain.BaseDirectory)
            {
                return BadRequest(new { error = MdExplorer.Features.Services.UiText.Say("Nessun progetto aperto per questa connessione", "No project open for this connection") });
            }
            if (_textIndexingService == null)
            {
                return StatusCode(503, new { error = MdExplorer.Features.Services.UiText.Say("Text indexing non disponibile", "Text indexing not available") });
            }

            var (enabled, extensions) = GetTextIndexingSettings();
            if (!enabled || extensions == null || extensions.Count == 0)
            {
                return Conflict(new { error = MdExplorer.Features.Services.UiText.Say("L'indicizzazione dei file di testo è disattivata per questo progetto (IndexAllTextFiles OFF).", "Text file indexing is turned off for this project (IndexAllTextFiles OFF).") });
            }

            _logger.LogInformation("[ReindexTextFiles] Forced text reindex requested for '{Path}'", currentPath);
            _ = _textIndexingService.RunAsync(connectionId, currentPath, extensions, forceFullReindex: true);
            return Ok(new { started = true });
        }

        [HttpGet]
        public async Task<IActionResult> GetShallowStructure(string connectionId)
        {
            _logger.LogWarning("[DIAG] GetShallowStructure CALLED for connectionId: {ConnectionId}", connectionId);
            signalRConnectionId = connectionId;

            var list = new List<IFileInfoNode>();
            var currentPath = GetProjectPath();

            if (currentPath == AppDomain.CurrentDomain.BaseDirectory)
            {
                return Ok(list);
            }

            // ASYNC INDEXING (vedi docs-internal/md-tree-evolution2/passo-async-indexing.md)
            //
            // Cleanup database + IndexAllMarkdownFiles + ParseAllLinks + Embed sono stati
            // spostati in IIndexingPipelineService.RunAsync, eseguito fire-and-forget dopo
            // che questa response è tornata al client. Risultato:
            //   - response: solo costruzione della struttura tree (filesystem walk)
            //   - background: tutto il lavoro DB e link parsing
            //
            // FSW lock: disabilitato qui, riabilitato dalla pipeline al termine.
            // Se la pipeline non si avvia (servizio non disponibile, link indexing
            // disabilitato, errore precoce), il finally riabilita FSW come safety net.
            SetFileSystemWatcherEnabled(false);
            var linkIndexingEnabled = IsLinkIndexingEnabled();
            var pipelineStarted = false;

            // Stato di indicizzazione persistito (incremental indexing): un file è
            // "indexed" se ha un LinksHash dall'ultima run. I flag della response
            // partono da qui invece che da tutto-false: la pipeline emetterà
            // fileIndexed SOLO per il delta dei file cambiati.
            var indexedByPath = linkIndexingEnabled
                ? LoadIndexedFlagsFromDb()
                : null;

            try
            {

            // Per-root scan statistics — emitted as a single summary log at the end of the scan
            // so we can see which top-level folder is dragging the project open time and whether
            // any folder is traversed that should have been ignored.
            var perRootStats = new List<(string Name, ScanStats Stats, long ElapsedMs)>();
            var ignoredRootFolders = new List<string>();
            var scanOverallTimer = System.Diagnostics.Stopwatch.StartNew();
            // L'occhio della radice: qualcosa che l'albero non mostra al primo livello.
            var rootHasHidden = false;

            // Carica solo primo livello di cartelle che contengono file markdown
            // Ordina: cartella harness (.github/.opencode/.claude) prima, poi folder "program", poi alfabetico
            var sortedFolders = SortFoldersWithPriority(
                Directory.GetDirectories(currentPath).Where(_ => !_.Contains(".md")),
                isRootLevel: true,
                projectRoot: currentPath);
            foreach (var itemFolder in sortedFolders)
            {
                // Usa FoldersIgnoreService per filtrare le cartelle da nascondere nell'UI
                if (_foldersIgnoreService.ShouldIgnoreFolderForProject(itemFolder, currentPath))
                {
                    _logger.LogDebug($"[GetShallowStructure] Ignoring folder: '{itemFolder}'");
                    ignoredRootFolders.Add(Path.GetFileName(itemFolder));
                    continue;
                }

                // Usa la logica esistente per determinare se la cartella contiene file markdown
                var rootStats = new ScanStats { Folders = 1 }; // count the root folder itself
                var rootTimer = System.Diagnostics.Stopwatch.StartNew();
                var result = await CreateNodeFolder(itemFolder, rootStats);
                rootTimer.Stop();
                perRootStats.Add((Path.GetFileName(itemFolder), rootStats, rootTimer.ElapsedMilliseconds));

                var node = result.Item1;
                var isEmpty = result.Item2;
                // Una cartella program con dei file si vede anche senza markdown (ProgramFolders);
                // le altre senza markdown restano fuori e accendono l'occhio della radice.
                var shownProgram = isEmpty && ProgramFoldersOf(currentPath).ShowsWithoutMarkdown(itemFolder, currentPath, _foldersIgnoreService);
                if (isEmpty && !shownProgram)
                    rootHasHidden = true;
                if (!isEmpty || shownProgram)
                {
                    // Imposta le proprietà per il caricamento incrementale
                    node.Level = 0;
                    if (linkIndexingEnabled)
                    {
                        var allIndexed = ApplyIndexFlagsFromDb(node, indexedByPath);
                        node.IsIndexed = allIndexed;
                        node.IndexingStatus = allIndexed ? "completed" : "idle";
                    }
                    else
                    {
                        // When link indexing is disabled, mark everything as already indexed
                        // so the UI doesn't block interaction waiting for indexing to complete
                        node.IsIndexed = true;
                        node.IndexingStatus = "completed";
                        MarkChildrenAsIndexed(node);
                    }

                    list.Add(node);
                }
            }
            
            // File nella root
            var rootFiles = Directory.GetFiles(currentPath);
            if (rootFiles.Any(IsRevealableExtraFile))
                rootHasHidden = true;
            foreach (var itemFile in rootFiles.Where(_ => Path.GetExtension(_) == ".md"))
            {
                if (_mdIgnoreService.ShouldIgnorePath(itemFile, GetProjectPath()))
                {
                    continue;
                }
                
                var relativePath = itemFile.Substring(GetProjectPath().Length)
                    .TrimStart(Path.DirectorySeparatorChar, '/');
                var nodeFile = _projectBodyEngine.CreateNodeMdFile(itemFile, relativePath);
                if (IsPromptLabFile(itemFile))
                    nodeFile.Type = "promptlab";
                if (linkIndexingEnabled)
                {
                    var fileIndexed = indexedByPath.TryGetValue(itemFile, out var ok) && ok;
                    nodeFile.IsIndexed = fileIndexed;
                    nodeFile.IndexingStatus = fileIndexed ? "completed" : "idle";
                }
                else
                {
                    nodeFile.IsIndexed = true;
                    nodeFile.IndexingStatus = "completed";
                }
                list.Add(nodeFile);
            }
            
            // Aggiungi nodo empty root
            var nodeempty = new FileInfoNode
            {
                Name = "root",
                FullPath = currentPath,
                Path = currentPath,
                Type = "emptyroot",
                Expandable = false,
                IsIndexed = true,
                HasExtraContent = rootHasHidden,
                TreeNotices = ProgramFolderNotices(currentPath)
            };
            list.Add(nodeempty);
            
            // Inietta nodi externalApp da .mdeapps.json (struttura gerarchica v2)
            var mdeAppsPath = Path.Combine(currentPath, ".mdeapps.json");
            if (System.IO.File.Exists(mdeAppsPath))
            {
                try
                {
                    var appsJson = System.IO.File.ReadAllText(mdeAppsPath);
                    var appsConfig = System.Text.Json.JsonSerializer.Deserialize<MdExplorer.Abstractions.Models.MdeAppsConfig>(
                        appsJson,
                        new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true });

                    // Migrate v1→v2 if needed
                    if (appsConfig != null && (appsConfig.Version != "2" || appsConfig.Tree == null))
                    {
                        appsConfig.Tree = new System.Collections.Generic.List<MdExplorer.Abstractions.Models.MdeTreeNode>();
                        foreach (var a in appsConfig.Apps ?? new System.Collections.Generic.List<MdExplorer.Abstractions.Models.MdeAppDefinition>())
                        {
                            if (!string.IsNullOrWhiteSpace(a.Id))
                                appsConfig.Tree.Add(new MdExplorer.Abstractions.Models.MdeTreeNode { Type = "app", AppId = a.Id });
                        }
                        appsConfig.Version = "2";
                        try
                        {
                            var migJson = System.Text.Json.JsonSerializer.Serialize(appsConfig, new System.Text.Json.JsonSerializerOptions { WriteIndented = true });
                            System.IO.File.WriteAllText(mdeAppsPath, migJson);
                        }
                        catch { /* best-effort migration */ }
                    }

                    var apps = appsConfig?.Apps ?? new System.Collections.Generic.List<MdExplorer.Abstractions.Models.MdeAppDefinition>();
                    var tree = appsConfig?.Tree ?? new System.Collections.Generic.List<MdExplorer.Abstractions.Models.MdeTreeNode>();

                    if (apps.Count > 0)
                    {
                        // Helper: resolve app definition to FileInfoNode
                        FileInfoNode ResolveAppNode(MdExplorer.Abstractions.Models.MdeAppDefinition app, int level)
                        {
                            string execAbs = null;
                            string nodeType = "externalAppNotInstalled";

                            if (!string.IsNullOrWhiteSpace(app.Executable))
                            {
                                execAbs = System.IO.Path.IsPathRooted(app.Executable)
                                    ? app.Executable
                                    : System.IO.Path.GetFullPath(System.IO.Path.Combine(currentPath, app.Executable));
                                nodeType = "externalApp";
                            }
                            else
                            {
                                try
                                {
                                    var installed = _userSettingsDB.GetDal<MdExplorer.Abstractions.Entities.UserDB.InstalledApp>()
                                        .GetList()
                                        .FirstOrDefault(ia => ia.AppId == app.Id);
                                    if (installed != null)
                                    {
                                        execAbs = System.IO.Path.Combine(installed.LocalPath, installed.ExecutableName);
                                        // Verify the executable actually exists; if not, scan the directory
                                        if (!System.IO.File.Exists(execAbs) && System.IO.Directory.Exists(installed.LocalPath))
                                        {
                                            var scanned = System.IO.Directory.GetFiles(installed.LocalPath, "*.exe", System.IO.SearchOption.TopDirectoryOnly)
                                                .Where(f => !System.IO.Path.GetFileName(f).StartsWith("Uninstall", StringComparison.OrdinalIgnoreCase))
                                                .OrderByDescending(f => new System.IO.FileInfo(f).Length)
                                                .FirstOrDefault();
                                            if (scanned != null)
                                            {
                                                execAbs = scanned;
                                                _logger.LogWarning("[GetShallowStructure] InstalledApp '{AppId}' exe '{StoredExe}' not found, resolved to '{Scanned}'",
                                                    app.Id, installed.ExecutableName, System.IO.Path.GetFileName(scanned));
                                            }
                                        }
                                        nodeType = "externalApp";
                                    }
                                }
                                catch (Exception exInstalled)
                                {
                                    _logger.LogWarning(exInstalled, "[GetShallowStructure] Could not query InstalledApp for '{AppId}'", app.Id);
                                }
                            }

                            return new FileInfoNode
                            {
                                Name = app.Name ?? app.Id,
                                Type = nodeType,
                                FullPath = $"__externalapp__{app.Id}",
                                Path = $"__externalapp__{app.Id}",
                                RelativePath = $"__externalapp__{app.Id}",
                                Level = level,
                                Expandable = false,
                                IsIndexed = true,
                                IndexingStatus = "completed",
                                AppId = app.Id,
                                AppExecutable = execAbs,
                                AppArgs = new System.Collections.Generic.List<string>(app.Args ?? new System.Collections.Generic.List<string>()) { "--workspace", currentPath },
                                AppIcon = app.Icon ?? (nodeType == "externalAppNotInstalled" ? "cloud_download" : "launch"),
                                AppDescription = app.Description
                            };
                        }

                        // Build hierarchical structure
                        var appsDict = apps.Where(a => !string.IsNullOrWhiteSpace(a.Id))
                            .ToDictionary(a => a.Id, a => a);

                        var rootNode = new FileInfoNode
                        {
                            Name = "Apps",
                            Type = "externalAppRoot",
                            FullPath = "__externalapps_root__",
                            Path = "__externalapps_root__",
                            RelativePath = "__externalapps_root__",
                            Level = 0,
                            Expandable = true,
                            IsIndexed = true,
                            IndexingStatus = "completed",
                            AppIcon = "rocket_launch"
                        };

                        foreach (var treeNode in tree)
                        {
                            if (treeNode.Type == "category")
                            {
                                var catNode = new FileInfoNode
                                {
                                    Name = treeNode.Name ?? "Category",
                                    Type = "externalAppCategory",
                                    FullPath = $"__externalappcat__{treeNode.Id}",
                                    Path = $"__externalappcat__{treeNode.Id}",
                                    RelativePath = $"__externalappcat__{treeNode.Id}",
                                    Level = 1,
                                    Expandable = true,
                                    IsIndexed = true,
                                    IndexingStatus = "completed",
                                    AppIcon = treeNode.Icon ?? "folder"
                                };

                                if (treeNode.Children != null)
                                {
                                    foreach (var child in treeNode.Children)
                                    {
                                        if (child.Type == "app" && !string.IsNullOrWhiteSpace(child.AppId) && appsDict.ContainsKey(child.AppId))
                                        {
                                            catNode.Childrens.Add(ResolveAppNode(appsDict[child.AppId], 2));
                                        }
                                    }
                                }

                                rootNode.Childrens.Add(catNode);
                            }
                            else if (treeNode.Type == "app" && !string.IsNullOrWhiteSpace(treeNode.AppId) && appsDict.ContainsKey(treeNode.AppId))
                            {
                                rootNode.Childrens.Add(ResolveAppNode(appsDict[treeNode.AppId], 1));
                            }
                        }

                        // Insert root node before emptyroot
                        list.Insert(list.Count > 0 ? list.Count - 1 : 0, rootNode);
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "[GetShallowStructure] Failed to parse .mdeapps.json");
                }
            }

            // Avvia pipeline asincrona: cleanup + IndexAllMarkdownFiles + (link parse + embed se enabled).
            // Fire-and-forget — la pipeline gira sotto IsolatedEngineDB e re-abilita FSW alla fine.
            if (_indexingPipelineService != null)
            {
                var markdownRun = _indexingPipelineService.RunAsync(connectionId, currentPath, linkIndexingEnabled);
                ChainTextIndexingAfter(markdownRun, connectionId, currentPath, force: false);
                pipelineStarted = true;
            }
            else
            {
                _logger.LogWarning("[GetShallowStructure] IIndexingPipelineService not available, indexing skipped");
            }

            // Grafo del codice (sprint 2026-10-09, F1): «generazione della conoscenza» all'apertura — gli script di
            // .mde-code/ cambiati dall'ultima volta entrano in Fuseki (D19). Fire-and-forget, nessuna
            // contesa con l'engine DB. Niente cartella .mde-code = esito vuoto, non un errore.
            // ⚠️ L'albero deve aprirsi anche se il grafo non parte: risolvere i servizi del grafo (Fuseki, estrattori)
            // qui dentro non può far fallire la richiesta. Un errore si scrive per intero nel log, non si nasconde.
            MdExplorer.Features.Services.CodeGraph.ICodeGraphStore codeScriptLoader = null;
            MdExplorer.Services.CodeGraph.ICodeGraphGitAligner codeGraphAligner = null;
            MdExplorer.Services.CodeGraph.ICodeAnalysisService codeAnalysis = null;
            try
            {
                codeScriptLoader = HttpContext?.RequestServices?.GetService<MdExplorer.Features.Services.CodeGraph.ICodeGraphStore>();
                codeGraphAligner = HttpContext?.RequestServices?.GetService<MdExplorer.Services.CodeGraph.ICodeGraphGitAligner>();
                codeAnalysis = HttpContext?.RequestServices?.GetService<MdExplorer.Services.CodeGraph.ICodeAnalysisService>();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "🧩 [CodeGraph] i servizi del grafo del codice non si sono potuti creare: il progetto si apre senza grafo");
            }
            // Caricamento in Fuseki e scansione del codice sono due scelte del progetto su questa macchina (impostazioni →
            // linguaggi del codice), separate. Spente tutte e due, all'apertura non parte niente — nemmeno Java.
            var codeGraphLoad = false;
            var codeGraphScan = false;
            try
            {
                var automatic = HttpContext?.RequestServices?.GetService<MdExplorer.Services.CodeGraph.ICodeGraphAutoScanPreference>();
                codeGraphLoad = automatic?.IsLoadEnabled(currentPath) ?? false;
                codeGraphScan = automatic?.IsEnabled(currentPath) ?? false;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "🧩 [CodeGraph] preferenze del grafo automatico non leggibili: all'apertura il grafo non parte");
            }
            if (codeScriptLoader != null && codeGraphAligner != null && !codeGraphLoad && !codeGraphScan)
            {
                _logger.LogInformation("🧩 [CodeGraph] '{Project}': all'apertura niente caricamento in Fuseki e niente scansione del codice (spenti nelle impostazioni del progetto)", currentPath);
            }
            else if (codeScriptLoader != null && codeGraphAligner != null)
            {
                var codeGraphProjectPath = currentPath;
                _ = Task.Run(async () =>
                {
                    await Task.Yield();
                    try
                    {
                        if (codeGraphLoad)
                        {
                            // git dice quali file del grafo sono cambiati dall'ultimo allineamento (10/12/2026)
                            var alignment = await codeGraphAligner.AlignAutomaticAsync(codeGraphProjectPath);
                            var outcome = alignment.Load;
                            await MdExplorer.Services.CodeGraph.CodeGraphAlignmentNotice.SendAsync(_hubContext, codeGraphProjectPath, alignment);
                            await MdExplorer.Services.CodeGraph.CodeSqlRelinkNotice.SendAsync(_hubContext, codeGraphProjectPath, outcome);
                            if (!outcome.ScriptsFolderMissing)
                            {
                                _logger.LogInformation("🧩 [CodeGraph] '{Project}': {Loaded} script caricati, {Skipped} invariati, {Removed} tolti, {Failed} falliti{Err}",
                                    codeGraphProjectPath, outcome.Loaded, outcome.Skipped, outcome.Removed, outcome.Failed,
                                    outcome.Failed > 0 ? $" — primo errore: {outcome.FirstError}" : string.Empty);
                            }
                        }
                        else _logger.LogInformation("🧩 [CodeGraph] '{Project}': caricamento automatico in Fuseki spento (impostazioni del progetto)", codeGraphProjectPath);
                        // Poi il codice: le cartelle program con dei linguaggi scelti (D16) — git dice che cosa è cambiato (D14).
                        if (codeAnalysis != null && !codeGraphScan)
                        {
                            _logger.LogInformation("🧩 [CodeGraph] '{Project}': scansione automatica del codice spenta (impostazioni del progetto)", codeGraphProjectPath);
                        }
                        else if (codeAnalysis != null)
                        {
                            // All'apertura NON si rifanno gli script di un estrattore cambiato: si contano, e la pagina del grafo avvisa (D25).
                            var analyzed = await codeAnalysis.AnalyzeProjectAsync(codeGraphProjectPath, includeExtractorChanges: false);
                            foreach (var a in analyzed)
                            {
                                if (a.Error != null) _logger.LogWarning("🧩 [CodeGraph] '{Folder}': {Error}", a.Folder, a.Error);
                                else _logger.LogInformation("🧩 [CodeGraph] '{Folder}' ({Mode}): {Files} file, {Reparsed} riparsati, {Removed} script tolti, {Outdated} di un estrattore cambiato lasciati da aggiornare", a.Folder, a.Mode, a.FilesInPerimeter, a.Reparsed, a.ScriptsRemoved, a.OutdatedScripts);
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(ex, "🧩 [CodeGraph] caricamento all'apertura fallito per '{Project}'", codeGraphProjectPath);
                    }
                });
            }

            // ============================ Scan statistics ============================
            // Emit a single summary block so the time-cost per top-level folder is obvious.
            // Sorted by elapsed desc so the worst offenders come first.
            scanOverallTimer.Stop();
            var totalDirs = perRootStats.Sum(p => p.Stats.Folders);
            var totalIgnored = perRootStats.Sum(p => p.Stats.IgnoredFolders);
            var totalFiles = perRootStats.Sum(p => p.Stats.Files);
            var totalIgnoredFiles = perRootStats.Sum(p => p.Stats.IgnoredFiles);
            _logger.LogWarning(
                "📊 [ProjectScan] Total: {Dirs} dirs scanned, {IgnoredDirs} dirs ignored, {Files} .md files, {IgnoredFiles} .md ignored — wall: {Ms} ms",
                totalDirs, totalIgnored, totalFiles, totalIgnoredFiles, scanOverallTimer.ElapsedMilliseconds);
            if (perRootStats.Count > 0)
            {
                _logger.LogWarning("📊 [ProjectScan] Per root folder (sorted by time):");
                foreach (var (name, s, ms) in perRootStats.OrderByDescending(p => p.ElapsedMs))
                {
                    _logger.LogWarning(
                        "    {Root,-40} | {Dirs,6} dirs | {Ignored,5} ignored | {Files,7} files | {Ms,7} ms",
                        TruncatePath(name, 40), s.Folders, s.IgnoredFolders, s.Files, ms);
                }
            }
            if (ignoredRootFolders.Count > 0)
            {
                _logger.LogWarning(
                    "📊 [ProjectScan] Ignored top-level folders (by .mdFoldersIgnore): {List}",
                    string.Join(", ", ignoredRootFolders));
            }

            return Ok(list);

            } // end try
            finally
            {
                // Safety net: se la pipeline non è partita, FSW resterebbe disabilitato per sempre.
                // Se è partita, sarà la pipeline a riabilitarlo (vedi IndexingPipelineService.RunAsync finally).
                if (!pipelineStarted)
                {
                    SetFileSystemWatcherEnabled(true);
                }
            }
        }


        /// <summary>
        /// Returns the DIRECT children of a folder — every file (markdown and non-markdown) plus
        /// every direct subfolder — WITHOUT recursing into subfolders. Backs the folder "eye"
        /// reveal action in the md-tree: the default shallow load hides non-markdown files and
        /// markdown-empty subfolders, this surfaces them on demand, one level at a time.
        /// <para>Each returned subfolder carries its own <see cref="IFileInfoNode.HasExtraContent"/>
        /// (computed shallow, "does a reveal here return anything?") so the caller can drill in
        /// incrementally without the eye ever promising content this call would not return.</para>
        /// </summary>
        [HttpGet]
        public IActionResult GetFolderExtraContent(string path, string connectionId)
        {
            var projectPath = GetProjectPath();
            if (string.IsNullOrEmpty(projectPath))
                return BadRequest("Project path unavailable.");

            var fullFolderPath = ResolveInsideProject(projectPath, path);
            if (fullFolderPath == null)
                return BadRequest("Path is outside the project root.");
            if (!Directory.Exists(fullFolderPath))
                return NotFound($"Folder not found: {path}");

            var list = new List<IFileInfoNode>();

            // Direct subfolders — surfaced but NOT explored (incremental reveal).
            foreach (var itemFolder in SortFoldersWithPriority(
                         Directory.GetDirectories(fullFolderPath).Where(_ => !_.Contains(".md")),
                         isRootLevel: false, projectRoot: projectPath))
            {
                if (_foldersIgnoreService.ShouldIgnoreFolderForProject(itemFolder, projectPath))
                    continue;

                var relative = itemFolder.Substring(projectPath.Length);
                list.Add(new FileInfoNode
                {
                    Name = Path.GetFileName(itemFolder),
                    FullPath = itemFolder,
                    Path = relative,
                    RelativePath = relative,
                    Type = "folder",
                    DevelopmentTags = LoadDevelopmentTags(itemFolder, projectPath),
                    HasToc = FolderHasToc(itemFolder),
                    HasExtraContent = FolderHasRevealableContent(itemFolder, projectPath),
                    Expandable = true
                });
            }

            // Every direct file. Markdown files get a normal md node (so a revealed subfolder's
            // markdown behaves like the rest of the tree); non-markdown files become genericFile
            // leaves. The folder's own TOC sidecar is excluded (already surfaced via HasToc).
            foreach (var itemFile in Directory.GetFiles(fullFolderPath))
            {
                if (itemFile.EndsWith(".md.directory", StringComparison.OrdinalIgnoreCase))
                    continue;

                var relative = itemFile.Substring(projectPath.Length);
                if (Path.GetExtension(itemFile) == ".md")
                {
                    if (_mdIgnoreService.ShouldIgnorePath(itemFile, projectPath))
                        continue;
                    var mdNode = _projectBodyEngine.CreateNodeMdFile(itemFile, relative);
                    if (IsPromptLabFile(itemFile))
                        mdNode.Type = "promptlab";
                    list.Add(mdNode);
                }
                else
                {
                    list.Add(new FileInfoNode
                    {
                        Name = Path.GetFileName(itemFile),
                        FullPath = itemFile,
                        Path = relative,
                        RelativePath = relative,
                        Type = "genericFile",
                        IsTextFile = IsReadableTextFile(itemFile),
                        Expandable = false
                    });
                }
            }

            return Ok(list);
        }

        /// <summary>
        /// True when a reveal of <paramref name="folder"/> would return at least one node — any
        /// non-ignored markdown file, any non-markdown file (excluding the TOC sidecar), or any
        /// non-ignored direct subfolder. Keeps a revealed subfolder's eye truthful.
        /// </summary>
        /// <summary>
        /// Whether a revealed file can be shown as text (<see cref="TextFileView.IsText(string)"/>).
        /// A file that cannot be read now (locked, gone) is not offered: the click would only
        /// fail. It is logged, not hidden.
        /// </summary>
        private bool IsReadableTextFile(string path)
        {
            try
            {
                return TextFileView.IsText(path);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                _logger.LogWarning(ex, "[GetFolderExtraContent] Cannot read {Path} to tell whether it is text", path);
                return false;
            }
        }

        private bool FolderHasRevealableContent(string folder, string projectPath) =>
            FolderRevealableContent.Has(folder, projectPath, _mdIgnoreService, _foldersIgnoreService);

        /// <summary>
        /// Resolves a client-supplied path (relative to the project root, or an absolute path
        /// already inside it) to a canonical absolute path, refusing anything that escapes the
        /// project root. Accepts both '/' and '\' separators. Returns null when the path is empty
        /// or would resolve outside the root.
        /// </summary>
        private static string ResolveInsideProject(string projectPath, string requested)
        {
            if (string.IsNullOrWhiteSpace(requested))
                return null;

            var sep = Path.DirectorySeparatorChar;
            var normalized = requested.Replace('/', sep).Replace('\\', sep);

            var candidate = Path.IsPathRooted(normalized)
                ? normalized
                : Path.Combine(projectPath, normalized.TrimStart(sep));

            var full = Path.GetFullPath(candidate);
            var rootFull = Path.GetFullPath(projectPath);

            if (full.Equals(rootFull, StringComparison.OrdinalIgnoreCase))
                return full;
            if (full.StartsWith(rootFull.TrimEnd(sep) + sep, StringComparison.OrdinalIgnoreCase))
                return full;

            return null;
        }

        [HttpPost]
        public IActionResult CloneTimerMd([FromBody] FileInfoNode fileData)
        {
            SetFileSystemWatcherEnabled(false);

            var allText = System.IO.File.ReadAllText(fileData.FullPath);
            string destFullPath, destRelativePath;
            (allText, destFullPath, destRelativePath) = PrepareClone(fileData, allText);
            System.IO.File.WriteAllText(destFullPath, allText);
            // Devo preparare il nuovo file di risposta
            List<IFileInfoNode> list = PrepareListToGetBack(Path.GetFileName(destFullPath), destFullPath, destRelativePath);
            SetFileSystemWatcherEnabled(true);
            return Ok(list);
        }

        private (string, string, string) PrepareClone(FileInfoNode fileData, string allText)
        {
            var destFullPath = fileData.FullPath;
            var destRelativePath = fileData.RelativePath;
            var fileName = Path.GetFileName(fileData.FullPath);

            var stringDatePattern = new Regex(@"([0-9][0-9][0-9][0-9][-][0-9][0-9][-][0-9][0-9]).*");
            var matchesOnFileName = stringDatePattern.Matches(fileName);
            var currentDate = DateTime.Now.ToString("yyyy-MM-dd");

            foreach (Match item in matchesOnFileName)
            {
                destFullPath = destFullPath.Replace(item.Groups[1].Value, currentDate);
                destRelativePath = destRelativePath.Replace(item.Groups[1].Value, currentDate);
                var getTitle = new Regex(@"(#.+?)([0-9][0-9][0-9][0-9][-][0-9][0-9][-][0-9][0-9])(.*)");
                var match = getTitle.Match(allText);
                var firstPart = match.Groups[1].Value;
                var dateToReplace = match.Groups[2].Value;
                var lastPart = match.Groups[3].Value;
                var finalRowString = firstPart + currentDate + lastPart;
                allText = allText.Replace(match.Groups[0].Value, finalRowString);
            }

            return (allText, destFullPath, destRelativePath);
        }

        /// <summary>
        /// It helps to create new Markdown when on client:right click and then: create new markdow
        /// </summary>
        /// <param name="fileData"></param>
        /// <returns></returns>
        [HttpPost]
        public IActionResult CreateNewMd([FromBody] NewFile fileData)
        {
            SetFileSystemWatcherEnabled(false);

            // DEBUG LOGGING
            _logger.LogWarning("=== CreateNewMd DEBUG START ===");
            _logger.LogWarning("fileData.DirectoryPath: [{DirectoryPath}]", fileData.DirectoryPath);
            _logger.LogWarning("fileData.DirectoryLevel: [{DirectoryLevel}]", fileData.DirectoryLevel);
            _logger.LogWarning("fileData.Title: [{Title}]", fileData.Title);
            _logger.LogWarning("GetProjectPath(): [{ProjectPath}]", GetProjectPath());

            var goodMdRuleFileNameShouldBeSameAsTitle =
                    _goodRules.First(_ => _.GetType() ==
                        typeof(GoodMdRuleFileNameShouldBeSameAsTitle)) as GoodMdRuleFileNameShouldBeSameAsTitle;

            var title = goodMdRuleFileNameShouldBeSameAsTitle.GetTitle(fileData.Title) + ".md";
            var fullPath = fileData.DirectoryPath + Path.DirectorySeparatorChar + title;

            _logger.LogWarning("title: [{Title}]", title);
            _logger.LogWarning("fullPath (before root check): [{FullPath}]", fullPath);

            if (fileData.DirectoryLevel == 0 && fileData.DirectoryPath == "root")
            {
                fullPath = GetProjectPath() + Path.DirectorySeparatorChar + title;
                _logger.LogWarning("fullPath (after root check - CHANGED): [{FullPath}]", fullPath);
            }
            else
            {
                _logger.LogWarning("fullPath (after root check - NOT changed, condition was false)");
            }

            // Text Document Management
            var templateContent = string.Empty;

            if (fileData.DocumentType == "promptlab")
            {
                // PromptLab template — custom YAML front matter + card scaffold
                var now = DateTime.UtcNow.ToString("o");
                templateContent = string.Concat(
                    "---\r\n",
                    "promptlab: true\r\n",
                    "version: 1\r\n",
                    $"title: {fileData.Title}\r\n",
                    "model: gpt-4o\r\n",
                    "mode: prompt\r\n",
                    $"created: {now}\r\n",
                    $"updated: {now}\r\n",
                    "---\r\n",
                    "\r\n",
                    "## Card: Nuova Card\r\n",
                    "\r\n",
                    "<!-- promptlab-card-id: card-001 -->\r\n",
                    "\r\n",
                    "### Parametri\r\n",
                    "\r\n",
                    "| Nome | Tipo | Valore |\r\n",
                    "|------|------|--------|\r\n",
                    "\r\n",
                    "### Prompt\r\n",
                    "\r\n",
                    "[Scrivi qui il tuo prompt o usa la chat per svilupparlo]\r\n"
                );
            }
            else
            {
                var snippetTextDocument = _snippets.Where(_ => _.Id == 0).FirstOrDefault();
                var dictParam = new DictionarySnippetParam();
                dictParam.Add(ParameterName.StringDocumentTitle, fileData.Title);
                dictParam.Add(ParameterName.ProjectPath, GetProjectPath());
                dictParam.Add(ParameterName.DocumentType, fileData.DocumentType);
                templateContent = snippetTextDocument.GetSnippet(dictParam);


                // Additional Template
                var snippet = _snippets.Where(_ => _.Id == fileData.documentTypeId && _.Id != 0).FirstOrDefault();
                if (snippet != null)
                {
                    snippet.SetAssets(fullPath);
                    var addtionalTemplateContent = snippet.GetSnippet(dictParam);
                    templateContent = string.Concat(templateContent, addtionalTemplateContent);
                }
            }

            // write content
            var relativePath = fullPath.Replace(GetProjectPath(), string.Empty, StringComparison.OrdinalIgnoreCase);
            _logger.LogWarning("relativePath (after Replace): [{RelativePath}]", relativePath);

            // F3 di OKF: in un progetto nato OKF o migrato il documento nasce già con type e con le chiavi di MDE sotto mde:.
            templateContent = MdExplorer.Services.Okf.OkfNewDocument.Shape(
                HttpContext.RequestServices.GetService(typeof(MdExplorer.Services.IProjectMetadataService)) as MdExplorer.Services.IProjectMetadataService,
                GetProjectPath(), relativePath, templateContent);

            System.IO.File.WriteAllText(fullPath, templateContent);


            // prepare data to raise back
            List<IFileInfoNode> list = PrepareListToGetBack(title, fullPath, relativePath);
            SetFileSystemWatcherEnabled(true);

            // Invia evento SignalR per il nuovo file creato
            var newFileNode = new
            {
                Name = title,
                FullPath = fullPath,
                Path = relativePath,
                RelativePath = relativePath,
                Type = "mdFile",
                Level = CalculateFileLevel(relativePath),
                Expandable = false,
                IsIndexed = true,
                IndexingStatus = "completed"
            };
            
            _ = Task.Run(async () =>
            {
                try
                {
                    await _hubContext.Clients.All.SendAsync("markdownFileCreated", newFileNode);
                    _logger.LogInformation($"📡 SignalR event 'markdownFileCreated' sent for: {title}");
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, $"❌ Error sending SignalR event for: {title}");
                }
            });
            
            return Ok(list);
        }

        private int CalculateFileLevel(string relativePath)
        {
            // Rimuovi il separatore iniziale se presente
            var cleanPath = relativePath.TrimStart(Path.DirectorySeparatorChar);
            
            if (string.IsNullOrEmpty(cleanPath))
            {
                return 0; // File nella root
            }
            
            // Conta il numero di separatori per determinare il livello
            return cleanPath.Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries).Length - 1;
        }

        private List<IFileInfoNode> PrepareListToGetBack(string title, string fullPath, string relativePath)
        {
            _logger.LogWarning("=== PrepareListToGetBack DEBUG ===");
            _logger.LogWarning("INPUT - title: [{Title}]", title);
            _logger.LogWarning("INPUT - fullPath: [{FullPath}]", fullPath);
            _logger.LogWarning("INPUT - relativePath: [{RelativePath}]", relativePath);

            var list = new List<IFileInfoNode>();
            var relativeSplitted = relativePath.Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries).SkipLast(1);

            _logger.LogWarning("relativeSplitted (after Split and SkipLast): [{Splitted}]", string.Join(" | ", relativeSplitted));
            _logger.LogWarning("relativeSplitted count: [{Count}]", relativeSplitted.Count());

            var dynamicRelativePath = string.Empty;
            var currentLevel = 0;
            foreach (var item in relativeSplitted)
            {
                dynamicRelativePath =
                        relativeSplitted.First() == item ? string.Empty : dynamicRelativePath + Path.DirectorySeparatorChar.ToString();
                dynamicRelativePath += item;

                _logger.LogWarning("FOLDER NODE - Name: [{Name}], dynamicRelativePath: [{DynamicPath}], Level: [{Level}]",
                    item, dynamicRelativePath, currentLevel);

                var node = new FileInfoNode
                {
                    Name = item,
                    FullPath = GetProjectPath() + Path.DirectorySeparatorChar + dynamicRelativePath,
                    RelativePath = dynamicRelativePath,
                    Path = dynamicRelativePath,
                    Type = "folder",
                    Level = currentLevel,
                };
                currentLevel++;
                list.Add(node);
            }
            var nodeFile = new FileInfoNode
            {
                Name = title,
                FullPath = fullPath,
                Path = relativePath,
                RelativePath = relativePath,
                Type = "mdFile",
                Level = currentLevel,
            };
            list.Add(nodeFile);

            _logger.LogWarning("FILE NODE - Name: [{Name}], Path: [{Path}], Level: [{Level}]", title, relativePath, currentLevel);
            _logger.LogWarning("TOTAL NODES RETURNED: [{Count}]", list.Count);
            _logger.LogWarning("=== PrepareListToGetBack DEBUG END ===");

            return list;
        }

        [HttpPost]
        public IActionResult CreateNewDirectoryEx([FromBody] NewDirectory fileData)
        {
            SetFileSystemWatcherEnabled(false);
            var fullPath = fileData.DirectoryPath + Path.DirectorySeparatorChar +
                fileData.DirectoryName.Replace(" ","-");
            Directory.CreateDirectory(fullPath);

            SetFileSystemWatcherEnabled(true);
            return Ok(fileData);
        }

        [HttpGet]
        public IActionResult GetBookmarks(string projectId)
        {
            _userSettingsDB.BeginTransaction();
            var bookmarkDal = _userSettingsDB.GetDal<Bookmark>();
            var guidProjectId = new Guid(projectId);
            var bookmarkList = bookmarkDal.GetList()
                .Where(_ => _.Project.Id == guidProjectId)
                .OrderBy(_ => _.SortOrder).ThenBy(_ => _.Name)
                .Select(_ =>
                     new { _.Id, _.Name, _.FullPath, _.SortOrder, ProjectId = _.Project.Id }
                ).ToList();
            _userSettingsDB.Commit();

            // Labels are resolved live (title → file name) so they never go stale;
            // duplicates get the parent folder appended, VS Code tab style.
            var resolved = bookmarkList
                .Select(_ => new
                {
                    _.Id,
                    _.Name,
                    _.FullPath,
                    _.SortOrder,
                    _.ProjectId,
                    DisplayName = ResolveBookmarkTitle(_.FullPath) ?? _.Name
                }).ToList();

            var duplicatedLabels = resolved
                .GroupBy(_ => _.DisplayName, StringComparer.OrdinalIgnoreCase)
                .Where(g => g.Count() > 1)
                .Select(g => g.Key)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            var response = resolved.Select(_ => new
            {
                _.Id,
                _.Name,
                _.FullPath,
                _.SortOrder,
                _.ProjectId,
                DisplayName = duplicatedLabels.Contains(_.DisplayName)
                    ? $"{_.DisplayName} — {GetBookmarkParentFolderName(_.FullPath)}"
                    : _.DisplayName
            }).ToList();

            return Ok(response);
        }

        /// <summary>
        /// Reads the head of the bookmarked file and extracts its document title
        /// (front matter "title:" or first H1). Null when the file is missing,
        /// unreadable or has no title — the caller falls back to the stored name.
        /// </summary>
        private static string ResolveBookmarkTitle(string fullPath)
        {
            const int headChars = 8 * 1024;
            try
            {
                if (string.IsNullOrEmpty(fullPath) || !System.IO.File.Exists(fullPath)) return null;
                using var reader = new StreamReader(fullPath);
                var buffer = new char[headChars];
                var read = reader.Read(buffer, 0, headChars);
                return MarkdownTitleExtractor.ExtractTitle(new string(buffer, 0, read));
            }
            catch (IOException)
            {
                return null;
            }
        }

        // Last directory segment of the path, tolerant of both separators
        // (bookmarks created on Windows may carry '\' even when read elsewhere).
        private static string GetBookmarkParentFolderName(string fullPath)
        {
            if (string.IsNullOrEmpty(fullPath)) return string.Empty;
            var segments = fullPath.Split(new[] { '/', '\\' }, StringSplitOptions.RemoveEmptyEntries);
            return segments.Length >= 2 ? segments[segments.Length - 2] : string.Empty;
        }

        [HttpPost]
        public IActionResult ToggleBookmark([FromBody] ToggleBookmarkRequest request)
        {
            _userSettingsDB.BeginTransaction();
            var bookmarkDal = _userSettingsDB.GetDal<Bookmark>();
            var bookmarkDb= bookmarkDal.GetList().Where(_ => _.Project.Id == request.ProjectId 
                                                        && _.FullPath == request.FullPath).FirstOrDefault();
            if (bookmarkDb != null)
            {
                bookmarkDal.Delete(bookmarkDb);
            }
            else
            {
                var projectDal = _userSettingsDB.GetDal<Project>();
                var currentProject = projectDal.GetList().Where(_ => _.Id == request.ProjectId).FirstOrDefault();
                // Ok, pay attention, here we are managing TOGGLE
                // New bookmarks are appended at the end of the ordered list.
                var nextSortOrder = currentProject.Bookmarks.Count == 0
                    ? 0
                    : currentProject.Bookmarks.Max(_ => _.SortOrder) + 1;
                var bookmark = new Bookmark { FullPath = request.FullPath, Name = request.Name, SortOrder = nextSortOrder, Project = currentProject };
                currentProject.Bookmarks.Add(bookmark);
                projectDal.Save(currentProject);

            }
            _userSettingsDB.Commit();

            return Ok(request);
        }

        [HttpPost]
        public IActionResult ReorderBookmarks([FromBody] ReorderBookmarksRequest request)
        {
            _userSettingsDB.BeginTransaction();
            var bookmarkDal = _userSettingsDB.GetDal<Bookmark>();
            var bookmarks = bookmarkDal.GetList()
                .Where(_ => _.Project.Id == request.ProjectId)
                .ToList();

            // The client sends the FullPaths in the desired order; each bookmark's
            // SortOrder becomes its index in that list. Paths not present are left untouched.
            for (var index = 0; index < request.OrderedFullPaths.Length; index++)
            {
                var fullPath = request.OrderedFullPaths[index];
                var bookmark = bookmarks.FirstOrDefault(_ => _.FullPath == fullPath);
                if (bookmark != null)
                {
                    bookmark.SortOrder = index;
                    bookmarkDal.Save(bookmark);
                }
            }
            _userSettingsDB.Commit();

            return Ok(request);
        }

        [HttpPost]
        public IActionResult CreateNewDirectory([FromBody] NewDirectory fileData)
        {
            SetFileSystemWatcherEnabled(false);

            var fullPath = fileData.DirectoryPath + Path.DirectorySeparatorChar +
                fileData.DirectoryName.Replace(" ", "-"); ;
            if (fileData.DirectoryLevel == 0 && fileData.DirectoryPath == "root")
            {
                fullPath = GetProjectPath() + Path.DirectorySeparatorChar + fileData.DirectoryName;
            }

            Directory.CreateDirectory(fullPath);
            var relativePath = fullPath.Replace(GetProjectPath(), string.Empty, StringComparison.OrdinalIgnoreCase);

            var list = new List<IFileInfoNode>();
            var relativeSplitted = relativePath.Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries).SkipLast(1);

            var dynamicRelativePath = string.Empty;
            var currentLevel = 0;
            foreach (var item in relativeSplitted)
            {
                dynamicRelativePath =
                        relativeSplitted.First() == item ? string.Empty : dynamicRelativePath + Path.DirectorySeparatorChar.ToString();
                dynamicRelativePath += item;

                var node = new FileInfoNode
                {
                    Name = item,
                    FullPath = GetProjectPath() + Path.DirectorySeparatorChar + dynamicRelativePath,
                    RelativePath = dynamicRelativePath,
                    Path = dynamicRelativePath,
                    Type = "folder",
                    Level = currentLevel,
                };
                currentLevel++;
                list.Add(node);
            }
            var nodeFile = new FileInfoNode
            {
                Name = fileData.DirectoryName.Replace(" ", "-"),
                FullPath = fullPath,
                Path =  relativePath,
                RelativePath = relativePath,
                Type = "folder",
                Level = currentLevel,
            };
            list.Add(nodeFile);
            SetFileSystemWatcherEnabled(true);
            return Ok(list);
        }

        private void SaveRealationships(IList<IFileInfoNode> list, Guid? parentId = null)
        {
            // clean all data
           
            var relDal = GetEngineDB().GetDal<MarkdownFile>();

            foreach (var item in list)
            {
                var markdownFile = new MarkdownFile
                {
                    FileName = item.Name,
                    Path = item.FullPath,
                    FileType = "File"
                };
                if (item.Childrens.Count > 0)
                {
                    _hubContext.Clients.Client(connectionId: signalRConnectionId)
                    .SendAsync("indexingFolder", markdownFile.FileName).Wait();
                    markdownFile.FileType = "Folder";
                    SaveRealationships(item.Childrens, markdownFile.Id);
                }
                relDal.Save(markdownFile);
                SaveLinksFromMarkdown( markdownFile);
            }

        }

        //private void SaveLinksFromMarkdown(IFileInfoNode item,
        //    MarkdownFile relationship)
        //{
        //    var linkInsideMarkdownDal = GetEngineDB().GetDal<LinkInsideMarkdown>();
        //    foreach (var getModifier in _getModifiers)
        //    {
        //        var linksToStore = relationship.FileType == "File" ? getModifier.GetLinksFromFile(item.FullPath) : new List<LinkDetail>().ToArray();
        //        foreach (var singleLink in linksToStore)
        //        {
        //            // manage relative path
        //            var fullPath = Path.GetDirectoryName(item.FullPath)
        //                + Path.DirectorySeparatorChar
        //                + singleLink.LinkPath.Replace('/', Path.DirectorySeparatorChar);

        //            // manage absolute path in link
        //            if (singleLink.LinkPath.StartsWith("/"))
        //            {
        //                fullPath = GetProjectPath()
        //                    + singleLink.LinkPath.Replace('/', Path.DirectorySeparatorChar);
        //            }

        //            var normalizedFullPath = _helper.NormalizePath(fullPath);
                    
        //            var context = Path.GetDirectoryName(relationship.Path)
        //                .Replace(GetProjectPath(), string.Empty)
        //                .Replace(Path.DirectorySeparatorChar, '/');
        //            var linkToStore = new LinkInsideMarkdown
        //            {
        //                FullPath = normalizedFullPath,
        //                Path = singleLink.LinkPath,
        //                MdTitle = singleLink.MdTitle,
        //                HTMLTitle = singleLink.HTMLTitle,
        //                Source = getModifier.GetType().Name,
        //                LinkedCommand = singleLink.LinkedCommand,
        //                SectionIndex = singleLink.SectionIndex,
        //                MarkdownFile = relationship,
        //                MdContext = context,
        //            };
        //            linkInsideMarkdownDal.Save(linkToStore);
        //        }
        //    }

        //}

        //private FileInfoNode CreateNodeMdFile(string itemFile)
        //{
        //    var patchedItemFile = itemFile.Substring(GetProjectPath().Length);
        //    var node = new FileInfoNode
        //    {
        //        Name = Path.GetFileName(itemFile),
        //        FullPath = itemFile,
        //        Path = patchedItemFile,
        //        RelativePath = patchedItemFile,
        //        Type = "mdFile"
        //    };
        //    return node;
        //}

        private async Task<(FileInfoNode, bool)> CreateNodeFolder(string itemFolder, ScanStats stats = null)
        {
            var projectPath = GetProjectPath();
            var patchedItemFolfer = itemFolder.Substring(projectPath.Length);
            var node = new FileInfoNode
            {
                Name = Path.GetFileName(itemFolder),
                FullPath = itemFolder,
                RelativePath =
                    patchedItemFolfer,
                Path = patchedItemFolfer,
                Type = "folder",
                DevelopmentTags = LoadDevelopmentTags(itemFolder, projectPath),
                HasToc = FolderHasToc(itemFolder)
            };
            var isEmpty = await ExploreNodes(node, itemFolder, stats);
            return (node, isEmpty);
        }

        /// <summary>
        /// True when <paramref name="filePath"/> is a file the md-tree does not already show and
        /// that is worth surfacing via the folder "reveal extra content" action. Excludes markdown
        /// files (shown natively) and the folder's generated TOC sidecar (<c>&lt;dirname&gt;.md.directory</c>,
        /// already surfaced via <see cref="IFileInfoNode.HasToc"/>).
        /// <para>Both the <see cref="IFileInfoNode.HasExtraContent"/> flag and
        /// <c>GetFolderExtraContent</c> use this predicate so the eye never promises content the
        /// reveal call would not return.</para>
        /// </summary>
        private static bool IsRevealableExtraFile(string filePath) => FolderRevealableContent.IsExtraFile(filePath);

        /// <summary>
        /// True when the folder owns its generated TOC file (<c>&lt;dirname&gt;.md.directory</c>).
        /// Drives the clickable document icon shown on the folder node in the md-tree.
        /// </summary>
        private static bool FolderHasToc(string itemFolder)
        {
            try
            {
                var tocFileName = Path.GetFileName(itemFolder) + ".md.directory";
                return System.IO.File.Exists(Path.Combine(itemFolder, tocFileName));
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// Cumulative scan counters used by <see cref="GetShallowStructure"/> to emit a per-root-folder
        /// statistics log. Helps spot folders that drag the scan down or get traversed when they
        /// should be ignored.
        /// </summary>
        private sealed class ScanStats
        {
            public int Folders;
            public int IgnoredFolders;
            public int Files;
            public int IgnoredFiles;
        }

        private static string TruncatePath(string s, int max)
        {
            if (string.IsNullOrEmpty(s) || s.Length <= max) return s;
            return s.Substring(0, max - 1) + "…";
        }

        private async Task<(FileInfoNode, bool)> CreateNodeFolder(string itemFolder, string connectionId)
        {
            var projectPath = GetProjectPath(connectionId);
            var patchedItemFolfer = itemFolder.Substring(projectPath.Length);
            var node = new FileInfoNode
            {
                Name = Path.GetFileName(itemFolder),
                FullPath = itemFolder,
                RelativePath =
                    patchedItemFolfer,
                Path = patchedItemFolfer,
                Type = "folder",
                DevelopmentTags = LoadDevelopmentTags(itemFolder, projectPath),
                HasToc = FolderHasToc(itemFolder)
            };
            var isEmpty = await ExploreNodes(node, itemFolder, connectionId);
            return (node, isEmpty);
        }

        private FileInfoNode CreateNodeFolderOnly(string itemFolder, string projectRoot = null)
        {
            projectRoot ??= GetProjectPath();
            var patchedItemFolfer = itemFolder;
            var node = new FileInfoNode
            {
                Name = Path.GetFileName(itemFolder),
                FullPath = itemFolder,
                Path = patchedItemFolfer,
                Type = "folder",
                DevelopmentTags = LoadDevelopmentTags(itemFolder, projectRoot),
                HasToc = FolderHasToc(itemFolder)
            };
            ExploreNodesFolderOnly(node, itemFolder, projectRoot);
            return node;
        }

        /// <summary>
        /// Checks if a markdown file has promptlab: true in its YAML front matter
        /// and is located inside a folder named "promptlab".
        /// <para>
        /// Performance: the precondition is "the file lives inside a folder named promptlab".
        /// We check the path segments first — almost no project file is inside such a folder,
        /// so the StreamReader.Open is skipped for ~99% of files on a large project (e.g.
        /// 7000 .md files → only a handful of opens instead of 7000). Without this fast-skip
        /// the per-file cost is dominated by disk I/O.
        /// </para>
        /// </summary>
        private bool IsPromptLabFile(string filePath)
        {
            try
            {
                if (!filePath.EndsWith(".md", StringComparison.OrdinalIgnoreCase))
                    return false;

                // Fast skip: only proceed if any folder segment in the path is literally "promptlab".
                var marker1 = Path.DirectorySeparatorChar + "promptlab" + Path.DirectorySeparatorChar;
                var marker2 = Path.AltDirectorySeparatorChar + "promptlab" + Path.AltDirectorySeparatorChar;
                if (filePath.IndexOf(marker1, StringComparison.OrdinalIgnoreCase) < 0 &&
                    filePath.IndexOf(marker2, StringComparison.OrdinalIgnoreCase) < 0)
                {
                    return false;
                }

                // Read only the first ~10 lines looking for YAML front matter with promptlab: true
                using var reader = new StreamReader(filePath);
                var firstLine = reader.ReadLine();
                if (firstLine == null || firstLine.Trim() != "---")
                    return false;

                for (int i = 0; i < 10; i++)
                {
                    var line = reader.ReadLine();
                    if (line == null)
                        break;
                    if (line.Trim() == "---")
                        break; // end of front matter
                    if (line.Trim().Equals("promptlab: true", StringComparison.OrdinalIgnoreCase))
                        return true;
                }
                return false;
            }
            catch (Exception ex)
            {
                _logger.LogDebug(ex, "[IsPromptLabFile] Failed to check front matter for '{FilePath}'", filePath);
                return false;
            }
        }

        // Per-request memoization: reads and YAML-parses ".development.yml" once per project root
        // and reuses the parsed Folders list for all subsequent folder lookups. Without this we
        // would re-read+re-parse the file once per folder (and twice when SortFoldersWithPriority
        // is in play), which on a project with ~800 folders meant ~1500 disk reads + YAML parses
        // in a single GetShallowStructure scan.
        // The controller is registered scoped → this dictionary lives only for one HTTP request,
        // so there is no stale-cache risk across edits to .development.yml.
        private Dictionary<string, List<DevelopmentFolder>> _devTagsByProjectRoot;
        private ProgramFolders _programFolders;

        /// <summary>The program folders of <c>.development.yml</c>, read once per request (one project).</summary>
        private ProgramFolders ProgramFoldersOf(string projectRoot) =>
            _programFolders ??= ProgramFolders.From(projectRoot, GetOrLoadDevelopmentFolders(projectRoot));

        /// <summary>
        /// The program folders the tree cannot show, said instead of left out in silence: the folder is gone
        /// from the disk (the row in <c>.development.yml</c> stays, the user decides), or it is ignored by
        /// <c>.mdFoldersIgnore</c> (the ignore wins).
        /// </summary>
        private List<string> ProgramFolderNotices(string projectRoot)
        {
            var notices = new List<string>();
            foreach (var folder in ProgramFoldersOf(projectRoot).Paths.OrderBy(_ => _, StringComparer.OrdinalIgnoreCase))
            {
                var relative = Path.GetRelativePath(projectRoot, folder);
                if (!Directory.Exists(folder))
                    notices.Add(MdExplorer.Features.Services.UiText.Say(
                        $"La cartella program «{relative}» del .development.yml non esiste sul disco.",
                        $"The program folder «{relative}» in .development.yml does not exist on disk."));
                else if (IsFolderOrAncestorIgnored(folder, projectRoot))
                    notices.Add(MdExplorer.Features.Services.UiText.Say(
                        $"La cartella program «{relative}» non si vede: è esclusa da .mdFoldersIgnore.",
                        $"The program folder «{relative}» is not shown: .mdFoldersIgnore excludes it."));
            }
            return notices.Count > 0 ? notices : null;
        }

        /// <summary>The folder or one of the folders above it, up to the project root, is ignored.</summary>
        private bool IsFolderOrAncestorIgnored(string folder, string projectRoot)
        {
            var root = Path.GetFullPath(projectRoot).TrimEnd(Path.DirectorySeparatorChar);
            for (var d = new DirectoryInfo(folder); d != null && !d.FullName.TrimEnd(Path.DirectorySeparatorChar).Equals(root, StringComparison.OrdinalIgnoreCase); d = d.Parent)
                if (_foldersIgnoreService.ShouldIgnoreFolderForProject(d.FullName, projectRoot))
                    return true;
            return false;
        }

        /// <summary>
        /// Loads development tags from .development.yml file in the specified folder.
        /// The underlying YAML file is read once per project root and cached for the lifetime
        /// of this controller instance (one HTTP request).
        /// </summary>
        /// <param name="folderPath">Path to the folder to check for .development.yml</param>
        /// <param name="projectRoot">Optional project root path. If not provided, will be searched using FindProjectRoot (which may fail for nested git repos)</param>
        /// <returns>List of development tags, empty if file doesn't exist or parsing fails</returns>
        private List<string> LoadDevelopmentTags(string folderPath, string projectRoot = null)
        {
            try
            {
                if (string.IsNullOrEmpty(projectRoot))
                {
                    projectRoot = FindProjectRoot(folderPath);
                }
                if (string.IsNullOrEmpty(projectRoot))
                {
                    return new List<string>();
                }

                var folders = GetOrLoadDevelopmentFolders(projectRoot);
                if (folders == null || folders.Count == 0)
                {
                    return new List<string>();
                }

                var relativePath = NormalizePath(folderPath.Replace(projectRoot, "").TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
                var folderEntry = folders.FirstOrDefault(f =>
                    string.Equals(NormalizePath(f.Path), relativePath, StringComparison.OrdinalIgnoreCase));

                if (folderEntry != null)
                {
                    Console.WriteLine($"[LoadDevelopmentTags] MATCH: '{relativePath}' -> Tags: {string.Join(",", folderEntry.Tags)}");
                }

                return folderEntry?.Tags ?? new List<string>();
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, $"Error reading development tags for {folderPath}");
                return new List<string>();
            }
        }

        private List<DevelopmentFolder> GetOrLoadDevelopmentFolders(string projectRoot)
        {
            _devTagsByProjectRoot ??= new Dictionary<string, List<DevelopmentFolder>>(StringComparer.OrdinalIgnoreCase);
            if (_devTagsByProjectRoot.TryGetValue(projectRoot, out var cached))
            {
                return cached;
            }

            var folders = new List<DevelopmentFolder>();
            try
            {
                var devConfigPath = Path.Combine(projectRoot, ".development.yml");
                if (System.IO.File.Exists(devConfigPath))
                {
                    // Lettura rigida: le righe ritirate si tolgono per nome, ogni altra riga sconosciuta è un errore.
                    var config = MdExplorer.Utilities.DevelopmentConfigFile.Config(devConfigPath);
                    if (config?.Folders != null)
                    {
                        folders = config.Folders;
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "[LoadDevelopmentTags] Failed to load .development.yml at '{ProjectRoot}'", projectRoot);
            }

            _devTagsByProjectRoot[projectRoot] = folders;
            return folders;
        }

        /// <summary>
        /// Ordina i folder: la cartella dell'harness (.github / .opencode / .claude) prima (solo root),
        /// poi folder "program", poi alfabetico
        /// </summary>
        private List<string> SortFoldersWithPriority(IEnumerable<string> folders, bool isRootLevel, string projectRoot)
        {
            return folders.OrderBy(f => GetFolderSortPriority(f, isRootLevel, projectRoot))
                          .ThenBy(f => Path.GetFileName(f), StringComparer.OrdinalIgnoreCase)
                          .ToList();
        }

        private int GetFolderSortPriority(string folderPath, bool isRootLevel, string projectRoot)
        {
            var folderName = Path.GetFileName(folderPath);

            // Cartella di un harness (.github, .opencode, .claude) sempre prima, solo a livello root.
            // L'elenco arriva da HarnessLayout.All: aggiungere un harness non deve
            // richiedere un altro literal qui dentro.
            if (isRootLevel && HarnessLayout.All.Any(_ => folderName.Equals(_.RootFolder, StringComparison.OrdinalIgnoreCase)))
                return 0;

            // Folder con tag "program"
            var tags = LoadDevelopmentTags(folderPath, projectRoot);
            if (tags.Contains("program", StringComparer.OrdinalIgnoreCase))
                return isRootLevel ? 1 : 0;

            // Tutti gli altri
            return 2;
        }

        private string FindProjectRoot(string startPath)
        {
            try
            {
                var currentDir = new DirectoryInfo(startPath);
                while (currentDir != null)
                {
                    // Look for .development.yml in current directory
                    var configPath = Path.Combine(currentDir.FullName, ".development.yml");
                    if (System.IO.File.Exists(configPath))
                    {
                        return currentDir.FullName;
                    }

                    // Also look for other project markers like .git, .mdexplorer, etc.
                    if (Directory.Exists(Path.Combine(currentDir.FullName, ".git")) ||
                        System.IO.File.Exists(Path.Combine(currentDir.FullName, ".mdexplorer")))
                    {
                        return currentDir.FullName;
                    }

                    currentDir = currentDir.Parent;
                }
                // If no project root found, return the start path
                return startPath;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[FindProjectRoot] ERROR: {ex.Message}");
                _logger.LogWarning(ex, $"Error finding project root for {startPath}");
                return startPath;
            }
        }

        /// <summary>
        /// Normalizes a path for consistent comparison on Windows.
        /// Converts all separators to system default and removes trailing separators.
        /// </summary>
        private static string NormalizePath(string path)
        {
            if (string.IsNullOrEmpty(path))
                return path;

            // Normalize separators to system default and remove trailing separator
            return path.Replace('/', Path.DirectorySeparatorChar)
                       .Replace('\\', Path.DirectorySeparatorChar)
                       .TrimEnd(Path.DirectorySeparatorChar);
        }

        private static string SanitizeFileName(string fileName)
        {
            if (string.IsNullOrEmpty(fileName))
                return fileName;

            // Replace spaces and problematic characters with dash
            var invalidChars = new[] { ' ', '\'', '"', '(', ')', '[', ']', '{', '}', '&', '#', '%', '!', '@', '$', '^', '+', '=', '`', '~' };

            foreach (var c in invalidChars)
            {
                fileName = fileName.Replace(c, '-');
            }

            // Also remove invalid file system characters
            foreach (var c in Path.GetInvalidFileNameChars())
            {
                fileName = fileName.Replace(c.ToString(), string.Empty);
            }

            // Remove consecutive dashes
            while (fileName.Contains("--"))
            {
                fileName = fileName.Replace("--", "-");
            }

            // Remove leading/trailing dashes
            fileName = fileName.Trim('-');

            return fileName;
        }

        private static string ReplaceCaseInsensitive(string input, string search, string replacement)
        {
            if (string.IsNullOrEmpty(input) || string.IsNullOrEmpty(search))
                return input;

            int index = input.IndexOf(search, StringComparison.OrdinalIgnoreCase);
            if (index < 0)
                return input;
            return input.Substring(0, index) + replacement + input.Substring(index + search.Length);
        }

        private void ExploreNodesFolderOnly(FileInfoNode fileInfoNode, string pathFile, string projectRoot)
        {
            try
            {
                var accessControlList = new DirectoryInfo(pathFile).GetAccessControl();
                if (accessControlList.AreAccessRulesProtected)
                    return;

                if (!Directory.Exists(pathFile)) // jump directories where access is denied
                {
                    return;
                }
                // Ordina: folder "program" primi, poi alfabetico
                var sortedFolders = SortFoldersWithPriority(Directory.GetDirectories(pathFile), isRootLevel: false, projectRoot: projectRoot);
                foreach (var itemFolder in sortedFolders)
                {
                    FileInfoNode node = CreateNodeFolderOnly(itemFolder, projectRoot);
                    fileInfoNode.Childrens.Add(node);
                }
            }
            catch (Exception ex)
            {


            }

        }

        // Variante "silent" usata da GetShallowStructure: preserva la ricorsione full-depth
        // (per la UX del tree frontend invariato) MA rimuove gli emit SignalR
        // folderIndexingStart/Complete e il Task.Delay(50ms) per cartella.
        // Quei segnali ora arrivano dal IIndexingPipelineService che gira in background,
        // dopo che la response del controller è già tornata al client.
        // Vedi docs-internal/md-tree-evolution2/passo-async-indexing.md
        private async Task<bool> ExploreNodes(FileInfoNode fileInfoNode, string pathFile, ScanStats stats = null)
        {
            var isEmpty = true;
            var hasExtra = false;
            var projectPath = GetProjectPath();

            // Ordina: folder "program" primi, poi alfabetico
            var sortedFolders = SortFoldersWithPriority(
                Directory.GetDirectories(pathFile).Where(_ => !_.Contains(".md")),
                isRootLevel: false,
                projectRoot: projectPath);
            foreach (var itemFolder in sortedFolders)
            {
                // Check if folder should be ignored using FoldersIgnoreService
                if (_foldersIgnoreService.ShouldIgnoreFolderForProject(itemFolder, projectPath))
                {
                    _logger.LogDebug($"[ExploreNodes] Ignoring subfolder: '{itemFolder}'");
                    if (stats != null) stats.IgnoredFolders++;
                    continue;
                }

                if (stats != null) stats.Folders++;
                var result = await CreateNodeFolder(itemFolder, stats);
                var node = result.Item1;
                var isempty = result.Item2;
                if (!isempty)
                {
                    fileInfoNode.Childrens.Add(node);
                }
                else if (ProgramFoldersOf(projectPath).ShowsWithoutMarkdown(itemFolder, projectPath, _foldersIgnoreService))
                {
                    // A program folder with files shows even without markdown, but only itself:
                    // the parent stays "empty" and follows the markdown rule (ProgramFolders).
                    fileInfoNode.Childrens.Add(node);
                }
                else
                {
                    // A non-ignored subfolder with no .md descendant is dropped from the tree,
                    // but it still exists on disk: mark the parent so the eye can reveal it.
                    hasExtra = true;
                }

                isEmpty = isEmpty && isempty;
            }

            var allFiles = Directory.GetFiles(pathFile);
            foreach (var itemFile in allFiles.Where(_ => Path.GetExtension(_) == ".md"))
            {
                // Check if file should be ignored
                if (_mdIgnoreService.ShouldIgnorePath(itemFile, projectPath))
                {
                    if (stats != null) stats.IgnoredFiles++;
                    continue;
                }

                if (stats != null) stats.Files++;
                var patchedItemFile = itemFile.Substring(projectPath.Length);
                var node = _projectBodyEngine.CreateNodeMdFile(itemFile, patchedItemFile);
                if (IsPromptLabFile(itemFile))
                    node.Type = "promptlab";
                fileInfoNode.Childrens.Add(node);
                isEmpty = false;
            }

            // Non-markdown files present in this folder are extra content the tree hides.
            if (!hasExtra && allFiles.Any(IsRevealableExtraFile))
                hasExtra = true;
            fileInfoNode.HasExtraContent = hasExtra;

            return isEmpty;
        }

        private async Task<bool> ExploreNodes(FileInfoNode fileInfoNode, string pathFile, string connectionId)
        {
            var isEmpty = true;
            var hasExtra = false;
            var projectPath = GetProjectPath(connectionId);

            // Ordina: folder "program" primi, poi alfabetico
            var sortedFolders = SortFoldersWithPriority(
                Directory.GetDirectories(pathFile).Where(_ => !_.Contains(".md")),
                isRootLevel: false,
                projectRoot: projectPath);
            foreach (var itemFolder in sortedFolders)
            {
                // Check if folder should be ignored using FoldersIgnoreService
                if (_foldersIgnoreService.ShouldIgnoreFolderForProject(itemFolder, projectPath))
                {
                    _logger.LogDebug($"[ExploreNodes] Ignoring subfolder: '{itemFolder}'");
                    continue;
                }

                // Send folderIndexingStart event for subfolder
                await _hubContext.Clients.Client(connectionId)
                    .SendAsync("folderIndexingStart", new { path = itemFolder, status = "indexing" });

                var result = await CreateNodeFolder(itemFolder, connectionId);
                var node = result.Item1;
                var isempty = result.Item2;
                if (!isempty)
                {
                    fileInfoNode.Childrens.Add(node);

                    // Small delay to make progress visible
                    await Task.Delay(50);
                }
                else if (ProgramFoldersOf(projectPath).ShowsWithoutMarkdown(itemFolder, projectPath, _foldersIgnoreService))
                {
                    // A program folder with files shows even without markdown, only itself (ProgramFolders).
                    fileInfoNode.Childrens.Add(node);
                }
                else
                {
                    // A non-ignored subfolder with no .md descendant is dropped from the tree,
                    // but it still exists on disk: mark the parent so the eye can reveal it.
                    hasExtra = true;
                }

                // Send folderIndexingComplete event (sempre, anche se vuota)
                await _hubContext.Clients.Client(connectionId)
                    .SendAsync("folderIndexingComplete", new { path = itemFolder, status = "completed" });

                isEmpty = isEmpty && isempty;
            }

            var allFiles = Directory.GetFiles(pathFile);
            foreach (var itemFile in allFiles.Where(_ => Path.GetExtension(_) == ".md"))
            {
                // Check if file should be ignored
                if (_mdIgnoreService.ShouldIgnorePath(itemFile, projectPath))
                {
                    continue;
                }

                var patchedItemFile = itemFile.Substring(projectPath.Length);
                var node = _projectBodyEngine.CreateNodeMdFile(itemFile, patchedItemFile);
                if (IsPromptLabFile(itemFile))
                    node.Type = "promptlab";
                fileInfoNode.Childrens.Add(node);
                isEmpty = false;
            }

            // Non-markdown files present in this folder are extra content the tree hides.
            if (!hasExtra && allFiles.Any(IsRevealableExtraFile))
                hasExtra = true;
            fileInfoNode.HasExtraContent = hasExtra;

            return isEmpty;
        }







        /// <summary>
        /// Stato di indicizzazione persistito: Path → "ha un LinksHash" (cioè l'ultimo
        /// parse link+TLDR è andato a buon fine per quel contenuto). Proiezione a due
        /// colonne in transazione esplicita (igiene sessione IEngineDB). Un errore di
        /// lettura degrada al comportamento storico (tutto idle) con warning nel log.
        /// </summary>
        private Dictionary<string, bool> LoadIndexedFlagsFromDb()
        {
            var engineDB = GetEngineDB();
            try
            {
                // Solo lettura: transazione DEFERRED (ReadCommitted), che in WAL non aspetta chi scrive. Quella predefinita di
                // System.Data.SQLite è IMMEDIATE, cioè chiede il lock di scrittura anche per leggere: con la sessione della
                // richiesta (C1) aspettava il watcher, e SQLite riprova a passi di un secondo (misurato l'08/11: 1.000 ms).
                engineDB.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
                var rows = engineDB.GetDal<MarkdownFile>().GetList()
                    .Select(m => new { m.Path, m.LinksHash })
                    .ToList();
                engineDB.Commit();

                var dict = new Dictionary<string, bool>(ContentFingerprint.PathComparer);
                foreach (var row in rows)
                {
                    dict[row.Path] = row.LinksHash != null;
                }
                return dict;
            }
            catch (Exception ex)
            {
                try { engineDB.Rollback(); } catch { }
                _logger.LogWarning(ex, "[GetShallowStructure] Could not load indexed flags from DB — falling back to all-idle");
                return new Dictionary<string, bool>(ContentFingerprint.PathComparer);
            }
        }

        /// <summary>
        /// Applica i flag IsIndexed/IndexingStatus dai dati persistiti.
        /// Ritorna true se TUTTI i file md discendenti risultano indicizzati
        /// (usato per il flag della cartella).
        /// </summary>
        private bool ApplyIndexFlagsFromDb(IFileInfoNode node, Dictionary<string, bool> indexedByPath)
        {
            var allIndexed = true;

            if (node.Type == "mdFile" || node.Type == "mdFileTimer")
            {
                var indexed = indexedByPath.TryGetValue(node.FullPath, out var ok) && ok;
                node.IsIndexed = indexed;
                node.IndexingStatus = indexed ? "completed" : "idle";
                allIndexed = indexed;
            }

            if (node.Childrens != null)
            {
                foreach (var child in node.Childrens)
                {
                    allIndexed &= ApplyIndexFlagsFromDb(child, indexedByPath);
                }
            }

            return allIndexed;
        }

        private void MarkChildrenAsNotIndexed(IFileInfoNode node)
        {
            if (node.Type == "mdFile" || node.Type == "mdFileTimer")
            {
                node.IsIndexed = false;
                node.IndexingStatus = "idle";
            }

            if (node.Childrens != null)
            {
                foreach (var child in node.Childrens)
                {
                    MarkChildrenAsNotIndexed(child);
                }
            }
        }

        private void MarkChildrenAsIndexed(IFileInfoNode node)
        {
            if (node.Type == "mdFile" || node.Type == "mdFileTimer")
            {
                node.IsIndexed = true;
                node.IndexingStatus = "completed";
            }

            if (node.Childrens != null)
            {
                foreach (var child in node.Childrens)
                {
                    MarkChildrenAsIndexed(child);
                }
            }
        }

        /// <summary>
        /// Triggered from iframe when user presses Ctrl+V.
        /// Reads image from system clipboard and notifies Angular via SignalR.
        /// </summary>
        [HttpPost]
        public async Task<IActionResult> TriggerPasteWizard([FromBody] TriggerPasteWizardRequest request)
        {
            _logger.LogInformation($"[TriggerPasteWizard] Request received - ConnectionId: {request.ConnectionId}, DocumentPath: {request.DocumentPath}");

            if (string.IsNullOrEmpty(request.ConnectionId))
            {
                _logger.LogWarning("[TriggerPasteWizard] ConnectionId is missing");
                return BadRequest(new { error = "ConnectionId is required" });
            }

            // L'ancora si verifica PRIMA della clipboard: se la pagina è vecchia non ha senso aprire
            // il wizard, e l'utente annoterebbe un'immagine destinata a un punto che non esiste più.
            PasteAnchorDto anchor = null;
            if (request.AnchorStartLine.HasValue)
            {
                var anchorError = ResolvePasteAnchor(request, out anchor);
                if (anchorError != null)
                {
                    return anchorError;
                }
            }

            try
            {
                // Read image from system clipboard using CrossPlatformClipboard
                var clipboardResult = await CrossPlatformClipboard.GetImageAsync();

                if (!clipboardResult.Success)
                {
                    _logger.LogInformation($"[TriggerPasteWizard] No image in clipboard: {clipboardResult.ErrorMessage}");

                    // Notify Angular that there's no image
                    await _hubContext.Clients.Client(request.ConnectionId)
                        .SendAsync("openScreenshotAnnotationWizard", new
                        {
                            success = false,
                            errorMessage = clipboardResult.ErrorMessage,
                            platformHint = clipboardResult.PlatformHint
                        });

                    return Ok(new { success = false, message = clipboardResult.ErrorMessage });
                }

                // Convert image bytes to base64
                var imageBase64 = Convert.ToBase64String(clipboardResult.ImageData);
                _logger.LogInformation($"[TriggerPasteWizard] Image found - Size: {clipboardResult.ImageData.Length} bytes, sending via SignalR");

                // The anchor with its property names spelled out, like the rest of this payload:
                // the client must not depend on the hub's JSON naming policy to find startLine
                // rather than StartLine — a wrong guess there would silently drop the anchor and
                // put the image at the end.
                var anchorPayload = anchor == null ? null : new
                {
                    startLine = anchor.StartLine,
                    endLine = anchor.EndLine,
                    position = anchor.Position,
                    expectedText = anchor.ExpectedText,
                    label = anchor.Label
                };

                // Send to Angular via SignalR
                await _hubContext.Clients.Client(request.ConnectionId)
                    .SendAsync("openScreenshotAnnotationWizard", new
                    {
                        success = true,
                        imageBase64 = imageBase64,
                        mimeType = "image/png",
                        documentPath = request.DocumentPath,
                        // null = in fondo al documento (Ctrl+V fuori da un blocco): il wizard lo dice
                        anchor = anchorPayload
                    });

                return Ok(new { success = true, message = "Image sent via SignalR", anchor = anchorPayload });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "[TriggerPasteWizard] Error processing clipboard");
                return StatusCode(500, new { error = "Error processing clipboard", details = ex.Message });
            }
        }

        /// <summary>
        /// Una correzione del testo fatta sulla pagina (tasto destro → "Modifica testo"): la pagina
        /// manda i run del blocco prima e dopo, il file cambia solo nei caratteri toccati
        /// (<see cref="RenderedTextEditor"/>).
        /// <para>
        /// 409 <c>document-changed</c> se il file non è più quello da cui la pagina è stata costruita;
        /// 422 <c>refused</c>, con il motivo, quando la correzione non si può fare in modo sicuro. In
        /// entrambi i casi non si scrive nulla.
        /// </para>
        /// </summary>
        [HttpPost]
        public async Task<IActionResult> EditRenderedText([FromBody] EditRenderedTextRequest request)
        {
            if (string.IsNullOrEmpty(request.ConnectionId))
            {
                return BadRequest(new { error = "ConnectionId is required" });
            }
            if (string.IsNullOrWhiteSpace(request.SourceHash))
            {
                return BadRequest(new { error = "SourceHash is required" });
            }
            if (request.Line < 1)
            {
                return BadRequest(new { error = "Line must be the data-mde-line-start of the block (1 or more)" });
            }
            if (request.Row.HasValue != request.Column.HasValue)
            {
                return BadRequest(new { error = "A cell needs both Row and Column" });
            }
            if (request.Before == null || request.After == null)
            {
                return BadRequest(new { error = "Before and After are required" });
            }

            var pathError = ValidateProjectMarkdownPath(request.DocumentPath, request.ConnectionId, out var fullPath);
            if (pathError != null)
            {
                return pathError;
            }

            var text = MarkdownFileEditor.ReadText(fullPath);
            if (!string.Equals(MarkdownFileEditor.SourceHash(text), request.SourceHash, StringComparison.OrdinalIgnoreCase))
            {
                _logger.LogWarning("[EditRenderedText] Rifiutata per {File}: il file è cambiato dopo il caricamento della pagina", fullPath);
                return Conflict(new
                {
                    error = "document-changed",
                    message = MdExplorer.Features.Services.UiText.Say("Il documento è cambiato dopo che la pagina è stata caricata: ricaricala e riprova.", "The document changed after the page was loaded: reload it and try again.")
                });
            }

            var edit = RenderedTextEditor.Apply(
                text,
                BuildDocumentViewPipeline(),
                new RenderedTextTarget { Line = request.Line, Row = request.Row, Column = request.Column },
                ToRenderedRuns(request.Before),
                ToRenderedRuns(request.After));

            if (edit.Status == RenderedTextEditStatus.NoChange)
            {
                return Ok(new { status = "no-change", sourceHash = request.SourceHash });
            }
            if (edit.Status == RenderedTextEditStatus.Refused)
            {
                _logger.LogWarning("[EditRenderedText] Rifiutata per {File}, riga {Line}: {Refusal} — {Detail}", fullPath, request.Line, edit.Refusal, edit.Detail);
                return UnprocessableEntity(new
                {
                    error = "refused",
                    refusal = edit.Refusal.ToString(),
                    detail = edit.Detail,
                    message = RenderedTextRefusalMessage(edit.Refusal)
                });
            }

            var hasUtf8Bom = MarkdownFileEditor.HasUtf8Bom(fullPath);
            SetFileSystemWatcherEnabled(false, request.ConnectionId);
            try
            {
                await MarkdownFileEditor.WriteAsync(fullPath, edit.NewContent, hasUtf8Bom);
            }
            finally
            {
                SetFileSystemWatcherEnabled(true, request.ConnectionId);
            }
            _logger.LogInformation(edit.BlockDeleted
                ? "[EditRenderedText] Tolto il blocco alla riga {Line} di {File} (testo cancellato tutto)"
                : "[EditRenderedText] Corretto il blocco alla riga {Line} di {File}", request.Line, fullPath);

            try
            {
                var projectPath = GetProjectPath(request.ConnectionId);
                var relativePath = fullPath
                    .Replace(projectPath, string.Empty)
                    .TrimStart(Path.DirectorySeparatorChar)
                    .Replace("\\", "/");
                await _hubContext.Clients.Client(request.ConnectionId).SendAsync("markdownfileischanged", new MonitoredMDModel
                {
                    Path = relativePath,
                    Name = Path.GetFileName(fullPath),
                    RelativePath = relativePath,
                    FullPath = fullPath,
                    FullDirectoryPath = Path.GetDirectoryName(fullPath)
                });
            }
            catch (Exception signalrEx)
            {
                // The file is written: the page just does not reload by itself.
                _logger.LogWarning(signalrEx, "[EditRenderedText] Notifica markdownfileischanged non inviata per {File}", fullPath);
            }

            return Ok(new { status = edit.BlockDeleted ? "deleted" : "applied", sourceHash = MarkdownFileEditor.SourceHash(edit.NewContent) });
        }

        /// <summary>
        /// Sposta una voce di un elenco tra le sue sorelle (trascinamento sulla slide,
        /// <see cref="ListItemReorderer"/>): il file cambia solo nell'ordine delle voci, i marcatori
        /// restano ai loro posti (un elenco numerato resta numerato).
        /// <para>
        /// 409 <c>document-changed</c> se il file non è più quello da cui la pagina è stata costruita;
        /// 422 <c>refused</c>, con il motivo, quando non si può fare in modo sicuro. In entrambi i casi
        /// non si scrive nulla. La risposta porta l'impronta nuova: le righe sotto la voce non cambiano,
        /// ma la pagina non deve rimanere con quella vecchia.
        /// </para>
        /// </summary>
        [HttpPost]
        public async Task<IActionResult> MoveListItem([FromBody] MoveListItemRequest request)
        {
            if (string.IsNullOrEmpty(request.ConnectionId))
            {
                return BadRequest(new { error = "ConnectionId is required" });
            }
            if (string.IsNullOrWhiteSpace(request.SourceHash))
            {
                return BadRequest(new { error = "SourceHash is required" });
            }
            if (request.Line < 1)
            {
                return BadRequest(new { error = "Line must be the data-mde-line-start of the list item (1 or more)" });
            }
            if (request.ToIndex < 0)
            {
                return BadRequest(new { error = "ToIndex is the 0-based position among the siblings" });
            }

            var pathError = ValidateProjectMarkdownPath(request.DocumentPath, request.ConnectionId, out var fullPath);
            if (pathError != null)
            {
                return pathError;
            }

            var text = MarkdownFileEditor.ReadText(fullPath);
            var plan = ListItemMovePlanner.Plan(text, request.SourceHash, request.Line, request.ToIndex, BuildDocumentViewPipeline());

            switch (plan.Status)
            {
                case ListItemMovePlanStatus.DocumentChanged:
                    _logger.LogWarning("[MoveListItem] Rifiutato per {File}: il file è cambiato dopo il caricamento della pagina", fullPath);
                    return Conflict(new
                    {
                        error = "document-changed",
                        message = MdExplorer.Features.Services.UiText.Say("Il documento è cambiato dopo che la pagina è stata caricata: ricaricala e riprova.", "The document changed after the page was loaded: reload it and try again.")
                    });
                case ListItemMovePlanStatus.NoChange:
                    return Ok(new { status = "no-change", sourceHash = request.SourceHash });
                case ListItemMovePlanStatus.Refused:
                    _logger.LogWarning("[MoveListItem] Rifiutato per {File}, riga {Line}: {Refusal} — {Detail}", fullPath, request.Line, plan.Refusal, plan.Detail);
                    return UnprocessableEntity(new
                    {
                        error = "refused",
                        refusal = plan.Refusal.ToString(),
                        detail = plan.Detail,
                        message = ListItemMoveRefusalMessage(plan.Refusal.Value)
                    });
            }

            var hasUtf8Bom = MarkdownFileEditor.HasUtf8Bom(fullPath);
            SetFileSystemWatcherEnabled(false, request.ConnectionId);
            try
            {
                await MarkdownFileEditor.WriteAsync(fullPath, plan.NewText, hasUtf8Bom);
            }
            finally
            {
                SetFileSystemWatcherEnabled(true, request.ConnectionId);
            }
            _logger.LogInformation("[MoveListItem] Spostata la voce alla riga {Line} di {File} in posizione {To}", request.Line, fullPath, request.ToIndex);

            try
            {
                var projectPath = GetProjectPath(request.ConnectionId);
                var relativePath = fullPath
                    .Replace(projectPath, string.Empty)
                    .TrimStart(Path.DirectorySeparatorChar)
                    .Replace("\\", "/");
                await _hubContext.Clients.Client(request.ConnectionId).SendAsync("markdownfileischanged", new MonitoredMDModel
                {
                    Path = relativePath,
                    Name = Path.GetFileName(fullPath),
                    RelativePath = relativePath,
                    FullPath = fullPath,
                    FullDirectoryPath = Path.GetDirectoryName(fullPath)
                });
            }
            catch (Exception signalrEx)
            {
                // The file is written: the page just does not reload by itself.
                _logger.LogWarning(signalrEx, "[MoveListItem] Notifica markdownfileischanged non inviata per {File}", fullPath);
            }

            return Ok(new { status = "applied", sourceHash = plan.NewSourceHash });
        }

        /// <summary>Perché la voce non è stata spostata, detto a chi l'ha trascinata: la pagina la lascia dov'era.</summary>
        private static string ListItemMoveRefusalMessage(ListItemMoveRefusal refusal) => refusal switch
        {
            ListItemMoveRefusal.NotAListItem =>
                MdExplorer.Features.Services.UiText.Say("Non trovo più questa voce nel file: ricarica la pagina e riprova.", "This item is no longer in the file: reload the page and try again."),
            ListItemMoveRefusal.SingleItem =>
                MdExplorer.Features.Services.UiText.Say("L'elenco ha una voce sola: non c'è dove spostarla.", "The list has one item only: there is nowhere to move it."),
            ListItemMoveRefusal.PositionOutOfRange =>
                MdExplorer.Features.Services.UiText.Say("Quella posizione non esiste nell'elenco: ricarica la pagina e riprova.", "That position does not exist in the list: reload the page and try again."),
            ListItemMoveRefusal.MarkerWidthDiffers =>
                MdExplorer.Features.Services.UiText.Say("In questo elenco numerato lo spostamento cambierebbe la larghezza del numero (da 9 a 10 o viceversa) e le righe della voce non sarebbero più allineate: spostala nel file.", "In this numbered list the move would change the width of the number (9 to 10 or back) and the item's lines would no longer line up: move it in the file."),
            ListItemMoveRefusal.EmptyFirstLine =>
                MdExplorer.Features.Services.UiText.Say("Questa voce inizia con la riga vuota: spostala nel file.", "This item starts with an empty line: move it in the file."),
            ListItemMoveRefusal.ChangesOtherBlocks =>
                MdExplorer.Features.Services.UiText.Say("Spostare questa voce cambierebbe altro nel file (un elenco impaginato diversamente, un altro blocco): spostala nel file.", "Moving this item would change something else in the file (a list laid out differently, another block): move it in the file."),
            ListItemMoveRefusal.FragmentOrderFixed =>
                MdExplorer.Features.Services.UiText.Say("Le voci di questo elenco hanno un data-fragment-index scritto a mano: spostarle non cambierebbe l'ordine in cui compaiono. Cambia gli indici nel file.", "The items of this list have a hand-written data-fragment-index: moving them would not change the order they appear in. Change the indexes in the file."),
            _ => throw new ArgumentOutOfRangeException(nameof(refusal), refusal, MdExplorer.Features.Services.UiText.Say("Motivo di rifiuto senza messaggio", "Refusal reason without a message"))
        };

        /// <summary>
        /// Cambia la transizione di una slide (<c>&lt;!-- .slide: data-transition="zoom" --&gt;</c> nelle sue righe) o di tutta
        /// la presentazione (<c>reveal.config.transition</c> nel front matter): il file cambia solo lì
        /// (<see cref="SlideTransitionEditor"/>). Con <c>Scope</c> = "slide" serve <c>Line</c>, il
        /// <c>data-mde-line-start</c> della <c>&lt;section&gt;</c>; <c>Transition</c> null toglie quella della slide.
        /// <para>
        /// 409 <c>document-changed</c> se il file non è più quello da cui la pagina è stata costruita; 422
        /// <c>refused</c>, con il motivo, quando non si può fare in modo sicuro. In entrambi i casi non si
        /// scrive nulla.
        /// </para>
        /// </summary>
        [HttpPost]
        public async Task<IActionResult> SetSlideTransition([FromBody] SetSlideTransitionRequest request)
        {
            if (string.IsNullOrEmpty(request.ConnectionId))
            {
                return BadRequest(new { error = "ConnectionId is required" });
            }
            if (string.IsNullOrWhiteSpace(request.SourceHash))
            {
                return BadRequest(new { error = "SourceHash is required" });
            }
            var scope = (request.Scope ?? "slide").ToLowerInvariant();
            if (scope != "slide" && scope != "deck")
            {
                return BadRequest(new { error = "Scope is 'slide' or 'deck'" });
            }
            if (scope == "slide" && request.Line < 1)
            {
                return BadRequest(new { error = "Line must be the data-mde-line-start of the slide's section (1 or more)" });
            }

            var pathError = ValidateProjectMarkdownPath(request.DocumentPath, request.ConnectionId, out var fullPath);
            if (pathError != null)
            {
                return pathError;
            }

            var text = MarkdownFileEditor.ReadText(fullPath);
            var plan = SlideTransitionPlanner.Plan(text, request.SourceHash, scope, request.Line, request.Transition, BuildDocumentViewPipeline());

            switch (plan.Status)
            {
                case SlideTransitionPlanStatus.DocumentChanged:
                    _logger.LogWarning("[SetSlideTransition] Rifiutato per {File}: il file è cambiato dopo il caricamento della pagina", fullPath);
                    return Conflict(new
                    {
                        error = "document-changed",
                        message = MdExplorer.Features.Services.UiText.Say("Il documento è cambiato dopo che la pagina è stata caricata: ricaricala e riprova.", "The document changed after the page was loaded: reload it and try again.")
                    });
                case SlideTransitionPlanStatus.NoChange:
                    return Ok(new { status = "no-change", sourceHash = request.SourceHash });
                case SlideTransitionPlanStatus.Refused:
                    _logger.LogWarning("[SetSlideTransition] Rifiutato per {File}, {Scope} riga {Line}: {Refusal} — {Detail}", fullPath, scope, request.Line, plan.Refusal, plan.Detail);
                    return UnprocessableEntity(new
                    {
                        error = "refused",
                        refusal = plan.Refusal.ToString(),
                        detail = plan.Detail,
                        message = SlideTransitionRefusalMessage(plan.Refusal.Value)
                    });
            }

            var hasUtf8Bom = MarkdownFileEditor.HasUtf8Bom(fullPath);
            SetFileSystemWatcherEnabled(false, request.ConnectionId);
            try
            {
                await MarkdownFileEditor.WriteAsync(fullPath, plan.NewText, hasUtf8Bom);
            }
            finally
            {
                SetFileSystemWatcherEnabled(true, request.ConnectionId);
            }
            _logger.LogInformation("[SetSlideTransition] Transizione {Transition} ({Scope}, riga {Line}) scritta in {File}", request.Transition ?? "(quella del deck)", scope, request.Line, fullPath);

            try
            {
                var projectPath = GetProjectPath(request.ConnectionId);
                var relativePath = fullPath
                    .Replace(projectPath, string.Empty)
                    .TrimStart(Path.DirectorySeparatorChar)
                    .Replace("\\", "/");
                await _hubContext.Clients.Client(request.ConnectionId).SendAsync("markdownfileischanged", new MonitoredMDModel
                {
                    Path = relativePath,
                    Name = Path.GetFileName(fullPath),
                    RelativePath = relativePath,
                    FullPath = fullPath,
                    FullDirectoryPath = Path.GetDirectoryName(fullPath)
                });
            }
            catch (Exception signalrEx)
            {
                // The file is written: the page just does not reload by itself.
                _logger.LogWarning(signalrEx, "[SetSlideTransition] Notifica markdownfileischanged non inviata per {File}", fullPath);
            }

            return Ok(new { status = "applied", sourceHash = plan.NewSourceHash });
        }

        /// <summary>Perché la transizione non è stata scritta, detto a chi l'ha scelta: la presentazione resta com'era.</summary>
        private static string SlideTransitionRefusalMessage(SlideTransitionRefusal refusal) => refusal switch
        {
            SlideTransitionRefusal.UnknownTransition =>
                MdExplorer.Features.Services.UiText.Say("Questa transizione non esiste: scegline una dell'elenco.", "That transition does not exist: choose one from the list."),
            SlideTransitionRefusal.NotADeck =>
                MdExplorer.Features.Services.UiText.Say("Questo file non è una presentazione (manca il front matter con document_type: slides).", "This file is not a slide deck (no front matter with document_type: slides)."),
            SlideTransitionRefusal.NotASlide =>
                MdExplorer.Features.Services.UiText.Say("Non trovo più questa slide nel file (forse è stata scritta da un comando): ricarica la pagina e riprova.", "This slide is no longer in the file (maybe a command wrote it): reload the page and try again."),
            SlideTransitionRefusal.UnsupportedLayout =>
                MdExplorer.Features.Services.UiText.Say("Il file è scritto in una forma che da qui non si modifica in modo sicuro (un commento .slide: su più righe, o il front matter su una riga): cambia la transizione nel file.", "The file is written in a form that cannot be safely edited from here (a .slide: comment on several lines, or a one-line front matter): change the transition in the file."),
            SlideTransitionRefusal.ChangesOtherContent =>
                MdExplorer.Features.Services.UiText.Say("Scrivere la transizione cambierebbe altro nella presentazione: cambiala nel file.", "Writing the transition would change something else in the deck: change it in the file."),
            _ => throw new ArgumentOutOfRangeException(nameof(refusal), refusal, MdExplorer.Features.Services.UiText.Say("Motivo di rifiuto senza messaggio", "Refusal reason without a message"))
        };

        private static List<RenderedRun> ToRenderedRuns(IEnumerable<RenderedRunDto> runs)
            => runs.Select(run => new RenderedRun { Text = run.Text, Object = run.Object, Path = run.Path }).ToList();

        /// <summary>
        /// Perché la correzione non è stata salvata, detto a chi l'ha scritta. La pagina lascia il
        /// blocco in modifica con il suo testo: il messaggio dice che cosa cambiare.
        /// </summary>
        private static string RenderedTextRefusalMessage(RenderedTextRefusal refusal) => refusal switch
        {
            RenderedTextRefusal.BlockNotFound =>
                MdExplorer.Features.Services.UiText.Say("Non trovo più questo blocco nel file: ricarica la pagina e riprova.", "This block is no longer in the file: reload the page and try again."),
            RenderedTextRefusal.UnsupportedContent =>
                MdExplorer.Features.Services.UiText.Say("Questo blocco contiene elementi che non si correggono dalla pagina (formule, note…): correggilo nel file.", "This block contains elements that cannot be corrected from the page (formulas, notes…): correct it in the file."),
            RenderedTextRefusal.RenderedTextMismatch =>
                MdExplorer.Features.Services.UiText.Say("La pagina mostra questo blocco diversamente da com'è scritto nel file (per esempio con emoji interattive): correggilo nel file.", "The page shows this block differently from how it is written in the file (for example with interactive emoji): correct it in the file."),
            RenderedTextRefusal.LineBreakNotAllowed =>
                MdExplorer.Features.Services.UiText.Say("Dalla pagina si corregge solo il testo: gli a capo non si aggiungono né si tolgono.", "From the page only the text is corrected: line breaks are not added or removed."),
            RenderedTextRefusal.ProtectedContentTouched =>
                MdExplorer.Features.Services.UiText.Say("Emoji, immagini, caselle e indirizzi dei link non si cambiano dalla pagina: correggi solo il testo intorno.", "Emoji, images, checkboxes and link addresses cannot be changed from the page: correct only the text around them."),
            RenderedTextRefusal.FormattingNotAllowed =>
                MdExplorer.Features.Services.UiText.Say("Il testo scritto ha una formattazione (grassetto, corsivo, link) che lì non c'è: dalla pagina non si aggiunge formattazione.", "The text you typed has formatting (bold, italic, link) that is not there: formatting cannot be added from the page."),
            RenderedTextRefusal.EditTooLarge =>
                MdExplorer.Features.Services.UiText.Say("La correzione cambia troppo testo in una volta: falla in più step.", "The correction changes too much text at once: do it in several steps."),
            RenderedTextRefusal.BlockDeletionNotAllowed =>
                MdExplorer.Features.Services.UiText.Say("Qui cancellare tutto il testo non toglie il blocco in modo sicuro (una voce con sotto-voci, un titolo sottolineato, un blocco in una citazione): toglilo nel file.", "Deleting all the text here does not safely remove the block (an item with sub-items, an underlined title, a block inside a quote): remove it in the file."),
                        RenderedTextRefusal.VerificationFailed =>
                MdExplorer.Features.Services.UiText.Say("Quello che hai scritto verrebbe letto come Markdown (un link, un'emoji, un simbolo) e la pagina non lo mostrerebbe così: cambialo e riprova.", "What you typed would be read as Markdown (a link, an emoji, a symbol) and the page would not show it like that: change it and try again."),
            _ => throw new ArgumentOutOfRangeException(nameof(refusal), refusal, MdExplorer.Features.Services.UiText.Say("Motivo di rifiuto senza messaggio", "Refusal reason without a message"))
        };

        /// <summary>
        /// Verifica l'ancora di un incolla e ne cattura le righe. Restituisce l'errore da mandare al
        /// client, o null se l'ancora è buona.
        /// <para>
        /// 409 <c>document-changed</c> quando il file non è più quello da cui la pagina è stata
        /// costruita: le righe della pagina punterebbero nel posto sbagliato, e inserire lì sarebbe
        /// esattamente il guasto che questa funzionalità non deve avere. Si rifiuta, non si indovina.
        /// </para>
        /// </summary>
        private IActionResult ResolvePasteAnchor(TriggerPasteWizardRequest request, out PasteAnchorDto anchor)
        {
            anchor = null;

            if (!request.AnchorEndLine.HasValue || string.IsNullOrWhiteSpace(request.AnchorPosition)
                || string.IsNullOrWhiteSpace(request.SourceHash))
            {
                return BadRequest(new { error = "Ancora incompleta: servono AnchorStartLine, AnchorEndLine, AnchorPosition e SourceHash" });
            }
            if (!TryParseBlockPosition(request.AnchorPosition, out var position))
            {
                return BadRequest(new { error = MdExplorer.Features.Services.UiText.Say($"AnchorPosition '{request.AnchorPosition}' non valida: 'before' oppure 'after'", $"AnchorPosition '{request.AnchorPosition}' is not valid: 'before' or 'after'") });
            }

            var pathError = ValidateProjectMarkdownPath(request.DocumentPath, request.ConnectionId, out var fullPath);
            if (pathError != null)
            {
                return pathError;
            }

            var text = MarkdownFileEditor.ReadText(fullPath);
            if (!string.Equals(MarkdownFileEditor.SourceHash(text), request.SourceHash, StringComparison.OrdinalIgnoreCase))
            {
                _logger.LogWarning("[TriggerPasteWizard] Ancora rifiutata per {File}: il file è cambiato dopo il caricamento della pagina", fullPath);
                return Conflict(new
                {
                    error = "document-changed",
                    message = MdExplorer.Features.Services.UiText.Say("Il documento è cambiato dopo che la pagina è stata caricata: ricaricala e riprova.", "The document changed after the page was loaded: reload it and try again.")
                });
            }

            var lines = MarkdownFileEditor.SplitLines(text);
            var start = request.AnchorStartLine.Value;
            var end = request.AnchorEndLine.Value;
            if (!MarkdownFileEditor.IsValidRange(lines, start, end))
            {
                return BadRequest(new { error = MarkdownFileEditor.InvalidRangeMessage(start, end, lines.Length) });
            }

            anchor = new PasteAnchorDto
            {
                StartLine = start,
                EndLine = end,
                Position = position == BlockPosition.Before ? "before" : "after",
                ExpectedText = MarkdownFileEditor.Fragment(lines, start, end),
                Label = AnchorLabel(lines[start - 1])
            };
            return null;
        }

        private static bool TryParseBlockPosition(string value, out BlockPosition position)
        {
            switch ((value ?? string.Empty).Trim().ToLowerInvariant())
            {
                case "before": position = BlockPosition.Before; return true;
                case "after": position = BlockPosition.After; return true;
                default: position = BlockPosition.After; return false;
            }
        }

        /// <summary>La prima riga del blocco, con gli spazi compattati e al massimo 60 caratteri.</summary>
        private static string AnchorLabel(string firstLine)
        {
            var label = Regex.Replace(firstLine ?? string.Empty, @"\s+", " ").Trim();
            return label.Length <= 60 ? label : label.Substring(0, 60) + "…";
        }

        /// <summary>
        /// Un .md esistente DENTRO il progetto aperto. Serve dove il percorso arriva dal client e il
        /// file viene letto e rimandato indietro: senza, si leggerebbe qualunque file del disco.
        /// <para>
        /// Il progetto si risolve dal <paramref name="connectionId"/> della RICHIESTA, non dalla query
        /// string: la pagina (clipboard-paste.js) manda il connectionId nel corpo JSON, e
        /// <c>GetProjectPath()</c> senza argomenti lo cerca solo nella query — ogni incolla con
        /// l'ancora avrebbe risposto "nessun progetto aperto". Trovato provando sull'app vera.
        /// </para>
        /// </summary>
        private IActionResult ValidateProjectMarkdownPath(string path, string connectionId, out string fullPath)
        {
            fullPath = null;
            if (string.IsNullOrWhiteSpace(path))
            {
                return BadRequest(new { error = MdExplorer.Features.Services.UiText.Say("DocumentPath è obbligatorio con un'ancora", "DocumentPath is required with an anchor") });
            }
            var projectPath = GetProjectPath(connectionId);
            if (string.IsNullOrWhiteSpace(projectPath))
            {
                return BadRequest(new { error = MdExplorer.Features.Services.UiText.Say("Nessun progetto aperto", "No project open") });
            }

            var candidate = Path.GetFullPath(path);
            var projectRoot = Path.GetFullPath(projectPath).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            if (!candidate.StartsWith(projectRoot, StringComparison.OrdinalIgnoreCase)
                || !candidate.EndsWith(".md", StringComparison.OrdinalIgnoreCase)
                || !System.IO.File.Exists(candidate))
            {
                return BadRequest(new { error = MdExplorer.Features.Services.UiText.Say("Il documento deve essere un .md esistente dentro il progetto aperto", "The document must be an existing .md inside the open project") });
            }
            fullPath = candidate;
            return null;
        }

        /// <summary>
        /// Toggle FileSystemWatcher for the current connection.
        /// When disabled, file changes won't trigger auto-reload.
        /// </summary>
        [HttpPost]
        public IActionResult ToggleFileSystemWatcher([FromQuery] bool enabled)
        {
            SetUserFileSystemWatcherPreference(enabled);
            _logger.LogInformation($"[ToggleFileSystemWatcher] User watcher preference set to: {enabled}");
            return Ok(new { enabled });
        }

        /// <summary>
        /// Get current FileSystemWatcher status for the connection.
        /// </summary>
        [HttpGet]
        public IActionResult GetFileSystemWatcherStatus()
        {
            var connectionId = Request.Query["ConnectionId"].ToString();

            if (string.IsNullOrEmpty(connectionId) || _fileSystemWatcherManager == null)
            {
                return Ok(new { enabled = true }); // Default enabled
            }

            var isEnabled = _fileSystemWatcherManager.IsWatcherEnabled(connectionId);
            return Ok(new { enabled = isEnabled ?? true }); // Default to true if no watcher
        }
    }
}

public class TriggerPasteWizardRequest
{
    public string ConnectionId { get; set; }
    public string? DocumentPath { get; set; }

    // L'ancora: il blocco di primo livello su cui si è fatto tasto destro (o sotto il puntatore al
    // Ctrl+V), con le righe della source map, e l'impronta del file da cui la pagina è stata
    // costruita. Tutti facoltativi e tutti nullable: il Ctrl+V fuori da un blocco non li manda, e
    // un campo non nullable in un progetto con Nullable annotations è un [Required] implicito —
    // ogni incolla di sempre tornerebbe 400 prima di entrare nel metodo.
    public int? AnchorStartLine { get; set; }
    public int? AnchorEndLine { get; set; }

    /// <summary><c>before</c> | <c>after</c>.</summary>
    public string? AnchorPosition { get; set; }

    /// <summary>Il <c>data-mde-source-hash</c> della pagina.</summary>
    public string? SourceHash { get; set; }
}

/// <summary>
/// Il punto del documento in cui va il blocco immagine, come lo capiscono il wizard e il salvataggio.
/// </summary>
public class PasteAnchorDto
{
    public int StartLine { get; set; }
    public int EndLine { get; set; }

    /// <summary><c>before</c> | <c>after</c>.</summary>
    public string Position { get; set; }

    /// <summary>
    /// Le righe del blocco com'erano al tasto destro: riconfrontate al salvataggio, perché il wizard
    /// può restare aperto per minuti mentre il file cambia altrove.
    /// </summary>
    public string ExpectedText { get; set; }

    /// <summary>La prima riga del blocco, accorciata: per dire all'utente dove andrà l'immagine.</summary>
    public string Label { get; set; }
}

/// <summary>
/// <c>POST api/mdfiles/EditRenderedText</c>: una correzione del testo fatta sulla pagina. Tutto
/// nullable: un campo non nullable in un progetto con Nullable annotations è un [Required]
/// implicito, e un run di testo non ha <c>Object</c> (né un oggetto ha <c>Text</c>).
/// </summary>
public class EditRenderedTextRequest
{
    public string? ConnectionId { get; set; }
    public string? DocumentPath { get; set; }

    /// <summary>Il <c>data-mde-source-hash</c> della pagina.</summary>
    public string? SourceHash { get; set; }

    /// <summary>Il <c>data-mde-line-start</c> del blocco; per una cella, quello della tabella.</summary>
    public int Line { get; set; }

    /// <summary>Per una cella: riga (intestazione = 0) e colonna, contate da 0.</summary>
    public int? Row { get; set; }
    public int? Column { get; set; }

    public List<RenderedRunDto>? Before { get; set; }
    public List<RenderedRunDto>? After { get; set; }
}

/// <summary>
/// <c>POST api/mdfiles/MoveListItem</c>: una voce di elenco trascinata sulla pagina. Tutto nullable
/// dove è una stringa (un campo non nullable in un progetto con Nullable annotations è un [Required]
/// implicito).
/// </summary>
public class MoveListItemRequest
{
    public string? ConnectionId { get; set; }
    public string? DocumentPath { get; set; }

    /// <summary>Il <c>data-mde-source-hash</c> della pagina.</summary>
    public string? SourceHash { get; set; }

    /// <summary>Il <c>data-mde-line-start</c> della voce (1-based).</summary>
    public int Line { get; set; }

    /// <summary>La posizione tra le voci sorelle a cui va, da 0.</summary>
    public int ToIndex { get; set; }
}

/// <summary>
/// <c>POST api/mdfiles/SetSlideTransition</c>: la transizione scelta dalla barra delle slide. Le stringhe sono
/// nullable (un campo non nullable in un progetto con Nullable annotations è un [Required] implicito, e
/// <c>Transition</c> null è una scelta: «quella del deck»).
/// </summary>
public class SetSlideTransitionRequest
{
    public string? ConnectionId { get; set; }
    public string? DocumentPath { get; set; }

    /// <summary>Il <c>data-mde-source-hash</c> della pagina.</summary>
    public string? SourceHash { get; set; }

    /// <summary>"slide" (default) o "deck".</summary>
    public string? Scope { get; set; }

    /// <summary>Per "slide": il <c>data-mde-line-start</c> della sua <c>&lt;section&gt;</c> (1-based).</summary>
    public int Line { get; set; }

    /// <summary>none, fade, slide, convex, concave, zoom; null per una slide = quella del deck.</summary>
    public string? Transition { get; set; }
}

/// <summary>Un nodo di testo del blocco o un elemento senza testo (<c>img</c>, <c>br</c>, <c>input</c>).</summary>
public class RenderedRunDto
{
    public string? Text { get; set; }
    public string? Object { get; set; }

    /// <summary>I tag fra il blocco e il nodo, dal più esterno.</summary>
    public string[]? Path { get; set; }
}


public class NewFile
{
    public string Title { get; set; }
    public string DirectoryPath { get; set; }
    public int DirectoryLevel { get; set; }
    public int documentTypeId { get; set; }
    public string DocumentType { get; set; }
}

public class NewDirectory
{
    public string DirectoryName { get; set; }
    public string DirectoryPath { get; set; }
    public int DirectoryLevel { get; set; }
}
