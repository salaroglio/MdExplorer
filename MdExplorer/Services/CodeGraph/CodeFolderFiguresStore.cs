using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace MdExplorer.Services.CodeGraph
{
    /// <summary>I numeri di una cartella calcolati l'ultima volta: l'anteprima delle descrizioni e il peso nel database, ognuno con la sua data.</summary>
    public sealed class CodeFolderFigures
    {
        public CodeDocPreview Preview { get; set; }
        public string PreviewAt { get; set; }
        public CodeFolderWeightFigures Weight { get; set; }
        public string WeightAt { get; set; }
    }

    public sealed class CodeFolderWeightFigures
    {
        public long FolderTriples { get; set; }
        public long TotalTriples { get; set; }
        public long DatasetMb { get; set; }
        public long PreallocatedMb { get; set; }
        public double Share { get; set; }
        public double EstimatedMb { get; set; }
    }

    /// <summary>
    /// I numeri della finestra «Ambiente di sviluppo» che costano (03/12/2026): rileggere migliaia di file del grafo per
    /// l'anteprima, contare le triple a blocchi per il peso. Si calcolano a comando e qui resta l'ultimo valore con la data,
    /// su QUESTA macchina: un file per progetto nella cartella dati di MDE, come <see cref="CodeSeedStore"/>. È un dato
    /// ricavato: se manca, la finestra dice «non ancora calcolato».
    /// </summary>
    public static class CodeFolderFiguresStore
    {
        private static readonly JsonSerializerOptions Json = new() { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
        private static readonly object Gate = new();

        private static string FileOf(string projectPath)
        {
            var normalized = Path.GetFullPath(projectPath).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(normalized.ToLowerInvariant()))).Substring(0, 16).ToLowerInvariant();
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData, Environment.SpecialFolderOption.DoNotVerify), "MdExplorer", "code-figures", hash + ".json");
        }

        private static Dictionary<string, CodeFolderFigures> ReadAll(string projectPath)
        {
            var file = FileOf(projectPath);
            if (!File.Exists(file)) return new Dictionary<string, CodeFolderFigures>(StringComparer.Ordinal);
            return JsonSerializer.Deserialize<Dictionary<string, CodeFolderFigures>>(File.ReadAllText(file, Encoding.UTF8), Json)
                   ?? new Dictionary<string, CodeFolderFigures>(StringComparer.Ordinal);
        }

        public static CodeFolderFigures Get(string projectPath, string folder)
        {
            lock (Gate) return ReadAll(projectPath).TryGetValue(folder ?? string.Empty, out var f) ? f : null;
        }

        private static void Change(string projectPath, string folder, Action<CodeFolderFigures> change)
        {
            lock (Gate)
            {
                var all = ReadAll(projectPath);
                if (!all.TryGetValue(folder ?? string.Empty, out var f)) all[folder ?? string.Empty] = f = new CodeFolderFigures();
                change(f);
                var file = FileOf(projectPath);
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                File.WriteAllText(file, JsonSerializer.Serialize(all, Json), Encoding.UTF8);
            }
        }

        public static void SavePreview(string projectPath, string folder, CodeDocPreview preview, string at)
            => Change(projectPath, folder, f => { f.Preview = preview; f.PreviewAt = at; });

        public static void SaveWeight(string projectPath, string folder, CodeFolderWeightFigures weight, string at)
            => Change(projectPath, folder, f => { f.Weight = weight; f.WeightAt = at; });

        /// <summary>Qualche file del grafo della cartella è stato scritto dopo <paramref name="at"/>: i numeri di allora sono da ricalcolare.</summary>
        public static bool ChangedSince(string scriptsFolder, string at)
        {
            if (!DateTime.TryParse(at, null, System.Globalization.DateTimeStyles.RoundtripKind, out var when)) return true;
            if (!Directory.Exists(scriptsFolder)) return true;
            return new DirectoryInfo(scriptsFolder).EnumerateFiles("*", SearchOption.AllDirectories).Any(f => f.LastWriteTimeUtc > when.ToUniversalTime());
        }
    }
}
