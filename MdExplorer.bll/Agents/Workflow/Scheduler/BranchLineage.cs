using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using MdExplorer.Features.Services;

namespace MdExplorer.Features.Agents.Workflow.Scheduler
{
    /// <summary>
    /// Che cosa è un ramo creato da MDE: un ramo del giro, un ramo di progetto, o un ramo nuovo dalla title bar.
    /// </summary>
    public static class BranchKind
    {
        public const string Round = "giro";
        public const string Project = "progetto";
        public const string TitleBar = "title-bar";

        public static bool IsKnown(string kind) => kind is Round or Project or TitleBar;
    }

    /// <summary>
    /// L'origine di un ramo, registrata da MDE quando lo crea (sprint 2026-12-04-Ramo-Del-Workflow, F1): da quale ramo e da
    /// quale commit è nato, chi l'ha creato, quando, e che cosa è. È la parentela <b>certa</b> (D3): git non la ricorda.
    /// </summary>
    public class BranchOrigin
    {
        [JsonPropertyName("mde_branch")] public int Format { get; set; } = 1;
        [JsonPropertyName("branch")] public string Branch { get; set; }
        /// <summary>Il ramo da cui è nato. Null se è nato da un commit fuori da ogni ramo (HEAD staccato): allora conta <see cref="Commit"/>.</summary>
        [JsonPropertyName("from")] public string From { get; set; }
        /// <summary>Il commit da cui è nato, intero.</summary>
        [JsonPropertyName("commit")] public string Commit { get; set; }
        [JsonPropertyName("by")] public string By { get; set; }
        [JsonPropertyName("at")] public DateTime At { get; set; }
        /// <summary>Uno dei valori di <see cref="BranchKind"/>.</summary>
        [JsonPropertyName("kind")] public string Kind { get; set; }
        /// <summary>Il giro, per un ramo del giro o per un ramo di progetto nato da un giro.</summary>
        [JsonPropertyName("round")] public string Round { get; set; }
    }

    /// <summary>
    /// Il registro della parentela dei rami, accanto ai giri sul ramo <c>mde/giri</c>: un file per ramo in
    /// <c>.mde/rami/</c>. Un file ha un solo scrittore, il computer che ha creato il ramo (come i file dei giri, W16). Un
    /// ramo ricreato con lo stesso nome riscrive il suo file: conta l'ultima nascita. La lettura è a tolleranza zero: un
    /// file che non si capisce è un errore con il suo nome.
    /// </summary>
    public static class BranchLineage
    {
        public const string Folder = ".mde/rami";

        private static readonly JsonSerializerOptions Strict = new()
        {
            UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
            WriteIndented = true,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        };

        /// <summary>
        /// Il nome del file di un ramo: le lettere, le cifre, <c>.</c>, <c>_</c> e <c>-</c> restano; <c>/</c> diventa
        /// <c>~</c> (git non lo ammette in un nome di ramo, quindi non si confonde); ogni altro carattere diventa
        /// <c>%XX</c> in UTF-8. Così il nome vale su Windows, Linux e macOS, e da ogni nome si torna al ramo.
        /// </summary>
        public static string FileName(string branch)
        {
            if (string.IsNullOrWhiteSpace(branch))
                throw new ArgumentException(UiText.Say("Manca il nome del ramo.", "The branch name is missing."));
            var sb = new StringBuilder();
            foreach (var b in Encoding.UTF8.GetBytes(branch))
            {
                var c = (char)b;
                if (c == '/') sb.Append('~');
                else if (b < 0x80 && (char.IsLetterOrDigit(c) || c is '.' or '_' or '-')) sb.Append(c);
                else sb.Append('%').Append(b.ToString("X2"));
            }
            return sb + ".json";
        }

        /// <summary>Il percorso relativo alla radice del registro, con <c>/</c>: quello da dare a git.</summary>
        public static string RelativePath(string branch) => Folder + "/" + FileName(branch);

        /// <summary>Scrive l'origine di un ramo. Il ramo, il commit e il tipo sono obbligatori.</summary>
        public static void Write(string root, BranchOrigin origin)
        {
            if (origin == null) throw new ArgumentNullException(nameof(origin));
            if (string.IsNullOrWhiteSpace(origin.Commit))
                throw new ArgumentException(UiText.Say($"Manca il commit da cui nasce il ramo «{origin.Branch}».", $"The commit the branch «{origin.Branch}» starts from is missing."));
            if (!BranchKind.IsKnown(origin.Kind))
                throw new ArgumentException(UiText.Say($"«{origin.Kind}» non è un tipo di ramo di MDE.", $"«{origin.Kind}» is not an MDE branch kind."));
            var path = Path.Combine(root, RelativePath(origin.Branch).Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, JsonSerializer.Serialize(origin, Strict) + "\n");
        }

        /// <summary>Tutte le origini registrate, per nome del ramo. Un file che non si capisce, o il cui nome non è quello del suo ramo, è un errore.</summary>
        public static IReadOnlyDictionary<string, BranchOrigin> LoadAll(string root)
        {
            var folder = Path.Combine(root, Folder.Replace('/', Path.DirectorySeparatorChar));
            var result = new Dictionary<string, BranchOrigin>(StringComparer.Ordinal);
            if (!Directory.Exists(folder)) return result;
            foreach (var file in Directory.GetFiles(folder, "*.json").OrderBy(f => f, StringComparer.Ordinal))
            {
                BranchOrigin origin;
                try { origin = JsonSerializer.Deserialize<BranchOrigin>(File.ReadAllText(file), Strict); }
                catch (JsonException ex)
                {
                    throw new InvalidOperationException(UiText.Say($"Il registro dei rami non si legge: {Path.GetFileName(file)} ({ex.Message})",
                        $"The branch log cannot be read: {Path.GetFileName(file)} ({ex.Message})"));
                }
                if (origin?.Branch == null || FileName(origin.Branch) != Path.GetFileName(file))
                    throw new InvalidOperationException(UiText.Say($"Il registro dei rami non torna: {Path.GetFileName(file)} non è il file del ramo «{origin?.Branch}».",
                        $"The branch log does not add up: {Path.GetFileName(file)} is not the file of the branch «{origin?.Branch}»."));
                result[origin.Branch] = origin;
            }
            return result;
        }
    }
}
