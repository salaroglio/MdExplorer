using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using MdExplorer.Features.Okf;
using MdExplorer.Features.Services;
using MdExplorer.Service.Services;
using MdExplorer.Services.AgentRun;

namespace MdExplorer.Services.Okf
{
    /// <summary>L'esito della migrazione di un progetto: fatta, niente da fare, oppure non partita con il motivo.</summary>
    public sealed class OkfProjectMigrationResult
    {
        /// <summary>I documenti sono stati scritti e registrati su <see cref="Branch"/>.</summary>
        public bool Migrated { get; init; }
        /// <summary>Non c'era nulla da migrare: niente ramo, niente scritture.</summary>
        public bool NothingToDo { get; init; }
        /// <summary>Perché non è partita, o che cosa non è riuscito dopo le scritture; null quando è andata.</summary>
        public string Error { get; init; }
        /// <summary>I file che spiegano <see cref="Error"/> (modifiche in sospeso, documenti che non si migrano).</summary>
        public IReadOnlyList<string> Details { get; init; } = Array.Empty<string>();

        public string Branch { get; init; }
        public string PreviousBranch { get; init; }
        public string Commit { get; init; }
        public int Documents { get; init; }
        public int Repaired { get; init; }
        public IReadOnlyList<(string Type, int Documents)> AddedTypes { get; init; } = Array.Empty<(string, int)>();
        /// <summary>Documenti dentro la cartella del progetto ma di un altro repository (un submodule): si migrano da lì.</summary>
        public int OutsideRepository { get; init; }
        /// <summary>Il ramo di partenza non è stato aggiornato da origin, e perché; null quando è allineato.</summary>
        public string Note { get; init; }
    }

    /// <summary>
    /// L'applicazione della migrazione a OKF su un progetto (sprint docs-internal/Sprints/2026-12-13-Progetti-Conformi-A-OKF.md,
    /// F2c). Scrive nei documenti dell'utente, quindi: solo su comando, solo in un repository git senza modifiche in sospeso, su
    /// un ramo nuovo e in una sola registrazione, così si rivede e si torna indietro con git. O tutti i documenti o nessuno: se
    /// uno solo non si migra, non si scrive nulla. Non pubblica il ramo.
    /// </summary>
    public static class OkfProjectMigration
    {
        public static OkfProjectMigrationResult Apply(string root, Func<string, bool> isIgnoredFolder, IProjectMetadataService metadata, DateTime today)
        {
            static OkfProjectMigrationResult No(string error, IEnumerable<string> details = null)
                => new() { Error = error, Details = (details ?? Enumerable.Empty<string>()).ToList() };

            if (GitCli.Run(root, "rev-parse", "--is-inside-work-tree").Code != 0)
                return No(UiText.Say("Il progetto non è in un repository git: la migrazione si fa solo dove si può tornare indietro.",
                    "The project is not in a git repository: the migration runs only where it can be undone."));

            var previous = OkfMigrationBranch.Current(root);
            if (previous == null)
                return No(UiText.Say("Il progetto non è su un ramo: passa al ramo da cui vuoi partire, poi riprova.",
                    "The project is not on a branch: switch to the branch to start from, then try again."));

            var pending = Pending(root, out var statusError);
            if (statusError != null) return No(statusError);
            if (pending.Count > 0)
                return No(UiText.Say($"Ci sono {pending.Count} file con modifiche non registrate: registrale o annullale, poi riprova.",
                    $"There are {pending.Count} files with uncommitted changes: commit or discard them, then try again."), pending.Take(20));

            var note = OkfMigrationBranch.UpdateCurrent(root, previous);

            var listed = GitCli.Run(root, "ls-files", "-z", "--cached", "--others", "--exclude-standard");
            if (listed.Code != 0) return No("git ls-files: " + listed.Err.Trim());
            var ofThisRepository = new HashSet<string>(listed.Out.Split('\0', StringSplitOptions.RemoveEmptyEntries), StringComparer.Ordinal);

            var all = OkfConformance.BundleFiles(root, isIgnoredFolder).ToList();
            var files = all.Where(f => ofThisRepository.Contains(f.Path)).ToList();

            // Solo UTF-8: un file in un'altra codifica, riscritto, si rovinerebbe.
            var strict = new UTF8Encoding(false, true);
            var notUtf8 = new List<string>();
            var boms = new Dictionary<string, bool>(StringComparer.Ordinal);
            foreach (var file in files)
            {
                var bytes = File.ReadAllBytes(Path.Combine(root, file.Path));
                boms[file.Path] = bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF;
                try { strict.GetString(bytes); } catch (ArgumentException) { notUtf8.Add(file.Path); }
            }
            if (notUtf8.Count > 0)
                return No(UiText.Say($"{notUtf8.Count} documenti non sono in UTF-8: salvali in UTF-8, poi riprova. Non è stato scritto nulla.",
                    $"{notUtf8.Count} documents are not in UTF-8: save them as UTF-8, then try again. Nothing was written."), notUtf8.Take(20));

            var plan = OkfMigration.Plan(files);
            var refused = plan.Refused.ToList();
            if (refused.Count > 0)
                return No(UiText.Say($"{refused.Count} documenti non si migrano da soli: sistemali, poi riprova. Non è stato scritto nulla.",
                    $"{refused.Count} documents cannot be migrated automatically: fix them, then try again. Nothing was written."),
                    refused.Take(20).Select(r => r.Path + ": " + r.Result.Reason));

            var toMigrate = plan.ToMigrate.ToList();
            if (toMigrate.Count == 0) return new OkfProjectMigrationResult { NothingToDo = true, OutsideRepository = all.Count - files.Count, Note = note };

            var name = $"chore/{today:yyyy-MM-dd}-migrazione-okf";
            for (var n = 2; GitCli.Run(root, "rev-parse", "--verify", "--quiet", "refs/heads/" + name).Code == 0; n++)
                name = $"chore/{today:yyyy-MM-dd}-migrazione-okf-{n}";
            var created = GitCli.Run(root, "switch", "-c", name);
            if (created.Code != 0) return No(UiText.Say("Il ramo della migrazione non si crea: ", "The migration branch cannot be created: ") + created.Err.Trim());

            OkfProjectMigrationResult Done(string error, string commit) => new()
            {
                Migrated = error == null,
                Error = error,
                Branch = name,
                PreviousBranch = previous,
                Commit = commit,
                Documents = toMigrate.Count,
                Repaired = toMigrate.Count(i => i.Result.RepairedLines.Count > 0),
                AddedTypes = toMigrate.Where(i => i.Result.AddedType != null).GroupBy(i => i.Result.AddedType, StringComparer.Ordinal)
                    .OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal).Select(g => (g.Key, g.Count())).ToList(),
                OutsideRepository = all.Count - files.Count,
                Note = note,
            };

            try
            {
                foreach (var item in toMigrate)
                    File.WriteAllText(Path.Combine(root, item.Path), item.Result.NewText, new UTF8Encoding(boms[item.Path]));
                metadata.SetOkfMigrated(root);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is InvalidOperationException)
            {
                return Done(UiText.Say($"La scrittura si è fermata ({ex.Message}). Le modifiche fatte fin qui sono sul ramo «{name}», non registrate: annullale da lì e torna a «{previous}».",
                    $"Writing stopped ({ex.Message}). The changes made so far are on branch «{name}», uncommitted: discard them there and go back to «{previous}»."), null);
            }

            var add = GitCli.Run(root, "add", "-A");
            var repaired = toMigrate.Count(i => i.Result.RepairedLines.Count > 0);
            var message = $"{OkfMigrationBranch.Subject}\n\n{toMigrate.Count} documenti: le chiavi di MDE sotto mde:, type dove mancava"
                          + (repaired > 0 ? $", {repaired} con i metadati riparati" : "") + ".\n\n" + OkfMigrationBranch.BaseKey + previous;
            var commit = add.Code == 0 ? GitCli.Run(root, "commit", "-m", message) : add;
            if (commit.Code != 0)
                return Done(UiText.Say($"I documenti sono migrati sul ramo «{name}» ma la registrazione non è riuscita: ", $"The documents are migrated on branch «{name}» but the commit failed: ")
                            + (commit.Err.Trim().Length > 0 ? commit.Err.Trim() : commit.Out.Trim()), null);
            return Done(null, GitCli.Run(root, "rev-parse", "--short", "HEAD").Out.Trim());
        }

        /// <summary>
        /// I file con modifiche non registrate. <c>.development.yml</c> e le skill <c>mde-*</c> non contano: sono di MDE,
        /// accendere OKF li riscrive, e la registrazione automatica può non essere ancora passata.
        /// </summary>
        public static List<string> Pending(string root, out string error)
        {
            var status = GitCli.Run(root, "status", "--porcelain=v1", "--untracked-files=all");
            error = status.Code != 0 ? "git status: " + status.Err.Trim() : null;
            return status.Out.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(l => l.Length > 3 ? l.Substring(3).Trim('"') : l)
                .Where(f => f != ".development.yml" && !IsMdeSkill(f)).ToList();
        }

        private static bool IsMdeSkill(string path)
            => System.Text.RegularExpressions.Regex.IsMatch(path.Replace('\\', '/'), @"(^|/)skills/mde-[^/]+/SKILL\.md$");
    }
}
