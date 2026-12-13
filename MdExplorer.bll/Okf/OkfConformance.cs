using MdExplorer.Features.Services;
using MdExplorer.Features.Utilities;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using YamlDotNet.Core;
using YamlDotNet.RepresentationModel;

namespace MdExplorer.Features.Okf
{
    /// <summary>Lo stato di un documento rispetto a OKF: uno solo per documento.</summary>
    public enum OkfDocumentState
    {
        /// <summary>Metadati leggibili con <c>type</c> non vuoto.</summary>
        Conformant,
        /// <summary>Metadati leggibili, <c>type</c> assente o vuoto.</summary>
        MissingType,
        /// <summary>Il blocco c'è ma non è una mappa YAML valida, oppure non si chiude.</summary>
        UnreadableFrontMatter,
        /// <summary>Il file non inizia con un blocco fra <c>---</c>.</summary>
        NoFrontMatter,
    }

    public enum OkfFindingKind
    {
        /// <summary>Un <c>index.md</c> con metadati (in radice è ammessa la sola <c>okf_version</c>).</summary>
        IndexWithFrontMatter,
        /// <summary>Un <c>log.md</c> con metadati, o senza titoli <c>## AAAA-MM-GG</c>.</summary>
        LogOutOfFormat,
        /// <summary>Avviso: <c>status</c> con un valore diverso da draft, stable, deprecated. Non toglie la conformità.</summary>
        StatusOutsideVocabulary,
    }

    /// <summary>Un file dentro il confine del pacchetto: percorso dalla radice con '/' e testo.</summary>
    public sealed record OkfFile(string Path, string Text);

    public sealed class OkfDocumentResult
    {
        public string Path { get; init; }
        public OkfDocumentState State { get; init; }
        /// <summary>Il valore di <c>type</c>, quando c'è.</summary>
        public string Type { get; init; }
        /// <summary>Perché i metadati non si leggono; vuoto negli altri stati.</summary>
        public string Detail { get; init; }
    }

    public sealed class OkfFinding
    {
        public string Path { get; init; }
        public OkfFindingKind Kind { get; init; }
        public string Message { get; init; }
        /// <summary>Un avviso non toglie la conformità.</summary>
        public bool IsWarning => Kind == OkfFindingKind.StatusOutsideVocabulary;
    }

    public sealed class OkfConformanceReport
    {
        /// <summary>I documenti, cioè ogni <c>.md</c> che non è <c>index.md</c> né <c>log.md</c>.</summary>
        public IReadOnlyList<OkfDocumentResult> Documents { get; init; }
        public IReadOnlyList<OkfFinding> Findings { get; init; }

        public int Count(OkfDocumentState state) => Documents.Count(d => d.State == state);

        /// <summary>Le tre regole del §11 della specifica: tutti i documenti conformi e nessun nome riservato fuori formato.</summary>
        public bool IsConformant =>
            Documents.All(d => d.State == OkfDocumentState.Conformant) && Findings.All(f => f.IsWarning);
    }

    /// <summary>
    /// La verifica di conformità a OKF v0.2 (Open Knowledge Format, <c>okf/SPEC.md</c> del repository
    /// GoogleCloudPlatform/knowledge-catalog), di sola lettura. Controlla le tre regole del §11: ogni documento ha metadati
    /// YAML leggibili, con <c>type</c> non vuoto, e i nomi riservati <c>index.md</c> e <c>log.md</c> seguono il loro formato.
    /// I link rotti non si segnalano: la specifica li ammette.
    /// </summary>
    public static class OkfConformance
    {
        public const string IndexFile = "index.md";
        public const string LogFile = "log.md";
        public const string VersionKey = "okf_version";
        public static readonly IReadOnlyList<string> StatusValues = new[] { "draft", "stable", "deprecated" };

        private static readonly Regex DateHeading = new(@"^##[ \t]+\d{4}-\d{2}-\d{2}[ \t]*$", RegexOptions.Compiled | RegexOptions.Multiline);

        /// <summary>
        /// I file <c>.md</c> dentro il confine del pacchetto (D2 del piano): tutto il progetto, escluse le cartelle che
        /// iniziano con un punto e quelle che il progetto esclude. Una cartella esclusa non si attraversa.
        /// </summary>
        /// <param name="root">La radice del progetto, percorso assoluto.</param>
        /// <param name="isIgnoredFolder">Se il progetto esclude una cartella, dato il suo percorso assoluto.</param>
        /// <returns>Percorso dalla radice con '/' e testo, in ordine di percorso.</returns>
        public static IEnumerable<OkfFile> BundleFiles(string root, Func<string, bool> isIgnoredFolder)
        {
            var pending = new Stack<string>();
            pending.Push(root);
            var found = new List<string>();
            while (pending.Count > 0)
            {
                var folder = pending.Pop();
                found.AddRange(Directory.EnumerateFiles(folder, "*.md"));
                foreach (var child in Directory.EnumerateDirectories(folder))
                    if (!System.IO.Path.GetFileName(child).StartsWith('.') && !isIgnoredFolder(child))
                        pending.Push(child);
            }

            return found
                // "*.md" su Windows prende anche le estensioni che iniziano per .md (docs.md.directory).
                .Where(f => f.EndsWith(".md", StringComparison.OrdinalIgnoreCase))
                .Select(f => (Full: f, Relative: System.IO.Path.GetRelativePath(root, f).Replace('\\', '/')))
                .OrderBy(f => f.Relative, StringComparer.Ordinal)
                .Select(f => new OkfFile(f.Relative, File.ReadAllText(f.Full)));
        }

        public static OkfConformanceReport Check(IEnumerable<OkfFile> files)
        {
            var documents = new List<OkfDocumentResult>();
            var findings = new List<OkfFinding>();

            foreach (var file in files.Where(f => f.Path.EndsWith(".md", StringComparison.OrdinalIgnoreCase)))
            {
                var name = file.Path.Substring(file.Path.LastIndexOf('/') + 1);
                var front = FrontMatter.Read(file.Text);

                if (name.Equals(IndexFile, StringComparison.OrdinalIgnoreCase))
                    CheckIndex(file.Path, front, findings);
                else if (name.Equals(LogFile, StringComparison.OrdinalIgnoreCase))
                    CheckLog(file, front, findings);
                else
                    documents.Add(CheckDocument(file.Path, front, findings));
            }

            return new OkfConformanceReport { Documents = documents, Findings = findings };
        }

        private static OkfDocumentResult CheckDocument(string path, FrontMatter front, List<OkfFinding> findings)
        {
            if (!front.Present)
                return new OkfDocumentResult { Path = path, State = OkfDocumentState.NoFrontMatter };
            if (front.Error != null)
                return new OkfDocumentResult { Path = path, State = OkfDocumentState.UnreadableFrontMatter, Detail = front.Error };

            var status = front.Scalar("status");
            if (front.Has("status") && !StatusValues.Contains(status))
                findings.Add(new OkfFinding
                {
                    Path = path,
                    Kind = OkfFindingKind.StatusOutsideVocabulary,
                    Message = UiText.Say($"'status' vale «{status}»: OKF prevede draft, stable o deprecated.",
                        $"'status' is «{status}»: OKF expects draft, stable or deprecated."),
                });

            var type = front.Scalar("type");
            return string.IsNullOrWhiteSpace(type)
                ? new OkfDocumentResult { Path = path, State = OkfDocumentState.MissingType }
                : new OkfDocumentResult { Path = path, State = OkfDocumentState.Conformant, Type = type.Trim() };
        }

        private static void CheckIndex(string path, FrontMatter front, List<OkfFinding> findings)
        {
            if (!front.Present) return;
            var atRoot = !path.Contains('/');
            if (atRoot && front.Error == null && front.Keys.All(k => k == VersionKey)) return;

            findings.Add(new OkfFinding
            {
                Path = path,
                Kind = OkfFindingKind.IndexWithFrontMatter,
                Message = atRoot
                    ? UiText.Say($"index.md ha dei metadati: in radice OKF ammette solo '{VersionKey}'.",
                        $"index.md has front matter: at the root OKF allows only '{VersionKey}'.")
                    : UiText.Say("index.md ha dei metadati: OKF li ammette solo in quello in radice.",
                        "index.md has front matter: OKF allows it only in the one at the root."),
            });
        }

        private static void CheckLog(OkfFile file, FrontMatter front, List<OkfFinding> findings)
        {
            if (front.Present)
            {
                findings.Add(new OkfFinding
                {
                    Path = file.Path,
                    Kind = OkfFindingKind.LogOutOfFormat,
                    Message = UiText.Say("log.md ha dei metadati: OKF non li prevede.", "log.md has front matter: OKF does not expect it."),
                });
                return;
            }

            var code = MarkdownCodeRegions.Of(file.Text);
            var hasDate = DateHeading.Matches(file.Text ?? string.Empty).Any(m => !code.IsCode(m.Index));
            if (!hasDate)
                findings.Add(new OkfFinding
                {
                    Path = file.Path,
                    Kind = OkfFindingKind.LogOutOfFormat,
                    Message = UiText.Say("log.md non ha titoli di data nella forma '## AAAA-MM-GG'.",
                        "log.md has no date headings in the form '## YYYY-MM-DD'."),
                });
        }

        /// <summary>
        /// Il blocco di metadati come lo definisce OKF (§4): <c>---</c> da solo sulla prima riga, chiuso da un altro
        /// <c>---</c> da solo su una riga.
        /// </summary>
        private sealed class FrontMatter
        {
            private static readonly Regex Fence = new(@"^---[ \t]*$", RegexOptions.Compiled);

            public bool Present { get; private init; }
            /// <summary>Perché non si legge; null quando si legge.</summary>
            public string Error { get; private init; }
            private YamlMappingNode Root { get; init; }

            public IEnumerable<string> Keys =>
                Root?.Children.Keys.OfType<YamlScalarNode>().Select(k => k.Value) ?? Enumerable.Empty<string>();

            public bool Has(string key) => Keys.Contains(key);

            /// <summary>Il valore di una chiave quando è un testo; null se manca o è una lista o una mappa.</summary>
            public string Scalar(string key) =>
                Root != null && Root.Children.TryGetValue(new YamlScalarNode(key), out var node) && node is YamlScalarNode scalar
                    ? scalar.Value
                    : null;

            public static FrontMatter Read(string text)
            {
                var lines = (text ?? string.Empty).TrimStart('﻿').Replace("\r\n", "\n").Split('\n');
                if (!Fence.IsMatch(lines[0]))
                    return new FrontMatter { Present = false };

                var close = Array.FindIndex(lines, 1, l => Fence.IsMatch(l));
                if (close < 0)
                    return new FrontMatter
                    {
                        Present = true,
                        Error = UiText.Say("il blocco dei metadati non si chiude con '---'.", "the front matter block is not closed by '---'."),
                    };

                var yaml = string.Join("\n", lines.Skip(1).Take(close - 1));
                try
                {
                    var stream = new YamlStream();
                    stream.Load(new StringReader(yaml));
                    if (stream.Documents.Count == 0)
                        return new FrontMatter { Present = true };
                    if (stream.Documents[0].RootNode is YamlMappingNode mapping)
                        return new FrontMatter { Present = true, Root = mapping };
                    return new FrontMatter
                    {
                        Present = true,
                        Error = UiText.Say("i metadati non sono un elenco di chiavi e valori.", "the front matter is not a set of keys and values."),
                    };
                }
                catch (YamlException ex)
                {
                    // La riga è contata nel file: il blocco inizia alla riga 2.
                    var line = ex.Start.Line + 1;
                    var reason = ex.InnerException?.Message ?? ex.Message;
                    return new FrontMatter
                    {
                        Present = true,
                        Error = UiText.Say($"YAML non valido alla riga {line}: {reason}", $"invalid YAML at line {line}: {reason}"),
                    };
                }
            }
        }
    }
}
