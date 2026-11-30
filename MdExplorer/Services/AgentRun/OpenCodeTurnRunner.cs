using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using MdExplorer.Abstractions.DB;
using MdExplorer.Features.Agents;
using MdExplorer.Features.Services.AI.OpenCode;
using MdExplorer.Utilities;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace MdExplorer.Services.AgentRun
{
    /// <summary>
    /// An agent's turn on opencode (sprint 2026-09-29-Motore-LLM-Unico, F5): a server of its own for the turn — the
    /// shared one cannot carry a turn's environment — configured only through <c>OPENCODE_CONFIG_CONTENT</c>, and a
    /// session in the agent's working folder. Permissions as Copilot's <c>--allow-all-tools</c> (D11): writing, the
    /// shell and the web allowed; an ask that still comes (a user's configuration) is rejected, never left hanging.
    /// The RunToken and the git identity in the server's environment (the shell inherits it) and in the
    /// <c>environment</c> of MdExplorer's MCP server.
    /// </summary>
    public sealed class OpenCodeTurnRunner
    {
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly ILoggerFactory _loggerFactory;
        private readonly ILogger<OpenCodeTurnRunner> _logger;

        public OpenCodeTurnRunner(IServiceScopeFactory scopeFactory, ILoggerFactory loggerFactory)
        {
            _scopeFactory = scopeFactory;
            _loggerFactory = loggerFactory;
            _logger = loggerFactory.CreateLogger<OpenCodeTurnRunner>();
        }

        /// <summary>The configuration of an agent's server: MdExplorer's MCP server with the turn's environment, all allowed.</summary>
        public static string AgentConfig(string mcpExecutable, string mcpGroupsArgument, IReadOnlyDictionary<string, string> environment,
            IReadOnlyList<string> deniedTools = null)
        {
            // What the agent's manifest (tools:) does not declare is denied, not merely left unmentioned.
            var denyWrite = deniedTools?.Contains("write") == true;
            var denyShell = deniedTools?.Contains("shell") == true;
            // La regola di Claude (R4 della valutazione del 07/11): tutto vietato, tranne leggere, il web, il server MCP di
            // MdExplorer e — se il manifesto li dichiara — scrivere e la shell. Prima era «tutto permesso meno questi», compresi
            // gli strumenti dei server MCP personali dell'utente. «*» per primo: vince l'ultima regola che corrisponde.
            // La shell sì, ma non ssh/scp & co.: i file delle radici remote passano da MDE Remote, che tiene la codifica.
            JsonObject ShellWithoutRemoteCopy()
            {
                var bash = new JsonObject { ["*"] = "allow" };
                foreach (var rule in MdExplorer.Features.Services.AI.RemoteCopyShellRules.OpenCode) bash[rule.Key] = rule.Value;
                return bash;
            }
            JsonObject Permissions() => new()
            {
                ["*"] = "deny",
                ["read"] = "allow",
                ["glob"] = "allow",
                ["grep"] = "allow",
                ["list"] = "allow",
                ["skill"] = "allow",
                ["todowrite"] = "allow",
                ["todoread"] = "allow",
                ["webfetch"] = "allow",
                ["websearch"] = "allow",
                [ClaudeCodeMcp.ServerName + "_*"] = "allow",
                ["edit"] = denyWrite ? "deny" : "allow",
                ["bash"] = denyShell ? (JsonNode)"deny" : ShellWithoutRemoteCopy(),
            };
            var config = new JsonObject
            {
                ["experimental"] = new JsonObject { ["continue_loop_on_deny"] = true },
                ["permission"] = Permissions(),
                // Also on the default agent: an agent-level rule in the user's configuration would win otherwise.
                ["agent"] = new JsonObject { ["build"] = new JsonObject { ["permission"] = Permissions() } },
            };
            if (mcpExecutable != null)
            {
                var command = new List<string> { mcpExecutable };
                if (!string.IsNullOrWhiteSpace(mcpGroupsArgument)) command.AddRange(new[] { "--groups", mcpGroupsArgument });
                config["mcp"] = new JsonObject
                {
                    [ClaudeCodeMcp.ServerName] = new JsonObject
                    {
                        ["type"] = "local",
                        ["command"] = new JsonArray(command.Select(a => (JsonNode)a).ToArray()),
                        ["environment"] = new JsonObject((environment ?? new Dictionary<string, string>())
                            .Select(e => KeyValuePair.Create(e.Key, (JsonNode)e.Value))),
                        ["enabled"] = true,
                    },
                };
            }
            return config.ToJsonString();
        }

        public async Task<AgentTurnResult> RunTurnAsync(AgentTurnRequest request, CancellationToken ct)
        {
            var model = string.IsNullOrWhiteSpace(request.RequestedModel) ? null : request.RequestedModel.Trim();
            if (model != null && model.IndexOf('/') <= 0)
                return AgentTurnResult.Failed(AgentTurnOutcome.ProviderError,
                    MdExplorer.Features.Services.UiText.Say(
                        $"Agente '{request.AgentName}': per opencode il modello va scritto 'fornitore/modello' (es. 'opencode/big-pickle'), non '{model}'. Correggi 'runtime.model:' nella scheda o la scelta nella finestra di lancio.",
                        $"Agent '{request.AgentName}': for opencode the model is written 'provider/model' (e.g. 'opencode/big-pickle'), not '{model}'. Fix 'runtime.model:' in the card or the choice in the launch window."));

            var mcpExecutable = MdExplorer.Service.ProjectsManager.ResolveMcpExecutable(AppDomain.CurrentDomain.BaseDirectory);
            if (mcpExecutable == null)
                return AgentTurnResult.Failed(AgentTurnOutcome.ProviderError,
                    MdExplorer.Features.Services.UiText.Say(
                        $"Agente '{request.AgentName}': il server MCP di MdExplorer non si trova, e senza gli strumenti della città un agente non può lavorare. Controlla l'installazione di MdExplorer (cartella mcp).",
                        $"Agent '{request.AgentName}': MdExplorer's MCP server cannot be found, and without the city's tools an agent cannot work. Check the MdExplorer installation (mcp folder)."));
            string groups;
            using (var scope = _scopeFactory.CreateScope())
                groups = McpToolGroupsSettings.WithAgents(
                    MdExplorer.Service.ProjectsManager.McpGroupsArgument(scope.ServiceProvider.GetService<IUserSettingsDB>(), request.ProjectPath));

            var serverEnvironment = new Dictionary<string, string>(request.Environment ?? new Dictionary<string, string>())
            {
                ["OPENCODE_CONFIG_CONTENT"] = AgentConfig(mcpExecutable, groups, request.Environment,
                    MdExplorer.Features.Agents.AgentToolCatalog.NativeToolsToDeny(request.DeclaredTools)),
            };
            var answer = new StringBuilder();
            using var server = new OpenCodeServer(_loggerFactory.CreateLogger<OpenCodeServer>(), serverEnvironment);
            await using var session = new OpenCodeSession(_loggerFactory.CreateLogger<OpenCodeSession>(), server,
                request.WorkingDirectory ?? request.ProjectPath, model, null, rejectPermissions: true);
            // C4: i diagrammi che l'agente scrive si verificano a fine turno, con un turno di correzione (come con Copilot).
            using (var verifierScope = _scopeFactory.CreateScope())
                if (verifierScope.ServiceProvider.GetService<MdExplorer.Features.Commands.PlantumlServer>() is { } plantuml)
                    session.DiagramVerifier = new MdExplorer.Features.Diagrams.PlantumlBlockVerifier(plantuml.CheckAsync);
            // Gli stessi limiti degli altri motori (AgentTurnLimits): fermo da 10 minuti o oltre i 60 si ferma.
            // Ogni frammento che arriva (risposta, strumenti, ragionamento) dice che è vivo.
            using var idle = new CancellationTokenSource(MdExplorer.Features.Agents.AgentTurnLimits.Idle);
            using var hard = new CancellationTokenSource(MdExplorer.Features.Agents.AgentTurnLimits.Hard);
            using var limits = CancellationTokenSource.CreateLinkedTokenSource(ct, idle.Token, hard.Token);
            try
            {
                await foreach (var chunk in session.PromptAsync(request.ComposedPrompt, limits.Token).ConfigureAwait(false))
                {
                    idle.CancelAfter(MdExplorer.Features.Agents.AgentTurnLimits.Idle);
                    if (chunk.Kind == OpenCodeChunk.KindMessage) answer.Append(chunk.Text);
                    // Per chi guarda il turno (il diario): tutto ciò che arriva, non solo la risposta. I tipi sono gli stessi.
                    // Uno strumento: dal suo record la frase per chi guarda e poi l'esito sulla stessa voce, non gli stati
                    // intermedi della chat. Senza record (un avviso) la sua riga.
                    try
                    {
                        if (MdExplorer.Features.Agents.AgentToolPhrase.EventOf(chunk.Record, request.WorkingDirectory) is { } tool)
                            request.OnEvent?.Invoke(tool);
                        else
                        {
                            var text = chunk.Kind == OpenCodeChunk.KindTool ? chunk.Diary : chunk.Text;
                            if (!string.IsNullOrEmpty(text)) request.OnEvent?.Invoke(new AgentTurnEvent(chunk.Kind, text));
                        }
                    }
                    catch { /* chi guarda non ferma il turno */ }
                }
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested && limits.IsCancellationRequested)
            {
                // La sessione ha già fermato il turno sul server (AbortAsync quando il suo token scade).
                return AgentTurnResult.Failed(AgentTurnOutcome.ProviderError,
                    MdExplorer.Features.Agents.AgentTurnLimits.Why($"opencode{(model == null ? "" : $" ({model})")}", idle: idle.IsCancellationRequested && !hard.IsCancellationRequested),
                    answer.ToString());
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                // The turn must end on THIS server before it goes away.
                using var grace = new CancellationTokenSource(TimeSpan.FromSeconds(10));
                try { await session.AbortAsync(grace.Token); } catch (Exception ex) { _logger.LogWarning(ex, "[AgentRun] interruzione opencode"); }
                throw;
            }
            catch (Exception ex)
            {
                return AgentTurnResult.Failed(AgentTurnOutcome.ProviderError,
                    $"opencode{(model == null ? "" : $" ({model})")}: {ex.Message}", answer.ToString());
            }
            return AgentTurnResult.Completed(answer.ToString());
        }
    }
}
