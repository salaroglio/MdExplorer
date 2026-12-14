using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using MdExplorer.Features.Utilities;
using Microsoft.Extensions.Logging;

namespace MdExplorer.Features.Services.Fuseki
{
    /// <summary>
    /// Fuseki non può partire: jar assente, java assente o troppo vecchio, avvio fallito.
    /// Il messaggio dice che cosa manca, dove si è guardato e che cosa fare (fail-loud, actionable).
    /// </summary>
    public sealed class FusekiUnavailableException : Exception
    {
        public FusekiUnavailableException(string message) : base(message) { }
        public FusekiUnavailableException(string message, Exception inner) : base(message, inner) { }
    }

    /// <summary>Dove stanno jar e dati del Fuseki gestito; i default sono quelli del pacchetto.</summary>
    public sealed class ManagedFusekiOptions
    {
        /// <summary>Il jar nel pacchetto, accanto a plantuml.jar (D19/D20).</summary>
        public string JarPath { get; set; } = Path.Combine(AppContext.BaseDirectory, "Binaries", "jena-fuseki-server.jar");

        /// <summary><c>FUSEKI_BASE</c>: dati TDB2, indici Lucene, configurazione. Separati dal pacchetto. Obbligatorio:
        /// lo imposta chi compone il servizio (<c>%AppData%/MdExplorer/fuseki-data</c>) o il test (cartella temporanea).</summary>
        public string DataDirectory { get; set; }

        /// <summary>Jena 6 richiede Java 21.</summary>
        public int MinimumJavaMajor { get; set; } = 21;

        /// <summary>
        /// La memoria Java di Fuseki (<c>-Xmx</c>), scelta da MdExplorer sulla RAM del computer (<see cref="HeapFor"/>). Senza
        /// -Xmx la JVM prenderebbe ~1/4 della RAM fisica.
        /// </summary>
        public int HeapMegabytes { get; set; } = HeapFor(GC.GetGCMemoryInfo().TotalAvailableMemoryBytes);

        /// <summary>Sotto questa soglia la compattazione non riesce (misura del 03/12/2026: 384 MB il minimo, a ogni dimensione).</summary>
        public const int MinimumHeapMegabytes = 512;
        public const int MaximumHeapMegabytes = 1536;

        /// <summary>
        /// Un sedicesimo della RAM, fra 512 e 1536 MB, a passi di 64. Misura del 03/12/2026 con dati come quelli di un grafo del
        /// codice: la compattazione vuole 384 MB e NON cresce col database (4, 8 e 17 GB: sempre 384, mai 256), perché il
        /// database è letto dai file mappati e in memoria Java stanno solo le cache dei nodi. Chi cresce col grafo sono le
        /// query che tengono in memoria valori distinti, gruppi o ordinamenti: il margine in più è per loro, senza togliere
        /// al computer la RAM che serve al resto (i file mappati del database stanno FUORI da questa memoria).
        /// </summary>
        public static int HeapFor(long totalRamBytes)
        {
            var sixteenth = totalRamBytes / 16 / (1024 * 1024);
            return (int)Math.Clamp(sixteenth / 64 * 64, MinimumHeapMegabytes, MaximumHeapMegabytes);
        }

        /// <summary>All'avvio: dopo quanto tempo senza una riga nuova nel log di Fuseki né un ping riuscito ci si arrende
        /// (<see cref="FusekiStartupWait"/>). Finché Fuseki scrive, si aspetta.</summary>
        public TimeSpan StartupSilenceTimeout { get; set; } = TimeSpan.FromSeconds(30);

        /// <summary>All'avvio: il tetto assoluto, anche se Fuseki continua a scrivere senza mai rispondere al ping.</summary>
        public TimeSpan StartupMaxDuration { get; set; } = TimeSpan.FromMinutes(3);
        /// <summary>Se 'JavaPath' punta a un Java più vecchio di <see cref="MinimumJavaMajor"/>, cercare un Java adatto in JAVA_HOME, nella scoperta di sistema e nel PATH (avvisando nel log). I test lo spengono per verificare il rifiuto.</summary>
        public bool SearchAlternativeJava { get; set; } = true;
    }

    /// <summary>
    /// Avvia e ferma l'UNICO Fuseki del servizio (D19): il jar del pacchetto, su una porta libera di
    /// loopback, con <c>--admin=localhost</c> (la memoria degli agenti crea i suoi dataset TDB2 a caldo)
    /// e il dataset <c>code</c> del grafo del codice descritto da <see cref="FusekiManagedConfig"/>
    /// in <c>FUSEKI_BASE/configuration/</c>, perché un dataset con jena-text non si crea a caldo (provato il 10/10).
    /// Parte alla prima richiesta, non all'avvio del servizio; riparte da solo se il processo è morto.
    /// </summary>
    public interface IFusekiProcessManager
    {
        /// <summary>Assicura l'istanza in esecuzione; ritorna il base URI loopback (es. http://127.0.0.1:PORT).</summary>
        Task<string> EnsureRunningAsync(CancellationToken ct = default);

        /// <summary>Base URI se l'istanza è su, altrimenti <c>null</c>: per lo stato, senza avviare niente.</summary>
        string RunningBaseUri { get; }

        /// <summary>Ferma l'istanza (se c'è). Il servizio lo fa in Dispose; i test a fine prova.</summary>
        Task StopAsync();

        /// <summary>
        /// Compatta un dataset TDB2 (<c>POST /$/compact/{dataset}?deleteOld=true</c>): TDB2 è copy-on-write e i blocchi
        /// vecchi restano su disco finché non si compatta. Aspetta la fine del task; un rifiuto è un'eccezione, non un silenzio.
        /// </summary>
        /// <param name="progress">A che punto è: i MB scritti nella copia nuova contro quelli della generazione di partenza.</param>
        Task CompactAsync(string dataset, CancellationToken ct = default, Action<FusekiCompactProgress> progress = null);

        /// <summary>
        /// La compattazione AUTOMATICA, a fine lavoro: parte solo se il database è cresciuto di più di
        /// <see cref="FusekiProcessManager.CompactGrowthMb"/> dall'ultima compattazione, e dice se è partita. Quella a comando
        /// («Compatta adesso») resta <see cref="CompactAsync"/>, senza soglia.
        /// </summary>
        Task<bool> CompactIfGrownAsync(string dataset, CancellationToken ct = default, Action<FusekiCompactProgress> progress = null);

        /// <summary>Quanto occupa su disco la cartella dei dati di Fuseki, per dataset e generazione (22/10/2026: un database arrivato a 35 GB senza che nessuno lo vedesse).</summary>
        FusekiStorage Storage();
    }

    /// <summary>
    /// A che punto è una compattazione. <see cref="WrittenMb"/> è il peso della copia nuova, <see cref="SourceMb"/> quello della
    /// generazione che si compatta: la copia finita pesa al più quanto la partenza, quindi il rapporto è un avanzamento
    /// prudente (una compattazione che toglie molto finisce prima del 100%).
    /// </summary>
    public sealed record FusekiCompactProgress(string Stage, long WrittenMb, long SourceMb)
    {
        public const string Copying = "copying";
        /// <summary>Copia finita: Fuseki si riavvia per togliere le generazioni vecchie.</summary>
        public const string RemovingOld = "removing-old";
    }

    public sealed class FusekiStorage
    {
        public string DataDirectory { get; set; }
        public long TotalMb { get; set; }
        public List<FusekiDatasetStorage> Datasets { get; set; } = new();
    }

    public sealed class FusekiDatasetStorage
    {
        public string Name { get; set; }
        /// <summary>Le generazioni TDB2 (Data-0001…): più di una = spazio da recuperare con una compattazione riuscita.</summary>
        public List<string> Generations { get; set; } = new();
        public long DatabaseMb { get; set; }
        public long TextIndexMb { get; set; }
        /// <summary>Ogni generazione col suo peso: la più alta è quella che Fuseki usa.</summary>
        public List<FusekiGenerationStorage> GenerationDetails { get; set; } = new();
        /// <summary>La generazione uscita dall'ultima compattazione che Fuseki ha dichiarato riuscita; null se MDE non ne ha segnata nessuna.</summary>
        public string CompactedGeneration { get; set; }
        /// <summary>Quanto pesava quella generazione appena compattata; null se il segno è di prima che MDE lo scrivesse.</summary>
        public long? CompactedMb { get; set; }
        public DateTime? CompactedAt { get; set; }
    }

    public sealed class FusekiGenerationStorage
    {
        public string Name { get; set; }
        public long Mb { get; set; }
    }

    public class FusekiProcessManager : IFusekiProcessManager, IDisposable
    {
        /// <summary>
        /// Chi ha avviato il Fuseki di questa cartella dati (Windows 12/10/2026: un Fuseki rimasto vivo dopo la morte del suo
        /// servizio teneva il lock del TDB2 e il nuovo usciva con exit 1). Scritto quando Fuseki è pronto, tolto all'arresto.
        /// </summary>
        public const string OwnerFileName = "fuseki.owner.json";

        public sealed class FusekiOwner
        {
            public int FusekiPid { get; set; }
            public long FusekiStartTicks { get; set; }
            public int OwnerPid { get; set; }
            public long OwnerStartTicks { get; set; }
        }

        private readonly ManagedFusekiOptions _options;
        /// <summary>Quando il log di Fuseki ha detto l'ultima volta di aver finito la memoria Java (tick UTC; 0 = mai).</summary>
        private long _outOfMemoryTicks;

        /// <summary>La memoria Java data a Fuseki (<c>-Xmx</c>), in MB.</summary>
        public int HeapMegabytes => _options.HeapMegabytes;
        private readonly IJavaLocator _javaLocator;
        private readonly ILogger<FusekiProcessManager> _logger;
        private readonly SemaphoreSlim _gate = new(1, 1);
        private Process _process;
        private string _baseUri;
        private bool _disposed;

        public FusekiProcessManager(ManagedFusekiOptions options, IJavaLocator javaLocator, ILogger<FusekiProcessManager> logger)
        {
            _options = options ?? throw new ArgumentNullException(nameof(options));
            if (string.IsNullOrWhiteSpace(options.DataDirectory))
                throw new ArgumentException(UiText.Say("ManagedFusekiOptions.DataDirectory è obbligatorio (FUSEKI_BASE: dove stanno dati e configurazione).", "ManagedFusekiOptions.DataDirectory is required (FUSEKI_BASE: where data and configuration live)."), nameof(options));
            _javaLocator = javaLocator ?? throw new ArgumentNullException(nameof(javaLocator));
            _logger = logger;
        }

        public string RunningBaseUri => _process != null && !_process.HasExited ? _baseUri : null;

        public async Task<string> EnsureRunningAsync(CancellationToken ct = default)
        {
            var running = RunningBaseUri;
            if (running != null) return running;

            await _gate.WaitAsync(ct);
            try
            {
                running = RunningBaseUri;
                if (running != null) return running;

                if (_process != null)
                {
                    _logger.LogWarning("[Fuseki] il processo precedente è terminato (exit {Code}); riavvio", SafeExitCode(_process));
                    _process.Dispose();
                    _process = null;
                    _baseUri = null;
                }

                var jar = ResolveJarOrThrow();
                var java = ResolveJavaOrThrow();
                Directory.CreateDirectory(_options.DataDirectory);
                var config = FusekiManagedConfig.WriteCodeDataset(_options.DataDirectory);
                if (config.Changed)
                    _logger.LogInformation("[Fuseki] configurazione del dataset '{Dataset}' scritta in {Path} (versione {Version})",
                        FusekiManagedConfig.CodeDataset, config.Path, FusekiManagedConfig.ConfigVersion);

                StopLeftoverOrThrow();
                // Fuseki è giù: è l'unico momento in cui su Windows le generazioni vecchie del TDB2 si possono cancellare
                DeleteCompactionLeftovers();
                DeleteOldGenerations();

                var port = FreeLoopbackPort();
                var baseUri = $"http://127.0.0.1:{port}";

                var psi = new ProcessStartInfo
                {
                    FileName = java.Path,
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true,
                    WorkingDirectory = _options.DataDirectory,
                };
                psi.ArgumentList.Add($"-Xmx{_options.HeapMegabytes}m");
                // Senza questi due la JVM 21 avvisa a ogni avvio (accesso nativo di Lucene; Vector API per l'indice).
                psi.ArgumentList.Add("--enable-native-access=ALL-UNNAMED");
                psi.ArgumentList.Add("--add-modules");
                psi.ArgumentList.Add("jdk.incubator.vector");
                psi.ArgumentList.Add("-jar");
                psi.ArgumentList.Add(jar);
                psi.ArgumentList.Add("--port");
                psi.ArgumentList.Add(port.ToString());
                psi.ArgumentList.Add("--localhost");
                psi.ArgumentList.Add("--ping");
                // Admin senza password, raggiungibile solo da loopback: il servizio crea i dataset della memoria a caldo.
                psi.ArgumentList.Add("--admin=localhost");
                psi.ArgumentList.Add("--compact");
                psi.Environment["FUSEKI_BASE"] = _options.DataDirectory;

                _logger.LogInformation("[Fuseki] avvio {Jar} con {Java} ({JavaVersion}) su {Base}, dati in {Data}, memoria Java {Heap} MB (RAM del computer {Ram} MB)",
                    jar, java.Path, java.Raw, baseUri, _options.DataDirectory, _options.HeapMegabytes, GC.GetGCMemoryInfo().TotalAvailableMemoryBytes / (1024 * 1024));

                Process proc;
                try
                {
                    proc = Process.Start(psi);
                }
                catch (Exception ex)
                {
                    throw new FusekiUnavailableException(UiText.Say($"Avvio di Fuseki fallito con '{java.Path}': {ex.Message}", $"Starting Fuseki with '{java.Path}' failed: {ex.Message}"), ex);
                }
                if (proc == null)
                    throw new FusekiUnavailableException(UiText.Say($"Avvio di Fuseki fallito: Process.Start ha restituito null per '{java.Path}'.", $"Starting Fuseki failed: Process.Start returned null for '{java.Path}'."));
                // Windows: Fuseki muore con il servizio, comunque il servizio muoia (crash, chiusura forzata, aggiornamento).
                WindowsKillOnCloseJob.Assign(proc, _logger);

                var lastLines = new System.Collections.Concurrent.ConcurrentQueue<string>();
                // Ogni riga di Fuseki è una prova di vita: l'attesa dell'avvio si misura dall'ultima (FusekiStartupWait).
                var sinceStart = Stopwatch.StartNew();
                long lastOutputMs = 0;
                string lastLine = null;
                void Keep(string line)
                {
                    if (line == null) return;
                    if (KnowledgeGraph.FusekiRequestException.IsOutOfMemory(line)) Interlocked.Exchange(ref _outOfMemoryTicks, DateTime.UtcNow.Ticks);
                    Interlocked.Exchange(ref lastOutputMs, sinceStart.ElapsedMilliseconds);
                    Volatile.Write(ref lastLine, line);
                    lastLines.Enqueue(line);
                    while (lastLines.Count > 20 && lastLines.TryDequeue(out _)) { }
                }
                proc.OutputDataReceived += (_, e) => { Keep(e.Data); if (e.Data != null) _logger.LogDebug("[Fuseki] {Line}", e.Data); };
                proc.ErrorDataReceived += (_, e) => { Keep(e.Data); if (e.Data != null) _logger.LogDebug("[Fuseki/err] {Line}", e.Data); };
                proc.BeginOutputReadLine();
                proc.BeginErrorReadLine();

                try
                {
                    await WaitUntilHealthyAsync(baseUri, proc, sinceStart, () => Interlocked.Read(ref lastOutputMs), () => Volatile.Read(ref lastLine), ct);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    try { if (!proc.HasExited) proc.Kill(true); } catch { }
                    proc.Dispose();
                    var tail = string.Join(" | ", lastLines);
                    var locked = tail.Contains("ProcessFileLock", StringComparison.Ordinal) || tail.Contains("Failed to get a lock", StringComparison.Ordinal);
                    throw new FusekiUnavailableException(
                        (locked
                            ? UiText.Say(
                                $"Il database del grafo in '{_options.DataDirectory}' è bloccato da un altro Fuseki: un java rimasto acceso da un avvio precedente di MdExplorer, o un'altra istanza di MdExplorer aperta. Chiudi le altre istanze; se non ce ne sono, termina i processi java di Fuseki (Gestione attività su Windows) e riprova. ",
                                $"The graph database in '{_options.DataDirectory}' is locked by another Fuseki: a java left running by an earlier start of MdExplorer, or another MdExplorer instance that is open. Close the other instances; if there are none, end Fuseki's java processes (Task Manager on Windows) and try again. ")
                            : string.Empty) +
                        UiText.Say($"{ex.Message} Ultime righe di Fuseki: {tail}", $"{ex.Message} Last lines from Fuseki: {tail}"), ex);
                }

                _process = proc;
                _baseUri = baseUri;
                WriteOwner(proc);
                _logger.LogInformation("[Fuseki] pronto su {Base} in {Seconds:0.0} s", baseUri, sinceStart.Elapsed.TotalSeconds);
                return baseUri;
            }
            finally
            {
                _gate.Release();
            }
        }

        /// <summary>
        /// Le generazioni di un dataset TDB2: <c>databases/&lt;dataset&gt;/Data-0001</c>, <c>Data-0002</c>… Fuseki usa la più
        /// alta; una compattazione ne scrive una nuova con i soli dati vivi e dovrebbe cancellare le vecchie.
        /// </summary>
        public static List<DirectoryInfo> Generations(string datasetDirectory)
            => Directory.Exists(datasetDirectory)
                ? new DirectoryInfo(datasetDirectory).GetDirectories("Data-*")
                    .Where(d => d.Name.Length == 9 && d.Name.Substring(5).All(char.IsDigit))
                    .OrderBy(d => d.Name, StringComparer.Ordinal).ToList()
                : new List<DirectoryInfo>();

        /// <summary>Quanti MB occupano i file di una cartella (dimensione dei file, come la mostra Windows).</summary>
        public static long SizeMb(DirectoryInfo dir)
        {
            try { return dir.Exists ? dir.EnumerateFiles("*", SearchOption.AllDirectories).Sum(f => f.Length) / (1024 * 1024) : 0; }
            catch (IOException) { return -1; }
        }

        private string DatasetDirectory(string dataset) => Path.Combine(_options.DataDirectory, "databases", dataset);

        public FusekiStorage Storage()
        {
            var result = new FusekiStorage { DataDirectory = _options.DataDirectory };
            var databases = new DirectoryInfo(Path.Combine(_options.DataDirectory, "databases"));
            if (databases.Exists)
                foreach (var ds in databases.GetDirectories().OrderBy(d => d.Name, StringComparer.Ordinal))
                    result.Datasets.Add(new FusekiDatasetStorage
                    {
                        Name = ds.Name,
                        Generations = Generations(ds.FullName).Select(g => g.Name).ToList(),
                        GenerationDetails = Generations(ds.FullName).Select(g => new FusekiGenerationStorage { Name = g.Name, Mb = SizeMb(g) }).ToList(),
                        CompactedGeneration = ReadCompactedMarker(ds.FullName),
                        CompactedMb = ReadCompactedDetails(ds.FullName).Mb,
                        CompactedAt = ReadCompactedDetails(ds.FullName).At,
                        DatabaseMb = SizeMb(ds),
                        TextIndexMb = SizeMb(new DirectoryInfo(Path.Combine(_options.DataDirectory, "lucene", ds.Name))),
                    });
            result.TotalMb = result.Datasets.Sum(d => Math.Max(0, d.DatabaseMb) + Math.Max(0, d.TextIndexMb));
            return result;
        }

        /// <summary>Dove MDE segna, per un dataset, la generazione uscita da una compattazione che Fuseki ha dichiarato riuscita.</summary>
        public const string CompactedMarkerName = "mde-compacted.txt";

        private static string CompactedMarkerPath(string datasetDirectory) => Path.Combine(datasetDirectory, CompactedMarkerName);

        private static string ReadCompactedMarker(string datasetDirectory)
        {
            try { return File.Exists(CompactedMarkerPath(datasetDirectory)) ? File.ReadAllLines(CompactedMarkerPath(datasetDirectory)).FirstOrDefault()?.Trim() : null; }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return null; }
        }

        /// <summary>
        /// Le righe dopo il nome nel segno: i MB della generazione appena compattata e quando (03/12/2026, per dire quanto
        /// è cresciuto il database da allora). Un segno scritto prima ha solo il nome: tutti e due null.
        /// </summary>
        private static (long? Mb, DateTime? At) ReadCompactedDetails(string datasetDirectory)
        {
            try
            {
                if (!File.Exists(CompactedMarkerPath(datasetDirectory))) return (null, null);
                var lines = File.ReadAllLines(CompactedMarkerPath(datasetDirectory));
                long? mb = lines.Length > 1 && long.TryParse(lines[1].Trim(), System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out var m) ? m : null;
                DateTime? at = lines.Length > 2 && DateTime.TryParse(lines[2].Trim(), System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.RoundtripKind, out var d) ? d : null;
                return (mb, at);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return (null, null); }
        }

        /// <summary>
        /// Via la cartella provvisoria di una compattazione interrotta (<c>Data-0002-tmp</c>). Fuseki 6.2 compatta lì dentro e la
        /// rinomina alla fine; se muore a metà la lascia, e al riavvio non parte: «Invalid filename for matching: Data-0002-tmp»
        /// (sonda del 02/12/2026). I dati stanno ancora tutti nella generazione di prima.
        /// </summary>
        private void DeleteCompactionLeftovers()
        {
            var databases = Path.Combine(_options.DataDirectory, "databases");
            if (!Directory.Exists(databases)) return;
            foreach (var dataset in Directory.GetDirectories(databases))
                foreach (var tmp in new DirectoryInfo(dataset).GetDirectories("Data-*-tmp"))
                {
                    var mb = SizeMb(tmp);
                    try { tmp.Delete(recursive: true); _logger.LogWarning("[Fuseki] compattazione interrotta: cartella provvisoria {Dir} cancellata ({Mb} MB), i dati restano nella generazione di prima", tmp.FullName, mb); }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                    { _logger.LogWarning("[Fuseki] cartella provvisoria {Dir} ({Mb} MB) di una compattazione interrotta non cancellata: {Why}", tmp.FullName, mb, ex.Message); }
                }
        }

        /// <summary>
        /// Via le generazioni vecchie di ogni dataset, tenendo la più alta (quella che Fuseki apre). Solo a Fuseki SPENTO:
        /// su Windows, a Fuseki acceso, i file sono aperti e la compattazione non riesce a cancellarle (22/10/2026: 21 GB di
        /// Data-0001 rimasti accanto ai 13 GB di Data-0002). Una che non si cancella si dice nel log, non blocca l'avvio.
        /// Solo se la più alta è quella che una compattazione riuscita ha segnato (<see cref="CompactedMarkerName"/>): il
        /// 02/12/2026, dal cliente, MDE chiuso durante una compattazione ha lasciato una generazione più alta quasi vuota, e
        /// all'avvio la cancellazione «tiene la più alta» ha tolto i 14 GB di quella buona. Senza il segno non si cancella
        /// niente: costa spazio su disco, non dati.
        /// </summary>
        private void DeleteOldGenerations()
        {
            var databases = Path.Combine(_options.DataDirectory, "databases");
            if (!Directory.Exists(databases)) return;
            foreach (var dataset in Directory.GetDirectories(databases))
            {
                var gens = Generations(dataset);
                if (gens.Count < 2) continue;
                var compacted = ReadCompactedMarker(dataset);
                if (!string.Equals(compacted, gens[^1].Name, StringComparison.Ordinal))
                {
                    _logger.LogWarning("[Fuseki] '{Dataset}' ha {Count} generazioni ({List}) e la più alta non viene da una compattazione che risulta riuscita (segnata: {Marked}): non ne cancello nessuna",
                        Path.GetFileName(dataset), gens.Count, string.Join(", ", gens.Select(g => $"{g.Name} {SizeMb(g)} MB")), compacted ?? "nessuna");
                    continue;
                }
                foreach (var old in gens.Take(gens.Count - 1))
                {
                    var mb = SizeMb(old);
                    try { old.Delete(recursive: true); _logger.LogInformation("[Fuseki] generazione vecchia {Dir} cancellata ({Mb} MB liberati)", old.FullName, mb); }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                    { _logger.LogWarning("[Fuseki] generazione vecchia {Dir} ({Mb} MB) non cancellata: {Why}", old.FullName, mb, ex.Message); }
                }
            }
        }

        /// <summary>
        /// Di quanti MB deve essere cresciuto il database dall'ultima compattazione perché quella automatica parta.
        /// 14/12/2026, dal cliente: dopo ogni caricamento da 100 script in su partiva una compattazione, che è una copia
        /// integrale del database: 34 minuti per passare da 17,3 a 16,6 GB, 17 minuti da 19,1 a 16,8.
        /// </summary>
        public const long CompactGrowthMb = 10 * 1024;

        /// <summary>
        /// Quanto è cresciuto il database dall'ultima compattazione. Senza un segno di quella generazione (mai compattata,
        /// o segno di prima che portasse i MB) tutto quello che c'è conta come crescita.
        /// </summary>
        internal static long GrowthSinceCompactionMb(long nowMb, string currentGeneration, string compactedGeneration, long? compactedMb)
            => compactedMb is long was && string.Equals(currentGeneration, compactedGeneration, StringComparison.OrdinalIgnoreCase) ? Math.Max(0, nowMb - was) : nowMb;

        public async Task<bool> CompactIfGrownAsync(string dataset, CancellationToken ct = default, Action<FusekiCompactProgress> progress = null)
        {
            var directory = DatasetDirectory(dataset);
            var current = Generations(directory).LastOrDefault();
            var nowMb = current == null ? 0 : SizeMb(current);
            var compactedMb = ReadCompactedDetails(directory).Mb;
            var growth = GrowthSinceCompactionMb(nowMb, current?.Name, ReadCompactedMarker(directory), compactedMb);
            if (growth <= CompactGrowthMb)
            {
                _logger.LogInformation("[Fuseki] dataset '{Dataset}' non compattato: {Now} MB, cresciuto di {Growth} MB dall'ultima compattazione ({Was}), sotto la soglia di {Threshold} MB",
                    dataset, nowMb, growth, compactedMb is long m ? m + " MB" : "mai compattato", CompactGrowthMb);
                return false;
            }
            _logger.LogInformation("[Fuseki] dataset '{Dataset}' da compattare: {Now} MB, cresciuto di {Growth} MB dall'ultima compattazione, sopra la soglia di {Threshold} MB",
                dataset, nowMb, growth, CompactGrowthMb);
            await CompactAsync(dataset, ct, progress);
            return true;
        }

        public async Task CompactAsync(string dataset, CancellationToken ct = default, Action<FusekiCompactProgress> progress = null)
        {
            var before = Generations(DatasetDirectory(dataset)).LastOrDefault();
            var beforeMb = before == null ? 0 : SizeMb(before);
            // La copia nuova è ogni cartella Data-* che prima non c'era: Fuseki 6.2 scrive in Data-000N-tmp e la rinomina alla
            // fine. Quanto pesa, contro la generazione di partenza, è l'avanzamento: Fuseki del suo lavoro dice solo «finito».
            var datasetDir = new DirectoryInfo(DatasetDirectory(dataset));
            var existing = datasetDir.Exists ? datasetDir.GetDirectories("Data-*").Select(d => d.Name).ToHashSet(StringComparer.OrdinalIgnoreCase) : new HashSet<string>();
            long Written()
            {
                try { return datasetDir.GetDirectories("Data-*").Where(d => !existing.Contains(d.Name)).Sum(d => Math.Max(0, SizeMb(d))); }
                catch (IOException) { return 0; } // la cartella provvisoria rinominata mentre la si legge: si rimisura al prossimo giro
            }
            progress?.Invoke(new FusekiCompactProgress(FusekiCompactProgress.Copying, 0, beforeMb));
            var baseUri = await EnsureRunningAsync(ct);
            using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(5) };
            var started = DateTime.UtcNow;
            using var resp = await http.PostAsync($"{baseUri}/$/compact/{Uri.EscapeDataString(dataset)}?deleteOld=true", new StringContent(string.Empty), ct);
            var body = await resp.Content.ReadAsStringAsync(ct);
            if (!resp.IsSuccessStatusCode)
                throw new InvalidOperationException(UiText.Say($"Fuseki ha rifiutato la compattazione di '{dataset}': HTTP {(int)resp.StatusCode} {body}", $"Fuseki refused to compact '{dataset}': HTTP {(int)resp.StatusCode} {body}"));
            // La risposta è un task asincrono: {"taskId":"…"}; si aspetta che finisca guardando /$/tasks/{id}.
            string taskId = null;
            try { using var doc = System.Text.Json.JsonDocument.Parse(body); if (doc.RootElement.TryGetProperty("taskId", out var t)) taskId = t.GetString(); } catch (System.Text.Json.JsonException) { }
            if (taskId == null)
                throw new InvalidOperationException(UiText.Say($"Fuseki non ha detto quale lavoro è la compattazione di '{dataset}': {body}", $"Fuseki did not say which task the compaction of '{dataset}' is: {body}"));
            // Si aspetta finché Fuseki è vivo, senza un tetto: su un database da 14 GB la compattazione dura 22-28 minuti, e con
            // il tetto di 30 MDE smetteva di aspettare mentre Fuseki finiva per conto suo (02/12/2026, dal cliente).
            while (true)
            {
                ct.ThrowIfCancellationRequested();
                if (RunningBaseUri == null)
                    throw new InvalidOperationException(UiText.Say($"Fuseki si è fermato durante la compattazione di '{dataset}': non risulta finita.", $"Fuseki stopped while compacting '{dataset}': it does not appear to have finished."));
                using var st = await http.GetAsync($"{baseUri}/$/tasks/{taskId}", ct);
                var stBody = await st.Content.ReadAsStringAsync(ct);
                bool finished = false, success = false;
                try
                {
                    using var doc = System.Text.Json.JsonDocument.Parse(stBody);
                    finished = doc.RootElement.TryGetProperty("finished", out var f) && f.ValueKind == System.Text.Json.JsonValueKind.String;
                    success = doc.RootElement.TryGetProperty("success", out var ok) && ok.ValueKind == System.Text.Json.JsonValueKind.True;
                }
                catch (System.Text.Json.JsonException) { }
                // Fuseki del fallimento dice solo «success: false»; il motivo sta nel suo log, che arriva riga per riga
                if (finished && !success && Interlocked.Read(ref _outOfMemoryTicks) >= started.Ticks)
                {
                    // Dopo una compattazione finita così Fuseki resta acceso ma non risponde più bene (sonda del 03/12/2026: un
                    // conteggio che prima rispondeva in mezzo secondo poi torna «Java heap space» o non torna): si riavvia.
                    // L'avvio toglie anche la cartella provvisoria della copia a metà.
                    _logger.LogWarning("[Fuseki] compattazione di '{Dataset}' fallita per memoria Java esaurita ({Heap} MB): riavvio Fuseki", dataset, HeapMegabytes);
                    await StopAsync();
                    await EnsureRunningAsync(ct);
                    throw new InvalidOperationException(UiText.Say(
                        $"La compattazione di '{dataset}' è fallita: Fuseki ha esaurito la memoria Java ({HeapMegabytes} MB). Le generazioni restano come sono, i dati non sono toccati e Fuseki è stato riavviato.",
                        $"Compacting '{dataset}' failed: Fuseki ran out of Java memory ({HeapMegabytes} MB). The generations stay as they are, the data is untouched and Fuseki has been restarted."));
                }
                if (finished && !success)
                    throw new InvalidOperationException(UiText.Say($"La compattazione di '{dataset}' è fallita dentro Fuseki ({stBody.Trim()}): le generazioni restano come sono.", $"Compacting '{dataset}' failed inside Fuseki ({stBody.Trim()}): the generations are left as they are."));
                if (finished) break;
                // la copia nuova non supera la generazione di partenza: se la misura la passa (file riservati in anticipo), vale il tetto
                if (progress != null && beforeMb > 0) progress(new FusekiCompactProgress(FusekiCompactProgress.Copying, Math.Min(Written(), beforeMb), beforeMb));
                await Task.Delay(500, ct);
            }
            var gens = Generations(DatasetDirectory(dataset));
            // Fuseki l'ha dichiarata riuscita: la generazione più alta è quella buona, e solo ora le vecchie si possono togliere
            if (gens.Count > 0)
                File.WriteAllLines(CompactedMarkerPath(DatasetDirectory(dataset)), new[]
                {
                    gens[^1].Name,
                    SizeMb(gens[^1]).ToString(System.Globalization.CultureInfo.InvariantCulture),
                    DateTime.UtcNow.ToString("o", System.Globalization.CultureInfo.InvariantCulture),
                });
            _logger.LogInformation("[Fuseki] dataset '{Dataset}' compattato in {Seconds:0.0} s: {Before} MB → {After} MB",
                dataset, (DateTime.UtcNow - started).TotalSeconds, beforeMb, gens.Count == 0 ? 0 : SizeMb(gens[^1]));
            // deleteOld non ce l'ha fatta (Windows: file ancora aperti): si spegne Fuseki, si cancellano, si riaccende
            if (gens.Count > 1)
            {
                progress?.Invoke(new FusekiCompactProgress(FusekiCompactProgress.RemovingOld, 0, 0));
                _logger.LogInformation("[Fuseki] {Count} generazioni vecchie di '{Dataset}' rimaste dopo la compattazione ({Mb} MB): riavvio Fuseki per toglierle",
                    gens.Count - 1, dataset, gens.Take(gens.Count - 1).Sum(SizeMb));
                await StopAsync();
                await EnsureRunningAsync(ct);
            }
        }

        private string ResolveJarOrThrow()
        {
            var jar = _options.JarPath;
            if (string.IsNullOrWhiteSpace(jar) || !File.Exists(jar))
                throw new FusekiUnavailableException(
                    UiText.Say($"Jar di Fuseki non trovato: '{jar}'. Fa parte del pacchetto di MdExplorer (Binaries/jena-fuseki-server.jar): reinstalla MdExplorer.",
                        $"Fuseki jar not found: '{jar}'. It is part of the MdExplorer package (Binaries/jena-fuseki-server.jar): reinstall MdExplorer."));
            return jar;
        }

        private JavaProbe ResolveJavaOrThrow()
        {
            var javaPath = _javaLocator.ResolveJavaPath();
            var probe = _javaLocator.Probe(javaPath);
            if (_options.SearchAlternativeJava && probe.IsRunnable && probe.Major != null && probe.Major < _options.MinimumJavaMajor)
            {
                // L'impostazione JavaPath può puntare a un Java vecchio messo per PlantUML (Windows, 11/10/2026: un JRE 8 di
                // un altro programma, con Temurin 21 in JAVA_HOME). Fuseki cerca un Java adatto fra i candidati di sistema e
                // lo DICE nel log: l'impostazione non si tocca, la corregge l'utente.
                var other = _javaLocator.FindBest(_options.MinimumJavaMajor);
                if (other != null)
                {
                    _logger.LogWarning("[Fuseki] 'JavaPath' punta a Java {Old} ({OldPath}); per Fuseki uso Java {New} in {NewPath}. Imposta 'JavaPath' su un Java {Min} per togliere questo avviso.",
                        probe.Major, javaPath, other.Major, other.Path, _options.MinimumJavaMajor);
                    return other;
                }
            }
            if (!probe.IsRunnable)
                throw new FusekiUnavailableException(
                    UiText.Say(
                        $"java non eseguibile ('{javaPath}': {probe.Error}). Fuseki (grafo del codice e memoria) richiede Java {_options.MinimumJavaMajor}: " +
                        "installa Temurin 21 (adoptium.net) oppure imposta il percorso in 'JavaPath'.",
                        $"java cannot be run ('{javaPath}': {probe.Error}). Fuseki (code graph and memory) needs Java {_options.MinimumJavaMajor}: " +
                        "install Temurin 21 (adoptium.net) or set the path in 'JavaPath'."));
            if (probe.Major == null)
                throw new FusekiUnavailableException(
                    UiText.Say($"Versione di java non leggibile da '{javaPath}' («{probe.Raw}»). Fuseki richiede Java {_options.MinimumJavaMajor}.",
                        $"Cannot read the java version from '{javaPath}' («{probe.Raw}»). Fuseki needs Java {_options.MinimumJavaMajor}."));
            if (probe.Major < _options.MinimumJavaMajor)
                throw new FusekiUnavailableException(
                    UiText.Say(
                        $"Java {probe.Major} trovato in '{javaPath}' («{probe.Raw}»): MdExplorer richiede Java {_options.MinimumJavaMajor} per Fuseki " +
                        "(grafo del codice e memoria degli agenti). Installa Temurin 21 (adoptium.net) oppure imposta 'JavaPath' su un Java 21.",
                        $"Java {probe.Major} found in '{javaPath}' («{probe.Raw}»): MdExplorer needs Java {_options.MinimumJavaMajor} for Fuseki " +
                        "(code graph and agent memory). Install Temurin 21 (adoptium.net) or set 'JavaPath' to a Java 21."));
            return probe;
        }

        private async Task WaitUntilHealthyAsync(string baseUri, Process proc, Stopwatch sinceStart, Func<long> lastOutputMs, Func<string> lastLine, CancellationToken ct)
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(2) };
            var pingUri = baseUri + "/$/ping";
            async Task<bool> Ping(CancellationToken token)
            {
                try { return (await http.GetAsync(pingUri, token)).IsSuccessStatusCode; }
                catch (HttpRequestException) { return false; /* non ancora su */ }
                catch (TaskCanceledException) when (!token.IsCancellationRequested) { return false; /* timeout del singolo ping */ }
            }
            await FusekiStartupWait.WaitAsync(sinceStart, Ping, () => proc.HasExited ? proc.ExitCode : null, lastOutputMs, lastLine,
                _options.StartupSilenceTimeout, _options.StartupMaxDuration, pingUri, ct);
        }

        // ------------------------------------------------------------------ il Fuseki rimasto

        private string OwnerPath => Path.Combine(_options.DataDirectory, OwnerFileName);

        /// <summary>
        /// Prima di avviare: se nella cartella dati c'è ancora il Fuseki di un servizio morto, lo si ferma (è nostro e non
        /// serve a nessuno); se è di un altro MdExplorer ancora vivo, non si tocca e lo si dice.
        /// </summary>
        private void StopLeftoverOrThrow()
        {
            if (!File.Exists(OwnerPath)) return;
            FusekiOwner owner;
            try { owner = System.Text.Json.JsonSerializer.Deserialize<FusekiOwner>(File.ReadAllText(OwnerPath)); }
            catch (Exception ex) when (ex is System.Text.Json.JsonException or IOException)
            {
                throw new FusekiUnavailableException(UiText.Say($"File del proprietario di Fuseki illeggibile: '{OwnerPath}' ({ex.Message}). Chiudi MdExplorer, cancella il file e riapri.", $"Cannot read Fuseki's owner file: '{OwnerPath}' ({ex.Message}). Close MdExplorer, delete the file and open it again."), ex);
            }
            if (owner == null || !IsAlive(owner.FusekiPid, owner.FusekiStartTicks, out var fuseki))
            {
                File.Delete(OwnerPath);   // il Fuseki di allora non c'è più: niente da fare
                return;
            }
            using (fuseki)
            {
                var me = Process.GetCurrentProcess();
                var ownerIsMe = owner.OwnerPid == me.Id && SameStart(me, owner.OwnerStartTicks);
                if (!ownerIsMe && IsAlive(owner.OwnerPid, owner.OwnerStartTicks, out var other))
                {
                    other.Dispose();
                    throw new FusekiUnavailableException(
                        UiText.Say($"Il database del grafo in '{_options.DataDirectory}' è usato da un altro MdExplorer in esecuzione (processo {owner.OwnerPid}, Fuseki {owner.FusekiPid}). Chiudi quell'istanza e riprova.",
                            $"The graph database in '{_options.DataDirectory}' is used by another running MdExplorer (process {owner.OwnerPid}, Fuseki {owner.FusekiPid}). Close that instance and try again."));
                }
                _logger.LogWarning("[Fuseki] trovato il Fuseki {Pid} di un servizio terminato (processo {Owner}) che tiene il database: lo fermo",
                    owner.FusekiPid, owner.OwnerPid);
                try { fuseki.Kill(entireProcessTree: true); } catch (InvalidOperationException) { /* è uscito da solo intanto */ }
                if (!fuseki.WaitForExit(10_000))
                    throw new FusekiUnavailableException(UiText.Say($"Il Fuseki rimasto (processo {owner.FusekiPid}) non si ferma: terminalo a mano e riprova.", $"The leftover Fuseki (process {owner.FusekiPid}) does not stop: end it by hand and try again."));
            }
            File.Delete(OwnerPath);
        }

        private void WriteOwner(Process proc)
        {
            var me = Process.GetCurrentProcess();
            var owner = new FusekiOwner
            {
                FusekiPid = proc.Id, FusekiStartTicks = proc.StartTime.ToUniversalTime().Ticks,
                OwnerPid = me.Id, OwnerStartTicks = me.StartTime.ToUniversalTime().Ticks,
            };
            // scrittura atomica: un servizio che muore a metà non lascia un file illeggibile
            var tmp = OwnerPath + ".tmp";
            File.WriteAllText(tmp, System.Text.Json.JsonSerializer.Serialize(owner));
            File.Move(tmp, OwnerPath, overwrite: true);
        }

        private void DeleteOwnerIfMine(Process p)
        {
            try
            {
                if (!File.Exists(OwnerPath)) return;
                var owner = System.Text.Json.JsonSerializer.Deserialize<FusekiOwner>(File.ReadAllText(OwnerPath));
                if (owner?.FusekiPid == p.Id) File.Delete(OwnerPath);
            }
            catch (Exception ex) when (ex is System.Text.Json.JsonException or IOException or InvalidOperationException)
            {
                _logger.LogWarning(ex, "[Fuseki] file del proprietario non tolto: {Path}", OwnerPath);
            }
        }

        /// <summary>Vivo E lo stesso processo (stessa ora di avvio): un PID riusato da un altro programma non conta.</summary>
        private static bool IsAlive(int pid, long startTicks, out Process process)
        {
            process = null;
            Process p;
            try { p = Process.GetProcessById(pid); }
            catch (ArgumentException) { return false; }
            try
            {
                if (!p.HasExited && SameStart(p, startTicks)) { process = p; return true; }
            }
            catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception or NotSupportedException) { }
            p.Dispose();
            return false;
        }

        private static bool SameStart(Process p, long startTicks)
            => Math.Abs(p.StartTime.ToUniversalTime().Ticks - startTicks) < TimeSpan.TicksPerSecond;

        private static int FreeLoopbackPort()
        {
            var listener = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0);
            listener.Start();
            var port = ((System.Net.IPEndPoint)listener.LocalEndpoint).Port;
            listener.Stop();
            return port;
        }

        private static string SafeExitCode(Process p)
        {
            try { return p.HasExited ? p.ExitCode.ToString() : "?"; } catch { return "?"; }
        }

        public async Task StopAsync()
        {
            await _gate.WaitAsync();
            try { StopCore(); }
            finally { _gate.Release(); }
        }

        private void StopCore()
        {
            var p = _process;
            _process = null;
            _baseUri = null;
            if (p == null) return;
            DeleteOwnerIfMine(p);
            try
            {
                if (!p.HasExited)
                {
                    _logger.LogInformation("[Fuseki] arresto");
                    p.Kill(entireProcessTree: true);
                    p.WaitForExit(5000);
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "[Fuseki] arresto non pulito");
            }
            finally
            {
                p.Dispose();
            }
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            StopCore();
            _gate.Dispose();
        }
    }

    /// <summary>
    /// Windows: un Job Object con KILL_ON_JOB_CLOSE. L'handle resta aperto per tutta la vita del servizio; quando il
    /// servizio muore, in qualunque modo, Windows chiude l'handle e termina i processi del job (Fuseki). Altrove non serve:
    /// il file del proprietario ferma l'orfano all'avvio successivo.
    /// </summary>
    internal static class WindowsKillOnCloseJob
    {
        private static readonly object Gate = new();
        private static IntPtr _job = IntPtr.Zero;

        public static void Assign(Process process, ILogger logger)
        {
            if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows)) return;
            lock (Gate)
            {
                if (_job == IntPtr.Zero)
                {
                    var job = CreateJobObject(IntPtr.Zero, null);
                    if (job == IntPtr.Zero) { logger.LogWarning("[Fuseki] CreateJobObject fallita (errore {Err}): Fuseki potrebbe sopravvivere al servizio", Marshal.GetLastWin32Error()); return; }
                    var info = new JOBOBJECT_EXTENDED_LIMIT_INFORMATION();
                    info.BasicLimitInformation.LimitFlags = JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE;
                    var size = Marshal.SizeOf<JOBOBJECT_EXTENDED_LIMIT_INFORMATION>();
                    var ptr = Marshal.AllocHGlobal(size);
                    try
                    {
                        Marshal.StructureToPtr(info, ptr, false);
                        if (!SetInformationJobObject(job, JobObjectExtendedLimitInformation, ptr, (uint)size))
                        {
                            logger.LogWarning("[Fuseki] SetInformationJobObject fallita (errore {Err}): Fuseki potrebbe sopravvivere al servizio", Marshal.GetLastWin32Error());
                            CloseHandle(job);
                            return;
                        }
                    }
                    finally { Marshal.FreeHGlobal(ptr); }
                    _job = job;
                }
                if (!AssignProcessToJobObject(_job, process.Handle))
                    logger.LogWarning("[Fuseki] AssignProcessToJobObject fallita (errore {Err}): Fuseki potrebbe sopravvivere al servizio", Marshal.GetLastWin32Error());
            }
        }

        private const int JobObjectExtendedLimitInformation = 9;
        private const uint JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE = 0x2000;

        [StructLayout(LayoutKind.Sequential)]
        private struct JOBOBJECT_BASIC_LIMIT_INFORMATION
        {
            public long PerProcessUserTimeLimit;
            public long PerJobUserTimeLimit;
            public uint LimitFlags;
            public UIntPtr MinimumWorkingSetSize;
            public UIntPtr MaximumWorkingSetSize;
            public uint ActiveProcessLimit;
            public UIntPtr Affinity;
            public uint PriorityClass;
            public uint SchedulingClass;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct IO_COUNTERS
        {
            public ulong ReadOperationCount, WriteOperationCount, OtherOperationCount, ReadTransferCount, WriteTransferCount, OtherTransferCount;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct JOBOBJECT_EXTENDED_LIMIT_INFORMATION
        {
            public JOBOBJECT_BASIC_LIMIT_INFORMATION BasicLimitInformation;
            public IO_COUNTERS IoInfo;
            public UIntPtr ProcessMemoryLimit;
            public UIntPtr JobMemoryLimit;
            public UIntPtr PeakProcessMemoryUsed;
            public UIntPtr PeakJobMemoryUsed;
        }

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern IntPtr CreateJobObject(IntPtr lpJobAttributes, string lpName);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool SetInformationJobObject(IntPtr hJob, int infoType, IntPtr lpJobObjectInfo, uint cbJobObjectInfoLength);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool AssignProcessToJobObject(IntPtr job, IntPtr process);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool CloseHandle(IntPtr handle);
    }
}
