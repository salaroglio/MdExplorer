using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace MdExplorer.Services.AgentRun
{
    /// <summary>
    /// Request to execute a <c>*.agent.md</c> agent headless (Copilot CLI, Claude Code or opencode) inside a project.
    /// </summary>
    public class AgentRunRequestModel
    {
        public Guid RunId { get; set; } = Guid.NewGuid();
        public string ProjectPath { get; set; }
        public string AgentFilePath { get; set; }
        /// <summary>Normalized prompt with parameter placeholders already substituted.</summary>
        public string PreparedPrompt { get; set; }
        /// <summary>
        /// "manual" | "cron" | "commit" | "projectOpen" | "message" (dispatcher) |
        /// "federated-result" (Fase 7a: risveglio di ritorno di un intervento federato).
        /// Stringhe letterali, non costanti.
        /// </summary>
        public string TriggerSource { get; set; } = "manual";
        /// <summary>SignalR connection to notify; null → broadcast to all clients.</summary>
        public string ConnectionId { get; set; }
        /// <summary>Set when the run originates from a saved schedule.</summary>
        public Guid? ScheduleId { get; set; }

        /// <summary>
        /// Dove far lavorare l'agente: <c>true</c> = in un posto di lavoro isolato, <c>false</c> =
        /// nel progetto, sul ramo dell'utente. <c>null</c> = come dice l'impostazione del
        /// progetto.
        /// <para>
        /// Esiste perché sono due gesti diversi. «Lancia e guarda cosa fa» su un ritocco veloce
        /// vuole il progetto: il risultato è lì, sotto gli occhi. Un lavoro vero vuole
        /// l'isolamento, perché altrimenti finisce mescolato al tuo sul tuo ramo, e quando lo
        /// committi lo firmi tu — fra sei mesi <c>git blame</c> dirà il tuo nome su righe che ha
        /// scritto una macchina.
        /// </para>
        /// </summary>
        public bool? UseWorktree { get; set; }

        /// <summary>
        /// The engine chosen in the launch dialog (<c>claude</c>, <c>copilot</c>, <c>opencode</c>) and its model: it wins
        /// over the card's <c>runtime:</c> (sprint 2026-09-29-Motore-LLM-Unico, D12). Null = the card's, then the
        /// project's.
        /// </summary>
        public string Engine { get; set; }
        public string Model { get; set; }

        /// <summary>
        /// I valori del giro scritti nella finestra di lancio, per nome di variabile del workflow: solo per un lancio a mano
        /// di un agente che apre un giro. Restano nell'evento di avvio del giro e arrivano ai passi dopo.
        /// </summary>
        public Dictionary<string, string> RoundValues { get; set; }

        /// <summary>
        /// Il ramo da cui parte il posto isolato (sprint 2026-11-25-Nuovo-Ramo-E-Lavoro-All-Agente, B2): quello appena creato
        /// dalla casella di «Prima di avviare l'agente», con dentro il lavoro non ancora registrato. Null = il ramo di default di origin.
        /// Solo per il lancio a mano: gli agenti avviati da altri agenti partono da quello che è nel repository.
        /// </summary>
        public string BaseBranch { get; set; }
    }

    /// <summary>
    /// Runs a <c>*.agent.md</c> agent headless in the background. One concurrent run per
    /// agent file; progress is streamed via the <c>agentJobProgress</c> SignalR event on
    /// MonitorMDHub. Pattern twin of <see cref="MarkActions.IMarkFolderJobService"/>.
    /// </summary>
    public interface IAgentRunJobService
    {
        /// <summary>
        /// Starts the run. Throws <see cref="InvalidOperationException"/> synchronously if a
        /// run for the same agent file is already in progress (callers map it to HTTP 409).
        /// </summary>
        Task RunAsync(AgentRunRequestModel request, CancellationToken ct = default);

        /// <summary>Il nome a2a dell'agente di quel file (quello con cui firma e con cui il workflow lo nomina).</summary>
        string CitizenName(string projectPath, string agentFilePath);

        /// <summary>Requests cancellation of the run for the given agent file, if any.</summary>
        void Cancel(string agentFilePath);

        bool IsRunning(string agentFilePath);
    }
}
