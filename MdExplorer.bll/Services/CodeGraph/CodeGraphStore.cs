using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using MdExplorer.Features.Services.Fuseki;
using MdExplorer.Features.Services.KnowledgeGraph;
using Microsoft.Extensions.Logging;

namespace MdExplorer.Features.Services.CodeGraph
{
    /// <summary>
    /// Il grafo del codice in Fuseki (D19): il passo «script → triple» della generazione della conoscenza (D9) e il
    /// modello di lettura dei tool (D15). Un dataset <c>code</c> per installazione, un grafo nominato per progetto
    /// (<c>urn:mde:code:{hash}:data</c>) più il grafo di stato (<c>…:state</c>: script caricati con hash, commit
    /// analizzato per cartella). I tool leggono SOLO da qui, mai dagli script.
    /// </summary>
    public interface ICodeGraphStore
    {
        /// <summary>Carica tutti gli script di <c>.mde-code/</c> cambiati dall'ultima volta e toglie quelli spariti.</summary>
        /// <param name="compact">false: niente compattazione anche dopo un carico grosso (i caricamenti a metà di una descrizione: si compatta alla fine).</param>
        /// <param name="progress">
        /// Il passo e a che punto è, per il pannello dei lavori in sfondo (null = nessuno guarda): <see cref="CodeGraphStore.StepRemove"/> (triple
        /// vecchie tolte da Fuseki: lotti o script), <see cref="CodeGraphStore.StepLoad"/> (script mandati a Fuseki su quanti sono cambiati: i saltati non si contano),
        /// <see cref="CodeGraphStore.StepRelinkSql"/> e <see cref="CodeGraphStore.StepCompact"/> (senza conteggio, totale 0).
        /// </param>
        /// <param name="alignedTo">Il punto di git fotografato PRIMA di chiamare: si ricorda a fine allineamento. Senza, il punto ricordato si cancella.</param>
        Task<CodeScriptLoadOutcome> LoadProjectAsync(string projectPath, CancellationToken ct = default, bool compact = true, Action<string, int, int> progress = null, CodeAlignmentPoint alignedTo = null);
        /// <summary>Il punto di git a cui il grafo è allineato, o null se non è mai stato ricordato.</summary>
        Task<CodeAlignmentPoint> GetAlignmentPointAsync(string projectPath, CancellationToken ct = default);
        /// <summary>
        /// L'allineamento guidato da git (10/12/2026): guarda SOLO gli script candidati (quelli che git dice cambiati dal punto
        /// ricordato, più i non salvati di allora e di adesso). Di ognuno confronta l'impronta: carica i cambiati, toglie quelli
        /// che non ci sono più, poi ricollega e pulisce come l'allineamento completo. Alla fine ricorda <paramref name="now"/>.
        /// </summary>
        Task<CodeScriptLoadOutcome> AlignScriptsAsync(string projectPath, IReadOnlyCollection<string> candidateRels, CodeAlignmentPoint now, CancellationToken ct = default,
            bool compact = true, Action<string, int, int> progress = null);
        /// <summary>
        /// La ricarica DA CAPO di una cartella program (22/10/2026, quando l'analisi ne ha riscritto tutti gli script): via
        /// le sue triple in una transazione sola, poi il caricamento a lotti e la compattazione di <see cref="LoadProjectAsync"/>.
        /// Le altre cartelle e gli altri progetti restano come sono.
        /// </summary>
        Task<CodeScriptLoadOutcome> ReloadFolderAsync(string projectPath, string folderRelative, CancellationToken ct = default, Action<string, int, int> progress = null, bool compact = true, CodeAlignmentPoint alignedTo = null);
        /// <summary>Compatta il dataset del grafo del codice (TDB2 copy-on-write): alla fine di un giro che ha caricato a lotti senza compattare.</summary>
        /// <param name="progress">Passo (<see cref="CodeGraphStore.StepCompact"/> con i MB scritti e quelli di partenza, poi <see cref="CodeGraphStore.StepCompactCleanup"/>).</param>
        Task CompactAsync(CancellationToken ct = default, Action<string, int, int> progress = null);
        /// <summary>La compattazione automatica a fine lavoro: solo se il database è cresciuto oltre la soglia. Dice se è partita.</summary>
        Task<bool> CompactIfGrownAsync(CancellationToken ct = default, Action<string, int, int> progress = null);
        /// <summary>
        /// Carica SOLO gli script dati, a lotti, saltando quelli con l'impronta già caricata (10/12/2026). Non guarda il resto del
        /// progetto: niente rimozioni, niente ricollegamento dell'SQL, niente compattazione. È il caricamento di chi sa che cosa
        /// ha scritto («Descrivi il codice»): l'allineamento di tutto il progetto resta a <see cref="LoadProjectAsync"/>.
        /// </summary>
        Task<CodeScriptLoadOutcome> LoadWrittenScriptsAsync(string projectPath, IReadOnlyCollection<string> scriptAbsolutePaths, CancellationToken ct = default);
        /// <summary>Carica (o ricarica, se l'hash è diverso) un singolo script.</summary>
        Task<CodeScriptResult> LoadScriptAsync(string projectPath, string scriptAbsolutePath, CancellationToken ct = default);
        /// <summary>Toglie dal grafo tutto ciò che uno script aveva portato.</summary>
        Task<CodeScriptResult> RemoveScriptAsync(string projectPath, string scriptAbsolutePath, CancellationToken ct = default);
        Task<CodeGraphStatus> GetStatusAsync(string projectPath, CancellationToken ct = default);
        /// <summary>«Salute del database»: le triple di ogni progetto nel database e l'allineamento degli script di <paramref name="projectPath"/>.</summary>
        Task<CodeDatabaseHealth> DatabaseHealthAsync(string projectPath, CancellationToken ct = default);
        /// <summary>
        /// Toglie dal database i grafi (dati e stato) del progetto con questo hash: per i progetti che «Salute del database»
        /// trova nel database ma che MdExplorer non conosce più. Lo spazio su disco torna con <see cref="CompactAsync"/>.
        /// Chi chiama risponde del fatto che l'hash non sia di un progetto in uso. Throws se l'hash non ha la forma di un hash.
        /// </summary>
        Task RemoveProjectGraphsAsync(string projectHash, CancellationToken ct = default);
        /// <summary>
        /// I punti di chiamata con stringhe di un nome chiamato (D42): quello che leggono le regole di arricchimento.
        /// In ordine di file, riga e ordine sulla riga.
        /// </summary>
        /// <param name="withFileNames">Anche i punti che hanno solo nomi di file (<see cref="CodeCallSiteView.FileNames"/>), per i
        /// cataloghi XML; le regole sulle stringhe li lasciano fuori, come prima.</param>
        Task<List<CodeCallSiteView>> CallSitesAsync(string projectPath, string callee, CancellationToken ct = default, bool withFileNames = false);
        /// <summary>I punti di chiamata di <paramref name="callee"/> con argomenti X.class (D43), anche quelli con soli tipi.</summary>
        Task<List<CodeCallSiteView>> TypeCallSitesAsync(string projectPath, string callee, CancellationToken ct = default);
        /// <summary>
        /// Le catene (D43): per ogni punto di <paramref name="callee"/>, i punti di <paramref name="downCallee"/> che si
        /// trovano scendendo i suoi riceventi (<c>to</c> → <c>bind</c>), con i loro argomenti X.class. Chiave: l'IRI del punto.
        /// </summary>
        Task<Dictionary<string, List<CodeCallSiteView>>> ChainsAsync(string projectPath, string callee, string downCallee, CancellationToken ct = default);
        /// <summary>I simboli con l'annotazione <paramref name="annotation"/> (nome com'è scritto o qualificato), con gli argomenti (D43).</summary>
        Task<List<CodeAnnotatedView>> AnnotatedAsync(string projectPath, string annotation, CancellationToken ct = default);
        /// <summary>I simboli per id, con la sintesi se c'è: per le domande sui collegamenti (D43).</summary>
        Task<Dictionary<string, CodeSymbolView>> SymbolsAsync(string projectPath, IEnumerable<string> ids, CancellationToken ct = default);
        /// <summary>I fatti per le regole presenti nel grafo, i <paramref name="top"/> più frequenti per tipo (D43, <c>code_schema</c>).</summary>
        Task<CodeRuleFacts> RuleFactsAsync(string projectPath, int top, CancellationToken ct = default);
        /// <summary>Gli stessi, scritti nei file sotto <paramref name="folder"/> (null = tutto il progetto).</summary>
        Task<CodeRuleFacts> RuleFactsAsync(string projectPath, int top, string folder, CancellationToken ct = default);
        /// <summary>Per linguaggio, che cosa il suo parser ha scritto nel grafo del progetto (MCP <c>code_ontology</c>).</summary>
        Task<List<CodeParserProfile>> ParserProfilesAsync(string projectPath, CancellationToken ct = default);
        /// <summary>Lo stesso, nei file sotto <paramref name="folder"/> (null = tutto il progetto).</summary>
        Task<List<CodeParserProfile>> ParserProfilesAsync(string projectPath, string folder, CancellationToken ct = default);
        /// <summary>Gli usi degli esterni (D43 F3): per esterno e relazione, quanti archi, quanti chiamanti, un esempio; solo dai file sotto <paramref name="pathPrefix"/> (null = tutto).</summary>
        Task<List<CodeExternalUse>> ExternalUsesAsync(string projectPath, string pathPrefix, CancellationToken ct = default);
        /// <summary>Quanti simboli descrivibili (non banali) sotto <paramref name="pathPrefix"/> e quanti con una descrizione (D43 F3).</summary>
        Task<(int Describable, int Described)> DescribedCountsAsync(string projectPath, string pathPrefix, CancellationToken ct = default);
        // D43 F2: le domande pronte per capire il codice e scriverne l'analisi funzionale (<c>code_query</c>)
        /// <summary>Metodi e funzioni (pubblici o senza visibilità) che nessuno nel grafo chiama, dal flusso più grande (chiamate in uscita).</summary>
        Task<List<(CodeSymbolView Symbol, int Calls)>> EntryPointsAsync(string projectPath, string pathPrefix, int limit, CancellationToken ct = default);
        /// <summary>I file sotto il prefisso con quanti simboli e la loro descrizione, dal più grande.</summary>
        Task<List<(string Path, int Symbols, string Summary)>> FilesUnderAsync(string projectPath, string pathPrefix, int limit, CancellationToken ct = default);
        /// <summary>I tipi di primo livello (senza un tipo che li contiene) sotto il prefisso, con la sintesi.</summary>
        Task<List<CodeSymbolView>> TopLevelTypesAsync(string projectPath, string pathPrefix, int limit, CancellationToken ct = default);
        /// <summary>I simboli da cui dipende di più (archi entranti, contains e imports esclusi), con quanti archi e da quanti simboli.</summary>
        Task<List<(CodeSymbolView Symbol, int Incoming, int Sources)>> HotspotsAsync(string projectPath, string pathPrefix, int limit, CancellationToken ct = default);
        /// <summary>Candidati a codice morto: metodi non pubblici mai chiamati e tipi che nessuno usa (nessun arco entrante se non contains).</summary>
        Task<List<CodeSymbolView>> UnusedAsync(string projectPath, string pathPrefix, int limit, CancellationToken ct = default);
        /// <summary>Gli archi incerti per simbolo di partenza: certezza (inferred, ambiguous, llm-resolved) e quanti.</summary>
        Task<List<(CodeSymbolView Symbol, string Confidence, int Count)>> UncertainAsync(string projectPath, string pathPrefix, int limit, CancellationToken ct = default);
        /// <summary>Una query SPARQL di sola lettura scritta da MarkAgent, sul grafo dati del progetto (<see cref="CodeSparql"/>).</summary>
        Task<CodeSparqlResult> SparqlAsync(string projectPath, string query, int limit, CancellationToken ct = default);
        /// <summary>Gli archi fra file (contains e imports esclusi): file di partenza, file d'arrivo, relazione, quanti.</summary>
        Task<List<(string From, string To, string Relation, int Count)>> FileEdgesAsync(string projectPath, CancellationToken ct = default);
        /// <summary>Solo gli archi che partono da file sotto <paramref name="fromPrefix"/> (null = tutti).</summary>
        Task<List<(string From, string To, string Relation, int Count)>> FileEdgesAsync(string projectPath, string fromPrefix, CancellationToken ct = default);
        /// <summary>
        /// Gli archi della navigazione (<see cref="CodeNavigation.Relations"/>), tutti in una query: le candidate scartate fuori,
        /// la certezza effettiva (llm-resolved se l'LLM ha scelto), contains solo verso un controllo.
        /// </summary>
        Task<IReadOnlyList<CodeNavEdge>> NavigationEdgesAsync(string projectPath, CancellationToken ct = default);
        /// <summary>Gli archi della navigazione che escono da (o entrano in) questi simboli soltanto: il pezzo di grafo di una domanda da un punto.</summary>
        Task<IReadOnlyList<CodeNavEdge>> NavigationEdgesOfAsync(string projectPath, IReadOnlyCollection<string> ids, bool outgoing, CancellationToken ct = default);
        /// <summary>I simboli (non esterni) con uno di questi tipi e il file sotto uno dei prefissi (null = ovunque): id, tipo, nome qualificato, file.</summary>
        Task<List<(string Id, string Kind, string Name, string Path)>> SymbolsOfKindsAsync(string projectPath, IReadOnlyCollection<string> kinds, IReadOnlyCollection<string> pathPrefixes, CancellationToken ct = default);
        /// <summary>Tutti i file del grafo col loro file di progetto (<see cref="CodeProjectFiles"/>): null = non registrato, vuoto = nessuno sopra il file.</summary>
        Task<List<(string Path, string Project)>> FileProjectsAsync(string projectPath, CancellationToken ct = default);
        /// <summary>Le pagine che dichiarano una classe di code-behind (chiamata <c>codebehind</c>) che nessuna classe del grafo «renders».</summary>
        Task<List<string>> PagesWithoutClassAsync(string projectPath, string pathPrefix, CancellationToken ct = default);
        /// <summary>
        /// Le classi (e i tipi) il cui nome qualificato o semplice è una delle chiavi, ciascuna con i suoi metodi e
        /// funzioni: dove una regola di arricchimento cerca il metodo nominato da una stringa (D42).
        /// </summary>
        Task<List<CodeOwnerMember>> OwnersWithMembersAsync(string projectPath, IEnumerable<string> keys, CancellationToken ct = default);
        /// <summary>
        /// Le chiamate delle pagine (linguaggi <paramref name="pageLanguages"/>, D42 passo 2c) verso una funzione con quel
        /// nome nei file JS che la pagina carica o nelle pagine che include (anche quelle che includono a loro volta): per
        /// ogni chiamata senza ricevente, le funzioni candidate. Le funzioni della pagina stessa le collega già la lettura.
        /// </summary>
        /// <summary>Le pagine dei dialetti dati (moduli), per le regole di tipo 3: id in <c>OwnerId</c>/<c>MemberId</c>, percorso logico in <c>OwnerQualifiedName</c>.</summary>
        Task<List<CodeOwnerMember>> PagesAsync(string projectPath, IReadOnlyCollection<string> pageLanguages, CancellationToken ct = default);
        /// <summary>I simboli (non esterni, non frammenti) di quei linguaggi: ciò che una stringa in un altro linguaggio può nominare.</summary>
        Task<List<CodeOwnerMember>> SymbolsOfLanguagesAsync(string projectPath, IReadOnlyCollection<string> languages, CancellationToken ct = default);
        /// <summary>
        /// I collegamenti fra le pagine e i componenti Angular (D42 B): il componente che ha la pagina come <c>templateUrl</c>
        /// la «renders»; una chiamata senza ricevente della pagina va al metodo con quel nome del componente; un punto di
        /// chiamata <c>selector</c> della pagina (dal dialetto: <c>&lt;app-x&gt;</c>) «instantiates» il componente con quel selettore.
        /// </summary>
        Task<List<CodePageLink>> AngularLinksAsync(string projectPath, IReadOnlyCollection<string> pageLanguages, CancellationToken ct = default);
        /// <summary>Pagina ↔ code-behind (Web Forms): le chiamate <c>codebehind</c>, <c>handler</c>, <c>autowire</c> di un dialetto di pagine.</summary>
        Task<List<CodePageLink>> CodeBehindLinksAsync(string projectPath, IReadOnlyCollection<string> pageLanguages, CancellationToken ct = default);
        Task<List<CodePageScriptCall>> PageScriptCallsAsync(string projectPath, IReadOnlyCollection<string> pageLanguages, CancellationToken ct = default);
        /// <summary>
        /// Le triple di una cartella program (quelle che la sua ricarica toglierebbe: i nodi dei suoi script e i loro archi
        /// diretti) e quelle di tutto il dataset, per stimare quanto della cartella sta nel database (22/10/2026).
        /// </summary>
        /// <param name="progress">Quanti script della cartella sono stati contati, sul totale: parte da zero e arriva al totale.</param>
        Task<(long Folder, long Total)> TripleCountsAsync(string projectPath, string folderRelative, CancellationToken ct = default, Action<int, int> progress = null);

        Task<CodeScanState> GetScanStateAsync(string projectPath, string programFolder, CancellationToken ct = default);
        Task UpsertScanStateAsync(string projectPath, CodeScanState state, CancellationToken ct = default);
        /// <summary>
        /// Cancella gli script di uno schema ritirato (Turtle più vecchio di <see cref="CodeScriptParser.CurrentSchema"/>,
        /// JSON Lines) e, se ce n'erano, lo stato dello scanner del progetto: l'analisi seguente è completa. Restituisce
        /// quanti script ha tolto.
        /// </summary>
        Task<int> RetireOldScriptsAsync(string projectPath, CancellationToken ct = default);
        /// <summary>Come sopra, ma guardando solo gli script di una cartella (l'analisi di una cartella non apre gli script di tutto il progetto).</summary>
        Task<int> RetireOldScriptsAsync(string projectPath, string folder, CancellationToken ct = default);
        /// <summary>La traccia dell'ultima descrizione di ogni cartella program (punto 2c del 14/10).</summary>
        Task<List<CodeDescriptionRun>> GetDescriptionRunsAsync(string projectPath, CancellationToken ct = default);
        Task UpsertDescriptionRunAsync(string projectPath, CodeDescriptionRun run, CancellationToken ct = default);
        /// <summary>«Lascia stare»: la traccia si toglie e l'interruzione non si chiede più.</summary>
        Task RemoveDescriptionRunAsync(string projectPath, string programFolder, CancellationToken ct = default);

        /// <summary>Ricerca a testo pieno (jena-text) su nomi, nomi qualificati, descrizioni e descrizioni dei parametri.</summary>
        Task<IReadOnlyList<CodeSymbolHit>> SearchSymbolsAsync(string projectPath, string query, int limit = 20, CancellationToken ct = default);
        /// <summary>La ricerca ristretta a una cartella (prefisso del percorso) e/o a un tipo di simbolo; null = senza quel filtro.</summary>
        Task<IReadOnlyList<CodeSymbolHit>> SearchSymbolsAsync(string projectPath, string query, string pathPrefix, string kind, int limit = 20, CancellationToken ct = default);
        Task<List<CodeSymbolView>> ResolveAsync(string projectPath, string idOrName, string pathPrefix, string kind, int limit = 10, CancellationToken ct = default);
        /// <summary>Il simbolo per id, nome qualificato o nome; con parametri e descrizioni. Più candidati = ambiguità da sciogliere.</summary>
        Task<List<CodeSymbolView>> ResolveAsync(string projectPath, string idOrName, int limit = 10, CancellationToken ct = default);
        Task<CodeSymbolView> DescribeAsync(string projectPath, string symbolId, CancellationToken ct = default);
        Task<List<CodeSymbolView>> OutlineAsync(string projectPath, string path, CancellationToken ct = default);
        /// <summary>A che cosa serve il file (code:FileDescription); null se non è ancora descritto.</summary>
        Task<string> FileSummaryAsync(string projectPath, string path, CancellationToken ct = default);
        /// <summary>
        /// I simboli che si chiamano così: per id, poi per nome o nome qualificato ESATTO (anche quelli noti solo per nome,
        /// kind «external»), poi — se non ce n'è nessuno — senza distinguere maiuscole e minuscole (<c>IgnoringCase</c>).
        /// </summary>
        Task<(List<CodeSymbolView> Symbols, bool IgnoringCase)> SymbolsNamedAsync(string projectPath, string idOrName, CancellationToken ct = default);
        /// <summary>TUTTI i file che usano uno di questi simboli, un rigo per file e relazione: mai tagliato a N chiamanti.</summary>
        Task<List<CodeUsedByRow>> UsedByAsync(string projectPath, IReadOnlyCollection<string> symbolIds, string relation, CancellationToken ct = default);
        Task<List<CodeEdgeView>> NeighborsAsync(string projectPath, string symbolId, string relation, string direction, int depth, int limit, CancellationToken ct = default);
        Task<List<CodeEdgeView>> ImpactAsync(string projectPath, string symbolId, int depth, int limit, CancellationToken ct = default);
        Task<List<CodeEdgeView>> ShortestPathAsync(string projectPath, string fromId, string toId, CancellationToken ct = default);
        /// <summary>I vicini a un passo di più simboli in una lettura: per ciascuno lo stesso elenco di NeighborsAsync con profondità 1 e limite 200.</summary>
        Task<Dictionary<string, List<CodeEdgeView>>> NeighborsOfManyAsync(string projectPath, IReadOnlyCollection<string> symbolIds, string direction, CancellationToken ct = default);
        Task<CodeOverview> OverviewAsync(string projectPath, CancellationToken ct = default);
        /// <summary>I conteggi della panoramica (non i più collegati né i più grandi), sotto <paramref name="folder"/> o di tutto il progetto (null), contati al momento.</summary>
        Task<CodeOverview> CountsAsync(string projectPath, string folder, CancellationToken ct = default);
        /// <summary>I 15 simboli con più archi (contains escluso), sotto <paramref name="folder"/> o di tutto il progetto (null).</summary>
        Task<List<(CodeSymbolView Symbol, int Degree)>> MostConnectedAsync(string projectPath, string folder, CancellationToken ct = default);
        /// <summary>I 10 file con più simboli, sotto <paramref name="folder"/> o di tutto il progetto (null).</summary>
        Task<List<(string Path, int Symbols, string Summary)>> LargestFilesAsync(string projectPath, string folder, CancellationToken ct = default);
        /// <summary>Quanto di una cartella <c>program</c> è nel grafo: file e simboli scansionati, quanti con una descrizione.</summary>
        Task<CodeProgramCounts> ProgramCountsAsync(string projectPath, string programFolder, CancellationToken ct = default);
        /// <summary>
        /// La mappa per livelli (passo 2 della vista guidata): <paramref name="folder"/> vuota = i programmi
        /// (<paramref name="programs"/>), altrimenti le sottocartelle della cartella con le frecce sommate.
        /// </summary>
        Task<CodeGraphMap> MapAsync(string projectPath, string folder, IReadOnlyList<string> programs, CancellationToken ct = default);
        /// <summary>Lo stesso livello di <see cref="MapAsync"/> — le parti con i loro numeri — senza le frecce: nessuna domanda sugli archi.</summary>
        Task<CodeGraphMap> MapPartsAsync(string projectPath, string folder, IReadOnlyList<string> programs, CancellationToken ct = default);
        /// <summary>
        /// Le frecce di UNA parte del livello (<paramref name="part"/> = l'id del suo gruppo) verso le altre e dalle altre, le
        /// stesse che <see cref="MapAsync"/> darebbe per quella parte: chieste partendo dai suoi file, a blocchi.
        /// </summary>
        Task<List<CodeGraphMapLink>> MapPartLinksAsync(string projectPath, string folder, string part, IReadOnlyList<string> programs, CancellationToken ct = default);
        /// <summary>
        /// Le stesse frecce, per un blocco solo dei file della parte (<paramref name="block"/> da zero): la pagina li chiede uno
        /// dopo l'altro e le frecce compaiono man mano. La somma di tutti i blocchi è <see cref="MapPartLinksAsync"/>.
        /// </summary>
        Task<CodeGraphMapPartLinks> MapPartLinksBlockAsync(string projectPath, string folder, string part, int block, IReadOnlyList<string> programs, CancellationToken ct = default);
        Task<CodeGraphViewModel> BuildViewAsync(string projectPath, string folderPrefix, IReadOnlyCollection<string> expandedFiles, IReadOnlyCollection<string> openedSymbols, IReadOnlyCollection<string> hiddenSymbols, string focusSymbolId, CancellationToken ct = default);
        /// <summary>La vista a partire da un file (<paramref name="fromFile"/>): quel file e i file collegati, i più vicini prima, fino a <see cref="CodeGraphStore.MaxViewFiles"/>.</summary>
        Task<CodeGraphViewModel> BuildViewAsync(string projectPath, string folderPrefix, IReadOnlyCollection<string> expandedFiles, IReadOnlyCollection<string> openedSymbols, IReadOnlyCollection<string> hiddenSymbols, string focusSymbolId, string fromFile, CancellationToken ct);
        /// <summary>I file del grafo il cui NOME contiene il testo (senza distinguere maiuscole), in tutto il progetto.</summary>
        Task<List<(string Path, int Symbols)>> SearchFilesAsync(string projectPath, string query, int limit = 20, CancellationToken ct = default);
        Task<CodeReportData> GetReportDataAsync(string projectPath, CancellationToken ct = default);
    }

    public sealed partial class CodeGraphStore : ICodeGraphStore
    {
        /// <summary>I passi del caricamento su Fuseki per il pannello dei lavori in sfondo (13/11/2026).</summary>
        /// <summary>Il confronto dei file del grafo su disco con quelli che il database ricorda (hash): file letti su file da leggere.</summary>
        public const string StepCompare = "comparing";
        public const string StepRemove = "removing";
        /// <summary>Via i grafi di un progetto non più noto (<see cref="RemoveProjectGraphsAsync"/>): una transazione, senza conteggio.</summary>
        public const string StepRemoveProject = "removing-project";
        public const string StepLoad = "loading";
        public const string StepRelinkSql = "relinking";
        public const string StepCompact = "compacting";
        /// <summary>Copia finita: Fuseki si riavvia per togliere le generazioni vecchie.</summary>
        public const string StepCompactCleanup = "compacting-cleanup";

        /// <summary>L'avanzamento di Fuseki (MB) nei passi del pannello: fatto / totale.</summary>
        private static Action<FusekiCompactProgress> CompactSteps(Action<string, int, int> progress)
            => progress == null ? null : p => progress(p.Stage == FusekiCompactProgress.RemovingOld ? StepCompactCleanup : StepCompact, (int)p.WrittenMb, (int)p.SourceMb);
        public const string StepOrphanExternals = "externals";

        /// <summary>
        /// I nodi esterni a cui non arriva più niente (13/11/2026, rilevazione dal cliente: 2.280 nodi esterni VB su 3.618 senza
        /// archi). Un nodo esterno è condiviso fra gli script e non ha <c>code:fromScript</c>: togliere uno script toglie i suoi
        /// archi, ma il nodo restava, anche con un id che l'estrattore non dà più (le due grafie di un nome VB). Si tolgono quelli
        /// che nessuna tripla del grafo nomina.
        /// </summary>
        /// <summary>
        /// Un nodo esterno di un linguaggio che non distingue le maiuscole (VB) ha un id solo per tutte le grafie, ma ogni script
        /// ci scrive la sua: il nodo finiva con due nomi (13/11/2026, dal cliente: 18 nodi, 36 grafie). Ne resta una, la prima in
        /// ordine: sempre la stessa, qualunque script sia stato caricato per ultimo.
        /// </summary>
        private async Task OneSpellingPerExternalCoreAsync(ProjectGraphs g, CancellationToken ct)
        {
            foreach (var p in new[] { "code:qualifiedName", "code:name" })
                await UpdateAsync(CodeOntology.SparqlPrefixes +
                    $"DELETE {{ GRAPH {g.DataIri} {{ ?x {p} ?v }} }} WHERE {{ GRAPH {g.DataIri} {{ ?x code:kind \"external\" ; {p} ?v . " +
                    $"?x {p} ?other . FILTER(STR(?other) < STR(?v)) }} }}", ct);
        }

        private async Task<int> RemoveOrphanExternalsCoreAsync(ProjectGraphs g, CancellationToken ct)
        {
            var where = $"GRAPH {g.DataIri} {{ ?x code:kind \"external\" . FILTER NOT EXISTS {{ ?s ?q ?x }} }}";
            var rows = await RowsAsync($"SELECT (COUNT(DISTINCT ?x) AS ?n) WHERE {{ {where} }}", CodeGraphTimeouts.WholeGraph, ct);
            var n = rows.Count == 0 ? 0 : int.Parse(SparqlResults.Str(rows[0], "n") ?? "0", System.Globalization.CultureInfo.InvariantCulture);
            if (n == 0) return 0;
            await UpdateAsync(CodeOntology.SparqlPrefixes + $"DELETE {{ GRAPH {g.DataIri} {{ ?x ?p ?o }} }} WHERE {{ GRAPH {g.DataIri} {{ ?x code:kind \"external\" ; ?p ?o . FILTER NOT EXISTS {{ ?s ?q ?x }} }} }}", ct);
            _logger?.LogInformation("[CodeGraph] {Count} nodi esterni senza archi tolti dal grafo", n);
            return n;
        }

        private readonly IFusekiProcessManager _fuseki;
        private readonly IFusekiClient _client;
        private readonly ILogger<CodeGraphStore> _logger;
        private readonly ConcurrentDictionary<string, SemaphoreSlim> _locks = new(StringComparer.OrdinalIgnoreCase);

        public CodeGraphStore(IFusekiProcessManager fuseki, IFusekiClient client, ILogger<CodeGraphStore> logger)
        {
            _fuseki = fuseki;
            _client = client;
            _logger = logger;
        }

        // ------------------------------------------------------------------ Fuseki

        private sealed class ProjectGraphs
        {
            public string Hash;
            public string Data;
            public string State;
            public string DataIri => "<" + Data + ">";
            public string StateIri => "<" + State + ">";
        }

        private static ProjectGraphs GraphsOf(string projectPath)
        {
            var hash = CodeGraphIris.ProjectHash(projectPath);
            return new ProjectGraphs { Hash = hash, Data = CodeGraphIris.DataGraph(hash), State = CodeGraphIris.StateGraph(hash) };
        }


        /// <summary>
        /// Una query con il suo tempo, stretto da quello che resta alla richiesta (<see cref="CodeQueryBudget"/>). Il limite va
        /// anche a Fuseki (<c>?timeout=</c>), che così si ferma: prima, scaduti i 15 secondi del client, la query continuava dentro
        /// Fuseki e le copie dei tentativi successivi si mettevano in coda (20/11/2026, dal cliente: dopo il primo timeout di
        /// code_ontology sono caduti anche code_inventory e code_schema).
        /// </summary>
        private async Task<string> TimedQueryAsync(string sparql, TimeSpan wanted, CancellationToken ct, string accept = null)
        {
            var baseUri = await _fuseki.EnsureRunningAsync(ct);
            var timeout = CodeQueryBudget.Clamp(_insideJob.Value > 0 && wanted < CodeGraphTimeouts.WholeGraph ? CodeGraphTimeouts.WholeGraph : wanted);
            try { return await _client.QueryAsync(baseUri, CodeOntology.Dataset, CodeOntology.SparqlPrefixes + sparql, timeout, ct, accept); }
            // Fuseki fermato dal suo limite risponde 503; la scadenza del client HTTP arriva come un annullamento
            catch (MdExplorer.Features.Services.KnowledgeGraph.FusekiRequestException ex) when (ex.StatusCode == 503) { throw Expired(timeout, ex, sparql); }
            catch (TaskCanceledException ex) when (!ct.IsCancellationRequested) { throw Expired(timeout, ex, sparql); }
        }

        /// <summary>
        /// 14/12/2026: quale query è scaduta resta nel log. Dal cliente la finestra mostrava il tempo scaduto e nella diagnostica
        /// non c'era modo di sapere di quale lettura.
        /// </summary>
        private CodeGraphTimeoutException Expired(TimeSpan timeout, Exception inner, string sparql)
        {
            var head = System.Text.RegularExpressions.Regex.Replace(sparql ?? string.Empty, @"\s+", " ").Trim();
            if (head.Length > 400) head = head.Substring(0, 400) + "…";
            _logger?.LogWarning("[CodeGraph] tempo scaduto dopo {Seconds} s: {Query}", timeout.TotalSeconds, head);
            return TooSlow(timeout, inner);
        }

        /// <summary>Che cosa è scaduto e come restringere davvero: con valori esatti, non con un filtro sul testo del percorso.</summary>
        internal static CodeGraphTimeoutException TooSlow(TimeSpan timeout, Exception inner) => new(timeout, UiText.Say(
            $"Il grafo del codice non ha risposto in {timeout.TotalSeconds:0} secondi a questa query: il grafo è troppo grande per eseguirla in questa forma, oppure Fuseki è occupato (un caricamento in corso?). " +
            "La query va ristretta: a una cartella o a un file (parametro folder, dove previsto), a un simbolo preciso; in code_sparql partire da valori esatti, per esempio VALUES ?path { \"…\" } con i percorsi dei file, " +
            "non da FILTER/STRSTARTS sul percorso, che legge comunque tutto il grafo.",
            $"The code graph did not answer this query within {timeout.TotalSeconds:0} seconds: the graph is too large to run it in this form, or Fuseki is busy (a load in progress?). " +
            "Narrow it: to a folder or a file (the folder parameter, where there is one), to a precise symbol; in code_sparql start from exact values, e.g. VALUES ?path { \"…\" } with the file paths, " +
            "not from FILTER/STRSTARTS on the path, which still reads the whole graph."), inner);

        private Task<string> QueryAsync(string sparql, CancellationToken ct) => TimedQueryAsync(sparql, CodeGraphTimeouts.Short, ct);

        private async Task<List<Dictionary<string, string>>> RowsAsync(string sparql, CancellationToken ct)
            => SparqlResults.Parse(await QueryAsync(sparql, ct));

        /// <summary>Una lettura lunga (tutti gli archi di un grafo): con il suo tempo, non i 15 secondi delle domande brevi.</summary>
        private async Task<List<Dictionary<string, string>>> RowsAsync(string sparql, TimeSpan timeout, CancellationToken ct)
        {
            return SparqlResults.Parse(await TimedQueryAsync(sparql, timeout, ct));
        }

        /// <summary>Una lettura grande in formato tabellare (<see cref="SparqlTsv"/>): un quarto del JSON, senza albero in memoria.</summary>
        private async Task<SparqlTsv.Table> TsvAsync(string sparql, TimeSpan timeout, CancellationToken ct)
            => SparqlTsv.Parse(await TimedQueryAsync(sparql, timeout, ct, "text/tab-separated-values"));

        /// <summary>
        /// Per grafo dati: quante scritture che cambiano gli archi della navigazione sono passate da qui. Una copia degli archi
        /// presa prima non vale più (<see cref="NavigationEdgesAsync"/>). Pacchetto 3 (20/11/2026): prima un contatore SOLO per
        /// tutto il servizio, che saliva a ogni scrittura di qualunque progetto — anche lo stato riscritto a fine turno di
        /// MarkAgent, l'avanzamento delle descrizioni — e la copia non sopravviveva quasi mai. Statici: le istanze del store
        /// parlano con lo stesso Fuseki.
        /// </summary>
        private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, long> _navigationVersion = new(StringComparer.Ordinal);
        /// <summary>Per grafo dati, le scritture di archi in corso: finché ce n'è una, la copia degli archi non si usa né si tiene.</summary>
        private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, long> _navigationWriting = new(StringComparer.Ordinal);

        private static long NavigationVersion(string dataGraph) => _navigationVersion.TryGetValue(dataGraph, out var v) ? v : 0;
        private static bool NavigationQuiet(string dataGraph) => !_navigationWriting.TryGetValue(dataGraph, out var n) || n == 0;

        /// <summary>Il grafo dati di un progetto nel testo di una scrittura (<see cref="CodeGraphIris.DataGraph"/>).</summary>
        private static readonly System.Text.RegularExpressions.Regex DataGraphInText = new(@"urn:mde:code:[^:<>\s""]+:data", System.Text.RegularExpressions.RegexOptions.CultureInvariant);

        /// <summary>
        /// Ogni scrittura sul grafo del codice. Quelle che toccano il grafo DATI di un progetto lo dicono da sole, col testo:
        /// la copia degli archi della navigazione di quel progetto non vale più (20/11/2026, utente: «numeri esatti sempre, nessun
        /// rischio»). Prima il chiamante doveva dire se la sua scrittura cambiava gli archi: una strada dimenticata avrebbe lasciato
        /// archi vecchi senza dirlo. Le scritture solo sul grafo dello stato (scansioni, avanzamento, impronte) non toccano archi.
        /// </summary>
        private Task UpdateAsync(string sparqlUpdate, CancellationToken ct) => UpdateAsync(sparqlUpdate, CodeGraphTimeouts.Write, ct);

        /// <summary>Da quanti secondi una scrittura si segna nel log con la sua misura.</summary>
        internal const double SlowWriteSeconds = 5;

        /// <summary>Il primo comando di un update, senza i PREFIX: per riconoscere nel log di che scrittura si tratta.</summary>
        internal static string HeadOfUpdate(string sparqlUpdate)
        {
            var text = sparqlUpdate ?? string.Empty;
            var at = 0;
            while (at < text.Length)
            {
                var end = text.IndexOf('\n', at);
                var line = (end < 0 ? text.Substring(at) : text.Substring(at, end - at)).Trim();
                if (line.Length > 0 && !line.StartsWith("PREFIX", StringComparison.Ordinal)) return line.Length > 160 ? line.Substring(0, 160) + "…" : line;
                if (end < 0) break;
                at = end + 1;
            }
            return string.Empty;
        }

        private async Task UpdateAsync(string sparqlUpdate, TimeSpan timeout, CancellationToken ct)
        {
            var graphs = DataGraphInText.Matches(sparqlUpdate).Select(m => m.Value).Distinct(StringComparer.Ordinal).ToList();
            foreach (var d in graphs) _navigationWriting.AddOrUpdate(d, 1, (_, n) => n + 1);
            var writing = System.Diagnostics.Stopwatch.StartNew();
            try { await UpdateCoreAsync(sparqlUpdate, timeout, ct); }
            finally
            {
                // 14/12/2026, misure: dal cliente le scritture duravano 40 secondi l'una e dal log non si capiva quali
                if (writing.Elapsed.TotalSeconds >= SlowWriteSeconds)
                    _logger?.LogInformation("[CodeGraph] misura — scrittura di {Chars} caratteri in {Seconds:0.0} s ({Rate:0} KB/s), comincia con: {Head}",
                        sparqlUpdate.Length, writing.Elapsed.TotalSeconds, sparqlUpdate.Length / 1024.0 / writing.Elapsed.TotalSeconds, HeadOfUpdate(sparqlUpdate));
                foreach (var d in graphs)
                {
                    _navigationVersion.AddOrUpdate(d, 1, (_, n) => n + 1);
                    _navigationWriting.AddOrUpdate(d, 0, (_, n) => n - 1);
                }
            }
        }

        private async Task UpdateCoreAsync(string sparqlUpdate, TimeSpan timeout, CancellationToken ct)
        {
            var baseUri = await _fuseki.EnsureRunningAsync(ct);
            // Gli update costruiti dal writer portano già i PREFIX; quelli di stato no.
            var body = sparqlUpdate.StartsWith("PREFIX", StringComparison.Ordinal) ? sparqlUpdate : CodeOntology.SparqlPrefixes + sparqlUpdate;
            try { await _client.UpdateAsync(baseUri, CodeOntology.Dataset, body, timeout, ct); }
            catch (TaskCanceledException ex) when (!ct.IsCancellationRequested)
            {
                throw new CodeGraphWriteTimeoutException(body.Length, timeout, ex);
            }
        }


        private SemaphoreSlim GateFor(string projectPath) => _locks.GetOrAdd(Path.GetFullPath(projectPath), _ => new SemaphoreSlim(1, 1));

        /// <summary>
        /// Dentro un lavoro lungo (caricamento, ricarica di una cartella, ricollegamento, pulizie: tutto ciò che prende il
        /// lucchetto del progetto) nessuna lettura ha meno del tempo delle letture sul grafo intero. 15/12/2026: i 15 secondi
        /// delle domande interattive, dati per difetto a ogni lettura, hanno fatto fallire dal cliente prima l'analisi e poi la
        /// ricarica di una cartella, una lettura alla volta. Chi aspetta un lavoro lungo non ha fretta di 15 secondi, e una
        /// lettura aggiunta domani non può rientrare con il tempo sbagliato.
        /// </summary>
        private static readonly AsyncLocal<int> _insideJob = new();

        /// <summary>
        /// Non è <c>async</c> apposta: il segno va messo nel contesto di chi chiama, e un metodo async lo perderebbe al ritorno.
        /// Vale per il lavoro e per tutto ciò che chiama; finisce da solo quando il metodo del lavoro ritorna.
        /// </summary>
        private static Task EnterJobAsync(SemaphoreSlim gate, CancellationToken ct)
        {
            _insideJob.Value++;
            return gate.WaitAsync(ct);
        }

        private static void LeaveJob(SemaphoreSlim gate)
        {
            _insideJob.Value--;
            gate.Release();
        }

        public static string Sha256(string content)
        {
            using var sha = SHA256.Create();
            return Convert.ToHexString(sha.ComputeHash(Encoding.UTF8.GetBytes(content))).ToLowerInvariant();
        }

        // ------------------------------------------------------------------ caricamento

        public async Task<CodeScriptLoadOutcome> LoadProjectAsync(string projectPath, CancellationToken ct = default, bool compact = true, Action<string, int, int> progress = null, CodeAlignmentPoint alignedTo = null)
        {
            var outcome = new CodeScriptLoadOutcome();
            var root = CodeGraphPaths.GetScriptsRoot(projectPath);
            var g = GraphsOf(projectPath);
            var gate = GateFor(projectPath);
            await EnterJobAsync(gate, ct);
            var alignStarted = System.Diagnostics.Stopwatch.StartNew();
            try
            {
                // Gli script di uno schema ritirato spariscono dal disco: qui sotto le loro triple escono dal grafo.
                outcome.Retired = await RetireOldScriptsCoreAsync(projectPath, g, ct);
                var known = await ReadScriptStatesAsync(g, ct);

                var onDisk = Directory.Exists(root)
                    ? Directory.EnumerateFiles(root, "*.ttl", SearchOption.AllDirectories)
                        .Where(CodeGraphPaths.IsLoadableScript)
                        .Select(Path.GetFullPath)
                        .ToList()
                    : new List<string>();
                outcome.ScriptsFolderMissing = !Directory.Exists(root);

                // Script spariti dal disco: via dal grafo PRIMA di caricare i nuovi. I nodi hanno IRI stabili (l'id del
                // simbolo): uno script rinominato, o un JSON Lines convertito in Turtle, porta gli STESSI nodi; togliere il
                // vecchio dopo aver caricato il nuovo cancellava anche le triple appena caricate (12/10/2026).
                var onDiskRel = new HashSet<string>(onDisk.Select(f => CodeGraphPaths.ToProjectRelative(projectPath, f)), StringComparer.Ordinal);
                var goneScripts = known.Keys.Where(k => !onDiskRel.Contains(k)).ToList();

                // Prima gli ast (i simboli), poi i doc e le regole (che vi si agganciano). Gli script si mandano a Fuseki in lotti:
                // una richiesta = una transazione TDB2, e TDB2 è copy-on-write: 3.000 transazioni piccole hanno fatto 11 GB
                // di blocchi morti e un file al secondo (PlantUML, 10/10). In lotto: decine di file al secondo.
                var ordered = onDisk.Where(CodeGraphPaths.IsAstScript).OrderBy(f => f, StringComparer.Ordinal)
                                    .Concat(onDisk.Where(CodeGraphPaths.IsDocScript).OrderBy(f => f, StringComparer.Ordinal))
                                    .Concat(onDisk.Where(CodeGraphPaths.IsRuleScript).OrderBy(f => f, StringComparer.Ordinal)).ToList();
                // Prima quali vanno davvero a Fuseki: l'impronta uguale a quella caricata si salta. Il pannello conta solo quelli
                // (13/11/2026, utente: il conteggio su tutti gli script del progetto partiva «da 1500»: i saltati passano in un lampo).
                var toLoad = new List<(string File, string Rel)>();
                var unchanged = new List<CodeScriptResult>();
                var compared = 0;
                foreach (var file in ordered)
                {
                    ct.ThrowIfCancellationRequested();
                    // 03/12/2026: su migliaia di file questo tratto dura, e il contatore del caricamento restava a zero
                    progress?.Invoke(StepCompare, ++compared, ordered.Count);
                    var rel = CodeGraphPaths.ToProjectRelative(projectPath, file);
                    string hash = null;
                    try { hash = Sha256(File.ReadAllText(file, Encoding.UTF8)); }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { /* lo rilegge PrepareOne, che dice l'errore */ }
                    if (hash != null && known.TryGetValue(rel, out var previousHash) && string.Equals(hash, previousHash, StringComparison.OrdinalIgnoreCase))
                        unchanged.Add(new CodeScriptResult { ScriptPath = rel, Kind = CodeGraphPaths.KindName(CodeGraphPaths.KindOf(rel)), Skipped = true });
                    else toLoad.Add((file, rel));
                }

                await ApplyAlignmentCoreAsync(projectPath, g, known, toLoad, goneScripts, unchanged, outcome, compact, progress, alignStarted, ct);
                // Il punto di git a cui il grafo ora è allineato (10/12/2026): da qui l'allineamento dopo chiede a git solo le
                // differenze. Senza, il punto ricordato non vale più: il grafo è allineato a una cartella che nessuno ha fotografato.
                await WriteAlignmentPointAsync(g, alignedTo, outcome, ct);
                return outcome;
            }
            finally { LeaveJob(gate); }
        }

        /// <summary>
        /// Il tratto comune dei due allineamenti, quello che confronta tutti gli script e quello guidato da git: toglie gli
        /// script spariti, carica quelli cambiati, ricollega l'SQL, pulisce i nodi esterni, compatta.
        /// </summary>
        private async Task ApplyAlignmentCoreAsync(string projectPath, ProjectGraphs g, IReadOnlyDictionary<string, string> known,
            List<(string File, string Rel)> toLoad, List<string> goneScripts, List<CodeScriptResult> unchanged, CodeScriptLoadOutcome outcome,
            bool compact, Action<string, int, int> progress, System.Diagnostics.Stopwatch alignStarted, CancellationToken ct)
        {
        // Il ricollegamento dell'SQL parte da che cosa cambia in questo caricamento: il «prima» si chiede al grafo adesso,
        // finché gli script che escono o cambiano ci sono ancora (02/12/2026).
        var relink = await BeginSqlRelinkAsync(projectPath, g, known, goneScripts, toLoad.Select(t => t.Rel).ToList(), ct);

        // Script spariti dal disco: via dal grafo PRIMA di caricare i nuovi. I nodi hanno IRI stabili (l'id del
        // simbolo): uno script rinominato, o un JSON Lines convertito in Turtle, porta gli STESSI nodi; togliere il
        // vecchio dopo aver caricato il nuovo cancellava anche le triple appena caricate (12/10/2026).
        // A lotti come i caricamenti: uno alla volta, 918 script spariti hanno fatto 918 transazioni da 0,8 s l'una e
        // tenuto fermo il progetto per sette minuti (diagnostica di un cliente, 10/12/2026).
        _logger?.LogInformation("[CodeGraph] '{Project}': allineamento — {ToLoad} script da caricare, {Gone} da togliere, {Unchanged} invariati",
            projectPath, toLoad.Count, goneScripts.Count, unchanged.Count);
        // 14/12/2026, misure: da dove vengono gli script da caricare (mai entrati nel database di questa macchina, o cambiati),
        // e in quale database vanno. Il grafo è legato al percorso del progetto: un progetto spostato ha un altro hash.
        var neverLoaded = toLoad.Count(t => !known.ContainsKey(t.Rel));
        if (toLoad.Count > 0)
            _logger?.LogInformation("[CodeGraph] misura — progetto {Hash}: da caricare {New} mai entrati in questo database e {Changed} cambiati; preparazione fino a qui {Seconds:0.0} s",
            g.Hash, neverLoaded, toLoad.Count - neverLoaded, alignStarted.Elapsed.TotalSeconds);
        var phase = System.Diagnostics.Stopwatch.StartNew();
        double removeSeconds, prepareSeconds = 0, writeSeconds = 0, relinkSeconds = 0, externalsSeconds = 0;
        long charsWritten = 0;
        var batches = 0;
        var goneDone = 0;
        foreach (var chunk in goneScripts.Chunk(BatchScripts))
        {
            ct.ThrowIfCancellationRequested();
            goneDone += chunk.Length;
            progress?.Invoke(StepRemove, goneDone, goneScripts.Count);
            outcome.Results.AddRange(await RemoveBatchAsync(g, chunk, ct));
        }
        removeSeconds = phase.Elapsed.TotalSeconds;
        outcome.Results.AddRange(unchanged);
        var batch = new List<(CodeScriptResult Result, string Update)>();
        var passed = 0;
        // un blocco: quanti script, quanti caratteri, quanto a prepararlo (leggere lo script e scrivere le triple) e quanto a Fuseki
        async Task MeasuredFlushAsync()
        {
            if (batch.Count == 0) return;
            var (scripts, chars) = (batch.Count, batch.Sum(b => (long)b.Update.Length));
            prepareSeconds += phase.Elapsed.TotalSeconds;
            var prepared = phase.Elapsed.TotalSeconds;
            phase.Restart();
            await FlushBatchAsync(g, batch, outcome, ct);
            var wrote = phase.Elapsed.TotalSeconds;
            writeSeconds += wrote; charsWritten += chars; batches++;
            _logger?.LogInformation("[CodeGraph] misura — blocco {Batch}: {Scripts} script, {Chars} caratteri; preparato in {Prepared:0.0} s, scritto in {Wrote:0.0} s ({Rate:0} KB/s); " +
                "avanzamento {Passed}/{Total}; memoria del servizio {Managed} MB gestiti",
                batches, scripts, chars, prepared, wrote, wrote > 0 ? chars / 1024.0 / wrote : 0, passed, toLoad.Count, GC.GetTotalMemory(false) / (1024 * 1024));
            phase.Restart();
        }
        phase.Restart();
        foreach (var (file, rel) in toLoad)
        {
            ct.ThrowIfCancellationRequested();
            progress?.Invoke(StepLoad, ++passed, toLoad.Count);
            var (result, update) = PrepareOne(g, file, rel, previousHash: null);
            if (update == null) { outcome.Results.Add(result); continue; }
            batch.Add((result, update));
            if (batch.Count >= BatchScripts || batch.Sum(b => b.Update.Length) >= BatchChars)
                await MeasuredFlushAsync();
        }
        await MeasuredFlushAsync();
        prepareSeconds += phase.Elapsed.TotalSeconds;

        // Qualcosa è cambiato: le frecce dell'SQL del codice si riallineano ai simboli dei linguaggi database (12/11/2026).
        // Dopo un pull che porta il PL/SQL analizzato da un collega, o dopo l'estrazione del VB quando il PL/SQL c'è già.
        // Un ricollegamento rimasto a metà (o i linguaggi database cambiati) si rifà anche se questa volta non è entrato niente.
        var somethingChanged = outcome.Loaded + outcome.Removed > 0;
        if (somethingChanged || relink.Full || relink.Pending)
        {
            progress?.Invoke(StepRelinkSql, 0, 0);
            phase.Restart();
            await RelinkSqlCoreAsync(projectPath, g, known, outcome, relink, ct);
            relinkSeconds = phase.Elapsed.TotalSeconds;
        }
        if (somethingChanged)
        {
            progress?.Invoke(StepOrphanExternals, 0, 0);
            phase.Restart();
            outcome.ExternalsRemoved = await RemoveOrphanExternalsCoreAsync(g, ct);
            await OneSpellingPerExternalCoreAsync(g, ct);
            externalsSeconds = phase.Elapsed.TotalSeconds;
        }
        if (toLoad.Count + goneScripts.Count > 0 || relinkSeconds > 0)
            _logger?.LogInformation("[CodeGraph] misura — tempi dell'allineamento: togliere {Remove:0.0} s, preparare {Prepare:0.0} s, scrivere {Write:0.0} s in {Batches} blocchi ({Chars} caratteri, {Rate:0} KB/s), " +
            "ricollegare l'SQL {Relink:0.0} s, simboli esterni {Externals:0.0} s",
            removeSeconds, prepareSeconds, writeSeconds, batches, charsWritten, writeSeconds > 0 ? charsWritten / 1024.0 / writeSeconds : 0, relinkSeconds, externalsSeconds);

        _logger?.LogInformation("[CodeGraph] '{Project}': {Loaded} caricati, {Skipped} invariati, {Removed} tolti, {Failed} falliti in {Seconds:0.0} s",
            projectPath, outcome.Loaded, outcome.Skipped, outcome.Removed, outcome.Failed, alignStarted.Elapsed.TotalSeconds);
        // TDB2 è copy-on-write: dopo un carico grosso i blocchi vecchi restano su disco finché non si compatta.
        // Due condizioni insieme (14/12/2026): il caricamento è finito, e il database è cresciuto oltre la soglia. La
        // compattazione è una copia integrale: a ogni caricamento costava più del caricamento stesso.
        if (compact && outcome.Loaded + outcome.Removed >= CompactAfterScripts)
            await CompactIfGrownAsync(ct, progress);
        }

        // ------------------------------------------------------------------ ricollegamento dell'SQL

        /// <summary>
        /// Che cosa serve al ricollegamento dell'SQL di un caricamento, raccolto PRIMA che il grafo cambi
        /// (<see cref="BeginSqlRelinkAsync"/>).
        /// </summary>
        private sealed class SqlRelinkPlan
        {
            /// <summary>Niente da fare: il progetto non ha (e non ha avuto) linguaggi database, o non si riesce a leggerli.</summary>
            public bool Skip;
            public List<string> Databases = new();
            /// <summary>Lo stato da scrivere a ricollegamento riuscito: <c>ok:</c> più i linguaggi database, in ordine.</summary>
            public string ExpectedState;
            /// <summary>Un ricollegamento rimasto a metà, o i linguaggi database cambiati: si guarda tutto il grafo.</summary>
            public bool Full;
            /// <summary>Questo caricamento ha scritto «in corso» nello stato: va chiuso anche se poi non entra niente.</summary>
            public bool Pending;
            /// <summary>I simboli dei linguaggi database negli script che stanno per uscire o cambiare, com'erano.</summary>
            public List<CodeOwnerMember> Before = new();
        }

        /// <summary>Quanti valori esatti (script, simboli) in una domanda.</summary>
        private const int SqlRelinkChunk = 200;
        internal const string SqlRelinkPending = "pending";

        private async Task<string> ReadSqlRelinkStateAsync(ProjectGraphs g, CancellationToken ct)
        {
            var rows = await RowsAsync($"SELECT ?v WHERE {{ GRAPH {g.StateIri} {{ {CodeGraphIris.Iri(CodeGraphIris.SqlRelinkState(g.Hash))} code:sqlRelink ?v }} }}", ct);
            return rows.Count == 0 ? null : SparqlResults.Str(rows[0], "v");
        }

        private Task WriteSqlRelinkStateAsync(ProjectGraphs g, string value, CancellationToken ct)
        {
            var s = CodeGraphIris.Iri(CodeGraphIris.SqlRelinkState(g.Hash));
            return UpdateAsync($"DELETE WHERE {{ GRAPH {g.StateIri} {{ {s} ?p ?o }} }} ;\nINSERT DATA {{ GRAPH {g.StateIri} {{ {s} code:sqlRelink {CodeGraphIris.Lit(value)} }} }}", ct);
        }

        /// <summary>A che punto è il ricollegamento dell'SQL del progetto: null (mai servito), <c>ok:…</c> o <see cref="SqlRelinkPending"/>.</summary>
        internal Task<string> SqlRelinkStateAsync(string projectPath, CancellationToken ct = default) => ReadSqlRelinkStateAsync(GraphsOf(projectPath), ct);

        /// <summary>
        /// Prima che il caricamento tocchi il grafo: i linguaggi database, lo stato lasciato dall'ultimo ricollegamento, e i simboli
        /// dei linguaggi database negli script (non di descrizioni) che stanno per uscire o cambiare. Con quel «prima» e il «dopo»
        /// letto a caricamento fatto, il ricollegamento guarda solo le frecce toccate da ciò che è cambiato (02/12/2026, dal
        /// cliente: la domanda su tutte le frecce scadeva a 15 secondi a ogni caricamento, anche di sole descrizioni).
        /// </summary>
        private async Task<SqlRelinkPlan> BeginSqlRelinkAsync(string projectPath, ProjectGraphs g, IReadOnlyDictionary<string, string> known,
            IReadOnlyCollection<string> gone, IReadOnlyCollection<string> toLoad, CancellationToken ct)
        {
            var plan = new SqlRelinkPlan();
            try { plan.Databases = CodeLanguageCatalog.ForProject(projectPath).All.Where(l => l.Definition?.Database == true).Select(l => l.Id).OrderBy(id => id, StringComparer.Ordinal).ToList(); }
            catch (Exception ex)
            {
                _logger?.LogWarning(ex, "[CodeGraph] '{Project}': linguaggi del progetto illeggibili, niente ricollegamento dell'SQL", projectPath);
                plan.Skip = true;
                return plan;
            }
            plan.ExpectedState = "ok:" + string.Join(",", plan.Databases);
            var state = await ReadSqlRelinkStateAsync(g, ct);
            // Nessun linguaggio database, né ora né all'ultimo ricollegamento: nel grafo non ci sono frecce ricollegate, e nessuna
            // freccia verso un nodo esterno dell'SQL può trovare un simbolo.
            if (plan.Databases.Count == 0 && (state == null || state == "ok:")) { plan.Skip = true; return plan; }

            // «In corso» rimasto da un caricamento interrotto, o linguaggi database diversi da allora: da ciò che cambia in questo
            // caricamento non si ricostruisce che cosa manca. Uno stato mai scritto è un grafo tenuto in ordine fin qui.
            plan.Full = state != null && state != plan.ExpectedState;
            var touched = gone.Concat(toLoad).Where(rel => !CodeGraphPaths.IsDocScript(rel)).ToList();
            if (!plan.Full && touched.Count > 0)
            {
                plan.Before = await DatabaseSymbolsOfScriptsAsync(g, touched.Where(known.ContainsKey).ToList(), plan.Databases, ct);
                await WriteSqlRelinkStateAsync(g, SqlRelinkPending, ct);
                plan.Pending = true;
            }
            else if (state == null) await WriteSqlRelinkStateAsync(g, plan.ExpectedState, ct);
            return plan;
        }

        /// <summary>
        /// I simboli dei linguaggi database che vengono da questi script, o che hanno il contenitore in uno di questi script (il
        /// tipo del contenitore decide fra specifica e corpo): a blocchi, partendo dai nomi esatti degli script.
        /// </summary>
        private async Task<List<CodeOwnerMember>> DatabaseSymbolsOfScriptsAsync(ProjectGraphs g, IReadOnlyList<string> scripts, IReadOnlyCollection<string> databases, CancellationToken ct)
        {
            var result = new List<CodeOwnerMember>();
            if (scripts.Count == 0 || databases.Count == 0) return result;
            var languages = string.Join(", ", databases.Select(CodeGraphIris.Lit));
            foreach (var chunk in scripts.Chunk(SqlRelinkChunk))
            {
                ct.ThrowIfCancellationRequested();
                var rows = await RowsAsync(
                    $"SELECT DISTINCT ?s ?name ?qn ?pk WHERE {{ GRAPH {g.DataIri} {{ VALUES ?sc {{ {string.Join(" ", chunk.Select(CodeGraphIris.Lit))} }} " +
                    "{ ?s code:fromScript ?sc } UNION { ?owner code:fromScript ?sc . ?s code:parent ?owner } " +
                    "?s a code:Symbol ; code:language ?lang ; code:kind ?k ; code:name ?name ; code:qualifiedName ?qn . " +
                    "OPTIONAL { ?s code:parent ?p . ?p code:kind ?pk } " +
                    $"FILTER(?lang IN ({languages})) FILTER(?k NOT IN (\"external\", \"fragment\", \"module\")) }} }}", CodeGraphTimeouts.WholeGraph, ct);
                result.AddRange(rows.Select(r => new CodeOwnerMember
                {
                    OwnerId = CodeGraphIris.SymbolId(r["s"]), MemberId = CodeGraphIris.SymbolId(r["s"]),
                    OwnerQualifiedName = SparqlResults.Str(r, "qn"), MemberQualifiedName = SparqlResults.Str(r, "qn"),
                    OwnerName = SparqlResults.Str(r, "name"), MemberName = SparqlResults.Str(r, "name"), ParentKind = SparqlResults.Str(r, "pk"),
                }));
            }
            return result;
        }

        /// <summary>
        /// Il ricollegamento dell'SQL (<see cref="CodeSqlLinker"/>) sugli script già caricati: si trovano gli script con frecce verso
        /// un nodo esterno dell'SQL che ora ha un simbolo vero, o frecce già ricollegate il cui simbolo è sparito o cambiato; si
        /// riscrivono solo quelli, e si ricaricano. Quali script, lo dice ciò che è cambiato in questo caricamento
        /// (<see cref="SqlRelinkChangedAsync"/>); tutto il grafo si guarda solo per rimettere in ordine (<see cref="SqlRelinkAllAsync"/>).
        /// </summary>
        private async Task RelinkSqlCoreAsync(string projectPath, ProjectGraphs g, IReadOnlyDictionary<string, string> known, CodeScriptLoadOutcome outcome, SqlRelinkPlan plan, CancellationToken ct)
        {
            if (plan.Skip) return;
            var (scripts, resolve) = plan.Full
                ? await SqlRelinkAllAsync(projectPath, g, plan.Databases, ct)
                : await SqlRelinkChangedAsync(projectPath, g, plan, outcome, ct);
            if (scripts.Count > 0) await ApplySqlRelinkAsync(projectPath, g, known, outcome, scripts, resolve, ct);
            // Finito: da qui il prossimo caricamento può di nuovo partire solo da ciò che cambia.
            if (plan.Full || plan.Pending) await WriteSqlRelinkStateAsync(g, plan.ExpectedState, ct);
        }

        /// <summary>
        /// Gli script da ricollegare, guardando tutto il grafo: ogni freccia verso un nodo esterno dell'SQL e ogni freccia già
        /// ricollegata. È la domanda di prima del 02/12/2026; resta per rimettere in ordine dopo un ricollegamento interrotto o un
        /// cambio dei linguaggi database, e come riferimento nei test (dopo un ricollegamento non deve trovare niente).
        /// </summary>
        private async Task<(SortedSet<string> Scripts, Func<string, string> Resolve)> SqlRelinkAllAsync(string projectPath, ProjectGraphs g, IReadOnlyCollection<string> databases, CancellationToken ct)
        {
            var scripts = new SortedSet<string>(StringComparer.Ordinal);
            var toExternal = await RowsAsync($"SELECT DISTINCT ?sc ?x ?qn WHERE {{ GRAPH {g.DataIri} {{ ?x code:kind \"external\" ; code:language {CodeGraphIris.Lit(RoslynExtractorBase.SqlLanguage)} ; code:qualifiedName ?qn . " +
                "?e a code:Edge ; code:target ?x ; code:fromScript ?sc } }", CodeGraphTimeouts.WholeGraph, ct);
            var relinked = await RowsAsync($"SELECT DISTINCT ?sc ?w ?t WHERE {{ GRAPH {g.DataIri} {{ ?e a code:Edge ; code:written ?w ; code:target ?t ; code:fromScript ?sc . " +
                $"FILTER(STRSTARTS(?w, {CodeGraphIris.Lit(CodeSqlLinker.WrittenPrefix)})) }} }}", CodeGraphTimeouts.WholeGraph, ct);
            if (toExternal.Count == 0 && relinked.Count == 0) return (scripts, null);
            if (databases.Count == 0 && relinked.Count == 0) return (scripts, null);
            var resolve = CodeSqlLinker.Resolver(databases.Count == 0 ? new List<CodeOwnerMember>() : await SymbolsOfLanguagesAsync(projectPath, databases, ct));

            foreach (var r in toExternal)
                if (IsSqlExternal(r["x"], SparqlResults.Str(r, "qn")) && resolve(SparqlResults.Str(r, "qn")) != null) scripts.Add(r["sc"]);
            foreach (var r in relinked)
                if (IsStaleSqlLink(r, resolve)) scripts.Add(r["sc"]);
            return (scripts, resolve);
        }

        /// <summary>Gli script che il ricollegamento riscriverebbe guardando tutto il grafo: vuoto quando il grafo è in ordine.</summary>
        internal async Task<IReadOnlyCollection<string>> SqlRelinkOwedAsync(string projectPath, CancellationToken ct = default)
        {
            var databases = CodeLanguageCatalog.ForProject(projectPath).All.Where(l => l.Definition?.Database == true).Select(l => l.Id).ToList();
            return (await SqlRelinkAllAsync(projectPath, GraphsOf(projectPath), databases, ct)).Scripts;
        }

        private static bool IsSqlExternal(string iri, string qualifiedName)
        {
            var id = CodeGraphIris.SymbolId(iri);
            return id == CodeSqlLinker.ExternalId("table", qualifiedName ?? "") || id == CodeSqlLinker.ExternalId("symbol", qualifiedName ?? "");
        }

        /// <summary>Una freccia già ricollegata (<c>?w</c> il riferimento scritto, <c>?t</c> il bersaglio) che ora andrebbe altrove.</summary>
        private static bool IsStaleSqlLink(Dictionary<string, string> row, Func<string, string> resolve)
        {
            var (kind, name) = CodeSqlLinker.ParseWritten(SparqlResults.Str(row, "w"));
            if (kind == null) return false;
            var expected = resolve(name) ?? CodeSqlLinker.ExternalId(kind, name);
            return expected != CodeGraphIris.SymbolId(row["t"]);
        }

        /// <summary>
        /// Gli script da ricollegare, partendo da ciò che è cambiato in questo caricamento, sempre con valori esatti:
        /// <list type="bullet">
        /// <item>uno script di codice appena caricato che porta SQL: si guardano le sue frecce (lo dice lo script stesso);</item>
        /// <item>un simbolo di un linguaggio database entrato, uscito o cambiato: cambia la risposta solo per i nomi che si cercano
        /// sotto le sue chiavi (<see cref="CodeSqlLinker.KeysOf"/>), interi o senza lo schema davanti. Si guardano le frecce verso
        /// i nodi esterni con quei nomi che ora si risolvono, e le frecce già ricollegate verso i simboli usciti o cambiati e verso
        /// quelli che stanno sotto le stesse chiavi (un secondo simbolo con lo stesso nome rende ambiguo il primo).</item>
        /// </list>
        /// Con sole descrizioni non c'è né l'uno né l'altro: nessuna domanda al grafo.
        /// </summary>
        private async Task<(SortedSet<string> Scripts, Func<string, string> Resolve)> SqlRelinkChangedAsync(string projectPath, ProjectGraphs g, SqlRelinkPlan plan, CodeScriptLoadOutcome outcome, CancellationToken ct)
        {
            var scripts = new SortedSet<string>(outcome.Results.Where(r => r.Loaded && r.TouchesSql).Select(r => r.ScriptPath), StringComparer.Ordinal);

            var loaded = outcome.Results.Where(r => r.Loaded && !CodeGraphPaths.IsDocScript(r.ScriptPath)).Select(r => r.ScriptPath).ToList();
            var after = await DatabaseSymbolsOfScriptsAsync(g, loaded, plan.Databases, ct);
            static string Shape(CodeOwnerMember m) => $"{m.MemberId}\n{m.MemberName}\n{m.MemberQualifiedName}\n{m.ParentKind}";
            var beforeShapes = new HashSet<string>(plan.Before.Select(Shape), StringComparer.Ordinal);
            var afterShapes = new HashSet<string>(after.Select(Shape), StringComparer.Ordinal);
            var changed = plan.Before.Where(m => !afterShapes.Contains(Shape(m))).Concat(after.Where(m => !beforeShapes.Contains(Shape(m)))).ToList();
            if (changed.Count == 0 && scripts.Count == 0) return (scripts, null);

            var all = plan.Databases.Count == 0 ? new List<CodeOwnerMember>() : await SymbolsOfLanguagesAsync(projectPath, plan.Databases, ct);
            var resolve = CodeSqlLinker.Resolver(all);
            if (changed.Count == 0) return (scripts, resolve);

            var keys = new HashSet<string>(changed.SelectMany(CodeSqlLinker.KeysOf), StringComparer.OrdinalIgnoreCase);
            bool Asked(string name)
            {
                var n = (name ?? string.Empty).Trim();
                return keys.Contains(n) || (CodeSqlLinker.WithoutSchema(n) is { } rest && keys.Contains(rest));
            }

            // frecce verso un nodo esterno dell'SQL che ora ha un simbolo: dai nodi esterni (pochi) alle loro frecce
            var externals = await RowsAsync($"SELECT ?x ?qn WHERE {{ GRAPH {g.DataIri} {{ ?x code:kind \"external\" ; code:language {CodeGraphIris.Lit(RoslynExtractorBase.SqlLanguage)} ; code:qualifiedName ?qn }} }}", CodeGraphTimeouts.WholeGraph, ct);
            var found = externals.Where(r => { var qn = SparqlResults.Str(r, "qn"); return Asked(qn) && IsSqlExternal(r["x"], qn) && resolve(qn) != null; })
                .Select(r => r["x"]).Distinct(StringComparer.Ordinal).ToList();
            foreach (var chunk in found.Chunk(SqlRelinkChunk))
            {
                ct.ThrowIfCancellationRequested();
                foreach (var r in await RowsAsync($"SELECT DISTINCT ?sc WHERE {{ GRAPH {g.DataIri} {{ VALUES ?x {{ {string.Join(" ", chunk.Select(CodeGraphIris.Iri))} }} " +
                    "?e a code:Edge ; code:target ?x ; code:fromScript ?sc } }", CodeGraphTimeouts.WholeGraph, ct))
                    scripts.Add(r["sc"]);
            }

            // frecce già ricollegate che ora andrebbero altrove: il loro bersaglio è un simbolo uscito o cambiato, oppure uno che
            // sta sotto una chiave cambiata — anche quella senza lo schema: «GEST.TOTALE» entrato toglie la freccia a «TOTALE»
            var wider = new HashSet<string>(keys, StringComparer.OrdinalIgnoreCase);
            foreach (var key in keys) if (CodeSqlLinker.WithoutSchema(key) is { } rest) wider.Add(rest);
            var targets = new SortedSet<string>(changed.Where(m => m.MemberId != null).Select(m => m.MemberId), StringComparer.Ordinal);
            foreach (var m in all) if (m.MemberId != null && CodeSqlLinker.KeysOf(m).Any(wider.Contains)) targets.Add(m.MemberId);
            foreach (var chunk in targets.Chunk(SqlRelinkChunk))
            {
                ct.ThrowIfCancellationRequested();
                foreach (var r in await RowsAsync($"SELECT DISTINCT ?sc ?w ?t WHERE {{ GRAPH {g.DataIri} {{ VALUES ?t {{ {string.Join(" ", chunk.Select(id => CodeGraphIris.Iri(CodeGraphIris.Symbol(id))))} }} " +
                    "?e a code:Edge ; code:target ?t ; code:written ?w ; code:fromScript ?sc } }", CodeGraphTimeouts.WholeGraph, ct))
                    if (IsStaleSqlLink(r, resolve)) scripts.Add(r["sc"]);
            }
            return (scripts, resolve);
        }

        /// <summary>Riscrive gli script scelti con le frecce dell'SQL al posto giusto, li ricarica e toglie i nodi esterni dell'SQL rimasti senza frecce.</summary>
        private async Task ApplySqlRelinkAsync(string projectPath, ProjectGraphs g, IReadOnlyDictionary<string, string> known, CodeScriptLoadOutcome outcome,
            IReadOnlyCollection<string> scripts, Func<string, string> resolve, CancellationToken ct)
        {
            var batch = new List<(CodeScriptResult Result, string Update)>();
            var reload = new CodeScriptLoadOutcome();
            foreach (var rel in scripts)
            {
                ct.ThrowIfCancellationRequested();
                var abs = Path.Combine(projectPath, rel.Replace('/', Path.DirectorySeparatorChar));
                if (!File.Exists(abs) || !CodeGraphPaths.IsAstScript(abs)) continue;
                CodeScript script;
                try { script = CodeScriptTurtle.Read(File.ReadAllText(abs, Encoding.UTF8), rel); }
                catch (CodeScriptFormatException ex)
                {
                    // uno script che non si rilegge resta com'è: il caricamento l'ha già detto; gli altri si ricollegano lo stesso
                    _logger?.LogWarning("[CodeGraph] '{Project}': ricollegamento dell'SQL saltato per uno script: {Error}", projectPath, ex.Message);
                    continue;
                }
                var moved = CodeSqlLinker.Relink(script, resolve);
                if (moved == 0 || !CodeScriptWriter.WriteIfChanged(abs, CodeScriptWriter.Serialize(script))) continue;
                outcome.SqlRelinked += moved;
                outcome.SqlRelinkedScripts.Add(rel);
                known.TryGetValue(rel, out var previousHash);
                var (result, update) = PrepareOne(g, abs, rel, previousHash);
                if (update == null) { if (result.HasError) outcome.Results.Add(result); continue; }
                batch.Add((result, update));
            }
            await FlushBatchAsync(g, batch, reload, ct);
            foreach (var failed in reload.Results.Where(r => r.HasError)) outcome.Results.Add(failed);
            // Un nodo esterno non ha uno script (è condiviso): quello dell'SQL rimasto senza frecce resterebbe nel grafo, e chi
            // cerca «STORICO_RAPPORTI» troverebbe un nodo isolato accanto alla tabella vera (visto con MarkAgent, 12/11/2026).
            await UpdateAsync(CodeOntology.SparqlPrefixes +
                $"DELETE {{ GRAPH {g.DataIri} {{ ?x ?p ?o }} }} WHERE {{ GRAPH {g.DataIri} {{ ?x code:kind \"external\" ; code:language {CodeGraphIris.Lit(RoslynExtractorBase.SqlLanguage)} ; ?p ?o . " +
                "FILTER NOT EXISTS { ?e code:target ?x } FILTER NOT EXISTS { ?s ?r ?x } } }", ct);
            if (outcome.SqlRelinked > 0)
                _logger?.LogInformation("[CodeGraph] '{Project}': {Edges} frecce dell'SQL ricollegate in {Scripts} script ({List})",
                    projectPath, outcome.SqlRelinked, outcome.SqlRelinkedScripts.Count, string.Join(", ", outcome.SqlRelinkedScripts.Take(5)));
        }

        public async Task<(long Folder, long Total)> TripleCountsAsync(string projectPath, string folderRelative, CancellationToken ct = default, Action<int, int> progress = null)
        {
            var g = GraphsOf(projectPath);
            var prefix = CodeGraphPaths.ScriptsFolderName + "/" + (folderRelative ?? string.Empty).Replace('\\', '/').Trim('/') + "/";
            var lit = CodeGraphIris.Lit(prefix);
            // Gli script della cartella, come nella ricarica da capo: quelli con uno stato, più quelli che hanno lasciato nodi
            // senza stato. La seconda lettura passa su tutti i code:fromScript e ha il tempo delle letture sul grafo intero.
            var scripts = new SortedSet<string>(StringComparer.Ordinal);
            foreach (var r in await RowsAsync($"SELECT ?sc WHERE {{ GRAPH {g.StateIri} {{ ?s a code:Script ; code:scriptPath ?sc . FILTER(STRSTARTS(?sc, {lit})) }} }}", CodeGraphTimeouts.WholeGraph, ct)) scripts.Add(r["sc"]);
            foreach (var r in await RowsAsync($"SELECT DISTINCT ?sc WHERE {{ GRAPH {g.DataIri} {{ ?s code:fromScript ?sc . FILTER(STRSTARTS(?sc, {lit})) }} }}", CodeGraphTimeouts.WholeGraph, ct)) scripts.Add(r["sc"]);
            // Lo stesso perimetro della ricarica da capo (RemoveScriptsUpdate): i nodi dei suoi script con tutte le loro triple, più
            // l'arco diretto di ogni nodo arco. L'arco diretto ha per soggetto il simbolo di partenza, quasi sempre un nodo della
            // cartella e quindi già contato: si aggiungono solo quelli che partono da fuori, una volta (prima: 102% del database).
            // A blocchi di script esatti (02/12/2026, dal cliente: «Non riesco a contare le triple», 15 secondi): con il filtro
            // sul percorso ogni conteggio leggeva tutte le triple del grafo. Le triple si sommano fra i blocchi; gli archi da
            // fuori sono distinti su tutta la cartella, quindi si uniscono qui e non si contano blocco per blocco.
            long nodes = 0;
            var outside = new HashSet<string>(StringComparer.Ordinal);
            var counted = 0;
            progress?.Invoke(0, scripts.Count);
            foreach (var chunk in scripts.Chunk(BatchScripts))
            {
                ct.ThrowIfCancellationRequested();
                var values = string.Join(" ", chunk.Select(CodeGraphIris.Lit));
                // un nodo scritto da più script della cartella (lo stesso arco visto da due file) si conta una volta, con lo
                // script che viene prima: contato per ogni script, la cartella superava il database
                nodes += N(await RowsAsync($"SELECT (COUNT(*) AS ?n) WHERE {{ GRAPH {g.DataIri} {{ VALUES ?sc {{ {values} }} ?s code:fromScript ?sc . " +
                    $"FILTER NOT EXISTS {{ ?s code:fromScript ?first . FILTER(STR(?first) < STR(?sc) && STRSTARTS(?first, {lit})) }} ?s ?p ?o }} }}", CodeGraphTimeouts.Broad, ct));
                foreach (var r in await RowsAsync($"SELECT DISTINCT ?a ?p ?b WHERE {{ GRAPH {g.DataIri} {{ VALUES ?sc {{ {values} }} ?e code:fromScript ?sc ; a code:Edge ; code:source ?a ; code:target ?b ; code:relationIri ?p . " +
                    $"FILTER NOT EXISTS {{ ?a code:fromScript ?sa . FILTER(STRSTARTS(?sa, {lit})) }} }} }}", CodeGraphTimeouts.Broad, ct))
                    outside.Add(SparqlResults.Str(r, "a") + " " + SparqlResults.Str(r, "p") + " " + SparqlResults.Str(r, "b"));
                progress?.Invoke(counted += chunk.Length, scripts.Count);
            }
            // tutto il dataset: ogni progetto, il grafo di default e gli stati. Non si può restringere.
            var total = await RowsAsync("SELECT (COUNT(*) AS ?n) WHERE { { ?s ?p ?o } UNION { GRAPH ?g { ?s ?p ?o } } }", CodeGraphTimeouts.WholeGraph, ct);
            return (nodes + outside.Count, N(total));
        }

        private static long N(List<Dictionary<string, string>> rows) => long.TryParse(rows.FirstOrDefault() is { } r ? SparqlResults.Str(r, "n") : null, out var v) ? v : 0;

        /// <summary>Il conteggio della cartella con due domande su tutto il grafo (ogni nodo una volta): la verità con cui si confronta quello a blocchi.</summary>
        internal async Task<long> FolderTriplesWholeAsync(string projectPath, string folderRelative, CancellationToken ct = default)
        {
            var g = GraphsOf(projectPath);
            var prefix = CodeGraphIris.Lit(CodeGraphPaths.ScriptsFolderName + "/" + (folderRelative ?? string.Empty).Replace('\\', '/').Trim('/') + "/");
            var nodes = await RowsAsync($"SELECT (COUNT(*) AS ?n) WHERE {{ GRAPH {g.DataIri} {{ {{ SELECT DISTINCT ?s WHERE {{ ?s code:fromScript ?sc . FILTER(STRSTARTS(?sc, {prefix})) }} }} ?s ?p ?o }} }}", CodeGraphTimeouts.WholeGraph, ct);
            var edges = await RowsAsync($"SELECT (COUNT(DISTINCT ?k) AS ?n) WHERE {{ GRAPH {g.DataIri} {{ ?e a code:Edge ; code:fromScript ?sc ; code:source ?a ; code:target ?b ; code:relationIri ?p . " +
                $"FILTER(STRSTARTS(?sc, {prefix})) FILTER NOT EXISTS {{ ?a code:fromScript ?sa . FILTER(STRSTARTS(?sa, {prefix})) }} BIND(CONCAT(STR(?a), \" \", STR(?p), \" \", STR(?b)) AS ?k) }} }}", CodeGraphTimeouts.WholeGraph, ct);
            return N(nodes) + N(edges);
        }

        public Task<bool> CompactIfGrownAsync(CancellationToken ct = default, Action<string, int, int> progress = null)
            => _fuseki.CompactIfGrownAsync(CodeOntology.Dataset, ct, CompactSteps(progress));

        public Task CompactAsync(CancellationToken ct = default, Action<string, int, int> progress = null) => _fuseki.CompactAsync(CodeOntology.Dataset, ct, CompactSteps(progress));

        public async Task<CodeScriptLoadOutcome> ReloadFolderAsync(string projectPath, string folderRelative, CancellationToken ct = default, Action<string, int, int> progress = null, bool compact = true, CodeAlignmentPoint alignedTo = null)
        {
            if (string.IsNullOrWhiteSpace(folderRelative))
                throw new ArgumentException(UiText.Say("La ricarica da capo vuole la cartella program: folderRelative è vuoto.", "A full reload needs the program folder: folderRelative is empty."), nameof(folderRelative));
            var g = GraphsOf(projectPath);
            var prefix = CodeGraphPaths.ScriptsFolderName + "/" + folderRelative.Replace('\\', '/').Trim('/') + "/";
            var gate = GateFor(projectPath);
            var started = DateTime.UtcNow;
            await EnterJobAsync(gate, ct);
            var scripts = 0;
            try
            {
                // Da qui il grafo non è più allineato a nessun punto di git: se la ricarica si ferma a metà, il prossimo
                // allineamento confronta tutti gli script e la finisce (gli script tolti non risulterebbero cambiati a git).
                await WriteAlignmentPointAsync(g, null, null, ct);
                // gli script della cartella: quelli con uno stato, più quelli che hanno lasciato nodi senza stato. La seconda lettura
                // passa su tutti i code:fromScript del grafo: ha il tempo delle letture sul grafo intero, non i 15 secondi delle
                // domande interattive (15/12/2026, dal cliente: analisi riuscita e poi «non ha risposto in 15 secondi»).
                var lit = CodeGraphIris.Lit(prefix);
                var rels = new SortedSet<string>(StringComparer.Ordinal);
                foreach (var r in await RowsAsync($"SELECT ?sc WHERE {{ GRAPH {g.StateIri} {{ ?s a code:Script ; code:scriptPath ?sc . FILTER(STRSTARTS(?sc, {lit})) }} }}", CodeGraphTimeouts.WholeGraph, ct)) rels.Add(r["sc"]);
                foreach (var r in await RowsAsync($"SELECT DISTINCT ?sc WHERE {{ GRAPH {g.DataIri} {{ ?s code:fromScript ?sc . FILTER(STRSTARTS(?sc, {lit})) }} }}", CodeGraphTimeouts.WholeGraph, ct)) rels.Add(r["sc"]);
                scripts = rels.Count;
                var chunks = rels.Chunk(BatchScripts).ToList();
                var chunkDone = 0;
                foreach (var chunk in chunks)
                {
                    ct.ThrowIfCancellationRequested();
                    progress?.Invoke(StepRemove, ++chunkDone, chunks.Count);
                    await UpdateAsync(CodeTripleWriter.RemoveScriptsUpdate(chunk, g.Data), ct);
                }
                await UpdateAsync(CodeTripleWriter.RemoveFolderStateUpdate(prefix, g.State), ct);
            }
            finally { LeaveJob(gate); }
            _logger?.LogInformation("[CodeGraph] '{Project}': cartella '{Folder}' tolta dal grafo ({Scripts} script, lotti da {Batch}) in {Seconds:0.0} s, si ricarica da capo",
                projectPath, folderRelative, scripts, BatchScripts, (DateTime.UtcNow - started).TotalSeconds);
            // senza stato, gli script della cartella risultano tutti da caricare: lotti e compattazione come all'apertura
            return await LoadProjectAsync(projectPath, ct, compact, progress, alignedTo);
        }

        public async Task<CodeScriptLoadOutcome> AlignScriptsAsync(string projectPath, IReadOnlyCollection<string> candidateRels, CodeAlignmentPoint now, CancellationToken ct = default,
            bool compact = true, Action<string, int, int> progress = null)
        {
            if (now == null) throw new ArgumentNullException(nameof(now));
            var outcome = new CodeScriptLoadOutcome();
            var g = GraphsOf(projectPath);
            var gate = GateFor(projectPath);
            await EnterJobAsync(gate, ct);
            var alignStarted = System.Diagnostics.Stopwatch.StartNew();
            try
            {
                // prima gli ast (i simboli), poi i doc e le regole (che vi si agganciano), come nell'allineamento completo
                var candidates = candidateRels.Select(r => r.Replace('\\', '/')).Distinct(StringComparer.Ordinal)
                    .Select(rel => (File: Path.GetFullPath(Path.Combine(projectPath, rel.Replace('/', Path.DirectorySeparatorChar))), Rel: rel))
                    .Where(c => CodeGraphPaths.IsLoadableScript(c.File))
                    .OrderBy(c => CodeGraphPaths.IsAstScript(c.File) ? 0 : CodeGraphPaths.IsDocScript(c.File) ? 1 : 2).ThenBy(c => c.Rel, StringComparer.Ordinal).ToList();
                var known = await ReadScriptStatesAsync(g, candidates.Select(c => c.Rel).ToList(), ct);
                var toLoad = new List<(string File, string Rel)>();
                var unchanged = new List<CodeScriptResult>();
                var goneScripts = new List<string>();
                var compared = 0;
                foreach (var (file, rel) in candidates)
                {
                    ct.ThrowIfCancellationRequested();
                    progress?.Invoke(StepCompare, ++compared, candidates.Count);
                    if (!File.Exists(file))
                    {
                        // tolto dal disco: esce dal grafo solo se c'era entrato
                        if (known.ContainsKey(rel)) goneScripts.Add(rel);
                        continue;
                    }
                    string hash = null;
                    try { hash = Sha256(File.ReadAllText(file, Encoding.UTF8)); }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { /* lo rilegge PrepareOne, che dice l'errore */ }
                    if (hash != null && known.TryGetValue(rel, out var previousHash) && string.Equals(hash, previousHash, StringComparison.OrdinalIgnoreCase))
                        unchanged.Add(new CodeScriptResult { ScriptPath = rel, Kind = CodeGraphPaths.KindName(CodeGraphPaths.KindOf(rel)), Skipped = true });
                    else toLoad.Add((file, rel));
                }
                await ApplyAlignmentCoreAsync(projectPath, g, known, toLoad, goneScripts, unchanged, outcome, compact, progress, alignStarted, ct);
                await WriteAlignmentPointAsync(g, now, outcome, ct);
                return outcome;
            }
            finally { LeaveJob(gate); }
        }

        public async Task<CodeAlignmentPoint> GetAlignmentPointAsync(string projectPath, CancellationToken ct = default)
        {
            var g = GraphsOf(projectPath);
            var s = CodeGraphIris.Iri(CodeGraphIris.AlignmentPoint(g.Hash));
            var rows = await RowsAsync($"SELECT ?t ?v WHERE {{ GRAPH {g.StateIri} {{ {s} code:alignedTree ?t ; code:alignedSchema ?v }} }}", ct);
            if (rows.Count == 0) return null;
            var point = new CodeAlignmentPoint { Tree = rows[0]["t"], Schema = int.Parse(SparqlResults.Str(rows[0], "v") ?? "0", System.Globalization.CultureInfo.InvariantCulture) };
            foreach (var r in await RowsAsync($"SELECT ?d WHERE {{ GRAPH {g.StateIri} {{ {s} code:alignedDirty ?d }} }}", ct)) point.Dirty.Add(r["d"]);
            return point;
        }

        /// <summary>
        /// Ricorda il punto di git dell'allineamento appena fatto, o lo cancella se <paramref name="point"/> è null. Gli script
        /// che non si sono caricati restano fra i «non salvati»: l'allineamento dopo li riprova, come fa quello completo.
        /// </summary>
        private async Task WriteAlignmentPointAsync(ProjectGraphs g, CodeAlignmentPoint point, CodeScriptLoadOutcome outcome, CancellationToken ct)
        {
            var s = CodeGraphIris.Iri(CodeGraphIris.AlignmentPoint(g.Hash));
            var sb = new StringBuilder($"DELETE WHERE {{ GRAPH {g.StateIri} {{ {s} ?p ?o }} }}");
            if (point != null)
            {
                var dirty = new SortedSet<string>(point.Dirty, StringComparer.Ordinal);
                foreach (var failed in outcome.Results.Where(r => r.HasError)) dirty.Add(failed.ScriptPath);
                sb.Append($" ;\nINSERT DATA {{ GRAPH {g.StateIri} {{ {s} code:alignedTree {CodeGraphIris.Lit(point.Tree)} ; code:alignedSchema {point.Schema.ToString(System.Globalization.CultureInfo.InvariantCulture)}");
                foreach (var d in dirty) sb.Append(" ; code:alignedDirty ").Append(CodeGraphIris.Lit(d));
                sb.Append(" } }");
            }
            await UpdateAsync(sb.ToString(), ct);
        }

        public async Task<CodeScriptLoadOutcome> LoadWrittenScriptsAsync(string projectPath, IReadOnlyCollection<string> scriptAbsolutePaths, CancellationToken ct = default)
        {
            var outcome = new CodeScriptLoadOutcome();
            var files = scriptAbsolutePaths.Where(f => !CodeGraphPaths.IsLegacyScript(f)).Select(Path.GetFullPath).Distinct(StringComparer.Ordinal)
                .Select(f => (File: f, Rel: CodeGraphPaths.ToProjectRelative(projectPath, f))).OrderBy(f => f.Rel, StringComparer.Ordinal).ToList();
            if (files.Count == 0) return outcome;
            var g = GraphsOf(projectPath);
            var gate = GateFor(projectPath);
            await EnterJobAsync(gate, ct);
            try
            {
                var known = await ReadScriptStatesAsync(g, files.Select(f => f.Rel).ToList(), ct);
                var batch = new List<(CodeScriptResult Result, string Update)>();
                foreach (var (file, rel) in files)
                {
                    ct.ThrowIfCancellationRequested();
                    known.TryGetValue(rel, out var previousHash);
                    var (result, update) = PrepareOne(g, file, rel, previousHash);
                    if (update == null) { outcome.Results.Add(result); continue; }
                    batch.Add((result, update));
                    if (batch.Count >= BatchScripts || batch.Sum(b => b.Update.Length) >= BatchChars)
                        await FlushBatchAsync(g, batch, outcome, ct);
                }
                await FlushBatchAsync(g, batch, outcome, ct);
                return outcome;
            }
            finally { LeaveJob(gate); }
        }

        public async Task<CodeScriptResult> LoadScriptAsync(string projectPath, string scriptAbsolutePath, CancellationToken ct = default)
        {
            // Un JSON Lines (prima del 12/10/2026) non si carica: lo converte LoadProjectAsync all'apertura, e la sua
            // cancellazione toglie le triple vecchie (RemoveScriptAsync). Qui solo il .ttl.
            if (CodeGraphPaths.IsLegacyScript(scriptAbsolutePath))
                return new CodeScriptResult { ScriptPath = CodeGraphPaths.ToProjectRelative(projectPath, scriptAbsolutePath), Skipped = true };
            var g = GraphsOf(projectPath);
            var gate = GateFor(projectPath);
            await EnterJobAsync(gate, ct);
            try
            {
                var rel = CodeGraphPaths.ToProjectRelative(projectPath, scriptAbsolutePath);
                (await ReadScriptStatesAsync(g, ct)).TryGetValue(rel, out var previousHash);
                return await LoadOneAsync(g, Path.GetFullPath(scriptAbsolutePath), rel, previousHash, ct);
            }
            finally { LeaveJob(gate); }
        }

        public async Task<CodeScriptResult> RemoveScriptAsync(string projectPath, string scriptAbsolutePath, CancellationToken ct = default)
        {
            var g = GraphsOf(projectPath);
            var gate = GateFor(projectPath);
            await EnterJobAsync(gate, ct);
            try { return await RemoveOneAsync(g, CodeGraphPaths.ToProjectRelative(projectPath, scriptAbsolutePath), ct); }
            finally { LeaveJob(gate); }
        }

        /// <summary>Quanti script al massimo in una richiesta a Fuseki, e quanti caratteri di update.</summary>
        public const int BatchScripts = 200;
        /// <summary>Dopo tanti script caricati in un giro si chiede a Fuseki di compattare il dataset.</summary>
        public const int CompactAfterScripts = 100;
        public const int BatchChars = 8_000_000;

        /// <summary>Legge, controlla e traduce uno script; l'update è null se non c'è niente da mandare (invariato o rifiutato).</summary>
        private (CodeScriptResult Result, string Update) PrepareOne(ProjectGraphs g, string absolutePath, string rel, string previousHash)
        {
            var result = new CodeScriptResult { ScriptPath = rel, Kind = CodeGraphPaths.KindName(CodeGraphPaths.KindOf(rel)) };
            try
            {
                var content = File.ReadAllText(absolutePath, Encoding.UTF8);
                var hash = Sha256(content);
                if (string.Equals(hash, previousHash, StringComparison.OrdinalIgnoreCase))
                {
                    result.Skipped = true;
                    return (result, null);
                }

                var script = CodeScriptParser.Parse(content, rel);
                var expectedKind = CodeGraphPaths.KindOf(rel);
                if (script.Header.Kind != expectedKind)
                    throw new CodeScriptFormatException(rel, 1, UiText.Say($"kind '{CodeGraphPaths.KindName(script.Header.Kind)}' ma il file si chiama *{CodeGraphPaths.SuffixOf(expectedKind)}", $"kind '{CodeGraphPaths.KindName(script.Header.Kind)}' but the file is named *{CodeGraphPaths.SuffixOf(expectedKind)}"));

                // Dati e stato nella stessa richiesta: insieme, o niente.
                var update = script.Header.Kind switch
                {
                    CodeScriptKind.Ast => CodeTripleWriter.LoadAstUpdate(script, rel, g.Data),
                    CodeScriptKind.Rule => CodeTripleWriter.LoadRuleUpdate(script, rel, g.Data),
                    _ => CodeTripleWriter.LoadDocUpdate(script, rel, g.Data),
                };
                update += ";\n" + CodeTripleWriter.ScriptStateUpsert(g.State, CodeGraphIris.Script(g.Hash, rel), rel, result.Kind, hash,
                    script.Header.Schema, script.RecordCount, DateTime.UtcNow.ToString("o"));
                result.RecordCount = script.RecordCount;
                result.TouchesSql = script.Header.Kind == CodeScriptKind.Ast && CodeSqlLinker.Touches(script);
                return (result, update);
            }
            catch (CodeScriptFormatException ex)
            {
                result.Error = ex.Message;
                _logger?.LogWarning("[CodeGraph] script rifiutato: {Why}", ex.Message);
                return (result, null);
            }
            catch (Exception ex)
            {
                result.Error = $"'{rel}': {ex.Message}";
                _logger?.LogError(ex, "[CodeGraph] lettura fallita per {Script}", rel);
                return (result, null);
            }
        }

        /// <summary>Manda il lotto in una richiesta sola (una transazione); se Fuseki la rifiuta, ogni script del lotto porta l'errore.</summary>
        private async Task FlushBatchAsync(ProjectGraphs g, List<(CodeScriptResult Result, string Update)> batch, CodeScriptLoadOutcome outcome, CancellationToken ct)
        {
            if (batch.Count == 0) return;
            var sb = new StringBuilder(CodeOntology.SparqlPrefixes);
            foreach (var (_, update) in batch)
            {
                // Ogni update del writer porta i suoi PREFIX: in un lotto li dichiara solo la testa.
                sb.Append(update.StartsWith("PREFIX", StringComparison.Ordinal) ? update.Substring(CodeOntology.SparqlPrefixes.Length) : update).Append(";\n");
            }
            try
            {
                await UpdateAsync(sb.ToString(), ct);
                foreach (var (result, _) in batch) result.Loaded = true;
            }
            catch (FusekiUnavailableException) { throw; }
            catch (OperationCanceledException) { throw; }
            catch (CodeGraphWriteTimeoutException) { throw; }   // Fuseki sta ancora scrivendo: gli altri si metterebbero in coda dietro
            catch (Exception ex)
            {
                _logger?.LogError(ex, "[CodeGraph] lotto di {Count} script rifiutato da Fuseki", batch.Count);
                foreach (var (result, _) in batch) result.Error = UiText.Say($"'{result.ScriptPath}': lotto rifiutato da Fuseki — {ex.Message}", $"'{result.ScriptPath}': batch rejected by Fuseki — {ex.Message}");
            }
            finally
            {
                foreach (var (result, _) in batch) outcome.Results.Add(result);
                batch.Clear();
            }
        }

        private async Task<CodeScriptResult> LoadOneAsync(ProjectGraphs g, string absolutePath, string rel, string previousHash, CancellationToken ct)
        {
            var (result, update) = PrepareOne(g, absolutePath, rel, previousHash);
            if (update == null) return result;
            try
            {
                await UpdateAsync(update, ct);
                result.Loaded = true;
                return result;
            }
            catch (FusekiUnavailableException) { throw; }
            catch (OperationCanceledException) { throw; }
            catch (CodeGraphWriteTimeoutException) { throw; }   // Fuseki sta ancora scrivendo: gli altri si metterebbero in coda dietro
            catch (Exception ex)
            {
                result.Error = $"'{rel}': {ex.Message}";
                _logger?.LogError(ex, "[CodeGraph] caricamento fallito per {Script}", rel);
                return result;
            }
        }

        /// <summary>Via dal grafo, in una richiesta sola, tutto ciò che gli script dati avevano portato, e il loro stato.</summary>
        private async Task<List<CodeScriptResult>> RemoveBatchAsync(ProjectGraphs g, IReadOnlyList<string> rels, CancellationToken ct)
        {
            var results = rels.Select(rel => new CodeScriptResult { ScriptPath = rel, Kind = CodeGraphPaths.KindName(CodeGraphPaths.KindOf(rel)) }).ToList();
            try
            {
                var sb = new StringBuilder(CodeTripleWriter.RemoveScriptsUpdate(rels, g.Data));
                // ScriptStateRemove non chiude con «;»: in fila serve fra una e l'altra
                foreach (var rel in rels) sb.Append(CodeTripleWriter.ScriptStateRemove(g.State, CodeGraphIris.Script(g.Hash, rel)).TrimEnd()).Append(" ;\n");
                await UpdateAsync(sb.ToString(), ct);
                foreach (var r in results) r.Removed = true;
            }
            catch (FusekiUnavailableException) { throw; }
            catch (OperationCanceledException) { throw; }
            catch (CodeGraphWriteTimeoutException) { throw; }   // Fuseki sta ancora scrivendo: gli altri si metterebbero in coda dietro
            catch (Exception ex)
            {
                _logger?.LogError(ex, "[CodeGraph] rimozione di un lotto di {Count} script rifiutata da Fuseki", rels.Count);
                foreach (var r in results) r.Error = UiText.Say($"'{r.ScriptPath}': rimozione rifiutata da Fuseki — {ex.Message}", $"'{r.ScriptPath}': removal rejected by Fuseki — {ex.Message}");
            }
            return results;
        }

        private async Task<CodeScriptResult> RemoveOneAsync(ProjectGraphs g, string rel, CancellationToken ct)
        {
            var result = new CodeScriptResult { ScriptPath = rel, Kind = CodeGraphPaths.KindName(CodeGraphPaths.KindOf(rel)) };
            try
            {
                var update = CodeTripleWriter.RemoveUpdate(rel, g.Data) +
                             CodeTripleWriter.ScriptStateRemove(g.State, CodeGraphIris.Script(g.Hash, rel));
                await UpdateAsync(update, ct);
                result.Removed = true;
                return result;
            }
            catch (FusekiUnavailableException) { throw; }
            catch (OperationCanceledException) { throw; }
            catch (CodeGraphWriteTimeoutException) { throw; }   // Fuseki sta ancora scrivendo: gli altri si metterebbero in coda dietro
            catch (Exception ex)
            {
                result.Error = $"'{rel}': {ex.Message}";
                _logger?.LogError(ex, "[CodeGraph] rimozione fallita per {Script}", rel);
                return result;
            }
        }

        // ------------------------------------------------------------------ stato

        private async Task<Dictionary<string, string>> ReadScriptStatesAsync(ProjectGraphs g, CancellationToken ct)
        {
            var rows = await RowsAsync($"SELECT ?p ?h WHERE {{ GRAPH {g.StateIri} {{ ?s a code:Script ; code:scriptPath ?p ; code:contentHash ?h }} }}", ct);
            var map = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var r in rows) map[r["p"]] = r["h"];
            return map;
        }

        /// <summary>Le impronte caricate dei soli script chiesti: a pezzi con VALUES esatti, senza leggere lo stato di tutto il progetto.</summary>
        private async Task<Dictionary<string, string>> ReadScriptStatesAsync(ProjectGraphs g, IReadOnlyList<string> rels, CancellationToken ct)
        {
            var map = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var chunk in rels.Chunk(StateChunk))
            {
                ct.ThrowIfCancellationRequested();
                var values = string.Join(" ", chunk.Select(CodeGraphIris.Lit));
                foreach (var r in await RowsAsync($"SELECT ?p ?h WHERE {{ GRAPH {g.StateIri} {{ VALUES ?p {{ {values} }} ?s a code:Script ; code:scriptPath ?p ; code:contentHash ?h }} }}", ct))
                    map[r["p"]] = r["h"];
            }
            return map;
        }

        /// <summary>Quanti script in una lettura delle impronte con VALUES.</summary>
        public const int StateChunk = 500;

        public async Task<CodeDatabaseHealth> DatabaseHealthAsync(string projectPath, CancellationToken ct = default)
        {
            var g = GraphsOf(projectPath);
            var health = new CodeDatabaseHealth();

            // Ogni grafo col suo numero di triple: una passata su tutto il database, di tutti i progetti.
            const string prefix = "urn:mde:code:";
            var perProject = new Dictionary<string, long>(StringComparer.Ordinal);
            foreach (var r in await RowsAsync("SELECT ?g (COUNT(*) AS ?n) WHERE { GRAPH ?g { ?s ?p ?o } } GROUP BY ?g", CodeGraphTimeouts.WholeGraph, ct))
            {
                var name = SparqlResults.Str(r, "g") ?? string.Empty;
                var n = long.TryParse(SparqlResults.Str(r, "n"), out var v) ? v : 0;
                health.TotalTriples += n;
                var cut = name.StartsWith(prefix, StringComparison.Ordinal) ? name.IndexOf(':', prefix.Length) : -1;
                if (cut < 0) { health.OtherTriples += n; continue; }
                var hash = name.Substring(prefix.Length, cut - prefix.Length);
                perProject[hash] = perProject.TryGetValue(hash, out var had) ? had + n : n;
            }
            health.Projects = perProject.OrderByDescending(p => p.Value).ThenBy(p => p.Key, StringComparer.Ordinal)
                .Select(p => new CodeDatabaseProject { Hash = p.Key, Triples = p.Value }).ToList();

            // Gli script del progetto: su disco, ricordati dal grafo, e quelli che hanno lasciato nodi senza essere ricordati.
            var remembered = await ReadScriptStatesAsync(g, ct);
            var onDisk = new HashSet<string>(StringComparer.Ordinal);
            var root = CodeGraphPaths.GetScriptsRoot(projectPath);
            if (Directory.Exists(root))
                foreach (var f in Directory.EnumerateFiles(root, "*.ttl", SearchOption.AllDirectories).Where(CodeGraphPaths.IsLoadableScript))
                    onDisk.Add(CodeGraphPaths.ToProjectRelative(projectPath, f));
            var withNodes = (await RowsAsync($"SELECT DISTINCT ?sc WHERE {{ GRAPH {g.DataIri} {{ ?s code:fromScript ?sc }} }}", CodeGraphTimeouts.WholeGraph, ct))
                .Select(r => r["sc"]).ToList();
            health.Alignment = new CodeScriptAlignment
            {
                OnDisk = onDisk.Count,
                InGraph = remembered.Count,
                MissingInGraph = onDisk.Count(s => !remembered.ContainsKey(s)),
                NotOnDisk = remembered.Keys.Count(s => !onDisk.Contains(s)),
                DataWithoutState = withNodes.Count(s => !remembered.ContainsKey(s)),
            };
            return health;
        }

        /// <summary>La forma dell'hash di un progetto (<see cref="CodeGraphIris.ProjectHash"/>): finisce nel nome di un grafo.</summary>
        private static readonly System.Text.RegularExpressions.Regex ProjectHashShape = new("^[0-9a-f]{32}$", System.Text.RegularExpressions.RegexOptions.CultureInvariant);

        public async Task RemoveProjectGraphsAsync(string projectHash, CancellationToken ct = default)
        {
            if (projectHash == null || !ProjectHashShape.IsMatch(projectHash))
                throw new ArgumentException(UiText.Say($"'{projectHash}' non è l'hash di un progetto del grafo del codice (32 cifre esadecimali minuscole).",
                    $"'{projectHash}' is not the hash of a code graph project (32 lowercase hexadecimal digits)."), nameof(projectHash));
            var started = DateTime.UtcNow;
            // Un DROP per grafo, in una transazione: la strada più veloce e che gonfia meno il database (vedi RemoveProject).
            await UpdateAsync($"DROP SILENT GRAPH {CodeGraphIris.Iri(CodeGraphIris.DataGraph(projectHash))} ; DROP SILENT GRAPH {CodeGraphIris.Iri(CodeGraphIris.StateGraph(projectHash))}",
                CodeGraphTimeouts.RemoveProject, ct);
            _logger?.LogInformation("[CodeGraph] progetto {Hash}: grafi dei dati e dello stato tolti dal database in {Seconds:0.0} s", projectHash, (DateTime.UtcNow - started).TotalSeconds);
        }

        public async Task<CodeGraphStatus> GetStatusAsync(string projectPath, CancellationToken ct = default)
        {
            var g = GraphsOf(projectPath);
            var baseUri = await _fuseki.EnsureRunningAsync(ct);
            var status = new CodeGraphStatus { Endpoint = baseUri + "/" + CodeOntology.Dataset, Graph = g.Data };

            var counts = (await RowsAsync(
                // conta tutto il grafo del progetto: è una lettura dell'intero grafo, a richiesta, con il suo tempo (dal cliente scadeva a 15 s)
                $"SELECT (COUNT(DISTINCT ?f) AS ?files) (COUNT(DISTINCT ?sym) AS ?symbols) (COUNT(DISTINCT ?ext) AS ?externals) " +
                $"(COUNT(DISTINCT ?p) AS ?parameters) (COUNT(DISTINCT ?e) AS ?edges) (COUNT(DISTINCT ?d) AS ?described) WHERE {{ GRAPH {g.DataIri} {{ " +
                "{ ?f a code:File } UNION { ?sym a code:Symbol ; code:kind ?k . FILTER(?k != \"external\") } UNION { ?ext a code:Symbol ; code:kind \"external\" } " +
                "UNION { ?p a code:Parameter } UNION { ?e a code:Edge } UNION { ?d a code:Description } } }", CodeGraphTimeouts.WholeGraph, ct)).FirstOrDefault();
            if (counts != null)
            {
                status.Files = SparqlResults.Count(counts, "files");
                status.Symbols = SparqlResults.Count(counts, "symbols");
                status.ExternalSymbols = SparqlResults.Count(counts, "externals");
                status.Parameters = SparqlResults.Count(counts, "parameters");
                status.Edges = SparqlResults.Count(counts, "edges");
                status.DescribedSymbols = SparqlResults.Count(counts, "described");
            }
            var loaded = await ReadScriptStatesAsync(g, ct);
            status.ScriptsLoaded = loaded.Count;

            var root = CodeGraphPaths.GetScriptsRoot(projectPath);
            status.ScriptsFolderExists = Directory.Exists(root);
            if (!status.ScriptsFolderExists) return status;
            foreach (var f in Directory.EnumerateFiles(root, "*.ttl", SearchOption.AllDirectories)
                                       .Where(CodeGraphPaths.IsLoadableScript))
            {
                status.ScriptsOnDisk++;
                var rel = CodeGraphPaths.ToProjectRelative(projectPath, f);
                if (!loaded.TryGetValue(rel, out var hash) || !string.Equals(hash, Sha256(File.ReadAllText(f)), StringComparison.OrdinalIgnoreCase))
                    status.ScriptsPending++;
            }
            return status;
        }

        public async Task<CodeScanState> GetScanStateAsync(string projectPath, string programFolder, CancellationToken ct = default)
        {
            var g = GraphsOf(projectPath);
            var iri = CodeGraphIris.Iri(CodeGraphIris.Scan(g.Hash, programFolder));
            var row = (await RowsAsync(
                $"SELECT ?folder ?root ?commit ?mode ?at ?cand ?rep ?bridges ?stamps ?scm ?scmRev ?scmFolderRev ?scmBranch ?scmChanges ?scmNote WHERE {{ GRAPH {g.StateIri} {{ {iri} a code:ScanState ; code:programFolder ?folder ; code:mode ?mode ; code:scannedAt ?at ; code:candidates ?cand ; code:reparsed ?rep . " +
                $"OPTIONAL {{ {iri} code:repositoryRoot ?root }} OPTIONAL {{ {iri} code:analyzedCommit ?commit }} OPTIONAL {{ {iri} code:bridges ?bridges }} OPTIONAL {{ {iri} code:remoteStamps ?stamps }} " +
                $"OPTIONAL {{ {iri} code:scmKind ?scm ; code:scmLocalChanges ?scmChanges }} OPTIONAL {{ {iri} code:scmRevision ?scmRev }} OPTIONAL {{ {iri} code:scmFolderRevision ?scmFolderRev }} OPTIONAL {{ {iri} code:scmBranch ?scmBranch }} OPTIONAL {{ {iri} code:scmNote ?scmNote }} }} }}", ct)).FirstOrDefault();
            if (row == null) return null;
            return new CodeScanState
            {
                ProgramFolder = SparqlResults.Str(row, "folder"), RepositoryRoot = SparqlResults.Str(row, "root"), AnalyzedCommit = SparqlResults.Str(row, "commit"),
                Mode = SparqlResults.Str(row, "mode"), ScannedAt = SparqlResults.Str(row, "at"),
                Candidates = SparqlResults.Count(row, "cand"), Reparsed = SparqlResults.Count(row, "rep"), Bridges = SparqlResults.Str(row, "bridges"),
                RemoteStamps = SparqlResults.Str(row, "stamps"),
                // scansioni di prima del 30/10/2026: il gestore non c'è, e non si inventa
                SourceControl = SparqlResults.Str(row, "scm") is { } scm ? new SourceControlInfo
                {
                    Kind = scm, Revision = SparqlResults.Str(row, "scmRev"), FolderRevision = SparqlResults.Str(row, "scmFolderRev"), Branch = SparqlResults.Str(row, "scmBranch"),
                    LocalChanges = SparqlResults.Count(row, "scmChanges"), Note = SparqlResults.Str(row, "scmNote"),
                } : null,
            };
        }

        public async Task UpsertScanStateAsync(string projectPath, CodeScanState state, CancellationToken ct = default)
        {
            var g = GraphsOf(projectPath);
            await UpdateAsync(CodeTripleWriter.ScanStateUpsert(g.State, CodeGraphIris.Scan(g.Hash, state.ProgramFolder), state), ct);
        }

        public async Task<List<CodeDescriptionRun>> GetDescriptionRunsAsync(string projectPath, CancellationToken ct = default)
        {
            var g = GraphsOf(projectPath);
            var rows = await RowsAsync(
                $"SELECT ?folder ?status ?engine ?force ?review ?qd ?started ?updated ?idx ?tot ?done ?cur ?err WHERE {{ GRAPH {g.StateIri} {{ ?r a {CodeOntology.ClassDescriptionRun} ; " +
                "code:programFolder ?folder ; code:status ?status ; code:engine ?engine ; code:force ?force ; code:startedAt ?started ; code:updatedAt ?updated ; " +
                "code:fileIndex ?idx ; code:fileTotal ?tot ; code:filesDescribed ?done . OPTIONAL { ?r code:currentFile ?cur } OPTIONAL { ?r code:error ?err } OPTIONAL { ?r code:review ?review } OPTIONAL { ?r code:questionsDone ?qd } } } ORDER BY ?folder", ct);
            return rows.Select(r => new CodeDescriptionRun
            {
                ProgramFolder = SparqlResults.Str(r, "folder"), Status = SparqlResults.Str(r, "status"), Engine = SparqlResults.Str(r, "engine"),
                Force = SparqlResults.Bool(r, "force"), Review = SparqlResults.Bool(r, "review"), StartedAt = SparqlResults.Str(r, "started"), UpdatedAt = SparqlResults.Str(r, "updated"),
                FileIndex = SparqlResults.Count(r, "idx"), FileTotal = SparqlResults.Count(r, "tot"), FilesDescribed = SparqlResults.Count(r, "done"), QuestionsDone = SparqlResults.Count(r, "qd"),
                CurrentFile = SparqlResults.Str(r, "cur"), Error = SparqlResults.Str(r, "err"),
            }).ToList();
        }

        public async Task UpsertDescriptionRunAsync(string projectPath, CodeDescriptionRun run, CancellationToken ct = default)
        {
            var g = GraphsOf(projectPath);
            await UpdateAsync(CodeTripleWriter.DescriptionRunUpsert(g.State, CodeGraphIris.DescriptionRun(g.Hash, run.ProgramFolder), run), ct);
        }

        public async Task RemoveDescriptionRunAsync(string projectPath, string programFolder, CancellationToken ct = default)
        {
            var g = GraphsOf(projectPath);
            await UpdateAsync(CodeTripleWriter.DescriptionRunRemove(g.State, CodeGraphIris.DescriptionRun(g.Hash, programFolder)), ct);
        }

        public async Task<int> RetireOldScriptsAsync(string projectPath, CancellationToken ct = default)
        {
            var g = GraphsOf(projectPath);
            var gate = GateFor(projectPath);
            await EnterJobAsync(gate, ct);
            try { return await RetireOldScriptsCoreAsync(projectPath, g, ct); }
            finally { LeaveJob(gate); }
        }

        /// <summary>
        /// 14/12/2026: l'analisi di UNA cartella apriva l'intestazione di tutti gli script del progetto (20.670 da un cliente,
        /// per una cartella di poche decine di file), sotto la scritta «Ricerca dei file cambiati». Ora guarda i suoi. Gli
        /// script vecchi delle altre cartelle li toglie la loro analisi, o il caricamento del progetto.
        /// </summary>
        public async Task<int> RetireOldScriptsAsync(string projectPath, string folder, CancellationToken ct = default)
        {
            if (string.IsNullOrWhiteSpace(folder)) return await RetireOldScriptsAsync(projectPath, ct);
            var g = GraphsOf(projectPath);
            var gate = GateFor(projectPath);
            await EnterJobAsync(gate, ct);
            try { return await RetireOldScriptsCoreAsync(projectPath, g, ct, Path.Combine(CodeGraphPaths.GetScriptsRoot(projectPath), folder.Replace('/', Path.DirectorySeparatorChar))); }
            finally { LeaveJob(gate); }
        }

        /// <summary>
        /// Schema 3 (14/10/2026): il programma era nell'id di ogni simbolo (dal 27/10 è il file, <see cref="CodeFileScope"/>). Gli script di
        /// prima hanno gli id vecchi e non si convertono: gli AST si rifanno dal sorgente, le descrizioni si rifanno con
        /// l'LLM (deciso dall'utente: niente migrazione). Lo stato dello scanner va via con loro, sennò il commit ricordato
        /// direbbe «niente di cambiato».
        /// </summary>
        private async Task<int> RetireOldScriptsCoreAsync(string projectPath, ProjectGraphs g, CancellationToken ct, string onlyUnder = null)
        {
            var root = onlyUnder ?? CodeGraphPaths.GetScriptsRoot(projectPath);
            if (!Directory.Exists(root)) return 0;
            var retired = 0;
            foreach (var f in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories).ToList())
            {
                // Solo più VECCHI: uno schema più nuovo l'ha scritto un MdExplorer aggiornato (arriva con Git) e il lettore
                // lo dice («Aggiorna MdExplorer»); un'intestazione che non si legge la segnala il caricamento.
                var old = CodeGraphPaths.IsLegacyScript(f)
                    || (CodeGraphPaths.IsLoadableScript(f) && CodeScriptTurtle.ReadHeaderLine(f) is { } h && h.Schema < CodeScriptParser.CurrentSchema);
                if (!old) continue;
                File.Delete(f);
                retired++;
            }
            if (retired == 0) return 0;
            await UpdateAsync(CodeTripleWriter.ScanStatesRemoveAll(g.State), ct);
            _logger.LogInformation("[CodeGraph] '{Project}': {Count} script di uno schema ritirato cancellati (schema attuale {Schema}); stato dello scanner azzerato, la prossima analisi è completa",
                projectPath, retired, CodeScriptParser.CurrentSchema);
            return retired;
        }
    }
}
