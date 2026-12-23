using System;
using System.Threading;
using System.Threading.Tasks;
using MdExplorer.Abstractions.DB;
using MdExplorer.Features.Agents;
using MdExplorer.Services.LlmSessions;
using MdExplorer.Utilities;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace MdExplorer.Services.AgentRun
{
    /// <summary>The engine and model an agent's turn runs on, and where the engine came from.</summary>
    public sealed record AgentEngineChoice(MarkAgentEngine Engine, string Model, bool FromProject)
    {
        public string Label => ReadOnlyEngineSessions.Label(Engine, Model);

        /// <summary>
        /// The engine of an agent's turn (sprint 2026-09-29-Motore-LLM-Unico, D3/D12): the one asked — the card's
        /// <c>runtime.provider</c> or the launch dialog's choice — otherwise the project's (the one of the MarkAgent
        /// tab). The model: the one asked; otherwise the project's when the engine is the project's, the engine's
        /// default when it is another (as the e2e tests, D10). An unknown engine, or a project without one, is an
        /// error that says what to do: never another engine in its place.
        /// </summary>
        public static AgentEngineChoice Resolve(string requestedProvider, string requestedModel,
            MarkAgentEngine projectEngine, string projectModel, out string error)
        {
            error = null;
            var model = string.IsNullOrWhiteSpace(requestedModel) ? null : requestedModel.Trim();
            // `provider: default` nella scheda = «usa il predefinito», come l'assenza del blocco (16/10/2026, P2).
            if (string.IsNullOrWhiteSpace(requestedProvider) || IsDefault(requestedProvider))
            {
                if (projectEngine == MarkAgentEngine.None)
                {
                    error = MdExplorer.Features.Services.UiText.Say("Il progetto non ha un motore di MarkAgent e l'agente non ne dichiara uno: scegli il motore nel tab " +
                            "MarkAgent, oppure scrivi 'runtime: provider: claude | copilot | opencode | codex' nella scheda dell'agente.", "The project has no MarkAgent engine and the agent does not declare one: choose the engine in the MarkAgent " +
                            "tab, or write 'runtime: provider: claude | copilot | opencode | codex' in the agent's card.");
                    return null;
                }
                return new AgentEngineChoice(projectEngine, model ?? projectModel, true);
            }

            if (!TryParseProvider(requestedProvider, out var engine))
            {
                error = MdExplorer.Features.Services.UiText.Say($"Motore '{requestedProvider.Trim()}' sconosciuto: i valori ammessi sono claude, copilot, opencode, codex, default.", $"Unknown engine '{requestedProvider.Trim()}': allowed values are claude, copilot, opencode, codex, default.");
                return null;
            }
            var fromProject = engine == projectEngine;
            return new AgentEngineChoice(engine, model ?? (fromProject ? projectModel : MarkAgentEngines.DefaultModelOf(engine)), fromProject);
        }

        /// <summary>
        /// <c>default</c>: la scheda chiede il motore in vigore per il progetto su questa macchina (la scelta
        /// personale, altrimenti il predefinito del progetto).
        /// </summary>
        public static bool IsDefault(string provider)
            => string.Equals((provider ?? string.Empty).Trim(), "default", StringComparison.OrdinalIgnoreCase);

        /// <summary>The engine ids, plus the names cards already use ("copilot-cli", "claude-code").</summary>
        public static bool TryParseProvider(string provider, out MarkAgentEngine engine)
        {
            var id = (provider ?? string.Empty).Trim().ToLowerInvariant().Replace("-", "").Replace("_", "");
            if (id.StartsWith("copilot", StringComparison.Ordinal)) { engine = MarkAgentEngine.Copilot; return true; }
            if (id == "claude" || id == "claudecode") { engine = MarkAgentEngine.Claude; return true; }
            if (id == "opencode") { engine = MarkAgentEngine.OpenCode; return true; }
            if (id == "codex" || id == "openaicodex") { engine = MarkAgentEngine.Codex; return true; }
            engine = MarkAgentEngine.None;
            return false;
        }
    }

    /// <summary>
    /// The <see cref="IAgentTurnRunner"/> MdExplorer registers: it chooses the engine of the turn
    /// (<see cref="AgentEngineChoice.Resolve"/>) and hands the turn to the runner of that engine — Copilot CLI,
    /// Claude Code, opencode or Codex — each in a session of its own for the turn (agents work alone, also in parallel).
    /// </summary>
    public sealed class EngineTurnRunner : IAgentTurnRunner
    {
        private readonly CopilotTurnRunner _copilot;
        private readonly ClaudeCodeTurnRunner _claude;
        private readonly OpenCodeTurnRunner _openCode;
        private readonly CodexTurnRunner _codex;
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly IAgentActivityBoard _activity;
        private readonly IAgentTurnDiary _diary;
        private readonly ILogger<EngineTurnRunner> _logger;

        public EngineTurnRunner(CopilotTurnRunner copilot, ClaudeCodeTurnRunner claude, OpenCodeTurnRunner openCode,
            IServiceScopeFactory scopeFactory, IAgentActivityBoard activity, ILogger<EngineTurnRunner> logger,
            IAgentTurnDiary diary = null, CodexTurnRunner codex = null)
        {
            _codex = codex;
            _activity = activity;
            _diary = diary;
            _copilot = copilot;
            _claude = claude;
            _openCode = openCode;
            _scopeFactory = scopeFactory;
            _logger = logger;
        }

        public async Task<AgentTurnResult> RunTurnAsync(AgentTurnRequest request, CancellationToken ct = default)
        {
            if (request == null) throw new ArgumentNullException(nameof(request));

            MarkAgentEngine projectEngine;
            string projectModel;
            using (var scope = _scopeFactory.CreateScope())
            {
                (projectEngine, projectModel) = MdExplorer.Service.ProjectsManager.ProjectEngine(
                    scope.ServiceProvider.GetService<IUserSettingsDB>(), request.ProjectPath);
            }

            var choice = AgentEngineChoice.Resolve(request.RequestedProvider, request.RequestedModel, projectEngine, projectModel, out var error);
            if (choice == null)
                return AgentTurnResult.Failed(AgentTurnOutcome.ProviderError, $"Agente '{request.AgentName}': {error}");

            if (ReadOnlyEngineSessions.IsResolvable(choice.Engine) == false)
                return AgentTurnResult.Failed(AgentTurnOutcome.ProviderError,
                    $"Agente '{request.AgentName}': il motore {choice.Label} non si trova nel PATH del servizio " +
                    $"({MarkAgentEngines.CommandOf(choice.Engine)}). Se l'hai installato con nvm, avvia MdExplorer da una shell che carica nvm.")
                    .WithEngine(choice.Label);

            _logger.LogInformation("[AgentRun] {Agent}: turno su {Engine} ({Source})", request.AgentName, choice.Label,
                string.IsNullOrWhiteSpace(request.RequestedProvider) ? "motore del progetto" : "motore richiesto");

            var turn = new AgentTurnRequest
            {
                ComposedPrompt = request.ComposedPrompt,
                WorkingDirectory = request.WorkingDirectory,
                AgentName = request.AgentName,
                ProjectPath = request.ProjectPath,
                DeclaredTools = request.DeclaredTools,
                Trusted = request.Trusted,
                RequestedProvider = MarkAgentEngines.IdOf(choice.Engine),
                RequestedModel = choice.Model,
                Environment = request.Environment,
            };
            // From here to the end of the turn the agent is «at work» for whoever looks at the application.
            using var working = _activity.Begin(request.AgentName, request.ProjectPath, choice.Label, request.RunId);
            // Il diario del turno: ciò che l'agente scrive, pensa e usa mentre lavora, per chi apre il pannello dall'indicatore.
            // Stesso identificativo della lavagna: chi vede l'agente «al lavoro» ha già la chiave per leggerlo.
            var turnId = working.Activity.Id;
            _diary?.Open(working.Activity);
            var cited = CitedFiles(request);   // prima del turno: dopo, i file creati dall'agente sembrerebbero esserci sempre stati
            var listener = request.OnEvent;
            turn.OnEvent = e =>
            {
                _diary?.Append(turnId, e);
                listener?.Invoke(e);
            };
            AgentTurnResult result;
            // «Ferma» dal diario: il turno si annulla come se lo annullasse chi l'ha lanciato, ma l'esito lo dice.
            using var stoppable = CancellationTokenSource.CreateLinkedTokenSource(ct, working.StopRequested);
            var stoppedByUser = MdExplorer.Features.Services.UiText.Say($"Agente '{request.AgentName}': turno fermato a mano dal diario.", $"Agent '{request.AgentName}': turn stopped by hand from the diary.");
            try
            {
                result = choice.Engine switch
                {
                    MarkAgentEngine.Copilot => await _copilot.RunTurnAsync(turn, stoppable.Token),
                    MarkAgentEngine.Claude => await _claude.RunTurnAsync(turn, stoppable.Token),
                    MarkAgentEngine.OpenCode => await _openCode.RunTurnAsync(turn, stoppable.Token),
                    MarkAgentEngine.Codex when _codex != null => await _codex.RunTurnAsync(turn, stoppable.Token),
                    _ => AgentTurnResult.Failed(AgentTurnOutcome.ProviderError, $"Agente '{request.AgentName}': nessun esecutore per {choice.Label}."),
                };
                // Un motore che, fermato, torna un esito invece di sollevare: resta «fermato», non «errore del motore».
                if (working.Stopped && !ct.IsCancellationRequested && !result.IsSuccess)
                    result = AgentTurnResult.Failed(AgentTurnOutcome.Cancelled, stoppedByUser, result.Text, result.Iterations);
            }
            catch (OperationCanceledException) when (working.Stopped && !ct.IsCancellationRequested)
            {
                // Fermato dal diario, non da chi ha lanciato il turno: un esito, non un'eccezione. Chi ha lanciato prosegue
                // col suo percorso normale di «turno non riuscito», sapendo perché.
                result = AgentTurnResult.Failed(AgentTurnOutcome.Cancelled, stoppedByUser);
            }
            catch (Exception ex)
            {
                // Annullato o caduto: il diario si chiude lo stesso, e dice perché.
                _diary?.Close(turnId, ex is OperationCanceledException ? AgentTurnOutcome.Cancelled.ToString() : AgentTurnOutcome.ProviderError.ToString(), ex.Message, null);
                LogTechnicalSummary(turnId, request, cited);
                throw;
            }
            _diary?.Close(turnId, result.Outcome.ToString(), result.Diagnostic, result.Text);
            LogTechnicalSummary(turnId, request, cited);
            return result.WithEngine(choice.Label);
        }

        private AgentTurnTechnicalSummary.CitedFiles CitedFiles(AgentTurnRequest request)
        {
            if (string.IsNullOrEmpty(request.ProjectPath)) return null;
            try { return AgentTurnTechnicalSummary.FilesIn(request.ComposedPrompt, request.ProjectPath, request.WorkingDirectory ?? request.ProjectPath); }
            catch (Exception ex) { _logger.LogWarning("[AgentRun/tecnico] file dell'incarico non controllati: {Error}", ex.GetType().Name); return null; }
        }

        /// <summary>La riga che spiega un turno andato storto a chi riceve la diagnostica: solo fatti tecnici, senza nomi né testi.</summary>
        private void LogTechnicalSummary(Guid turnId, AgentTurnRequest request, AgentTurnTechnicalSummary.CitedFiles cited)
        {
            try
            {
                var turn = _diary?.Read(turnId, 0);
                if (turn == null) return;
                var ownCopy = !string.Equals(request.WorkingDirectory ?? request.ProjectPath, request.ProjectPath, StringComparison.OrdinalIgnoreCase);
                _logger.LogInformation("[AgentRun/tecnico] turno {Run}: {Summary}", request.RunId ?? turnId.ToString("N"), AgentTurnTechnicalSummary.Describe(turn, cited, ownCopy));
            }
            catch (Exception ex) { _logger.LogWarning("[AgentRun/tecnico] riassunto del turno non scritto: {Error}", ex.GetType().Name); }
        }
    }
}
