using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using MdExplorer.Features.Agents.Workflow.Scheduler;
using MdExplorer.Features.Services;
using Microsoft.Extensions.Logging;

namespace MdExplorer.Services.AgentRun
{
    /// <summary>Un ramo nell'elenco da cui scegliere il ramo di partenza di un giro.</summary>
    public sealed class BranchEntry
    {
        public string Name { get; init; }
        public string Parent { get; init; }
        public string Certainty { get; init; }
        public IReadOnlyList<string> Candidates { get; init; }
        public string Evidence { get; init; }
        /// <summary>Su origin: solo un ramo pubblicato può essere il ramo di partenza (F0).</summary>
        public bool Published { get; init; }
        public bool Current { get; init; }
        /// <summary>Dal registro di MDE, se c'è: che cosa è, chi l'ha creato e quando.</summary>
        public string Kind { get; init; }
        public string CreatedBy { get; init; }
        public DateTime? CreatedAt { get; init; }
    }

    public sealed class BranchFamilyView
    {
        /// <summary>Il ramo predefinito, come lo sa il repository in casa; null se non lo sa (allora niente si deduce dalla storia).</summary>
        public string Root { get; init; }
        public string Current { get; init; }
        public IReadOnlyList<BranchEntry> Branches { get; init; }
        /// <summary>Il registro dei rami non si è potuto leggere: l'elenco c'è, la parentela certa no, e si dice perché.</summary>
        public string LineageProblem { get; init; }
    }

    public interface IBranchFamilyService
    {
        /// <summary>
        /// I rami del progetto con la loro parentela (F2 del ramo del workflow). Sono quelli di origin e quelli solo in casa; non
        /// i rami degli agenti né il registro dei giri. Non va in rete per i rami: solo per allineare il registro di MDE.
        /// </summary>
        BranchFamilyView List(string projectPath);
    }

    public class BranchFamilyService : IBranchFamilyService
    {
        private static readonly Regex CreatedFrom = new(@"^branch: Created from (?<from>.+)$", RegexOptions.Compiled);

        private readonly IBranchLineage _lineage;
        private readonly ILogger<BranchFamilyService> _logger;
        /// <summary>La linea principale per punta: non cambia mai, quindi si legge una volta.</summary>
        private readonly ConcurrentDictionary<string, string[]> _chains = new(StringComparer.Ordinal);

        public BranchFamilyService(IBranchLineage lineage, ILogger<BranchFamilyService> logger)
        {
            _lineage = lineage;
            _logger = logger;
        }

        public BranchFamilyView List(string projectPath)
        {
            if (GitCli.Run(projectPath, "rev-parse", "--git-dir").Code != 0)
                throw new InvalidOperationException(UiText.Say("Il progetto non è un repository git.", "The project is not a git repository."));

            var remote = Refs(projectPath, "refs/remotes/origin/");
            var local = Refs(projectPath, "refs/heads/");
            var head = GitCli.Run(projectPath, "symbolic-ref", "--short", "-q", "HEAD");
            var current = head.Code == 0 ? head.Out.Trim() : null;
            var originHead = GitCli.Run(projectPath, "symbolic-ref", "--short", "-q", "refs/remotes/origin/HEAD");
            var root = originHead.Code == 0 ? originHead.Out.Trim().Substring("origin/".Length) : null;

            // Un ramo pubblicato si guarda com'è su origin; uno solo in casa com'è in casa.
            var tips = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var (name, sha) in remote) tips[name] = sha;
            foreach (var (name, sha) in local) tips.TryAdd(name, sha);
            if (root != null && !tips.ContainsKey(root)) root = null;

            var inputs = tips.OrderBy(t => t.Key, StringComparer.Ordinal)
                .Select(t => new BranchInput { Name = t.Key, Chain = Chain(projectPath, t.Value) }).ToList();

            IReadOnlyDictionary<string, BranchOrigin> certain = new Dictionary<string, BranchOrigin>();
            string problem = null;
            try { certain = _lineage.All(projectPath); }
            catch (InvalidOperationException ex)
            {
                problem = ex.Message;
                _logger.LogWarning(ex, "[Rami] {Project}: registro dei rami non letto", projectPath);
            }

            var reflog = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var (name, _) in local)
            {
                var first = GitCli.Run(projectPath, "reflog", "show", "--format=%gs", "refs/heads/" + name).Out
                    .Split('\n', StringSplitOptions.RemoveEmptyEntries).LastOrDefault()?.Trim();
                var m = first == null ? null : CreatedFrom.Match(first);
                if (m == null || !m.Success) continue;
                var from = m.Groups["from"].Value.Trim();
                if (from.StartsWith("origin/", StringComparison.Ordinal)) from = from.Substring("origin/".Length);
                if (tips.ContainsKey(from)) reflog[name] = from;   // «HEAD» o un commit non dicono il ramo
            }

            var nodes = BranchFamily.Build(inputs, root, certain, reflog);
            var remoteNames = remote.Select(r => r.Name).ToHashSet(StringComparer.Ordinal);
            return new BranchFamilyView
            {
                Root = root, Current = current, LineageProblem = problem,
                Branches = nodes.Select(n =>
                {
                    certain.TryGetValue(n.Name, out var o);
                    return new BranchEntry
                    {
                        Name = n.Name, Parent = n.Parent, Certainty = n.Certainty, Candidates = n.Candidates, Evidence = n.Evidence,
                        Published = remoteNames.Contains(n.Name), Current = n.Name == current,
                        Kind = o?.Kind, CreatedBy = o?.By, CreatedAt = o?.At,
                    };
                }).ToList(),
            };
        }

        /// <summary>I rami sotto un prefisso, senza i rami degli agenti, il registro dei giri e il puntatore HEAD.</summary>
        private static List<(string Name, string Sha)> Refs(string projectPath, string prefix)
        {
            var r = GitCli.Run(projectPath, "for-each-ref", "--format=%(refname) %(objectname)", prefix);
            var result = new List<(string, string)>();
            foreach (var line in r.Out.Split('\n', StringSplitOptions.RemoveEmptyEntries))
            {
                var space = line.LastIndexOf(' ');
                if (space < 0) continue;
                var name = line.Substring(prefix.Length, space - prefix.Length);
                if (name == "HEAD" || name.StartsWith("agent/", StringComparison.Ordinal) || name.StartsWith(RoundStore.Branch, StringComparison.Ordinal)) continue;
                result.Add((name, line.Substring(space + 1).Trim()));
            }
            return result;
        }

        private string[] Chain(string projectPath, string tip)
            => _chains.GetOrAdd(tip, t =>
            {
                var r = GitCli.Run(projectPath, "rev-list", "--first-parent", t);
                if (r.Code != 0) throw new InvalidOperationException($"git rev-list {t}: {r.Err.Trim()}");
                return r.Out.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim()).ToArray();
            });
    }
}
