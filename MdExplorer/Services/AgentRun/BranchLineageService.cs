using System;
using System.Collections.Generic;
using MdExplorer.Features.Agents.Workflow.Scheduler;
using MdExplorer.Features.Services;
using Microsoft.Extensions.Logging;

namespace MdExplorer.Services.AgentRun
{
    /// <summary>
    /// Il registro della parentela dei rami (sprint 2026-12-04-Ramo-Del-Workflow, F1), sul ramo <c>mde/giri</c> accanto ai
    /// giri: chi crea un ramo ne scrive l'origine e la pubblica, chi elenca i rami la legge (F2).
    /// </summary>
    public interface IBranchLineage
    {
        /// <summary>
        /// Registra che <paramref name="branch"/> è nato da <paramref name="from"/> (null se da un commit fuori da ogni ramo)
        /// al commit <paramref name="commit"/>. Null se registrato e pubblicato; altrimenti che cosa non è andato, da dire.
        /// </summary>
        string Record(string projectPath, string branch, string from, string commit, string kind, string roundId = null);

        /// <summary>Le origini registrate, allineate con origin prima di leggerle.</summary>
        IReadOnlyDictionary<string, BranchOrigin> All(string projectPath);
    }

    public class BranchLineageService : IBranchLineage
    {
        private readonly IRoundStore _store;
        private readonly MdExplorer.Services.Federation.IEffectiveOwnerIdentity _identity;
        private readonly ILogger<BranchLineageService> _logger;

        public BranchLineageService(IRoundStore store, MdExplorer.Services.Federation.IEffectiveOwnerIdentity identity,
            ILogger<BranchLineageService> logger)
        {
            _store = store;
            _identity = identity;
            _logger = logger;
        }

        public string Record(string projectPath, string branch, string from, string commit, string kind, string roundId = null)
        {
            if (!_store.IsAvailable(projectPath))
                return UiText.Say("il progetto non è un repository git.", "the project is not a git repository.");
            string by;
            try { by = _identity.ResolveEmail(projectPath); }
            catch (Exception ex) { by = null; _logger.LogWarning(ex, "[Rami] chi crea il ramo {Branch} non si sa", branch); }
            var origin = new BranchOrigin
            {
                Branch = branch, From = string.IsNullOrWhiteSpace(from) ? null : from.Trim(), Commit = commit?.Trim(),
                By = by, At = DateTime.UtcNow, Kind = kind, Round = roundId,
            };
            try
            {
                var problem = _store.Exclusive(projectPath, () =>
                {
                    BranchLineage.Write(_store.Root(projectPath), origin);
                    return _store.PublishPath(projectPath, BranchLineage.RelativePath(branch),
                        $"ramo {branch}: nato da {origin.From ?? origin.Commit} ({kind})");
                });
                if (problem == null)
                    _logger.LogInformation("[Rami] {Project}: {Branch} nato da {From} ({Kind}) registrato", projectPath, branch, origin.From ?? origin.Commit, kind);
                else
                    _logger.LogWarning("[Rami] {Project}: origine di {Branch} non pubblicata: {Problem}", projectPath, branch, problem);
                return problem;
            }
            catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or System.IO.IOException)
            {
                _logger.LogError(ex, "[Rami] {Project}: origine di {Branch} non registrata", projectPath, branch);
                return ex.Message;
            }
        }

        public IReadOnlyDictionary<string, BranchOrigin> All(string projectPath)
        {
            if (!_store.IsAvailable(projectPath)) return new Dictionary<string, BranchOrigin>();
            _store.Refresh(projectPath, work => _store.Exclusive(projectPath, () => { work(); return 0; }));
            return _store.Exclusive(projectPath, () => BranchLineage.LoadAll(_store.Root(projectPath)));
        }
    }
}
