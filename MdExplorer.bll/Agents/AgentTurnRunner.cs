using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace MdExplorer.Features.Agents
{
    /// <summary>
    /// Una richiesta di "un turno" a un provider LLM headless: il prompt già composto,
    /// la working directory e le variabili d'ambiente del processo figlio (dove viaggia
    /// il <c>RunToken</c>, mai nel prompt — R2).
    /// </summary>
    public class AgentTurnRequest
    {
        public string ComposedPrompt { get; set; }
        public string WorkingDirectory { get; set; }

        /// <summary>Nome A2A del cittadino che sta girando (diagnostica e log).</summary>
        public string AgentName { get; set; }

        /// <summary>Progetto di appartenenza: risolve provider, chiavi e impostazioni.</summary>
        public string ProjectPath { get; set; }

        /// <summary>Il lancio a cui il turno appartiene (lo stesso id della richiesta di unione che ne nasce): finisce nel diario del turno.</summary>
        public string RunId { get; set; }

        /// <summary>
        /// Il manifesto <c>tools:</c> dichiarato dalla card, e la fiducia che l'umano gli ha
        /// dato. Sono <b>dati di dominio</b>, non variabili d'ambiente: l'ambiente serve a
        /// far attraversare un confine di processo (è il caso di Copilot e del RunToken), ma un
        /// runner in-process non ha confini da attraversare — e passarli di lì significherebbe
        /// che chi dimentica di popolarli ottiene un agente ridotto alla sola lettura senza
        /// che nessuno se ne accorga.
        /// </summary>
        public IReadOnlyList<string> DeclaredTools { get; set; }

        /// <summary>Fiducia dell'umano su questo agente (per macchina, da UserDB).</summary>
        public bool Trusted { get; set; }

        /// <summary>
        /// Provider e modello richiesti dal blocco <c>runtime:</c> della card, o scelti nella finestra di lancio
        /// (D12 dello sprint 2026-09-29-Motore-LLM-Unico). Vuoti = motore e modello del progetto. Se valorizzati e il runner non può soddisfarli, il turno deve
        /// <b>fallire dicendolo</b>: mai ripiegare su un altro modello, perché un agente che
        /// gira su un motore diverso da quello dichiarato produce un lavoro che nessuno ha
        /// autorizzato e che sembra riuscito.
        /// </summary>
        public string RequestedProvider { get; set; }
        public string RequestedModel { get; set; }

        /// <summary>
        /// Override d'ambiente per il processo del provider. Il figlio eredita l'ambiente
        /// del Service e vi aggiunge/sovrascrive queste chiavi — è il canale del RunToken.
        /// </summary>
        public IReadOnlyDictionary<string, string> Environment { get; set; }

        /// <summary>
        /// Chi vuole vedere il turno mentre gira (il diario): riceve ogni pezzo di risposta, di ragionamento, ogni
        /// strumento usato. Null = nessuno guarda. Non deve lanciare eccezioni né fermare il turno.
        /// </summary>
        public System.Action<AgentTurnEvent> OnEvent { get; set; }
    }

    /// <summary>
    /// Una cosa che succede in un turno, nella stessa forma per i tre motori (Claude Code e opencode la danno già così
    /// alla chat di MarkAgent; gli eventi del CLI di Copilot vengono tradotti).
    /// </summary>
    public readonly struct AgentTurnEvent
    {
        public const string KindMessage = "message";
        public const string KindThinking = "thinking";
        public const string KindTool = "tool";
        public const string KindError = "error";
        /// <summary>
        /// La fine di uno strumento: non è una voce nuova del diario, aggiorna quella d'inizio con lo stesso
        /// <see cref="CallId"/> (prima del 30/11/2026 era una riga «↳ ok» a sé, che non diceva a che cosa si riferiva).
        /// </summary>
        public const string KindToolEnd = "toolEnd";

        /// <summary>Lo stato di uno strumento (<see cref="Status"/>).</summary>
        public const string StatusRunning = "running";
        public const string StatusDone = "done";
        public const string StatusFailed = "failed";

        public string Kind { get; }
        public string Text { get; }
        /// <summary>Per uno strumento: l'identificativo della chiamata che lega inizio e fine; null quando il motore non lo dà.</summary>
        public string CallId { get; }
        /// <summary>Per uno strumento: <see cref="StatusRunning"/>, <see cref="StatusDone"/>, <see cref="StatusFailed"/>; null altrimenti.</summary>
        public string Status { get; }
        /// <summary>Per uno strumento: la famiglia dell'operazione (<see cref="AgentToolPhrase"/>), con cui il diario raggruppa.</summary>
        public string Group { get; }
        /// <summary>Per la fine di uno strumento: che cosa è andato storto, o quanto ha trovato, in breve; null se non c'è niente da dire.</summary>
        public string Detail { get; }

        public AgentTurnEvent(string kind, string text) { Kind = kind; Text = text; CallId = null; Status = null; Group = null; Detail = null; }

        private AgentTurnEvent(string kind, string text, string callId, string status, string group, string detail)
        {
            Kind = kind; Text = text; CallId = callId; Status = status; Group = group; Detail = detail;
        }

        /// <summary>Uno strumento che parte: <paramref name="phrase"/> è la frase per chi guarda («Legge docs/nota.md»).</summary>
        public static AgentTurnEvent ToolStarted(string callId, string phrase, string group)
            => new(KindTool, phrase, callId, StatusRunning, group, null);

        /// <summary>Uno strumento che finisce: aggiorna la voce partita con lo stesso <paramref name="callId"/>.</summary>
        public static AgentTurnEvent ToolFinished(string callId, bool failed, string detail)
            => new(KindToolEnd, null, callId, failed ? StatusFailed : StatusDone, null, detail);
    }

    /// <summary>Come si è concluso un turno. Solo <see cref="Completed"/> è un successo.</summary>
    public enum AgentTurnOutcome
    {
        /// <summary>Il turno è arrivato in fondo: il testo è la risposta dell'agente.</summary>
        Completed,

        /// <summary>
        /// Il ciclo di tool calling ha esaurito il budget di iterazioni senza concludere. NON è
        /// un successo: il lavoro è a metà, e trattarlo come riuscito farebbe pubblicare un
        /// deliverable parziale e — se federato — insegnerebbe alla memoria che il routing ha
        /// funzionato.
        /// </summary>
        Exhausted,

        /// <summary>Un tool ha fallito in modo che il modello non ha saputo recuperare.</summary>
        ToolFailure,

        /// <summary>Il provider ha fallito (processo in errore, API irraggiungibile, quota).</summary>
        ProviderError,

        /// <summary>Annullato (shutdown): non consuma tentativi, il messaggio torna in coda.</summary>
        Cancelled,
    }

    /// <summary>
    /// Esito di un turno.
    /// <para>
    /// Perché non basta una stringa: un runner può fallire <b>restituendo testo</b> invece di
    /// sollevare — è il caso del tetto di iterazioni di un ciclo di tool calling, che ritorna un
    /// messaggio di scuse come se fosse una risposta. A valle il dispatcher marcherebbe il
    /// messaggio come processato, pubblicherebbe il branch del deliverable, farebbe scattare
    /// l'auto-merge e spedirebbe all'origine un verdetto di successo che <b>rinforza</b> la
    /// confidence del fatto di routing. Un fallimento muto non si limita a fallire: insegna la
    /// cosa sbagliata.
    /// </para>
    /// </summary>
    public class AgentTurnResult
    {
        public AgentTurnOutcome Outcome { get; init; }

        /// <summary>Testo prodotto dal turno (anche negli esiti non riusciti, se c'è).</summary>
        public string Text { get; init; }

        /// <summary>Iterazioni di tool calling consumate, quando il runner sa contarle.</summary>
        public int? Iterations { get; init; }

        /// <summary>Dettaglio leggibile del perché non è <see cref="AgentTurnOutcome.Completed"/>.</summary>
        public string Diagnostic { get; init; }

        public bool IsSuccess => Outcome == AgentTurnOutcome.Completed;

        /// <summary>
        /// Engine and model the turn ran on, readable ("Claude Code (sonnet)"): set by the runner that chooses the
        /// engine, written in the execution log. Null when the turn never got to choose one.
        /// </summary>
        public string Engine { get; init; }

        /// <summary>The same result, saying which engine ran it.</summary>
        public AgentTurnResult WithEngine(string engine)
            => new() { Outcome = Outcome, Text = Text, Iterations = Iterations, Diagnostic = Diagnostic, Engine = engine };

        public static AgentTurnResult Completed(string text, int? iterations = null)
            => new() { Outcome = AgentTurnOutcome.Completed, Text = text, Iterations = iterations };

        public static AgentTurnResult Failed(AgentTurnOutcome outcome, string diagnostic, string text = null, int? iterations = null)
            => new() { Outcome = outcome, Diagnostic = diagnostic, Text = text, Iterations = iterations };
    }

    /// <summary>
    /// Seam provider-agnostico del run LLM (§7). Isola "esegui un turno headless e dimmi com'è
    /// andato" dal provider concreto (Copilot CLI): l'implementazione reale vive nel
    /// Service (<c>CopilotTurnRunner</c>), una fake deterministica sostituisce il provider
    /// nei test senza spawn di processo (R10). Prima esisteva solo un cast diretto a
    /// <c>CopilotCliProvider</c> che rendeva impossibile la fake.
    /// </summary>
    public interface IAgentTurnRunner
    {
        Task<AgentTurnResult> RunTurnAsync(AgentTurnRequest request, CancellationToken ct = default);
    }
}
