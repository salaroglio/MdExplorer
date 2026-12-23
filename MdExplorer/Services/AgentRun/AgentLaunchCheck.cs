using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MdExplorer.Abstractions.DB;
using MdExplorer.Features.Agents;
using MdExplorer.Features.Execution;
using MdExplorer.Features.Services;
using MdExplorer.Features.Services.AI.AgenticEnvironments;
using MdExplorer.Services.AgentRegistry;
using MdExplorer.Utilities;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace MdExplorer.Services.AgentRun
{
    /// <summary>Che cosa sta per partire. Senza <see cref="Prompt"/> è una risposta o uno step: niente parametri da guardare.</summary>
    public sealed record AgentLaunchPlan(string ProjectPath, string AgentFilePath, string AgentName, bool Isolated, bool Manual,
        string RoundId = null, string Prompt = null, IReadOnlyDictionary<string, string> Values = null, string Engine = null);

    /// <summary>Un ostacolo trovato prima del lancio. <see cref="Stops"/> = l'agente non partirebbe; altrimenti partirebbe male.</summary>
    public sealed record AgentLaunchProblem(string Code, bool Stops, string Text);

    public interface IAgentLaunchCheck
    {
        Task<IReadOnlyList<AgentLaunchProblem>> CheckAsync(AgentLaunchPlan plan, CancellationToken ct = default);
    }

    /// <summary>
    /// I controlli di Brigitte (23/12/2026): prima che un agente parta, ciò che lo fermerebbe o gli nasconderebbe i documenti.
    /// Regole fisse, nessun motore interpellato. I file non salvati li dice <c>AgentWorkspace/project-pending</c>.
    /// </summary>
    public sealed class AgentLaunchCheck : IAgentLaunchCheck
    {
        /// <summary>Oltre, il controllo non sa rispondere: tace, e il lancio non aspetta.</summary>
        private static readonly TimeSpan EngineTimeout = TimeSpan.FromSeconds(8);
        private static readonly TimeSpan EngineOkFor = TimeSpan.FromMinutes(10);
        private static readonly ConcurrentDictionary<string, DateTime> EngineOk = new();

        private readonly IServiceScopeFactory _scopes;
        private readonly IAgentWorktreeManager _worktree;
        private readonly IAgentWakeGuard _owner;
        private readonly IAgentRunJobService _jobs;
        private readonly IAgentRegistryService _registry;
        private readonly IEnumerable<IAgenticEnvironmentCheck> _engines;
        private readonly ILogger<AgentLaunchCheck> _logger;

        public AgentLaunchCheck(IServiceScopeFactory scopes, IAgentWorktreeManager worktree, IAgentWakeGuard owner, IAgentRunJobService jobs,
            IAgentRegistryService registry, IEnumerable<IAgenticEnvironmentCheck> engines, ILogger<AgentLaunchCheck> logger)
        {
            _scopes = scopes;
            _worktree = worktree;
            _owner = owner;
            _jobs = jobs;
            _registry = registry;
            _engines = engines;
            _logger = logger;
        }

        public async Task<IReadOnlyList<AgentLaunchProblem>> CheckAsync(AgentLaunchPlan plan, CancellationToken ct = default)
        {
            var entry = _registry.GetCatalog(plan.ProjectPath).FirstOrDefault(e => e.IsCitizen
                && (string.IsNullOrEmpty(plan.AgentFilePath) ? string.Equals(e.Name, plan.AgentName, StringComparison.OrdinalIgnoreCase)
                    : AgentPathComparer.Equals(e.AgentFilePath, plan.AgentFilePath)));
            var file = string.IsNullOrEmpty(plan.AgentFilePath) ? entry?.AgentFilePath : plan.AgentFilePath;
            var owner = entry == null ? null : _owner.Check(plan.ProjectPath, entry.Name);
            var elsewhere = owner is { CanWorkHere: false };
            // Una risposta a un agente che lavora sul computer di un altro: qui non parte niente, non c'è niente da controllare.
            if (elsewhere && !plan.Manual) return Array.Empty<AgentLaunchProblem>();

            var found = await Task.WhenAll(
                Guarded("owner", () => Task.FromResult(elsewhere
                    ? One("owner", true, owner.Explain(UiText.Current)) : None)),
                Guarded("running", () => Task.FromResult(plan.Manual && file != null && _jobs.IsRunning(file)
                    ? One("running", true, UiText.Say("L'agente sta già lavorando: può partire di nuovo solo quando ha finito.",
                                                      "The agent is already working: it can start again only when it has finished.")) : None)),
                Guarded("card", () => Task.FromResult(Card(plan.ProjectPath, file))),
                Guarded("documents", () => DocumentsAsync(plan, ct)),
                Guarded("git", () => plan.Isolated ? GitAsync(plan, ct) : Task.FromResult(None)),
                Guarded("engine", () => EngineAsync(plan, file, ct)));
            return found.SelectMany(x => x).ToList();
        }

        private static readonly IReadOnlyList<AgentLaunchProblem> None = Array.Empty<AgentLaunchProblem>();
        private static IReadOnlyList<AgentLaunchProblem> One(string code, bool stops, string text) => new[] { new AgentLaunchProblem(code, stops, text) };

        /// <summary>Un controllo che si rompe non ferma il lancio, ma non passa per «tutto a posto».</summary>
        private async Task<IReadOnlyList<AgentLaunchProblem>> Guarded(string code, Func<Task<IReadOnlyList<AgentLaunchProblem>>> check)
        {
            try { return await check(); }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex)
            {
                _logger.LogError(ex, "[LaunchCheck] controllo '{Code}' non riuscito", code);
                return One(code, false, UiText.Say($"Un controllo non è riuscito: {ex.Message}", $"A check could not be done: {ex.Message}"));
            }
        }

        private IReadOnlyList<AgentLaunchProblem> Card(string projectPath, string file)
        {
            if (file == null || !File.Exists(file)) return None;
            bool strict;
            using (var scope = _scopes.CreateScope())
                strict = scope.ServiceProvider.GetService<IProjectMetadataService>()?.GetAgentCards(projectPath)?.RequireToolsAndRuntime == true;
            var error = MdExplorer.Features.Agents.AgentCardRules.LaunchError(
                new MdExplorer.Features.Yaml.YamlAgentCardParser().GetDescriptor(File.ReadAllText(file)), Path.GetFileName(file), strict);
            return error == null ? None : One("card", true, error);
        }

        /// <summary>I documenti scelti come parametri: esistono, stanno nel progetto, e git li porta nella copia dell'agente.</summary>
        private async Task<IReadOnlyList<AgentLaunchProblem>> DocumentsAsync(AgentLaunchPlan plan, CancellationToken ct)
        {
            if (string.IsNullOrWhiteSpace(plan.Prompt) || plan.Values == null) return None;
            var problems = new List<AgentLaunchProblem>();
            foreach (var p in ParameterExtractor.Extract(plan.Prompt, "markdown").Where(p => p.DeclaredType is "file" or "files" or "dir" || p.Picker is "file" or "dir"))
            {
                if (!plan.Values.TryGetValue(p.Name, out var value) || string.IsNullOrWhiteSpace(value)) continue;
                foreach (var raw in value.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                {
                    var path = AgentPromptPaths.RelativeToProject(raw, plan.ProjectPath);
                    // Una radice esterna (@alias/…) la risolve MDE, non il disco del progetto.
                    if (path.StartsWith('@')) continue;
                    if (Path.IsPathRooted(path) || path.Replace('\\', '/').Split('/').Contains(".."))
                    {
                        problems.Add(new("outside", false, UiText.Say($"«{raw}» sta fuori dal progetto: l'agente potrebbe non poterlo leggere.",
                                                                      $"«{raw}» is outside the project: the agent may not be able to read it.")));
                        continue;
                    }
                    var full = Path.Combine(plan.ProjectPath, path);
                    if (!File.Exists(full) && !Directory.Exists(full))
                        problems.Add(new("missing", false, UiText.Say($"«{path}» non c'è nel ramo su cui si trova il progetto.",
                                                                      $"«{path}» is not in the branch the project is on.")));
                    else if (plan.Isolated && await _worktree.IsIgnoredAsync(plan.ProjectPath, path, ct))
                        problems.Add(new("ignored", false, UiText.Say($"«{path}» è escluso da git (.gitignore): nella copia dell'agente non c'è.",
                                                                      $"«{path}» is excluded from git (.gitignore): it is not in the agent's copy.")));
                }
            }
            return problems;
        }

        private async Task<IReadOnlyList<AgentLaunchProblem>> GitAsync(AgentLaunchPlan plan, CancellationToken ct)
        {
            // Uno step di un giro parte dal ramo del giro, che MDE pubblica da sé: del ramo del progetto non importa.
            string branch = null;
            if (string.IsNullOrEmpty(plan.RoundId))
            {
                branch = await _worktree.CurrentBranchAsync(plan.ProjectPath, ct);
                if (branch == null)
                    return One("detached", true, UiText.Say("Il progetto non è su un ramo: non si sa dove portare il lavoro dell'agente. Passare a un ramo.",
                                                            "The project is not on a branch: there is nowhere to bring the agent's work. Switch to a branch."));
            }
            var (reachable, published, detail) = await _worktree.OriginStateAsync(plan.ProjectPath, branch, ct);
            if (!reachable)
                return One("origin", true, UiText.Say($"Il repository remoto non risponde ({detail}). Controllare rete, VPN e accesso.",
                                                      $"The remote repository does not answer ({detail}). Check network, VPN and sign-in."));
            return published ? None : One("unpublished", true, UiText.Say(
                $"Il ramo «{branch}» non è pubblicato: la copia dell'agente parte da lì. Pubblicarlo dalla barra di git.",
                $"The branch «{branch}» is not published: the agent's copy starts from there. Publish it from the git bar."));
        }

        private async Task<IReadOnlyList<AgentLaunchProblem>> EngineAsync(AgentLaunchPlan plan, string file, CancellationToken ct)
        {
            if (file == null || !File.Exists(file)) return None;
            var (provider, model) = AgentRunJobService.RequestedEngine(new AgentRunRequestModel { Engine = plan.Engine }, await File.ReadAllTextAsync(file, ct));
            MarkAgentEngine projectEngine; string projectModel;
            using (var scope = _scopes.CreateScope())
                (projectEngine, projectModel) = MdExplorer.Service.ProjectsManager.ProjectEngine(scope.ServiceProvider.GetService<IUserSettingsDB>(), plan.ProjectPath);
            var choice = AgentEngineChoice.Resolve(provider, model, projectEngine, projectModel, out var error);
            if (choice == null) return One("engine", true, error);

            var id = MarkAgentEngines.IdOf(choice.Engine);
            var check = _engines.FirstOrDefault(e => string.Equals(e.Id, id, StringComparison.OrdinalIgnoreCase))
                ?? throw new InvalidOperationException($"nessun controllo per il motore '{id}'");
            if (check.ResolvePath() == null)
                return One("engine", true, UiText.Say($"Il motore {choice.Label} non è installato su questo computer.", $"The engine {choice.Label} is not installed on this computer."));
            if (EngineOk.TryGetValue(id, out var at) && DateTime.UtcNow - at < EngineOkFor) return None;
            try
            {
                using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
                limit.CancelAfter(EngineTimeout);
                var state = await check.CheckUsableAsync(limit.Token).WaitAsync(EngineTimeout, ct);
                if (!state.Usable) return state.Reason == AgenticEnvironmentReasons.Timeout ? None : One("engine", false, state.Detail);
                EngineOk[id] = DateTime.UtcNow;
            }
            catch (Exception ex) when (ex is TimeoutException || (ex is OperationCanceledException && !ct.IsCancellationRequested))
            {
                _logger.LogWarning("[LaunchCheck] motore '{Engine}': nessuna risposta in {Seconds}s, stato non noto", id, EngineTimeout.TotalSeconds);
            }
            return None;
        }
    }
}
