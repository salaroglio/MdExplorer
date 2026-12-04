using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MdExplorer.Features.Services;

namespace MdExplorer.Services.AgentRun
{
    /// <summary>
    /// Le modifiche non salvate della cartella del progetto, all'avvio di un workflow (D13 dello sprint
    /// 2026-12-04-Ramo-Del-Workflow): l'elenco, il commit che le contiene fatto senza toccare né la cartella né l'indice
    /// (un indice temporaneo, come <c>git stash create</c> ma con i file nuovi), e la pulizia della cartella solo per i file
    /// ancora identici al commit. Mai <c>git stash push/pop</c>: l'elenco degli stash è uno per tutto il repository, condiviso
    /// con le copie degli agenti. I percorsi sono dalla radice del repository, con <c>/</c>.
    /// </summary>
    public static class FolderChanges
    {
        private static string Say(string it, string en) => UiText.Say(it, en);

        /// <summary>La radice del repository che contiene il progetto.</summary>
        public static string Top(string projectPath)
        {
            var r = GitCli.Run(projectPath, "rev-parse", "--show-toplevel");
            if (r.Code != 0) throw new InvalidOperationException(Say($"Il progetto non è in un repository git: {r.Err.Trim()}", $"The project is not in a git repository: {r.Err.Trim()}"));
            return r.Out.Trim();
        }

        /// <summary>
        /// I file cambiati e non salvati con un commit, dentro il progetto: modificati, nuovi, cancellati, rinominati (tutti e due i
        /// nomi). I submodule no (D9: sono della persona), né le cartelle che git mostra intere (un repository dentro il progetto).
        /// </summary>
        public static IReadOnlyList<string> Pending(string projectPath)
        {
            var top = Top(projectPath);
            var prefix = GitCli.Run(projectPath, "rev-parse", "--show-prefix").Out.Trim();
            var args = new List<string> { "status", "--porcelain=v1", "-z", "-uall", "--ignore-submodules=all" };
            if (prefix.Length > 0) { args.Add("--"); args.Add(":(top)" + prefix); }
            var r = GitCli.Run(top, args.ToArray());
            if (r.Code != 0) throw new InvalidOperationException(Say($"Le modifiche della cartella non si leggono: {r.Err.Trim()}", $"The folder's changes cannot be read: {r.Err.Trim()}"));
            var paths = new List<string>();
            var parts = r.Out.Split('\0');
            for (var i = 0; i < parts.Length; i++)
            {
                var entry = parts[i];
                if (entry.Length < 4) continue;
                var x = entry[0];
                var path = entry.Substring(3);
                if (!path.EndsWith("/")) paths.Add(path);
                // Rinominato o copiato: dopo il nome nuovo viene quello vecchio, che conta anche lui.
                if ((x == 'R' || x == 'C') && i + 1 < parts.Length) { i++; if (parts[i].Length > 0) paths.Add(parts[i]); }
            }
            return paths.Distinct(StringComparer.Ordinal).OrderBy(p => p, StringComparer.Ordinal).ToList();
        }

        /// <summary>
        /// Un commit con le modifiche di <paramref name="paths"/> sopra HEAD, com'erano nella cartella: la cartella e l'indice non
        /// cambiano. Torna il commit, intero. Un passo che non riesce è un errore con il suo messaggio.
        /// </summary>
        public static string Snapshot(string projectPath, IReadOnlyList<string> paths, string message)
        {
            if (paths == null || paths.Count == 0) throw new ArgumentException("paths");
            var top = Top(projectPath);
            var index = Path.Combine(Path.GetTempPath(), "mde-index-" + Guid.NewGuid().ToString("N"));
            var env = new Dictionary<string, string> { ["GIT_INDEX_FILE"] = index, ["GIT_LITERAL_PATHSPECS"] = "1" };
            try
            {
                Must(GitCli.RunWith(top, env, null, "read-tree", "HEAD"), "read-tree");
                Must(GitCli.RunWith(top, env, string.Join("\0", paths), "add", "-A", "--pathspec-from-file=-", "--pathspec-file-nul"), "add");
                var tree = Must(GitCli.RunWith(top, env, null, "write-tree"), "write-tree").Trim();
                return Must(GitCli.RunWith(top, env, null, "commit-tree", tree, "-p", "HEAD", "-m", message), "commit-tree").Trim();
            }
            finally
            {
                try { if (File.Exists(index)) File.Delete(index); } catch (IOException) { /* il file temporaneo resta: non è del progetto */ }
            }
        }

        /// <summary>
        /// Toglie dalla cartella le modifiche che <paramref name="commit"/> contiene: un file torna com'è in HEAD (o sparisce, se in
        /// HEAD non c'è) solo se è ancora identico a quello del commit. Torna i file lasciati com'erano perché cambiati nel frattempo.
        /// </summary>
        public static IReadOnlyList<string> Remove(string projectPath, string commit, IReadOnlyList<string> paths)
        {
            var top = Top(projectPath);
            var inCommit = Objects(top, commit, paths);
            var inHead = Objects(top, "HEAD", paths);
            var existing = paths.Where(p => File.Exists(Path.Combine(top, p.Replace('/', Path.DirectorySeparatorChar)))).ToList();
            var now = new Dictionary<string, string>(StringComparer.Ordinal);
            if (existing.Count > 0)
            {
                var hashed = Must(GitCli.RunWith(top, null, string.Join("\n", existing) + "\n", "hash-object", "--stdin-paths"), "hash-object")
                    .Split('\n', StringSplitOptions.RemoveEmptyEntries);
                if (hashed.Length != existing.Count) throw new InvalidOperationException(Say("I file della cartella non si confrontano col commit.", "The folder's files cannot be compared with the commit."));
                for (var i = 0; i < existing.Count; i++) now[existing[i]] = hashed[i].Trim();
            }
            var left = new List<string>();
            var restore = new List<string>();
            var drop = new List<string>();
            foreach (var p in paths)
            {
                now.TryGetValue(p, out var current);
                inCommit.TryGetValue(p, out var saved);
                if (!string.Equals(current, saved, StringComparison.Ordinal)) { left.Add(p); continue; }
                if (inHead.ContainsKey(p)) restore.Add(p); else drop.Add(p);
            }
            var env = new Dictionary<string, string> { ["GIT_LITERAL_PATHSPECS"] = "1" };
            if (restore.Count > 0)
                Must(GitCli.RunWith(top, env, string.Join("\0", restore), "checkout", "HEAD", "--pathspec-from-file=-", "--pathspec-file-nul"), "checkout");
            if (drop.Count > 0)
            {
                Must(GitCli.RunWith(top, env, string.Join("\0", drop), "rm", "--cached", "--quiet", "--ignore-unmatch", "--pathspec-from-file=-", "--pathspec-file-nul"), "rm");
                foreach (var p in drop) File.Delete(Path.Combine(top, p.Replace('/', Path.DirectorySeparatorChar)));
            }
            return left;
        }

        /// <summary>Gli oggetti dei file a un commit: il percorso e il suo hash; un file che lì non c'è non compare.</summary>
        private static Dictionary<string, string> Objects(string top, string commit, IReadOnlyList<string> paths)
        {
            var result = new Dictionary<string, string>(StringComparer.Ordinal);
            var lines = Must(GitCli.RunWith(top, null, string.Join("\n", paths.Select(p => commit + ":" + p)) + "\n", "cat-file", "--batch-check=%(objectname) %(objecttype)"), "cat-file")
                .Split('\n');
            for (var i = 0; i < paths.Count && i < lines.Length; i++)
            {
                var cells = lines[i].Split(' ');
                if (cells.Length == 2 && cells[1] == "blob") result[paths[i]] = cells[0];
            }
            return result;
        }

        private static string Must((int Code, string Out, string Err) r, string step)
        {
            if (r.Code != 0) throw new InvalidOperationException(Say($"git {step} non è riuscito: {r.Err.Trim()}", $"git {step} failed: {r.Err.Trim()}"));
            return r.Out;
        }
    }
}
