using System;
using System.Collections.Generic;
using System.IO;

namespace MdExplorer.Services.Git
{
    /// <summary>
    /// I rami aperti in un'altra cartella dello stesso repository (le copie di <c>git worktree</c>: la copia di un giro,
    /// quella di un agente, una fatta a mano). Git non lascia lo stesso ramo aperto in due cartelle: il cambio di ramo su uno di
    /// questi fallirebbe con «it is the current HEAD of a linked repository».
    /// </summary>
    public static class WorktreeBranches
    {
        /// <summary>
        /// Dall'uscita di <c>git worktree list --porcelain</c>: per ogni ramo aperto in una cartella diversa da
        /// <paramref name="repositoryPath"/>, la cartella che lo tiene.
        /// </summary>
        public static Dictionary<string, string> OpenElsewhere(string porcelain, string repositoryPath)
        {
            var result = new Dictionary<string, string>(StringComparer.Ordinal);
            string path = null;
            foreach (var raw in (porcelain ?? "").Split('\n'))
            {
                var line = raw.TrimEnd('\r');
                if (line.StartsWith("worktree ", StringComparison.Ordinal)) path = line.Substring("worktree ".Length).Trim();
                else if (line.Length == 0) path = null;
                else if (path != null && line.StartsWith("branch refs/heads/", StringComparison.Ordinal))
                {
                    var branch = line.Substring("branch refs/heads/".Length).Trim();
                    if (!SamePath(path, repositoryPath)) result[branch] = Display(path);
                }
            }
            return result;
        }

        /// <summary>
        /// Il giro di cui <paramref name="openIn"/> è la copia (<c>.worktrees/giro-&lt;id&gt;</c> del progetto); null se è
        /// un'altra cartella. Lo dice la cartella, non il nome del ramo: dal 16/12/2026 il ramo si chiama
        /// <c>workflow/&lt;workflow&gt;/&lt;ultimo pezzo&gt;</c>, e quelli di prima <c>workflow/&lt;id&gt;</c>.
        /// </summary>
        public static string RoundOfCopy(string repositoryPath, string openIn)
        {
            if (string.IsNullOrWhiteSpace(openIn)) return null;
            var name = Path.GetFileName(openIn.Replace('/', Path.DirectorySeparatorChar).TrimEnd('/', '\\'));
            const string prefix = MdExplorer.Services.AgentRun.AgentWorkflowExecutor.RoundCopyFolderPrefix;
            if (!name.StartsWith(prefix, StringComparison.Ordinal) || name.Length == prefix.Length) return null;
            var roundId = name.Substring(prefix.Length);
            return SamePath(openIn, MdExplorer.Services.AgentRun.AgentWorkflowExecutor.RoundCopyPath(repositoryPath, roundId)) ? roundId : null;
        }

        private static string Display(string path) => path.Replace('/', Path.DirectorySeparatorChar);

        private static bool SamePath(string a, string b)
        {
            string N(string p)
            {
                try { return Path.GetFullPath((p ?? "").Replace('/', Path.DirectorySeparatorChar)).TrimEnd('/', '\\'); }
                catch { return (p ?? "").Replace('\\', '/').TrimEnd('/'); }
            }
            return string.Equals(N(a), N(b), OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
        }
    }
}
