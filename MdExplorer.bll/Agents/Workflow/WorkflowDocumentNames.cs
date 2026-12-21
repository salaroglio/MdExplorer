using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using MdExplorer.Features.Utilities;

namespace MdExplorer.Features.Agents.Workflow
{
    /// <summary>
    /// Il nome breve di un documento nei diagrammi del workflow (21/12/2026). Il percorso vero (cartelle profonde, nomi
    /// con id e timestamp lunghissimi) non si scrive nel riquadro: sta nel suggerimento del link. Il nome è il titolo del
    /// documento (<c>title:</c> del front matter o il primo <c># titolo</c>); senza titolo, il nome del file ripulito.
    /// </summary>
    public static class WorkflowDocumentNames
    {
        /// <summary>Oltre questa lunghezza il nome si tronca con «…».</summary>
        public const int MaxLength = 45;

        /// <summary>Quanto di un documento si legge per trovarne il titolo: il titolo sta in testa.</summary>
        private const int TitleWindow = 64 * 1024;

        // Date, timestamp e id numerici incollati al nome: «…_v0.7.0_TBA2026111614585820261118095629».
        private static readonly Regex LongDigits = new Regex(@"\d{8,}", RegexOptions.Compiled);
        private static readonly Regex Separators = new Regex(@"[_\-\s]+", RegexOptions.Compiled);

        /// <summary>
        /// Il nome breve di <paramref name="path"/> (dalla radice del progetto). <paramref name="titleOf"/> dà il titolo di
        /// un documento, o null; non si chiede per una famiglia di file (un nome con «*»), che non è un documento solo.
        /// </summary>
        public static string Of(string path, Func<string, string> titleOf = null)
        {
            var clean = Normalize(path);
            if (clean.Length == 0) return string.Empty;
            if (titleOf != null && !clean.Contains('*'))
            {
                var title = titleOf(clean);
                if (!string.IsNullOrWhiteSpace(title)) return Cut(title.Trim());
            }
            return Cut(FromFileName(clean));
        }

        /// <summary>Il percorso dalla radice, con «/»: quello che il suggerimento mostra e il link apre.</summary>
        public static string Normalize(string path) => (path ?? string.Empty).Replace('\\', '/').Trim().Trim('/');

        /// <summary>
        /// Il nome del file senza estensione, senza le cifre lunghe e con gli spazi al posto di «_» e «-»; «*» diventa «…».
        /// Se non resta niente (un nome di sole cifre), il nome del file com'è.
        /// </summary>
        internal static string FromFileName(string path)
        {
            var file = path.Substring(path.LastIndexOf('/') + 1);
            var dot = file.LastIndexOf('.');
            var name = dot > 0 ? file.Substring(0, dot) : file;
            var words = Separators.Split(LongDigits.Replace(name, string.Empty))
                .Select(w => w.Trim('.').Replace("*", "…"))
                .Where(w => w.Length > 0);
            var result = string.Join(" ", words);
            return result.Length > 0 ? result : file;
        }

        private static string Cut(string name) => name.Length <= MaxLength ? name : name.Substring(0, MaxLength - 1).TrimEnd() + "…";

        /// <summary>
        /// Il titolo dei documenti markdown di un progetto, letto dal disco: per <see cref="Of"/>. Null per un file che non
        /// c'è, che non è markdown o che non ha titolo.
        /// </summary>
        public static Func<string, string> TitlesFrom(string root) => path =>
        {
            if (string.IsNullOrWhiteSpace(root) || !path.EndsWith(".md", StringComparison.OrdinalIgnoreCase)) return null;
            var full = Path.Combine(root, path.Replace('/', Path.DirectorySeparatorChar));
            if (!File.Exists(full)) return null;
            using var reader = new StreamReader(full);
            var buffer = new char[TitleWindow];
            var read = reader.ReadBlock(buffer, 0, buffer.Length);
            return MarkdownTitleExtractor.ExtractTitle(new string(buffer, 0, read));
        };
    }
}
