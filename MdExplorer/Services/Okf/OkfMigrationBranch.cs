using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using MdExplorer.Features.Okf;
using MdExplorer.Features.Services;
using MdExplorer.Service.Services;
using MdExplorer.Services.AgentRun;
using MdExplorer.Utilities;

namespace MdExplorer.Services.Okf
{
    /// <summary>Una migrazione a OKF che sta ancora sul suo ramo: da unire al ramo di partenza, o da abbandonare.</summary>
    public sealed class OkfOpenMigration
    {
        public string Branch { get; init; }
        /// <summary>L'ultimo commit del ramo: chi conferma l'abbandono rimanda questo, così non si cancella ciò che non ha visto.</summary>
        public string Tip { get; init; }
        /// <summary>Il commit della migrazione.</summary>
        public string Commit { get; init; }
        public int Documents { get; init; }
        /// <summary>Il ramo di partenza scritto nel commit; null per le migrazioni fatte prima del 29/12/2026.</summary>
        public string Base { get; init; }
        /// <summary>Il ramo di partenza è scritto, ma non c'è più né qui né su origin.</summary>
        public bool BaseMissing { get; init; }
        /// <summary>Senza ramo di partenza scritto: i rami da cui la migrazione può essere nata.</summary>
        public IReadOnlyList<string> Candidates { get; init; } = Array.Empty<string>();
        /// <summary>I commit fatti sul ramo dopo la migrazione.</summary>
        public IReadOnlyList<string> OtherCommits { get; init; } = Array.Empty<string>();
        /// <summary>Il ramo della migrazione è anche su origin.</summary>
        public bool Published { get; init; }
    }

    /// <summary>L'esito di «Unisci» o «Abbandona»: riuscito, oppure fermo con il motivo e senza aver cambiato niente.</summary>
    public sealed class OkfMigrationEnded
    {
        public string Error { get; init; }
        public IReadOnlyList<string> Details { get; init; } = Array.Empty<string>();
        public string Base { get; init; }
        public string Branch { get; init; }
        public string Commit { get; init; }
        /// <summary>Documenti cambiati anche sul ramo di partenza: migrati di nuovo dalla versione di quel ramo.</summary>
        public IReadOnlyList<string> Remigrated { get; init; } = Array.Empty<string>();
        /// <summary>Documenti arrivati sul ramo di partenza dopo la migrazione, migrati adesso.</summary>
        public IReadOnlyList<string> Added { get; init; } = Array.Empty<string>();
        /// <summary>Documenti entrati come sono, perché non si migrano da soli: percorso e motivo.</summary>
        public IReadOnlyList<string> Left { get; init; } = Array.Empty<string>();
        public IReadOnlyList<string> Notes { get; init; } = Array.Empty<string>();
    }

    /// <summary>
    /// La fine della migrazione a OKF (sprint docs-internal/Sprints/2026-12-13-Progetti-Conformi-A-OKF.md): il ramo di partenza
    /// è scritto nel commit della migrazione, e il ramo torna lì, unito o abbandonato.
    /// <para>
    /// L'unione si costruisce in una cartella temporanea: la cartella dell'utente cambia solo quando l'unione è già riuscita.
    /// Un documento cambiato da tutte e due le parti, e non ritoccato sul ramo dopo la migrazione, si migra di nuovo dalla
    /// versione del ramo di partenza; se è stato ritoccato e git non unisce da solo, ci si ferma. Non si pubblica nulla.
    /// </para>
    /// </summary>
    public static class OkfMigrationBranch
    {
        public const string Subject = "chore(okf): migrazione alla forma compatibile con OKF";
        public const string BaseKey = "Ramo-di-partenza: ";
        private static readonly Regex BranchName = new(@"^chore/\d{4}-\d{2}-\d{2}-migrazione-okf(-\d+)?$");

        /// <summary>Porta la cartella su un ramo: null se riuscito, altrimenti il motivo.</summary>
        public delegate string SwitchTo(string root, string branch);

        public static string GitSwitch(string root, string branch)
        {
            var r = GitCli.Run(root, "switch", branch);
            return r.Code == 0 ? null : r.Err.Trim();
        }

        /// <summary>Le migrazioni aperte: prima quella del ramo in cui si è, poi le più recenti.</summary>
        public static IReadOnlyList<OkfOpenMigration> Open(string root)
        {
            var refs = GitCli.Run(root, "for-each-ref", "--format=%(refname:short)", "refs/heads/");
            if (refs.Code != 0) return Array.Empty<OkfOpenMigration>();
            var locals = Lines(refs.Out);
            var others = locals.Where(b => !BranchName.IsMatch(b)).ToList();
            var current = Current(root);
            var open = new List<OkfOpenMigration>();
            foreach (var branch in locals.Where(b => BranchName.IsMatch(b)))
            {
                var log = GitCli.Run(root, "log", "-1", "--format=%H%n%B", "--fixed-strings", "--grep=" + Subject, "refs/heads/" + branch, "--");
                var text = Lines(log.Out);
                if (log.Code != 0 || text.Count == 0) continue;
                var commit = text[0].Trim();
                var from = text.FirstOrDefault(l => l.StartsWith(BaseKey, StringComparison.Ordinal))?.Substring(BaseKey.Length).Trim();
                var baseTip = from == null ? null : Tip(root, "refs/heads/" + from);
                var missing = from != null && baseTip == null && Tip(root, "refs/remotes/origin/" + from) == null;

                var closed = baseTip != null
                    ? IsAncestor(root, commit, baseTip)
                    : (from == null || missing) && others.Any(o => IsAncestor(root, commit, "refs/heads/" + o));
                if (closed && branch != current) continue;

                var documents = text.Select(l => Regex.Match(l, @"^(\d+) documenti")).FirstOrDefault(m => m.Success);
                open.Add(new OkfOpenMigration
                {
                    Branch = branch,
                    Tip = Tip(root, "refs/heads/" + branch),
                    Commit = commit,
                    Documents = documents != null ? int.Parse(documents.Groups[1].Value) : 0,
                    Base = from,
                    BaseMissing = missing,
                    Candidates = from != null ? Array.Empty<string>() : others.Where(o => IsAncestor(root, commit + "^", "refs/heads/" + o)).ToList(),
                    OtherCommits = Lines(GitCli.Run(root, "log", "--format=%h %s", commit + "..refs/heads/" + branch, "--").Out),
                    Published = Tip(root, "refs/remotes/origin/" + branch) != null,
                });
            }
            return open.OrderByDescending(o => o.Branch == current).ThenByDescending(o => o.Branch, StringComparer.Ordinal).ToList();
        }

        /// <summary>
        /// Il ramo in cui si è portato alla versione di origin, quando basta avanzare. Null se è allineato o non segue nessun
        /// remoto; altrimenti che cosa non è andato: la migrazione parte lo stesso, dalla versione che c'è.
        /// </summary>
        public static string UpdateCurrent(string root, string branch)
        {
            if (!HasOrigin(root)) return null;
            var fetch = GitCli.Run(root, "fetch", "--quiet", "origin");
            if (fetch.Code != 0)
                return UiText.Say($"«{branch}» non è stato aggiornato, origin non risponde: {fetch.Err.Trim()}", $"«{branch}» was not updated, origin does not answer: {fetch.Err.Trim()}");
            var remote = Tip(root, "refs/remotes/origin/" + branch);
            if (remote == null || IsAncestor(root, remote, "HEAD")) return null;
            var forward = GitCli.Run(root, "merge", "--ff-only", remote);
            return forward.Code == 0 ? null
                : UiText.Say($"«{branch}» non è stato aggiornato: qui e su origin ci sono commit diversi.", $"«{branch}» was not updated: here and on origin there are different commits.");
        }

        public static OkfMigrationEnded Merge(string root, string branch, string chosenBase, Func<string, bool> isIgnoredFolder, SwitchTo switchTo = null)
        {
            var stop = Prepare(root, branch, chosenBase, out var open, out var into);
            if (stop != null) return stop;
            OkfMigrationEnded No(string error, IEnumerable<string> details = null) => Stopped(open, into, error, details);

            // Gli aggiornamenti prima di tutto: un'unione su una versione vecchia non si pubblicherebbe.
            if (HasOrigin(root))
            {
                var fetch = GitCli.Run(root, "fetch", "--quiet", "origin");
                if (fetch.Code != 0)
                    return No(UiText.Say("Gli aggiornamenti non si scaricano, origin non risponde: ", "The updates cannot be downloaded, origin does not answer: ") + fetch.Err.Trim());
            }
            var ours = Tip(root, "refs/remotes/origin/" + open.Branch);
            if (ours != null && !IsAncestor(root, ours, open.Tip))
                return No(UiText.Say($"Su origin il ramo «{open.Branch}» ha commit che qui non ci sono: scaricali, poi riprova.",
                    $"On origin the branch «{open.Branch}» has commits that are not here: pull them, then try again."));

            var local = Tip(root, "refs/heads/" + into);
            var remote = Tip(root, "refs/remotes/origin/" + into);
            if (local != null && remote != null && !IsAncestor(root, local, remote) && !IsAncestor(root, remote, local))
                return No(UiText.Say($"«{into}» ha commit diversi qui e su origin: va prima allineato con un pull, poi riprova.",
                    $"«{into}» has different commits here and on origin: align it with a pull first, then try again."));
            var target = local == null || (remote != null && IsAncestor(root, local, remote)) ? remote : local;
            if (target == null)
                return No(UiText.Say($"Il ramo di partenza «{into}» non c'è più.", $"The starting branch «{into}» no longer exists."));

            var result = target;
            List<string> remigrated = new(), added = new(), left = new(), notes = new();
            if (!IsAncestor(root, open.Tip, target))
            {
                var error = Build(root, open, into, target, isIgnoredFolder, remigrated, added, left, notes, out var details, out result);
                if (error != null) return No(error, details);
            }

            var moved = MoveTo(root, into, local, result, switchTo ?? GitSwitch);
            if (moved != null) return No(moved);
            DeleteBranch(root, open, notes);
            return new OkfMigrationEnded
            {
                Base = into, Branch = open.Branch, Commit = GitCli.Run(root, "rev-parse", "--short", result).Out.Trim(),
                Remigrated = remigrated, Added = added, Left = left, Notes = notes,
            };
        }

        /// <param name="expectedTip">L'ultimo commit che chi conferma ha visto: se il ramo è andato avanti, non si cancella.</param>
        public static OkfMigrationEnded Abandon(string root, string branch, string chosenBase, string expectedTip, SwitchTo switchTo = null)
        {
            var stop = Prepare(root, branch, chosenBase, out var open, out var into);
            if (stop != null) return stop;
            if (!string.Equals(open.Tip, expectedTip, StringComparison.Ordinal))
                return Stopped(open, into, UiText.Say($"Nel frattempo sul ramo «{open.Branch}» è arrivato altro lavoro: rileggi l'elenco, poi riprova.",
                    $"Other work has arrived on branch «{open.Branch}» in the meantime: read the list again, then try again."), open.OtherCommits);
            if (Current(root) != into)
            {
                var error = (switchTo ?? GitSwitch)(root, into);
                if (error != null) return Stopped(open, into, error);
            }
            var notes = new List<string>();
            DeleteBranch(root, open, notes);
            return new OkfMigrationEnded { Base = into, Branch = open.Branch, Notes = notes };
        }

        /// <summary>I controlli comuni: la migrazione è aperta, si sa dove tornare, niente in sospeso, il ramo non è aperto altrove.</summary>
        private static OkfMigrationEnded Prepare(string root, string branch, string chosenBase, out OkfOpenMigration open, out string into)
        {
            open = Open(root).FirstOrDefault(o => o.Branch == branch);
            into = null;
            if (open == null)
                return new OkfMigrationEnded { Branch = branch, Error = UiText.Say($"Sul ramo «{branch}» non c'è una migrazione da concludere.", $"There is no migration to finish on branch «{branch}».") };
            if (open.BaseMissing)
                return Stopped(open, open.Base, UiText.Say($"Il ramo di partenza «{open.Base}» non c'è più: la migrazione resta su «{branch}».", $"The starting branch «{open.Base}» no longer exists: the migration stays on «{branch}»."));
            into = open.Base ?? chosenBase;
            if (open.Base == null && !open.Candidates.Contains(chosenBase ?? string.Empty))
                return Stopped(open, null, UiText.Say("Scegli il ramo da cui era partita la migrazione.", "Choose the branch the migration started from."));

            var pending = OkfProjectMigration.Pending(root, out var statusError);
            if (statusError != null) return Stopped(open, into, statusError);
            if (pending.Count > 0)
                return Stopped(open, into, UiText.Say($"Ci sono {pending.Count} file con modifiche non registrate: registrale o annullale, poi riprova.",
                    $"There are {pending.Count} files with uncommitted changes: commit or discard them, then try again."), pending.Take(20));

            var elsewhere = OpenElsewhere(root, into);
            return elsewhere == null ? null
                : Stopped(open, into, UiText.Say($"Il ramo «{into}» è aperto nella cartella {elsewhere}: git non lo apre in due cartelle.", $"The branch «{into}» is open in the folder {elsewhere}: git does not open it in two folders."));
        }

        /// <summary>L'unione, costruita in una cartella temporanea. Rende il motivo per cui ci si ferma, o null con il commit pronto.</summary>
        private static string Build(string root, OkfOpenMigration open, string into, string target, Func<string, bool> isIgnoredFolder,
            List<string> remigrated, List<string> added, List<string> left, List<string> notes, out IReadOnlyList<string> details, out string result)
        {
            details = Array.Empty<string>();
            result = null;
            var place = Path.Combine(Path.GetTempPath(), "mde-okf-" + Guid.NewGuid().ToString("N").Substring(0, 12));
            var add = GitCli.Run(root, "worktree", "add", "--detach", place, target);
            try
            {
                if (add.Code != 0) return "git worktree: " + add.Err.Trim();
                (int Code, string Out, string Err) G(params string[] args) => GitCli.Run(place, args);

                var merge = G("merge", "--no-commit", "--no-ff", open.Tip);
                var unmerged = Paths(G("diff", "--name-only", "-z", "--diff-filter=U"));
                if (merge.Code != 0 && unmerged.Count == 0)
                    return UiText.Say("L'unione non è riuscita: ", "The merge failed: ") + (merge.Err.Trim().Length > 0 ? merge.Err.Trim() : merge.Out.Trim());

                var byMigration = Paths(GitCli.Run(root, "diff", "--name-only", "-z", "--no-renames", open.Commit + "^", open.Commit));
                var fork = GitCli.Run(root, "merge-base", target, open.Tip).Out.Trim();
                var there = Paths(GitCli.Run(root, "diff", "--name-only", "-z", "--no-renames", fork, target));
                var atMigration = Tree(root, open.Commit);
                var atTip = Tree(root, open.Tip);
                var atTarget = Tree(root, target);
                // Un documento rinominato di là: conta che cosa ne ha fatto la migrazione quando aveva il nome di prima.
                var formerName = Renames(root, fork, target);
                bool Untouched(string path)
                {
                    var p = formerName.GetValueOrDefault(path, path);
                    return byMigration.Contains(p) && atMigration.GetValueOrDefault(p) == atTip.GetValueOrDefault(p);
                }

                var byHand = unmerged.Where(p => !Untouched(p)).OrderBy(p => p, StringComparer.Ordinal).ToList();
                if (byHand.Count > 0)
                {
                    details = byHand.Take(20).ToList();
                    return UiText.Say($"{byHand.Count} file sono cambiati sia su «{into}» sia, dopo la migrazione, su «{open.Branch}»: vanno uniti a mano. Non è cambiato niente.",
                        $"{byHand.Count} files changed both on «{into}» and, after the migration, on «{open.Branch}»: they must be merged by hand. Nothing has changed.");
                }

                // Vale la versione del ramo di partenza, poi si migra di nuovo: nessuna modifica di un collega si perde.
                var again = unmerged.Union(there.Where(Untouched)).ToHashSet(StringComparer.Ordinal);
                foreach (var path in again)
                {
                    var take = atTarget.ContainsKey(path) ? G("checkout", target, "--", ":(top,literal)" + path) : G("rm", "-q", "-f", "--ignore-unmatch", "--", ":(top,literal)" + path);
                    if (take.Code != 0) return path + ": " + take.Err.Trim();
                }

                var prefix = GitCli.Run(root, "rev-parse", "--show-prefix").Out.Trim();
                var project = Path.Combine(place, prefix.Replace('/', Path.DirectorySeparatorChar)).TrimEnd(Path.DirectorySeparatorChar);
                var files = OkfConformance.BundleFiles(project, folder => isIgnoredFolder(Path.Combine(root, Path.GetRelativePath(project, folder)))).ToList();
                var strict = new UTF8Encoding(false, true);
                foreach (var item in OkfMigration.Plan(files).Items)
                {
                    if (item.Result.Outcome == OkfMigrationOutcome.Unchanged) continue;
                    if (item.Result.Outcome == OkfMigrationOutcome.Refused) { left.Add(item.Path + ": " + item.Result.Reason); continue; }
                    var full = Path.Combine(project, item.Path);
                    var bytes = File.ReadAllBytes(full);
                    try { strict.GetString(bytes); }
                    catch (ArgumentException) { left.Add(item.Path + ": " + UiText.Say("non è in UTF-8", "it is not in UTF-8")); continue; }
                    var bom = bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF;
                    File.WriteAllText(full, item.Result.NewText, new UTF8Encoding(bom));
                    (again.Contains(prefix + item.Path) ? remigrated : added).Add(item.Path);
                }
                MarkMigrated(project);

                var staged = G("add", "-A");
                var commit = staged.Code == 0
                    ? G("commit", "-m", $"Merge della migrazione a OKF ({open.Branch}) in {into}")
                    : staged;
                if (commit.Code != 0)
                    return UiText.Say("La registrazione dell'unione non è riuscita: ", "The merge could not be committed: ") + (commit.Err.Trim().Length > 0 ? commit.Err.Trim() : commit.Out.Trim());
                result = G("rev-parse", "HEAD").Out.Trim();
                return null;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is InvalidOperationException)
            {
                return UiText.Say("L'unione si è fermata: ", "The merge stopped: ") + ex.Message;
            }
            finally
            {
                var removed = GitCli.Run(root, "worktree", "remove", "--force", place);
                if (removed.Code != 0 && Directory.Exists(place))
                    notes.Add(UiText.Say($"La cartella temporanea {place} non si è potuta togliere.", $"The temporary folder {place} could not be removed."));
            }
        }

        /// <summary>
        /// <c>okf.migrated</c> nella cartella temporanea. Si scrive il file direttamente, e non da <c>MdeRepoWriter</c>: quello
        /// avvisa il commit automatico, che andrebbe a cercare un repository già sparito.
        /// </summary>
        private static void MarkMigrated(string project)
        {
            var okf = ProjectMetadataService.ReadOkf(project);
            if (okf?.Migrated == true && okf.Enabled) return;
            var file = Path.Combine(project, MdeOwnedFiles.DevelopmentYml);
            var original = File.Exists(file) ? File.ReadAllText(file) : null;
            File.WriteAllText(file, ProjectMetadataService.WithOkfMigrated(original));
        }

        /// <summary>Il ramo di partenza sul commit nuovo, e la cartella su quel ramo. Se non riesce, il ramo torna dov'era.</summary>
        private static string MoveTo(string root, string into, string local, string commit, SwitchTo switchTo)
        {
            if (Current(root) == into)
            {
                var forward = GitCli.Run(root, "merge", "--ff-only", commit);
                return forward.Code == 0 ? null : forward.Err.Trim();
            }
            if (local == null)
            {
                var create = GitCli.Run(root, "branch", "--track", into, "origin/" + into);
                if (create.Code != 0) return create.Err.Trim();
            }
            var move = GitCli.Run(root, "branch", "-f", into, commit);
            if (move.Code != 0) return move.Err.Trim();
            var error = switchTo(root, into);
            if (error == null) return null;
            if (local != null) GitCli.Run(root, "branch", "-f", into, local);
            else GitCli.Run(root, "branch", "-D", into);
            return error;
        }

        private static void DeleteBranch(string root, OkfOpenMigration open, List<string> notes)
        {
            var deleted = GitCli.Run(root, "branch", "-D", open.Branch);
            if (deleted.Code != 0)
                notes.Add(UiText.Say($"Il ramo «{open.Branch}» non si è potuto cancellare: ", $"The branch «{open.Branch}» could not be deleted: ") + deleted.Err.Trim());
            if (open.Published)
                notes.Add(UiText.Say($"Il ramo «{open.Branch}» resta su origin.", $"The branch «{open.Branch}» stays on origin."));
        }

        private static OkfMigrationEnded Stopped(OkfOpenMigration open, string into, string error, IEnumerable<string> details = null)
            => new() { Branch = open.Branch, Base = into, Error = error, Details = (details ?? Enumerable.Empty<string>()).ToList() };

        /// <summary>Il ramo in cui si è; null con HEAD staccato.</summary>
        public static string Current(string root)
        {
            var r = GitCli.Run(root, "symbolic-ref", "--quiet", "--short", "HEAD");
            return r.Code == 0 ? r.Out.Trim() : null;
        }

        public static string Head(string root) => Tip(root, "HEAD");

        /// <summary>I file diversi fra <paramref name="before"/> e adesso.</summary>
        public static IReadOnlyList<string> ChangedSince(string root, string before)
        {
            var now = Head(root);
            if (before == null || now == null || before == now) return Array.Empty<string>();
            return Paths(GitCli.Run(root, "diff", "--name-only", "-z", "--no-renames", "--relative", before, now)).ToList();
        }

        /// <summary>
        /// I rami da cui può partire una migrazione, qui e su origin: non i rami di lavoro di MDE (registro dei giri, copie degli
        /// agenti) né quelli di un'altra migrazione.
        /// </summary>
        public static IReadOnlyList<string> StartingBranches(string root)
        {
            const string remote = "refs/remotes/origin/", local = "refs/heads/";
            var refs = GitCli.Run(root, "for-each-ref", "--format=%(refname)", local, remote);
            return Lines(refs.Out).Select(r => r.StartsWith(local, StringComparison.Ordinal) ? r.Substring(local.Length) : r.Substring(remote.Length))
                .Where(b => b != "HEAD" && !BranchName.IsMatch(b) && !b.StartsWith("mde/", StringComparison.Ordinal) && !b.StartsWith("agent/", StringComparison.Ordinal))
                .Distinct(StringComparer.Ordinal).OrderBy(b => b, StringComparer.Ordinal).ToList();
        }

        private static bool HasOrigin(string root) => GitCli.Run(root, "remote", "get-url", "origin").Code == 0;

        private static string Tip(string root, string reference)
        {
            var r = GitCli.Run(root, "rev-parse", "--verify", "--quiet", reference + "^{commit}");
            return r.Code == 0 ? r.Out.Trim() : null;
        }

        private static bool IsAncestor(string root, string older, string newer) => GitCli.Run(root, "merge-base", "--is-ancestor", older, newer).Code == 0;

        private static string OpenElsewhere(string root, string branch)
        {
            var here = Path.GetFullPath(GitCli.Run(root, "rev-parse", "--show-toplevel").Out.Trim());
            string folder = null;
            foreach (var line in Lines(GitCli.Run(root, "worktree", "list", "--porcelain").Out))
            {
                if (line.StartsWith("worktree ", StringComparison.Ordinal)) folder = Path.GetFullPath(line.Substring(9));
                else if (line == "branch refs/heads/" + branch && !string.Equals(folder, here, StringComparison.OrdinalIgnoreCase)) return folder;
            }
            return null;
        }

        private static List<string> Lines(string text) => (text ?? string.Empty).Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(l => l.TrimEnd('\r')).ToList();

        private static HashSet<string> Paths((int Code, string Out, string Err) listed)
            => listed.Code != 0 ? throw new InvalidOperationException("git diff: " + listed.Err.Trim())
                : listed.Out.Split('\0', StringSplitOptions.RemoveEmptyEntries).ToHashSet(StringComparer.Ordinal);

        /// <summary>Nome nuovo → nome di prima, per i file rinominati fra due commit.</summary>
        private static Dictionary<string, string> Renames(string root, string from, string to)
        {
            var listed = GitCli.Run(root, "diff", "--name-status", "-z", "--find-renames", "--diff-filter=R", from, to);
            if (listed.Code != 0) throw new InvalidOperationException("git diff: " + listed.Err.Trim());
            // «R087», nome di prima, nome nuovo.
            return listed.Out.Split('\0', StringSplitOptions.RemoveEmptyEntries).Chunk(3).Where(c => c.Length == 3).ToDictionary(c => c[2], c => c[1], StringComparer.Ordinal);
        }

        /// <summary>Percorso → modo e oggetto («100644 blob abc…») di tutti i file di un commit.</summary>
        private static Dictionary<string, string> Tree(string root, string commit)
        {
            var listed = GitCli.Run(root, "ls-tree", "-r", "-z", "--full-tree", commit);
            if (listed.Code != 0) throw new InvalidOperationException("git ls-tree: " + listed.Err.Trim());
            return listed.Out.Split('\0', StringSplitOptions.RemoveEmptyEntries).Select(l => l.Split('\t', 2)).ToDictionary(p => p[1], p => p[0], StringComparer.Ordinal);
        }
    }
}
