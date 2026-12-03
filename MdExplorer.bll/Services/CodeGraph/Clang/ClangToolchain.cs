using MdExplorer.Features.Services;
using MdExplorer.Features.Services.CodeGraph.Grammars;
using Microsoft.Extensions.Logging;
using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace MdExplorer.Features.Services.CodeGraph.Clang
{
    /// <summary>
    /// Il compilatore C/C++ del grafo del codice: Clang usato come libreria (libclang) tramite ClangSharp, l'equivalente di
    /// Roslyn per il C# (sprint 2026-12-03-Grafo-Del-Codice-C-Cpp). La parte gestita di ClangSharp sta nel pacchetto di
    /// MdExplorer (0,7 MB); le librerie native (284 MB su Linux) e le intestazioni interne di Clang (9 MB) no: sono un
    /// add-on scaricato a richiesta (D2), come le grammatiche.
    /// <para>
    /// Le intestazioni interne (<c>stddef.h</c>, <c>stdarg.h</c>, gli intrinseci…) NON sono nel NuGet di libclang e devono
    /// essere della stessa versione: senza, i tipi escono sbagliati e le chiamate non si risolvono (sonda del 03/12/2026:
    /// <c>const std::vector&lt;Shape*&gt;&amp;</c> letto come <c>const int &amp;</c>). Per questo «installato» vuol dire librerie E intestazioni.
    /// </para>
    /// </summary>
    public static class ClangToolchain
    {
        /// <summary>La versione di Clang: quella del pacchetto ClangSharp riferito dal progetto. Cambiarla = add-on nuovo.</summary>
        public const string Version = "23.1.5";
        /// <summary>In sviluppo e nei test: una cartella già pronta (librerie + <c>include/</c>) al posto dell'add-on scaricato.</summary>
        public const string HomeVariable = "MDE_CLANG_HOME";
        public const string IncludeFolder = "include";
        /// <summary>L'intestazione interna che prova la presenza della cartella giusta.</summary>
        public const string ProbeHeader = "stddef.h";
        public const string MarkerFile = "clang.json";

        public static string AddonId(string rid) => $"clang-{rid}";

        public static string LibClangFile(string rid) => Native(rid, "libclang");
        public static string LibClangSharpFile(string rid) => Native(rid, "libClangSharp");

        private static string Native(string rid, string name) =>
            rid.StartsWith("win", StringComparison.OrdinalIgnoreCase) ? name + ".dll"
            : rid.StartsWith("osx", StringComparison.OrdinalIgnoreCase) ? name + ".dylib"
            : name + ".so";

        /// <summary>Peso indicativo dello scaricamento, per la finestra (pacchetti NuGet 23.1.5 compressi più le intestazioni).</summary>
        public static int ApproxDownloadMb(string rid) => rid.StartsWith("win", StringComparison.OrdinalIgnoreCase) ? 40 : 85;
    }

    /// <summary>Il compilatore sul disco.</summary>
    public sealed class InstalledClang
    {
        public string Version { get; set; }
        public string Checksum { get; set; }
        public string InstalledAt { get; set; }
        public string Home { get; set; }
        /// <summary>Vero se la cartella viene da <see cref="ClangToolchain.HomeVariable"/> e non dall'add-on.</summary>
        public bool FromVariable { get; set; }
    }

    /// <summary>
    /// Dove sta il compilatore: <c>&lt;appData&gt;/clang/&lt;rid&gt;/&lt;versione&gt;/</c> con le due librerie, <c>include/</c> e il
    /// marcatore <c>clang.json</c> scritto PER ULTIMO. Si estrae direttamente nella cartella finale: su Windows rinominare
    /// una cartella appena riempita può essere negato dall'antivirus (visto il 28/09/2026), quindi è il marcatore a dire
    /// che l'installazione è completa, non il nome della cartella.
    /// </summary>
    public sealed class ClangToolchainStore
    {
        private readonly string _root;
        private readonly Func<string> _variable;

        public ClangToolchainStore(string appDataPath) : this(appDataPath, () => Environment.GetEnvironmentVariable(ClangToolchain.HomeVariable)) { }

        /// <param name="variable">Come leggere <see cref="ClangToolchain.HomeVariable"/>: i test non toccano l'ambiente del processo.</param>
        public ClangToolchainStore(string appDataPath, Func<string> variable)
        {
            if (string.IsNullOrWhiteSpace(appDataPath)) throw new ArgumentException("appDataPath is required", nameof(appDataPath));
            _root = Path.Combine(appDataPath, "clang");
            _variable = variable ?? (() => null);
        }

        public string Rid { get; } = GrammarCatalog.CurrentRid();
        private string VariableHome => string.IsNullOrWhiteSpace(_variable()) ? null : _variable().Trim();
        /// <summary>La cartella dell'add-on scaricato, anche quando è la variabile a comandare.</summary>
        public string DownloadHome => Path.Combine(_root, Rid, ClangToolchain.Version);
        public string Home => VariableHome ?? DownloadHome;
        public string LibClangPath => Path.Combine(Home, ClangToolchain.LibClangFile(Rid));
        public string LibClangSharpPath => Path.Combine(Home, ClangToolchain.LibClangSharpFile(Rid));
        /// <summary>La cartella da passare a Clang come <c>-resource-dir</c>: contiene <c>include/</c>.</summary>
        public string ResourceDir => Home;
        private string MarkerPath => Path.Combine(DownloadHome, ClangToolchain.MarkerFile);

        /// <summary>Che cosa manca perché il compilatore sia usabile; null = c'è tutto.</summary>
        public string Missing()
        {
            if (VariableHome == null && !File.Exists(MarkerPath)) return UiText.Say("compilatore C/C++ non scaricato", "C/C++ compiler not downloaded");
            foreach (var file in new[] { LibClangPath, LibClangSharpPath, Path.Combine(Home, ClangToolchain.IncludeFolder, ClangToolchain.ProbeHeader) })
                if (!File.Exists(file)) return UiText.Say($"manca {file}", $"{file} is missing");
            return null;
        }

        public bool IsInstalled => Missing() == null;

        public InstalledClang Installed()
        {
            if (!IsInstalled) return null;
            if (VariableHome != null) return new InstalledClang { Version = ClangToolchain.Version, Home = Home, FromVariable = true };
            try
            {
                var m = JsonSerializer.Deserialize<InstalledClang>(File.ReadAllText(MarkerPath));
                if (m != null) { m.Home = Home; return m; }
            }
            catch (JsonException) { /* marcatore rotto: i file ci sono lo stesso */ }
            return new InstalledClang { Version = ClangToolchain.Version, Home = Home };
        }

        /// <summary>
        /// Estrae lo zip dell'add-on nella cartella finale e scrive il marcatore per ultimo. Lo zip deve contenere le due
        /// librerie e <c>include/stddef.h</c>: se manca qualcosa niente resta installato.
        /// </summary>
        public InstalledClang InstallFromZip(string zipPath, string version, string checksum)
        {
            if (!string.Equals(version, ClangToolchain.Version, StringComparison.Ordinal))
                throw new InvalidOperationException(UiText.Say(
                    $"L'add-on del compilatore è della versione {version}, questo MdExplorer vuole la {ClangToolchain.Version}: non installato.",
                    $"The compiler add-on is version {version}, this MdExplorer needs {ClangToolchain.Version}: not installed."));
            var home = DownloadHome;
            if (Directory.Exists(home)) Directory.Delete(home, recursive: true);
            Directory.CreateDirectory(home);
            var full = Path.GetFullPath(home) + Path.DirectorySeparatorChar;
            using (var zip = ZipFile.OpenRead(zipPath))
            {
                foreach (var entry in zip.Entries)
                {
                    if (entry.FullName.EndsWith("/", StringComparison.Ordinal)) continue;
                    var target = Path.GetFullPath(Path.Combine(home, entry.FullName.Replace('/', Path.DirectorySeparatorChar)));
                    if (!target.StartsWith(full, StringComparison.Ordinal))
                        throw new InvalidOperationException(UiText.Say($"Lo zip del compilatore ha un percorso che esce dalla cartella: {entry.FullName}", $"The compiler zip has a path leaving the folder: {entry.FullName}"));
                    Directory.CreateDirectory(Path.GetDirectoryName(target));
                    entry.ExtractToFile(target, overwrite: true);
                }
            }
            var expected = new[] { ClangToolchain.LibClangFile(Rid), ClangToolchain.LibClangSharpFile(Rid), $"{ClangToolchain.IncludeFolder}/{ClangToolchain.ProbeHeader}" };
            var missing = expected.Where(f => !File.Exists(Path.Combine(home, f.Replace('/', Path.DirectorySeparatorChar)))).ToList();
            if (missing.Count > 0)
            {
                Directory.Delete(home, recursive: true);
                throw new InvalidOperationException(UiText.Say($"Lo zip del compilatore non contiene {string.Join(", ", missing)}: non installato.", $"The compiler zip does not contain {string.Join(", ", missing)}: not installed."));
            }
            var meta = new InstalledClang { Version = version, Checksum = checksum, InstalledAt = DateTime.UtcNow.ToString("o"), Home = home };
            File.WriteAllText(MarkerPath, JsonSerializer.Serialize(new { meta.Version, meta.Checksum, meta.InstalledAt }));
            return meta;
        }

        /// <summary>Toglie l'add-on scaricato. Una cartella indicata dalla variabile non è di MdExplorer e non si tocca.</summary>
        public void Remove()
        {
            if (Directory.Exists(DownloadHome)) Directory.Delete(DownloadHome, recursive: true);
        }
    }

    public interface IClangToolchainDownloader
    {
        Task<InstalledClang> DownloadAsync(CancellationToken ct = default);
    }

    /// <summary>Scarica il compilatore da mdexplorer.net con il contratto degli add-on (<see cref="AddonArchive"/>).</summary>
    public sealed class ClangToolchainDownloader : IClangToolchainDownloader
    {
        private readonly IHttpClientFactory _http;
        private readonly ClangToolchainStore _store;
        private readonly CodeGraphOptions _options;
        private readonly ILogger<ClangToolchainDownloader> _logger;

        public ClangToolchainDownloader(IHttpClientFactory http, ClangToolchainStore store, CodeGraphOptions options, ILogger<ClangToolchainDownloader> logger)
        {
            _http = http; _store = store; _options = options; _logger = logger;
        }

        public async Task<InstalledClang> DownloadAsync(CancellationToken ct = default)
        {
            var addonId = ClangToolchain.AddonId(_store.Rid);
            var baseUrl = (_options.GrammarApiUrl ?? string.Empty).TrimEnd('/');
            if (baseUrl.Length == 0) throw new InvalidOperationException(UiText.Say("MdExplorer:GrammarApiUrl non è configurato: impossibile determinare da dove scaricare il compilatore C/C++.", "MdExplorer:GrammarApiUrl is not configured: cannot determine where to download the C/C++ compiler from."));
            var client = _http.CreateClient("MdExplorerGrammars");
            client.Timeout = TimeSpan.FromMinutes(30);

            var tmp = Path.Combine(Path.GetTempPath(), "mde-clang", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tmp);
            try
            {
                var (manifest, zipPath) = await AddonArchive.FetchAsync(client, baseUrl, addonId,
                    $"Compilatore C/C++ per {_store.Rid}", $"C/C++ compiler for {_store.Rid}", tmp, ct);
                var installed = _store.InstallFromZip(zipPath, manifest.Version, manifest.Checksum);
                _logger?.LogInformation("[CodeGraph] compilatore C/C++ (Clang {Version}) installato in {Path}", manifest.Version, installed.Home);
                return installed;
            }
            finally
            {
                try { Directory.Delete(tmp, true); } catch { /* temporanei */ }
            }
        }
    }

    /// <summary>
    /// Fa trovare a ClangSharp le librerie native nella cartella del compilatore. Il risolutore si registra una volta sola
    /// per processo; la cartella si rilegge a ogni richiesta, ma una libreria già caricata resta quella (il runtime non
    /// la ricarica): cambiare cartella vale dal riavvio.
    /// </summary>
    public static class ClangNative
    {
        private static readonly object Gate = new();
        private static ClangToolchainStore _store;

        public static void Use(ClangToolchainStore store)
        {
            lock (Gate)
            {
                var first = _store == null;
                _store = store;
                if (first) ClangSharp.Interop.clang.ResolveLibrary += Resolve;
            }
        }

        private static IntPtr Resolve(string name, System.Reflection.Assembly assembly, DllImportSearchPath? searchPath)
        {
            var store = _store;
            if (store == null) return IntPtr.Zero;
            var file = string.Equals(name, "libclang", StringComparison.OrdinalIgnoreCase) || string.Equals(name, "clang", StringComparison.OrdinalIgnoreCase) ? store.LibClangPath
                : string.Equals(name, "libClangSharp", StringComparison.OrdinalIgnoreCase) || string.Equals(name, "ClangSharp", StringComparison.OrdinalIgnoreCase) ? store.LibClangSharpPath
                : null;
            return file != null && File.Exists(file) ? NativeLibrary.Load(file) : IntPtr.Zero;
        }
    }
}
