using Microsoft.Extensions.Logging;
using System;
using System.IO;
using System.Threading.Tasks;

namespace MdExplorer.Features.Commands
{
    /// <summary>
    /// plantuml-little che disegna: il processo acceso, e il lancio singolo quando il processo acceso non risponde (sprint
    /// docs-internal/Sprints/2026-12-18-PlantUML-In-Rust.md, F1).
    /// </summary>
    public sealed class PlantumlRustRunner : IDisposable
    {
        private readonly ILogger _logger;
        private readonly TimeSpan _timeout;
        private readonly PlantumlPipeWorker _worker;

        /// <param name="timeout">Il tempo massimo per un diagramma; di partenza <see cref="PlantumlPipeWorker.RenderTimeout"/>.</param>
        public PlantumlRustRunner(ILogger logger, TimeSpan? timeout = null)
        {
            _logger = logger;
            _timeout = timeout ?? PlantumlPipeWorker.RenderTimeout;
            _worker = new PlantumlPipeWorker(_timeout);
        }

        public void Dispose() => _worker.Dispose();

        /// <summary>
        /// L'SVG di plantuml-little, oppure il motivo per cui non c'è. <c>Rejected</c> dice che little ha rifiutato il
        /// diagramma come sbagliato (una discordanza con Java); senza, il motore non ha funzionato. Un tempo scaduto non si riprova: lo stesso
        /// diagramma bloccherebbe anche il lancio singolo. Un'uscita senza SVG è un errore, perché un SVG vuoto
        /// finirebbe nella cache di <c>.md/</c> e il diagramma resterebbe bianco.
        /// </summary>
        public async Task<(byte[] Svg, string Error, bool Rejected)> RunAsync(string rustPath, string plantumlCode)
        {
            const string arguments = "-pipe -charset UTF-8 -tsvg";
            byte[] svg = null;
            try
            {
                if (PlantumlPipeWorker.CanRender(plantumlCode))
                {
                    try
                    {
                        svg = await _worker.RenderAsync(rustPath, arguments, plantumlCode).ConfigureAwait(false);
                    }
                    catch (Exception ex) when (ex is not PlantumlSyntaxException && ex is not PlantumlTimeoutException
                        && (ex is InvalidOperationException || ex is System.ComponentModel.Win32Exception || ex is IOException))
                    {
                        _logger.LogWarning(ex, "[PlantumlRust] plantuml-little acceso non ha risposto: lo lancio da solo");
                    }
                }
                if (svg == null)
                {
                    var run = await PlantumlProcess.RunAsync(rustPath, arguments, plantumlCode, _timeout).ConfigureAwait(false);
                    if (run.ExitCode != 0)
                    {
                        var stderr = run.Stderr.Trim();
                        return stderr.StartsWith("ERROR", StringComparison.Ordinal) ? (null, stderr, true)
                            : (null, stderr.Length > 0 ? stderr : MdExplorer.Features.Services.UiText.Say(
                                $"è uscito con il codice {run.ExitCode} senza messaggio.",
                                $"it exited with code {run.ExitCode} and no message."), false);
                    }
                    svg = run.Stdout;
                }
            }
            catch (PlantumlSyntaxException ex) { return (null, ex.Detail, true); }
            catch (PlantumlTimeoutException ex) { return (null, ex.Message, false); }

            return svg.Length > 0 ? (svg, null, false) : (null, MdExplorer.Features.Services.UiText.Say(
                "non ha prodotto nessun SVG.", "it produced no SVG."), false);
        }
    }
}
