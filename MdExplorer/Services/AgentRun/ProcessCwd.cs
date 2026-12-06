using System;
using System.IO;

namespace MdExplorer.Services.AgentRun
{
    /// <summary>
    /// La cartella di lavoro del processo, quando si toglie una copia (di un agente o di un giro). La resa di un documento la
    /// sposta sulla radice che la finestra guarda (<c>SetCurrentDirectory</c> in MdExplorerController): se quella radice è una
    /// copia e la copia sparisce, ogni processo avviato dopo (git compreso) fallisce, perché il sistema non trova più la
    /// cartella corrente. Prima di togliere una copia il processo esce da lì e va nel progetto.
    /// </summary>
    public static class ProcessCwd
    {
        public static void LeaveIfInside(string copyPath, string projectPath)
        {
            if (string.IsNullOrWhiteSpace(copyPath) || string.IsNullOrWhiteSpace(projectPath)) return;
            string current;
            try { current = Directory.GetCurrentDirectory(); }
            catch (Exception ex) when (ex is FileNotFoundException || ex is DirectoryNotFoundException || ex is IOException)
            {
                // Già sparita: si rimette sul progetto, altrimenti nessun processo parte più.
                Directory.SetCurrentDirectory(projectPath);
                return;
            }
            var copy = Path.GetFullPath(copyPath).TrimEnd(Path.DirectorySeparatorChar);
            var full = Path.GetFullPath(current).TrimEnd(Path.DirectorySeparatorChar);
            var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
            if (string.Equals(full, copy, comparison) || full.StartsWith(copy + Path.DirectorySeparatorChar, comparison))
                Directory.SetCurrentDirectory(projectPath);
        }
    }
}
