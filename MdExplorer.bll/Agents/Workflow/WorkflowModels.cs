using System;
using System.Collections.Generic;
using System.Linq;

namespace MdExplorer.Features.Agents.Workflow
{
    /// <summary>
    /// Il compendio delle dinamiche tra persone e agenti (<c>*.workflow.json</c>, standard v3): il <b>vocabolario comune</b>
    /// con cui un LLM, tramite la skill <c>mde-workflow</c>, pianifica il lavoro, e che MDE esegue con regole fisse. Dice
    /// quali passi ci sono, che cosa fa partire ciascuno, chi lo avvia, che cosa riceve l'agente, i cicli. La scheda di un
    /// agente dice come fa il suo passo; il workflow come il lavoro passa di mano.
    /// </summary>
    public class WorkflowDescriptor
    {
        public int Version { get; set; }
        public string Title { get; set; }
        public string Description { get; set; }
        /// <summary>Le variabili del giro (nome → che cos'è), riempite da un pulsante della persona e usate nei <c>brief</c>.</summary>
        public Dictionary<string, string> Variables { get; } = new();
        /// <summary>
        /// Da dove viene ogni variabile (v4, metodo del 30/11/2026: <c>"from"</c>). Vuoto per un workflow v3: lì l'origine si
        /// deduce (<see cref="WorkflowVariableSources"/>).
        /// </summary>
        public Dictionary<string, WorkflowVariableOrigin> Origins { get; } = new(StringComparer.Ordinal);
        /// <summary>
        /// Che cosa si scrive in una variabile (<c>variables.&lt;nome&gt;.type</c>, 01/12/2026): <c>text</c>, <c>file</c>,
        /// <c>dir</c>, <c>files</c> (più documenti, in ordine). Solo quelle dichiarate: per le altre il tipo si ricava dal
        /// parametro dell'agente con lo stesso nome (<see cref="WorkflowVariableSources.TypeOf"/>).
        /// </summary>
        public Dictionary<string, string> VariableTypes { get; } = new(StringComparer.Ordinal);

        public static readonly string[] VariableTypeNames = { "text", "file", "dir", "files" };

        /// <summary>
        /// Il valore proposto di una variabile iniziale (<c>variables.&lt;nome&gt;.default</c>, 01/12/2026): la finestra di
        /// avvio si apre già compilata con questo, e chi avvia lo cambia se serve. Sta nel workflow, quindi in git: vale
        /// per tutti. Più documenti = un percorso per riga.
        /// </summary>
        public Dictionary<string, string> VariableDefaults { get; } = new(StringComparer.Ordinal);
        /// <summary>
        /// Chi può avviare il workflow (<c>"launch": { "by": … }</c>, 09/12/2026): i ruoli, che il documento delle responsabilità
        /// assegna alle persone. Vuoto: lo avvia chiunque abbia il progetto.
        /// </summary>
        public List<string> LaunchBy { get; } = new();
        /// <summary>
        /// I pezzi dell'ultima parte del nome del ramo di un giro (<c>"branch": { "from": [ … ] }</c>, 16/12/2026), uniti da
        /// «-»: variabili iniziali di testo e <c>@date</c>, la data dell'avvio. Vuoto: l'ultima parte è la data.
        /// </summary>
        public List<string> BranchPieces { get; } = new();
        public List<WorkflowStep> Steps { get; } = new();
        public List<WorkflowLoop> Loops { get; } = new();
        /// <summary>
        /// Le schede unite ai passi (<see cref="WorkflowBinder"/>): ciò che un giro salva accanto al workflow. Null finché
        /// il workflow non è unito.
        /// </summary>
        public WorkflowCardSet Cards { get; set; }

        public WorkflowStep Step(string id) => Steps.FirstOrDefault(s => s.Id == id);

        /// <summary>
        /// Il ciclo di un tipo dichiarato per un passo, se c'è. Un passo sta al più in un ciclo per tipo: con tutti e due,
        /// il «fino a che» vale per ogni giro del «for» (tre giri voluti, ciascuno rifatto finché non è approvato).
        /// </summary>
        public WorkflowLoop LoopOf(string stepId, WorkflowLoopKind kind) =>
            Loops.FirstOrDefault(l => l.Kind == kind && l.Steps.Contains(stepId));
    }

    /// <summary>Di chi è uno step: lo decide la chiave che lo apre (<c>agent</c>, <c>person</c> o <c>run</c>), una sola.</summary>
    public enum WorkflowStepKind
    {
        /// <summary>Il turno di lavoro di un agente (un LLM), con la sua scheda.</summary>
        Agent,
        /// <summary>Il compito di una persona, chiuso con un esito.</summary>
        Person,
        /// <summary>Un programma del repository, eseguito da MDE con gli argomenti presi dalle variabili del giro (17/12/2026).</summary>
        Program,
    }

    /// <summary>Come gira il programma di uno step programma (D8 dello sprint «Lo step programma»).</summary>
    public static class WorkflowSandbox
    {
        /// <summary>Scrive solo nella sua copia, senza rete. Di partenza.</summary>
        public const string Strict = "strict";
        /// <summary>Come <see cref="Strict"/>, con la rete.</summary>
        public const string Network = "network";
        /// <summary>Senza isolamento: parte solo con «esegui codice» acceso nel progetto.</summary>
        public const string Off = "off";
        public static readonly string[] All = { Strict, Network, Off };
    }

    /// <summary>
    /// Un passo: il turno di lavoro di un agente (<see cref="Agent"/> + <see cref="Skill"/>), il compito di una persona
    /// (<see cref="Person"/>, un ruolo di <c>responsabilita.md</c>) oppure un programma (<see cref="Run"/>). Che cosa lo fa
    /// partire, che cosa riceve, che cosa produce.
    /// </summary>
    public class WorkflowStep
    {
        public string Id { get; set; }
        /// <summary>Passo di un agente: il suo nome. Null per il passo di una persona.</summary>
        public string Agent { get; set; }
        /// <summary>Passo di un agente: il suo lavoro, l'unico della scheda (lo scrive l'unione con la scheda, non il workflow).</summary>
        public string Skill { get; set; }
        /// <summary>Passo di una persona: il ruolo che lo fa. Null per gli altri.</summary>
        public string Person { get; set; }
        /// <summary>Passo programma: il programma, dalla radice del repository. Null per gli altri.</summary>
        public string Run { get; set; }
        /// <summary>Passo programma: gli argomenti, uno per voce, con le variabili del giro (<c>{codice}</c>).</summary>
        public List<string> Args { get; } = new();
        /// <summary>Passo programma: il ruolo (o la persona) del documento delle responsabilità che ne risponde.</summary>
        public string Owner { get; set; }
        /// <summary>Passo programma: <see cref="WorkflowSandbox"/>; di partenza <see cref="WorkflowSandbox.Strict"/>.</summary>
        public string Sandbox { get; set; } = WorkflowSandbox.Strict;
        /// <summary>L'etichetta nel diagramma; senza, l'id.</summary>
        public string Title { get; set; }
        public WorkflowTrigger Trigger { get; set; }
        /// <summary>
        /// Passo di un agente, facoltativo: ciò che l'incarico aggiunge alla descrizione del lavoro e ai suoi ingressi, con
        /// le variabili del giro (<c>{codice}</c>).
        /// </summary>
        public string Brief { get; set; }
        /// <summary>Passo di una persona: che cosa le si chiede, con le variabili del giro.</summary>
        public string Task { get; set; }
        /// <summary>Per ogni ingresso: un testo con le variabili, o le uscite di passi da cui questo dipende.</summary>
        public Dictionary<string, WorkflowInput> Inputs { get; } = new(StringComparer.Ordinal);
        /// <summary>
        /// Passo di un agente (v4): i collegamenti SCRITTI tra i valori che il lavoro calcola (<c>a2a.values</c> della
        /// scheda) e le variabili del giro, valore → variabile. Solo dove i nomi non combaciano.
        /// </summary>
        public Dictionary<string, string> Values { get; } = new(StringComparer.Ordinal);
        /// <summary>
        /// Passo di un agente, dopo l'unione con la scheda (<see cref="WorkflowBinder"/>): tutti i valori che il lavoro
        /// calcola per il giro, valore → variabile, compresi quelli collegati per nome.
        /// </summary>
        public Dictionary<string, string> Computes { get; } = new(StringComparer.Ordinal);
        /// <summary>Passo di una persona: i pulsanti con cui lo chiude. Un passo dopo può partire da un esito.</summary>
        public List<WorkflowOutcome> Outcomes { get; } = new();
        /// <summary>Passo di un agente: il ruolo che approva al posto del responsabile dell'agente. Null = il responsabile.</summary>
        public string ApprovalBy { get; set; }
        /// <summary>
        /// Passo di un agente: facoltativo. Se una persona lo scarta (non lo avvia, o lo toglie dalla coda), per i passi che lo
        /// aspettano conta come passato e il giro prosegue. Un passo facoltativo che FALLISCE ferma lo stesso chi lo aspetta: un
        /// errore va guardato, non saltato. Scartato, non dà file: chi li prende riceve quelli degli altri passi, e se non ne
        /// resta nessuno non parte e lo dice (R7 della valutazione del 07/11).
        /// </summary>
        public bool Optional { get; set; }
        /// <summary>
        /// Le uscite del passo. Di un agente: quelle della sua skill, unite dalla scheda. Di una persona: i documenti che
        /// dichiara di scrivere.
        /// </summary>
        public List<WorkflowOutput> Outputs { get; } = new();
        /// <summary>Passo di un agente: i documenti fissi che la sua skill legge, uniti dalla scheda.</summary>
        public List<WorkflowRead> Reads { get; } = new();
        /// <summary>I percorsi delle uscite, dalla radice del progetto. «*» nel nome del file è ammesso.</summary>
        public List<string> Produces { get; } = new();

        public WorkflowStepKind Kind => Person != null ? WorkflowStepKind.Person : Run != null ? WorkflowStepKind.Program : WorkflowStepKind.Agent;
        public bool IsPerson => Kind == WorkflowStepKind.Person;
        public bool IsAgent => Kind == WorkflowStepKind.Agent;
        public bool IsProgram => Kind == WorkflowStepKind.Program;
        /// <summary>
        /// Chi ne risponde per ruolo: la persona di uno step di una persona, il responsabile di uno step programma. Null per
        /// uno step di un agente (ne risponde chi risponde dell'agente).
        /// </summary>
        public string Role => Kind switch
        {
            WorkflowStepKind.Person => Person,
            WorkflowStepKind.Program => Owner,
            WorkflowStepKind.Agent => null,
            _ => throw new InvalidOperationException($"step '{Id}': kind {Kind}"),
        };
        /// <summary>
        /// I file che produce passano da un'approvazione: solo quelli di un agente. Quelli di una persona e di un programma
        /// entrano con l'esito (chi vuole un controllo mette dopo lo step di una persona).
        /// </summary>
        public bool RequiresApproval => IsAgent;
        public string Label => string.IsNullOrWhiteSpace(Title) ? Id : Title;
    }

    /// <summary>Il valore di un ingresso: un testo (con le variabili del giro) oppure le uscite di altri passi.</summary>
    public class WorkflowInput
    {
        /// <summary>Un testo fisso, con eventuali <c>{variabili}</c>. Null se l'ingresso viene da uscite.</summary>
        public string Text { get; set; }
        /// <summary>Le uscite che l'ingresso riceve, come <c>passo.uscita</c>. Vuota se l'ingresso è un testo.</summary>
        public List<string> From { get; } = new();
        /// <summary>
        /// Non scritto nel workflow: l'ingresso ha il nome di una variabile del giro e la riceve (v4). Il controllo lo mostra.
        /// </summary>
        public bool Implicit { get; set; }
        /// <summary>
        /// Un <b>entry point</b> (01/12/2026): il valore lo dà il responsabile quando avvia il passo. <c>required</c> o
        /// <c>optional</c>; null se l'ingresso è un testo o viene da uscite.
        /// </summary>
        public string Ask { get; set; }
        /// <summary>Entry point: che cosa chiedere al responsabile (facoltativo: senza, la descrizione del parametro).</summary>
        public string Label { get; set; }

        public const string AskRequired = "required";
        public const string AskOptional = "optional";
    }

    public enum WorkflowVariableOriginKind
    {
        /// <summary>La dà chi lancia, nella finestra di lancio.</summary>
        Launch,
        /// <summary>La porta un pulsante: una risposta della scheda dell'agente di un passo, o un esito di una persona.</summary>
        Button,
        /// <summary>La calcola l'agente di un passo e la consegna a MDE.</summary>
        Step,
    }

    /// <summary>Da dove viene una variabile del giro: <c>"launch"</c>, <c>"passo.pulsante"</c> o <c>"passo"</c>.</summary>
    public class WorkflowVariableOrigin
    {
        public WorkflowVariableOriginKind Kind { get; set; }
        /// <summary><see cref="WorkflowVariableOriginKind.Button"/> e <see cref="WorkflowVariableOriginKind.Step"/>: il passo.</summary>
        public string Step { get; set; }
        /// <summary><see cref="WorkflowVariableOriginKind.Button"/>: la risposta o l'esito.</summary>
        public string Button { get; set; }

        /// <summary>Com'è scritto nel workflow.</summary>
        public override string ToString() => Kind switch
        {
            WorkflowVariableOriginKind.Launch => "launch",
            WorkflowVariableOriginKind.Button => Step + "." + Button,
            _ => Step,
        };
    }

    /// <summary>Un esito con cui una persona chiude il suo passo: un pulsante.</summary>
    public class WorkflowOutcome
    {
        public string Id { get; set; }
        public string Label { get; set; }
        /// <summary>I valori che l'esito porta: diventano variabili del giro.</summary>
        public List<string> Values { get; } = new();
    }

    /// <summary>Un documento che un passo consegna.</summary>
    public class WorkflowOutput
    {
        public string Id { get; set; }
        public string Path { get; set; }
        public string Note { get; set; }
        /// <summary><c>writes</c>, <c>updates</c> o <c>downloads</c>.</summary>
        public string Action { get; set; } = "writes";
    }

    /// <summary>Un documento fisso che un passo legge; <see cref="Section"/> = il titolo del capitolo, se uno solo.</summary>
    public class WorkflowRead
    {
        public string Path { get; set; }
        public string Section { get; set; }
        public string Note { get; set; }
    }

    /// <summary>Come riparte un passo rifiutato dentro un ciclo (<c>loops[].restart</c>).</summary>
    public enum WorkflowStart
    {
        /// <summary>Quando la persona preme «Fai ripartire».</summary>
        Manual,
        /// <summary>Da solo.</summary>
        Auto,
    }

    public enum WorkflowTriggerKind
    {
        /// <summary>La persona lancia l'agente.</summary>
        Launch,
        /// <summary>La persona preme un pulsante sotto il messaggio di un passo.</summary>
        Reply,
        /// <summary>Uno o più passi sono finiti (artefatto approvato, o concluso se non ne produce).</summary>
        After,
    }

    public enum WorkflowWait
    {
        All,
        Any,
    }

    public class WorkflowTrigger
    {
        public WorkflowTriggerKind Kind { get; set; }
        /// <summary><see cref="WorkflowTriggerKind.Reply"/>: l'id della risposta dichiarata nella scheda.</summary>
        public string ReplyId { get; set; }
        /// <summary><see cref="WorkflowTriggerKind.Reply"/>: il passo sotto il cui messaggio sta il pulsante.</summary>
        public string FromStep { get; set; }
        /// <summary><see cref="WorkflowTriggerKind.After"/>: i passi che devono essere finiti.</summary>
        public List<string> After { get; } = new();
        public WorkflowWait Wait { get; set; } = WorkflowWait.All;

        /// <summary>I passi da cui questo passo dipende: gli archi entranti del grafo.</summary>
        public IEnumerable<string> Sources =>
            Kind == WorkflowTriggerKind.After ? After
            : FromStep != null ? new[] { FromStep }
            : Enumerable.Empty<string>();
    }

    public enum WorkflowLoopKind
    {
        /// <summary>«Fino a che»: dopo un rifiuto il passo si rifà, finché non è approvato (al massimo <c>max</c> volte, se c'è).</summary>
        UntilApproved,
        /// <summary>«For»: il passo si fa <c>times</c> giri, ciascuno approvato; i successori partono dopo l'ultimo.</summary>
        Times,
    }

    /// <summary>Un ciclo dichiarato dall'autore del workflow. Senza un ciclo, MDE non impone limiti.</summary>
    public class WorkflowLoop
    {
        public string Id { get; set; }
        public List<string> Steps { get; } = new();
        public WorkflowLoopKind Kind { get; set; }
        /// <summary><see cref="WorkflowLoopKind.UntilApproved"/>: quante volte al massimo si rifà. Null = nessun limite.</summary>
        public int? Max { get; set; }
        /// <summary><see cref="WorkflowLoopKind.UntilApproved"/>: dopo un rifiuto riparte da solo, o lo fa ripartire la persona.</summary>
        public WorkflowStart Restart { get; set; } = WorkflowStart.Manual;
        /// <summary><see cref="WorkflowLoopKind.Times"/>: quanti giri.</summary>
        public int Times { get; set; }
    }

    public enum WorkflowSeverity
    {
        Error,
        Warning,
        /// <summary>Non è un problema: il controllo mostra una cosa che MDE fa da solo (un collegamento per nome).</summary>
        Info,
    }

    /// <summary>Un problema del workflow: dove (percorso JSON), cosa, e come si corregge quando lo si sa.</summary>
    public class WorkflowIssue
    {
        public WorkflowSeverity Severity { get; set; }
        /// <summary>Il percorso nel JSON, per esempio <c>steps[2].trigger</c>; vuoto = il file intero.</summary>
        public string Path { get; set; }
        public string Message { get; set; }
        public string Fix { get; set; }

        public override string ToString() =>
            $"{(Severity == WorkflowSeverity.Error ? "errore" : Severity == WorkflowSeverity.Warning ? "avviso" : "info")} {(string.IsNullOrEmpty(Path) ? "(file)" : Path)}: {Message}" +
            (string.IsNullOrEmpty(Fix) ? "" : $" — {Fix}");
    }

    public class WorkflowCheckResult
    {
        /// <summary>Ciò che si è potuto leggere. Null se il file non è nemmeno un oggetto JSON.</summary>
        public WorkflowDescriptor Descriptor { get; set; }
        public List<WorkflowIssue> Issues { get; } = new();
        public bool IsValid => Issues.All(i => i.Severity != WorkflowSeverity.Error);
    }
}
