using MdExplorer.Features.Services;
using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;

namespace MdExplorer.Features.Services.CodeGraph.Grammars
{
    /// <summary>Le impostazioni del grafo del codice che arrivano da appsettings (sezione <c>MdExplorer</c>).</summary>
    public sealed class CodeGraphOptions
    {
        /// <summary>Base dell'API degli add-on: <c>{GrammarApiUrl}/grammar-&lt;id&gt;-&lt;rid&gt;/manifest</c>.</summary>
        public string GrammarApiUrl { get; set; } = "https://mdexplorer.net/api/addons";
    }

    /// <summary>Il manifest di un add-on, lo stesso contratto di <c>addon-downloader.js</c> in Electron.</summary>
    public sealed class AddonManifest
    {
        public string Name { get; set; }
        public string Version { get; set; }
        public string MinAppVersion { get; set; }
        public string DownloadUrl { get; set; }
        public long Size { get; set; }
        /// <summary>SHA-256 esadecimale dello zip.</summary>
        public string Checksum { get; set; }
        public string ReleaseNotes { get; set; }
    }

    public interface IGrammarDownloader
    {
        Task<InstalledGrammar> DownloadAsync(string grammarId, CancellationToken ct = default);
    }

    /// <summary>
    /// Scarica una grammatica da mdexplorer.net (D8): manifest → zip → checksum → estrazione del solo file atteso →
    /// store. Ogni passo che non torna è un'eccezione con il motivo: una grammatica a metà non si installa.
    /// </summary>
    public sealed class GrammarDownloader : IGrammarDownloader
    {
        private readonly IHttpClientFactory _http;
        private readonly GrammarStore _store;
        private readonly CodeGraphOptions _options;
        private readonly ILogger<GrammarDownloader> _logger;

        public GrammarDownloader(IHttpClientFactory http, GrammarStore store, CodeGraphOptions options, ILogger<GrammarDownloader> logger)
        {
            _http = http; _store = store; _options = options; _logger = logger;
        }

        public async Task<InstalledGrammar> DownloadAsync(string grammarId, CancellationToken ct = default)
        {
            var g = GrammarCatalog.Require(grammarId);
            var addonId = g.AddonId(_store.Rid);
            var baseUrl = (_options.GrammarApiUrl ?? string.Empty).TrimEnd('/');
            if (baseUrl.Length == 0) throw new InvalidOperationException(UiText.Say("MdExplorer:GrammarApiUrl non è configurato: impossibile determinare da dove scaricare le grammatiche.", "MdExplorer:GrammarApiUrl is not configured: I do not know where to download the grammars from."));
            var client = _http.CreateClient("MdExplorerGrammars");
            client.Timeout = TimeSpan.FromMinutes(5);

            var tmp = Path.Combine(Path.GetTempPath(), "mde-grammars", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tmp);
            try
            {
                var (manifest, zipPath) = await AddonArchive.FetchAsync(client, baseUrl, addonId,
                    $"Grammatica '{g.Id}' per {_store.Rid}", $"Grammar '{g.Id}' for {_store.Rid}", tmp, ct);

                var expectedName = g.FileName(_store.Rid);
                string extracted = null;
                using (var zip = ZipFile.OpenRead(zipPath))
                {
                    var entry = zip.Entries.FirstOrDefault(e => string.Equals(Path.GetFileName(e.FullName), expectedName, StringComparison.OrdinalIgnoreCase));
                    if (entry == null)
                        throw new InvalidOperationException(UiText.Say($"Lo zip di '{addonId}' non contiene '{expectedName}' (contiene: {string.Join(", ", zip.Entries.Select(e => e.FullName))}).", $"The zip of '{addonId}' does not contain '{expectedName}' (it contains: {string.Join(", ", zip.Entries.Select(e => e.FullName))})."));
                    extracted = Path.Combine(tmp, expectedName);
                    entry.ExtractToFile(extracted, overwrite: true);
                }

                var installed = _store.Install(g, extracted, manifest.Version, manifest.Checksum);
                _logger?.LogInformation("[CodeGraph] grammatica '{Id}' {Version} installata in {Path}", g.Id, manifest.Version, installed.Path);
                return installed;
            }
            finally
            {
                try { Directory.Delete(tmp, true); } catch { /* temporanei */ }
            }
        }
    }
}
