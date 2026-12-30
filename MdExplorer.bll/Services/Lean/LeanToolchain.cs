using MdExplorer.Features.Services.CodeGraph;
using MdExplorer.Features.Services.CodeGraph.Grammars;
using Microsoft.Extensions.Logging;
using System;
using System.IO;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace MdExplorer.Features.Services.Lean
{
    /// <summary>
    /// Lean, che prova i giri possibili di un workflow (<c>MdeWorkflow.lean</c>): un add-on scaricato a richiesta, ridotto a
    /// ciò che serve (il compilatore e la libreria <c>Init</c>), preparato da <c>scripts/lean/pack-lean.sh</c>.
    /// </summary>
    public static class LeanToolchain
    {
        /// <summary>Cambiarla = add-on nuovo, e i test della libreria da rifare con quella versione.</summary>
        public const string Version = "4.37.1";
        /// <summary>In sviluppo e nei test: una cartella già pronta (<c>bin/</c> e <c>lib/lean/</c>) al posto dell'add-on.</summary>
        public const string HomeVariable = "MDE_LEAN_HOME";
        public const string MarkerFile = "lean.json";
        public const string ProbeLibrary = "lib/lean/Init.olean";

        public static string AddonId(string rid) => $"lean-{rid}";
        public static string Program(string rid) => rid.StartsWith("win", StringComparison.OrdinalIgnoreCase) ? "bin/lean.exe" : "bin/lean";
        /// <summary>Peso indicativo dello scaricamento, per la finestra.</summary>
        public const int ApproxDownloadMb = 190;
    }

    /// <summary>
    /// Dove sta Lean: <c>&lt;appData&gt;/lean/&lt;rid&gt;/&lt;versione&gt;/</c>, con il marcatore scritto per ultimo: come il compilatore
    /// C/C++, è lui a dire che l'installazione è completa.
    /// </summary>
    public sealed class LeanToolchainStore
    {
        private readonly string _root;
        private readonly Func<string> _variable;

        public LeanToolchainStore(string appDataPath) : this(appDataPath, () => Environment.GetEnvironmentVariable(LeanToolchain.HomeVariable)) { }

        /// <param name="variable">Come leggere <see cref="LeanToolchain.HomeVariable"/>: i test non toccano l'ambiente del processo.</param>
        public LeanToolchainStore(string appDataPath, Func<string> variable)
        {
            if (string.IsNullOrWhiteSpace(appDataPath)) throw new ArgumentException("appDataPath is required", nameof(appDataPath));
            _root = Path.Combine(appDataPath, "lean");
            _variable = variable ?? (() => null);
        }

        public string Rid { get; } = GrammarCatalog.CurrentRid();
        private string VariableHome => string.IsNullOrWhiteSpace(_variable()) ? null : _variable().Trim();
        private string DownloadHome => Path.Combine(_root, Rid, LeanToolchain.Version);
        private string MarkerPath => Path.Combine(DownloadHome, LeanToolchain.MarkerFile);
        public string Home => VariableHome ?? DownloadHome;
        public string Program => In(Home, LeanToolchain.Program(Rid));
        /// <summary>Dove nascono le cartelle provvisorie di una prova.</summary>
        public string RunFolder => Path.Combine(_root, "run");
        /// <summary>La cartella viene da <see cref="LeanToolchain.HomeVariable"/>: non è di MdExplorer, e non si toglie.</summary>
        public bool FromVariable => VariableHome != null;

        /// <summary>Che cosa manca perché Lean sia usabile; null = c'è tutto.</summary>
        public string Missing()
        {
            if (!FromVariable && !File.Exists(MarkerPath)) return UiText.Say("Lean non è scaricato su questo computer", "Lean is not downloaded on this computer");
            return MissingFile(Home) is { } file ? UiText.Say($"manca {file}", $"{file} is missing") : null;
        }

        public bool IsInstalled => Missing() == null;

        /// <summary>Installa lo zip dell'add-on: se manca qualcosa non resta niente.</summary>
        public void InstallFromZip(string zipPath, string version, string checksum)
        {
            if (!string.Equals(version, LeanToolchain.Version, StringComparison.Ordinal))
                throw new InvalidOperationException(UiText.Say(
                    $"L'add-on di Lean è della versione {version}, questo MdExplorer vuole la {LeanToolchain.Version}: non installato.",
                    $"The Lean add-on is version {version}, this MdExplorer needs {LeanToolchain.Version}: not installed."));
            AddonArchive.Extract(zipPath, DownloadHome);
            if (MissingFile(DownloadHome) is { } file)
            {
                Directory.Delete(DownloadHome, recursive: true);
                throw new InvalidOperationException(UiText.Say($"Lo zip di Lean non contiene {file}: non installato.", $"The Lean zip does not contain {file}: not installed."));
            }
            if (!OperatingSystem.IsWindows())
                File.SetUnixFileMode(In(DownloadHome, LeanToolchain.Program(Rid)), UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            File.WriteAllText(MarkerPath, JsonSerializer.Serialize(new { Version = version, Checksum = checksum, InstalledAt = DateTime.UtcNow.ToString("o") }));
        }

        /// <summary>Toglie l'add-on scaricato.</summary>
        public void Remove()
        {
            if (Directory.Exists(DownloadHome)) Directory.Delete(DownloadHome, recursive: true);
        }

        private string MissingFile(string home)
        {
            foreach (var file in new[] { LeanToolchain.Program(Rid), LeanToolchain.ProbeLibrary })
                if (!File.Exists(In(home, file))) return file;
            return null;
        }

        private static string In(string home, string relative) => Path.Combine(home, relative.Replace('/', Path.DirectorySeparatorChar));
    }

    /// <summary>Scarica Lean da mdexplorer.net con il contratto degli add-on (<see cref="AddonArchive"/>).</summary>
    public sealed class LeanToolchainDownloader
    {
        private readonly IHttpClientFactory _http;
        private readonly LeanToolchainStore _store;
        private readonly CodeGraphOptions _options;
        private readonly ILogger<LeanToolchainDownloader> _logger;
        private readonly SemaphoreSlim _one = new(1, 1);

        public LeanToolchainDownloader(IHttpClientFactory http, LeanToolchainStore store, CodeGraphOptions options, ILogger<LeanToolchainDownloader> logger)
        {
            _http = http; _store = store; _options = options; _logger = logger;
        }

        public async Task DownloadAsync(CancellationToken ct = default)
        {
            var baseUrl = (_options.GrammarApiUrl ?? string.Empty).TrimEnd('/');
            if (baseUrl.Length == 0) throw new InvalidOperationException(UiText.Say("MdExplorer:GrammarApiUrl non è configurato: impossibile determinare da dove scaricare Lean.", "MdExplorer:GrammarApiUrl is not configured: cannot tell where to download Lean from."));
            await _one.WaitAsync(ct);   // due finestre aperte: la seconda trova Lean già installato
            var tmp = Path.Combine(Path.GetTempPath(), "mde-lean", Guid.NewGuid().ToString("N"));
            try
            {
                if (_store.IsInstalled) return;
                Directory.CreateDirectory(tmp);
                var client = _http.CreateClient("MdExplorerGrammars");
                client.Timeout = TimeSpan.FromMinutes(30);
                var (manifest, zipPath) = await AddonArchive.FetchAsync(client, baseUrl, LeanToolchain.AddonId(_store.Rid), $"Lean per {_store.Rid}", $"Lean for {_store.Rid}", tmp, ct);
                _store.InstallFromZip(zipPath, manifest.Version, manifest.Checksum);
                _logger?.LogInformation("[Workflow] Lean {Version} installato in {Path}", manifest.Version, _store.Home);
            }
            finally
            {
                _one.Release();
                try { if (Directory.Exists(tmp)) Directory.Delete(tmp, true); } catch (IOException) { /* temporanei */ }
            }
        }
    }
}
