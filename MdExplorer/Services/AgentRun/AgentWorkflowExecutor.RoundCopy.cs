using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MdExplorer.Features.Agents.Workflow.Scheduler;
using Microsoft.Extensions.Logging;

namespace MdExplorer.Services.AgentRun
{
    /// <summary>La copia di un giro con il suo ramo: dove sta, su quale ramo, che titolo ha il giro.</summary>
    public sealed class RoundCopy
    {
        public string RoundId { get; init; }
        public string Title { get; init; }
        public string Branch { get; init; }
        public string Path { get; init; }
    }

    /// <summary>
    /// D20 (sprint 2026-12-04-Ramo-Del-Workflow, F4b): ogni giro con il suo ramo ha una sua copia, <c>.worktrees/giro-&lt;id&gt;</c>,
    /// come quella di un agente. La persona ci lavora (la finestra di MDE la punta come la copia di un agente), il passo di una
    /// persona si chiude da lì, e la cartella del progetto resta sul suo ramo. Più giri insieme hanno ognuno la sua copia.
    /// </summary>
    public partial class AgentWorkflowExecutor
    {
        /// <summary>Il nome della cartella della copia di un giro, dentro <c>.worktrees</c>.</summary>
        public const string RoundCopyFolderPrefix = "giro-";

        public static string RoundCopyPath(string projectPath, string roundId)
            => System.IO.Path.Combine(projectPath ?? "", MdExplorer.Service.Services.FoldersIgnoreService.AgentWorktreesFolder, RoundCopyFolderPrefix + roundId);

        /// <summary>La copia del giro il cui ramo è <paramref name="branch"/>, se c'è su questo computer; altrimenti null.</summary>
        public static string RoundCopyOfBranch(string projectPath, string branch)
        {
            // Il nome del ramo non dice più il giro (16/12/2026: workflow/<workflow>/<ultimo pezzo>): lo dice la cartella in cui
            // git tiene aperto il ramo, se è la copia di un giro.
            if (string.IsNullOrWhiteSpace(branch)) return null;
            var list = Git(projectPath, "worktree", "list", "--porcelain");
            if (list.Code != 0) return null;
            var open = MdExplorer.Services.Git.WorktreeBranches.OpenElsewhere(list.Out, projectPath);
            if (open.TryGetValue(branch, out var path) && MdExplorer.Services.Git.WorktreeBranches.RoundOfCopy(projectPath, path) != null && Directory.Exists(path)) return path;
            // I rami dei giri di prima del 16/12/2026 si chiamano workflow/<id del giro>: la loro copia si ritrova dal nome, anche
            // se in questo momento non tiene aperto il ramo.
            if (!branch.StartsWith(RoundBranchPrefix, StringComparison.Ordinal) || branch.IndexOf('/', RoundBranchPrefix.Length) >= 0) return null;
            var old = RoundCopyPath(projectPath, branch.Substring(RoundBranchPrefix.Length));
            return Directory.Exists(old) ? old : null;
        }

        /// <summary>
        /// Il giro in cui si può entrare: ha un ramo suo, non è finito né annullato. Throws con il perché (chi è altrove lo legge
        /// sul pulsante «Entra nel giro»).
        /// </summary>
        public RoundCopy RoundToEnter(string projectPath, string roundId)
        {
            if (!_store.IsAvailable(projectPath))
                throw new InvalidOperationException(Say("Il progetto non è un repository git: qui non ci sono giri.", "The project is not a git repository: there are no rounds here."));
            RoundState round;
            try { round = RoundLedger.Load(_store.Root(projectPath), roundId); }
            catch (ArgumentException) { round = null; }
            if (round?.Header == null)
                throw new InvalidOperationException(Say($"Il giro '{roundId}' non c'è nel registro di questo progetto.", $"Round '{roundId}' is not in this project's ledger."));
            if (round.Header.BaseBranch == null)
                throw new InvalidOperationException(Say($"Il giro {roundId} non ha un ramo suo: lavora nel ramo «{round.Header.Branch}», cioè nella tua cartella.",
                                                        $"Round {roundId} has no branch of its own: it works in the branch «{round.Header.Branch}», that is in your folder."));
            if (round.Cancelled != null)
                throw new InvalidOperationException(Say($"Il giro {roundId} è annullato: non ha più una copia.", $"Round {roundId} is cancelled: it no longer has a copy."));
            if (round.Ended != null)
                throw new InvalidOperationException(Say($"Il ramo del giro {roundId} è già finito ({(round.Ended.How == RoundEnding.Merged ? "fuso in" : "tenuto come")} «{round.Ended.Branch}»): non ha più una copia.",
                                                        $"The branch of round {roundId} has already ended ({(round.Ended.How == RoundEnding.Merged ? "merged into" : "kept as")} «{round.Ended.Branch}»): it no longer has a copy."));
            var title = Rounds(projectPath).FirstOrDefault(r => r.Id == roundId)?.Title ?? roundId;
            return new RoundCopy { RoundId = roundId, Title = title, Branch = round.Header.Branch, Path = RoundCopyPath(projectPath, roundId) };
        }

        /// <summary>
        /// Crea la copia del giro, se su questo computer non c'è ancora, dal ramo del giro com'è su origin; se c'è, la lascia com'è
        /// (il lavoro in corso della persona resta). Throws con il perché.
        /// </summary>
        public RoundCopy EnsureRoundCopy(string projectPath, string roundId)
        {
            var copy = RoundToEnter(projectPath, roundId);
            var path = copy.Path;
            if (Directory.Exists(path))
            {
                if (Git(path, "rev-parse", "--is-inside-work-tree").Code == 0)
                {
                    var on = Git(path, "symbolic-ref", "--short", "-q", "HEAD").Out.Trim();
                    if (!string.Equals(on, copy.Branch, StringComparison.Ordinal))
                        throw new InvalidOperationException(Say($"La copia del giro ({path}) è sul ramo «{on}», non su «{copy.Branch}»: rimettila sul ramo del giro dalla barra di git.",
                                                                $"The round copy ({path}) is on the branch «{on}», not on «{copy.Branch}»: put it back on the round branch from the git bar."));
                    return copy;
                }
                // Una cartella che non è (più) una copia valida: git la dimentica, e la si ricrea.
                Git(projectPath, "worktree", "prune");
                if (Directory.EnumerateFileSystemEntries(path).Any())
                    throw new InvalidOperationException(Say($"In {path} c'è una cartella che non è una copia di git: toglila e rientra nel giro.",
                                                            $"In {path} there is a folder that is not a git copy: remove it and enter the round again."));
                Directory.Delete(path);
            }

            var fetch = Git(projectPath, "fetch", "--quiet", "origin", "+refs/heads/" + copy.Branch + ":refs/remotes/origin/" + copy.Branch);
            if (fetch.Code != 0)
                throw new InvalidOperationException(Say($"Il ramo del giro «{copy.Branch}» non si scarica da origin: {fetch.Err.Trim()}",
                                                        $"The round branch «{copy.Branch}» cannot be downloaded from origin: {fetch.Err.Trim()}"));
            try { MdExplorer.Service.ProjectsManager.EnsureGitignoreEntries(projectPath); }
            catch (Exception ex) { _logger.LogWarning(ex, "[Workflow] .gitignore non aggiornato per '{Path}'", projectPath); }
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path)!);

            // Il ramo locale del giro c'è già (una copia di prima, chiusa male): la copia lo riprende e lo porta avanti solo in avanti.
            var local = Git(projectPath, "rev-parse", "--verify", "--quiet", "refs/heads/" + copy.Branch).Code == 0;
            var add = local
                ? Git(projectPath, "worktree", "add", path, copy.Branch)
                : Git(projectPath, "worktree", "add", "-b", copy.Branch, path, "origin/" + copy.Branch);
            if (add.Code != 0)
                throw new InvalidOperationException(Say($"La copia del giro non si crea in {path}: {add.Err.Trim()}", $"The round copy cannot be created in {path}: {add.Err.Trim()}"));
            Git(path, "branch", "--set-upstream-to=origin/" + copy.Branch, copy.Branch);
            if (local)
            {
                var ff = Git(path, "merge", "--ff-only", "origin/" + copy.Branch);
                if (ff.Code != 0)
                    _logger.LogWarning("[Workflow] giro {Round}: la copia ripresa non va avanti su origin/{Branch}: {Err}", roundId, copy.Branch, ff.Err.Trim());
            }
            if (File.Exists(System.IO.Path.Combine(path, ".gitmodules")))
            {
                var subs = Git(path, "submodule", "update", "--init", "--recursive");
                if (subs.Code != 0)
                    throw new InvalidOperationException(Say($"La copia del giro è creata, ma i submodule non si scaricano: {subs.Err.Trim()}",
                                                            $"The round copy is created, but the submodules cannot be downloaded: {subs.Err.Trim()}"));
            }
            _logger.LogInformation("[Workflow] giro {Round}: copia creata in {Path} sul ramo {Branch}", roundId, path, copy.Branch);
            return copy;
        }

        public string RoundWorkFolder(string projectPath, string roundId)
            => OwnRoundBranch(projectPath, roundId) != null ? RoundCopyPath(projectPath, roundId) : projectPath;

        /// <summary>
        /// Che cosa, nella copia del giro, si perderebbe chiudendola: file non salvati e commit non pubblicati sul ramo del giro.
        /// Vuoto se la copia non c'è o è pulita.
        /// </summary>
        public IReadOnlyList<string> RoundCopyUnsaved(string projectPath, string roundId, string branch)
        {
            var path = RoundCopyPath(projectPath, roundId);
            if (!Directory.Exists(path) || Git(path, "rev-parse", "--is-inside-work-tree").Code != 0) return Array.Empty<string>();
            var unsaved = Git(path, "status", "--porcelain=v1", "--untracked-files=all").Out
                .Split('\n', StringSplitOptions.RemoveEmptyEntries)
                .Select(l => l.Length > 3 ? MdExplorer.Services.Git.GitPaths.Unquote(l.Substring(3).TrimEnd('\r')) : "")
                .Where(p => p.Length > 0).ToList();
            var ahead = Git(path, "rev-list", "--count", "origin/" + branch + "..HEAD");
            if (ahead.Code == 0 && int.TryParse(ahead.Out.Trim(), out var n) && n > 0)
                unsaved.Add(Say($"{n} {(n == 1 ? "commit non pubblicato" : "commit non pubblicati")}", $"{n} unpublished commit{(n == 1 ? "" : "s")}"));
            return unsaved;
        }

        /// <summary>
        /// Prima di chiudere il ramo del giro (Fondi, Tieni, Annulla): con lavoro non salvato nella copia ci si ferma, e si dice
        /// che cosa salvare o scartare (D20).
        /// </summary>
        private void RequireRoundCopySaved(string projectPath, string roundId, string branch)
        {
            var unsaved = RoundCopyUnsaved(projectPath, roundId, branch);
            if (unsaved.Count == 0) return;
            throw new InvalidOperationException(Say(
                $"Nella copia del giro c'è lavoro non salvato: {string.Join(", ", unsaved.Take(12))}{(unsaved.Count > 12 ? ", …" : "")}. Entra nel giro, salvalo (commit e pubblicazione) o scartalo, poi riprova.",
                $"The round copy has unsaved work: {string.Join(", ", unsaved.Take(12))}{(unsaved.Count > 12 ? ", …" : "")}. Enter the round, save it (commit and publish) or discard it, then try again."));
        }

        /// <summary>Toglie la copia del giro e il suo ramo locale; null se tolta o assente, altrimenti il perché (si scrive nel log).</summary>
        private string RemoveRoundCopy(string projectPath, string roundId, string branch)
        {
            var path = RoundCopyPath(projectPath, roundId);
            if (!Directory.Exists(path)) return null;
            ProcessCwd.LeaveIfInside(path, projectPath);
            var removed = Git(projectPath, "worktree", "remove", path);
            if (removed.Code != 0)
            {
                _logger.LogWarning("[Workflow] giro {Round}: la copia {Path} non si toglie: {Err}", roundId, path, removed.Err.Trim());
                return removed.Err.Trim();
            }
            Git(projectPath, "branch", "-D", branch);
            _logger.LogInformation("[Workflow] giro {Round}: copia {Path} chiusa", roundId, path);
            return null;
        }

        /// <summary>
        /// Le copie dei giri finiti o annullati altrove (da un collega): si tolgono quando sono pulite. Quelle con lavoro non
        /// salvato restano, e la persona le ritrova.
        /// </summary>
        public void SweepRoundCopies(string projectPath)
        {
            var root = System.IO.Path.Combine(projectPath ?? "", MdExplorer.Service.Services.FoldersIgnoreService.AgentWorktreesFolder);
            if (!Directory.Exists(root) || !_store.IsAvailable(projectPath)) return;
            foreach (var dir in Directory.EnumerateDirectories(root, RoundCopyFolderPrefix + "*"))
            {
                var roundId = System.IO.Path.GetFileName(dir).Substring(RoundCopyFolderPrefix.Length);
                try
                {
                    var round = RoundLedger.Load(_store.Root(projectPath), roundId);
                    if (round?.Header == null || (round.Cancelled == null && round.Ended == null)) continue;
                    if (RoundCopyUnsaved(projectPath, roundId, round.Header.Branch).Count > 0) continue;
                    RemoveRoundCopy(projectPath, roundId, round.Header.Branch);
                }
                catch (Exception ex) when (ex is ArgumentException or IOException or InvalidOperationException)
                {
                    _logger.LogWarning(ex, "[Workflow] copia del giro {Round} non controllata", roundId);
                }
            }
        }
    }
}
