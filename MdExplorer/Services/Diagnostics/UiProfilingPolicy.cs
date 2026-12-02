using System;

namespace MdExplorer.Services.Diagnostics
{
    /// <summary>
    /// Il permesso che la pagina dell'applicazione deve ricevere per campionare le proprie funzioni (JS Self-Profiling):
    /// senza questa intestazione sul documento, Chromium rifiuta («JS profiling is disabled by Document Policy»; provato in
    /// Electron 39.8.10 il 02/12/2026). Vale per il solo documento dell'applicazione, non per i documenti resi né per gli script.
    /// </summary>
    public static class UiProfilingPolicy
    {
        public const string Header = "Document-Policy";
        public const string Value = "js-profiling";

        public static bool AppliesTo(string requestPath)
            => string.Equals(requestPath, "/client2/index.html", StringComparison.OrdinalIgnoreCase);
    }
}
