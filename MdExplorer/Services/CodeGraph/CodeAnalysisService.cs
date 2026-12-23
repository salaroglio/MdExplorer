using System;
using MdExplorer.Features.Services;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MdExplorer.Features.Services.CodeGraph;
using MdExplorer.Features.Utilities;
using MdExplorer.Service.Models;
using MdExplorer.Hubs;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging;
using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;

namespace MdExplorer.Services.CodeGraph
{
    /// <summary>L'esito dell'analisi di una cartella <c>program</c>.</summary>
    public sealed class CodeFolderAnalysisOutcome
    {
        public string Folder { get; set; }
        public string Mode { get; set; }
        public string Reason { get; set; }
        public List<string> Languages { get; set; } = new();
        public int FilesInPerimeter { get; set; }
        public int Candidates { get; set; }
        public int Reparsed { get; set; }
        /// <summary>
        /// Script di file NON cambiati riscritti perché è cambiato il file che dichiara una loro destinazione (G4: l'id viene
        /// dal file): una classe spostata, un nome che compare o sparisce in un altro file.
        /// </summary>
        public int Relinked { get; set; }
        /// <summary>F1a: script di altri contesti riscritti perché un loro riferimento per nome ora si risolve (o non più).</summary>
        public int CrossLinked { get; set; }
        /// <summary>Nomi dichiarati in più file (partial, duplicati): restano un nodo solo per nome, e l'esito lo dice.</summary>
        public int SharedNames { get; set; }
        /// <summary>Destinazioni né dichiarate in un file né esterne: archi verso nodi che non esistono, contati.</summary>
        public int UnresolvedTargets { get; set; }
        /// <summary>Script di descrizioni riscritti con gli id per file (migrazione esatta del 27/10/2026).</summary>
        public int DocsMigrated { get; set; }
        /// <summary>Descrizioni rimaste negli script doc di file spariti: il simbolo non si è ritrovato (rinominato, cancellato).</summary>
        public int OrphanDescriptions { get; set; }
        public int ScriptsRemoved { get; set; }
        /// <summary>Script di uno schema ritirato cancellati prima di questa analisi (descrizioni comprese: si rifanno).</summary>
        public int ScriptsRetired { get; set; }
        /// <summary>I programmi da cui questo dipende secondo il build, collegati in questa analisi (punto 3b del 14/10).</summary>
        public List<CodeBridge> Bridges { get; set; } = new();
        /// <summary>
        /// Script di file NON cambiati scritti da un altro estrattore o da un'altra sua versione, lasciati com'erano perché
        /// l'analisi non li includeva (all'apertura del progetto): la pagina del grafo lo dice e chiede di aggiornarli.
        /// </summary>
        public int OutdatedScripts { get; set; }
        /// <summary>File del perimetro di un linguaggio scelto che oggi non ha un estrattore: contati e dichiarati, non saltati.</summary>
        public Dictionary<string, int> FilesWithoutExtractor { get; set; } = new();
        public CodeWarnings Warnings { get; set; } = new();
        public CodeScriptLoadOutcome Load { get; set; }
        public string Error { get; set; }
    }

    /// <summary>Uno script AST scritto da un estrattore diverso da quello di oggi (nome o versione).</summary>
    public sealed class CodeOutdatedScript
    {
        public string Folder { get; set; }
        public string Source { get; set; }
        public string Language { get; set; }
        public string Extractor { get; set; }
        public string Version { get; set; }
        public string CurrentExtractor { get; set; }
        public string CurrentVersion { get; set; }
    }

    public sealed class CodeFolderLanguages
    {
        public string Folder { get; set; }
        public bool IsProgramFolder { get; set; }
        public List<string> Selected { get; set; } = new();
        public IReadOnlyList<DetectedLanguage> Detected { get; set; } = Array.Empty<DetectedLanguage>();
        public string ScanMode { get; set; }
        /// <summary><c>all</c> o <c>onDemand</c> (<see cref="CodeDescriptionModes"/>).</summary>
        public string Describe { get; set; }
        /// <summary>Quante descrizioni insieme (preferenza dell'utente): la finestra ci stima il tempo di «descrivi tutto».</summary>
        public int DescriptionParallel { get; set; }
        /// <summary>Le definizioni di linguaggio del progetto (<c>.mde-languages/</c>) che non si possono usare, col motivo.</summary>
        public IReadOnlyList<LanguageDefinitionProblem> DefinitionProblems { get; set; } = Array.Empty<LanguageDefinitionProblem>();
        /// <summary>Che cosa ha fatto MdExplorer leggendo i linguaggi del progetto (un file piatto spostato nel suo pacchetto).</summary>
        public IReadOnlyList<string> LanguageNotices { get; set; } = Array.Empty<string>();
    }

    /// <summary>Una cartella program con la sua cartella su questo disco (D43 F3).</summary>
    public sealed class CodeProgramScope
    {
        public string Folder { get; init; }
        public IReadOnlyList<string> Languages { get; init; }
        /// <summary>Null se remota o non utilizzabile (<see cref="Unusable"/> dice perché).</summary>
        public string AbsolutePath { get; init; }
        public Func<string, string> ToLogical { get; init; }
        public string Unusable { get; init; }
    }

    public interface ICodeAnalysisService
    {
        /// <summary>I linguaggi rilevati nella cartella (per estensione, dopo gli ignore) e quelli scelti in <c>.development.yml</c>.</summary>
        Task<CodeFolderLanguages> GetLanguagesAsync(string projectPath, string folderRelative, CancellationToken ct = default);
        /// <summary>
        /// Le cartelle program del progetto (anche contesti e radici) con la cartella su questo disco: null se remota o non
        /// utilizzabile, col motivo. Per le domande che guardano i file (D43 F3: che cosa non è stato analizzato).
        /// </summary>
        Task<List<CodeProgramScope>> ProgramScopesAsync(string projectPath, CancellationToken ct = default);
        /// <summary>
        /// «Ricarica il grafo dai file»: carica in Fuseki gli script già scritti in <c>.mde-code</c> di tutto il progetto, senza
        /// leggere i sorgenti, senza estrattori e senza LLM (02/12/2026, dal cliente: database del grafo svuotato, gli script
        /// c'erano tutti). L'avanzamento va al pannello dei lavori in sfondo come quello di un'analisi.
        /// </summary>
        Task<CodeScriptLoadOutcome> LoadScriptsAsync(string projectPath, CancellationToken ct = default);
        /// <summary>«Annulla» sulla ricarica del database del grafo dai file: falso se per quel progetto non ce n'è una in corso.</summary>
        bool CancelLoadScripts(string projectPath);
        /// <summary>
        /// «Ricarica questa cartella da capo»: toglie dal grafo una cartella <c>program</c> e la ricarica dagli script già
        /// scritti, senza leggere i sorgenti; poi compatta sempre, e dice quanto occupa il database prima, dopo la ricarica e
        /// dopo la compattazione (02/12/2026). <see cref="ArgumentException"/> se la cartella non è <c>program</c>.
        /// </summary>
        Task<CodeFolderReloadOutcome> ReloadFolderFromFilesAsync(string projectPath, string folderRelative, CancellationToken ct = default);
        /// <summary>
        /// «Compatta adesso»: la sola compattazione del database del grafo, che è di tutti i progetti; dice i MB prima e dopo.
        /// <paramref name="projectPath"/> serve solo a mostrare l'avanzamento fra i lavori in sfondo di quel progetto.
        /// </summary>
        Task<CodeDatabaseCompactOutcome> CompactDatabaseAsync(string projectPath, CancellationToken ct = default);
        /// <summary>
        /// «Elimina» su un progetto non più noto di «Salute del database»: toglie dal database i grafi del progetto con
        /// questo hash e poi compatta, perché lo spazio su disco torna solo con la compattazione; dice i MB prima e dopo.
        /// <paramref name="projectPath"/> è il progetto aperto: serve solo a mostrare l'avanzamento fra i suoi lavori in sfondo.
        /// </summary>
        Task<CodeDatabaseCompactOutcome> RemoveProjectFromDatabaseAsync(string projectPath, string projectHash, CancellationToken ct = default);
        /// <summary>Da quale stato dei sorgenti viene il grafo della cartella (all'ultima scansione) e com'è adesso: la riga «Sorgenti» della finestra.</summary>
        Task<CodeSourceControlView> SourceControlAsync(string projectPath, string folderRelative, CancellationToken ct = default);
        /// <summary>Salva la scelta in <c>.development.yml</c> (voce della cartella, <c>codeGraph.languages</c>). Lista vuota = toglie la voce.</summary>
        /// <param name="descriptionMode"><c>all</c>, <c>onDemand</c> o null = lascia quello che c'è.</param>
        void SaveLanguages(string projectPath, string folderRelative, IReadOnlyList<string> languages, string descriptionMode = null);
        /// <summary>Il modo di descrizione della cartella program (o radice <c>@alias</c>): <c>all</c> o <c>onDemand</c>.</summary>
        string DescriptionModeOf(string projectPath, string folderRelative);
        /// <summary>
        /// Scanner → estrattori → script → caricatore, per una cartella. <paramref name="includeExtractorChanges"/>: rifare
        /// anche gli script dei file non cambiati scritti da un altro estrattore o versione (sì quando l'analisi la chiede
        /// l'utente; no all'apertura del progetto, dove si contano e la pagina del grafo avvisa).
        /// </summary>
        Task<CodeFolderAnalysisOutcome> AnalyzeFolderAsync(string projectPath, string folderRelative, bool includeExtractorChanges, CancellationToken ct = default);
        /// <summary>Scrive (o toglie) un seme nel <c>.development.yml</c> con le sue potature (F3b).</summary>
        void SaveSeed(string projectPath, string seed, IEnumerable<string> pruned, bool remove = false, IEnumerable<string> included = null);
        /// <summary>Analizza un seme: chiusura ricalcolata, differenza da confermare, struttura dei soli suoi file (F3b).</summary>
        Task<CodeSeedAnalysisOutcome> AnalyzeSeedAsync(string projectPath, string seed, bool confirm, CancellationToken ct = default);
        /// <summary>Toglie un seme e i file della sua chiusura che nessun altro vuole (F3b).</summary>
        Task<CodeSeedAnalysisOutcome> RemoveSeedAsync(string projectPath, string seed, CancellationToken ct = default);
        /// <summary>Tutte le cartelle <c>program</c> con dei linguaggi scelti.</summary>
        Task<List<CodeFolderAnalysisOutcome>> AnalyzeProjectAsync(string projectPath, bool includeExtractorChanges, CancellationToken ct = default);
        /// <summary>
        /// Dopo un turno di MarkAgent (radici esterne F4, R8): le cartelle <c>program</c> e le radici collegate si
        /// rianalizzano come all'apertura (git dice che cosa è cambiato, l'hash conferma), ma si caricano SOLO gli script
        /// riscritti o tolti e senza rifare il report: il turno dopo, il grafo dice già com'è il codice adesso.
        /// </summary>
        Task<List<CodeFolderAnalysisOutcome>> RefreshAfterTurnAsync(string projectPath, CancellationToken ct = default);
        /// <summary>Gli script AST delle cartelle <c>program</c> (sotto <paramref name="folderPrefix"/>) scritti da un estrattore diverso da quello di oggi.</summary>
        /// <param name="programs">Le cartelle program già lette da chi chiama (code_inventory): niente di nuovo da chiedere a git.</param>
        Task<List<CodeOutdatedScript>> ListOutdatedScriptsAsync(string projectPath, string folderPrefix, CancellationToken ct = default, IReadOnlyList<CodeProgramFolder> programs = null);
        /// <summary>
        /// Le cartelle <c>program</c> con dei linguaggi scelti, interne e radici esterne, con lo stato di collegamento:
        /// le stesse che <see cref="AnalyzeProjectAsync"/> analizza (<c>code_inventory</c>, punto 4b del 14/10).
        /// </summary>
        Task<List<CodeProgramFolder>> ListProgramsAsync(string projectPath, CancellationToken ct = default);
        /// <summary>I ponti fra programmi letti dai file di build (punto 3b del 14/10), con gli avvisi di ciò che non si legge.</summary>
        /// <param name="programs">Le cartelle program già lette da chi chiama (code_inventory): niente di nuovo da chiedere a git.</param>
        Task<(List<CodeBridge> Bridges, List<string> Warnings)> BridgesAsync(string projectPath, CancellationToken ct = default, IReadOnlyList<CodeProgramFolder> programs = null);
        /// <summary>Le scansioni in corso nel progetto (pannello dei lavori in sfondo, punto 2d del 14/10).</summary>
        IReadOnlyList<CodeScanInProgress> Scanning(string projectPath);
        /// <summary>
        /// L'ultimo esito delle cartelle analizzate da poco (<see cref="CodeAnalysisService.FinishedKept"/>): l'evento di fine
        /// lo riceve solo chi è collegato in quel momento, chi si ricollega dopo lo legge da qui.
        /// </summary>
        IReadOnlyList<CodeScanFinished> Finished(string projectPath);
        /// <summary>
        /// I file di un linguaggio in ogni cartella <c>program</c> del progetto (e radice collegata), secondo il catalogo dato:
        /// la prova a secco di un linguaggio non ancora scritto (D42 passo 2). Niente scritto, niente analizzato.
        /// </summary>
        Task<List<CodeLanguageFiles>> FilesOfLanguageAsync(string projectPath, CodeLanguageCatalog catalog, string languageId, CancellationToken ct = default);
    }

    /// <summary>L'esito di «Compatta adesso»: i MB del database del grafo prima e dopo.</summary>
    public sealed class CodeDatabaseCompactOutcome
    {
        public long DatabaseMbBefore { get; set; }
        public long DatabaseMbAfter { get; set; }
    }

    /// <summary>L'esito di «Ricarica questa cartella da capo»: il caricamento e il database su disco nei tre momenti.</summary>
    public sealed class CodeFolderReloadOutcome
    {
        public string Folder { get; set; }
        public int Loaded { get; set; }
        public int Failed { get; set; }
        public string FirstError { get; set; }
        /// <summary>MB del database del grafo (dataset del codice, tutti i progetti) prima di toccarlo.</summary>
        public long DatabaseMbBefore { get; set; }
        /// <summary>Dopo aver tolto e ricaricato la cartella: TDB2 non riusa lo spazio cancellato, qui è cresciuto.</summary>
        public long DatabaseMbAfterReload { get; set; }
        /// <summary>Dopo la compattazione: quello che resta davvero.</summary>
        public long DatabaseMbAfterCompact { get; set; }
        /// <summary>La compattazione è partita: il database era cresciuto oltre la soglia. Se no, i MB «dopo» sono quelli della ricarica.</summary>
        public bool Compacted { get; set; }
    }

    /// <summary>Com'è finita la scansione di una cartella: gli stessi dati dell'evento <c>codeScanStatus</c>.</summary>
    public sealed class CodeScanFinished
    {
        public string ProjectPath { get; set; }
        public string Folder { get; set; }
        /// <summary><c>done</c> o <c>failed</c>.</summary>
        public string Phase { get; set; }
        public int? Files { get; set; }
        public int? Reparsed { get; set; }
        public int? Outdated { get; set; }
        public string Error { get; set; }
        public string FinishedAt { get; set; }
    }

    public sealed class CodeScanInProgress
    {
        public string ProjectPath { get; set; }
        public string Folder { get; set; }
        /// <summary>Non è un'analisi: è la ricarica del grafo dagli script già scritti, per tutto il progetto.</summary>
        public bool Reload { get; set; }
        /// <summary>Né analisi né ricarica: la sola compattazione del database, chiesta con «Compatta adesso».</summary>
        public bool Compact { get; set; }
        public string StartedAt { get; set; }
        /// <summary>
        /// A che punto è (13/11/2026, utente: «una misura di quanto devo aspettare»): <c>queued</c> (aspetta che finisca
        /// un'altra analisi), <c>scanning</c> (che cosa è cambiato), <c>reading</c> e <c>extracting</c> (per linguaggio: file
        /// letti, script fatti), <c>writing</c> (script su disco), su Fuseki <c>removing</c> (triple vecchie tolte), <c>loading</c>
        /// (script caricati), <c>relinking</c> (SQL del codice → oggetti del database), <c>externals</c> e <c>compacting</c>, poi <c>pageScripts</c> (pulsante →
        /// funzione JS), <c>xmlCatalogs</c> (lettura → query), <c>rules</c> (regole di MarkAgent), <c>registrations</c>, <c>report</c> (regole e
        /// collegamenti fra linguaggi). <see cref="Total"/> 0 = la fase non si conta.
        /// </summary>
        public string Phase { get; set; }
        public string Language { get; set; }
        public int Done { get; set; }
        public int Total { get; set; }
        public string PhaseStartedAt { get; set; }
        /// <summary>La frase del passo scritta dal pacchetto (<c>messages.yml</c>), nella lingua dell'interfaccia; null = il testo di MdExplorer.</summary>
        public string Label { get; set; }
        internal long LastSentTicks;
    }

    /// <summary>L'esito dell'analisi di un seme (F3b): la differenza da confermare, o l'analisi fatta.</summary>
    public sealed class CodeSeedAnalysisOutcome
    {
        public string Seed { get; set; }
        /// <summary>La chiusura è cambiata rispetto a quella confermata: niente scritto, l'utente conferma (S14).</summary>
        public bool NeedsConfirmation { get; set; }
        public List<string> Added { get; } = new();
        public List<string> Removed { get; } = new();
        public bool BudgetReached { get; set; }
        public CodeFolderAnalysisOutcome Outcome { get; set; }
    }

    public sealed class CodeProgramFolder
    {
        /// <summary>Il percorso logico: <c>program/x</c>, <c>@alias</c> o un contesto <c>@alias/cartella</c>. È anche il prefisso dei percorsi dei suoi file.</summary>
        public string Folder { get; set; }
        public List<string> Languages { get; set; } = new();
        public bool Linked { get; set; } = true;
        /// <summary>Perché una radice esterna non è collegata su questa macchina.</summary>
        public string Reason { get; set; }
    }

    /// <summary>
    /// Il passo «codice → script» della generazione della conoscenza (D9, D14, D16). Per una cartella <c>program</c>:
    /// legge i linguaggi scelti, chiede allo scanner che cosa è cambiato, conferma con l'hash nell'intestazione dello
    /// script esistente, fa emettere solo quei file, toglie gli script dei sorgenti spariti e infine fa caricare gli
    /// script nel DB. I file di un linguaggio scelto che non ha estrattore sono contati e dichiarati nell'esito.
    /// </summary>
    public sealed class CodeAnalysisService : ICodeAnalysisService
    {
        private readonly ICodeChangeScanner _scanner;
        private readonly ISourceControlProbe _sourceControl;
        private readonly ICodeExtractorRegistry _extractors;
        private readonly ICodeGraphStore _store;
        private readonly ICodeGraphGitAligner _aligner;
        private readonly CodeGraphReportWriter _report;
        private readonly ILogger<CodeAnalysisService> _logger;
        private readonly ICodeRootService _roots;
        private readonly RemoteCodeScanner _remote;
        private readonly SemaphoreSlim _gate = new(1, 1);
        private readonly IHubContext<MonitorMDHub> _hub;
        private readonly IServiceProvider _services;
        private readonly System.Collections.Concurrent.ConcurrentDictionary<string, CodeScanInProgress> _scanning = new();
        /// <summary>Le ricariche dai file in corso, per progetto: le ferma «Annulla».</summary>
        private readonly System.Collections.Concurrent.ConcurrentDictionary<string, CancellationTokenSource> _loadingScripts = new(StringComparer.Ordinal);

        public CodeAnalysisService(ICodeChangeScanner scanner, ICodeExtractorRegistry extractors, ICodeGraphStore store,
            CodeGraphReportWriter report, ICodeRootService roots, RemoteCodeScanner remote, IHubContext<MonitorMDHub> hub, IServiceProvider services, ILogger<CodeAnalysisService> logger, ISourceControlProbe sourceControl, ICodeGraphGitAligner aligner)
        {
            _aligner = aligner; _scanner = scanner; _sourceControl = sourceControl; _extractors = extractors; _store = store; _report = report; _roots = roots; _remote = remote; _hub = hub; _services = services; _logger = logger;
        }

        /// <summary>
        /// «Descrivi tutto» (punto 2b del 14/10): dopo una scansione di una cartella in modo <c>all</c> la descrizione parte
        /// da sola se la cartella non è ancora descritta tutta o se la scansione ha riletto dei file. MAI se c'è una
        /// descrizione interrotta, fermata o fallita: quella la decide l'utente dal pannello. Un motore che manca diventa
        /// una traccia «fallita» col motivo, visibile nel pannello, non un log e basta.
        /// </summary>
        private async Task MaybeDescribeAsync(string projectPath, string folder, CodeFolderAnalysisOutcome outcome)
        {
            if (DescriptionModeOf(projectPath, folder) != CodeDescriptionModes.All) return;
            // risolto qui e non nel costruttore: il servizio delle descrizioni è registrato dopo, e un ciclo di dipendenze
            // fra i due singleton non deve nascere per una chiamata sola
            var jobs = (ICodeDocJobService)_services.GetService(typeof(ICodeDocJobService));
            if (jobs.Running(projectPath).Any(p => p.Folder == folder)) return;
            var last = (await _store.GetDescriptionRunsAsync(projectPath)).FirstOrDefault(r => r.ProgramFolder == folder);
            if (last != null && last.Status != CodeDescriptionRun.Done) return;
            if (last != null && outcome.Reparsed == 0) return;
            try
            {
                _ = jobs.RunDescribeAsync("auto:" + projectPath + "|" + folder, projectPath, folder, force: false);
                _logger.LogInformation("[CodeGraph] '{Folder}': descrizione partita da sola (modo all, {Reparsed} file riletti)", folder, outcome.Reparsed);
            }
            catch (InvalidOperationException ex)
            {
                _logger.LogWarning("[CodeGraph] '{Folder}': la descrizione automatica non parte — {Why}", folder, ex.Message);
                await _store.UpsertDescriptionRunAsync(projectPath, new CodeDescriptionRun
                {
                    ProgramFolder = folder, Status = CodeDescriptionRun.Failed, Engine = string.Empty, StartedAt = DateTime.UtcNow.ToString("o"),
                    UpdatedAt = DateTime.UtcNow.ToString("o"), Error = ex.Message,
                });
            }
        }

        public IReadOnlyList<CodeScanInProgress> Scanning(string projectPath)
            => _scanning.Values.Where(s => string.Equals(s.ProjectPath, projectPath, StringComparison.OrdinalIgnoreCase)).ToList();

        internal static readonly TimeSpan FinishedKept = TimeSpan.FromHours(1);
        private readonly System.Collections.Concurrent.ConcurrentDictionary<string, CodeScanFinished> _finished = new();

        public IReadOnlyList<CodeScanFinished> Finished(string projectPath)
        {
            var limit = (DateTime.UtcNow - FinishedKept).ToString("o");
            return _finished.Values.Where(f => string.Equals(f.ProjectPath, projectPath, StringComparison.OrdinalIgnoreCase) && string.CompareOrdinal(f.FinishedAt, limit) > 0).ToList();
        }

        private static long WorkingSetMb() => Environment.WorkingSet / (1024 * 1024);

        /// <summary>A tutte le finestre (<c>codeScanStatus</c>): il pannello dei lavori in sfondo filtra per progetto.</summary>
        private async Task AnnounceScanAsync(string projectPath, string folder, string phase, CodeFolderAnalysisOutcome outcome = null, CodeScanInProgress progress = null)
        {
            string finishedAt = null;
            if (phase is "done" or "failed")
            {
                finishedAt = DateTime.UtcNow.ToString("o");
                _finished[projectPath + "|" + folder] = new CodeScanFinished
                {
                    ProjectPath = projectPath, Folder = folder, Phase = phase, FinishedAt = finishedAt,
                    Files = outcome?.FilesInPerimeter, Reparsed = outcome?.Reparsed, Outdated = outcome?.OutdatedScripts, Error = outcome?.Error,
                };
            }
            try
            {
                await _hub.Clients.All.SendAsync("codeScanStatus", new
                {
                    projectPath, folder, phase, finishedAt,
                    files = outcome?.FilesInPerimeter, reparsed = outcome?.Reparsed, error = outcome?.Error,
                    // gli script di una versione precedente dell'estrattore lasciati come sono (16/11/2026, utente: la finestra
                    // di avanzamento finiva «fatto» e il grafo restava quello vecchio): il pannello lo dice e offre «Aggiorna»
                    outdated = outcome?.OutdatedScripts,
                    progress,
                });
            }
            catch (Exception ex) { _logger.LogWarning(ex, "[CodeGraph] SignalR codeScanStatus non inviato"); }
        }

        /// <summary>
        /// La frase del passo di collegamento scritta dai pacchetti (<c>messages.yml</c>): se tutti quelli del passo la scrivono,
        /// le loro frasi; se anche uno solo non la scrive, null, e il pannello usa il testo di MdExplorer col nome dei pacchetti
        /// (una riga che mescola frasi di pacchetti e testo di MdExplorer non direbbe di chi è cosa).
        /// </summary>
        private static string PackageLinksLabel(IReadOnlyList<CodeLanguage> languages)
        {
            var texts = languages.Select(l => l.Package?.Messages?.Links).ToList();
            return texts.Any(t => t == null) ? null : string.Join(" · ", texts.Distinct(StringComparer.Ordinal));
        }

        /// <summary>
        /// Una fase o un file in più: lo stato che rilegge il pannello (<see cref="Scanning"/>) e, a tutte le finestre, al più
        /// un messaggio al secondo; il cambio di fase e l'ultimo file della fase partono subito.
        /// </summary>
        private void Step(CodeScanInProgress p, string phase, string language = null, int done = 0, int total = 0, string label = null)
        {
            if (p == null) return;
            // la compattazione si misura in MB, non in file: l'unità sta nella dicitura, che il pannello mostra prima dei numeri
            if (label == null && phase == CodeGraphStore.StepCompact && total > 0)
                label = UiText.Say("Database del grafo: compattazione, MB scritti nella copia nuova (al più quelli di partenza)", "Graph database: compacting, MB written to the new copy (at most the starting ones)");
            else if (label == null && phase == CodeGraphStore.StepCompactCleanup)
                label = UiText.Say("Database del grafo: riavvio di Fuseki per togliere la copia vecchia", "Graph database: restarting Fuseki to remove the old copy");
            var changed = p.Phase != phase || p.Language != language || p.Label != label;
            // ogni fase con la memoria del servizio: se si ferma o cresce troppo, il log dice dove (23/12/2026)
            if (changed) _logger.LogInformation("[CodeGraph] '{Folder}': {Phase} {Language}, memoria {Mb} MB", p.Folder, phase, language, WorkingSetMb());
            if (changed) { p.Phase = phase; p.Language = language; p.Label = label; p.PhaseStartedAt = DateTime.UtcNow.ToString("o"); }
            p.Done = done; p.Total = total;
            var now = DateTime.UtcNow.Ticks;
            if (!changed && done != total && now - Interlocked.Read(ref p.LastSentTicks) < TimeSpan.TicksPerSecond) return;
            Interlocked.Exchange(ref p.LastSentTicks, now);
            var snapshot = new CodeScanInProgress
            {
                ProjectPath = p.ProjectPath, Folder = p.Folder, Reload = p.Reload, Compact = p.Compact, StartedAt = p.StartedAt, Phase = p.Phase, Language = p.Language,
                Done = p.Done, Total = p.Total, PhaseStartedAt = p.PhaseStartedAt, Label = p.Label,
            };
            _ = p.Compact ? AnnounceCompactAsync(p.ProjectPath, "progress", progress: snapshot) : p.Reload ? AnnounceReloadAsync(p.ProjectPath, "progress", progress: snapshot, folder: p.Folder) : AnnounceScanAsync(p.ProjectPath, p.Folder, "progress", progress: snapshot);
        }

        /// <summary>La chiave della ricarica fra i lavori in corso: una per progetto, non è una cartella.</summary>
        private const string ReloadKey = "|reload";

        /// <summary>Come <see cref="AnnounceScanAsync"/>, per la ricarica dagli script: <c>reload</c> la distingue da un'analisi.</summary>
        private async Task AnnounceReloadAsync(string projectPath, string phase, CodeScriptLoadOutcome load = null, string error = null, CodeScanInProgress progress = null, string folder = "")
        {
            try
            {
                await _hub.Clients.All.SendAsync("codeScanStatus", new
                {
                    projectPath, folder, reload = true, phase,
                    loaded = load?.Loaded, removed = load?.Removed, failedScripts = load?.Failed, error,
                    progress,
                });
            }
            catch (Exception ex) { _logger.LogWarning(ex, "[CodeGraph] SignalR codeScanStatus non inviato"); }
        }

        /// <summary>Come <see cref="AnnounceReloadAsync"/>, per la sola compattazione: <c>compact</c> la distingue, con i MB prima e dopo.</summary>
        private async Task AnnounceCompactAsync(string projectPath, string phase, CodeDatabaseCompactOutcome outcome = null, string error = null, CodeScanInProgress progress = null)
        {
            try
            {
                await _hub.Clients.All.SendAsync("codeScanStatus", new
                {
                    projectPath, folder = string.Empty, compact = true, phase,
                    beforeMb = outcome?.DatabaseMbBefore, afterMb = outcome?.DatabaseMbAfter, error,
                    progress,
                });
            }
            catch (Exception ex) { _logger.LogWarning(ex, "[CodeGraph] SignalR codeScanStatus non inviato"); }
        }

        public async Task<CodeDatabaseCompactOutcome> CompactDatabaseAsync(string projectPath, CancellationToken ct = default)
        {
            var now = DateTime.UtcNow.ToString("o");
            var progress = new CodeScanInProgress { ProjectPath = projectPath, Folder = string.Empty, Compact = true, StartedAt = now, Phase = "queued", PhaseStartedAt = now };
            var key = projectPath + "|compact";
            _scanning[key] = progress;
            await AnnounceCompactAsync(projectPath, "started", progress: progress);
            var outcome = new CodeDatabaseCompactOutcome();
            string error = null;
            var entered = false;
            try
            {
                // una alla volta con analisi e ricariche: scrivono nello stesso database
                await _gate.WaitAsync(ct);
                entered = true;
                outcome.DatabaseMbBefore = CodeDatabaseMb();
                Step(progress, CodeGraphStore.StepCompact);
                await _store.CompactAsync(ct, (step, done, total) => Step(progress, step, null, done, total));
                outcome.DatabaseMbAfter = CodeDatabaseMb();
                _logger.LogInformation("[CodeGraph] «Compatta adesso»: database {Before} → {After} MB", outcome.DatabaseMbBefore, outcome.DatabaseMbAfter);
                return outcome;
            }
            catch (Exception ex)
            {
                error = ex is OperationCanceledException ? UiText.Say("annullata", "cancelled") : ex.Message;
                throw;
            }
            finally
            {
                if (entered) _gate.Release();
                _scanning.TryRemove(key, out _);
                await AnnounceCompactAsync(projectPath, error == null ? "done" : "failed", error == null ? outcome : null, error);
            }
        }

        public async Task<CodeDatabaseCompactOutcome> RemoveProjectFromDatabaseAsync(string projectPath, string projectHash, CancellationToken ct = default)
        {
            var now = DateTime.UtcNow.ToString("o");
            var progress = new CodeScanInProgress { ProjectPath = projectPath, Folder = string.Empty, Compact = true, StartedAt = now, Phase = "queued", PhaseStartedAt = now };
            var key = projectPath + "|compact";
            _scanning[key] = progress;
            await AnnounceCompactAsync(projectPath, "started", progress: progress);
            var outcome = new CodeDatabaseCompactOutcome();
            string error = null;
            var entered = false;
            try
            {
                // una alla volta con analisi, ricariche e compattazioni: scrivono nello stesso database
                await _gate.WaitAsync(ct);
                entered = true;
                outcome.DatabaseMbBefore = CodeDatabaseMb();
                Step(progress, CodeGraphStore.StepRemoveProject);
                await _store.RemoveProjectGraphsAsync(projectHash, ct);
                Step(progress, CodeGraphStore.StepCompact);
                await _store.CompactAsync(ct, (step, done, total) => Step(progress, step, null, done, total));
                outcome.DatabaseMbAfter = CodeDatabaseMb();
                _logger.LogInformation("[CodeGraph] progetto non più noto {Hash} eliminato dal database: {Before} → {After} MB", projectHash, outcome.DatabaseMbBefore, outcome.DatabaseMbAfter);
                return outcome;
            }
            catch (Exception ex)
            {
                error = ex is OperationCanceledException ? UiText.Say("annullata", "cancelled") : ex.Message;
                throw;
            }
            finally
            {
                if (entered) _gate.Release();
                _scanning.TryRemove(key, out _);
                await AnnounceCompactAsync(projectPath, error == null ? "done" : "failed", error == null ? outcome : null, error);
            }
        }

        /// <summary>MB su disco del dataset del codice, generazioni comprese (non avvia Fuseki).</summary>
        private long CodeDatabaseMb()
        {
            var storage = Microsoft.Extensions.DependencyInjection.ServiceProviderServiceExtensions.GetRequiredService<MdExplorer.Features.Services.Fuseki.IFusekiProcessManager>(_services).Storage();
            return storage.Datasets.FirstOrDefault(d => d.Name == CodeOntology.Dataset)?.DatabaseMb ?? 0;
        }

        public async Task<CodeFolderReloadOutcome> ReloadFolderFromFilesAsync(string projectPath, string folderRelative, CancellationToken ct = default)
        {
            folderRelative = NormalizeRelative(folderRelative);
            var scope = await ScopeOfAsync(projectPath, folderRelative, ct);
            if (!scope.IsProgram)
                throw new ArgumentException(UiText.Say($"'{folderRelative}' non è una cartella program: la ricarica da capo vale per le cartelle program.",
                    $"'{folderRelative}' is not a program folder: a full reload applies to program folders."));

            var now = DateTime.UtcNow.ToString("o");
            var progress = new CodeScanInProgress { ProjectPath = projectPath, Folder = folderRelative, Reload = true, StartedAt = now, Phase = "queued", PhaseStartedAt = now };
            var key = projectPath + ReloadKey + "|" + folderRelative;
            _scanning[key] = progress;
            await AnnounceReloadAsync(projectPath, "started", progress: progress, folder: folderRelative);
            var outcome = new CodeFolderReloadOutcome { Folder = folderRelative };
            CodeScriptLoadOutcome load = null;
            string error = null;
            var entered = false;
            try
            {
                await _gate.WaitAsync(ct);
                entered = true;
                outcome.DatabaseMbBefore = CodeDatabaseMb();
                Step(progress, CodeGraphStore.StepRemove);
                // la compattazione la decide questo comando dopo aver misurato, non il caricamento: a soglia sulla crescita
                // del database, come tutte quelle automatiche (14/12/2026)
                load = await _aligner.ReloadFolderAsync(projectPath, folderRelative, ct, (step, done, total) => Step(progress, step, null, done, total), compact: false);
                outcome.Loaded = load.Loaded; outcome.Failed = load.Failed; outcome.FirstError = load.FirstError;
                outcome.DatabaseMbAfterReload = CodeDatabaseMb();
                await CodeSqlRelinkNotice.SendAsync(_hub, projectPath, load);
                outcome.Compacted = await _store.CompactIfGrownAsync(ct, (step, done, total) => Step(progress, step, null, done, total));
                outcome.DatabaseMbAfterCompact = CodeDatabaseMb();
                _logger.LogInformation("[CodeGraph] '{Project}': cartella '{Folder}' ricaricata da capo dagli script: {Loaded} caricati, {Failed} falliti; database {Before} → {Reloaded} → {Compacted} MB",
                    projectPath, folderRelative, load.Loaded, load.Failed, outcome.DatabaseMbBefore, outcome.DatabaseMbAfterReload, outcome.DatabaseMbAfterCompact);
                return outcome;
            }
            catch (Exception ex)
            {
                error = ex is OperationCanceledException ? UiText.Say("annullata", "cancelled") : ex.Message;
                throw;
            }
            finally
            {
                if (entered) _gate.Release();
                _scanning.TryRemove(key, out _);
                await AnnounceReloadAsync(projectPath, error == null ? "done" : "failed", load, error, folder: folderRelative);
            }
        }

        public async Task<CodeScriptLoadOutcome> LoadScriptsAsync(string projectPath, CancellationToken ct = default)
        {
            var now = DateTime.UtcNow.ToString("o");
            var progress = new CodeScanInProgress { ProjectPath = projectPath, Folder = string.Empty, Reload = true, StartedAt = now, Phase = "queued", PhaseStartedAt = now };
            var key = projectPath + ReloadKey;
            _scanning[key] = progress;
            await AnnounceReloadAsync(projectPath, "started", progress: progress);
            CodeScriptLoadOutcome load = null;
            string error = null;
            var entered = false;
            // «Annulla»: quello che è già entrato nel database resta, la ricarica dopo riprende da lì
            using var cancel = CancellationTokenSource.CreateLinkedTokenSource(ct);
            _loadingScripts[projectPath] = cancel;
            ct = cancel.Token;
            try
            {
                // una alla volta con le analisi: scrivono gli stessi script e lo stesso grafo
                await _gate.WaitAsync(ct);
                entered = true;
                Step(progress, CodeGraphStore.StepLoad);
                // il comando confronta TUTTI i file del grafo, e ricorda il punto di git: da lì gli allineamenti che partono da soli chiedono a git
                load = await _aligner.AlignCompleteAsync(projectPath, ct, progress: (step, done, total) => Step(progress, step, null, done, total));
                _logger.LogInformation("[CodeGraph] ricarica dagli script di '{Project}': {Loaded} caricati, {Skipped} invariati, {Removed} tolti, {Failed} falliti{Err}",
                    projectPath, load.Loaded, load.Skipped, load.Removed, load.Failed, load.Failed > 0 ? $" — primo errore: {load.FirstError}" : string.Empty);
                await CodeSqlRelinkNotice.SendAsync(_hub, projectPath, load);
                return load;
            }
            catch (Exception ex)
            {
                error = ex is OperationCanceledException ? UiText.Say("annullata", "cancelled") : ex.Message;
                throw;
            }
            finally
            {
                if (entered) _gate.Release();
                _loadingScripts.TryRemove(new System.Collections.Generic.KeyValuePair<string, CancellationTokenSource>(projectPath, cancel));
                _scanning.TryRemove(key, out _);
                await AnnounceReloadAsync(projectPath, error == null ? "done" : "failed", load, error);
            }
        }

        public bool CancelLoadScripts(string projectPath)
        {
            if (!_loadingScripts.TryGetValue(projectPath ?? string.Empty, out var cancel)) return false;
            try { cancel.Cancel(); } catch (ObjectDisposedException) { return false; }
            _logger.LogInformation("[CodeGraph] ricarica dagli script di '{Project}': annullata a richiesta", projectPath);
            return true;
        }

        /// <summary>
        /// Che cosa si analizza: una cartella interna (<c>program/…</c>) o una radice esterna (<c>@backend</c>, sprint
        /// 2026-10-12-Radici-Di-Codice-Esterne F2). <see cref="ToLogical"/> dà il percorso logico dei file: è la chiave
        /// degli script, uguale su ogni macchina. <see cref="Unusable"/> dice perché una radice non si analizza qui.
        /// Una radice remota (G) ha <see cref="Remote"/> e la sottocartella <see cref="RemoteSub"/> al posto di
        /// <see cref="FolderAbs"/>: i file stanno sul server, e i testi arrivano già decodificati (niente <see cref="Encodings"/>).
        /// </summary>
        private sealed record Scope(string Key, string FolderAbs, List<string> Languages, bool IsProgram, Func<string, string> ToLogical, string Unusable,
            IReadOnlyDictionary<string, string> Encodings = null, CodeRootState Remote = null, string RemoteSub = null);

        /// <summary>
        /// I file della cartella: dallo scanner locale (git o hash) o, per una radice remota, da MDE Remote con le impronte
        /// (<paramref name="previousStamps"/>; null = tutti candidati). <c>Remote</c> è null per le cartelle locali.
        /// </summary>
        private async Task<(CodeScanResult Scan, RemoteCodeScan Remote)> ScanScopeAsync(string projectPath, Scope scope, string previousCommit, string previousStamps, CodeLanguageCatalog catalog, CancellationToken ct)
        {
            if (scope.Remote == null) return (await _scanner.ScanAsync(projectPath, scope.FolderAbs, previousCommit, ct, scope.ToLogical, catalog), null);
            var remote = await _remote.ScanAsync(scope.Remote, scope.RemoteSub, previousStamps, catalog, ct);
            return (remote.Scan, remote);
        }

        /// <summary>
        /// I file più le pagine scritte dentro altri file (template inline), se un linguaggio scelto le legge. Per una radice
        /// remota i testi dei file che possono contenerle si leggono prima dal server.
        /// </summary>
        private static async Task<List<CodeSourceFile>> WithInlinePagesAsync(CodeLanguageCatalog catalog, IEnumerable<string> languages, CodeScanResult scan, Scope scope, RemoteCodeScan remote, CancellationToken ct, Action<int, int> progress = null)
        {
            if (!languages.Any(id => catalog.ById(id)?.Definition?.Template?.Inline != null)) return scan.AllFiles.ToList();
            if (remote == null) return CodeInlinePages.Expand(catalog, scan.AllFiles, scope.Encodings);
            await remote.LoadAsync(scan.AllFiles.Where(f => catalog.InlineFor(Path.GetExtension(f.LogicalPath)) != null), ct, progress);
            return CodeInlinePages.Expand(catalog, scan.AllFiles, remote.Sources);
        }

        private async Task<Scope> ScopeOfAsync(string projectPath, string key, CancellationToken ct)
        {
            if (!CodeRootPaths.IsLogical(key))
            {
                var (_, entry) = ReadFolderEntry(projectPath, key);
                var folderAbs = Path.Combine(projectPath, key.Replace('/', Path.DirectorySeparatorChar));
                return new Scope(key, folderAbs, entry?.CodeGraph?.Languages?.ToList() ?? new List<string>(),
                    entry?.Tags?.Any(t => string.Equals(t, "program", StringComparison.OrdinalIgnoreCase)) == true,
                    abs => CodeGraphPaths.ToProjectRelative(projectPath, abs),
                    Directory.Exists(folderAbs) ? null : UiText.Say($"La cartella non esiste: {folderAbs}", $"The folder does not exist: {folderAbs}"));
            }
            var (alias, rest) = CodeRootPaths.Parse(key);
            var root = (await _roots.ListAsync(projectPath, ct)).FirstOrDefault(r => r.Alias == alias);
            if (root == null) return new Scope(key, null, new List<string>(), false, null, UiText.Say($"la radice «@{alias}» non è dichiarata nel .development.yml", $"the root «@{alias}» is not declared in .development.yml"));
            var rootPath = root.RootPath;
            // un contesto (P2): una sottocartella della radice, con i suoi linguaggi; i percorsi logici restano quelli della radice
            var sub = CodeRootContexts.Normalize(rest);
            var context = sub.Length == 0 ? null : root.Programs.FirstOrDefault(p => p.Path == sub);
            var scopeAbs = rootPath == null || sub.Length == 0 ? rootPath : Path.Combine(rootPath, sub.Replace('/', Path.DirectorySeparatorChar));
            var unusable = !Analyzable(root) ? $"@{alias}: {NotAnalyzableReason(root)}"
                : root.IsRemote ? null   // se la sottocartella c'è lo dice MDE Remote, alla scansione
                : !Directory.Exists(scopeAbs) ? UiText.Say($"La cartella non esiste: {scopeAbs}", $"The folder does not exist: {scopeAbs}")
                : null;
            return new Scope(key, scopeAbs,
                (sub.Length == 0 ? root.Languages : context?.Languages ?? Array.Empty<string>()).ToList(),
                sub.Length == 0 ? root.Tags.Any(t => string.Equals(t, "program", StringComparison.OrdinalIgnoreCase)) : context != null,
                abs => CodeRootPaths.Format(alias, PathContainment.RelativeOrNull(rootPath, abs) is { } rel && rel != "." ? rel : string.Empty),
                unusable,
                root.ExtensionEncodings.Count > 0 && !root.IsRemote ? root.ExtensionEncodings : null,
                root.IsRemote ? root : null, sub);
        }

        /// <summary>
        /// Una radice esterna si analizza se è collegata: su questo disco, o via SSH (sprint
        /// 2026-10-21-Cartella-Remota-Via-SSH, G: i testi si leggono dal server, gli script restano qui).
        /// </summary>
        private static bool Analyzable(CodeRootState root) => root.Status == CodeRootStatus.Linked;

        private static string NotAnalyzableReason(CodeRootState root) => root.Status != CodeRootStatus.Linked ? root.Reason : null;

        // ------------------------------------------------------------------ .development.yml

        public async Task<List<CodeProgramScope>> ProgramScopesAsync(string projectPath, CancellationToken ct = default)
        {
            var list = new List<CodeProgramScope>();
            foreach (var p in await ListProgramsAsync(projectPath, ct))
            {
                var scope = await ScopeOfAsync(projectPath, p.Folder, ct);
                list.Add(new CodeProgramScope
                {
                    Folder = p.Folder, Languages = scope.Languages,
                    AbsolutePath = scope.Unusable == null && scope.Remote == null ? scope.FolderAbs : null,
                    ToLogical = scope.ToLogical,
                    Unusable = scope.Unusable ?? (scope.Remote != null ? UiText.Say("radice remota: i suoi file non si guardano da qui", "remote root: its files are not looked at from here") : null),
                });
            }
            return list;
        }

        public async Task<CodeSourceControlView> SourceControlAsync(string projectPath, string folderRelative, CancellationToken ct = default)
        {
            folderRelative = NormalizeRelative(folderRelative);
            var scope = await ScopeOfAsync(projectPath, folderRelative, ct);
            var scan = await _store.GetScanStateAsync(projectPath, folderRelative, ct);
            var now = scope.Unusable != null ? new SourceControlInfo { Kind = SourceControlInfo.Unknown, Note = scope.Unusable }
                : scope.Remote != null ? new SourceControlInfo { Kind = SourceControlInfo.Unknown, Note = UiText.Say("radice remota: MDE Remote non dice ancora la revisione", "remote root: MDE Remote does not report the revision yet") }
                : await _sourceControl.ProbeAsync(scope.FolderAbs, ct);
            return new CodeSourceControlView { Folder = folderRelative, ScannedAt = scan?.ScannedAt, Scanned = scan?.SourceControl, Now = now };
        }

        public async Task<CodeFolderLanguages> GetLanguagesAsync(string projectPath, string folderRelative, CancellationToken ct = default)
        {
            folderRelative = NormalizeRelative(folderRelative);
            var scope = await ScopeOfAsync(projectPath, folderRelative, ct);
            if (scope.Unusable != null) throw new DirectoryNotFoundException(scope.Unusable);

            // la finestra è l'unico posto che sposta un file piatto del formato di prima nel suo pacchetto, e lo dice
            var catalog = CodeLanguageCatalog.ForProjectMovingFlatFiles(projectPath);
            var (scan, _) = await ScanScopeAsync(projectPath, scope, previousCommit: null, previousStamps: null, catalog, ct);
            return new CodeFolderLanguages
            {
                Folder = folderRelative,
                IsProgramFolder = scope.IsProgram,
                Selected = scope.Languages,
                Detected = CodeLanguageDetector.Detect(scan.AllFiles.Select(f => scope.Remote == null ? f.AbsolutePath : f.LogicalPath), _extractors.ForProject(catalog), catalog),
                DefinitionProblems = catalog.Errors.Select(e => new LanguageDefinitionProblem
                {
                    Id = e.Key, DefinitionPath = CodeGraphPaths.ToProjectRelative(projectPath, e.Value.DefinitionPath), Message = e.Value.Reason,
                }).ToList(),
                LanguageNotices = catalog.Notices,
                ScanMode = scan.Mode,
                Describe = DescriptionModeOf(projectPath, folderRelative),
            };
        }

        public string DescriptionModeOf(string projectPath, string folderRelative)
        {
            folderRelative = NormalizeRelative(folderRelative);
            var path = Path.Combine(projectPath, MdExplorer.Utilities.DevelopmentConfigCleanup.FileName);
            if (!File.Exists(path)) return CodeDescriptionModes.OnDemand;
            var config = MdExplorer.Utilities.DevelopmentConfigFile.Config(path);
            FolderCodeGraphConfig cg;
            if (CodeRootPaths.IsLogical(folderRelative))
            {
                var (alias, rest) = CodeRootPaths.Parse(folderRelative);
                var root = config.CodeRoots?.FirstOrDefault(r => r.Alias == alias);
                var sub = CodeRootContexts.Normalize(rest);
                cg = sub.Length == 0 ? root?.CodeGraph : root?.Programs?.FirstOrDefault(p => CodeRootContexts.Normalize(p.Path) == sub)?.CodeGraph;
            }
            else cg = config.Folders.FirstOrDefault(f => string.Equals(NormalizeRelative(f.Path), folderRelative, StringComparison.OrdinalIgnoreCase))?.CodeGraph;
            return CodeDescriptionModes.Parse(cg?.Describe, $"'{folderRelative}'");
        }

        public void SaveLanguages(string projectPath, string folderRelative, IReadOnlyList<string> languages, string descriptionMode = null)
        {
            folderRelative = NormalizeRelative(folderRelative);
            var catalog = CodeLanguageCatalog.ForProject(projectPath);
            foreach (var l in languages) catalog.Require(l);   // un id ignoto (o una definizione rotta) è un errore, non una riga ignorata
            if (descriptionMode != null) CodeDescriptionModes.Parse(descriptionMode, $"'{folderRelative}'");

            var path = Path.Combine(projectPath, MdExplorer.Utilities.DevelopmentConfigCleanup.FileName);
            var config = File.Exists(path) ? MdExplorer.Utilities.DevelopmentConfigFile.Config(path) : new DevelopmentConfig();
            if (CodeRootPaths.IsLogical(folderRelative))
            {
                // radice esterna: i linguaggi stanno nella sua voce di codeRoots (la voce la crea il collegamento, non questa)
                var (alias, rest) = CodeRootPaths.Parse(folderRelative);
                var root = config.CodeRoots?.FirstOrDefault(r => r.Alias == alias)
                    ?? throw new InvalidOperationException(UiText.Say($"La radice «@{alias}» non è dichiarata: collegala prima di scegliere i linguaggi.", $"The root «@{alias}» is not declared: link it before choosing the languages."));
                var sub = CodeRootContexts.Normalize(rest);
                if (sub.Length == 0)
                    root.CodeGraph = languages.Count == 0 ? null : new FolderCodeGraphConfig { Languages = languages.Distinct(StringComparer.OrdinalIgnoreCase).ToList(), Describe = descriptionMode ?? root.CodeGraph?.Describe };
                else
                {
                    // il contesto lo crea la marcatura (con le sue regole), non la scelta dei linguaggi
                    var context = root.Programs?.FirstOrDefault(p => CodeRootContexts.Normalize(p.Path) == sub)
                        ?? throw new InvalidOperationException(UiText.Say($"@{alias}/{sub} non è marcata come programma: marcala prima di scegliere i linguaggi.", $"@{alias}/{sub} is not marked as a program: mark it before choosing the languages."));
                    context.CodeGraph = languages.Count == 0 ? null : new FolderCodeGraphConfig { Languages = languages.Distinct(StringComparer.OrdinalIgnoreCase).ToList(), Describe = descriptionMode ?? context.CodeGraph?.Describe };
                }
                MdExplorer.Utilities.MdeRepoWriter.WriteDevelopmentConfig(path, config, new MdExplorer.Utilities.MdeWhy("scelti i linguaggi del grafo del codice per una radice esterna", "code graph languages chosen for an external root"));
                _logger.LogInformation("[CodeGraph] '@{Alias}': linguaggi = {Langs}", alias, languages.Count == 0 ? "(nessuno)" : string.Join(", ", languages));
                return;
            }
            var entry = config.Folders.FirstOrDefault(f => string.Equals(NormalizeRelative(f.Path), folderRelative, StringComparison.OrdinalIgnoreCase));
            if (entry == null)
            {
                if (languages.Count == 0) return;
                entry = new DevelopmentFolder { Path = folderRelative, Tags = new List<string> { "program" } };
                config.Folders.Add(entry);
            }
            entry.CodeGraph = languages.Count == 0 ? null : new FolderCodeGraphConfig { Languages = languages.Distinct(StringComparer.OrdinalIgnoreCase).ToList(), Describe = descriptionMode ?? entry.CodeGraph?.Describe };

            MdExplorer.Utilities.MdeRepoWriter.WriteDevelopmentConfig(path, config, new MdExplorer.Utilities.MdeWhy("scelti i linguaggi del grafo del codice per una cartella", "code graph languages chosen for a folder"));
            _logger.LogInformation("[CodeGraph] '{Folder}': linguaggi = {Langs}", folderRelative, languages.Count == 0 ? "(nessuno)" : string.Join(", ", languages));
        }

        // ------------------------------------------------------------------ analisi

        public async Task<List<CodeLanguageFiles>> FilesOfLanguageAsync(string projectPath, CodeLanguageCatalog catalog, string languageId, CancellationToken ct = default)
        {
            var list = new List<CodeLanguageFiles>();
            foreach (var program in (await ListProgramsAsync(projectPath, ct)).Where(p => p.Linked))
            {
                ct.ThrowIfCancellationRequested();
                var scope = await ScopeOfAsync(projectPath, program.Folder, ct);
                if (scope.Unusable != null) continue;
                var (scan, remote) = await ScanScopeAsync(projectPath, scope, previousCommit: null, previousStamps: null, catalog, ct);
                // con le pagine scritte dentro altri file (template inline), se il linguaggio le legge
                var all = await WithInlinePagesAsync(catalog, new[] { languageId }, scan, scope, remote, ct);
                var files = all.Where(f => string.Equals(catalog.LanguageOf(f), languageId, StringComparison.OrdinalIgnoreCase))
                    .OrderBy(f => f.LogicalPath, StringComparer.Ordinal).ToList();
                if (remote != null) await remote.LoadAsync(files, ct);   // la prova legge i testi: dal server, in memoria
                list.Add(new CodeLanguageFiles(program.Folder, files, scope.Encodings, remote?.Sources));
            }
            return list;
        }

        public async Task<List<CodeProgramFolder>> ListProgramsAsync(string projectPath, CancellationToken ct = default)
        {
            var list = new List<CodeProgramFolder>();
            var path = Path.Combine(projectPath, MdExplorer.Utilities.DevelopmentConfigCleanup.FileName);
            if (!File.Exists(path)) return list;
            var config = MdExplorer.Utilities.DevelopmentConfigFile.Config(path);
            list.AddRange(config.Folders.Where(f => f.CodeGraph?.Languages?.Count > 0 && f.Tags?.Any(t => string.Equals(t, "program", StringComparison.OrdinalIgnoreCase)) == true)
                .Select(f => new CodeProgramFolder { Folder = NormalizeRelative(f.Path), Languages = f.CodeGraph.Languages.ToList() }));
            // le radici una volta sola: ogni elenco interroga git per ciascuna (20/11/2026, prima due volte qui)
            var roots = await _roots.ListAsync(projectPath, ct);
            list.AddRange(roots
                .Where(r => r.Languages.Count > 0 && r.Tags.Any(t => string.Equals(t, "program", StringComparison.OrdinalIgnoreCase)))
                .Select(r => new CodeProgramFolder { Folder = "@" + r.Alias, Languages = r.Languages.ToList(), Linked = Analyzable(r), Reason = NotAnalyzableReason(r) }));
            // i contesti delle radici (P2): ognuno un programma, con i suoi linguaggi
            list.AddRange(roots
                .SelectMany(r => r.Programs.Where(p => p.Languages.Count > 0)
                    .Select(p => new CodeProgramFolder { Folder = CodeRootPaths.Format(r.Alias, p.Path), Languages = p.Languages.ToList(), Linked = Analyzable(r), Reason = NotAnalyzableReason(r) })));
            return list;
        }

        /// <summary>
        /// I file di registrazione (<c>META-INF/services/…</c>) di tutti i programmi del progetto, col percorso logico, una
        /// volta sola anche se due programmi si sovrappongono. Le cartelle che lo scanner salta (target, build…) contengono
        /// copie: si saltano. Le radici remote o non collegate non si leggono, e si dice.
        /// </summary>
        private async Task<(List<(string Path, string Text)> Files, List<string> Skipped)> RegistrationFilesAsync(string projectPath, CancellationToken ct)
        {
            var files = new Dictionary<string, string>(StringComparer.Ordinal);
            var skipped = new List<string>();
            foreach (var program in await ListProgramsAsync(projectPath, ct))
            {
                var scope = await ScopeOfAsync(projectPath, program.Folder, ct);
                if (scope.Unusable != null) continue;   // lo dice già la sua scansione
                if (scope.Remote != null)
                {
                    skipped.Add(UiText.Say($"registrazioni: {program.Folder} è remota, i suoi META-INF/services non si leggono ancora", $"registrations: {program.Folder} is remote, its META-INF/services are not read yet"));
                    continue;
                }
                var stack = new Stack<string>();
                stack.Push(scope.FolderAbs);
                while (stack.Count > 0)
                {
                    ct.ThrowIfCancellationRequested();
                    var dir = stack.Pop();
                    IEnumerable<string> children;
                    try { children = Directory.EnumerateDirectories(dir); }
                    catch (Exception ex) when (ex is UnauthorizedAccessException or IOException) { continue; }
                    foreach (var child in children)
                    {
                        var name = Path.GetFileName(child);
                        if (CodeChangeScanner.IgnoredDirectoryNames.Contains(name)) continue;
                        if (name == "services" && Path.GetFileName(dir) == "META-INF")
                        {
                            foreach (var f in Directory.EnumerateFiles(child))
                            {
                                var logical = scope.ToLogical(f);
                                if (!files.ContainsKey(logical)) files[logical] = File.ReadAllText(f, System.Text.Encoding.UTF8);
                            }
                            continue;
                        }
                        stack.Push(child);
                    }
                }
            }
            return (files.Select(kv => (kv.Key, kv.Value)).ToList(), skipped);
        }

        private sealed class BridgeSet
        {
            /// <summary>«dipendenza@linguaggio» ordinati: nello stato dello scanner, per sapere quando cambiano.</summary>
            public string Signature = string.Empty;
            public Dictionary<string, List<CodeSourceFile>> Files = new();
        }

        /// <summary>Tutti i ponti del progetto, dai file di build delle cartelle program (e radici collegate).</summary>
        public async Task<(List<CodeBridge> Bridges, List<string> Warnings)> BridgesAsync(string projectPath, CancellationToken ct = default, IReadOnlyList<CodeProgramFolder> programs = null)
        {
            var locations = new List<CodeProgramLocation>();
            var warnings = new List<string>();
            foreach (var p in programs ?? await ListProgramsAsync(projectPath, ct))
            {
                if (!p.Linked) continue;
                var scope = await ScopeOfAsync(projectPath, p.Folder, ct);
                // G-D6: i file di build di una radice remota stanno sul server, e i ponti non li leggono ancora
                if (scope.Remote != null) { warnings.Add(UiText.Say($"{p.Folder}: radice remota, i ponti del build non si leggono ancora", $"{p.Folder}: remote root, build bridges are not read yet")); continue; }
                locations.Add(new CodeProgramLocation(p.Folder, scope.FolderAbs));
            }
            return (CodeBuildBridges.Find(locations, warnings), warnings);
        }

        /// <summary>
        /// I ponti di una cartella per i linguaggi scelti: per ogni dipendenza i suoi file (da risolvere, non da scrivere).
        /// Gli id dei suoi simboli vengono dai file che li dichiarano (G4, <see cref="CodeFileScope"/>), come nel suo programma.
        /// Una dipendenza mai scansionata o non collegata NON fa ponte, e l'esito lo dice: niente archi verso nodi che non esistono.
        /// </summary>
        private async Task<BridgeSet> BridgesForAsync(string projectPath, string folder, List<string> languages, CodeFolderAnalysisOutcome outcome, CancellationToken ct)
        {
            var set = new BridgeSet();
            var (all, warnings) = await BridgesAsync(projectPath, ct);
            outcome.Warnings.AddRange(CodeWarnings.Bridges, warnings.Select(w => "ponti: " + w));
            var active = new List<string>();
            foreach (var bridge in all.Where(b => b.From == folder && languages.Contains(b.Language, StringComparer.OrdinalIgnoreCase)))
            {
                var label = $"{bridge.To}@{bridge.Language}";
                if (await _store.GetScanStateAsync(projectPath, bridge.To, ct) == null)
                {
                    outcome.Warnings.Add(CodeWarnings.Bridges, UiText.Say($"ponte verso {bridge.To} ({bridge.Evidence}) rimandato: {bridge.To} non è ancora stato analizzato; si fa alla prossima analisi", $"bridge to {bridge.To} ({bridge.Evidence}) postponed: {bridge.To} has not been analysed yet; it is done at the next analysis"));
                    continue;
                }
                var depScope = await ScopeOfAsync(projectPath, bridge.To, ct);
                if (depScope.Unusable != null) { outcome.Warnings.Add(CodeWarnings.Bridges, UiText.Say($"ponte verso {bridge.To} non fatto: {depScope.Unusable}", $"bridge to {bridge.To} not made: {depScope.Unusable}")); continue; }
                var scan = await _scanner.ScanAsync(projectPath, depScope.FolderAbs, previousCommit: null, ct, depScope.ToLogical);
                var files = scan.AllFiles.Where(f => CodeLanguageCatalog.ForProject(projectPath).ForFile(f.AbsolutePath)?.Id == bridge.Language).ToList();
                if (!set.Files.TryGetValue(bridge.Language, out var list)) set.Files[bridge.Language] = list = new List<CodeSourceFile>();
                list.AddRange(files);
                outcome.Bridges.Add(bridge);
                active.Add(label);
            }
            set.Signature = string.Join(";", active.Distinct().OrderBy(x => x, StringComparer.Ordinal));
            return set;
        }

        /// <summary>Le dipendenze prima di chi le usa (i ponti richiedono che la dipendenza sia già nel grafo); i cicli restano come sono.</summary>
        private static List<string> DependenciesFirst(List<string> keys, List<CodeBridge> bridges)
        {
            var ordered = new List<string>();
            var state = new Dictionary<string, int>(StringComparer.Ordinal);
            void Visit(string k)
            {
                if (state.TryGetValue(k, out var st)) return;   // 1 = in visita (ciclo), 2 = fatto
                state[k] = 1;
                foreach (var dep in bridges.Where(b => b.From == k).Select(b => b.To).Where(keys.Contains)) Visit(dep);
                state[k] = 2;
                ordered.Add(k);
            }
            foreach (var k in keys) Visit(k);
            return ordered;
        }

        public async Task<List<CodeFolderAnalysisOutcome>> AnalyzeProjectAsync(string projectPath, bool includeExtractorChanges, CancellationToken ct = default)
        {
            var outcomes = new List<CodeFolderAnalysisOutcome>();
            var programs = await ListProgramsAsync(projectPath, ct);
            // Le radici esterne non collegate restano col loro grafo (gli script sono su Git) e l'esito dice perché, come
            // avviso — un collega senza il codice non ha un errore.
            foreach (var p in programs.Where(p => !p.Linked))
                outcomes.Add(new CodeFolderAnalysisOutcome { Folder = p.Folder, Languages = p.Languages, Warnings = { { CodeWarnings.NotAnalyzedHere, UiText.Say($"{p.Folder} non analizzata su questa macchina: {p.Reason}", $"{p.Folder} not analysed on this machine: {p.Reason}") } } });
            // Le dipendenze prima (punto 3b): il ponte verso un programma richiede che sia già nel grafo.
            var (bridges, _) = await BridgesAsync(projectPath, ct);
            foreach (var key in DependenciesFirst(programs.Where(p => p.Linked).Select(p => p.Folder).ToList(), bridges))
            {
                ct.ThrowIfCancellationRequested();
                outcomes.Add(await AnalyzeFolderAsync(projectPath, key, includeExtractorChanges, ct));
            }
            return outcomes;
        }

        public Task<CodeFolderAnalysisOutcome> AnalyzeFolderAsync(string projectPath, string folderRelative, bool includeExtractorChanges, CancellationToken ct = default)
            => AnalyzeScopeAsync(projectPath, folderRelative, includeExtractorChanges, targeted: false, ct);

        public async Task<List<CodeFolderAnalysisOutcome>> RefreshAfterTurnAsync(string projectPath, CancellationToken ct = default)
        {
            var outcomes = new List<CodeFolderAnalysisOutcome>();
            var keys = (await ListProgramsAsync(projectPath, ct)).Where(p => p.Linked).Select(p => p.Folder).ToList();
            foreach (var key in keys)
            {
                ct.ThrowIfCancellationRequested();
                outcomes.Add(await AnalyzeScopeAsync(projectPath, key, includeExtractorChanges: false, targeted: true, ct));
            }
            return outcomes;
        }

        private async Task<CodeFolderAnalysisOutcome> AnalyzeScopeAsync(string projectPath, string folderRelative, bool includeExtractorChanges, bool targeted, CancellationToken ct)
        {
            folderRelative = NormalizeRelative(folderRelative);
            var outcome = new CodeFolderAnalysisOutcome { Folder = folderRelative };
            // dopo un turno di MarkAgent (targeted) la rianalisi è di pochi file: nel pannello sarebbe solo uno sfarfallio
            var shown = !targeted;
            var scanKey = projectPath + "|" + folderRelative;
            CodeScanInProgress progress = null;
            if (shown)
            {
                // si vede anche mentre aspetta un'altra analisi: un'analisi alla volta, e chi aspetta sa perché
                var now = DateTime.UtcNow.ToString("o");
                progress = new CodeScanInProgress { ProjectPath = projectPath, Folder = folderRelative, StartedAt = now, Phase = "queued", PhaseStartedAt = now };
                _scanning[scanKey] = progress;
                await AnnounceScanAsync(projectPath, folderRelative, "started", progress: progress);
            }
            _logger.LogInformation("[CodeGraph] '{Folder}': analisi chiesta{Wait}, memoria {Mb} MB", folderRelative, _gate.CurrentCount == 0 ? ", aspetta che finisca un'altra" : string.Empty, WorkingSetMb());
            try { await _gate.WaitAsync(ct); }
            catch (OperationCanceledException)
            {
                _logger.LogWarning("[CodeGraph] '{Folder}': annullata mentre aspettava un'altra analisi", folderRelative);
                if (shown)
                {
                    _scanning.TryRemove(scanKey, out _);
                    outcome.Error = UiText.Say("annullata mentre aspettava un'altra analisi", "cancelled while waiting for another analysis");
                    await AnnounceScanAsync(projectPath, folderRelative, "failed", outcome);
                }
                throw;
            }
            Step(progress, "scanning");
            try
            {
                // Script di uno schema ritirato: via dal disco e via lo stato dello scanner, PRIMA di leggerlo, così questa
                // analisi è completa (il commit ricordato direbbe «niente di cambiato» e il grafo resterebbe vuoto).
                // solo gli script di questa cartella: guardarli tutti a ogni analisi costava quanto il progetto, non quanto la cartella
                outcome.ScriptsRetired = await _store.RetireOldScriptsAsync(projectPath, folderRelative, ct);
                var scope = await ScopeOfAsync(projectPath, folderRelative, ct);
                var languages = scope.Languages;
                outcome.Languages = languages.ToList();
                if (languages.Count == 0)
                {
                    outcome.Error = UiText.Say($"'{folderRelative}': nessun linguaggio scelto in .development.yml (codeGraph.languages). Apri «Ambiente di sviluppo» e scegli il linguaggio.", $"'{folderRelative}': no language chosen in .development.yml (codeGraph.languages). Open «Development environment» and choose the language.");
                    return outcome;
                }
                if (scope.Unusable != null) { outcome.Error = scope.Unusable; return outcome; }
    
                // 1) Scanner: che cosa guardare. Una radice remota: le impronte dei file sul server al posto del commit (G-D3).
                var previous = await _store.GetScanStateAsync(projectPath, folderRelative, ct);
                var catalog = CodeLanguageCatalog.ForProject(projectPath);
                // 14/12/2026: sotto «Ricerca dei file cambiati» stavano, senza dirlo, l'elenco dei file sul server e il loro
                // scaricamento uno alla volta. Ora ogni lavoro ha il suo step, e lo scaricamento i suoi numeri.
                if (scope.Remote != null) Step(progress, "listing");
                var (scan, remote) = await ScanScopeAsync(projectPath, scope, previous?.AnalyzedCommit, previous?.RemoteStamps, catalog, ct);
                void Downloading(string language, int n, int total) => Step(progress, "downloading", language, n, total);
                // i testi: dal disco, o dalla memoria per una radice remota (letti dal server prima di ogni passo che li usa)
                var sources = (ICodeSources)remote?.Sources ?? new LocalCodeSources(scope.Encodings);
                outcome.Mode = scan.Mode; outcome.Reason = scan.Reason;
                var extractors = _extractors.ForProject(catalog);
                var chosen = new HashSet<string>(languages, StringComparer.OrdinalIgnoreCase);
                // le pagine scritte dentro altri file (template inline) sono file in più, del dialetto che le legge: cambiano
                // quando cambia il file che le contiene
                var allFiles = await WithInlinePagesAsync(catalog, languages, scan, scope, remote, ct, (n, total) => Downloading(null, n, total));
                var inPerimeter = allFiles.Where(f => chosen.Contains(catalog.LanguageOf(f) ?? string.Empty)).ToList();
                outcome.FilesInPerimeter = inPerimeter.Count;
                var changed = new HashSet<string>(scan.Candidates.Select(f => f.AbsolutePath), StringComparer.Ordinal);
                var candidates = scan.Candidates.Where(f => chosen.Contains(catalog.LanguageOf(f) ?? string.Empty))
                    .Concat(inPerimeter.Where(f => CodeInlinePages.IsInline(f.LogicalPath) && changed.Contains(f.AbsolutePath))).ToList();
                outcome.Candidates = candidates.Count;
                Step(progress, "scanning", label: UiText.Say($"File della cartella: {inPerimeter.Count}, cambiati dall'ultima analisi: {candidates.Count}", $"Files of the folder: {inPerimeter.Count}, changed since the last analysis: {candidates.Count}"));

                // 1b) I ponti del build (punto 3b): i programmi da cui questo dipende entrano fra i file da risolvere, e gli
                // archi verso di loro vanno ai loro simboli. Se i ponti sono cambiati, tutto il programma si riscrive.
                var bridgeSet = await BridgesForAsync(projectPath, folderRelative, languages, outcome, ct);
                var bridgesChanged = !string.Equals(previous?.Bridges ?? string.Empty, bridgeSet.Signature, StringComparison.Ordinal);
                if (bridgesChanged) outcome.Warnings.Add(CodeWarnings.Bridges, UiText.Say($"ponti cambiati ({(string.IsNullOrEmpty(bridgeSet.Signature) ? "nessuno" : bridgeSet.Signature)}): il programma si riscrive tutto", $"bridges changed ({(string.IsNullOrEmpty(bridgeSet.Signature) ? "none" : bridgeSet.Signature)}): the whole program is rewritten"));

                // 1c) F1b: gli script orfani si decidono PRIMA (sorgente sparito, o fuori dai linguaggi di questo contesto e non
                // voluto da nessun altro contesto): escono dall'indice del ricollegamento e chi li usava torna esterno.
                var contexts = await ClaimsAsync(projectPath, null, ct);
                var (orphans, claimed) = FindOrphanScripts(projectPath, folderRelative, inPerimeter, contexts);
                var orphanSources = new HashSet<string>(orphans.Select(o => o.Source), StringComparer.Ordinal);
                var orphanLanguages = new HashSet<string>(orphans.Select(o => o.Language).Where(l => l != null), StringComparer.OrdinalIgnoreCase);

                // 2) Per linguaggio: hash di conferma, estrazione, scrittura.
                var written = new List<string>();
                // di quale progetto è ogni file (17/11/2026): ogni cartella si legge una volta sola
                var projectFiles = CodeProjectFiles.CachedDisk();
                var renames = new Dictionary<string, string>(StringComparer.Ordinal);
                var declared = new List<CodeDeclarations>();
                // ogni linguaggio si estrae una volta sola per analisi: un linguaggio che punta ai simboli di un altro (VB ↔ C#)
                // ha bisogno di sapere quali file li dichiarano PRIMA di scrivere i suoi script (15/11/2026, dal cliente)
                var extractions = new Dictionary<string, (CodeExtractionResult Result, CodeDeclarations Declarations)>(StringComparer.OrdinalIgnoreCase);
                async Task<(CodeExtractionResult Result, CodeDeclarations Declarations)?> ExtractLanguageAsync(string id)
                {
                    if (extractions.TryGetValue(id, out var done)) return done;
                    var l = catalog.Require(id);
                    var x = extractors.Get(l.Id);
                    if (x == null) return null;
                    var files = inPerimeter.Where(f => catalog.LanguageOf(f) == l.Id).ToList();
                    var resolveWith = bridgeSet.Files.TryGetValue(l.Id, out var bridged) ? files.Concat(bridged).ToList() : files;
                    // G4: l'estrattore legge tutti i file del programma; per una radice remota arrivano ora dal server
                    if (remote != null) await remote.LoadAsync(files, ct, (n, total) => Downloading(l.DisplayName, n, total));
                    // G4 (27/10/2026): l'id di un simbolo viene dal file che lo dichiara, quindi l'estrattore emette TUTTI i file
                    // (del programma e dei ponti) per sapere chi dichiara che cosa; su disco va solo ciò che è cambiato.
                    var result = x.Extract(new CodeExtractionRequest
                    {
                        ProjectPath = projectPath, AllFiles = resolveWith, FilesToEmit = resolveWith, ExtensionEncodings = scope.Encodings, Sources = remote?.Sources,
                        Progress = (step, n, total) => Step(progress, step == CodeExtractionRequest.ReadStep ? "reading" : "extracting", l.DisplayName, n, total),
                    }, ct);
                    var known = new CodeDeclarations();
                    foreach (var (file, script) in result.Scripts) known.Add(file.LogicalPath, script);
                    return extractions[id] = (result, known);
                }
                foreach (var languageId in languages)
                {
                    ct.ThrowIfCancellationRequested();
                    var lang = catalog.Require(languageId);
                    var all = inPerimeter.Where(f => catalog.LanguageOf(f) == lang.Id).ToList();
                    var extractor = extractors.Get(lang.Id);
                    if (extractor == null)
                    {
                        if (all.Count > 0) outcome.FilesWithoutExtractor[lang.Id] = all.Count;
                        outcome.Warnings.Add(CodeWarnings.ExtractorUnavailable, $"{lang.DisplayName}: {all.Count} file, {extractors.Availability(lang.Id)}");
                        continue;
                    }
                    // Candidati: ciò che git (o l'hash) dice cambiato, PIÙ ogni file il cui script l'ha scritto un altro
                    // estrattore o un'altra sua versione — git non lo sa, il sorgente è fermo ma l'AST va rifatto (12/10/2026:
                    // l'estrattore PowerShell v2 non arrivava agli script dei file non toccati).
                    // All'apertura del progetto (includeExtractorChanges = false) quei file si contano soltanto: li rifà l'utente
                    // dall'avviso della pagina del grafo, o con «Analizza il codice».
                    var candidatePaths = new HashSet<string>(candidates.Select(f => f.AbsolutePath), StringComparer.Ordinal);
                    var outdated = all.Where(f => !candidatePaths.Contains(f.AbsolutePath) && ScriptFromOtherExtractor(projectPath, f, extractor)).ToList();
                    if (!includeExtractorChanges) outcome.OutdatedScripts += outdated.Count;
                    var toCheck = all.Where(f => candidatePaths.Contains(f.AbsolutePath) || (includeExtractorChanges && outdated.Contains(f))).ToList();
                    if (remote != null && !bridgesChanged) await remote.LoadAsync(toCheck, ct, (n, total) => Downloading(lang.DisplayName, n, total));   // l'hash conferma: serve il testo
                    var toEmit = bridgesChanged
                        ? all
                        : toCheck.Where(f => NeedsReparse(projectPath, f, extractor, sources)).ToList();
                    if (toEmit.Count == 0)
                    {
                        // niente da riestrarre, ma file spariti: chi li usava dagli altri contesti va ricollegato (F1b)
                        if (CrossLinkable(lang) && orphanLanguages.Contains(lang.Id))
                            CrossLink(projectPath, lang, new List<(string, CodeScript)>(), new HashSet<string>(StringComparer.Ordinal), written, outcome, orphanSources);
                        continue;
                    }
                    var (extracted, declarations) = (await ExtractLanguageAsync(lang.Id)).Value;
                    outcome.Warnings.AddRange(extracted.Warnings);
                    declared.Add(declarations);
                    // i linguaggi a cui questi script puntano, estratti anche loro (se sono fra quelli del programma)
                    var elsewhere = new List<CodeDeclarations>();
                    foreach (var other in extracted.ForeignDeclarations.Values.Select(v => v.Language).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x => x, StringComparer.Ordinal))
                        if (languages.Contains(other, StringComparer.OrdinalIgnoreCase) && !string.Equals(other, lang.Id, StringComparison.OrdinalIgnoreCase)
                            && await ExtractLanguageAsync(other) is { } foreignExtraction)
                            elsewhere.Add(foreignExtraction.Declarations);
                    var foreign = ForeignIds(projectPath, extracted, elsewhere);
                    var shared = declarations.Shared;
                    if (shared.Count > 0)
                    {
                        outcome.SharedNames += shared.Count;
                        var first = shared[0];
                        outcome.Warnings.Add(CodeWarnings.DuplicateNames, UiText.Say($"{lang.DisplayName}: {shared.Count} nomi dichiarati in più file (classi partial o duplicati), un nodo solo per nome; es. {string.Join(", ", first.Files.Take(3))}",
                            $"{lang.DisplayName}: {shared.Count} names declared in several files (partial classes or duplicates), one node per name; e.g. {string.Join(", ", first.Files.Take(3))}"));
                    }
                    var own = new HashSet<string>(all.Select(f => f.LogicalPath), StringComparer.Ordinal);
                    var reemit = new HashSet<string>(toEmit.Select(f => f.LogicalPath), StringComparer.Ordinal);
                    var emitter = CodeBodyHash.EmitterVersion(extractor.ExtractorVersion);
                    // prima gli id per file su tutti gli script da scrivere, poi (F1a) il ricollegamento con gli altri contesti, poi la scrittura
                    var pending = new List<(CodeSourceFile File, CodeScript Script, string ScriptPath, CodeScriptHeader OnDisk, bool FromSource)>();
                    var untouched = new HashSet<string>(StringComparer.Ordinal);
                    foreach (var (file, script) in extracted.Scripts)
                    {
                        if (!own.Contains(file.LogicalPath)) continue; // file di un ponte: serviva a risolvere, lo scrive il suo programma
                        var scriptPath = CodeScriptWriter.ScriptPathFor(projectPath, file.LogicalPath, CodeScriptKind.Ast);
                        var onDisk = CodeScriptTurtle.ReadHeaderLine(scriptPath);
                        var fromSource = reemit.Contains(file.LogicalPath);
                        // non cambiato e di un'altra versione, fuori da questa analisi (all'apertura): resta com'è, è già contato
                        if (!fromSource && (onDisk == null || onDisk.Extractor != extractor.ExtractorName || onDisk.ExtractorVersion != emitter)) { untouched.Add(file.LogicalPath); continue; }
                        var legacy = onDisk != null && onDisk.Schema == CodeScriptParser.CurrentSchema && CodeFileScope.IsLegacy(onDisk.ExtractorVersion) ? folderRelative : null;
                        outcome.UnresolvedTargets += CodeFileScope.Apply(script, declarations, legacy, renames, foreign);
                        pending.Add((file, script, scriptPath, onDisk, fromSource));
                    }
                    if (CrossLinkable(lang) && (pending.Count > 0 || orphanLanguages.Contains(lang.Id)))
                        CrossLink(projectPath, lang, pending.Select(x => (x.File.LogicalPath, x.Script)).ToList(), untouched, written, outcome, orphanSources);
                    var writtenSoFar = 0;
                    foreach (var (file, script, scriptPath, onDisk, fromSource) in pending)
                    {
                        Step(progress, "writing", lang.DisplayName, ++writtenSoFar, pending.Count);
                        // l'impronta del corpo (F12b) e l'hash del sorgente, per ogni linguaggio e con la codifica giusta
                        // (CodeSourceText: un CP-850 letto in UTF-8 non vedrebbe un'accentata cambiata)
                        var sourceText = sources.Read(file);
                        CodeBodyHash.Apply(script, sourceText);
                        script.Header.SourceHash = CodeSourceText.Hash(sourceText);
                        script.Header.ExtractorVersion = emitter;
                        script.Header.Project = extracted.Projects.TryGetValue(file.LogicalPath, out var listedIn) ? listedIn : CodeProjectFiles.Of(file, lang.Id, projectPath, projectFiles);
                        // sorgente fermo: lo script cambia solo se è cambiato il file che dichiara una sua destinazione
                        if (!fromSource) script.Header.GeneratedAt = onDisk.GeneratedAt;
                        if (CodeScriptWriter.WriteIfChanged(scriptPath, CodeScriptWriter.Serialize(script)))
                        {
                            written.Add(scriptPath);
                            if (!fromSource) outcome.Relinked++;
                        }
                        if (fromSource) outcome.Reparsed++;
                    }
                }

                if (outcome.UnresolvedTargets > 0)
                    outcome.Warnings.Add(CodeWarnings.Unresolved, UiText.Say($"{outcome.UnresolvedTargets} riferimenti a nomi che nessun file analizzato dichiara: relazioni verso simboli inesistenti",
                        $"{outcome.UnresolvedTargets} references to names no analysed file declares: relations to symbols that do not exist"));

                // 2b) Le descrizioni seguono i simboli che hanno cambiato id (G4): migrazione esatta, vecchio → nuovo.
                if (renames.Count > 0)
                {
                    var docs = CodeDocMigration.Rewrite(projectPath, renames);
                    outcome.DocsMigrated = docs.Count;
                    written.AddRange(docs);
                    if (docs.Count > 0) _logger.LogInformation("[CodeGraph] '{Folder}': {Count} script di descrizioni portati agli id per file", folderRelative, docs.Count);
                }

                // 3) Script AST di sorgenti spariti (o usciti dai linguaggi scelti): via.
                var removed = RemoveOrphanScripts(projectPath, orphans);
                outcome.ScriptsRemoved = removed.Count;

                // 3b) File spostati o rinominati: le loro descrizioni passano al file nuovo (stesso nome qualificato = stessa chiave).
                if (declared.Count > 0)
                {
                    // vivi: i file di questo contesto e quelli che un altro contesto vuole (F1b: non sono spariti, sono suoi)
                    var alive = new HashSet<string>(inPerimeter.Select(f => f.LogicalPath).Concat(claimed), StringComparer.Ordinal);
                    var (moved, emptied) = CodeDocMigration.Relocate(projectPath, folderRelative, alive, declared, out var left);
                    outcome.DocsMigrated += moved.Count;
                    outcome.OrphanDescriptions = left;
                    written.AddRange(moved);
                    removed.AddRange(emptied);
                    if (left > 0)
                        outcome.Warnings.Add(CodeWarnings.Descriptions, UiText.Say($"{left} descrizioni di file spariti non ritrovate (simbolo rinominato o cancellato): restano nei file delle descrizioni, senza simbolo",
                            $"{left} descriptions of vanished files not found again (symbol renamed or deleted): they stay in the description files, without a symbol"));
                }

                // 4) Script → Fuseki, e lo stato dello scanner. Dopo un turno (targeted) solo ciò che è cambiato qui.
                if (targeted)
                {
                    outcome.Load = new CodeScriptLoadOutcome();
                    foreach (var gone in removed) outcome.Load.Results.Add(await _store.RemoveScriptAsync(projectPath, gone, ct));
                    foreach (var script in written) outcome.Load.Results.Add(await _store.LoadScriptAsync(projectPath, script, ct));
                }
                // Da capo (tutti gli script della cartella riscritti: estrattore cambiato, prima analisi): la cartella si toglie
                // dal grafo in una volta e si ricarica a lotti, invece di cancellare e reinserire script per script dentro
                // un database che cresce (Windows 22/10/2026: 35 GB per 1.414 file). Utente: «in automatico».
                else if (outcome.Reparsed > 0 && outcome.Reparsed == inPerimeter.Count)
                {
                    Step(progress, CodeGraphStore.StepRemove);
                    outcome.Load = await _aligner.ReloadFolderAsync(projectPath, folderRelative, ct, (step, done, total) => Step(progress, step, null, done, total));
                }
                else
                {
                    Step(progress, CodeGraphStore.StepLoad);
                    // git dice quali script sono cambiati (10/12/2026): non si rileggono tutti quelli del progetto
                    var alignment = await _aligner.AlignAutomaticAsync(projectPath, ct, progress: (step, done, total) => Step(progress, step, null, done, total));
                    outcome.Load = alignment.Load;
                    await CodeGraphAlignmentNotice.SendAsync(_hub, projectPath, alignment);
                }
                // Gli script che Fuseki non ha preso: negli avvisi dell'analisi (log, report, code_inventory), così li vede anche
                // MarkAgent (13/11/2026, dal cliente: «gli strumenti non espongono il conteggio degli script falliti»)
                foreach (var failed in outcome.Load.Results.Where(r => r.HasError))
                    outcome.Warnings.Add(CodeWarnings.StepFailed, UiText.Say($"caricamento nel database fallito, il file del grafo non è presente: {failed.Error}", $"loading into the database failed, the graph file is missing: {failed.Error}"));
                // da quale stato dei sorgenti viene il grafo (30/10/2026): git o SVN, rilevati da soli
                var sourceControl = scope.Remote != null
                    ? new SourceControlInfo { Kind = SourceControlInfo.Unknown, Note = UiText.Say("radice remota: MDE Remote non dice ancora la revisione", "remote root: MDE Remote does not report the revision yet") }
                    : await _sourceControl.ProbeAsync(scope.FolderAbs, ct);
                await _store.UpsertScanStateAsync(projectPath, new CodeScanState
                {
                    Bridges = bridgeSet.Signature, SourceControl = sourceControl,
                    ProgramFolder = folderRelative, RepositoryRoot = scan.RepositoryRoot, AnalyzedCommit = scan.HeadCommit, Mode = scan.Mode, RemoteStamps = remote?.Stamps,
                    ScannedAt = DateTime.UtcNow.ToString("o"), Candidates = outcome.Candidates, Reparsed = outcome.Reparsed,
                }, ct);
                // Le regole di arricchimento (D42) rifanno i loro archi sulle chiamate di adesso: un'altra scansione, altri punti.
                if (written.Count > 0 || removed.Count > 0)
                    try
                    {
                        var rules = _services.GetService(typeof(CodeRuleService)) as CodeRuleService;
                        if (rules != null)
                        {
                            // prima la seconda passata delle pagine (D42 passo 2c): pulsante → funzione del file JS che la pagina carica
                            // I passi dei pacchetti si vedono solo se un pacchetto del progetto li ha, col nome scritto nel pacchetto
                            // (13/11/2026, utente: «devono essere dinamici in funzione dei caricamenti dei pacchetti»).
                            var pageDialects = catalog.All.Where(l => l.Definition?.Template != null).ToList();
                            if (pageDialects.Count > 0) Step(progress, "pageScripts", string.Join(", ", pageDialects.Select(l => l.DisplayName)), label: PackageLinksLabel(pageDialects));
                            await rules.ApplyPageScriptsAsync(projectPath, pageDialects.Select(l => l.Id).ToList(), ct);
                            // i cataloghi di SQL in XML: la chiamata che legge una query → la query (13/11/2026)
                            var xmlCatalogs = catalog.All.Where(l => l.Definition?.Xml != null).ToList();
                            if (xmlCatalogs.Count > 0) Step(progress, "xmlCatalogs", string.Join(", ", xmlCatalogs.Select(l => l.DisplayName)), label: PackageLinksLabel(xmlCatalogs));
                            var (_, catalogMisses) = await rules.ApplyXmlCatalogsAsync(projectPath, xmlCatalogs.Select(l => l.Definition).ToList(), ct);
                            var catalogNames = string.Join(", ", xmlCatalogs.Select(l => l.DisplayName));
                            if (catalogMisses.Count > 0)
                                outcome.Warnings.Add(CodeWarnings.Unresolved, UiText.Say($"{catalogNames}: {catalogMisses.Count} letture di una query che nessun catalogo analizzato ha (es. {catalogMisses[0].Text} in {catalogMisses[0].Path}:{catalogMisses[0].Line})",
                                    $"{catalogNames}: {catalogMisses.Count} reads of a query no analysed catalog has (e.g. {catalogMisses[0].Text} in {catalogMisses[0].Path}:{catalogMisses[0].Line})"));
                        }
                        if (rules != null) Step(progress, "rules");
                        if (rules != null)
                            foreach (var p in await rules.ReapplyAllAsync(projectPath, ct))
                                if (!p.Accepted) outcome.Warnings.Add(CodeWarnings.EnrichmentRules, UiText.Say($"la regola '{p.RuleId}' ora collega {p.Resolved} chiamate su {p.Resolved + p.Unresolved}", $"rule '{p.RuleId}' now links {p.Resolved} calls out of {p.Resolved + p.Unresolved}"));
                    }
                    catch (Exception ex) { _logger.LogWarning(ex, "[CodeGraph] regole di arricchimento non riapplicate"); outcome.Warnings.Add(CodeWarnings.EnrichmentRules, "regole di arricchimento: " + ex.Message); }
                // Le registrazioni (30/10/2026): interfaccia → implementazioni registrate (ServiceLoader), da tutto il progetto
                if (!targeted) try
                {
                    var rules = _services.GetService(typeof(CodeRuleService)) as CodeRuleService;
                    if (rules != null)
                    {
                        Step(progress, "registrations");
                        var (files, skipped) = await RegistrationFilesAsync(projectPath, ct);
                        var (edges, misses) = await rules.ApplyRegistrationsAsync(projectPath, files, ct);
                        outcome.Warnings.AddRange(CodeWarnings.EnrichmentRules, skipped);
                        if (misses.Count > 0)
                            outcome.Warnings.Add(CodeWarnings.EnrichmentRules, UiText.Say($"registrazioni: {misses.Count} righe con una classe fuori dal grafo (es. {misses[0]})",
                                $"registrations: {misses.Count} lines with a class outside the graph (e.g. {misses[0]})"));
                    }
                }
                catch (Exception ex) { _logger.LogWarning(ex, "[CodeGraph] registrazioni non applicate"); outcome.Warnings.Add(CodeWarnings.EnrichmentRules, "registrazioni: " + ex.Message); }
                // Gli avvisi dell'analisi completa: nel log, e per cartella in .md/codegraph/warnings (report, code_inventory).
                Step(progress, "report");
                if (!targeted && outcome.Reparsed > 0)
                {
                    try { CodeAnalysisWarnings.Write(projectPath, folderRelative, outcome.Reparsed, outcome.FilesInPerimeter, outcome.Warnings); }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { _logger.LogWarning(ex, "[CodeGraph] '{Folder}': avvisi non salvati", folderRelative); }
                    if (outcome.Warnings.Count > 0)
                        _logger.LogWarning("[CodeGraph] '{Folder}': {Count} avvisi dell'analisi:\n{Warnings}", folderRelative, outcome.Warnings.Count,
                            string.Join("\n", outcome.Warnings.Take(200).Select(w => "  - " + w)) + (outcome.Warnings.Count > 200 ? $"\n  … e altri {outcome.Warnings.Count - 200} (tutti in {CodeAnalysisWarnings.FolderPath(projectPath)})" : ""));
                }
                // Il report (F6): rigenerato a ogni analisi, non dopo ogni turno di MarkAgent.
                if (!targeted) try
                {
                    var notes = new List<string> { $"{folderRelative}: {scan.Mode}, {scan.Reason}; {outcome.FilesInPerimeter} file, {outcome.Candidates} candidati, {outcome.Reparsed} riparsati, {outcome.ScriptsRemoved} script tolti" };
                    await _report.WriteAsync(projectPath, notes, ct);
                }
                catch (Exception ex) { _logger.LogWarning(ex, "[CodeGraph] report non scritto"); outcome.Warnings.Add(CodeWarnings.StepFailed, "report non scritto: " + ex.Message); }
                _logger.LogInformation("[CodeGraph] '{Folder}' ({Mode}, {Reason}): {Files} file, {Cand} candidati, {Rep} riparsati, {Rem} script tolti, caricati {Loaded}",
                    folderRelative, scan.Mode, scan.Reason, outcome.FilesInPerimeter, outcome.Candidates, outcome.Reparsed, outcome.ScriptsRemoved, outcome.Load.Loaded);
                return outcome;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "[CodeGraph] analisi fallita per '{Folder}'", folderRelative);
                outcome.Error = ex is CodeGraphTimeoutException slow ? slow.OperatorMessage : ex.Message;
                return outcome;
            }
            finally
            {
                _gate.Release();
                if (shown)
                {
                    _scanning.TryRemove(scanKey, out _);
                    await AnnounceScanAsync(projectPath, folderRelative, outcome.Error == null ? "done" : "failed", outcome);
                    if (outcome.Error == null)
                    {
                        try { await MaybeDescribeAsync(projectPath, folderRelative, outcome); }
                        catch (Exception ex) { _logger.LogWarning(ex, "[CodeGraph] '{Folder}': controllo della descrizione automatica fallito", folderRelative); outcome.Warnings.Add(CodeWarnings.Descriptions, "descrizione automatica: " + ex.Message); }
                    }
                }
            }
        }

        public async Task<List<CodeOutdatedScript>> ListOutdatedScriptsAsync(string projectPath, string folderPrefix, CancellationToken ct = default, IReadOnlyList<CodeProgramFolder> programs = null)
        {
            var list = new List<CodeOutdatedScript>();
            var path = Path.Combine(projectPath, MdExplorer.Utilities.DevelopmentConfigCleanup.FileName);
            if (!File.Exists(path)) return list;
            var prefix = NormalizeRelative(folderPrefix ?? string.Empty);
            var resolver = await _roots.CreateResolverAsync(projectPath, ct);
            var extractors = _extractors.ForProject(CodeLanguageCatalog.ForProject(projectPath));

            // le cartelle interne, le radici esterne e i loro contesti COLLEGATI (una radice non collegata non si rianalizza
            // qui: niente da proporre)
            var scopes = (programs ?? await ListProgramsAsync(projectPath, ct)).Where(p => p.Linked)
                .Select(p => (Key: p.Folder, Languages: (IReadOnlyList<string>)p.Languages)).ToList();
            foreach (var (key, languages) in scopes)
            {
                var scriptsDir = Path.Combine(CodeGraphPaths.GetScriptsRoot(projectPath), key.Replace('/', Path.DirectorySeparatorChar));
                if (!Directory.Exists(scriptsDir)) continue;
                foreach (var script in Directory.EnumerateFiles(scriptsDir, "*" + CodeGraphPaths.AstScriptSuffix, SearchOption.AllDirectories))
                {
                    var header = CodeScriptTurtle.ReadHeaderLine(script);   // uno script illeggibile lo segnala il caricatore
                    if (header == null) continue;
                    string source = header.Source, language = header.Language, ext = header.Extractor, ver = header.ExtractorVersion;
                    if (source == null || language == null) continue;
                    if (prefix.Length > 0 && !(source + "/").StartsWith(prefix + "/", StringComparison.Ordinal) && !source.StartsWith(prefix + "/", StringComparison.Ordinal)) continue;
                    if (!languages.Contains(language, StringComparer.OrdinalIgnoreCase)) continue;
                    var current = extractors.Get(language);
                    if (current == null) continue;   // oggi non si analizza: lo dice già la finestra Ambiente di sviluppo
                    if (ext == current.ExtractorName && ver == CodeBodyHash.EmitterVersion(current.ExtractorVersion)) continue;
                    try
                    {
                        // su una radice remota non si chiede al server file per file: un sorgente sparito lo toglie l'analisi
                        if (resolver.RemoteOf(source) == null && !File.Exists(resolver.Resolve(source))) continue;   // sorgente sparito: lo toglie l'analisi
                    }
                    catch (InvalidOperationException) { continue; }
                    list.Add(new CodeOutdatedScript { Folder = key, Source = source, Language = language, Extractor = ext, Version = ver, CurrentExtractor = current.ExtractorName, CurrentVersion = CodeBodyHash.EmitterVersion(current.ExtractorVersion) });
                }
            }
            return list;
        }

        /// <summary>Lo script esistente è di un altro estrattore o di un'altra versione (o manca): solo l'intestazione, niente sorgente.</summary>
        private static bool ScriptFromOtherExtractor(string projectPath, CodeSourceFile file, ICodeExtractor extractor)
        {
            var header = CodeScriptTurtle.ReadHeaderLine(CodeScriptWriter.ScriptPathFor(projectPath, file.LogicalPath, CodeScriptKind.Ast));
            return header == null || header.Extractor != extractor.ExtractorName || header.ExtractorVersion != CodeBodyHash.EmitterVersion(extractor.ExtractorVersion);
        }

        /// <summary>L'hash nell'intestazione dello script esistente conferma o smentisce il candidato (D14).</summary>
        private static bool NeedsReparse(string projectPath, CodeSourceFile file, ICodeExtractor extractor, ICodeSources sources)
        {
            var header = CodeScriptTurtle.ReadHeaderLine(CodeScriptWriter.ScriptPathFor(projectPath, file.LogicalPath, CodeScriptKind.Ast));
            if (header == null || header.Extractor != extractor.ExtractorName || header.ExtractorVersion != CodeBodyHash.EmitterVersion(extractor.ExtractorVersion)) return true;
            return !string.Equals(header.SourceHash, CodeSourceText.Hash(sources.Read(file)), StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// F1a (10/11/2026): i riferimenti per nome di un linguaggio a regole si risolvono sugli script di tutti i contesti già
        /// analizzati (<see cref="CodeCrossLinker"/>): <paramref name="own"/> si ricollega prima di essere scritto; gli script degli
        /// altri contesti che cambiano (una funzione che ora c'è, o che non c'è più) si riscrivono qui e si ricaricano.
        /// <paramref name="untouched"/>: file di questa analisi con lo script di un'altra versione, che resta com'è.
        /// </summary>
        /// <summary>
        /// Chi vuole quali file (F1b, F3b): le cartelle e le radici segnate con i loro linguaggi, e i file delle chiusure confermate
        /// dei semi (tranne <paramref name="exceptSeed"/>).
        /// </summary>
        private async Task<List<(string Folder, IReadOnlyCollection<string> Languages)>> ClaimsAsync(string projectPath, string exceptSeed, CancellationToken ct)
        {
            var list = (await ListProgramsAsync(projectPath, ct)).Select(c => (c.Folder, (IReadOnlyCollection<string>)c.Languages)).ToList();
            var store = _services.GetService(typeof(CodeSeedStore)) as CodeSeedStore;
            if (store != null)
                foreach (var closure in store.All(projectPath).Values.Where(c => c.Seed != exceptSeed && c.Language != null))
                    list.AddRange(closure.Files.Select(f => (f, (IReadOnlyCollection<string>)new[] { closure.Language })));
            return list;
        }

        /// <summary>I semi del <c>.development.yml</c> (F3b), col percorso logico normalizzato.</summary>
        public static List<CodeSeedConfig> SeedsOf(string projectPath)
        {
            var path = Path.Combine(projectPath, MdExplorer.Utilities.DevelopmentConfigCleanup.FileName);
            var seeds = File.Exists(path) ? MdExplorer.Utilities.DevelopmentConfigFile.Config(path).Seeds : null;
            return (seeds ?? new List<CodeSeedConfig>()).Where(s => !string.IsNullOrWhiteSpace(s.Path))
                .Select(s => new CodeSeedConfig { Path = NormalizeSeed(s.Path), Pruned = (s.Pruned ?? new List<string>()).Select(NormalizeSeed).ToList(),
                    Included = (s.Included ?? new List<string>()).Select(NormalizeSeed).ToList() }).ToList();
        }

        public static string NormalizeSeed(string path) => (path ?? string.Empty).Replace('\\', '/').Trim().Trim('/');

        /// <summary>Scrive (o toglie, con <paramref name="pruned"/> null e <paramref name="remove"/>) un seme nel <c>.development.yml</c>.</summary>
        public void SaveSeed(string projectPath, string seed, IEnumerable<string> pruned, bool remove = false, IEnumerable<string> included = null)
        {
            seed = NormalizeSeed(seed);
            var path = Path.Combine(projectPath, MdExplorer.Utilities.DevelopmentConfigCleanup.FileName);
            var config = File.Exists(path) ? MdExplorer.Utilities.DevelopmentConfigFile.Config(path) : new DevelopmentConfig();
            var seeds = (config.Seeds ?? new List<CodeSeedConfig>()).Where(s => NormalizeSeed(s.Path) != seed).ToList();
            if (!remove) seeds.Add(new CodeSeedConfig
            {
                Path = seed,
                Pruned = (pruned ?? Enumerable.Empty<string>()).Select(NormalizeSeed).Distinct().OrderBy(p => p, StringComparer.Ordinal).ToList(),
                Included = (included ?? Enumerable.Empty<string>()).Select(NormalizeSeed).Distinct().OrderBy(p => p, StringComparer.Ordinal).ToList(),
            });
            config.Seeds = seeds.Count == 0 ? null : seeds.OrderBy(s => s.Path, StringComparer.Ordinal).ToList();
            MdExplorer.Utilities.MdeRepoWriter.WriteDevelopmentConfig(path, config, new MdExplorer.Utilities.MdeWhy(
                remove ? "tolto un seme del grafo del codice" : "aggiornati i semi del grafo del codice", remove ? "a code graph seed removed" : "code graph seeds updated"));
        }

        /// <summary>
        /// L'analisi di un seme (F3b, S13-S15): la chiusura si ricalcola dai semi; se è cambiata rispetto a quella confermata e
        /// <paramref name="confirm"/> è falso, niente si scrive e l'esito dice che cosa entrerebbe e che cosa uscirebbe. Poi la
        /// struttura dei SOLI file della chiusura (parser, niente LLM), il ricollegamento con gli altri contesti (F1a), via gli
        /// script dei file usciti che nessun altro vuole (F1b), il caricamento, e la chiusura ricordata come confermata.
        /// </summary>
        public async Task<CodeSeedAnalysisOutcome> AnalyzeSeedAsync(string projectPath, string seed, bool confirm, CancellationToken ct = default)
        {
            seed = NormalizeSeed(seed);
            var result = new CodeSeedAnalysisOutcome { Seed = seed };
            var entry = SeedsOf(projectPath).FirstOrDefault(s => s.Path == seed)
                ?? throw new InvalidOperationException(UiText.Say($"{seed} non è un seme del progetto: prima «Analizza questo programma».", $"{seed} is not a seed of the project: use «Analyse this program» first."));
            var seeds = (CodeSeedService)_services.GetService(typeof(CodeSeedService));
            var store = (CodeSeedStore)_services.GetService(typeof(CodeSeedStore));
            var preview = await seeds.PreviewAsync(projectPath, seed, entry.Pruned, null, null, ct, entry.Included);
            var files = preview.Closure.Files.Select(f => f.Path).ToList();
            var before = store.Get(projectPath, seed);
            if (before != null)
            {
                result.Added.AddRange(files.Except(before.Files, StringComparer.Ordinal));
                result.Removed.AddRange(before.Files.Except(files, StringComparer.Ordinal));
            }
            result.BudgetReached = preview.Closure.BudgetReached;
            if (before != null && (result.Added.Count > 0 || result.Removed.Count > 0) && !confirm)
            {
                result.NeedsConfirmation = true;   // S14: la chiusura non si allarga né si stringe in silenzio
                return result;
            }
            _logger.LogInformation("[CodeGraph] seme '{Seed}': analisi chiesta, {Files} file, memoria {Mb} MB", seed, files.Count, WorkingSetMb());

            await _gate.WaitAsync(ct);
            try
            {
                var outcome = new CodeFolderAnalysisOutcome { Folder = "seed:" + seed, Languages = new List<string> { preview.Language }, Mode = "seed" };
                var catalog = CodeLanguageCatalog.ForProject(projectPath);
                var lang = catalog.Require(preview.Language);
                var extractor = _extractors.ForProject(catalog).Get(lang.Id)
                    ?? throw new InvalidOperationException(UiText.Say($"{lang.DisplayName}: estrattore non disponibile", $"{lang.DisplayName}: extractor not available"));
                var ws = preview.Workspace;
                var sources = new WorkspaceSources(ws);
                var all = files.Select(ws.Source).ToList();
                outcome.FilesInPerimeter = outcome.Candidates = all.Count;

                // i file usciti dalla chiusura che nessun altro vuole: fuori dall'indice del ricollegamento, poi via (F1b)
                var claims = await ClaimsAsync(projectPath, seed, ct);
                var orphans = result.Removed.Where(p => !CodeRootContexts.ClaimedByOther(p, lang.Id, "seed:" + seed, claims))
                    .Select(p => (Script: CodeScriptWriter.ScriptPathFor(projectPath, p, CodeScriptKind.Ast), Source: p, Language: lang.Id)).Where(o => File.Exists(o.Script)).ToList();
                var orphanSources = new HashSet<string>(orphans.Select(o => o.Source), StringComparer.Ordinal);

                var extracted = extractor.Extract(new CodeExtractionRequest { ProjectPath = projectPath, AllFiles = all, FilesToEmit = all, Sources = sources }, ct);
                outcome.Warnings.AddRange(extracted.Warnings);
                var declarations = new CodeDeclarations();
                foreach (var (file, script) in extracted.Scripts) declarations.Add(file.LogicalPath, script);
                var foreign = ForeignIds(projectPath, extracted, Array.Empty<CodeDeclarations>());
                var pending = new List<(CodeSourceFile File, CodeScript Script, string ScriptPath, CodeScriptHeader OnDisk)>();
                foreach (var (file, script) in extracted.Scripts)
                {
                    var scriptPath = CodeScriptWriter.ScriptPathFor(projectPath, file.LogicalPath, CodeScriptKind.Ast);
                    outcome.UnresolvedTargets += CodeFileScope.Apply(script, declarations, foreign: foreign);
                    pending.Add((file, script, scriptPath, CodeScriptTurtle.ReadHeaderLine(scriptPath)));
                }
                var written = new List<string>();
                if (CrossLinkable(lang))
                    CrossLink(projectPath, lang, pending.Select(p => (p.File.LogicalPath, p.Script)).ToList(), new HashSet<string>(StringComparer.Ordinal), written, outcome, orphanSources);
                var emitter = CodeBodyHash.EmitterVersion(extractor.ExtractorVersion);
                var seedProjectFiles = CodeProjectFiles.CachedDisk();
                foreach (var (file, script, scriptPath, onDisk) in pending)
                {
                    var text = sources.Read(file);
                    CodeBodyHash.Apply(script, text);
                    script.Header.SourceHash = CodeSourceText.Hash(text);
                    script.Header.ExtractorVersion = emitter;
                    script.Header.Project = extracted.Projects.TryGetValue(file.LogicalPath, out var listedIn) ? listedIn : CodeProjectFiles.Of(file, lang.Id, projectPath, seedProjectFiles);
                    // sorgente e estrattore fermi: lo script cambia solo se cambia un collegamento, e tiene la sua data
                    var same = onDisk != null && onDisk.SourceHash == script.Header.SourceHash && onDisk.ExtractorVersion == emitter;
                    if (same) script.Header.GeneratedAt = onDisk.GeneratedAt; else outcome.Reparsed++;
                    if (CodeScriptWriter.WriteIfChanged(scriptPath, CodeScriptWriter.Serialize(script))) written.Add(scriptPath);
                }
                var removed = RemoveOrphanScripts(projectPath, orphans);
                outcome.ScriptsRemoved = removed.Count;
                outcome.Load = new CodeScriptLoadOutcome();
                foreach (var gone in removed) outcome.Load.Results.Add(await _store.RemoveScriptAsync(projectPath, gone, ct));
                foreach (var script in written.Distinct()) outcome.Load.Results.Add(await _store.LoadScriptAsync(projectPath, script, ct));
                store.Save(projectPath, new CodeSeedClosure { Seed = seed, Language = lang.Id, Files = files, ConfirmedAt = DateTime.UtcNow.ToString("o") });
                _logger.LogInformation("[CodeGraph] seme '{Seed}': {Files} file, {Rep} riparsati, {Rem} script tolti, {Cross} ricollegati altrove",
                    seed, files.Count, outcome.Reparsed, outcome.ScriptsRemoved, outcome.CrossLinked);
                result.Outcome = outcome;
                return result;
            }
            finally { _gate.Release(); }
        }

        /// <summary>
        /// Togliere un seme (F3b): via dal <c>.development.yml</c>; i file della sua chiusura che nessun altro vuole escono dal grafo,
        /// e chi li usava dagli altri contesti torna esterno (F1a).
        /// </summary>
        public async Task<CodeSeedAnalysisOutcome> RemoveSeedAsync(string projectPath, string seed, CancellationToken ct = default)
        {
            seed = NormalizeSeed(seed);
            var result = new CodeSeedAnalysisOutcome { Seed = seed };
            var store = (CodeSeedStore)_services.GetService(typeof(CodeSeedStore));
            SaveSeed(projectPath, seed, null, remove: true);
            var closure = store.Get(projectPath, seed);
            if (closure == null) return result;
            await _gate.WaitAsync(ct);
            try
            {
                var outcome = new CodeFolderAnalysisOutcome { Folder = "seed:" + seed, Mode = "seed" };
                var claims = await ClaimsAsync(projectPath, seed, ct);
                var orphans = closure.Files.Where(p => !CodeRootContexts.ClaimedByOther(p, closure.Language, "seed:" + seed, claims))
                    .Select(p => (Script: CodeScriptWriter.ScriptPathFor(projectPath, p, CodeScriptKind.Ast), Source: p, Language: closure.Language)).Where(o => File.Exists(o.Script)).ToList();
                var written = new List<string>();
                var catalog = CodeLanguageCatalog.ForProject(projectPath);
                var lang = catalog.ById(closure.Language);
                if (lang != null && CrossLinkable(lang) && orphans.Count > 0)
                    CrossLink(projectPath, lang, new List<(string, CodeScript)>(), new HashSet<string>(StringComparer.Ordinal), written, outcome,
                        new HashSet<string>(orphans.Select(o => o.Source), StringComparer.Ordinal));
                var removed = RemoveOrphanScripts(projectPath, orphans);
                outcome.ScriptsRemoved = removed.Count;
                outcome.Load = new CodeScriptLoadOutcome();
                foreach (var gone in removed) outcome.Load.Results.Add(await _store.RemoveScriptAsync(projectPath, gone, ct));
                foreach (var script in written.Distinct()) outcome.Load.Results.Add(await _store.LoadScriptAsync(projectPath, script, ct));
                store.Remove(projectPath, seed);
                result.Removed.AddRange(orphans.Select(o => o.Source));
                result.Outcome = outcome;
                return result;
            }
            finally { _gate.Release(); }
        }

        /// <summary>I testi dal workspace del seme (disco o server).</summary>
        private sealed class WorkspaceSources : ICodeSources
        {
            private readonly ICodeWorkspace _ws;
            private readonly Dictionary<string, string> _texts = new(StringComparer.Ordinal);
            public WorkspaceSources(ICodeWorkspace ws) { _ws = ws; }
            public string Read(CodeSourceFile file) => _texts.TryGetValue(file.LogicalPath, out var t) ? t : _texts[file.LogicalPath] = _ws.Read(file.LogicalPath);
            public bool Exists(CodeSourceFile file) => true;
        }

        /// <summary>
        /// L'id vero di un simbolo di un altro linguaggio (15/11/2026, dal cliente: gli archi VB → C# finivano su nodi che non
        /// esistono). Lo decide chi scrive lo script del file che lo dichiara: se quel linguaggio è stato estratto in questa
        /// analisi valgono le sue dichiarazioni; altrimenti (un altro programma, o un linguaggio non scelto qui) si legge lo
        /// script già scritto di ciascun file che lo dichiara. Null = non si sa: l'arco resta contato fra quelli senza nodo.
        /// </summary>
        private static Func<string, string> ForeignIds(string projectPath, CodeExtractionResult extracted, IReadOnlyList<CodeDeclarations> elsewhere)
        {
            if (extracted.ForeignDeclarations.Count == 0) return null;
            var onDisk = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
            HashSet<string> IdsOf(string logicalPath)
            {
                if (onDisk.TryGetValue(logicalPath, out var ids)) return ids;
                ids = new HashSet<string>(StringComparer.Ordinal);
                var scriptPath = CodeScriptWriter.ScriptPathFor(projectPath, logicalPath, CodeScriptKind.Ast);
                try
                {
                    if (File.Exists(scriptPath))
                        foreach (var symbol in CodeScriptTurtle.Read(File.ReadAllText(scriptPath), scriptPath).Symbols)
                            if (symbol.Id != null) ids.Add(symbol.Id);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or FormatException) { }
                return onDisk[logicalPath] = ids;
            }
            return key =>
            {
                if (!extracted.ForeignDeclarations.TryGetValue(key, out var declared)) return null;
                foreach (var d in elsewhere)
                    if (d.IsDeclared(key)) return d.Resolve(key);
                foreach (var file in declared.Files)
                {
                    var ids = IdsOf(file);
                    var scoped = CodeFileScope.FileId(file, key);
                    if (ids.Contains(scoped)) return scoped;
                    if (ids.Contains(key)) return key;
                }
                return null;
            };
        }

        private static bool CrossLinkable(CodeLanguage lang)
            => (lang.ExtractorKind == CodeExtractorKind.Declarative && lang.Definition != null && lang.Definition.Template == null && lang.Definition.Xml == null)
               || string.Equals(lang.Id, "java", StringComparison.OrdinalIgnoreCase);

        private void CrossLink(string projectPath, CodeLanguage lang, List<(string Path, CodeScript Script)> own, HashSet<string> untouched,
            List<string> written, CodeFolderAnalysisOutcome outcome, HashSet<string> orphanSources)
        {
            var gone = new List<(string Path, CodeScript Script)>();
            var mine = new HashSet<string>(own.Select(o => o.Path), StringComparer.Ordinal);
            var others = new List<(string Path, CodeScript Script, string ScriptPath)>();
            var strings = new CodeScriptStrings();   // gli script restano in memoria tutti insieme: i testi uguali una volta sola
            var root = CodeGraphPaths.GetScriptsRoot(projectPath);
            if (Directory.Exists(root))
                foreach (var scriptPath in Directory.EnumerateFiles(root, "*" + CodeGraphPaths.AstScriptSuffix, SearchOption.AllDirectories))
                {
                    var header = CodeScriptTurtle.ReadHeaderLine(scriptPath);
                    if (header == null || header.Schema != CodeScriptParser.CurrentSchema || !string.Equals(header.Language, lang.Id, StringComparison.OrdinalIgnoreCase)
                        || header.Source == null || mine.Contains(header.Source)) continue;
                    // lo script di un file sparito: fuori dall'indice; i suoi simboli sono «spariti» per chi li usava
                    if (orphanSources.Contains(header.Source))
                    {
                        try { gone.Add((header.Source, CodeScriptTurtle.Read(File.ReadAllText(scriptPath), scriptPath))); } catch (CodeScriptFormatException) { }
                        continue;
                    }
                    try
                    {
                        var script = CodeScriptTurtle.Read(File.ReadAllText(scriptPath), scriptPath);
                        strings.Share(script);
                        others.Add((header.Source, script, scriptPath));
                    }
                    catch (Exception ex) { outcome.Warnings.Add(CodeWarnings.FileUnreadable, UiText.Say($"{header.Source}: file del grafo non leggibile per il ricollegamento ({ex.Message})", $"{header.Source}: graph file not readable for relinking ({ex.Message})")); }
                }
            var otherScripts = others.Select(o => (o.Path, o.Script)).ToList();
            var changed = lang.Definition != null
                ? CodeCrossLinker.LinkAll(lang.Id, lang.Definition.IgnoreCase, own, otherScripts, allSymbols: lang.Definition.Database, fileStems: lang.Definition.FileNameWithoutExtension)
                : CodeCrossLinker.LinkAllJava(lang.Id, own, otherScripts, VanishedSymbols(projectPath, own, gone));
            foreach (var path in changed)
            {
                if (untouched.Contains(path)) continue;
                var other = others.First(o => o.Path == path);
                if (CodeScriptWriter.WriteIfChanged(other.ScriptPath, CodeScriptWriter.Serialize(other.Script)))
                {
                    written.Add(other.ScriptPath);
                    outcome.CrossLinked++;
                }
            }
            if (outcome.CrossLinked > 0)
                _logger.LogInformation("[CodeGraph] {Count} script di altri contesti ricollegati ({Language})", outcome.CrossLinked, lang.Id);
        }

        /// <summary>
        /// I simboli che lo script di prima di questi file aveva e quello nuovo no (Java, F1a): chi li usava da un altro contesto
        /// torna esterno col loro nome. Lo script di prima si legge dal disco, prima che si riscriva.
        /// </summary>
        private static Dictionary<string, CodeCrossLinker.Vanished> VanishedSymbols(string projectPath, List<(string Path, CodeScript Script)> own,
            List<(string Path, CodeScript Script)> removedFiles)
        {
            var gone = new Dictionary<string, CodeCrossLinker.Vanished>(StringComparer.Ordinal);
            // i file che spariscono: tutti i loro simboli
            foreach (var (_, old) in removedFiles) Remember(old, new HashSet<string>(StringComparer.Ordinal), gone);
            foreach (var (path, script) in own)
            {
                var scriptPath = CodeScriptWriter.ScriptPathFor(projectPath, path, CodeScriptKind.Ast);
                if (!File.Exists(scriptPath)) continue;
                CodeScript old;
                try { old = CodeScriptTurtle.Read(File.ReadAllText(scriptPath), scriptPath); }
                catch (CodeScriptFormatException) { continue; }   // di un altro schema: lo rifà l'estrazione, niente da ricordare
                Remember(old, new HashSet<string>(script.Symbols.Where(x => x.Id != null).Select(x => x.Id), StringComparer.Ordinal), gone);
            }
            return gone;
        }

        private static void Remember(CodeScript old, HashSet<string> now, Dictionary<string, CodeCrossLinker.Vanished> gone)
        {
            var byId = old.Symbols.Where(x => x.Id != null).GroupBy(x => x.Id).ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);
            foreach (var x in old.Symbols.Where(x => x.Id != null && x.Kind != "external" && !now.Contains(x.Id)))
            {
                var owner = x.ParentId != null && byId.TryGetValue(x.ParentId, out var p) ? p.QualifiedName : null;
                gone[x.Id] = new CodeCrossLinker.Vanished(x.Kind, x.Name, x.QualifiedName, owner, old.Parameters.Count(pp => pp.SymbolId == x.Id));
            }
        }

        /// <summary>
        /// Gli script AST sotto la cartella di questo contesto che nessuno vuole più (F1b, 10/11/2026): il sorgente non è fra i
        /// file di questo contesto E nessun altro contesto lo vuole (<see cref="CodeRootContexts.ClaimedByOther"/>), oppure il
        /// sorgente di un file del progetto non c'è più sul disco. Prima (regola B) bastava non essere fra i file di questo
        /// contesto: l'analisi di una cartella cancellava gli script di un contesto annidato con un altro linguaggio.
        /// Torna anche i file vivi perché un altro contesto li vuole: le loro descrizioni non sono orfane.
        /// </summary>
        private (List<(string ScriptPath, string Source, string Language)> Orphans, HashSet<string> Claimed) FindOrphanScripts(string projectPath, string folderRelative,
            List<CodeSourceFile> inPerimeter, List<(string Folder, IReadOnlyCollection<string> Languages)> contexts)
        {
            var orphans = new List<(string, string, string)>();
            var claimed = new HashSet<string>(StringComparer.Ordinal);
            var scriptsFolder = Path.Combine(CodeGraphPaths.GetScriptsRoot(projectPath), folderRelative.Replace('/', Path.DirectorySeparatorChar));
            if (!Directory.Exists(scriptsFolder)) return (orphans, claimed);
            var alive = new HashSet<string>(inPerimeter.Select(f => f.LogicalPath), StringComparer.Ordinal);
            foreach (var script in Directory.EnumerateFiles(scriptsFolder, "*" + CodeGraphPaths.AstScriptSuffix, SearchOption.AllDirectories))
            {
                var rel = CodeGraphPaths.ToProjectRelative(projectPath, script);
                var source = rel.Substring(CodeGraphPaths.ScriptsFolderName.Length + 1, rel.Length - CodeGraphPaths.ScriptsFolderName.Length - 1 - CodeGraphPaths.AstScriptSuffix.Length);
                if (alive.Contains(source)) continue;
                var language = CodeScriptTurtle.ReadHeaderLine(script)?.Language;
                // un file del progetto (non @alias) che non c'è più è sparito per tutti; uno di una radice lo controlla chi lo vuole
                var vanished = !source.StartsWith("@", StringComparison.Ordinal) && !File.Exists(Path.Combine(projectPath, source.Replace('/', Path.DirectorySeparatorChar)));
                if (!vanished && CodeRootContexts.ClaimedByOther(source, language, folderRelative, contexts)) { claimed.Add(source); continue; }
                orphans.Add((script, source, language));
            }
            return (orphans, claimed);
        }

        private List<string> RemoveOrphanScripts(string projectPath, List<(string ScriptPath, string Source, string Language)> orphans)
        {
            var removed = new List<string>();
            foreach (var (script, source, _) in orphans)
            {
                if (!File.Exists(script)) continue;
                File.Delete(script);
                removed.Add(script);
                _logger.LogInformation("[CodeGraph] script orfano tolto: {Script} (sorgente '{Source}' sparito, o fuori dai linguaggi di ogni contesto che lo contiene)",
                    CodeGraphPaths.ToProjectRelative(projectPath, script), source);
            }
            return removed;
        }

        private static (DevelopmentConfig Config, DevelopmentFolder Entry) ReadFolderEntry(string projectPath, string folderRelative)
        {
            var path = Path.Combine(projectPath, MdExplorer.Utilities.DevelopmentConfigCleanup.FileName);
            if (!File.Exists(path)) return (new DevelopmentConfig(), null);
            var config = MdExplorer.Utilities.DevelopmentConfigFile.Config(path);
            var entry = config.Folders.FirstOrDefault(f => string.Equals(NormalizeRelative(f.Path), folderRelative, StringComparison.OrdinalIgnoreCase));
            return (config, entry);
        }

        public static string NormalizeRelative(string path)
            => (path ?? string.Empty).Replace('\\', '/').Trim().TrimStart('/').TrimEnd('/');
    }
}
