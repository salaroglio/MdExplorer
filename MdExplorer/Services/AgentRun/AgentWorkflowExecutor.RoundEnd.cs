using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MdExplorer.Features.Agents;
using MdExplorer.Features.Agents.Workflow.Scheduler;
using Microsoft.Extensions.Logging;
using YamlDotNet.RepresentationModel;

namespace MdExplorer.Services.AgentRun
{
    /// <summary>Che cosa è un file della struttura di un workflow (D19 del ramo del workflow).</summary>
    public static class StructureKind
    {
        public const string Agent = "agent";
        public const string Skill = "skill";
        public const string Ownership = "ownership";
        public const string Workflow = "workflow";
        public const string AgentConfig = "config";
        public const string Instructions = "instructions";
        /// <summary>Un altro file, aggiunto a mano dalla persona.</summary>
        public const string Other = "other";
    }

    /// <summary>Un file della struttura del workflow cambiato nel ramo del giro rispetto al ramo in cui portarlo.</summary>
    public sealed class StructureFile
    {
        public string Path { get; init; }
        public string Kind { get; init; }
        /// <summary><c>added</c>, <c>modified</c> o <c>deleted</c> nel ramo del giro.</summary>
        public string Change { get; init; }
        /// <summary>Cambiato anche nel ramo in cui portarlo, dopo la nascita del giro: non si sovrascrive da solo.</summary>
        public bool ChangedInTarget { get; init; }
        /// <summary>La spunta proposta: tutti tranne le istruzioni generali e quelli cambiati anche nell'altro ramo.</summary>
        public bool Checked { get; init; }
    }

    public sealed class RoundStructure
    {
        public string Round { get; init; }
        public string Branch { get; init; }
        public string BaseBranch { get; init; }
        public string Target { get; init; }
        public IReadOnlyList<StructureFile> Files { get; init; } = Array.Empty<StructureFile>();
    }

    /// <summary>Un file scelto da portare. <see cref="Overwrite"/> serve per uno cambiato anche nell'altro ramo: la persona ha scelto la versione del giro.</summary>
    public sealed class StructureChoice
    {
        public string Path { get; set; }
        public bool Overwrite { get; set; }
    }

    public sealed class StructureCarried
    {
        public string Target { get; init; }
        public string Commit { get; init; }
        public IReadOnlyList<string> Files { get; init; } = Array.Empty<string>();
        /// <summary>Che cosa è successo alla cartella: aggiornata, o perché no; null se la cartella è su un altro ramo.</summary>
        public string Folder { get; init; }
    }

    public sealed class RoundBranchEnded
    {
        /// <summary><see cref="RoundEnding.Merged"/>, <see cref="RoundEnding.KeptAsProject"/>, o null se la fusione è in conflitto.</summary>
        public string How { get; init; }
        public string Branch { get; init; }
        public string Commit { get; init; }
        public IReadOnlyList<string> Conflicts { get; init; } = Array.Empty<string>();
        public string Folder { get; init; }
    }

    /// <summary>
    /// La fine del ramo di un giro (F5 del ramo del workflow, 06/12/2026): «Fondi nel ramo di partenza», «Tienilo come ramo di
    /// progetto», e «Porta la struttura del workflow» (D19) in un ramo scelto, solo i file che definiscono il workflow.
    /// </summary>
    public partial class AgentWorkflowExecutor
    {
        private static readonly string[] SkillFolders = { ".claude/skills/", ".github/skills/", ".opencode/skills/", ".codex/skills/" };
        private static readonly string[] InstructionFiles = { "CLAUDE.md", "AGENTS.md", ".github/copilot-instructions.md" };
        /// <summary>Le sezioni di <c>.development.yml</c> che riguardano gli agenti: solo queste viaggiano con la struttura.</summary>
        private static readonly string[] AgentSections = { "agentCity", "agentCards", "harness" };

        private static string Say(string it, string en) => MdExplorer.Features.Services.UiText.Say(it, en);

        /// <summary>Il giro con un ramo suo e non ancora finito; throws con il perché.</summary>
        private RoundState OwnBranchRound(string projectPath, string roundId)
        {
            if (!_store.IsAvailable(projectPath))
                throw new InvalidOperationException(Say("Il progetto non è un repository git: qui non ci sono giri.", "The project is not a git repository: there are no rounds here."));
            var round = RoundLedger.Load(_store.Root(projectPath), roundId);
            if (round.Header.BaseBranch == null)
                throw new InvalidOperationException(Say($"Il giro {roundId} non ha un ramo suo: il suo lavoro è già entrato in «{round.Header.Branch}».",
                                                        $"Round {roundId} has no branch of its own: its work already went into «{round.Header.Branch}»."));
            if (round.Ended != null)
                throw new InvalidOperationException(Say($"Il ramo del giro {roundId} è già finito: {(round.Ended.How == RoundEnding.Merged ? "fuso in" : "tenuto come")} «{round.Ended.Branch}».",
                                                        $"The branch of round {roundId} has already ended: {(round.Ended.How == RoundEnding.Merged ? "merged into" : "kept as")} «{round.Ended.Branch}»."));
            if (round.Cancelled != null)
                throw new InvalidOperationException(Say($"Il giro {roundId} è annullato: il suo ramo non c'è più.", $"Round {roundId} is cancelled: its branch is gone."));
            return round;
        }

        /// <summary>Scarica i rami da origin e ne dà le punte; throws con il perché.</summary>
        /// <summary>Si ferma con un messaggio chiaro se uno dei rami non è (più) su origin: senza, git direbbe solo «couldn't find remote ref».</summary>
        private static void RequireOnOrigin(string projectPath, string baseBranch, params string[] branches)
        {
            foreach (var b in branches.Where(b => !string.IsNullOrWhiteSpace(b)).Distinct())
            {
                var found = Git(projectPath, "ls-remote", "--heads", "origin", "refs/heads/" + b);
                if (found.Code != 0)
                    throw new InvalidOperationException(Say($"origin non risponde: {found.Err.Trim()}", $"origin does not answer: {found.Err.Trim()}"));
                if (found.Out.Trim().Length > 0) continue;
                if (b == baseBranch)
                    throw new InvalidOperationException(Say($"Il ramo di partenza del giro, «{b}», non è più su origin. Ricrealo e pubblicalo, oppure tieni il giro come ramo di progetto.",
                                                            $"The round's starting branch, «{b}», is no longer on origin. Create and publish it again, or keep the round as a project branch."));
                throw new InvalidOperationException(Say($"Il ramo «{b}» non è su origin: pubblicalo, oppure scegli un altro ramo.",
                                                        $"The branch «{b}» is not on origin: publish it, or choose another branch."));
            }
        }

        private static Dictionary<string, string> FetchTips(string projectPath, params string[] branches)
        {
            var args = new List<string> { "fetch", "--quiet", "origin" };
            args.AddRange(branches.Distinct().Select(b => "+refs/heads/" + b + ":refs/remotes/origin/" + b));
            var got = Git(projectPath, args.ToArray());
            if (got.Code != 0)
                throw new InvalidOperationException(Say($"I rami {string.Join(", ", branches.Select(b => "«" + b + "»"))} non si scaricano da origin: {got.Err.Trim()}",
                                                        $"The branches {string.Join(", ", branches.Select(b => "«" + b + "»"))} cannot be downloaded from origin: {got.Err.Trim()}"));
            return branches.Distinct().ToDictionary(b => b, b => Git(projectPath, "rev-parse", "--verify", "--quiet", "refs/remotes/origin/" + b + "^{commit}").Out.Trim());
        }

        /// <summary>L'oggetto di un file a un commit (null se lì non c'è).</summary>
        private static string BlobAt(string projectPath, string commit, string gitPath)
        {
            var r = Git(projectPath, "rev-parse", "--verify", "--quiet", commit + ":" + gitPath);
            return r.Code == 0 ? r.Out.Trim() : null;
        }

        private static string KindOf(string path, string ownershipDoc, IReadOnlyCollection<string> workflowDocs)
        {
            if (path.EndsWith(".agent.md", StringComparison.OrdinalIgnoreCase)) return StructureKind.Agent;
            foreach (var folder in SkillFolders)
                if (path.StartsWith(folder, StringComparison.Ordinal))
                {
                    var skill = path.Substring(folder.Length);
                    return skill.Contains('/') && !skill.StartsWith("mde-", StringComparison.Ordinal) ? StructureKind.Skill : null;
                }
            if (ownershipDoc != null && string.Equals(path, ownershipDoc, StringComparison.Ordinal)) return StructureKind.Ownership;
            if (path.EndsWith(".workflow.json", StringComparison.OrdinalIgnoreCase) || path.EndsWith(".workflow.md", StringComparison.OrdinalIgnoreCase)
                || workflowDocs.Contains(path)) return StructureKind.Workflow;
            if (path == MdExplorer.Features.Configuration.DevelopmentConfigText.FileName) return StructureKind.AgentConfig;
            if (InstructionFiles.Contains(path)) return StructureKind.Instructions;
            return null;
        }

        /// <summary>Le sezioni degli agenti di un <c>.development.yml</c>, in testo, per confrontarle.</summary>
        private static Dictionary<string, string> AgentSectionsOf(string yaml)
        {
            var result = new Dictionary<string, string>(StringComparer.Ordinal);
            var root = YamlRoot(yaml);
            if (root == null) return result;
            foreach (var key in AgentSections)
                if (root.Children.TryGetValue(new YamlScalarNode(key), out var node))
                    result[key] = MdExplorer.Features.Configuration.DevelopmentConfigText.Save(new YamlMappingNode { { key, node } });
            return result;
        }

        private static YamlMappingNode YamlRoot(string yaml)
        {
            if (string.IsNullOrWhiteSpace(yaml)) return null;
            var stream = new YamlStream();
            try { stream.Load(new StringReader(yaml)); }
            catch (YamlDotNet.Core.YamlException ex)
            {
                throw new InvalidOperationException(Say($".development.yml non si legge (riga {ex.Start.Line}): {ex.Message}", $".development.yml cannot be read (line {ex.Start.Line}): {ex.Message}"));
            }
            return stream.Documents.Count > 0 ? stream.Documents[0].RootNode as YamlMappingNode : null;
        }

        /// <summary>Il <c>.development.yml</c> del ramo di destinazione con le sezioni degli agenti prese dal ramo del giro.</summary>
        private static string WithAgentSections(string targetYaml, string roundYaml)
        {
            var target = YamlRoot(targetYaml) ?? new YamlMappingNode();
            var round = YamlRoot(roundYaml) ?? new YamlMappingNode();
            foreach (var key in AgentSections)
            {
                var k = new YamlScalarNode(key);
                if (round.Children.TryGetValue(k, out var node)) target.Children[k] = node;
                else target.Children.Remove(k);
            }
            return MdExplorer.Features.Configuration.DevelopmentConfigText.Save(target);
        }

        public RoundStructure Structure(string projectPath, string roundId, string target, IReadOnlyCollection<string> extra = null)
            => StructureAt(projectPath, roundId, target, extra, out _, out _, out _);

        private RoundStructure StructureAt(string projectPath, string roundId, string target, IReadOnlyCollection<string> extra,
            out string roundTip, out string targetTip, out string prefix)
        {
            var round = OwnBranchRound(projectPath, roundId);
            var branch = round.Header.Branch;
            var into = string.IsNullOrWhiteSpace(target) ? round.Header.BaseBranch : target.Trim();
            if (into == branch)
                throw new InvalidOperationException(Say("Il ramo in cui portare la struttura è il ramo del giro stesso: scegline un altro.", "The branch to bring the structure into is the round branch itself: choose another one."));
            RequireOnOrigin(projectPath, round.Header.BaseBranch, into);
            var structure = StructureBetween(projectPath, branch, into, extra, out roundTip, out targetTip, out prefix);
            return new RoundStructure { Round = roundId, Branch = branch, BaseBranch = round.Header.BaseBranch, Target = into, Files = structure.Files };
        }

        /// <summary>
        /// I file che definiscono il workflow cambiati in <paramref name="branch"/> rispetto alla base comune con
        /// <paramref name="into"/> e diversi da come sono in <paramref name="into"/> (D19). Vale per il ramo di un giro e per il ramo
        /// di una consegna (D18).
        /// </summary>
        private RoundStructure StructureBetween(string projectPath, string branch, string into, IReadOnlyCollection<string> extra,
            out string roundTip, out string targetTip, out string prefix)
        {
            var tips = FetchTips(projectPath, branch, into);
            roundTip = tips[branch];
            targetTip = tips[into];
            if (roundTip.Length == 0) throw new InvalidOperationException(Say($"Il ramo «{branch}» non c'è su origin.", $"The branch «{branch}» is not on origin."));
            if (targetTip.Length == 0) throw new InvalidOperationException(Say($"Il ramo «{into}» non c'è su origin: pubblicalo dalla barra di git e riprova.", $"The branch «{into}» is not on origin: publish it from the git bar and try again."));
            prefix = Git(projectPath, "rev-parse", "--show-prefix").Out.Trim();
            var mergeBase = Git(projectPath, "merge-base", roundTip, targetTip).Out.Trim();
            if (mergeBase.Length == 0)
                throw new InvalidOperationException(Say($"«{branch}» e «{into}» non hanno una storia in comune.", $"«{branch}» and «{into}» have no history in common."));

            var files = MdExplorer.Features.Agents.Workflow.ProjectFiles.AtCommit(projectPath, roundTip, branch);
            var city = _metadata.AgentCityFromText(files.ReadText(MdExplorer.Features.Configuration.DevelopmentConfigText.FileName));
            var workflowDocs = (city?.WorkflowDocs ?? new List<string>()).ToHashSet(StringComparer.Ordinal);
            var diff = Git(projectPath, "diff", "--name-only", "-z", "--no-renames", mergeBase, roundTip, "--", ".");
            if (diff.Code != 0) throw new InvalidOperationException(Say($"Le differenze del giro non si leggono: {diff.Err.Trim()}", $"The round's differences cannot be read: {diff.Err.Trim()}"));
            var asked = (extra ?? Array.Empty<string>()).Select(p => p.Replace('\\', '/').TrimStart('/')).ToHashSet(StringComparer.Ordinal);
            var result = new List<StructureFile>();
            foreach (var gitPath in diff.Out.Split('\0', StringSplitOptions.RemoveEmptyEntries))
            {
                if (!gitPath.StartsWith(prefix, StringComparison.Ordinal)) continue;
                var path = gitPath.Substring(prefix.Length);
                var kind = KindOf(path, city?.OwnershipDoc, workflowDocs) ?? (asked.Contains(path) ? StructureKind.Other : null);
                if (kind == null) continue;
                var inRound = BlobAt(projectPath, roundTip, gitPath);
                var inTarget = BlobAt(projectPath, targetTip, gitPath);
                var atBase = BlobAt(projectPath, mergeBase, gitPath);
                if (kind == StructureKind.AgentConfig)
                {
                    // Solo le sezioni degli agenti: se sono già uguali, il resto del file non c'entra.
                    var roundSections = AgentSectionsOf(files.ReadText(path));
                    var targetSections = AgentSectionsOf(Git(projectPath, "cat-file", "blob", targetTip + ":" + gitPath).Out);
                    var baseSections = atBase == null ? new Dictionary<string, string>() : AgentSectionsOf(Git(projectPath, "cat-file", "blob", atBase).Out);
                    bool Same(Dictionary<string, string> a, Dictionary<string, string> b) => a.Count == b.Count && a.All(kv => b.TryGetValue(kv.Key, out var v) && v == kv.Value);
                    if (Same(roundSections, targetSections)) continue;
                    var targetChanged = !Same(targetSections, baseSections);
                    result.Add(new StructureFile { Path = path, Kind = kind, Change = "modified", ChangedInTarget = targetChanged, Checked = !targetChanged });
                    continue;
                }
                if (inRound == inTarget) continue;   // già uguale nel ramo di destinazione
                var changedInTarget = inTarget != atBase;
                result.Add(new StructureFile
                {
                    Path = path, Kind = kind,
                    Change = atBase == null ? "added" : inRound == null ? "deleted" : "modified",
                    ChangedInTarget = changedInTarget,
                    Checked = kind != StructureKind.Instructions && !changedInTarget,
                });
            }
            var missing = asked.Where(p => result.All(f => f.Path != p)).ToList();
            if (missing.Count > 0)
                throw new InvalidOperationException(Say($"In «{branch}» non sono cambiati, rispetto a «{into}»: {string.Join(", ", missing)}.",
                                                        $"These did not change in «{branch}», compared with «{into}»: {string.Join(", ", missing)}."));
            var order = new[] { StructureKind.Agent, StructureKind.Skill, StructureKind.Ownership, StructureKind.Workflow, StructureKind.AgentConfig, StructureKind.Instructions, StructureKind.Other };
            return new RoundStructure
            {
                Branch = branch, Target = into,
                Files = result.OrderBy(f => Array.IndexOf(order, f.Kind)).ThenBy(f => f.Path, StringComparer.Ordinal).ToList(),
            };
        }

        public string StructureDiff(string projectPath, string roundId, string target, string path)
        {
            var clean = (path ?? "").Replace('\\', '/').TrimStart('/');
            var structure = StructureAt(projectPath, roundId, target, new[] { clean }, out var roundTip, out var targetTip, out var prefix);
            var diff = Git(projectPath, "diff", "--no-color", "--no-renames", targetTip, roundTip, "--", prefix + clean);
            if (diff.Code != 0) throw new InvalidOperationException(Say($"Le differenze di {clean} non si leggono: {diff.Err.Trim()}", $"The differences of {clean} cannot be read: {diff.Err.Trim()}"));
            return diff.Out;
        }

        public async Task<StructureCarried> CarryStructureAsync(string projectPath, string roundId, string target, IReadOnlyList<StructureChoice> choices, CancellationToken ct = default)
        {
            if (choices == null || choices.Count == 0)
                throw new InvalidOperationException(Say("Non hai scelto nessun file da portare.", "You have not chosen any file to bring."));
            var paths = choices.Select(c => (c.Path ?? "").Replace('\\', '/').TrimStart('/')).ToList();
            var structure = StructureAt(projectPath, roundId, target, paths, out var roundTip, out var targetTip, out var prefix);
            return await CarryBetweenAsync(projectPath, $"dal giro {roundId} ({structure.Branch})", structure, choices, paths, roundTip, targetTip, prefix, ct);
        }

        /// <summary>
        /// Porta in <c>structure.Target</c> i file scelti, presi come sono in <c>structure.Branch</c>: un commit a nome della persona
        /// costruito con un indice temporaneo, poi pubblicato.
        /// </summary>
        private async Task<StructureCarried> CarryBetweenAsync(string projectPath, string from, RoundStructure structure, IReadOnlyList<StructureChoice> choices,
            List<string> paths, string roundTip, string targetTip, string prefix, CancellationToken ct)
        {
            var byPath = structure.Files.ToDictionary(f => f.Path, StringComparer.Ordinal);
            var conflicted = choices.Where(c => byPath[(c.Path ?? "").Replace('\\', '/').TrimStart('/')].ChangedInTarget && !c.Overwrite)
                .Select(c => c.Path).ToList();
            if (conflicted.Count > 0)
                throw new InvalidOperationException(Say($"Questi file sono cambiati anche in «{structure.Target}»: scegli se usare la versione di «{structure.Branch}» o lasciare quella di «{structure.Target}»: {string.Join(", ", conflicted)}.",
                                                        $"These files also changed in «{structure.Target}»: choose whether to use the version in «{structure.Branch}» or keep the one in «{structure.Target}»: {string.Join(", ", conflicted)}."));

            var name = Git(projectPath, "config", "user.name").Out.Trim();
            var email = Git(projectPath, "config", "user.email").Out.Trim();
            if (email.Length == 0)
                throw new InvalidOperationException(Say("git non sa chi sei (user.email): impostalo, poi riprova.", "git does not know who you are (user.email): set it, then try again."));

            // Un indice temporaneo: il commit si costruisce senza toccare né la cartella né il suo indice.
            var index = Path.Combine(Path.GetTempPath(), "mde-struttura-" + Guid.NewGuid().ToString("N"));
            var env = new Dictionary<string, string>(AgentGitIdentity.EnvForPerson(name.Length > 0 ? name : email, email)) { ["GIT_INDEX_FILE"] = index };
            (int Code, string Out, string Err) G(string stdin, params string[] args) => GitCli.RunWith(projectPath, env, stdin, args);
            void Must((int Code, string Out, string Err) r, string what)
            {
                if (r.Code != 0) throw new InvalidOperationException(Say($"{what} non è riuscito: {r.Err.Trim()}", $"{what} failed: {r.Err.Trim()}"));
            }
            try
            {
                Must(G(null, "read-tree", targetTip), "read-tree");
                foreach (var path in paths)
                {
                    var file = byPath[path];
                    var gitPath = prefix + path;
                    if (file.Kind == StructureKind.AgentConfig)
                    {
                        var merged = WithAgentSections(Git(projectPath, "cat-file", "blob", targetTip + ":" + gitPath).Out, Git(projectPath, "cat-file", "blob", roundTip + ":" + gitPath).Out);
                        var blob = G(merged, "hash-object", "-w", "--stdin");
                        Must(blob, "hash-object");
                        Must(G(null, "update-index", "--add", "--cacheinfo", "100644," + blob.Out.Trim() + "," + gitPath), "update-index");
                    }
                    else if (file.Change == "deleted")
                        Must(G(null, "update-index", "--force-remove", "--", gitPath), "update-index");
                    else
                    {
                        // «100644 blob <oggetto>\t<percorso>»
                        var entry = Git(projectPath, "ls-tree", roundTip, "--", gitPath).Out.Trim();
                        var parts = entry.Split('\t')[0].Split(' ');
                        Must(G(null, "update-index", "--add", "--cacheinfo", parts[0] + "," + parts[2] + "," + gitPath), "update-index");
                    }
                }
                var tree = G(null, "write-tree");
                Must(tree, "write-tree");
                var message = $"struttura del workflow {from}: {paths.Count} file";
                var commit = G(null, "commit-tree", tree.Out.Trim(), "-p", targetTip, "-m", message);
                Must(commit, "commit-tree");
                var sha = commit.Out.Trim();
                var push = Git(projectPath, "push", "origin", sha + ":refs/heads/" + structure.Target);
                if (push.Code != 0)
                    throw new InvalidOperationException(Say($"Il commit non si pubblica su «{structure.Target}» (qualcuno ha pubblicato nel frattempo? riprova): {push.Err.Trim()}",
                                                            $"The commit cannot be published on «{structure.Target}» (did someone publish meanwhile? try again): {push.Err.Trim()}"));
                Git(projectPath, "update-ref", "refs/remotes/origin/" + structure.Target, sha);
                _logger.LogInformation("[Workflow] struttura {From} portata in {Target} ({Commit}): {Files}", from, structure.Target, sha, string.Join(", ", paths));
                return new StructureCarried { Target = structure.Target, Commit = sha, Files = paths, Folder = await FolderNoteAsync(projectPath, structure.Target, ct) };
            }
            finally
            {
                try { File.Delete(index); } catch (IOException) { }
            }
        }

        /// <summary>D11: la cartella sul ramo appena aggiornato va avanti da sola; il perché se non può.</summary>
        private async Task<string> FolderNoteAsync(string projectPath, string branch, CancellationToken ct)
        {
            var update = await _worktrees.FastForwardProjectAsync(projectPath, branch, ct);
            // D20: nel ramo di un giro va avanti la sua copia.
            if (!update.SameBranch && RoundCopyOfBranch(projectPath, branch) is { } copy)
                update = await _worktrees.FastForwardProjectAsync(copy, branch, ct);
            if (!update.SameBranch) return null;
            return update.Done
                ? Say("La tua cartella è aggiornata.", "Your folder is up to date.")
                : Say($"La tua cartella non è aggiornata: {update.Problem}", $"Your folder is not up to date: {update.Problem}");
        }

        /// <summary>Il giro è concluso o fermo: il suo ramo si può fondere o tenere.</summary>
        private void RequireRoundOver(string projectPath, string roundId)
        {
            var summary = Rounds(projectPath).FirstOrDefault(r => r.Id == roundId);
            if (summary != null && !summary.Finished && !summary.Stopped)
                throw new InvalidOperationException(Say($"Il giro è ancora in corso ({summary.StepsDone} su {summary.StepsTotal} passi): il suo ramo si fonde o si tiene quando è concluso o fermo.",
                                                        $"The round is still in progress ({summary.StepsDone} of {summary.StepsTotal} steps): its branch is merged or kept once it is finished or stopped."));
        }

        public async Task<RoundBranchEnded> MergeRoundAsync(string projectPath, string roundId, CancellationToken ct = default)
        {
            var round = OwnBranchRound(projectPath, roundId);
            RequireRoundOver(projectPath, roundId);
            var branch = round.Header.Branch;
            var into = round.Header.BaseBranch;
            RequireRoundCopySaved(projectPath, roundId, branch);
            RequireOnOrigin(projectPath, into, into);
            var merge = await _worktrees.MergeBranchOnOriginAsync(projectPath, branch, into, $"Merge del giro {roundId} ({branch}) in {into}", ct);
            if (merge.Outcome == DeliverableMergeOutcome.Conflict)
                return new RoundBranchEnded { Branch = into, Conflicts = merge.Conflicts ?? Array.Empty<string>() };
            if (merge.Outcome != DeliverableMergeOutcome.Merged)
                throw new InvalidOperationException(Say($"Il ramo del giro non si fonde in «{into}»: {merge.Error}", $"The round branch cannot be merged into «{into}»: {merge.Error}"));
            Ended(projectPath, roundId, new RoundEnding { At = DateTime.UtcNow, By = Me(projectPath), How = RoundEnding.Merged, Branch = into, Commit = merge.Commit });
            DeleteRoundBranch(projectPath, roundId, branch);
            RemoveRoundCopy(projectPath, roundId, branch);
            return new RoundBranchEnded { How = RoundEnding.Merged, Branch = into, Commit = merge.Commit, Folder = await FolderNoteAsync(projectPath, into, ct) };
        }

        public RoundBranchEnded KeepAsProject(string projectPath, string roundId, string name)
        {
            var round = OwnBranchRound(projectPath, roundId);
            RequireRoundOver(projectPath, roundId);
            var branch = round.Header.Branch;
            RequireRoundCopySaved(projectPath, roundId, branch);
            var project = (name ?? "").Trim();
            if (project.Length == 0 || Git(projectPath, "check-ref-format", "--branch", project).Code != 0)
                throw new InvalidOperationException(Say($"«{project}» non va bene come nome di un ramo.", $"«{project}» is not a valid branch name."));
            var existing = Git(projectPath, "ls-remote", "--heads", "origin", "refs/heads/" + project);
            if (existing.Code != 0) throw new InvalidOperationException(Say($"origin non risponde: {existing.Err.Trim()}", $"origin does not answer: {existing.Err.Trim()}"));
            if (existing.Out.Trim().Length > 0)
                throw new InvalidOperationException(Say($"Su origin c'è già un ramo «{project}»: scegli un altro nome.", $"There is already a branch «{project}» on origin: choose another name."));
            var tip = FetchTips(projectPath, branch)[branch];
            var push = Git(projectPath, "push", "origin", tip + ":refs/heads/" + project);
            if (push.Code != 0) throw new InvalidOperationException(Say($"Il ramo «{project}» non si pubblica: {push.Err.Trim()}", $"The branch «{project}» cannot be published: {push.Err.Trim()}"));
            Git(projectPath, "update-ref", "refs/remotes/origin/" + project, tip);
            // La parentela: nasce dal ramo di partenza del giro, al commit da cui era nato il ramo del giro.
            _lineage.All(projectPath).TryGetValue(branch, out var born);
            var lineageProblem = _lineage.Record(projectPath, project, round.Header.BaseBranch, born?.Commit ?? tip, BranchKind.Project, roundId);
            if (lineageProblem != null) _logger.LogWarning("[Workflow] giro {Round}: l'origine di {Project} non è registrata: {Problem}", roundId, project, lineageProblem);
            Ended(projectPath, roundId, new RoundEnding { At = DateTime.UtcNow, By = Me(projectPath), How = RoundEnding.KeptAsProject, Branch = project, Commit = tip });
            DeleteRoundBranch(projectPath, roundId, branch);
            RemoveRoundCopy(projectPath, roundId, branch);
            return new RoundBranchEnded { How = RoundEnding.KeptAsProject, Branch = project, Commit = tip };
        }

        private void Ended(string projectPath, string roundId, RoundEnding ending) => Locked(projectPath, () =>
        {
            RoundLedger.End(_store.Root(projectPath), roundId, ending);
            CommitAndPublish(projectPath, roundId, $"giro {roundId}: ramo {(ending.How == RoundEnding.Merged ? "fuso in" : "tenuto come")} {ending.Branch}");
        });

        /// <summary>
        /// Toglie il ramo del giro da origin e da questo computer, con la copia di sicurezza delle modifiche spostate all'avvio.
        /// Null se tolto; altrimenti che cosa non è andato.
        /// </summary>
        private string DeleteRoundBranch(string projectPath, string roundId, string branch)
        {
            var deleted = Git(projectPath, "push", "origin", "--delete", branch);
            Git(projectPath, "update-ref", "-d", "refs/remotes/origin/" + branch);
            Git(projectPath, "update-ref", "-d", MovedRefPrefix + roundId);
            if (deleted.Code == 0) return null;
            _logger.LogWarning("[Workflow] giro {Round}: il ramo {Branch} non si cancella da origin: {Err}", roundId, branch, deleted.Err.Trim());
            return deleted.Err.Trim();
        }
    }
}
