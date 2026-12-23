using System;
using MdExplorer.Features.Services;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MdExplorer.Features.Services.CodeGraph;
using MdExplorer.Utilities;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace MdExplorer.Controllers.CodeGraph
{
    /// <summary>
    /// Il grafo del codice (sprint 2026-10-09): stato, «Genera la conoscenza» (script → Fuseki) e ricerca dei simboli.
    /// Tutto legge dal grafo in Fuseki (D15, D19); gli script in <c>.mde-code/</c> li tocca solo il caricatore.
    /// Fuseki che non può partire (Java 21 o jar assenti) = 503 con il messaggio che dice che cosa installare.
    /// Il progetto si indica con <c>projectPath</c> (la radice del progetto di documentazione), come per l'FTS.
    /// </summary>
    [ApiController]
    [Route("api/codegraph")]
    public class CodeGraphController : ControllerBase, Microsoft.AspNetCore.Mvc.Filters.IAsyncActionFilter
    {
        /// <summary>
        /// Le chiamate di MarkAgent (il ponte MCP si presenta con <see cref="CodeQueryBudget.Header"/>) hanno
        /// <see cref="CodeQueryBudget.ForAgent"/> per tutte le loro query, sotto i 30 secondi dopo cui il ponte si arrende:
        /// la risposta, o un errore che dice come restringere, arriva sempre (20/11/2026). Le altre tengono i tempi di prima.
        /// </summary>
        [NonAction]
        public async Task OnActionExecutionAsync(Microsoft.AspNetCore.Mvc.Filters.ActionExecutingContext context, Microsoft.AspNetCore.Mvc.Filters.ActionExecutionDelegate next)
        {
            var fromAgent = string.Equals(context.HttpContext.Request.Headers[CodeQueryBudget.Header].ToString(), CodeQueryBudget.AgentCaller, StringComparison.OrdinalIgnoreCase);
            if (!fromAgent) { await next(); return; }
            using (CodeQueryBudget.Begin(CodeQueryBudget.ForAgent)) await next();
        }

        private readonly ICodeGraphStore _store;
        private readonly MdExplorer.Services.CodeGraph.ICodeAnalysisService _analysis;
        private readonly MdExplorer.Features.Services.CodeGraph.Grammars.GrammarStore _grammars;
        private readonly MdExplorer.Features.Services.CodeGraph.Grammars.IGrammarDownloader _grammarDownloader;
        private readonly MdExplorer.Features.Services.IUiLanguage _language;
        private readonly ILogger<CodeGraphController> _logger;

        public CodeGraphController(ICodeGraphStore store,
            MdExplorer.Services.CodeGraph.ICodeAnalysisService analysis,
            MdExplorer.Features.Services.CodeGraph.Grammars.GrammarStore grammars,
            MdExplorer.Features.Services.CodeGraph.Grammars.IGrammarDownloader grammarDownloader,
            MdExplorer.Features.Services.IUiLanguage language,
            ILogger<CodeGraphController> logger)
        {
            _store = store;
            _analysis = analysis;
            _grammars = grammars;
            _grammarDownloader = grammarDownloader;
            _language = language;
            _logger = logger;
        }

        public class GrammarRequest { public string GrammarId { get; set; } }
        public class DescribeSymbolRequest { public string ProjectPath { get; set; } public string SymbolId { get; set; } }
        public class DescribeFileRequest { public string ProjectPath { get; set; } public string Path { get; set; } }

        /// <summary>POST /api/codegraph/describe-file {projectPath, path} — «Descrivi il file con Mark»: a che cosa serve il file (code:FileDescription).</summary>
        [HttpPost("describe-file")]
        public Task<IActionResult> DescribeFile([FromBody] DescribeFileRequest request, CancellationToken ct) => Guarded(async () =>
        {
            var bad = ValidateProject(request?.ProjectPath); if (bad != null) return bad;
            if (string.IsNullOrWhiteSpace(request.Path)) return BadRequest(new { error = UiText.Say("path è obbligatorio (il percorso del file nel grafo)", "path is required (the path of the file in the graph)") });
            var job = HttpContext.RequestServices.GetRequiredService<MdExplorer.Services.CodeGraph.ICodeDocJobService>();
            var outcome = await job.DescribeFileAsync(request.ProjectPath, request.Path, ct);
            return outcome.Error != null ? StatusCode(422, outcome) : Ok(outcome);
        });

        /// <summary>
        /// POST /api/codegraph/describe-symbol {projectPath, symbolId} — «Descrivi con Mark» dal tasto destro del grafo (D27):
        /// un simbolo, aspettato fino alla fine; la risposta dice se è descritto o perché no.
        /// </summary>
        [HttpPost("describe-symbol")]
        public Task<IActionResult> DescribeSymbol([FromBody] DescribeSymbolRequest request, CancellationToken ct) => Guarded(async () =>
        {
            var bad = ValidateProject(request?.ProjectPath); if (bad != null) return bad;
            if (string.IsNullOrWhiteSpace(request.SymbolId)) return BadRequest(new { error = UiText.Say("symbolId è obbligatorio", "symbolId is required") });
            var job = HttpContext.RequestServices.GetRequiredService<MdExplorer.Services.CodeGraph.ICodeDocJobService>();
            var outcome = await job.DescribeSymbolAsync(request.ProjectPath, request.SymbolId, ct);
            return outcome.Error != null ? StatusCode(422, outcome) : Ok(outcome);
        });
        /// <summary>
        /// POST /api/codegraph/set-description {projectPath, path | symbolId, summary, returnsDescription, remarks, parameters, writtenBy}
        /// — la correzione di una descrizione scritta dall'agente (D34, MCP <c>code_set_description</c>): niente LLM, aggiorna
        /// lo script <c>.doc.ttl</c> e Fuseki. Campo <c>null</c> = com'è, stringa vuota = togli. 422 con il motivo se non si può.
        /// </summary>
        [HttpPost("set-description")]
        public Task<IActionResult> SetDescription([FromBody] MdExplorer.Services.CodeGraph.CodeDescriptionEdit request, CancellationToken ct) => Guarded(async () =>
        {
            var bad = ValidateProject(request?.ProjectPath); if (bad != null) return bad;
            var job = HttpContext.RequestServices.GetRequiredService<MdExplorer.Services.CodeGraph.ICodeDocJobService>();
            var outcome = await job.SetDescriptionAsync(request, ct);
            return outcome.Error != null ? StatusCode(422, outcome) : Ok(outcome);
        });

        public class DescribeRequest : FolderRequest { public string ConnectionId { get; set; } public bool Force { get; set; } public bool Review { get; set; } }
        public class CancelRequest { public string ConnectionId { get; set; } }

        /// <summary>
        /// POST /api/codegraph/describe {projectPath, folderPath, connectionId, force} — «Descrivi il codice» (F4): per ogni
        /// file della cartella l'AI scrive le descrizioni dei simboli senza descrizione o con la firma cambiata.
        /// Fire-and-forget; i progressi arrivano via SignalR <c>codeDocProgress</c> alla connessione data.
        /// </summary>
        [HttpPost("describe")]
        public IActionResult Describe([FromBody] DescribeRequest request)
        {
            var bad = ValidateProject(request?.ProjectPath);
            if (bad != null) return bad;
            if (string.IsNullOrWhiteSpace(request.ConnectionId)) return BadRequest(new { error = UiText.Say("connectionId è obbligatorio", "connectionId is required") });
            var rel = ToRelative(request.ProjectPath, request.FolderPath);
            if (rel == null) return BadRequest(new { error = UiText.Say("folderPath deve stare dentro il progetto", "folderPath must be inside the project") });
            var job = HttpContext.RequestServices.GetRequiredService<MdExplorer.Services.CodeGraph.ICodeDocJobService>();
            try { _ = job.RunDescribeAsync(request.ConnectionId, request.ProjectPath, rel, request.Force, CancellationToken.None, review: request.Review); }
            catch (InvalidOperationException ex) { return Conflict(new { error = ex.Message }); }
            return Ok(new { started = true, folder = rel });
        }

        /// <summary>
        /// GET /api/codegraph/describe/preview?projectPath&amp;folderPath&amp;review — l'anteprima di «Descrivi con Mark»
        /// (F12b): quante da descrivere o rifare, quante «da rivedere» e perché, quante domande. Non scrive, non chiama l'LLM.
        /// </summary>
        [HttpGet("describe/preview")]
        public Task<IActionResult> PreviewDescribe([FromQuery] string projectPath, [FromQuery] string folderPath, [FromQuery] bool review = false, [FromQuery] bool cached = false,
            [FromQuery] string connectionId = null, CancellationToken ct = default) => Guarded(async () =>
        {
            var bad = ValidateProject(projectPath);
            if (bad != null) return bad;
            var rel = ToRelative(projectPath, folderPath);
            if (rel == null) return BadRequest(new { error = UiText.Say("folderPath deve stare dentro il progetto", "folderPath must be inside the project") });
            var job = HttpContext.RequestServices.GetRequiredService<MdExplorer.Services.CodeGraph.ICodeDocJobService>();
            // cached (03/12/2026): i numeri dell'ultima volta con la data, senza rileggere i file del grafo; il calcolo è a comando
            if (cached) { try { return Ok(job.LastPreview(projectPath, rel)); } catch (InvalidOperationException ex) { return Conflict(new { error = ex.Message }); } }
            Action<string, int, int> progress = null;
            if (!string.IsNullOrWhiteSpace(connectionId))
            {
                var client = HttpContext.RequestServices.GetRequiredService<Microsoft.AspNetCore.SignalR.IHubContext<MdExplorer.Hubs.MonitorMDHub>>().Clients.Client(connectionId);
                long last = 0;
                progress = (step, done, of) =>
                {
                    // al più due messaggi al secondo, più il primo e l'ultimo di ogni passo
                    var now = DateTime.UtcNow.Ticks;
                    if (done != of && done != 1 && now - Interlocked.Read(ref last) < TimeSpan.TicksPerSecond / 2) return;
                    Interlocked.Exchange(ref last, now);
                    _ = client.SendAsync("codeDocPreviewProgress", new { projectPath, folderPath, step, done, total = of }, ct);
                };
            }
            try { return Ok(await job.PreviewAsync(projectPath, rel, review, ct, progress)); }
            catch (InvalidOperationException ex) { return Conflict(new { error = ex.Message }); }
        });

        /// <summary>
        /// GET /api/codegraph/source-control?projectPath&amp;folderPath — git o SVN, rilevati da soli (30/10/2026): la revisione
        /// da cui viene il grafo della cartella e quella di adesso, con le modifiche locali. Sola lettura.
        /// </summary>
        [HttpGet("source-control")]
        public Task<IActionResult> SourceControl([FromQuery] string projectPath, [FromQuery] string folderPath, CancellationToken ct = default) => Guarded(async () =>
        {
            var bad = ValidateProject(projectPath);
            if (bad != null) return bad;
            var rel = ToRelative(projectPath, folderPath);
            if (rel == null) return BadRequest(new { error = UiText.Say("folderPath deve stare dentro il progetto", "folderPath must be inside the project") });
            return Ok(await _analysis.SourceControlAsync(projectPath, rel, ct));
        });

        public class ResumeRequest { public string? ProjectPath { get; set; } public string? Folder { get; set; } public string? ConnectionId { get; set; } }

        /// <summary>
        /// GET /api/codegraph/describe/interrupted?projectPath — le descrizioni interrotte (punto 2c del 14/10): «in corso»
        /// senza un lavoro vivo (MdExplorer chiuso o caduto) o fallite. All'apertura del progetto la pagina le chiede.
        /// </summary>
        [HttpGet("describe/interrupted")]
        public Task<IActionResult> InterruptedDescriptions([FromQuery] string projectPath, CancellationToken ct = default) => Guarded(async () =>
        {
            var bad = ValidateProject(projectPath); if (bad != null) return bad;
            var job = HttpContext.RequestServices.GetRequiredService<MdExplorer.Services.CodeGraph.ICodeDocJobService>();
            return Ok(await job.InterruptedAsync(projectPath, ct));
        });

        /// <summary>
        /// GET /api/codegraph/background?projectPath — il pannello dei lavori in sfondo (punto 2d del 14/10), alla sua
        /// apertura e a ogni riconnessione; dopo, gli eventi <c>codeDescriptionStatus</c> e <c>codeScanStatus</c>.
        /// <c>state</c>: <c>running</c> (lavoro vivo), <c>interrupted</c> (MdExplorer chiuso a metà), <c>failed</c>,
        /// <c>stopped</c> (fermata dall'utente) — le ultime tre con «Riprendi» e «Lascia stare».
        /// </summary>
        [HttpGet("background")]
        public Task<IActionResult> Background([FromQuery] string projectPath, CancellationToken ct = default) => Guarded(async () =>
        {
            var bad = ValidateProject(projectPath); if (bad != null) return bad;
            var job = HttpContext.RequestServices.GetRequiredService<MdExplorer.Services.CodeGraph.ICodeDocJobService>();
            var live = job.Running(projectPath).Select(p => p.Folder).ToHashSet();
            var descriptions = (await job.BackgroundAsync(projectPath, ct)).Select(r => new
            {
                state = live.Contains(r.ProgramFolder) ? "running"
                    : r.Status == MdExplorer.Features.Services.CodeGraph.CodeDescriptionRun.Failed ? "failed"
                    : r.Status == MdExplorer.Features.Services.CodeGraph.CodeDescriptionRun.Cancelled ? "stopped" : "interrupted",
                run = r,
            });
            // finished: gli esiti recenti, per la finestra che era scollegata quando la scansione è finita
            return Ok(new { descriptions, scans = _analysis.Scanning(projectPath), finished = _analysis.Finished(projectPath) });
        });

        /// <summary>POST /api/codegraph/describe/resume {projectPath, folder, connectionId} — «Continua»: dal file a cui era arrivata.</summary>
        [HttpPost("describe/resume")]
        public Task<IActionResult> ResumeDescribe([FromBody] ResumeRequest request, CancellationToken ct = default) => Guarded(async () =>
        {
            var bad = ValidateProject(request?.ProjectPath); if (bad != null) return bad;
            if (string.IsNullOrWhiteSpace(request.ConnectionId)) return BadRequest(new { error = UiText.Say("connectionId è obbligatorio", "connectionId is required") });
            var job = HttpContext.RequestServices.GetRequiredService<MdExplorer.Services.CodeGraph.ICodeDocJobService>();
            var run = (await job.ResumableAsync(request.ProjectPath, ct)).FirstOrDefault(r => r.ProgramFolder == request.Folder);
            if (run == null) return NotFound(new { error = UiText.Say($"nessuna descrizione da riprendere per '{request.Folder}'", $"no description to resume for '{request.Folder}'") });
            try { _ = job.RunDescribeAsync(request.ConnectionId, request.ProjectPath, run.ProgramFolder, run.Force, CancellationToken.None, run); }
            catch (InvalidOperationException ex) { return Conflict(new { error = ex.Message }); }
            return Ok(new { started = true, folder = run.ProgramFolder, fromFile = run.CurrentFile, fileIndex = run.FileIndex });
        });

        /// <summary>POST /api/codegraph/describe/dismiss {projectPath, folder} — «Lascia stare»: la traccia si toglie, non si chiede più.</summary>
        [HttpPost("describe/dismiss")]
        public Task<IActionResult> DismissDescribe([FromBody] ResumeRequest request, CancellationToken ct = default) => Guarded(async () =>
        {
            var bad = ValidateProject(request?.ProjectPath); if (bad != null) return bad;
            if (string.IsNullOrWhiteSpace(request.Folder)) return BadRequest(new { error = UiText.Say("folder è obbligatorio", "folder is required") });
            await _store.RemoveDescriptionRunAsync(request.ProjectPath, request.Folder, ct);
            return Ok(new { dismissed = request.Folder });
        });

        /// <summary>POST /api/codegraph/describe/stop {projectPath, folder} — «Ferma» dal pannello: la traccia resta, da riprendere.</summary>
        [HttpPost("describe/stop")]
        public IActionResult StopDescribe([FromBody] ResumeRequest request)
        {
            var bad = ValidateProject(request?.ProjectPath); if (bad != null) return bad;
            if (string.IsNullOrWhiteSpace(request.Folder)) return BadRequest(new { error = UiText.Say("folder è obbligatorio", "folder is required") });
            var job = HttpContext.RequestServices.GetRequiredService<MdExplorer.Services.CodeGraph.ICodeDocJobService>();
            return job.Stop(request.ProjectPath, request.Folder) ? Ok(new { stopping = request.Folder }) : NotFound(new { error = UiText.Say($"nessuna descrizione in corso per '{request.Folder}'", $"no description in progress for '{request.Folder}'") });
        }

        /// <summary>POST /api/codegraph/describe/cancel {connectionId}</summary>
        [HttpPost("describe/cancel")]
        public IActionResult CancelDescribe([FromBody] CancelRequest request)
        {
            if (string.IsNullOrWhiteSpace(request?.ConnectionId)) return BadRequest(new { error = UiText.Say("connectionId è obbligatorio", "connectionId is required") });
            HttpContext.RequestServices.GetRequiredService<MdExplorer.Services.CodeGraph.ICodeDocJobService>().Cancel(request.ConnectionId);
            return Ok(new { cancelled = true });
        }

        /// <summary>GET /api/codegraph/grammars — il catalogo delle grammatiche tree-sitter con lo stato sul disco (D8).</summary>
        [HttpGet("grammars")]
        public IActionResult Grammars()
        {
            var list = MdExplorer.Features.Services.CodeGraph.Grammars.GrammarCatalog.All.Select(g =>
            {
                var installed = _grammars.Installed(g);
                return new
                {
                    id = g.Id, languageId = g.LanguageId, displayName = g.DisplayName, approxSizeKb = g.ApproxSizeKb,
                    installed = installed != null, version = installed?.Version, installedAt = installed?.InstalledAt, path = installed?.Path,
                };
            });
            return Ok(new { rid = _grammars.Rid, folder = _grammars.Folder, grammars = list });
        }

        /// <summary>POST /api/codegraph/grammars/download {grammarId} — scarica e installa una grammatica da mdexplorer.net.</summary>
        [HttpPost("grammars/download")]
        public async Task<IActionResult> DownloadGrammar([FromBody] GrammarRequest request, CancellationToken ct)
        {
            if (string.IsNullOrWhiteSpace(request?.GrammarId)) return BadRequest(new { error = UiText.Say("grammarId è obbligatorio", "grammarId is required") });
            try
            {
                var installed = await _grammarDownloader.DownloadAsync(request.GrammarId, ct);
                return Ok(installed);
            }
            catch (InvalidOperationException ex)
            {
                _logger.LogWarning("[CodeGraph] download grammatica '{Id}' fallito: {Why}", request.GrammarId, ex.Message);
                return BadRequest(new { error = ex.Message });
            }
            catch (System.Net.Http.HttpRequestException ex)
            {
                return BadRequest(new { error = $"Rete: {ex.Message}" });
            }
        }

        /// <summary>DELETE /api/codegraph/grammars/{grammarId} — toglie una grammatica dal disco.</summary>
        [HttpDelete("grammars/{grammarId}")]
        public IActionResult RemoveGrammar(string grammarId)
        {
            try { _grammars.Remove(MdExplorer.Features.Services.CodeGraph.Grammars.GrammarCatalog.Require(grammarId)); return Ok(new { removed = grammarId }); }
            catch (InvalidOperationException ex) { return BadRequest(new { error = ex.Message }); }
        }

        /// <summary>GET /api/codegraph/compiler — il compilatore C/C++ (Clang) sul disco: c'è, quale versione, dove; se manca, che cosa.</summary>
        [HttpGet("compiler")]
        public IActionResult Compiler()
        {
            var store = HttpContext.RequestServices.GetRequiredService<MdExplorer.Features.Services.CodeGraph.Clang.ClangToolchainStore>();
            var installed = store.Installed();
            return Ok(new
            {
                rid = store.Rid, version = MdExplorer.Features.Services.CodeGraph.Clang.ClangToolchain.Version, home = store.Home,
                installed = installed != null, installedAt = installed?.InstalledAt, fromVariable = installed?.FromVariable ?? false,
                missing = store.Missing(), approxDownloadMb = MdExplorer.Features.Services.CodeGraph.Clang.ClangToolchain.ApproxDownloadMb(store.Rid),
            });
        }

        /// <summary>POST /api/codegraph/compiler/download — scarica e installa il compilatore C/C++ da mdexplorer.net.</summary>
        [HttpPost("compiler/download")]
        public async Task<IActionResult> DownloadCompiler(CancellationToken ct)
        {
            try
            {
                var installed = await HttpContext.RequestServices.GetRequiredService<MdExplorer.Features.Services.CodeGraph.Clang.IClangToolchainDownloader>().DownloadAsync(ct);
                return Ok(installed);
            }
            catch (InvalidOperationException ex)
            {
                _logger.LogWarning("[CodeGraph] download del compilatore C/C++ fallito: {Why}", ex.Message);
                return BadRequest(new { error = ex.Message });
            }
            catch (System.Net.Http.HttpRequestException ex)
            {
                return BadRequest(new { error = UiText.Say($"Rete: {ex.Message}", $"Network: {ex.Message}") });
            }
        }

        /// <summary>DELETE /api/codegraph/compiler — toglie dal disco il compilatore C/C++ scaricato.</summary>
        [HttpDelete("compiler")]
        public IActionResult RemoveCompiler()
        {
            HttpContext.RequestServices.GetRequiredService<MdExplorer.Features.Services.CodeGraph.Clang.ClangToolchainStore>().Remove();
            return Ok(new { removed = true });
        }

        public class GenerateRequest { public string ProjectPath { get; set; } }
        // FolderPath annullabile: con <Nullable>annotations</Nullable> una string non annullabile diventa [Required] e «analizza tutto il progetto» (FolderPath assente) rispondeva 400
        // ------------------------------------------------------------------ regole di arricchimento (D42)

        public class RuleTryRequest { public string ProjectPath { get; set; } public System.Text.Json.JsonElement Rule { get; set; } }
        public class RuleProposeRequest : RuleTryRequest
        {
            public string? Problem { get; set; }
            public System.Collections.Generic.List<CodeRuleSampleCheck>? SampleChecks { get; set; }
            public System.Collections.Generic.List<CodeRuleAnalysis>? FurtherAnalyses { get; set; }
            public string? ProposedBy { get; set; }
        }
        public class RuleProposalRequest { public string ProjectPath { get; set; } public string ProposalId { get; set; } public System.Collections.Generic.List<string>? Scope { get; set; } }
        public class RuleRemoveRequest
        {
            public string ProjectPath { get; set; }
            public string RuleId { get; set; }
            /// <summary>Chi la ritira e perché, quando è MarkAgent (MCP <c>code_rule_remove</c>): finisce nel log.</summary>
            public string Reason { get; set; }
            public string RemovedBy { get; set; }
        }

        private CodeRuleService Rules => HttpContext.RequestServices.GetRequiredService<CodeRuleService>();
        private MdExplorer.Services.CodeGraph.CodeRulePending Pending => HttpContext.RequestServices.GetRequiredService<MdExplorer.Services.CodeGraph.CodeRulePending>();

        private static CodeEnrichmentRule ParseRule(System.Text.Json.JsonElement rule)
            => rule.ValueKind == System.Text.Json.JsonValueKind.Object ? CodeEnrichmentRule.Parse(rule.GetRawText())
             : throw new CodeRuleException(UiText.Say("rule deve essere un oggetto JSON.", "rule must be a JSON object."));

        /// <summary>Le regole rispondono 422 con il motivo: sono errori che chi propone (Mark) deve leggere e correggere.</summary>
        private Task<IActionResult> RuleGuarded(Func<Task<IActionResult>> action) => Guarded(async () =>
        {
            try { return await action(); }
            catch (CodeRuleException ex) { return StatusCode(422, new { error = ex.Message }); }
        });

        /// <summary>POST /api/codegraph/rules/try {projectPath, rule} — la prova a secco (MCP <c>code_rule_try</c>): niente scritto.</summary>
        [HttpPost("rules/try")]
        public Task<IActionResult> TryRule([FromBody] RuleTryRequest request, CancellationToken ct) => RuleGuarded(async () =>
        {
            var bad = ValidateProject(request?.ProjectPath); if (bad != null) return bad;
            return Ok(await Rules.PreviewAsync(request.ProjectPath, ParseRule(request.Rule), ct));
        });

        /// <summary>
        /// POST /api/codegraph/rules/propose {projectPath, rule, problem, sampleChecks, furtherAnalyses, proposedBy} — MarkAgent
        /// propone la regola all'utente (MCP <c>code_rule_propose</c>). Arriva al wizard solo se MdExplorer la accetta e se
        /// ogni collegamento del campione è stato verificato giusto nel sorgente; le analisi proposte vanno nel file del progetto.
        /// </summary>
        [HttpPost("rules/propose")]
        public Task<IActionResult> ProposeRule([FromBody] RuleProposeRequest request, CancellationToken ct) => RuleGuarded(async () =>
        {
            var bad = ValidateProject(request?.ProjectPath); if (bad != null) return bad;
            if (string.IsNullOrWhiteSpace(request.Problem))
                return StatusCode(422, new { error = UiText.Say("problem è obbligatorio: il buco del grafo che la regola chiude, in parole semplici per l'utente.", "problem is required: the gap in the graph the rule closes, in plain words for the user.") });
            var rule = ParseRule(request.Rule);
            var preview = await Rules.PreviewAsync(request.ProjectPath, rule, ct);
            if (!preview.Accepted) return StatusCode(422, new { error = UiText.Say("Regola respinta: ", "Rule rejected: ") + string.Join(" ", preview.RejectReasons), preview });
            var problems = CodeRuleProposals.SampleProblems(preview, request.SampleChecks);
            if (problems.Count > 0) return StatusCode(422, new { error = string.Join(" ", problems), sample = preview.Sample });
            var by = string.IsNullOrWhiteSpace(request.ProposedBy) ? "MarkAgent" : request.ProposedBy;
            var analyses = CodeRuleProposals.AddAnalyses(request.ProjectPath, request.FurtherAnalyses, request.Problem, by);
            var proposal = Pending.Add(new CodeRuleProposal
            {
                ProjectPath = request.ProjectPath, Rule = rule, Problem = request.Problem.Trim(), SampleChecks = request.SampleChecks,
                FurtherAnalyses = request.FurtherAnalyses ?? new System.Collections.Generic.List<CodeRuleAnalysis>(),
                Preview = preview, ProposedBy = by, ProposedAt = DateTime.UtcNow.ToString("o"),
            });
            return Ok(new { proposalId = proposal.Id, preview.Resolved, preview.EdgeCount, analyses = analyses.Count });
        });

        /// <summary>GET /api/codegraph/rules/proposals?projectPath — le proposte che aspettano il wizard.</summary>
        [HttpGet("rules/proposals")]
        public IActionResult RuleProposals([FromQuery] string projectPath)
        {
            var bad = ValidateProject(projectPath); if (bad != null) return bad;
            return Ok(Pending.List(projectPath));
        }

        /// <summary>POST /api/codegraph/rules/proposals/preview {projectPath, proposalId, scope} — i numeri con la portata scelta nel wizard.</summary>
        [HttpPost("rules/proposals/preview")]
        public Task<IActionResult> PreviewProposal([FromBody] RuleProposalRequest request, CancellationToken ct) => RuleGuarded(async () =>
        {
            var bad = ValidateProject(request?.ProjectPath); if (bad != null) return bad;
            var proposal = Pending.Get(request.ProjectPath, request.ProposalId);
            if (proposal == null) return NotFound(new { error = UiText.Say("Proposta non trovata (già decisa, o il servizio è ripartito).", "Proposal not found (already decided, or the service restarted).") });
            var rule = CodeEnrichmentRule.Parse(proposal.Rule.ToJson());
            rule.Scope = request.Scope ?? new System.Collections.Generic.List<string>();
            return Ok(await Rules.PreviewAsync(request.ProjectPath, rule, ct));
        });

        /// <summary>POST /api/codegraph/rules/proposals/discard {projectPath, proposalId} — l'utente ha detto no.</summary>
        [HttpPost("rules/proposals/discard")]
        public IActionResult DiscardProposal([FromBody] RuleProposalRequest request)
        {
            var bad = ValidateProject(request?.ProjectPath); if (bad != null) return bad;
            return Ok(new { removed = Pending.Remove(request.ProjectPath, request.ProposalId) });
        }

        /// <summary>
        /// POST /api/codegraph/rules/proposals/apply {projectPath, proposalId, scope} — il «Sì» del wizard: la regola con la
        /// portata scelta va nel progetto e i suoi archi nel grafo.
        /// </summary>
        [HttpPost("rules/proposals/apply")]
        public Task<IActionResult> ApplyProposal([FromBody] RuleProposalRequest request, CancellationToken ct) => RuleGuarded(async () =>
        {
            var bad = ValidateProject(request?.ProjectPath); if (bad != null) return bad;
            var proposal = Pending.Get(request.ProjectPath, request.ProposalId);
            if (proposal == null) return NotFound(new { error = UiText.Say("Proposta non trovata (già decisa, o il servizio è ripartito).", "Proposal not found (already decided, or the service restarted).") });
            var rule = CodeEnrichmentRule.Parse(proposal.Rule.ToJson());
            rule.Scope = request.Scope ?? new System.Collections.Generic.List<string>();
            var preview = await Rules.ApplyAsync(request.ProjectPath, rule, UiText.Say($"{proposal.ProposedBy}, approvata dall'utente", $"{proposal.ProposedBy}, approved by the user"), ct);
            Pending.Remove(request.ProjectPath, proposal.Id);
            return Ok(new { ruleId = rule.Id, preview });
        });

        /// <summary>GET /api/codegraph/rules?projectPath — le regole attive e le analisi proposte del progetto (MCP <c>code_rules</c>).</summary>
        [HttpGet("rules")]
        public IActionResult ListRules([FromQuery] string projectPath)
        {
            var bad = ValidateProject(projectPath); if (bad != null) return bad;
            try { return Ok(new { rules = Rules.List(projectPath), analyses = CodeRuleProposals.ReadAnalyses(projectPath) }); }
            catch (CodeRuleException ex) { return StatusCode(422, new { error = ex.Message }); }
        }

        /// <summary>POST /api/codegraph/rules/remove {projectPath, ruleId} — «Annulla questa regola», e MarkAgent quando il confronto col sorgente la dà per sbagliata (MCP <c>code_rule_remove</c>): via la regola e i suoi archi.</summary>
        [HttpPost("rules/remove")]
        public Task<IActionResult> RemoveRule([FromBody] RuleRemoveRequest request, CancellationToken ct) => RuleGuarded(async () =>
        {
            var bad = ValidateProject(request?.ProjectPath); if (bad != null) return bad;
            var removed = await Rules.RemoveAsync(request.ProjectPath, request.RuleId, ct);
            if (removed && !string.IsNullOrWhiteSpace(request.RemovedBy))
                _logger.LogInformation("[CodeRules] '{Project}': regola '{Rule}' ritirata da {By}: {Reason}", request.ProjectPath, request.RuleId, request.RemovedBy, request.Reason);
            return Ok(new { removed });
        });

        // ------------------------------------------------------------------ linguaggi scritti da MarkAgent (D42 passo 2)

        public class LanguageTryRequest { public string ProjectPath { get; set; } public string Definition { get; set; } }
        public class LanguageProposeRequest : LanguageTryRequest
        {
            public string? Problem { get; set; }
            public System.Collections.Generic.List<CodeLanguageSampleCheck>? SampleChecks { get; set; }
            public System.Collections.Generic.List<CodeRuleAnalysis>? FurtherAnalyses { get; set; }
            public string? ProposedBy { get; set; }
        }
        public class LanguageProposalRequest { public string ProjectPath { get; set; } public string ProposalId { get; set; } }
        public class LanguageUndoRequest { public string ProjectPath { get; set; } public string LanguageId { get; set; } }

        private MdExplorer.Services.CodeGraph.CodeLanguageService LanguageProposals => HttpContext.RequestServices.GetRequiredService<MdExplorer.Services.CodeGraph.CodeLanguageService>();

        /// <summary>Come le regole: un linguaggio sbagliato risponde 422 con il file, il campo e il motivo, per chi lo corregge.</summary>
        private Task<IActionResult> LanguageGuarded(Func<Task<IActionResult>> action) => RuleGuarded(async () =>
        {
            try { return await action(); }
            catch (LanguageDefinitionException ex) { return StatusCode(422, new { error = ex.Reason }); }
        });

        /// <summary>POST /api/codegraph/languages/try {projectPath, definition} — la prova a secco di un language.yml (MCP <c>code_language_try</c>): niente scritto.</summary>
        [HttpPost("languages/try")]
        public Task<IActionResult> TryLanguage([FromBody] LanguageTryRequest request, CancellationToken ct) => LanguageGuarded(async () =>
        {
            var bad = ValidateProject(request?.ProjectPath); if (bad != null) return bad;
            return Ok(await LanguageProposals.TryAsync(request.ProjectPath, request.Definition, ct));
        });

        /// <summary>
        /// POST /api/codegraph/languages/propose {projectPath, definition, problem, sampleChecks, furtherAnalyses, proposedBy} —
        /// MarkAgent propone il linguaggio all'utente (MCP <c>code_language_propose</c>): arriva al wizard solo se MdExplorer
        /// lo accetta e se ogni file del campione è stato aperto e trovato giusto.
        /// </summary>
        [HttpPost("languages/propose")]
        public Task<IActionResult> ProposeLanguage([FromBody] LanguageProposeRequest request, CancellationToken ct) => LanguageGuarded(async () =>
        {
            var bad = ValidateProject(request?.ProjectPath); if (bad != null) return bad;
            if (string.IsNullOrWhiteSpace(request.Problem))
                return StatusCode(422, new { error = UiText.Say("problem è obbligatorio: che cosa il grafo non sa di queste pagine, in parole semplici per l'utente.", "problem is required: what the graph does not know about these pages, in plain words for the user.") });
            var preview = await LanguageProposals.TryAsync(request.ProjectPath, request.Definition, ct);
            if (!preview.Accepted) return StatusCode(422, new { error = UiText.Say("Linguaggio respinto: ", "Language rejected: ") + string.Join(" ", preview.RejectReasons), preview });
            var problems = CodeLanguageProposals.SampleProblems(preview, request.SampleChecks);
            if (problems.Count > 0) return StatusCode(422, new { error = string.Join(" ", problems), sample = preview.Sample });
            var by = string.IsNullOrWhiteSpace(request.ProposedBy) ? "MarkAgent" : request.ProposedBy;
            var analyses = CodeRuleProposals.AddAnalyses(request.ProjectPath, request.FurtherAnalyses, request.Problem, by);
            var proposal = Pending.AddLanguage(new CodeLanguageProposal
            {
                ProjectPath = request.ProjectPath, Definition = request.Definition, Problem = request.Problem.Trim(),
                SampleChecks = request.SampleChecks, FurtherAnalyses = request.FurtherAnalyses ?? new System.Collections.Generic.List<CodeRuleAnalysis>(),
                Preview = preview, ProposedBy = by, ProposedAt = DateTime.UtcNow.ToString("o"),
            });
            return Ok(new { proposalId = proposal.Id, preview.LanguageId, preview.Files, analyses = analyses.Count });
        });

        /// <summary>GET /api/codegraph/languages/proposals?projectPath — i linguaggi che aspettano il wizard.</summary>
        [HttpGet("languages/proposals")]
        public IActionResult LanguageProposalList([FromQuery] string projectPath)
        {
            var bad = ValidateProject(projectPath); if (bad != null) return bad;
            return Ok(Pending.Languages(projectPath));
        }

        /// <summary>POST /api/codegraph/languages/proposals/discard {projectPath, proposalId} — l'utente ha detto no.</summary>
        [HttpPost("languages/proposals/discard")]
        public IActionResult DiscardLanguageProposal([FromBody] LanguageProposalRequest request)
        {
            var bad = ValidateProject(request?.ProjectPath); if (bad != null) return bad;
            return Ok(new { removed = Pending.RemoveLanguage(request.ProjectPath, request.ProposalId) });
        }

        /// <summary>
        /// POST /api/codegraph/languages/proposals/apply {projectPath, proposalId} — il «Sì»: il pacchetto nel progetto, il
        /// linguaggio nelle cartelle program con i suoi file, la loro analisi in sfondo.
        /// </summary>
        [HttpPost("languages/proposals/apply")]
        public Task<IActionResult> ApplyLanguageProposal([FromBody] LanguageProposalRequest request, CancellationToken ct) => LanguageGuarded(async () =>
        {
            var bad = ValidateProject(request?.ProjectPath); if (bad != null) return bad;
            var proposal = Pending.GetLanguage(request.ProjectPath, request.ProposalId);
            if (proposal == null) return NotFound(new { error = UiText.Say("Proposta non trovata (già decisa, o il servizio è ripartito).", "Proposal not found (already decided, or the service restarted).") });
            var preview = await LanguageProposals.ApplyAsync(proposal, ct);
            Pending.RemoveLanguage(request.ProjectPath, proposal.Id);
            return Ok(new { languageId = preview.LanguageId, preview });
        });

        /// <summary>POST /api/codegraph/languages/undo {projectPath, languageId} — «Annulla»: solo per un linguaggio appena scritto dal wizard.</summary>
        [HttpPost("languages/undo")]
        public Task<IActionResult> UndoLanguage([FromBody] LanguageUndoRequest request, CancellationToken ct) => LanguageGuarded(async () =>
        {
            var bad = ValidateProject(request?.ProjectPath); if (bad != null) return bad;
            return Ok(new { undone = await LanguageProposals.UndoAsync(request.ProjectPath, request.LanguageId, ct) });
        });

        public class FolderRequest { public string ProjectPath { get; set; } public string? FolderPath { get; set; } }
        public class LanguagesRequest : FolderRequest { public System.Collections.Generic.List<string> Languages { get; set; } public string? Describe { get; set; } }

        public class LanguagePackageImportRequest { public string ProjectPath { get; set; } public string SourcePath { get; set; } public bool Replace { get; set; } }

        /// <summary>
        /// POST /api/codegraph/language-packages/import {projectPath, sourcePath, replace} — «Importa linguaggio…» (B6d): un
        /// pacchetto da una cartella o da uno .zip in <c>.mde-languages/&lt;id&gt;/</c>, letto tutto prima di copiarlo; poi le sue
        /// skill nelle cartelle dei motori del progetto. 400 = pacchetto non valido (file e motivo); 409 = c'è già, con le due
        /// versioni: si rimanda con <c>replace: true</c> dopo la conferma dell'utente.
        /// </summary>
        [HttpPost("language-packages/import")]
        public IActionResult ImportLanguagePackage([FromBody] LanguagePackageImportRequest request)
        {
            var bad = ValidateProject(request?.ProjectPath);
            if (bad != null) return bad;
            MdExplorer.Features.Services.CodeGraph.LanguagePackageImport.Result result;
            try { result = MdExplorer.Features.Services.CodeGraph.LanguagePackageImport.Import(request.ProjectPath, request.SourcePath, request.Replace); }
            catch (MdExplorer.Features.Services.CodeGraph.LanguagePackageExistsException ex)
            {
                return Conflict(new { error = ex.Message, id = ex.Id, existingVersion = ex.ExistingVersion, importedVersion = ex.ImportedVersion });
            }
            catch (MdExplorer.Features.Services.CodeGraph.LanguageDefinitionException ex) { return BadRequest(new { error = ex.Message }); }
            catch (Exception ex) when (ex is IOException or ArgumentException or UnauthorizedAccessException or InvalidDataException)
            {
                return BadRequest(new { error = ex.Message });
            }

            // le skill del pacchetto subito, per i motori che il progetto ha (la loro cartella delle skill c'è)
            var installed = new System.Collections.Generic.List<string>();
            foreach (var layout in HarnessLayout.All)
                if (Directory.Exists(Path.Combine(request.ProjectPath, layout.SkillsFolder.Replace('/', Path.DirectorySeparatorChar))))
                    installed.AddRange(LanguageSkillInstaller.Sync(request.ProjectPath, layout));
            _logger.LogInformation("[CodeGraph] pacchetto di linguaggio '{Id}' v{Version} importato da {Source}{Replaced}; skill: {Skills}",
                result.Id, result.Version, request.SourcePath, result.Replaced ? " (sostituito)" : "", installed.Count == 0 ? "nessuna" : string.Join("; ", installed));
            return Ok(new
            {
                id = result.Id, displayName = result.DisplayName, version = result.Version, replaced = result.Replaced,
                folder = MdExplorer.Features.Services.CodeGraph.CodeGraphPaths.ToProjectRelative(request.ProjectPath, result.Folder),
                skills = result.Skills, hasPrompt = result.HasPrompt, installed,
            });
        }

        public class SeedPreviewRequest
        {
            /// <summary>La finestra che riceve i passi della scoperta (evento <c>seedProgress</c>); facoltativo.</summary>
            public string? ConnectionId { get; set; }
            /// <summary>Fin dove scendere: 0 = solo il seme, 1 = i file che usa, …; assente = fino in fondo.</summary>
            public int? MaxDepth { get; set; }
            public string ProjectPath { get; set; }
            public string Seed { get; set; }
            public System.Collections.Generic.List<string>? Pruned { get; set; }
            public System.Collections.Generic.List<string>? Included { get; set; }
            public int? MaxFiles { get; set; }
            public long? MaxLines { get; set; }
        }

        /// <summary>
        /// POST /api/codegraph/seeds/preview {projectPath, seed, pruned?, maxFiles?, maxLines?} — «Analizza questo programma» (F3a,
        /// 10/11/2026): la chiusura delle dipendenze di un file, scoperta col parser e senza scrivere niente. Per la finestra
        /// dell'anteprima: i file con profondità, da dove arrivano e che cosa se ne usa; i riferimenti non seguiti, una volta
        /// sola con gli usi; se il budget di sicurezza è scattato. 400 = file o linguaggio che non va, col motivo.
        /// </summary>
        [HttpPost("seeds/preview")]
        public Task<IActionResult> PreviewSeed([FromBody] SeedPreviewRequest request, CancellationToken ct) => Guarded(async () =>
        {
            var bad = ValidateProject(request?.ProjectPath);
            if (bad != null) return bad;
            var seeds = HttpContext.RequestServices.GetRequiredService<MdExplorer.Services.CodeGraph.CodeSeedService>();
            MdExplorer.Services.CodeGraph.CodeSeedPreview preview;
            try { preview = await seeds.PreviewAsync(request.ProjectPath, request.Seed, request.Pruned, request.MaxFiles, request.MaxLines, ct, request.Included, request.ConnectionId, request.MaxDepth); }
            catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or IOException or MdExplorer.Features.Services.CodeGraph.LanguageDefinitionException)
            {
                return BadRequest(new { error = ex.Message });
            }
            var c = preview.Closure;
            return Ok(new
            {
                seed = preview.Seed, language = preview.Language, budgetReached = c.BudgetReached, lines = c.Lines, depthCut = c.DepthCut,
                files = c.Files.Select(f => new { path = f.Path, depth = f.Depth, from = f.From, written = f.Written, whole = f.Whole, lines = f.Lines,
                    symbolCount = f.Symbols.Count, symbols = f.Symbols.Take(20) }),
                misses = c.Misses.Select(m => new { kind = m.Kind, written = m.Written, uses = m.Uses, from = m.From, candidates = m.Candidates }),
                implementations = c.Implementations.Select(i => new { contract = i.Contract, candidates = i.Candidates, created = i.Created, followed = i.Followed, auto = i.Auto, reason = i.Reason }),
            });
        });

        public class SeedApplyRequest
        {
            public string ProjectPath { get; set; }
            public string Seed { get; set; }
            public System.Collections.Generic.List<string>? Pruned { get; set; }
            public System.Collections.Generic.List<string>? Included { get; set; }
            public bool Confirm { get; set; }
        }

        private static object SeedView(MdExplorer.Services.CodeGraph.CodeSeedAnalysisOutcome r) => new
        {
            seed = r.Seed, needsConfirmation = r.NeedsConfirmation, added = r.Added, removed = r.Removed, budgetReached = r.BudgetReached,
            outcome = r.Outcome == null ? null : new
            {
                files = r.Outcome.FilesInPerimeter, reparsed = r.Outcome.Reparsed, scriptsRemoved = r.Outcome.ScriptsRemoved, crossLinked = r.Outcome.CrossLinked,
                loaded = r.Outcome.Load?.Loaded, failed = r.Outcome.Load?.Failed, firstError = r.Outcome.Load?.FirstError, warnings = r.Outcome.Warnings,
            },
        };

        /// <summary>
        /// POST /api/codegraph/seeds/apply {projectPath, seed, pruned?, confirm?} — conferma dell'anteprima (F3b): il seme e le sue
        /// potature nel .development.yml (schema 4), poi la struttura dei soli file della chiusura. Se la chiusura è cambiata da
        /// quella confermata e confirm è falso, niente si scrive oltre al seme: needsConfirmation con added/removed.
        /// </summary>
        [HttpPost("seeds/apply")]
        public Task<IActionResult> ApplySeed([FromBody] SeedApplyRequest request, CancellationToken requestAborted, [FromQuery] bool background = false) => LongRunning("seeds/apply", request, background, requestAborted, async ct =>
        {
            var bad = ValidateProject(request?.ProjectPath);
            if (bad != null) return bad;
            try
            {
                _analysis.SaveSeed(request.ProjectPath, request.Seed, request.Pruned, included: request.Included);
                return Ok(SeedView(await _analysis.AnalyzeSeedAsync(request.ProjectPath, request.Seed, request.Confirm, ct)));
            }
            catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or IOException or MdExplorer.Features.Services.CodeGraph.LanguageDefinitionException)
            {
                return BadRequest(new { error = ex.Message });
            }
        });

        /// <summary>POST /api/codegraph/seeds/analyze {projectPath, seed, confirm?} — rilancia un seme già salvato (F3b).</summary>
        [HttpPost("seeds/analyze")]
        public Task<IActionResult> AnalyzeSeed([FromBody] SeedApplyRequest request, CancellationToken requestAborted, [FromQuery] bool background = false) => LongRunning("seeds/analyze", request, background, requestAborted, async ct =>
        {
            var bad = ValidateProject(request?.ProjectPath);
            if (bad != null) return bad;
            try { return Ok(SeedView(await _analysis.AnalyzeSeedAsync(request.ProjectPath, request.Seed, request.Confirm, ct))); }
            catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or IOException or MdExplorer.Features.Services.CodeGraph.LanguageDefinitionException)
            {
                return BadRequest(new { error = ex.Message });
            }
        });

        /// <summary>POST /api/codegraph/seeds/remove {projectPath, seed} — toglie un seme e i file che nessun altro vuole (F3b).</summary>
        [HttpPost("seeds/remove")]
        public Task<IActionResult> RemoveSeed([FromBody] SeedApplyRequest request, CancellationToken requestAborted, [FromQuery] bool background = false) => LongRunning("seeds/remove", request, background, requestAborted, async ct =>
        {
            var bad = ValidateProject(request?.ProjectPath);
            if (bad != null) return bad;
            return Ok(SeedView(await _analysis.RemoveSeedAsync(request.ProjectPath, request.Seed, ct)));
        });

        /// <summary>GET /api/codegraph/seeds?projectPath=… — i semi del progetto, con la chiusura confermata su questa macchina.</summary>
        [HttpGet("seeds")]
        public IActionResult Seeds([FromQuery] string projectPath)
        {
            var bad = ValidateProject(projectPath);
            if (bad != null) return bad;
            var store = HttpContext.RequestServices.GetRequiredService<MdExplorer.Services.CodeGraph.CodeSeedStore>().All(projectPath);
            return Ok(MdExplorer.Services.CodeGraph.CodeAnalysisService.SeedsOf(projectPath).Select(s => new
            {
                seed = s.Path, pruned = s.Pruned, included = s.Included,
                language = store.TryGetValue(s.Path, out var c) ? c.Language : null,
                files = c?.Files.Count, confirmedAt = c?.ConfirmedAt,
            }));
        }

        public class SeedProposeRequest
        {
            public string ProjectPath { get; set; }
            public System.Collections.Generic.List<string>? Seeds { get; set; }
            public string? Reason { get; set; }
            public string? ProposedBy { get; set; }
        }

        /// <summary>
        /// POST /api/codegraph/seeds/propose {projectPath, seeds[], reason, proposedBy} — MarkAgent propone dei programmi da
        /// analizzare (MCP <c>code_analysis_propose</c>, F5). Ogni seme deve essere un file di un linguaggio che la chiusura sa
        /// seguire, nel progetto o in una radice collegata; altrimenti 422 col motivo, perché Mark corregga. Li lancia l'utente.
        /// </summary>
        [HttpPost("seeds/propose")]
        public async Task<IActionResult> ProposeSeeds([FromBody] SeedProposeRequest request, CancellationToken ct)
        {
            var bad = ValidateProject(request?.ProjectPath); if (bad != null) return bad;
            if (string.IsNullOrWhiteSpace(request.Reason))
                return StatusCode(422, new { error = UiText.Say("reason è obbligatorio: perché servono, in parole semplici per l'utente.", "reason is required: why they are needed, in plain words for the user.") });
            var seeds = (request.Seeds ?? new System.Collections.Generic.List<string>()).Select(MdExplorer.Services.CodeGraph.CodeAnalysisService.NormalizeSeed).Where(s => s.Length > 0).Distinct().ToList();
            if (seeds.Count == 0) return StatusCode(422, new { error = UiText.Say("seeds è vuoto: i file da cui partire, coi percorsi logici (@alias/… o del progetto).", "seeds is empty: the files to start from, with logical paths (@alias/… or of the project).") });
            var catalog = MdExplorer.Features.Services.CodeGraph.CodeLanguageCatalog.ForProject(request.ProjectPath);
            var roots = await HttpContext.RequestServices.GetRequiredService<MdExplorer.Services.CodeGraph.ICodeRootService>().ListAsync(request.ProjectPath, ct);
            var problems = new System.Collections.Generic.List<string>();
            foreach (var seed in seeds)
            {
                var lang = catalog.ForFile(seed);
                if (lang == null) { problems.Add(UiText.Say($"{seed}: nessun linguaggio del progetto ha questa estensione", $"{seed}: no language of the project has this extension")); continue; }
                string abs = null;
                if (seed.StartsWith("@", StringComparison.Ordinal))
                {
                    var (alias, rest) = MdExplorer.Features.Services.CodeGraph.CodeRootPaths.Parse(seed);
                    var root = roots.FirstOrDefault(r => r.Alias == alias);
                    if (root == null || root.Status != MdExplorer.Features.Services.CodeGraph.CodeRootStatus.Linked) { problems.Add(UiText.Say($"{seed}: la radice @{alias} non è collegata", $"{seed}: the root @{alias} is not linked")); continue; }
                    if (!root.IsRemote) abs = Path.Combine(root.RootPath, rest.Replace('/', Path.DirectorySeparatorChar));
                }
                else abs = Path.Combine(request.ProjectPath, seed.Replace('/', Path.DirectorySeparatorChar));
                if (abs != null && !System.IO.File.Exists(abs)) problems.Add(UiText.Say($"{seed}: il file non c'è", $"{seed}: the file does not exist"));
            }
            if (problems.Count > 0) return StatusCode(422, new { error = string.Join("; ", problems) });
            var proposal = Pending.AddSeeds(new MdExplorer.Services.CodeGraph.CodeSeedProposal
            {
                ProjectPath = request.ProjectPath, Seeds = seeds, Reason = request.Reason.Trim(),
                ProposedBy = string.IsNullOrWhiteSpace(request.ProposedBy) ? "MarkAgent" : request.ProposedBy, ProposedAt = DateTime.UtcNow.ToString("o"),
            });
            return Ok(new { proposalId = proposal.Id, seeds = proposal.Seeds });
        }

        /// <summary>GET /api/codegraph/seeds/proposals?projectPath — i programmi proposti da MarkAgent che aspettano l'utente (F5).</summary>
        [HttpGet("seeds/proposals")]
        public IActionResult SeedProposals([FromQuery] string projectPath)
        {
            var bad = ValidateProject(projectPath); if (bad != null) return bad;
            return Ok(Pending.Seeds(projectPath));
        }

        /// <summary>POST /api/codegraph/seeds/proposals/done {projectPath, seed} — l'utente ha aperto il seme proposto: esce dalle proposte.</summary>
        [HttpPost("seeds/proposals/done")]
        public IActionResult SeedProposalDone([FromBody] SeedApplyRequest request)
        {
            var bad = ValidateProject(request?.ProjectPath); if (bad != null) return bad;
            return Ok(new { removed = Pending.RemoveSeed(request.ProjectPath, MdExplorer.Services.CodeGraph.CodeAnalysisService.NormalizeSeed(request.Seed)) });
        }

        public class LanguagePackageExportRequest { public string ProjectPath { get; set; } public string Id { get; set; } public string DestinationFolder { get; set; } }

        /// <summary>
        /// POST /api/codegraph/language-packages/export {projectPath, id, destinationFolder} — «Esporta linguaggio…» (10/11/2026):
        /// il pacchetto <c>.mde-languages/&lt;id&gt;/</c> del progetto in <c>mde-language-&lt;id&gt;-v&lt;versione&gt;.zip</c> nella cartella
        /// scelta, come lo legge l'import. 400 = pacchetto rotto o cartella sbagliata; 409 = lo zip c'è già con un contenuto
        /// diverso (stessa versione, pacchetto cambiato): si alza la versione o si sceglie un'altra cartella.
        /// </summary>
        [HttpPost("language-packages/export")]
        public IActionResult ExportLanguagePackage([FromBody] LanguagePackageExportRequest request)
        {
            var bad = ValidateProject(request?.ProjectPath);
            if (bad != null) return bad;
            MdExplorer.Features.Services.CodeGraph.LanguagePackageExport.Result result;
            try { result = MdExplorer.Features.Services.CodeGraph.LanguagePackageExport.Export(request.ProjectPath, request.Id, request.DestinationFolder); }
            catch (MdExplorer.Features.Services.CodeGraph.LanguagePackageExportExistsException ex) { return Conflict(new { error = ex.Message, zipPath = ex.ZipPath }); }
            catch (MdExplorer.Features.Services.CodeGraph.LanguageDefinitionException ex) { return BadRequest(new { error = ex.Message }); }
            catch (Exception ex) when (ex is IOException or ArgumentException or UnauthorizedAccessException)
            {
                return BadRequest(new { error = ex.Message });
            }
            _logger.LogInformation("[CodeGraph] pacchetto di linguaggio '{Id}' v{Version} esportato in {Zip}{Unchanged}",
                result.Id, result.Version, result.ZipPath, result.Unchanged ? " (c'era già, identico)" : "");
            return Ok(new { id = result.Id, displayName = result.DisplayName, version = result.Version, zipPath = result.ZipPath, files = result.Files, unchanged = result.Unchanged });
        }

        /// <summary>
        /// GET /api/codegraph/languages?projectPath=…&amp;folderPath=… — per la finestra «Ambiente di sviluppo» (D16):
        /// i linguaggi rilevati nella cartella (con quanti file e se l'estrattore è pronto) e quelli già scelti.
        /// <c>folderPath</c> è relativo alla radice del progetto oppure assoluto dentro il progetto.
        /// </summary>
        [HttpGet("languages")]
        public async Task<IActionResult> Languages([FromQuery] string projectPath, [FromQuery] string folderPath, CancellationToken ct)
        {
            var bad = ValidateProject(projectPath);
            if (bad != null) return bad;
            var rel = ToRelative(projectPath, folderPath);
            if (rel == null) return BadRequest(new { error = UiText.Say("folderPath è obbligatorio e deve stare dentro il progetto", "folderPath is required and must be inside the project") });
            try
            {
                var result = await _analysis.GetLanguagesAsync(projectPath, rel, ct);
                result.DescriptionParallel = HttpContext.RequestServices.GetRequiredService<MdExplorer.Services.CodeGraph.ICodeDocJobService>().Parallelism();
                return Ok(result);
            }
            catch (DirectoryNotFoundException ex) { return BadRequest(new { error = ex.Message }); }
            catch (InvalidOperationException ex) { return BadRequest(new { error = ex.Message }); }   // .development.yml o preferenza sbagliati: lo si dice
        }

        /// <summary>POST /api/codegraph/languages {projectPath, folderPath, languages[]} — salva la scelta in .development.yml.</summary>
        [HttpPost("languages")]
        public IActionResult SaveLanguages([FromBody] LanguagesRequest request)
        {
            var bad = ValidateProject(request?.ProjectPath);
            if (bad != null) return bad;
            var rel = ToRelative(request.ProjectPath, request.FolderPath);
            if (rel == null) return BadRequest(new { error = UiText.Say("folderPath è obbligatorio e deve stare dentro il progetto", "folderPath is required and must be inside the project") });
            try
            {
                _analysis.SaveLanguages(request.ProjectPath, rel, request.Languages ?? new System.Collections.Generic.List<string>(), request.Describe);
                // D28: gli strumenti code_* arrivano a MarkAgent subito. Il gruppo `code` entra nella lista del progetto
                // e nella registrazione MCP; la sessione MarkAgent (Claude Code) si riavvia da sola alla domanda dopo,
                // riprendendo la conversazione, perché i suoi gruppi non sono più quelli del progetto.
                string mcp = null;
                if (request.Languages?.Count > 0)
                {
                    try
                    {
                        var db = HttpContext.RequestServices.GetRequiredService<MdExplorer.Abstractions.DB.IUserSettingsDB>();
                        var argument = MdExplorer.Service.ProjectsManager.TurnOnCodeMcpGroup(db, request.ProjectPath);
                        if (argument != null) MdExplorer.Service.ProjectsManager.RefreshMcpRegistration(request.ProjectPath, argument);
                        mcp = argument;
                    }
                    catch (InvalidOperationException ex)
                    {
                        // il catalogo dei gruppi non si legge (MdExplorer.Mcp mancante): i linguaggi sono salvati, gli strumenti no — si dice
                        _logger.LogWarning(ex, "[CodeGraph] gruppo MCP 'code' non acceso per {Project}", request.ProjectPath);
                        return Ok(new { folder = rel, languages = request.Languages, mcpError = ex.Message });
                    }
                }
                return Ok(new { folder = rel, languages = request.Languages, mcpGroups = mcp });
            }
            catch (InvalidOperationException ex) { return BadRequest(new { error = ex.Message }); }
        }

        /// <summary>
        /// POST /api/codegraph/analyze {projectPath, folderPath?} — «Analizza il codice»: scanner → estrattori → script →
        /// caricatore. Senza folderPath: tutte le cartelle program con dei linguaggi scelti.
        /// </summary>
        [HttpPost("analyze")]
        public Task<IActionResult> Analyze([FromBody] FolderRequest request, CancellationToken requestAborted, [FromQuery] bool background = false) => LongRunning("analyze", request, background, requestAborted, async ct =>
        {
            // Dentro Guarded: Fuseki che non parte (503), Fuseki che rifiuta (502), git o cartella (400) arrivano alla
            // finestra come messaggio, non come «500 Internal Server Error» (Windows, 11/10/2026).
            var bad = ValidateProject(request?.ProjectPath);
            if (bad != null) return bad;
            if (string.IsNullOrWhiteSpace(request.FolderPath))
            {
                var all = await _analysis.AnalyzeProjectAsync(request.ProjectPath, includeExtractorChanges: true, ct);
                // 14/12/2026: senza i conteggi di tutto il grafo in coda. Nessuno li leggeva, e dal cliente la loro query
                // scadeva DOPO un'analisi riuscita, che così arrivava alla finestra come errore. Chi li vuole: GET status.
                return Ok(new { folders = all });
            }
            var rel = ToRelative(request.ProjectPath, request.FolderPath);
            if (rel == null) return BadRequest(new { error = UiText.Say("folderPath deve stare dentro il progetto", "folderPath must be inside the project") });
            var outcome = await _analysis.AnalyzeFolderAsync(request.ProjectPath, rel, includeExtractorChanges: true, ct);
            return Ok(new { folder = outcome });
        });

        /// <summary>
        /// GET /api/codegraph/outdated?projectPath&amp;folder — gli script AST scritti da un estrattore diverso da quello di oggi
        /// (D25): all'apertura del progetto non si rifanno da soli, la pagina del grafo avvisa e chiede.
        /// </summary>
        [HttpGet("outdated")]
        public async Task<IActionResult> Outdated([FromQuery] string projectPath, [FromQuery] string folder = "", CancellationToken ct = default)
        {
            var bad = ValidateProject(projectPath); if (bad != null) return bad;
            var list = await _analysis.ListOutdatedScriptsAsync(projectPath, (folder ?? string.Empty).Replace('\\', '/').Trim('/'), ct);
            return Ok(new
            {
                count = list.Count,
                changes = list.GroupBy(o => (o.Language, o.Extractor, o.Version, o.CurrentExtractor, o.CurrentVersion))
                              .Select(g => new { g.Key.Language, from = g.Key.Extractor + " " + g.Key.Version, to = g.Key.CurrentExtractor + " " + g.Key.CurrentVersion, files = g.Count() }),
                scripts = list,
            });
        }

        public class DescriptionModelRequest { public string? ProjectPath { get; set; } public string? Model { get; set; } }

        /// <summary>
        /// GET /api/codegraph/description-model?projectPath — la combo di «Descrivi con Mark» (22/10/2026): il motore del
        /// progetto (id per l'elenco dei modelli, nome da mostrare), il modello scelto per descrivere (null = il predefinito
        /// per descrivere del motore, o quello del tab se il motore non ne ha uno), il predefinito e quello del tab.
        /// </summary>
        [HttpGet("description-model")]
        public IActionResult DescriptionModel([FromQuery] string projectPath)
        {
            var bad = ValidateProject(projectPath); if (bad != null) return bad;
            try
            {
                var db = HttpContext.RequestServices.GetRequiredService<MdExplorer.Abstractions.DB.IUserSettingsDB>();
                var (engine, chosen, tabModel) = MdExplorer.Service.ProjectsManager.CodeDescriptionChoice(db, projectPath);
                return Ok(new
                {
                    engine = MdExplorer.Utilities.MarkAgentEngines.IdOf(engine),
                    engineName = MdExplorer.Services.LlmSessions.ReadOnlyEngineSessions.Label(engine, null),
                    model = chosen,
                    defaultModel = MdExplorer.Utilities.MarkAgentEngines.CodeDescriptionDefaultModelOf(engine),
                    tabModel,
                });
            }
            catch (InvalidOperationException ex) { return Conflict(new { error = ex.Message }); }
        }

        /// <summary>POST /api/codegraph/description-model {projectPath, model} — model null o vuoto = come il tab MarkAgent.</summary>
        [HttpPost("description-model")]
        public IActionResult SaveDescriptionModel([FromBody] DescriptionModelRequest request)
        {
            var bad = ValidateProject(request?.ProjectPath); if (bad != null) return bad;
            try
            {
                var db = HttpContext.RequestServices.GetRequiredService<MdExplorer.Abstractions.DB.IUserSettingsDB>();
                MdExplorer.Service.ProjectsManager.SaveCodeDescriptionModel(db, request.ProjectPath, request.Model);
                return Ok(new { model = string.IsNullOrWhiteSpace(request.Model) ? null : request.Model.Trim() });
            }
            catch (InvalidOperationException ex) { return Conflict(new { error = ex.Message }); }
        }

        public class UpgradeRequest { public string ProjectPath { get; set; } public string Folder { get; set; } }

        /// <summary>POST /api/codegraph/outdated/upgrade {projectPath, folder} — «Aggiorna la struttura» dall'avviso della pagina del grafo.</summary>
        [HttpPost("outdated/upgrade")]
        public Task<IActionResult> UpgradeOutdated([FromBody] UpgradeRequest request, CancellationToken requestAborted, [FromQuery] bool background = false) => LongRunning("outdated/upgrade", request, background, requestAborted, async ct =>
        {
            var bad = ValidateProject(request?.ProjectPath); if (bad != null) return bad;
            var outdated = await _analysis.ListOutdatedScriptsAsync(request.ProjectPath, (request.Folder ?? string.Empty).Replace('\\', '/').Trim('/'), ct);
            var outcomes = new System.Collections.Generic.List<MdExplorer.Services.CodeGraph.CodeFolderAnalysisOutcome>();
            foreach (var folder in outdated.Select(o => o.Folder).Distinct(StringComparer.Ordinal))
                outcomes.Add(await _analysis.AnalyzeFolderAsync(request.ProjectPath, folder, includeExtractorChanges: true, ct));
            var error = outcomes.FirstOrDefault(o => o.Error != null)?.Error;
            if (error != null) return StatusCode(500, new { error });
            return Ok(new { folders = outcomes, reparsed = outcomes.Sum(o => o.Reparsed) });
        });

        /// <summary>
        /// POST /api/codegraph/refresh {projectPath} — l'aggiornamento mirato che parte a fine turno di MarkAgent (radici
        /// esterne F4): cartelle program e radici collegate, solo i file cambiati, solo gli script toccati in Fuseki.
        /// </summary>
        [HttpPost("refresh")]
        public Task<IActionResult> Refresh([FromBody] GenerateRequest request, CancellationToken ct) => Guarded(async () =>
        {
            var bad = ValidateProject(request?.ProjectPath); if (bad != null) return bad;
            var outcomes = await _analysis.RefreshAfterTurnAsync(request.ProjectPath, ct);
            return Ok(outcomes.Select(o => new { o.Folder, o.Mode, o.Reparsed, o.ScriptsRemoved, o.Error, o.Warnings, loaded = o.Load?.Loaded ?? 0 }));
        });

        // ------------------------------------------------------------------ lettura per i tool (F5, D15)

        /// <summary>
        /// Dove sta un file su QUESTA macchina (radici di codice esterne F3): <c>path</c> è il percorso logico, uguale per
        /// tutti; <c>absolutePath</c> è quello da aprire qui; se la radice non è collegata, <c>pathUnavailable</c> dice
        /// perché e come rimediare. Così un agente va dal grafo alle righe giuste del file senza indovinare.
        /// </summary>
        private sealed class Locator
        {
            private readonly CodeRootResolver _resolver;
            private readonly System.Collections.Generic.Dictionary<string, (string Abs, string Why)> _cache = new(StringComparer.Ordinal);
            public Locator(CodeRootResolver resolver) { _resolver = resolver; }
            public (string Abs, string Why) Of(string path)
            {
                if (string.IsNullOrEmpty(path)) return (null, null);
                if (_cache.TryGetValue(path, out var hit)) return hit;
                (string, string) r;
                try { r = (_resolver.Resolve(path), null); }
                catch (Exception ex) when (ex is InvalidOperationException or FormatException) { r = (null, ex.Message); }
                _cache[path] = r;
                return r;
            }
        }

        private async Task<Locator> LocatorAsync(string projectPath, CancellationToken ct)
            => new Locator(await HttpContext.RequestServices.GetRequiredService<MdExplorer.Services.CodeGraph.ICodeRootService>().CreateResolverAsync(projectPath, ct));

        private static object View(CodeSymbolView s, Locator at)
        {
            if (s == null) return null;
            var (abs, why) = at.Of(s.Path);
            return new
            {
                id = s.Id, kind = s.Kind, name = s.Name, qualifiedName = s.QualifiedName, path = s.Path, absolutePath = abs, pathUnavailable = why,
                lineStart = s.LineStart, lineEnd = s.LineEnd,
                signature = s.Signature, returnType = s.ReturnType, visibility = s.Visibility, isStatic = s.IsStatic, isAsync = s.IsAsync, parentId = s.ParentId,
                language = s.Language, summary = s.Summary, returnsDescription = s.ReturnsDescription, remarks = s.Remarks, writtenBy = s.WrittenBy,
                descriptionStale = s.DescriptionStale,
                // la condizione di un controllo di una pagina (D42 passo 2); null = sempre
                guard = s.Guard,
                // i commenti che il sorgente porta per il simbolo, com'è scritto (18/11/2026); null se non ne ha
                comment = s.Comment,
                parameters = s.Parameters.Count == 0 ? null : s.Parameters.Select(p => new { p.Position, p.Name, p.Type, p.Direction, p.DefaultValue, p.IsNullable, p.Description }),
            };
        }

        private static object View(CodeEdgeView e, Locator at)
        {
            var (abs, why) = at.Of(e.Path);
            return new { e.Relation, e.Confidence, e.Guard, e.Path, absolutePath = abs, pathUnavailable = why, e.Line, e.Depth, symbol = View(e.Other, at) };
        }

        /// <summary>Una cartella scritta in qualunque modo (barre rovesciate, con o senza la barra in fondo) come prefisso dei percorsi del grafo; null = nessun filtro.</summary>
        private static string FolderPrefix(string folder)
        {
            var f = (folder ?? string.Empty).Replace('\\', '/').Trim().Trim('/');
            return f.Length == 0 ? null : f + "/";
        }

        /// <summary>GET /api/codegraph/symbols/resolve?projectPath&amp;q[&amp;folder][&amp;kind] — id, nome qualificato o nome: i candidati con firma, parametri e descrizioni.</summary>
        [HttpGet("symbols/resolve")]
        public Task<IActionResult> Resolve([FromQuery] string projectPath, [FromQuery] string q, [FromQuery] int limit = 10, [FromQuery] string folder = null, [FromQuery] string kind = null, CancellationToken ct = default) => Guarded(async () =>
        {
            var bad = ValidateProject(projectPath); if (bad != null) return bad;
            if (string.IsNullOrWhiteSpace(q)) return BadRequest(new { error = UiText.Say("q è obbligatorio", "q is required") });
            var at = await LocatorAsync(projectPath, ct);
            return Ok((await _store.ResolveAsync(projectPath, q.Trim(), FolderPrefix(folder), kind, limit, ct)).Select(x => View(x, at)));
        });

        /// <summary>GET /api/codegraph/symbols/{id}?projectPath — la firma per esteso con le descrizioni.</summary>
        [HttpGet("symbols/{id}")]
        public Task<IActionResult> Describe([FromQuery] string projectPath, string id, CancellationToken ct = default) => Guarded(async () =>
        {
            var bad = ValidateProject(projectPath); if (bad != null) return bad;
            var s = await _store.DescribeAsync(projectPath, id, ct);
            return s == null ? NotFound(new { error = UiText.Say($"simbolo '{id}' non trovato", $"symbol '{id}' not found") }) : Ok(View(s, await LocatorAsync(projectPath, ct)));
        });

        /// <summary>
        /// GET /api/codegraph/outline?projectPath&amp;path — a che cosa serve il file (<c>summary</c>, la sua code:FileDescription,
        /// null se non è ancora descritto) e i suoi simboli in ordine di riga.
        /// </summary>
        [HttpGet("outline")]
        public Task<IActionResult> Outline([FromQuery] string projectPath, [FromQuery] string path, CancellationToken ct = default) => Guarded(async () =>
        {
            var bad = ValidateProject(projectPath); if (bad != null) return bad;
            if (string.IsNullOrWhiteSpace(path)) return BadRequest(new { error = UiText.Say("path è obbligatorio (relativo al progetto, con /)", "path is required (relative to the project, with /)") });
            var logical = path.Replace('\\', '/').TrimStart('/');
            var at = await LocatorAsync(projectPath, ct);
            var symbols = await _store.OutlineAsync(projectPath, logical, ct);
            return Ok(new { path = logical, summary = await _store.FileSummaryAsync(projectPath, logical, ct), symbols = symbols.Select(x => View(x, at)) });
        });

        /// <summary>GET /api/codegraph/neighbors?projectPath&amp;id&amp;relation&amp;direction=out|in&amp;depth=1&amp;limit=50</summary>
        [HttpGet("neighbors")]
        public Task<IActionResult> Neighbors([FromQuery] string projectPath, [FromQuery] string id, [FromQuery] string relation = null,
            [FromQuery] string direction = "out", [FromQuery] int depth = 1, [FromQuery] int limit = 50, CancellationToken ct = default) => Guarded(async () =>
        {
            var bad = ValidateProject(projectPath); if (bad != null) return bad;
            if (string.IsNullOrWhiteSpace(id)) return BadRequest(new { error = UiText.Say("id è obbligatorio", "id is required") });
            if (relation != null && !CodeScriptParser.Relations.Contains(relation)) return BadRequest(new { error = UiText.Say($"relation '{relation}' non ammessa: {string.Join(", ", CodeScriptParser.Relations)}", $"relation '{relation}' not allowed: {string.Join(", ", CodeScriptParser.Relations)}") });
            var at = await LocatorAsync(projectPath, ct);
            return Ok((await _store.NeighborsAsync(projectPath, id, relation, direction, depth, limit, ct)).Select(x => View(x, at)));
        });

        /// <summary>GET /api/codegraph/impact?projectPath&amp;id&amp;depth=3 — che cosa dipende dal simbolo, anche indirettamente.</summary>
        [HttpGet("impact")]
        public Task<IActionResult> Impact([FromQuery] string projectPath, [FromQuery] string id, [FromQuery] int depth = 3, [FromQuery] int limit = 200, CancellationToken ct = default) => Guarded(async () =>
        {
            var bad = ValidateProject(projectPath); if (bad != null) return bad;
            if (string.IsNullOrWhiteSpace(id)) return BadRequest(new { error = UiText.Say("id è obbligatorio", "id is required") });
            var at = await LocatorAsync(projectPath, ct);
            return Ok((await _store.ImpactAsync(projectPath, id, depth, limit, ct)).Select(x => View(x, at)));
        });

        /// <summary>GET /api/codegraph/path?projectPath&amp;from&amp;to — il cammino più corto fra due simboli.</summary>
        [HttpGet("path")]
        public Task<IActionResult> PathBetween([FromQuery] string projectPath, [FromQuery] string from, [FromQuery] string to, CancellationToken ct = default) => Guarded(async () =>
        {
            var bad = ValidateProject(projectPath); if (bad != null) return bad;
            if (string.IsNullOrWhiteSpace(from) || string.IsNullOrWhiteSpace(to)) return BadRequest(new { error = UiText.Say("from e to sono obbligatori (id di simbolo)", "from and to are required (symbol ids)") });
            var at = await LocatorAsync(projectPath, ct);
            return Ok((await _store.ShortestPathAsync(projectPath, from, to, ct)).Select(x => View(x, at)));
        });

        /// <summary>GET /api/codegraph/overview?projectPath — di che cosa è fatto il codice.</summary>
        /// <summary>
        /// GET /api/codegraph/inventory?projectPath — che cosa c'è nel grafo del codice di questo progetto (punto 4b del
        /// 14/10): per ogni cartella <c>program</c> i linguaggi, se è collegata, file e simboli scansionati e quanti sono
        /// descritti (contati in Fuseki, veri anche dopo un riavvio), l'ultima scansione; poi le descrizioni in corso.
        /// </summary>
        [HttpGet("inventory")]
        public Task<IActionResult> Inventory([FromQuery] string projectPath, [FromQuery] string warnings = null, CancellationToken ct = default) => Guarded(async () =>
        {
            var bad = ValidateProject(projectPath); if (bad != null) return bad;
            var programs = new List<object>();
            var docJobs = HttpContext.RequestServices.GetRequiredService<MdExplorer.Services.CodeGraph.ICodeDocJobService>();
            var runs = await _store.GetDescriptionRunsAsync(projectPath, ct);
            // 20/11/2026: le tracce e i programmi una volta sola (prima le tracce due volte, i programmi tre, e ogni elenco
            // dei programmi interroga git per ogni radice)
            var interrupted = docJobs.InterruptedOf(projectPath, runs).Select(r => r.ProgramFolder).ToHashSet();
            var programList = await _analysis.ListProgramsAsync(projectPath, ct);
            var (bridges, bridgeWarnings) = await _analysis.BridgesAsync(projectPath, ct, programList);
            // gli script scritti da una versione precedente dell'estrattore, per cartella (16/11/2026: MarkAgent doveva
            // scrivere una SPARQL per sapere se il grafo era stato ricalcolato dopo un aggiornamento di MdExplorer)
            var outdatedByFolder = (await _analysis.ListOutdatedScriptsAsync(projectPath, string.Empty, ct, programList)).GroupBy(o => o.Folder, StringComparer.Ordinal)
                .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.Ordinal);
            foreach (var p in programList)
            {
                outdatedByFolder.TryGetValue(p.Folder, out var old);
                var counts = await _store.ProgramCountsAsync(projectPath, p.Folder, ct);
                var scan = await _store.GetScanStateAsync(projectPath, p.Folder, ct);
                var lastRun = runs.FirstOrDefault(r => r.ProgramFolder == p.Folder);
                var warned = CodeAnalysisWarnings.Read(projectPath, p.Folder);
                programs.Add(new
                {
                    folder = p.Folder, languages = p.Languages, linked = p.Linked, reason = p.Reason,
                    files = counts.Files, describedFiles = counts.DescribedFiles, symbols = counts.Symbols, describedSymbols = counts.DescribedSymbols,
                    lastScan = scan == null ? null : new { at = scan.ScannedAt, mode = scan.Mode, commit = scan.AnalyzedCommit, bridges = scan.Bridges, sourceControl = scan.SourceControl },
                    // 0 = tutti gli script sono dell'estrattore di oggi; altrimenti il grafo di quei file è quello di prima
                    // dell'aggiornamento, e la cartella va rianalizzata («Aggiorna» nel pannello dei lavori, o «Analizza il codice»)
                    outdatedScripts = new
                    {
                        files = old?.Count ?? 0,
                        changes = (old ?? new List<MdExplorer.Services.CodeGraph.CodeOutdatedScript>())
                            .GroupBy(o => (o.Language, o.Extractor, o.Version, o.CurrentExtractor, o.CurrentVersion))
                            .Select(g => new { language = g.Key.Language, from = g.Key.Extractor + " " + g.Key.Version, to = g.Key.CurrentExtractor + " " + g.Key.CurrentVersion, files = g.Count() }),
                    },
                    // gli avvisi dell'ultima estrazione che ha riletto dei file; null = nessuna ancora registrata (non «nessun avviso»)
                    // 14/11/2026: di default la SINTESI — per tipo, quanti e un esempio — e non l'elenco (dal cliente erano 70 KB
                    // prima di quello che serviva); gli avvisi di un tipo, interi, con warnings=<tipo> (all = tutti)
                    lastExtraction = warned == null ? null : new
                    {
                        at = warned.At, reparsed = warned.Reparsed, files = warned.Files, warningCount = warned.Warnings.Count,
                        warningsByKind = CodeAnalysisWarnings.Summary(warned),
                        warnings = string.IsNullOrWhiteSpace(warnings) ? null : CodeAnalysisWarnings.OfKind(warned, warnings.Trim()),
                        kindsNote = warned.Warnings.Count > 0 && warned.Kinds == null
                            ? UiText.Say("avvisi di un'analisi fatta prima che avessero un tipo: rifai l'analisi della cartella per averli per tipo; intanto warnings=all li dà tutti",
                                "warnings of an analysis made before they had a kind: analyse the folder again to get them by kind; meanwhile warnings=all gives them all")
                            : null,
                    },
                    // i programmi da cui questo dipende secondo il build; «linked» = il ponte è attivo nel grafo dall'ultima analisi
                    uses = bridges.Where(b => b.From == p.Folder).Select(b => new
                    {
                        program = b.To, language = b.Language, evidence = b.Evidence,
                        linked = (scan?.Bridges ?? string.Empty).Split(';').Contains(b.To + "@" + b.Language),
                    }),
                    lastDescription = lastRun == null ? null : new
                    {
                        status = interrupted.Contains(lastRun.ProgramFolder) ? "interrupted" : lastRun.Status, lastRun.Engine, lastRun.StartedAt, lastRun.UpdatedAt,
                        lastRun.FileIndex, lastRun.FileTotal, lastRun.CurrentFile, lastRun.FilesDescribed, lastRun.Error,
                    },
                });
            }
            var jobs = HttpContext.RequestServices.GetRequiredService<MdExplorer.Services.CodeGraph.ICodeDocJobService>().Running(projectPath);
            return Ok(new
            {
                graph = CodeGraphIris.DataGraph(CodeGraphIris.ProjectHash(projectPath)),
                programs,
                bridgeWarnings,
                descriptionsRunning = jobs.Select(j => new
                {
                    folder = j.Folder, engine = j.Engine, startedAt = j.StartedAt, fileIndex = j.FileIndex, fileTotal = j.FileTotal,
                    currentFile = j.CurrentFile, filesDescribed = j.FilesDescribed, symbolsDescribed = j.SymbolsDescribed, filesFailed = j.FilesFailed,
                }),
            });
        });

        /// <summary>
        /// GET /api/codegraph/map?projectPath&amp;folder — la mappa per livelli (vista guidata, passo 2 del 14/10): senza
        /// folder i programmi del progetto, con folder le sue sottocartelle; frecce sommate per relazione e certezza.
        /// </summary>
        /// <remarks>
        /// Con <c>links=none</c> solo le parti e i loro numeri, senza frecce (02/12/2026): la pagina della mappa apre così e chiede
        /// le frecce di una parte alla volta (<see cref="MapLinks"/>). Senza il parametro la risposta è quella di sempre.
        /// </remarks>
        [HttpGet("map")]
        public Task<IActionResult> Map([FromQuery] string projectPath, [FromQuery] string folder = "", [FromQuery] string links = null, CancellationToken ct = default) => Guarded(async () =>
        {
            var bad = ValidateProject(projectPath); if (bad != null) return bad;
            var programs = (await _analysis.ListProgramsAsync(projectPath, ct)).Select(p => p.Folder).ToList();
            return Ok(string.Equals(links, "none", StringComparison.OrdinalIgnoreCase)
                ? await _store.MapPartsAsync(projectPath, folder, programs, ct)
                : await _store.MapAsync(projectPath, folder, programs, ct));
        });

        /// <summary>
        /// GET /api/codegraph/map-links?projectPath&amp;folder&amp;part — le frecce di una parte della mappa (l'id del suo gruppo nel
        /// livello di <c>folder</c>) verso le altre parti e dalle altre: le chiede la pagina quando si sceglie una parte. Parte dai
        /// file della parte, a blocchi: il tempo dipende dalla parte, non dal grafo. Con <c>block</c> (da zero) solo le frecce di
        /// quel blocco di file, e <c>blocks</c> dice quanti sono: la pagina li chiede uno dopo l'altro e somma.
        /// </summary>
        [HttpGet("map-links")]
        public Task<IActionResult> MapLinks([FromQuery] string projectPath, [FromQuery] string part, [FromQuery] string folder = "", [FromQuery] int? block = null, CancellationToken ct = default) => Guarded(async () =>
        {
            var bad = ValidateProject(projectPath); if (bad != null) return bad;
            if (string.IsNullOrWhiteSpace(part))
                return BadRequest(new { error = UiText.Say("part è obbligatorio: l'id di una parte della mappa", "part is required: the id of a part of the map") });
            var programs = (await _analysis.ListProgramsAsync(projectPath, ct)).Select(p => p.Folder).ToList();
            try
            {
                if (block is int one)
                {
                    var answer = await _store.MapPartLinksBlockAsync(projectPath, folder, part, one, programs, ct);
                    return Ok(new { part, block = one, blocks = answer.Blocks, links = answer.Links });
                }
                return Ok(new { part, links = await _store.MapPartLinksAsync(projectPath, folder, part, programs, ct) });
            }
            catch (ArgumentException ex) { return BadRequest(new { error = ex.Message }); }
        });

        /// <summary>
        /// GET /api/codegraph/schema?projectPath — il modello del grafo spiegato a Mark (D43, <c>code_schema</c>): che cosa
        /// vogliono dire tipi, relazioni e certezze, con i numeri del progetto; i fatti che le regole possono leggere, dai
        /// più frequenti; le regole attive con quanto collegano; il catalogo delle domande pronte (<c>code_query</c>).
        /// </summary>
        /// <summary>
        /// Una parte calcolata al momento; se non sta nel tempo (TimeoutException: grafo grande e nessuna cartella), null e il
        /// motivo con i programmi da indicare come folder. Le altre parti restano, esatte (pacchetto 4, 20/11/2026: numeri
        /// sempre al momento, mai da una copia, mai stimati).
        /// </summary>
        private async Task<(T Value, string Note)> PartAsync<T>(string projectPath, string folder, Func<Task<T>> part, CancellationToken ct) where T : class
        {
            try { return (await part(), null); }
            catch (TimeoutException ex)
            {
                string programs;
                try { programs = string.Join(", ", (await _analysis.ListProgramsAsync(projectPath, ct)).Select(p => p.Folder).Take(20)); }
                catch (Exception) { programs = null; }
                return (null, UiText.Say(
                    $"non calcolato: {(string.IsNullOrEmpty(folder) ? "su tutto il progetto" : $"sotto «{folder}»")} non sta nel tempo ({ex.Message}). Richiedi con folder = un programma o una cartella più piccola{(string.IsNullOrEmpty(programs) ? "" : $" (programmi: {programs})")}.",
                    $"not computed: {(string.IsNullOrEmpty(folder) ? "over the whole project" : $"under «{folder}»")} it does not fit in time ({ex.Message}). Ask again with folder = a program or a smaller folder{(string.IsNullOrEmpty(programs) ? "" : $" (programs: {programs})")}."));
            }
        }

        /// <summary>La cartella di ontology, schema e overview: i file SOTTO di lei (con la barra: «src/a» non prende «src/ab»).</summary>
        private static string Folder(string folder) => string.IsNullOrWhiteSpace(folder) ? null : folder.Replace('\\', '/').Trim().TrimEnd('/') + "/";

        /// <summary>
        /// GET /api/codegraph/ontology?projectPath[&amp;folder] — com'è fatto il grafo (MCP <c>code_ontology</c>). Subito, senza
        /// database: il TBox, i TBox dei pacchetti di linguaggio, il significato di tipi, relazioni e certezze, il catalogo delle
        /// domande pronte. Poi, contato al momento, che cosa ha scritto ogni parser (in tutto il progetto, o sotto folder): se non
        /// sta nel tempo, parsers null e parsersNote dice di indicare una cartella (pacchetto 4, 20/11/2026: prima un conteggio su
        /// tutto il grafo veniva PRIMA del TBox e, se scadeva, il TBox non arrivava).
        /// </summary>
        [HttpGet("ontology")]
        public Task<IActionResult> Ontology([FromQuery] string projectPath, [FromQuery] string folder = null, CancellationToken ct = default) => Guarded(async () =>
        {
            var bad = ValidateProject(projectPath); if (bad != null) return bad;
            folder = Folder(folder);
            var (parsers, parsersNote) = await PartAsync(projectPath, folder, () => _store.ParserProfilesAsync(projectPath, folder, ct), ct);
            return Ok(new
            {
                tbox = CodeTBox.Turtle(),
                // i linguaggi aggiunti con un pacchetto: che cosa scrive ciascuno, dalle sue regole di adesso (lo stesso testo di tbox.ttl)
                languagePackages = CodeLanguageCatalog.ForProject(projectPath).All.Where(l => l.Definition != null)
                    .Select(l => new { id = l.Id, name = l.Definition.DisplayName, version = l.Definition.Version, tbox = LanguageTBox.Turtle(l.Definition) }),
                // il significato in parole (prima solo in code_schema, insieme ai numeri)
                symbolKinds = CodeGraphSchema.SymbolKinds.Select(k => new { kind = k.Key, meaning = k.Value }),
                relations = CodeGraphSchema.Relations.Select(r => new { relation = r.Key, meaning = r.Value }),
                confidences = CodeGraphSchema.Confidences.Select(c => new { confidence = c.Key, meaning = c.Value }),
                queries = CodeQueryCatalog.All.Select(q => new { q.Name, q.Question, parameters = q.Parameters }),
                folder,
                parsers = parsers?.Select(p => new { p.Language, p.Extractor, p.ExtractorVersion, p.Files, symbolKinds = p.SymbolKinds.OrderByDescending(x => x.Value).ToDictionary(x => x.Key, x => x.Value), relations = p.Relations.OrderByDescending(x => x.Value).ToDictionary(x => x.Key, x => x.Value) }),
                parsersNote,
            });
        });

        /// <summary>
        /// GET /api/codegraph/schema?projectPath[&amp;folder] — il contenuto del grafo spiegato a Mark (D43, <c>code_schema</c>): che
        /// cosa vogliono dire tipi, relazioni e certezze, con i numeri; i fatti che le regole possono leggere, dai più frequenti; le
        /// regole attive; il catalogo delle domande pronte. Numeri contati al momento, di tutto il progetto o sotto folder; una
        /// parte che non sta nel tempo è null con la sua nota (countsNote, ruleFactsNote), le altre restano.
        /// </summary>
        [HttpGet("schema")]
        public Task<IActionResult> Schema([FromQuery] string projectPath, [FromQuery] string folder = null, CancellationToken ct = default) => Guarded(async () =>
        {
            var bad = ValidateProject(projectPath); if (bad != null) return bad;
            folder = Folder(folder);
            var (o, countsNote) = await PartAsync(projectPath, folder, () => _store.CountsAsync(projectPath, folder, ct), ct);
            var (facts, ruleFactsNote) = await PartAsync(projectPath, folder, () => _store.RuleFactsAsync(projectPath, 25, folder, ct), ct);
            var rules = HttpContext.RequestServices.GetRequiredService<CodeRuleService>();
            return Ok(new
            {
                folder,
                symbolKinds = CodeGraphSchema.SymbolKinds.Select(k => new { kind = k.Key, meaning = k.Value, count = o == null ? (int?)null : o.SymbolsByKind.TryGetValue(k.Key, out var n) ? n : 0 }),
                relations = CodeGraphSchema.Relations.Select(r => new { relation = r.Key, meaning = r.Value, count = o == null ? (int?)null : o.EdgesByRelation.TryGetValue(r.Key, out var n) ? n : 0 }),
                confidences = CodeGraphSchema.Confidences.Select(c => new { confidence = c.Key, meaning = c.Value }),
                described = o == null ? null : new { symbols = o.DescribedSymbols, of = o.Symbols, files = o.DescribedFiles, ofFiles = o.Files },
                countsNote,
                ruleFacts = facts == null ? null : new
                {
                    meaning = CodeGraphSchema.RuleFacts,
                    typeArguments = facts.TypeCallees.Select(x => new { callee = x.Callee, points = x.Count }),
                    stringArguments = facts.StringCallees.Select(x => new { callee = x.Callee, points = x.Count }),
                    annotations = facts.Annotations.Select(x => new { name = x.Name, resolved = x.TypeName, symbols = x.Count }),
                    chains = facts.Chains, resolvedReturnTypes = facts.ResolvedReturnTypes,
                },
                ruleFactsNote,
                rules = rules.List(projectPath).Select(r =>
                {
                    var script = CodeRuleService.ReadScript(projectPath, r.Id);
                    return new { r.Id, kind = r.Kind.ToString().ToLowerInvariant(), r.Description, r.Describe, edges = script?.Edges.Count ?? 0, linkDescriptions = script?.LinkDocs.Count ?? 0 };
                }),
                queries = CodeQueryCatalog.All.Select(q => new { q.Name, q.Question, parameters = q.Parameters }),
            });
        });

        public class QueryRequest { public string? ProjectPath { get; set; } public string? Name { get; set; } public Dictionary<string, string>? Parameters { get; set; } }

        /// <summary>
        /// POST /api/codegraph/query {projectPath, name, parameters} — una domanda pronta del catalogo (D43, <c>code_query</c>):
        /// parametri controllati, SPARQL e file letti da MdExplorer. Un nome o un parametro sbagliato è un 400 col rimedio.
        /// </summary>
        [HttpPost("query")]
        public Task<IActionResult> Query([FromBody] QueryRequest request, CancellationToken ct = default) => Guarded(async () =>
        {
            var bad = ValidateProject(request?.ProjectPath); if (bad != null) return bad;
            var queries = HttpContext.RequestServices.GetRequiredService<MdExplorer.Services.CodeGraph.CodeQueryService>();
            try { return Ok(await queries.RunAsync(request.ProjectPath, request.Name, request.Parameters, ct)); }
            catch (MdExplorer.Services.CodeGraph.CodeQueryException ex) { return BadRequest(new { error = ex.Message }); }
        });

        /// <summary>
        /// 14/12/2026, dal cliente: MarkAgent ha cercato chi chiama «scaninit», il sorgente (un linguaggio che non distingue le
        /// maiuscole) dice SCANINIT, la query non ha dato righe e la conclusione è stata «il grafo non lo sa». In SPARQL il
        /// nome si confronta esatto: se un testo fra virgolette della query non è il nome di nessun simbolo ma lo è a meno delle
        /// maiuscole, la risposta vuota lo dice.
        /// </summary>
        private async Task<string> OtherSpellingHintAsync(string projectPath, string query, CancellationToken ct)
        {
            var words = System.Text.RegularExpressions.Regex.Matches(query ?? string.Empty, "\"([A-Za-z_][A-Za-z0-9_.$]{1,80})\"")
                .Select(m => m.Groups[1].Value).Distinct(StringComparer.Ordinal)
                .Where(w => !CodeScriptParser.Relations.Contains(w)).Take(5).ToList();
            var found = new List<string>();
            foreach (var word in words)
            {
                var (symbols, ignoringCase) = await _store.SymbolsNamedAsync(projectPath, word, ct);
                if (!ignoringCase) continue;
                found.Add($"«{word}» → {string.Join(", ", symbols.Select(x => x.Name).Distinct(StringComparer.Ordinal).Take(5).Select(n => "«" + n + "»"))}");
            }
            if (found.Count == 0) return null;
            return UiText.Say(
                $"nessuna riga, ma nel grafo il nome è scritto con altre maiuscole: {string.Join("; ", found)}. In SPARQL i nomi si confrontano esatti: riscrivere la query con quel nome, o usare code_query used-by (chi usa un simbolo, a meno delle maiuscole).",
                $"no rows, but the graph has the name with another spelling: {string.Join("; ", found)}. SPARQL compares names exactly: write the query again with that spelling, or use code_query used-by (who uses a symbol, ignoring case).");
        }

        public class SparqlRequest { public string? ProjectPath { get; set; } public string? Query { get; set; } public int Limit { get; set; } }

        /// <summary>
        /// POST /api/codegraph/sparql {projectPath, query, limit} — una SELECT o un ASK scritto da MarkAgent (<c>code_sparql</c>,
        /// 12/11/2026), quando nessuno strumento <c>code_*</c> risponde: sola lettura, solo il grafo dati del progetto, tempo e righe
        /// con un tetto (<see cref="CodeSparql"/>). Una query rifiutata è un 400 col motivo.
        /// </summary>
        [HttpPost("sparql")]
        public Task<IActionResult> Sparql([FromBody] SparqlRequest request, CancellationToken ct = default) => Guarded(async () =>
        {
            var bad = ValidateProject(request?.ProjectPath); if (bad != null) return bad;
            try
            {
                var r = await _store.SparqlAsync(request.ProjectPath, request.Query, request.Limit, ct);
                _logger.LogInformation("[CodeGraph] SPARQL di MarkAgent su '{Project}': {Rows} righe{Truncated}", request.ProjectPath, r.Boolean.HasValue ? (r.Boolean.Value ? "ASK sì" : "ASK no") : r.RowCount.ToString(), r.Truncated ? $" (date {r.Rows.Count})" : "");
                if (r.Boolean.HasValue) return Ok(new { boolean = r.Boolean.Value });
                // nessuna riga: prima di concludere «non c'è», si guarda se un nome della query esiste scritto con altre maiuscole
                var hint = r.RowCount == 0 ? await OtherSpellingHintAsync(request.ProjectPath, request.Query, ct) : null;
                return Ok(hint == null
                    ? new { columns = r.Columns, rows = r.Rows, rowCount = r.RowCount, truncated = r.Truncated } as object
                    : new { columns = r.Columns, rows = r.Rows, rowCount = r.RowCount, truncated = r.Truncated, hint });
            }
            catch (CodeSparqlException ex) { return BadRequest(new { error = ex.Message }); }
        });

        /// <summary>
        /// GET /api/codegraph/overview?projectPath[&amp;folder] — la forma del codice (MCP <c>code_overview</c>): quanti file,
        /// simboli, archi, per linguaggio, tipo e relazione; i più collegati; i più grandi. Di tutto il progetto o sotto folder,
        /// contato al momento; una parte che non sta nel tempo è null con la sua nota (pacchetto 4, 20/11/2026).
        /// </summary>
        [HttpGet("overview")]
        public Task<IActionResult> Overview([FromQuery] string projectPath, [FromQuery] string folder = null, CancellationToken ct = default) => Guarded(async () =>
        {
            var bad = ValidateProject(projectPath); if (bad != null) return bad;
            folder = Folder(folder);
            var (o, countsNote) = await PartAsync(projectPath, folder, () => _store.CountsAsync(projectPath, folder, ct), ct);
            var (largest, largestFilesNote) = await PartAsync(projectPath, folder, () => _store.LargestFilesAsync(projectPath, folder, ct), ct);
            var (connected, mostConnectedNote) = await PartAsync(projectPath, folder, () => _store.MostConnectedAsync(projectPath, folder, ct), ct);
            var at = await LocatorAsync(projectPath, ct);
            return Ok(new
            {
                folder,
                Files = o?.Files, Symbols = o?.Symbols, ExternalSymbols = o?.ExternalSymbols, Edges = o?.Edges, DescribedSymbols = o?.DescribedSymbols, DescribedFiles = o?.DescribedFiles,
                SymbolsByLanguage = o?.SymbolsByLanguage, SymbolsByKind = o?.SymbolsByKind, EdgesByRelation = o?.EdgesByRelation,
                countsNote,
                mostConnected = connected?.Select(m => new { degree = m.Degree, symbol = View(m.Symbol, at) }),
                mostConnectedNote,
                largestFiles = largest?.Select(f => new { path = f.Path, symbols = f.Symbols, summary = f.Summary }),
                largestFilesNote,
            });
        });

        // ------------------------------------------------------------------ la pagina del visualizzatore (F6, D17)

        /// <summary>
        /// GET /api/codegraph/graph?projectPath&amp;folder&amp;expand=a.cs,b.cs&amp;open=id1,id2&amp;symbol — i nodi e gli archi per la
        /// pagina: <c>expand</c> i file aperti (i loro punti d'ingresso), <c>open</c> i simboli di cui seguire le chiamate (D24),
        /// <c>hide</c> i simboli tolti dal disegno col tasto destro (D26).
        /// </summary>
        [HttpGet("graph")]
        public Task<IActionResult> Graph([FromQuery] string projectPath, [FromQuery] string folder = "", [FromQuery] string expand = null, [FromQuery] string open = null, [FromQuery] string hide = null, [FromQuery] string symbol = null, [FromQuery] string from = null, CancellationToken ct = default) => Guarded(async () =>
        {
            var bad = ValidateProject(projectPath); if (bad != null) return bad;
            var expanded = (expand ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            var opened = (open ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            var hidden = (hide ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            CodeGraphViewModel model;
            try { model = await _store.BuildViewAsync(projectPath, (folder ?? string.Empty).Replace('\\', '/').Trim('/'), expanded, opened, hidden, string.IsNullOrWhiteSpace(symbol) ? null : symbol, from, ct); }
            catch (ArgumentException ex) { return BadRequest(new { error = ex.Message }); }
            return Ok(new
            {
                folder = model.Folder, folders = model.Folders,
                // oltre il limite la vista lo dice e offre la ricerca di un file per nome (14/12/2026)
                from = model.FromFile, truncated = model.Truncated, total = model.TotalFiles, limit = CodeGraphStore.MaxViewFiles,
                nodes = model.Nodes.Select(n => new { n.Id, n.Kind, n.Name, n.QualifiedName, n.Path, n.Folder, n.Line, n.Signature, n.Summary, n.ParentId, n.Hidden, n.Expanded, n.External, n.Uncalled, n.Externals, n.HiddenCalls, n.Depth }),
                links = model.Links.Select(l => new { l.Source, l.Target, l.Relation, l.Confidence, l.Count }),
            });
        });

        /// <summary>
        /// GET /api/codegraph/files/search?projectPath&amp;q — i file del grafo il cui nome contiene <c>q</c>, in tutto il
        /// progetto: da uno di questi la vista costruisce il grafo (<c>graph?from=</c>) quando l'ambito ha troppi file.
        /// </summary>
        [HttpGet("files/search")]
        public Task<IActionResult> SearchFiles([FromQuery] string projectPath, [FromQuery] string q, CancellationToken ct = default) => Guarded(async () =>
        {
            var bad = ValidateProject(projectPath); if (bad != null) return bad;
            try
            {
                var files = await _store.SearchFilesAsync(projectPath, q, 20, ct);
                return Ok(new { files = files.Select(f => new { path = f.Path, name = f.Path.Substring(f.Path.LastIndexOf('/') + 1), symbols = f.Symbols }) });
            }
            catch (ArgumentException ex) { return BadRequest(new { error = ex.Message }); }
        });

        /// <summary>
        /// GET /api/codegraph/view?projectPath&amp;folder&amp;symbol&amp;theme — la pagina HTML che il visualizzatore carica nell'iframe
        /// (D17): il disegno vive in wwwroot/javascripts/codegraph, come ogni JS del contenuto. La lingua dell'interfaccia va
        /// in &lt;html lang&gt;: lo script ne prende i testi (it, en).
        /// </summary>
        [HttpGet("view")]
        public IActionResult View([FromQuery] string projectPath, [FromQuery] string folder = "", [FromQuery] string symbol = null, [FromQuery] string theme = "light")
        {
            var bad = ValidateProject(projectPath); if (bad != null) return bad;
            var isDark = string.Equals(theme, "dark", StringComparison.OrdinalIgnoreCase);
            var lang = _language.Current;
            var name = lang == "it" ? "Grafo del codice" : "Code graph";
            var title = System.Net.WebUtility.HtmlEncode(string.IsNullOrWhiteSpace(folder) ? name : name + " · " + folder.Replace('\\', '/').Trim('/'));
            var html = "<!doctype html><html lang=\"" + lang + "\"><head><meta charset=\"utf-8\"><meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">" +
                       "<title>" + title + "</title>" +
                       "<link rel=\"stylesheet\" href=\"/javascripts/codegraph/code-graph-view.css\">" +
                       "<script src=\"/javascripts/lib/force-graph.min.js\"></script>" +
                       "<script src=\"/javascripts/codegraph/code-graph-view.js\"></script>" +
                       "<script src=\"/javascripts/codegraph/code-graph-map.js\"></script></head>" +
                       "<body class=\"" + (isDark ? "dark-theme" : "light-theme") + "\"><div id=\"cg-root\">" +
                       "<div id=\"cg-header\"><h2>" + title + "</h2><span id=\"cg-status\"></span></div>" +
                       "<div id=\"cg-main\"><div id=\"cg-graph\"></div><div id=\"cg-banner\" class=\"hidden\"></div><div id=\"cg-card\" class=\"hidden\"></div></div>" +
                       "<div id=\"cg-legend\"></div></div></body></html>";
            return new ContentResult { ContentType = "text/html; charset=utf-8", Content = html };
        }

        /// <summary>Relativo con «/», oppure null se fuori dal progetto.</summary>
        private static string ToRelative(string projectPath, string folderPath)
        {
            if (string.IsNullOrWhiteSpace(folderPath)) return null;
            // una radice di codice esterna (radici esterne F5): «@alias» passa com'è, la risolve chi analizza
            if (CodeRootPaths.IsLogical(folderPath.Trim())) return folderPath.Trim().TrimEnd('/');
            // PathContainment: il prefisso senza separatore faceva passare «/doc/proj2» per dentro «/doc/proj»
            var rel = MdExplorer.Features.Utilities.PathContainment.RelativeOrNull(projectPath, folderPath);
            return rel == null ? null : rel == "." ? string.Empty : rel;
        }

        /// <summary>
        /// GET /api/codegraph/storage — quanto occupa il database del grafo (Fuseki, unico per tutti i progetti): per dataset,
        /// con le generazioni TDB2. Non avvia Fuseki: guarda solo il disco.
        /// </summary>
        [HttpGet("storage")]
        public IActionResult Storage()
            => Ok(HttpContext.RequestServices.GetRequiredService<MdExplorer.Features.Services.Fuseki.IFusekiProcessManager>().Storage());

        /// <summary>
        /// GET /api/codegraph/folder-weight?projectPath&amp;folderPath — quanto della cartella sta nel database del grafo, stimato
        /// dalle triple (22/10/2026): (MB del dataset del codice − spazio preallocato) × triple della cartella / triple di tutto
        /// il dataset. Un TDB2 cresce più o meno come le triple; il testo indicizzato (jena-text) pesa a modo suo: è una stima.
        /// ⚠️ Misurato il 22/10: TDB2 riserva 8 MB a ogni file di indice anche vuoto (24 file = 192 MB per 263 triple; su Linux
        /// file sparsi, 2,3 MB occupati davvero): senza toglierli, 2 file C# risultavano 181 MB. Si toglie un blocco per file.
        /// </summary>
        /// Con <c>connectionId</c> l'avanzamento del conteggio arriva a quella connessione via SignalR
        /// (<c>codeFolderWeightProgress</c>: script contati sul totale della cartella, 02/12/2026).
        [HttpGet("folder-weight")]
        public Task<IActionResult> FolderWeight([FromQuery] string projectPath, [FromQuery] string folderPath, [FromQuery] string connectionId = null, [FromQuery] bool cached = false, CancellationToken ct = default) => Guarded(async () =>
        {
            var bad = ValidateProject(projectPath); if (bad != null) return bad;
            var rel = ToRelative(projectPath, folderPath);
            if (rel == null) return BadRequest(new { error = UiText.Say("folderPath deve stare dentro il progetto", "folderPath must be inside the project") });
            var figuresFolder = MdExplorer.Services.CodeGraph.CodeAnalysisService.NormalizeRelative(rel);
            if (cached)
            {
                // i numeri dell'ultimo conteggio con la data (03/12/2026): contare le triple a blocchi è a comando
                var kept = MdExplorer.Services.CodeGraph.CodeFolderFiguresStore.Get(projectPath, figuresFolder);
                var w = kept?.Weight;
                if (w == null) return Ok(new { computedAt = (string)null });
                return Ok(new { folderTriples = w.FolderTriples, totalTriples = w.TotalTriples, datasetMb = w.DatasetMb, preallocatedMb = w.PreallocatedMb, share = w.Share, estimatedMb = w.EstimatedMb, computedAt = kept.WeightAt });
            }
            var at = DateTime.UtcNow.ToString("o");
            Action<int, int> progress = null;
            if (!string.IsNullOrWhiteSpace(connectionId))
            {
                var client = HttpContext.RequestServices.GetRequiredService<Microsoft.AspNetCore.SignalR.IHubContext<MdExplorer.Hubs.MonitorMDHub>>().Clients.Client(connectionId);
                progress = (done, of) => _ = client.SendAsync("codeFolderWeightProgress", new { projectPath, folderPath, done, total = of }, ct);
            }
            var (folder, total) = await _store.TripleCountsAsync(projectPath, rel, ct, progress);
            var code = HttpContext.RequestServices.GetRequiredService<MdExplorer.Features.Services.Fuseki.IFusekiProcessManager>().Storage()
                .Datasets.FirstOrDefault(d => d.Name == "code");
            long datasetMb = code == null ? 0 : code.DatabaseMb + code.TextIndexMb;
            var preallocatedMb = PreallocatedMb(code);
            var share = total == 0 ? 0d : (double)folder / total;
            var estimatedMb = Math.Max(0, datasetMb - preallocatedMb) * share;
            MdExplorer.Services.CodeGraph.CodeFolderFiguresStore.SaveWeight(projectPath, figuresFolder,
                new MdExplorer.Services.CodeGraph.CodeFolderWeightFigures { FolderTriples = folder, TotalTriples = total, DatasetMb = datasetMb, PreallocatedMb = preallocatedMb, Share = share, EstimatedMb = estimatedMb }, at);
            return Ok(new { folderTriples = folder, totalTriples = total, datasetMb, preallocatedMb, share, estimatedMb, computedAt = at });
        });

        /// <summary>
        /// GET /api/codegraph/database-health?projectPath — «Salute del database Fuseki» (03/12/2026): chi occupa il database
        /// (un progetto per riga, con il nome se è fra i progetti noti a questo MDE), quanto pesa una tripla, e se gli script
        /// del progetto combaciano col grafo. Legge tutto il database: la finestra lo chiede con «Controlla».
        /// </summary>
        [HttpGet("database-health")]
        public Task<IActionResult> DatabaseHealth([FromQuery] string projectPath, CancellationToken ct = default) => Guarded(async () =>
        {
            var bad = ValidateProject(projectPath); if (bad != null) return bad;
            var health = await _store.DatabaseHealthAsync(projectPath, ct);
            var code = HttpContext.RequestServices.GetRequiredService<MdExplorer.Features.Services.Fuseki.IFusekiProcessManager>().Storage()
                .Datasets.FirstOrDefault(d => d.Name == "code");
            // i dati stanno nella generazione in uso, tolto lo spazio che TDB2 riserva anche da vuoto
            long inUseMb = code == null || code.GenerationDetails.Count == 0 ? 0 : code.GenerationDetails[^1].Mb;
            long dataMb = Math.Max(0, inUseMb - PreallocatedMb(code));
            var known = KnownProjectsByHash();
            var current = CodeGraphIris.ProjectHash(projectPath);
            return Ok(new
            {
                totalTriples = health.TotalTriples,
                otherTriples = health.OtherTriples,
                dataMb,
                // sotto il primo blocco di ogni file i dati non si distinguono dallo spazio riservato: nessun numero, non zero
                bytesPerTriple = health.TotalTriples == 0 || dataMb == 0 ? (long?)null : dataMb * 1024 * 1024 / health.TotalTriples,
                projects = health.Projects.Select(p =>
                {
                    known.TryGetValue(p.Hash, out var project);
                    // il progetto della finestra si conosce comunque, anche se non è (ancora) nell'elenco dei progetti
                    var isCurrent = p.Hash == current;
                    var path = project?.Path ?? (isCurrent ? projectPath : null);
                    return new
                    {
                        hash = p.Hash,
                        name = project?.Name ?? (isCurrent ? Path.GetFileName(projectPath.TrimEnd('/', '\\')) : null),
                        path,
                        known = path != null,
                        folderExists = path != null && Directory.Exists(path),
                        current = isCurrent,
                        triples = p.Triples,
                        share = health.TotalTriples == 0 ? 0d : (double)p.Triples / health.TotalTriples,
                        estimatedMb = health.TotalTriples == 0 ? 0d : dataMb * ((double)p.Triples / health.TotalTriples),
                    };
                }),
                alignment = health.Alignment,
            });
        });

        /// <summary>I progetti dell'elenco di questo MdExplorer, per l'hash che dà il nome ai loro grafi.</summary>
        private Dictionary<string, MdExplorer.Abstractions.Entities.UserDB.Project> KnownProjectsByHash()
        {
            var known = new Dictionary<string, MdExplorer.Abstractions.Entities.UserDB.Project>(StringComparer.Ordinal);
            var db = HttpContext.RequestServices.GetRequiredService<MdExplorer.Abstractions.DB.IUserSettingsDB>();
            foreach (var p in Ad.Tools.Dal.Extensions.SessionExtensions.GetDal<MdExplorer.Abstractions.Entities.UserDB.Project>(db).GetList().ToList().Where(p => !string.IsNullOrWhiteSpace(p.Path)))
                known[CodeGraphIris.ProjectHash(p.Path)] = p;
            return known;
        }

        public class RemoveProjectRequest { public string ProjectPath { get; set; } public string Hash { get; set; } }

        /// <summary>
        /// POST /api/codegraph/remove-unknown-project {projectPath, hash} — «Elimina» su un progetto non più noto di «Salute
        /// del database»: toglie dal database i grafi di quell'hash e compatta; risponde con i MB prima e dopo. Rifiuta l'hash
        /// del progetto aperto e quello di ogni progetto dell'elenco: quelli si ricaricano, non si eliminano da qui.
        /// </summary>
        [HttpPost("remove-unknown-project")]
        public Task<IActionResult> RemoveUnknownProject([FromBody] RemoveProjectRequest request, CancellationToken requestAborted, [FromQuery] bool background = false) => Guarded(async () =>
        {
            // i controlli leggono i servizi della richiesta: prima di partire, non dentro il lavoro
            var bad = ValidateProject(request?.ProjectPath);
            if (bad != null) return bad;
            if (string.Equals(request.Hash, CodeGraphIris.ProjectHash(request.ProjectPath), StringComparison.Ordinal))
                return BadRequest(new { error = UiText.Say("Questo è il progetto aperto: da qui si eliminano solo i progetti non più noti a MdExplorer.", "This is the open project: only projects no longer known to MdExplorer can be deleted from here.") });
            if (request.Hash != null && KnownProjectsByHash().TryGetValue(request.Hash, out var project))
                return BadRequest(new { error = UiText.Say($"Il progetto «{project.Name}» ({project.Path}) è nell'elenco dei progetti: da qui si eliminano solo i progetti non più noti a MdExplorer.",
                    $"The project «{project.Name}» ({project.Path}) is in the project list: only projects no longer known to MdExplorer can be deleted from here.") });
            return await LongRunning("remove-unknown-project", request, background, requestAborted, async ct =>
            {
                try { return Ok(await _analysis.RemoveProjectFromDatabaseAsync(request.ProjectPath, request.Hash, ct)); }
                catch (ArgumentException ex) { return BadRequest(new { error = ex.Message }); }
            });
        });

        /// <summary>TDB2 cresce a blocchi da 8 MB: il primo blocco di ogni file della generazione in uso c'è anche senza dati.</summary>
        private const long Tdb2BlockBytes = 8L * 1024 * 1024;

        private long PreallocatedMb(MdExplorer.Features.Services.Fuseki.FusekiDatasetStorage code)
        {
            if (code == null || code.Generations.Count == 0) return 0;
            var storage = HttpContext.RequestServices.GetRequiredService<MdExplorer.Features.Services.Fuseki.IFusekiProcessManager>().Storage();
            var dir = new DirectoryInfo(Path.Combine(storage.DataDirectory, "databases", code.Name, code.Generations.Max(StringComparer.Ordinal)));
            if (!dir.Exists) return 0;
            return dir.GetFiles().Count(f => f.Length >= Tdb2BlockBytes) * Tdb2BlockBytes / (1024 * 1024);
        }

        /// <summary>GET /api/codegraph/status?projectPath=… — conteggi e quanti script restano da caricare.</summary>
        [HttpGet("status")]
        public Task<IActionResult> Status([FromQuery] string projectPath, CancellationToken ct = default) => Guarded(async () =>
        {
            var bad = ValidateProject(projectPath);
            if (bad != null) return bad;
            return Ok(await _store.GetStatusAsync(projectPath, ct));
        });

        /// <summary>
        /// POST /api/codegraph/generate {projectPath} — «Ricarica il grafo dai file»: carica gli script cambiati o mancanti e
        /// toglie quelli spariti, senza leggere i sorgenti. L'avanzamento va al pannello dei lavori in sfondo.
        /// </summary>
        /// <summary>
        /// POST /api/codegraph/reload-folder {projectPath, folderPath} — «Ricarica questa cartella da capo»: una cartella
        /// program tolta dal grafo e ricaricata dai suoi script, poi il database compattato; risponde con i MB del database
        /// prima, dopo la ricarica e dopo la compattazione.
        /// </summary>
        [HttpPost("reload-folder")]
        public Task<IActionResult> ReloadFolder([FromBody] FolderRequest request, CancellationToken requestAborted, [FromQuery] bool background = false) => LongRunning("reload-folder", request, background, requestAborted, async ct =>
        {
            var bad = ValidateProject(request?.ProjectPath);
            if (bad != null) return bad;
            var rel = ToRelative(request.ProjectPath, request.FolderPath);
            if (string.IsNullOrEmpty(rel)) return BadRequest(new { error = UiText.Say("folderPath deve essere una cartella program dentro il progetto", "folderPath must be a program folder inside the project") });
            try { return Ok(await _analysis.ReloadFolderFromFilesAsync(request.ProjectPath, rel, ct)); }
            catch (ArgumentException ex) { return BadRequest(new { error = ex.Message }); }
        });

        /// <summary>
        /// POST /api/codegraph/compact {projectPath} — «Compatta adesso»: compatta il database del grafo (di tutti i progetti)
        /// e risponde con i MB prima e dopo. Su un database grande dura decine di minuti; alla fine Fuseki si riavvia.
        /// </summary>
        [HttpPost("compact")]
        public Task<IActionResult> Compact([FromBody] FolderRequest request, CancellationToken requestAborted, [FromQuery] bool background = false) => LongRunning("compact", request, background, requestAborted, async ct =>
        {
            var bad = ValidateProject(request?.ProjectPath);
            if (bad != null) return bad;
            return Ok(await _analysis.CompactDatabaseAsync(request.ProjectPath, ct));
        });

        /// <summary>POST /api/codegraph/generate/cancel {projectPath} — «Annulla» sulla ricarica del database del grafo dai file.</summary>
        [HttpPost("generate/cancel")]
        public IActionResult CancelGenerate([FromBody] GenerateRequest request)
        {
            var bad = ValidateProject(request?.ProjectPath);
            if (bad != null) return bad;
            return Ok(new { cancelling = _analysis.CancelLoadScripts(request.ProjectPath) });
        }

        [HttpPost("generate")]
        public Task<IActionResult> Generate([FromBody] GenerateRequest request, CancellationToken requestAborted, [FromQuery] bool background = false) => LongRunning("generate", request, background, requestAborted, async ct =>
        {
            var bad = ValidateProject(request?.ProjectPath);
            if (bad != null) return bad;
            MdExplorer.Features.Services.CodeGraph.CodeScriptLoadOutcome outcome;
            try { outcome = await _analysis.LoadScriptsAsync(request.ProjectPath, ct); }
            // «Annulla» dalla finestra (non la richiesta chiusa): si risponde, così la finestra lo dice
            catch (OperationCanceledException) when (!ct.IsCancellationRequested) { return Ok(new { cancelled = true }); }
            return Ok(new
            {
                cancelled = false,
                scriptsFolderMissing = outcome.ScriptsFolderMissing,
                loaded = outcome.Loaded,
                skipped = outcome.Skipped,
                removed = outcome.Removed,
                failed = outcome.Failed,
                firstError = outcome.FirstError,
            });
        });

        /// <summary>GET /api/codegraph/symbols/search?projectPath=…&amp;q=…&amp;limit=20 — testo pieno (jena-text) su nomi e descrizioni.</summary>
        [HttpGet("symbols/search")]
        public Task<IActionResult> Search([FromQuery] string projectPath, [FromQuery] string q, [FromQuery] int limit = 20, [FromQuery] string folder = null, [FromQuery] string kind = null, CancellationToken ct = default) => Guarded(async () =>
        {
            var bad = ValidateProject(projectPath);
            if (bad != null) return bad;
            if (string.IsNullOrWhiteSpace(q) || q.Trim().Length < 2)
                return BadRequest(new { error = UiText.Say("q deve avere almeno 2 caratteri", "q must have at least 2 characters") });
            var at = await LocatorAsync(projectPath, ct);
            return Ok((await _store.SearchSymbolsAsync(projectPath, q, FolderPrefix(folder), kind, limit, ct)).Select(h =>
            {
                var (abs, why) = at.Of(h.Path);
                return new { h.Id, h.Kind, h.Name, h.QualifiedName, h.Path, absolutePath = abs, pathUnavailable = why, h.LineStart, h.Signature, h.Summary };
            }));
        });

        /// <summary>Fuseki che non parte (Java 21 o jar assenti) non è un 500 anonimo: è un 503 con il messaggio che dice che cosa installare.</summary>
        /// <summary>
        /// Un lavoro che può durare minuti. Con <c>background=true</c> (la finestra) risponde subito 202 con <c>jobId</c>, e il
        /// lavoro prosegue anche se la connessione cade: a che punto è si chiede a <c>GET jobs/{id}</c>. Senza, la risposta
        /// arriva alla fine, come prima, per chi chiama da uno script.
        /// </summary>
        private async Task<IActionResult> LongRunning(string name, object request, bool background, CancellationToken requestAborted, Func<CancellationToken, Task<IActionResult>> action)
        {
            if (!background) return await Guarded(() => action(requestAborted));
            var path = HttpContext.Request.Path.Value;
            var key = name + "|" + System.Text.Json.JsonSerializer.Serialize(request);
            var job = HttpContext.RequestServices.GetRequiredService<MdExplorer.Services.LongJobs.LongJobRegistry>()
                .Start(key, "codegraph/" + name, ct => Guarded(() => action(ct), path));
            return Accepted(new { jobId = job.Id });
        }

        /// <summary>GET /api/codegraph/jobs/{id} — a che punto è un lavoro chiesto con <c>background=true</c>: in corso, o finito con stato e risposta.</summary>
        [HttpGet("jobs/{id}")]
        public IActionResult Job(string id)
        {
            var job = HttpContext.RequestServices.GetRequiredService<MdExplorer.Services.LongJobs.LongJobRegistry>().Find(id);
            if (job == null) return NotFound(new { error = UiText.Say("MdExplorer si è riavviato durante il lavoro, che va ripetuto.", "MdExplorer restarted during the job, which has to be repeated.") });
            return Ok(job.FinishedAt == null ? new { done = false, status = 0, result = (object)null } : new { done = true, status = job.Status, result = job.Result });
        }

        private async Task<IActionResult> Guarded(Func<Task<IActionResult>> action, string path = null)
        {
            // un lavoro in sfondo lo passa: quando finisce, la sua richiesta non c'è più
            path ??= HttpContext.Request.Path.Value;
            try { return await action(); }
            catch (MdExplorer.Features.Services.Fuseki.FusekiUnavailableException ex)
            {
                _logger.LogWarning("[CodeGraph] Fuseki non disponibile: {Why}", ex.Message);
                return StatusCode(503, new { error = ex.Message });
            }
            catch (MdExplorer.Features.Services.KnowledgeGraph.FusekiRequestException ex)
            {
                _logger.LogError(ex, "[CodeGraph] Fuseki ha rifiutato la richiesta");
                return StatusCode(502, new { error = ex.Message });
            }
            // una domanda troppo grande per il tempo che ha (20/11/2026): prima un 500 vuoto («MdExplorer answered 500:»),
            // ora il messaggio, che dice come restringerla
            catch (TimeoutException ex)
            {
                _logger.LogWarning("[CodeGraph] {Path}: {Why}", path, ex.Message);
                // un lavoro della finestra (analisi, ricarica, compattazione, i suoi numeri): il consiglio su come restringere
                // una query è per chi la scrive, non per chi ha premuto un pulsante
                var forWindow = ex is MdExplorer.Features.Services.CodeGraph.CodeGraphTimeoutException t && IsWindowJob(path) ? t.OperatorMessage : ex.Message;
                return StatusCode(503, new { error = forWindow });
            }
        }

        private static readonly string[] WindowJobs =
        {
            "/analyze", "/generate", "/compact", "/reload-folder", "/remove-unknown-project", "/storage", "/folder-weight", "/database-health",
            "/status", "/outdated", "/outdated/upgrade", "/describe/preview", "/languages", "/source-control", "/background", "/seeds/analyze",
        };

        internal static bool IsWindowJob(string path) => WindowJobs.Any(j => (path ?? string.Empty).EndsWith("/codegraph" + j, StringComparison.OrdinalIgnoreCase));

        private IActionResult ValidateProject(string projectPath)
        {
            if (string.IsNullOrWhiteSpace(projectPath))
                return BadRequest(new { error = UiText.Say("projectPath è obbligatorio: la radice del progetto di documentazione", "projectPath is required: the root of the documentation project") });
            if (!Directory.Exists(projectPath))
                return BadRequest(new { error = UiText.Say($"projectPath non esiste: {projectPath}", $"projectPath does not exist: {projectPath}") });
            return null;
        }
    }
}
