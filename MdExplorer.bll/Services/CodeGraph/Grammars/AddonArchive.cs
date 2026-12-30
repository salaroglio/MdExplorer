using MdExplorer.Features.Services;
using System;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace MdExplorer.Features.Services.CodeGraph.Grammars
{
    /// <summary>
    /// La parte comune di ogni add-on scaricato da mdexplorer.net (grammatiche tree-sitter, compilatore C/C++): manifest →
    /// zip → checksum. Chi chiama decide che cosa prendere dallo zip. Ogni passo che non torna è un'eccezione con il
    /// motivo: niente si installa a metà.
    /// </summary>
    public static class AddonArchive
    {
        /// <param name="whatIt">Che cosa si scarica, per i messaggi: «Grammatica 'java' per linux-x64».</param>
        /// <param name="tmpFolder">Cartella provvisoria già esistente: lo zip finisce lì, la pulisce chi chiama.</param>
        public static async Task<(AddonManifest Manifest, string ZipPath)> FetchAsync(HttpClient client, string baseUrl, string addonId,
            string whatIt, string whatEn, string tmpFolder, CancellationToken ct)
        {
            var manifestUrl = $"{baseUrl}/{addonId}/manifest";
            AddonManifest manifest;
            using (var res = await client.GetAsync(manifestUrl, ct))
            {
                if (!res.IsSuccessStatusCode)
                    throw new InvalidOperationException(UiText.Say($"{whatIt}: manifest non disponibile ({(int)res.StatusCode} {res.ReasonPhrase}) da {manifestUrl}", $"{whatEn}: manifest not available ({(int)res.StatusCode} {res.ReasonPhrase}) from {manifestUrl}"));
                manifest = JsonSerializer.Deserialize<AddonManifest>(await res.Content.ReadAsStringAsync(ct), new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
                           ?? throw new InvalidOperationException($"Manifest vuoto da {manifestUrl}");
            }
            if (string.IsNullOrWhiteSpace(manifest.DownloadUrl)) throw new InvalidOperationException(UiText.Say($"Il manifest di '{addonId}' non ha downloadUrl.", $"The manifest of '{addonId}' has no downloadUrl."));
            if (string.IsNullOrWhiteSpace(manifest.Checksum)) throw new InvalidOperationException(UiText.Say($"Il manifest di '{addonId}' non ha checksum: senza non si installa.", $"The manifest of '{addonId}' has no checksum: without it nothing is installed."));
            var downloadUrl = Uri.IsWellFormedUriString(manifest.DownloadUrl, UriKind.Absolute) ? manifest.DownloadUrl : $"{baseUrl}/{manifest.DownloadUrl.TrimStart('/')}";

            var zipPath = Path.Combine(tmpFolder, addonId + ".zip");
            using (var res = await client.GetAsync(downloadUrl, HttpCompletionOption.ResponseHeadersRead, ct))
            {
                if (!res.IsSuccessStatusCode)
                    throw new InvalidOperationException(UiText.Say($"Download di '{addonId}' fallito ({(int)res.StatusCode}) da {downloadUrl}", $"Download of '{addonId}' failed ({(int)res.StatusCode}) from {downloadUrl}"));
                await using var fs = File.Create(zipPath);
                await res.Content.CopyToAsync(fs, ct);
            }

            var actual = Sha256File(zipPath);
            if (!string.Equals(actual, manifest.Checksum, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException(UiText.Say($"Checksum di '{addonId}' non corrisponde: atteso {manifest.Checksum}, trovato {actual}. Non installo.", $"Checksum of '{addonId}' does not match: expected {manifest.Checksum}, found {actual}. Not installing."));
            return (manifest, zipPath);
        }

        /// <summary>
        /// Estrae lo zip nella cartella finale, svuotandola prima. Una voce che uscirebbe dalla cartella ferma tutto. Su Linux e
        /// macOS i file tengono i permessi scritti nello zip.
        /// </summary>
        public static void Extract(string zipPath, string home)
        {
            if (Directory.Exists(home)) Directory.Delete(home, recursive: true);
            Directory.CreateDirectory(home);
            var full = Path.GetFullPath(home) + Path.DirectorySeparatorChar;
            using var zip = System.IO.Compression.ZipFile.OpenRead(zipPath);
            foreach (var entry in zip.Entries)
            {
                if (entry.FullName.EndsWith("/", StringComparison.Ordinal)) continue;
                var target = Path.GetFullPath(Path.Combine(home, entry.FullName.Replace('/', Path.DirectorySeparatorChar)));
                if (!target.StartsWith(full, StringComparison.Ordinal))
                    throw new InvalidOperationException(UiText.Say($"Lo zip ha un percorso che esce dalla cartella: {entry.FullName}", $"The zip has a path leaving the folder: {entry.FullName}"));
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                System.IO.Compression.ZipFileExtensions.ExtractToFile(entry, target, overwrite: true);
            }
        }

        public static string Sha256File(string path)
        {
            using var sha = SHA256.Create();
            using var fs = File.OpenRead(path);
            return Convert.ToHexString(sha.ComputeHash(fs)).ToLowerInvariant();
        }
    }
}
