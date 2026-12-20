using System;

namespace MdExplorer.Features.Commands
{
    /// <summary>
    /// Il diagramma è sbagliato: PlantUML lo dice su stderr con <c>ERROR</c>, la riga e il messaggio. È l'unico errore che
    /// dice qualcosa del diagramma; gli altri (memoria, processo chiuso, tempo scaduto) dicono qualcosa del motore.
    /// </summary>
    public sealed class PlantumlSyntaxException : InvalidOperationException
    {
        public PlantumlSyntaxException(string detail)
            : base($"PlantUML rendering failed (java exit code 200): {detail}") => Detail = detail;

        /// <summary>Le righe di PlantUML: <c>ERROR</c>, la riga, il messaggio.</summary>
        public string Detail { get; }
    }

    /// <summary>
    /// Il motore non ha risposto entro <see cref="PlantumlPipeWorker.RenderTimeout"/> ed è stato fermato. Non si riprova:
    /// lo stesso diagramma lo bloccherebbe di nuovo.
    /// </summary>
    public sealed class PlantumlTimeoutException : InvalidOperationException
    {
        public PlantumlTimeoutException(string message) : base(message) { }
    }
}
