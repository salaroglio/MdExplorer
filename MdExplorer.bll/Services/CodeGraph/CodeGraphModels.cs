using System;
using System.Collections.Generic;
using System.Linq;

namespace MdExplorer.Features.Services.CodeGraph
{
    /// <summary>L'esito del caricamento di uno script.</summary>
    public sealed class CodeScriptResult
    {
        public string ScriptPath { get; set; }
        public string Kind { get; set; }
        public bool Loaded { get; set; }
        public bool Skipped { get; set; }
        public bool Removed { get; set; }
        public int RecordCount { get; set; }
        public string Error { get; set; }
        public bool HasError => Error != null;
        /// <summary>Lo script (ast) porta frecce dell'SQL, verso un nodo esterno o già ricollegate: lo guarda il ricollegamento.</summary>
        internal bool TouchesSql { get; set; }
    }

    /// <summary>
    /// Il punto di git a cui il grafo del codice è allineato (10/12/2026): l'albero che git dà a <c>.mde-code/</c> nel commit
    /// corrente, lo schema degli script, e gli script che in quel momento non erano come nel commit (non salvati, nuovi,
    /// cancellati). Con questo l'allineamento dopo chiede a git le differenze invece di rileggere tutti gli script.
    /// </summary>
    public sealed class CodeAlignmentPoint
    {
        public string Tree { get; set; }
        public int Schema { get; set; }
        /// <summary>Percorsi relativi al progetto, con <c>/</c>.</summary>
        public List<string> Dirty { get; set; } = new();
    }

    /// <summary>L'esito della «generazione della conoscenza» su un progetto.</summary>
    public sealed class CodeScriptLoadOutcome
    {
        public bool ScriptsFolderMissing { get; set; }
        /// <summary>Script di uno schema ritirato cancellati in questo giro (<see cref="ICodeGraphStore.RetireOldScriptsAsync"/>).</summary>
        public int Retired { get; set; }
        public List<CodeScriptResult> Results { get; } = new();
        public int Loaded => Results.Count(r => r.Loaded);
        public int Skipped => Results.Count(r => r.Skipped);
        public int Removed => Results.Count(r => r.Removed);
        public int Failed => Results.Count(r => r.HasError);
        public string FirstError => Results.FirstOrDefault(r => r.HasError)?.Error;
        /// <summary>
        /// Le frecce dell'SQL scritto nel codice spostate in questo giro fra il nodo esterno e il simbolo di un linguaggio database
        /// (<see cref="CodeSqlLinker"/>), e gli script riscritti per farlo: modifiche in <c>.mde-code</c> da salvare su Git.
        /// </summary>
        public int SqlRelinked { get; set; }
        /// <summary>I nodi esterni a cui non arrivava più niente, tolti dal grafo in questo giro.</summary>
        public int ExternalsRemoved { get; set; }
        public List<string> SqlRelinkedScripts { get; } = new();
    }

    /// <summary>
    /// Il grafo non ha risposto nel tempo dato. <see cref="Exception.Message"/> dice come restringere la query, per chi la
    /// scrive (MarkAgent); <see cref="OperatorMessage"/> è per chi stava facendo un lavoro dalla finestra (analisi, ricarica,
    /// compattazione), a cui di restringere una query non si può chiedere niente.
    /// </summary>
    public sealed class CodeGraphTimeoutException : TimeoutException
    {
        public CodeGraphTimeoutException(TimeSpan timeout, string message, Exception inner) : base(message, inner) { Timeout = timeout; }
        public TimeSpan Timeout { get; }
        public string OperatorMessage => UiText.Say(
            $"Il database del grafo non ha risposto in {Timeout.TotalSeconds:0} secondi: è occupato da un altro lavoro, oppure il grafo è molto grande. Riprovare tra poco; se si ripete, inviare la diagnostica.",
            $"The graph database did not answer within {Timeout.TotalSeconds:0} seconds: it is busy with another job, or the graph is very large. Try again shortly; if it happens again, send the diagnostics.");
    }

    /// <summary>
    /// «Salute del database» (03/12/2026): che cosa c'è nel database del grafo, che è unico per tutti i progetti, e quanto
    /// il grafo di un progetto combacia con i suoi script su disco. Costa letture su tutto il database: si chiede, non si
    /// calcola a ogni apertura.
    /// </summary>
    public sealed class CodeDatabaseHealth
    {
        /// <summary>Tutte le triple del database, di ogni progetto.</summary>
        public long TotalTriples { get; set; }
        /// <summary>Un progetto per impronta (quella di <see cref="CodeGraphIris.ProjectHash"/>), dal più pesante.</summary>
        public List<CodeDatabaseProject> Projects { get; set; } = new();
        /// <summary>Triple in grafi che non sono di un progetto del grafo del codice.</summary>
        public long OtherTriples { get; set; }
        public CodeScriptAlignment Alignment { get; set; }
    }

    public sealed class CodeDatabaseProject
    {
        public string Hash { get; set; }
        public long Triples { get; set; }
    }

    /// <summary>Gli script di un progetto: su disco contro quelli che il grafo ricorda.</summary>
    public sealed class CodeScriptAlignment
    {
        public int OnDisk { get; set; }
        public int InGraph { get; set; }
        /// <summary>Su disco, e il grafo non li ha: da caricare.</summary>
        public int MissingInGraph { get; set; }
        /// <summary>Il grafo li ricorda, e su disco non ci sono più: il prossimo caricamento li toglie.</summary>
        public int NotOnDisk { get; set; }
        /// <summary>Hanno lasciato nodi nel grafo senza esserci fra quelli ricordati: resti di un caricamento interrotto.</summary>
        public int DataWithoutState { get; set; }
    }

    public sealed class CodeGraphStatus
    {
        public bool ScriptsFolderExists { get; set; }
        public int ScriptsOnDisk { get; set; }
        public int ScriptsLoaded { get; set; }
        /// <summary>Script su disco con hash diverso da quello caricato, o mai caricati: «conoscenza da generare».</summary>
        public int ScriptsPending { get; set; }
        public int Files { get; set; }
        public int Symbols { get; set; }
        public int ExternalSymbols { get; set; }
        public int Parameters { get; set; }
        public int Edges { get; set; }
        public int DescribedSymbols { get; set; }
        /// <summary>Dove sta il grafo: base URI del Fuseki gestito, dataset e grafo nominato del progetto.</summary>
        public string Endpoint { get; set; }
        public string Graph { get; set; }
    }

    /// <summary>Un file che usa un simbolo, per relazione: quanti punti, da quanti simboli, la prima riga (<c>used-by</c>).</summary>
    public sealed class CodeUsedByRow
    {
        public string Path { get; set; }
        public string Relation { get; set; }
        public int Points { get; set; }
        public int Callers { get; set; }
        public int? FirstLine { get; set; }
    }

    public sealed class CodeSymbolHit
    {
        public string Id { get; set; }
        public string Kind { get; set; }
        public string Name { get; set; }
        public string QualifiedName { get; set; }
        public string Path { get; set; }
        public int? LineStart { get; set; }
        public string Signature { get; set; }
        public string Summary { get; set; }
    }

    /// <summary>
    /// L'ultima descrizione di una cartella <c>program</c> (punto 2c del 14/10/2026). Sta nel grafo di stato, non su Git:
    /// dice che cosa è successo su QUESTA macchina. Una traccia <see cref="Running"/> senza un lavoro vivo è una
    /// descrizione interrotta (MdExplorer chiuso o caduto): non riparte da sola, si chiede all'utente.
    /// </summary>
    public sealed class CodeDescriptionRun
    {
        public const string Running = "running";
        public const string Done = "done";
        public const string Cancelled = "cancelled";
        public const string Failed = "failed";

        public string ProgramFolder { get; set; }
        public string Status { get; set; }
        public string Engine { get; set; }
        public bool Force { get; set; }
        /// <summary>Rivede anche le descrizioni «da rivedere» (F12b): una ripresa lo ricorda.</summary>
        public bool Review { get; set; }
        public string StartedAt { get; set; }
        public string UpdatedAt { get; set; }
        /// <summary>Il file a cui era arrivata (1-based) sul totale; <see cref="CurrentFile"/> il suo percorso logico.</summary>
        public int FileIndex { get; set; }
        public int FileTotal { get; set; }
        public string CurrentFile { get; set; }
        public int FilesDescribed { get; set; }
        /// <summary>
        /// Le domande FINITE (riuscite o fallite): è il numero da mostrare. <see cref="FileIndex"/> è la prima non finita,
        /// che serve per riprendere; dal basso le domande finiscono fuori ordine, e una lenta fra le prime lo teneva fermo
        /// mentre il lavoro andava avanti (Windows, 22/10/2026: «vedo i file cambiare, ma non aumentano le domande»).
        /// </summary>
        public int QuestionsDone { get; set; }
        public string Error { get; set; }
        /// <summary>
        /// Solo in memoria, non nel grafo: quando e da quale file è partita QUESTA sessione (una ripresa riparte dal mezzo),
        /// per la velocità e il tempo che manca nel pannello dei lavori in sfondo (punto 2d).
        /// </summary>
        public string SessionStartedAt { get; set; }
        public int SessionStartIndex { get; set; }
    }

    /// <summary>
    /// La mappa per livelli del grafo del codice (vista guidata, passo 2 del 14/10/2026): invece di migliaia di nodi, le
    /// parti del livello corrente (i programmi, oppure le sottocartelle di una cartella) con le frecce SOMMATE fra loro.
    /// </summary>
    public sealed class CodeGraphMap
    {
        /// <summary><c>programs</c> (tutto il progetto) o <c>folders</c> (dentro una cartella).</summary>
        public string Level { get; set; }
        /// <summary>La cartella mostrata, dopo aver compattato le catene con un figlio solo; vuota = il progetto.</summary>
        public string Folder { get; set; }
        public List<CodeGraphMapGroup> Groups { get; set; } = new();
        public List<CodeGraphMapLink> Links { get; set; } = new();
        public int Files { get; set; }
        public int Symbols { get; set; }
        /// <summary>Le cartelle raccolte in «+N altre» (oltre le più grandi).</summary>
        public int HiddenGroups { get; set; }
        /// <summary>Quelle cartelle, dalla più grande: cliccando «+N altre» si vedono e ci si entra.</summary>
        public List<CodeGraphMapGroup> More { get; set; } = new();
    }

    public sealed class CodeGraphMapGroup
    {
        /// <summary>Id nel disegno: la cartella, oppure <c>__files</c> (i file sciolti qui), <c>__more</c>, <c>__out</c> (fuori da qui).</summary>
        public string Id { get; set; }
        public string Label { get; set; }
        /// <summary><c>program</c>, <c>folder</c>, <c>files</c>, <c>more</c>, <c>outside</c>.</summary>
        public string Kind { get; set; }
        /// <summary>Dove si entra cliccando (percorso logico); null se non ci si entra.</summary>
        public string Folder { get; set; }
        public int Files { get; set; }
        public int Symbols { get; set; }
    }

    /// <summary>Le frecce di una parte della mappa, tutte o di un blocco dei suoi file (<see cref="CodeGraphStore.MapFilesPerQuery"/> per blocco).</summary>
    public sealed class CodeGraphMapPartLinks
    {
        public string Part { get; set; }
        /// <summary>Il blocco chiesto, da zero; null = tutti.</summary>
        public int? Block { get; set; }
        /// <summary>In quanti blocchi stanno i file della parte: chi chiede un blocco alla volta sa quando ha finito.</summary>
        public int Blocks { get; set; }
        public List<CodeGraphMapLink> Links { get; set; } = new();
    }

    public sealed class CodeGraphMapLink
    {
        public string From { get; set; }
        public string To { get; set; }
        public int Count { get; set; }
        public Dictionary<string, int> ByRelation { get; set; } = new();
        public Dictionary<string, int> ByConfidence { get; set; } = new();
    }

    /// <summary>I conteggi di una cartella <c>program</c> nel grafo (punto 4b del 14/10, <c>code_inventory</c>).</summary>
    public sealed class CodeProgramCounts
    {
        public int Files { get; set; }
        public int DescribedFiles { get; set; }
        /// <summary>I simboli del programma, senza gli <c>external</c>.</summary>
        public int Symbols { get; set; }
        public int DescribedSymbols { get; set; }
    }

    /// <summary>Lo stato dello scanner per una cartella <c>program</c> (D14): che commit ha analizzato e in che modo.</summary>
    public sealed class CodeScanState
    {
        public string ProgramFolder { get; set; }
        public string RepositoryRoot { get; set; }
        public string AnalyzedCommit { get; set; }
        /// <summary><c>git</c> oppure <c>hash</c> (cartella fuori da un repository: scansione completa, dichiarata).</summary>
        public string Mode { get; set; }
        public string ScannedAt { get; set; }
        public int Candidates { get; set; }
        public int Reparsed { get; set; }
        /// <summary>I ponti attivi all'ultima analisi («dipendenza@linguaggio;…», punto 3b): se cambiano, il programma si riscrive.</summary>
        public string Bridges { get; set; }
        /// <summary>
        /// Modo <c>remote</c> (radice via SSH, G-D3): le impronte dei file analizzati, una riga «percorso logico TAB
        /// impronta» per file. Fanno per il server quello che il commit fa per git: dicono che cosa è cambiato.
        /// </summary>
        public string RemoteStamps { get; set; }
        /// <summary>Da quale stato del gestore di sorgenti viene il grafo (30/10/2026): git o SVN, rilevati da soli.</summary>
        public SourceControlInfo SourceControl { get; set; }
    }

    /// <summary>La riga «Sorgenti» della finestra «Ambiente di sviluppo»: lo stato dei sorgenti alla scansione e adesso.</summary>
    public sealed class CodeSourceControlView
    {
        public string Folder { get; set; }
        /// <summary>Quando è stata fatta l'ultima scansione; null se mai.</summary>
        public string ScannedAt { get; set; }
        /// <summary>Lo stato alla scansione; null se mai scansionata o scansionata prima del 30/10/2026.</summary>
        public SourceControlInfo Scanned { get; set; }
        public SourceControlInfo Now { get; set; }
    }

    /// <summary>
    /// Il gestore di sorgenti di una cartella e il suo stato, rilevato e mai scelto (utente, 30/10/2026: «le stesse
    /// informazioni anche nel caso in cui il sorgente fosse su git»): la cartella più vicina fra <c>.git</c> e <c>.svn</c>,
    /// salendo, decide. Serve a dire «il grafo è della revisione X» e, confrontato con adesso, quanto è indietro.
    /// </summary>
    public sealed class SourceControlInfo
    {
        public const string Git = "git";
        public const string Svn = "svn";
        public const string None = "none";
        /// <summary>Radice remota: MDE Remote non lo chiede ancora.</summary>
        public const string Unknown = "unknown";

        /// <summary><see cref="Git"/>, <see cref="Svn"/>, <see cref="None"/> o <see cref="Unknown"/>.</summary>
        public string Kind { get; set; }
        /// <summary>Il commit (git) o la revisione (SVN: <c>1240</c>, o <c>1230:1240</c> per una copia mista); null se non si sa, e <see cref="Note"/> dice perché.</summary>
        public string Revision { get; set; }
        /// <summary>
        /// L'ultimo commit che ha toccato la cartella (git <c>log -1 -- .</c>) o la sua ultima revisione cambiata (SVN
        /// <c>last-changed-revision</c>), 13/11/2026: è QUESTA che dice se i sorgenti sono cambiati. <see cref="Revision"/> va
        /// avanti con ogni commit del repository, anche di documenti o del grafo stesso. Null se non si sa (scansioni di prima).
        /// </summary>
        public string FolderRevision { get; set; }
        /// <summary>Il ramo (git) o l'URL relativo al repository (SVN: <c>^/trunk/prog</c>).</summary>
        public string Branch { get; set; }
        /// <summary>I file già nel gestore modificati in locale e non ancora salvati: con questi la revisione da sola non basta.</summary>
        public int LocalChanges { get; set; }
        /// <summary>Perché manca qualcosa (nessun gestore, comando non installato, radice remota); null se tutto è stato letto.</summary>
        public string Note { get; set; }
    }

    public sealed class CodeSymbolView
    {
        public string Id { get; set; }
        public string Kind { get; set; }
        public string Name { get; set; }
        public string QualifiedName { get; set; }
        public string Path { get; set; }
        public int? LineStart { get; set; }
        public int? LineEnd { get; set; }
        public string Signature { get; set; }
        public string ReturnType { get; set; }
        public string Visibility { get; set; }
        public bool IsStatic { get; set; }
        public bool IsAsync { get; set; }
        public string ParentId { get; set; }
        public string Language { get; set; }
        /// <summary>La condizione sotto cui il simbolo esiste (un controllo dentro <c>$if[…]$</c> di una pagina, D42 passo 2); null = sempre.</summary>
        public string Guard { get; set; }
        /// <summary>I commenti che il sorgente porta per il simbolo, com'è scritto (<see cref="ScriptSymbol.Comment"/>); null se non ne ha.</summary>
        public string Comment { get; set; }
        public string Summary { get; set; }
        public string ReturnsDescription { get; set; }
        public string Remarks { get; set; }
        public string WrittenBy { get; set; }
        /// <summary>true quando la descrizione è stata scritta per una firma diversa da quella attuale; null senza descrizione.</summary>
        public bool? DescriptionStale { get; set; }
        public List<CodeParameterView> Parameters { get; set; } = new();
    }

    public sealed class CodeParameterView
    {
        public int Position { get; set; }
        public string Name { get; set; }
        public string Type { get; set; }
        public string Direction { get; set; }
        public string DefaultValue { get; set; }
        public bool IsNullable { get; set; }
        public string Description { get; set; }
    }

    /// <summary>Un punto di chiamata con stringhe letto dal grafo (D42): chiamante, dove, ricevente e stringhe per posizione.</summary>
    public sealed class CodeCallSiteView
    {
        public string CallerId { get; set; }
        public string Callee { get; set; }
        public string Path { get; set; }
        public int Line { get; set; }
        public int Ordinal { get; set; }
        public string Receiver { get; set; }
        public int ArgumentCount { get; set; }
        public SortedDictionary<int, string> Arguments { get; } = new();
        /// <summary>Gli argomenti di cui si sa solo il nome del file con cui finiscono (<see cref="ScriptStringArgument.FileName"/>).</summary>
        public SortedDictionary<int, string> FileNames { get; } = new();
        /// <summary>La classe del metodo chiamato, risolta dal compilatore; null se non si risolve (<see cref="ScriptCallSite.CalleeType"/>).</summary>
        public string CalleeType { get; set; }
        /// <summary>L'IRI del punto: per legare le catene (D43). Fuori dal JSON delle risposte.</summary>
        [System.Text.Json.Serialization.JsonIgnore]
        public string Iri { get; set; }
        /// <summary>Gli argomenti X.class per posizione (D43): il tipo risolto e la sua certezza (<c>platform</c> per la piattaforma).</summary>
        public SortedDictionary<int, CodeTypeArgumentView> TypeArguments { get; } = new();
    }

    public sealed class CodeTypeArgumentView
    {
        public string TypeName { get; set; }
        public string Confidence { get; set; }
    }

    /// <summary>Un simbolo con un'annotazione (D43): il fatto da cui nasce una registrazione per annotazione.</summary>
    public sealed class CodeAnnotatedView
    {
        public string AnnotationIri { get; set; }
        public string SymbolId { get; set; }
        public string Kind { get; set; }
        public string QualifiedName { get; set; }
        /// <summary>Il tipo restituito risolto, se è un metodo (<c>code:returnTypeName</c>).</summary>
        public string ReturnTypeName { get; set; }
        public string Name { get; set; }
        public string Path { get; set; }
        public int Line { get; set; }
        /// <summary>Gli argomenti: (elemento, stringa, tipo), nell'ordine scritto.</summary>
        public List<(string Element, string Value, string TypeName)> Arguments { get; } = new();
    }

    public sealed class CodeEdgeView
    {
        public string Relation { get; set; }
        public string Confidence { get; set; }
        public string Path { get; set; }
        public int? Line { get; set; }
        /// <summary>La condizione sotto cui l'arco vale (una pagina inclusa dentro <c>$if[…]$</c>); null = sempre.</summary>
        public string Guard { get; set; }
        /// <summary>L'altro capo dell'arco (chi chiama, o chi è chiamato, a seconda della direzione chiesta).</summary>
        public CodeSymbolView Other { get; set; }
        public int Depth { get; set; }
        /// <summary>Per un arco di una regola con <c>describe</c> (D43): la descrizione del collegamento in quel punto; null se non c'è.</summary>
        public string Description { get; set; }
    }

    public sealed class CodeOverview
    {
        public int Files { get; set; }
        public int Symbols { get; set; }
        public int ExternalSymbols { get; set; }
        public int Edges { get; set; }
        public int DescribedSymbols { get; set; }
        /// <summary>I file con la loro code:FileDescription (a che cosa servono).</summary>
        public int DescribedFiles { get; set; }
        public Dictionary<string, int> SymbolsByLanguage { get; set; } = new();
        public Dictionary<string, int> SymbolsByKind { get; set; } = new();
        public Dictionary<string, int> EdgesByRelation { get; set; } = new();
        public List<(CodeSymbolView Symbol, int Degree)> MostConnected { get; set; } = new();
        public List<(string Path, int Symbols, string Summary)> LargestFiles { get; set; } = new();
    }

    /// <summary>Quello che serve al report: la panoramica più ciò che manca.</summary>
    public sealed class CodeReportData
    {
        public CodeOverview Overview { get; set; }
        public int Undescribed { get; set; }
        public List<string[]> UndescribedList { get; set; } = new();   // kind, qualifiedName, path, line
        public int Ambiguous { get; set; }
        /// <summary>Archi ambigui scelti dall'LLM (F12c): le loro candidate scartate non si contano più fra gli ambigui.</summary>
        public int LlmResolved { get; set; }
        public int Inferred { get; set; }
        public List<string[]> AmbiguousList { get; set; } = new();     // source qn, relation, target qn, path, line
        public List<string[]> StaleList { get; set; } = new();         // qualifiedName, path, line
    }

    /// <summary>Una chiamata di una pagina verso una funzione di un file JS che la pagina carica (D42 passo 2c).</summary>
    public sealed class CodePageScriptCall
    {
        public string CallerId { get; set; }
        public string Callee { get; set; }
        public int Line { get; set; }
        public string Path { get; set; }
        public string FunctionId { get; set; }
    }

    /// <summary>Un collegamento della seconda passata delle pagine (D42 B): chi, verso chi, come, e dove sta scritto.</summary>
    public sealed class CodePageLink
    {
        public string SourceId { get; set; }
        public string TargetId { get; set; }
        public string Relation { get; set; }
        /// <summary>Il nome chiamato o il selettore: due bersagli per lo stesso nome nella stessa riga = <c>ambiguous</c>.</summary>
        public string Name { get; set; }
        public int Line { get; set; }
        public string Path { get; set; }
    }
}
