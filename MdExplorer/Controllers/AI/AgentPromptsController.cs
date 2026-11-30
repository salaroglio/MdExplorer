using MdExplorer.Utilities;
using Ad.Tools.Dal.Extensions;
using MdExplorer.Abstractions.DB;
using MdExplorer.Abstractions.Entities.UserDB;
using MdExplorer.Abstractions.Models.AI;
using MdExplorer.Abstractions.Services;
using MdExplorer.Features.Execution;
using MdExplorer.Features.Services.AI;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace MdExplorer.Controllers.AI
{
    /// <summary>
    /// Endpoints backing the Agent Launch dialog for <c>*.agent.md</c> files:
    /// normalization of a free-text launch prompt via the <c>mde-prompt-for-agents</c>
    /// skill (headless Copilot CLI) and parameter detection via <see cref="ParameterExtractor"/>.
    /// </summary>
    [ApiController]
    [Route("api/[controller]")]
    public class AgentPromptsController : ControllerBase
    {
        /// <summary>
        /// Nome LOGICO della skill. Dove stia il file lo decide l'harness del progetto
        /// (.github/skills/... per Copilot, .opencode/skills/... per opencode): lo risolve
        /// MdeAssetResolver, qui non si nominano percorsi.
        /// </summary>
        private const string SkillName = "mde-prompt-for-agents";

        private readonly MdExplorer.Services.AgentRun.IAgentRunJobService _agentRunJobService;
        private readonly IUserSettingsDB _session;
        private readonly ILogger<AgentPromptsController> _logger;

        private readonly MdExplorer.Services.AgentRun.IAgentWorkflowExecutor _workflow;

        public AgentPromptsController(
            MdExplorer.Services.AgentRun.IAgentRunJobService agentRunJobService,
            IUserSettingsDB session,
            ILogger<AgentPromptsController> logger,
            MdExplorer.Services.AgentRun.IAgentWorkflowExecutor workflow)
        {
            _agentRunJobService = agentRunJobService;
            _workflow = workflow;
            _session = session;
            _logger = logger;
        }

        /// <summary>
        /// «Normalize», step 1: the prompt MarkAgent answers in the MarkAgent tab's own session (a channel of the AI
        /// chat, as the AI commit message) — the project's engine, never a CLI chosen here (sprint
        /// 2026-09-29-Motore-LLM-Unico, F3). It cites the skill that holds the convention, by its real path.
        /// </summary>
        [HttpPost("normalize-prompt")]
        public IActionResult NormalizePrompt([FromBody] NormalizeAgentPromptRequest request)
        {
            if (string.IsNullOrWhiteSpace(request?.ProjectPath) || !Directory.Exists(request.ProjectPath))
                return BadRequest(new NormalizeAgentPromptResponse { Success = false, Error = $"Project path is required and must exist. Got: '{request?.ProjectPath}'" });
            if (string.IsNullOrWhiteSpace(request.Prompt))
                return BadRequest(new NormalizeAgentPromptResponse { Success = false, Error = "Prompt is required" });

            // Il percorso serve due volte: per verificare che il file ci sia e per CITARLO nel
            // meta-prompt qui sotto. Deve quindi essere quello vero del progetto, non un
            // .github/... cablato che su un progetto opencode manderebbe il modello a vuoto.
            string skillRelativePath;
            try
            {
                skillRelativePath = MdeAssetResolver.SkillRelativePath(request.ProjectPath, SkillName);
            }
            catch (Exception ex) when (ex is System.IO.FileNotFoundException || ex is InvalidOperationException)
            {
                // The skill is installed by MdeSkillUpdater at project open; if it is missing
                // something is off — say it, don't improvise a convention inline.
                return Ok(new NormalizeAgentPromptResponse { Success = false, Error = ex.Message });
            }

            var metaPrompt =
                $"Read the file `{skillRelativePath}` in the current working directory. " +
                "Rewrite the prompt below following that convention EXACTLY. " +
                "Return only the rewritten prompt, with no commentary and no surrounding code fence.\n\n" +
                "---\n\n" + request.Prompt;
            _logger.LogInformation("[AgentPrompts] Normalize prompt built for project {ProjectPath}", request.ProjectPath);
            return Ok(new { success = true, prompt = metaPrompt });
        }

        /// <summary>«Normalize», step 2: MarkAgent's answer, without a fence around it, and its parameters.</summary>
        [HttpPost("normalize-clean")]
        public IActionResult NormalizeClean([FromBody] NormalizeCleanRequest request)
        {
            var normalized = StripWrappingFence(request?.Raw ?? string.Empty);
            if (string.IsNullOrWhiteSpace(normalized))
                return Ok(new NormalizeAgentPromptResponse { Success = false, Error = "MarkAgent returned an empty response — try again." });
            return Ok(new NormalizeAgentPromptResponse { Success = true, NormalizedPrompt = normalized, Parameters = ExtractParams(normalized) });
        }

        /// <summary>
        /// What the launch dialog's engine selector starts from (sprint 2026-09-29-Motore-LLM-Unico, D12): the card's
        /// <c>runtime:</c> if it declares one (<c>default</c> = none), otherwise the engine in force for the project on
        /// this machine — the personal choice, else the project's default in git (2026-10-16, P1/P3).
        /// </summary>
        [HttpGet("engine")]
        public IActionResult Engine([FromQuery] string projectPath, [FromQuery] string agentFilePath)
        {
            if (string.IsNullOrWhiteSpace(projectPath) || string.IsNullOrWhiteSpace(agentFilePath) || !System.IO.File.Exists(agentFilePath))
                return BadRequest(new { error = MdExplorer.Features.Services.UiText.Say("projectPath e agentFilePath (esistente) sono obbligatori.", "projectPath and an existing agentFilePath are required.") });
            var runtime = new MdExplorer.Features.Yaml.YamlAgentCardParser().GetDescriptor(System.IO.File.ReadAllText(agentFilePath)).Runtime;
            var (engine, model) = MdExplorer.Service.ProjectsManager.ProjectEngine(_session, projectPath);
            string cardEngine = null;
            if (!string.IsNullOrWhiteSpace(runtime?.Provider)
                && MdExplorer.Services.AgentRun.AgentEngineChoice.TryParseProvider(runtime.Provider, out var parsed))
                cardEngine = MdExplorer.Utilities.MarkAgentEngines.IdOf(parsed);
            return Ok(new
            {
                card = runtime == null || runtime.IsEmpty ? null : new
                {
                    provider = runtime.Provider,
                    engine = cardEngine,
                    model = runtime.Model,
                    // `default` è valido: la scheda chiede il motore in vigore (scelta personale, poi progetto).
                    valid = string.IsNullOrWhiteSpace(runtime.Provider) || cardEngine != null
                            || MdExplorer.Services.AgentRun.AgentEngineChoice.IsDefault(runtime.Provider),
                },
                project = new
                {
                    engine = engine == MdExplorer.Utilities.MarkAgentEngine.None ? null : MdExplorer.Utilities.MarkAgentEngines.IdOf(engine),
                    model,
                },
            });
        }

        /// <summary>
        /// I valori del giro da chiedere nella finestra di lancio: se lanciare a mano questo agente apre il giro di un
        /// workflow, le variabili che nessun pulsante porta, con la loro descrizione. <c>workflow</c> null = non apre giri.
        /// </summary>
        [HttpGet("round-values")]
        public IActionResult RoundValues([FromQuery] string projectPath, [FromQuery] string agentFilePath)
        {
            if (string.IsNullOrWhiteSpace(projectPath) || string.IsNullOrWhiteSpace(agentFilePath) || !System.IO.File.Exists(agentFilePath))
                return BadRequest(new { error = MdExplorer.Features.Services.UiText.Say("projectPath e agentFilePath (esistente) sono obbligatori.", "projectPath and an existing agentFilePath are required.") });
            var plan = _workflow.LaunchPlan(projectPath, _agentRunJobService.CitizenName(projectPath, agentFilePath));
            if (plan == null) return Ok(new { workflow = (string)null, step = (string)null, variables = Array.Empty<object>() });
            return Ok(new
            {
                workflow = plan.WorkflowTitle ?? plan.Step.Label,
                step = plan.Step.Label,
                variables = plan.Variables.Select(v => new { name = v.Name, description = v.Description }).ToList(),
            });
        }

        [HttpPost("launch")]
        public IActionResult Launch([FromBody] LaunchAgentRequest request)
        {
            if (string.IsNullOrWhiteSpace(request?.ProjectPath) || !Directory.Exists(request.ProjectPath))
                return BadRequest(new { success = false, error = $"Project path is required and must exist. Got: '{request?.ProjectPath}'" });
            if (string.IsNullOrWhiteSpace(request.AgentFilePath) || !System.IO.File.Exists(request.AgentFilePath))
                return BadRequest(new { success = false, error = $"Agent file not found: '{request?.AgentFilePath}'" });
            if (string.IsNullOrWhiteSpace(request.Prompt))
                return BadRequest(new { success = false, error = "Prompt is required" });

            var prepared = AgentPromptComposer.Substitute(
                request.Prompt,
                request.ParameterValues ?? new Dictionary<string, string>());

            var unresolved = AgentPromptComposer.FindUnresolvedPlaceholders(prepared);
            if (unresolved.Count > 0)
            {
                return BadRequest(new
                {
                    success = false,
                    error = $"Missing values for parameters: {string.Join(", ", unresolved)}"
                });
            }

            // Un agente che apre il giro di un workflow: i valori del giro servono tutti, o i passi dopo restano fermi per sempre.
            var plan = _workflow.LaunchPlan(request.ProjectPath, _agentRunJobService.CitizenName(request.ProjectPath, request.AgentFilePath));
            var missingRoundValues = plan?.Missing(request.RoundValues) ?? (IReadOnlyList<string>)Array.Empty<string>();
            if (missingRoundValues.Count > 0)
                return BadRequest(new
                {
                    success = false,
                    error = MdExplorer.Features.Services.UiText.Say(
                        $"Il lancio apre un giro di «{plan.WorkflowTitle ?? plan.Step.Label}»: mancano i valori del giro {string.Join(", ", missingRoundValues.Select(n => "{" + n + "}"))}.",
                        $"The launch opens a round of «{plan.WorkflowTitle ?? plan.Step.Label}»: the round values {string.Join(", ", missingRoundValues.Select(n => "{" + n + "}"))} are missing."),
                });

            if (!string.IsNullOrWhiteSpace(request.Engine)
                && !MdExplorer.Services.AgentRun.AgentEngineChoice.TryParseProvider(request.Engine, out _))
                return BadRequest(new { success = false, error = MdExplorer.Features.Services.UiText.Say($"Motore '{request.Engine}' sconosciuto: i valori ammessi sono claude, copilot, opencode, codex.", $"Unknown engine '{request.Engine}': allowed values are claude, copilot, opencode, codex.") });

            var runRequest = new MdExplorer.Services.AgentRun.AgentRunRequestModel
            {
                ProjectPath = request.ProjectPath,
                AgentFilePath = request.AgentFilePath,
                PreparedPrompt = prepared,
                TriggerSource = "manual",
                ConnectionId = request.ConnectionId,
                UseWorktree = request.UseWorktree,
                Engine = request.Engine,
                Model = request.Model,
                BaseBranch = string.IsNullOrWhiteSpace(request.BaseBranch) ? null : request.BaseBranch.Trim(),
                RoundValues = plan == null ? null : plan.Kept(request.RoundValues),
            };

            try
            {
                // Fire-and-forget: outcome is streamed via the agentJobProgress SignalR event.
                _ = _agentRunJobService.RunAsync(runRequest);
            }
            catch (InvalidOperationException ex)
            {
                return Conflict(new { success = false, error = ex.Message });
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { success = false, error = ex.Message });
            }

            return Ok(new { success = true, runId = runRequest.RunId });
        }

        /// <summary>
        /// Last working prompt of the launch dialog for one agent file (per user, UserDB).
        /// Returns { draft: null } when the dialog has never been used on that file.
        /// </summary>
        [HttpGet("draft")]
        public IActionResult GetDraft([FromQuery] string? projectPath, [FromQuery] string? agentFilePath)
        {
            if (string.IsNullOrWhiteSpace(projectPath) || string.IsNullOrWhiteSpace(agentFilePath))
                return BadRequest(new { error = "projectPath and agentFilePath are required" });

            try
            {
                var draft = _session.GetDal<AgentPromptDraft>().GetList().ToList()
                    .FirstOrDefault(d => d.ProjectPath == projectPath && d.AgentFilePath == agentFilePath);
                if (draft == null)
                    return Ok(new { draft = (object)null });

                return Ok(new
                {
                    draft = new
                    {
                        prompt = draft.Prompt,
                        parameterValuesJson = draft.ParameterValuesJson,
                        updatedAt = draft.UpdatedAt
                    }
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "[AgentPrompts] GetDraft failed");
                return StatusCode(500, new { error = ex.Message });
            }
        }

        [HttpPut("draft")]
        public IActionResult SaveDraft([FromBody] SaveAgentDraftRequest request)
        {
            if (string.IsNullOrWhiteSpace(request?.ProjectPath) || string.IsNullOrWhiteSpace(request.AgentFilePath))
                return BadRequest(new { error = "projectPath and agentFilePath are required" });
            if (string.IsNullOrWhiteSpace(request.Prompt))
                return BadRequest(new { error = "prompt is required" });

            try
            {
                var dal = _session.GetDal<AgentPromptDraft>();
                var existing = dal.GetList().ToList()
                    .FirstOrDefault(d => d.ProjectPath == request.ProjectPath && d.AgentFilePath == request.AgentFilePath);

                _session.BeginTransaction();
                var draft = existing ?? new AgentPromptDraft
                {
                    ProjectPath = request.ProjectPath,
                    AgentFilePath = request.AgentFilePath
                };
                draft.Prompt = request.Prompt;
                draft.ParameterValuesJson = request.ParameterValuesJson;
                draft.UpdatedAt = DateTime.UtcNow;
                dal.Save(draft);
                _session.Commit();
                return Ok(new { saved = true });
            }
            catch (Exception ex)
            {
                _session.Rollback();
                _logger.LogError(ex, "[AgentPrompts] SaveDraft failed");
                return StatusCode(500, new { error = ex.Message });
            }
        }

        /// <summary>
        /// Shared prompt template stored INSIDE the .agent.md (managed section at the end
        /// of the file, so it travels with git). Returns { template: null } when absent.
        /// </summary>
        [HttpGet("template")]
        public IActionResult GetTemplate([FromQuery] string? agentFilePath)
        {
            if (string.IsNullOrWhiteSpace(agentFilePath) || !System.IO.File.Exists(agentFilePath))
                return BadRequest(new { error = $"Agent file not found: '{agentFilePath}'" });

            try
            {
                var content = System.IO.File.ReadAllText(agentFilePath);
                var template = AgentPromptComposer.ExtractPromptTemplate(content);
                return Ok(new { template });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "[AgentPrompts] GetTemplate failed");
                return StatusCode(500, new { error = ex.Message });
            }
        }

        /// <summary>
        /// "Save as template (shared)": upserts the prompt into the managed section at the
        /// end of the .agent.md. First save creates the section; later saves replace it in
        /// place (never duplicated). Parameter values are intentionally NOT written here —
        /// they are machine-specific and stay in the local draft.
        /// </summary>
        [HttpPut("template")]
        public IActionResult SaveTemplate([FromBody] SaveAgentTemplateRequest request)
        {
            if (string.IsNullOrWhiteSpace(request?.AgentFilePath) || !System.IO.File.Exists(request.AgentFilePath))
                return BadRequest(new { error = $"Agent file not found: '{request?.AgentFilePath}'" });
            if (string.IsNullOrWhiteSpace(request.Prompt))
                return BadRequest(new { error = "prompt is required" });

            try
            {
                var content = System.IO.File.ReadAllText(request.AgentFilePath);
                var updated = AgentPromptComposer.UpsertPromptTemplate(content, request.Prompt);
                System.IO.File.WriteAllText(request.AgentFilePath, updated);
                return Ok(new { saved = true });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "[AgentPrompts] SaveTemplate failed");
                return StatusCode(500, new { error = ex.Message });
            }
        }

        /// <summary>
        /// Substitutes parameter values into a normalized prompt and strips the params
        /// declaration block — same semantics the launch path uses. The launch dialog
        /// calls this to hand a ready-to-run prompt to the scheduling dialog, so the
        /// stored schedule needs no parameter machinery at fire time.
        /// </summary>
        [HttpPost("prepare")]
        public IActionResult Prepare([FromBody] LaunchAgentRequest request)
        {
            if (string.IsNullOrWhiteSpace(request?.Prompt))
                return BadRequest(new { success = false, error = "Prompt is required" });

            var prepared = AgentPromptComposer.Substitute(
                request.Prompt,
                request.ParameterValues ?? new Dictionary<string, string>());

            var unresolved = AgentPromptComposer.FindUnresolvedPlaceholders(prepared);
            if (unresolved.Count > 0)
            {
                return BadRequest(new
                {
                    success = false,
                    error = $"Missing values for parameters: {string.Join(", ", unresolved)}"
                });
            }

            return Ok(new { success = true, preparedPrompt = prepared });
        }

        [HttpPost("extract-params")]
        public IActionResult ExtractParameters([FromBody] ExtractAgentParamsRequest request)
        {
            if (string.IsNullOrWhiteSpace(request?.Prompt))
            {
                return BadRequest(new { error = "Prompt is required" });
            }
            return Ok(new { parameters = ExtractParams(request.Prompt) });
        }

        private static List<AgentParamDto> ExtractParams(string prompt)
        {
            return ParameterExtractor.Extract(prompt, "markdown")
                .Select(p => new AgentParamDto
                {
                    Name = p.Name,
                    Description = p.Description,
                    DefaultValue = p.DefaultValue,
                    Picker = p.Picker
                })
                .ToList();
        }

        /// <summary>
        /// The skill forbids wrapping the answer in a fence, but models slip; strip one
        /// outer ``` fence if the whole payload is wrapped in it.
        /// </summary>
        private static string StripWrappingFence(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return text?.Trim();
            var trimmed = text.Trim();
            if (!trimmed.StartsWith("```")) return trimmed;

            var firstNewline = trimmed.IndexOf('\n');
            if (firstNewline < 0 || !trimmed.EndsWith("```")) return trimmed;

            var inner = trimmed.Substring(firstNewline + 1);
            inner = inner.Substring(0, inner.Length - 3);
            return inner.Trim();
        }
    }

    public class NormalizeCleanRequest
    {
        public string? Raw { get; set; }
    }

    public class NormalizeAgentPromptRequest
    {
        public string? ProjectPath { get; set; }
        public string? Prompt { get; set; }
        public string? ModelId { get; set; }
    }

    public class NormalizeAgentPromptResponse
    {
        public bool Success { get; set; }
        public string? NormalizedPrompt { get; set; }
        public string? Error { get; set; }
        public List<AgentParamDto>? Parameters { get; set; }
    }

    public class ExtractAgentParamsRequest
    {
        public string? Prompt { get; set; }
    }

    public class SaveAgentDraftRequest
    {
        public string? ProjectPath { get; set; }
        public string? AgentFilePath { get; set; }
        public string? Prompt { get; set; }
        public string? ParameterValuesJson { get; set; }
    }

    public class SaveAgentTemplateRequest
    {
        public string? AgentFilePath { get; set; }
        public string? Prompt { get; set; }
    }

    public class LaunchAgentRequest
    {
        public string? ProjectPath { get; set; }
        public string? AgentFilePath { get; set; }
        /// <summary>Normalized prompt, placeholders not yet substituted.</summary>
        public string? Prompt { get; set; }
        public Dictionary<string, string>? ParameterValues { get; set; }
        /// <summary>I valori del giro (per nome di variabile del workflow), quando il lancio apre un giro: vedi <c>round-values</c>.</summary>
        public Dictionary<string, string>? RoundValues { get; set; }
        public string? ConnectionId { get; set; }
        /// <summary>
        /// La spunta del dialogo: <c>true</c> = in un posto di lavoro isolato, <c>false</c> = nel
        /// progetto, sul ramo dell'utente. Assente = come dice l'impostazione del progetto.
        /// </summary>
        public bool? UseWorktree { get; set; }
        /// <summary>The engine chosen in the dialog (claude, copilot, opencode, codex) and its model; absent = the card's, then the project's.</summary>
        public string? Engine { get; set; }
        public string? Model { get; set; }
        /// <summary>Il ramo da cui parte il posto isolato (la casella «nel nuovo ramo», B2); assente = il ramo di default di origin.</summary>
        public string? BaseBranch { get; set; }
    }

    public class AgentParamDto
    {
        public string? Name { get; set; }
        public string? Description { get; set; }
        public string? DefaultValue { get; set; }
        public string? Picker { get; set; }
    }
}
