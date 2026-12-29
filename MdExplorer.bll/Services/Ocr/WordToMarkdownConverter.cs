using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace MdExplorer.Features.Services.Ocr
{
    /// <summary>Esito della conversione di un Word: il markdown e ciò che il convertitore non ha capito.</summary>
    public class WordToMarkdownResult
    {
        public string Markdown { get; set; }
        public List<string> Warnings { get; set; } = new List<string>();
        public int Images { get; set; }

        /// <summary>Gli allegati incorporati nel Word usciti come file accanto alle immagini.</summary>
        public int Attachments { get; set; }

        /// <summary>Quegli allegati, uno per uno, con il collegamento che il markdown porta al loro posto.</summary>
        public IReadOnlyList<WordAttachmentFile> AttachmentFiles { get; set; } = new List<WordAttachmentFile>();
    }

    /// <summary>
    /// Word → markdown senza OCR: in un .docx il testo c'è già, leggerlo è esatto.
    /// <para>
    /// Due tappe, le stesse di MarkItDown di Microsoft: Mammoth porta il documento in HTML seguendo
    /// gli stili (Titolo 1 → h1, elenchi, tabelle), ReverseMarkdown porta l'HTML in markdown. Le
    /// immagini escono come file nella cartella indicata, non come dati dentro il markdown; gli allegati
    /// incorporati (PDF, Excel, altri Word) pure, con un collegamento al posto dell'icona. L'indice
    /// e i rimandi interni restano attivi: puntano alle ancore dei titoli.
    /// </para>
    /// </summary>
    public static class WordToMarkdownConverter
    {
        /// <param name="docxPath">Il documento Word.</param>
        /// <param name="imagesDirectory">Dove scrivere le immagini del documento; creata solo se ce ne sono.</param>
        /// <param name="imagesLinkPrefix">Come il markdown indirizza quella cartella (termina senza «/»).</param>
        public static WordToMarkdownResult Convert(string docxPath, string imagesDirectory, string imagesLinkPrefix)
        {
            return Convert(docxPath, imagesDirectory, imagesLinkPrefix, MetafileToPng.Convert);
        }

        /// <param name="metafileToPng">Chi rende un EMF/WMF come PNG (byte, estensione, file da scrivere): null se ci è riuscito, altrimenti perché no.</param>
        internal static WordToMarkdownResult Convert(string docxPath, string imagesDirectory, string imagesLinkPrefix,
            Func<byte[], string, string, string> metafileToPng)
        {
            if (!File.Exists(docxPath))
            {
                throw new FileNotFoundException(
                    UiText.Say($"Il documento Word non c'è: {docxPath}", $"The Word document does not exist: {docxPath}"), docxPath);
            }

            var result = new WordToMarkdownResult();
            var links = new WordLinkRepair(result.Warnings);
            var metafilesLeft = 0;
            string whyMetafilesLeft = null;
            var converter = new Mammoth.DocumentConverter().AddStyleMap(WordLinkRepair.StyleMap).ImageConverter(image =>
            {
                result.Images++;
                byte[] bytes;
                using (var source = image.GetStream())
                using (var buffer = new MemoryStream())
                {
                    source.CopyTo(buffer);
                    bytes = buffer.ToArray();
                }
                var fileName = OfficeImageFile.Write(bytes, image.ContentType, imagesDirectory, result.Images, metafileToPng, out var whyNot);
                if (whyNot != null)
                {
                    metafilesLeft++;
                    whyMetafilesLeft = whyNot;
                }
                var attributes = new Dictionary<string, string> { ["src"] = imagesLinkPrefix + "/" + fileName };
                if (!string.IsNullOrEmpty(image.AltText))
                {
                    // Su una riga sola: il testo alternativo che Word genera da solo va a capo, e in markdown un'immagine
                    // con il testo su più righe non la riconosce nessuno (nemmeno Mark, che non la descriveva).
                    attributes["alt"] = System.Text.RegularExpressions.Regex.Replace(image.AltText.Trim(), @"\s+", " ");
                }
                return attributes;
            });

            // Due passate sul docx prima di Mammoth, ognuna su una copia: la numerazione che lo fa cadere
            // (WordNumberingRepair) e gli allegati incorporati, che escono come file (WordAttachments).
            var attachments = new WordAttachments();
            Mammoth.IResult<string> html;
            using (var repaired = WordNumberingRepair.RepairedCopy(docxPath))
            using (var original = repaired == null ? File.OpenRead(docxPath) : null)
            using (var withoutAttachments = attachments.Extract((Stream)repaired ?? original, imagesDirectory, imagesLinkPrefix, result.Warnings))
            {
                if (withoutAttachments != null)
                {
                    html = converter.ConvertToHtml(withoutAttachments);
                }
                else if (repaired != null)
                {
                    repaired.Position = 0;
                    html = converter.ConvertToHtml(repaired);
                }
                else
                {
                    html = converter.ConvertToHtml(docxPath);
                }
            }
            result.Attachments = attachments.Count;
            result.AttachmentFiles = attachments.Files;
            // Mammoth ne scrive uno per stile e uno per ogni elemento che non conosce, in inglese: gli stili diventano una riga
            // sola, gli elementi (bordi, posizioni) non riguardano il testo. Di EMF e WMF risponde l'avviso qui sotto.
            var plainStyles = html.Warnings.Select(warning => PlainStyle.Match(warning)).Where(match => match.Success)
                .Select(match => match.Groups["name"].Value).Where(name => !PlainByNature.Contains(name.Replace(" ", string.Empty))).Distinct().ToList();
            if (plainStyles.Count > 0)
            {
                result.Warnings.Add(UiText.Say(
                    $"Stili di Word senza un corrispondente, resi come testo normale: {string.Join(", ", plainStyles)}.",
                    $"Word styles without an equivalent, rendered as plain text: {string.Join(", ", plainStyles)}."));
            }
            foreach (var warning in html.Warnings)
            {
                if (!PlainStyle.IsMatch(warning)
                    && !warning.StartsWith("An unrecognised element was ignored", StringComparison.OrdinalIgnoreCase)
                    && warning.IndexOf("unlikely to display in web browsers", StringComparison.OrdinalIgnoreCase) < 0)
                {
                    result.Warnings.Add(warning);
                }
            }
            if (metafilesLeft > 0)
            {
                result.Warnings.Add(UiText.Say(
                    $"{metafilesLeft} immagini in formato EMF o WMF sono rimaste in quel formato, che nella pagina non si vede: {whyMetafilesLeft}.",
                    $"{metafilesLeft} images in EMF or WMF format stayed in that format, which a page cannot show: {whyMetafilesLeft}."));
            }

            // Segnalibri e indice: i rimandi di Word vanno portati sulle ancore dei titoli (WordLinkRepair).
            // Prima le tabelle che in markdown non reggono (WordTableCards): i titoli delle schede sono titoli come gli altri.
            var cleanHtml = links.PrepareHtml(WordTableCards.Apply(html.Value, result.Warnings));
            var markdown = new ReverseMarkdown.Converter(new ReverseMarkdown.Config
            {
                GithubFlavored = true,
                RemoveComments = true
            }).Convert(cleanHtml);

            result.Markdown = ColonBeforeEmphasis(attachments.FinishMarkdown(links.FinishMarkdown(markdown.Replace("\r\n", "\n")))).Trim() + "\n";
            WarnAboutMissingWords(docxPath, result);
            return result;
        }

        // Gli stili di Word che sono testo normale già di loro: dirlo non serve a nessuno.
        private static readonly HashSet<string> PlainByNature = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            { "BodyText", "TextBody", "ListParagraph", "NoSpacing", "TableContents", "TableGrid", "Normal(Web)", "NormalTable", "Caption", "Default" };

        private static readonly System.Text.RegularExpressions.Regex PlainStyle =
            new System.Text.RegularExpressions.Regex(@"^Unrecognised (paragraph|run|table) style: '?(?<name>.*?)'? \(Style ID");

        private static readonly System.Text.RegularExpressions.Regex Words = new System.Text.RegularExpressions.Regex(@"[^\W\d_]{3,}");

        /// <summary>
        /// Una conversione che perde testo non dà errori: si contano le parole del Word e quelle del markdown, e se ne mancano
        /// troppe lo si dice. Poche in meno sono normali (le voci che l'indice ripeteva, una casella di testo).
        /// </summary>
        private static void WarnAboutMissingWords(string docxPath, WordToMarkdownResult result)
        {
            System.Xml.Linq.XNamespace w = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";
            System.Xml.Linq.XNamespace compatibility = "http://schemas.openxmlformats.org/markup-compatibility/2006";
            var left = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var total = 0;
            using (var zip = System.IO.Compression.ZipFile.OpenRead(docxPath))
            {
                var entry = zip.GetEntry("word/document.xml");
                if (entry == null)
                {
                    return;   // un docx con il testo altrove: Mammoth l'ha letto, qui non c'è un conto da fare
                }
                using (var source = entry.Open())
                {
                    // Per paragrafo: Word spezza una parola fra più pezzi di testo.
                    foreach (var paragraph in System.Xml.Linq.XDocument.Load(source).Descendants(w + "p"))
                    {
                        var text = string.Concat(paragraph.Descendants()
                            .Where(e => (e.Name == w + "t" || e.Name == w + "tab" || e.Name == w + "br")
                                && e.Ancestors(w + "p").First() == paragraph && !e.Ancestors(compatibility + "Fallback").Any())
                            .Select(e => e.Name == w + "t" ? e.Value : " "));
                        foreach (System.Text.RegularExpressions.Match word in Words.Matches(text))
                        {
                            left[word.Value] = left.TryGetValue(word.Value, out var count) ? count + 1 : 1;
                            total++;
                        }
                    }
                }
            }
            foreach (System.Text.RegularExpressions.Match word in Words.Matches(result.Markdown.Replace("\\", string.Empty).Replace("*", string.Empty)))
            {
                if (left.TryGetValue(word.Value, out var count)) left[word.Value] = count - 1;
            }
            var missing = left.Values.Where(count => count > 0).Sum();
            if (missing > 20 && missing * 20 > total)
            {
                result.Warnings.Add(UiText.Say(
                    $"Nel markdown mancano circa {missing} parole su {total} del Word: confrontalo con l'originale.",
                    $"The markdown lacks about {missing} of the {total} words of the Word document: compare it with the original."));
            }
        }

        private static readonly System.Text.RegularExpressions.Regex ColonThenAsterisks =
            new System.Text.RegularExpressions.Regex(@"(?<=^|[ \t]):(?<marks>\*+)", System.Text.RegularExpressions.RegexOptions.Multiline);

        /// <summary>
        /// «:*» dopo uno spazio o a inizio riga per Markdig è una faccina (😗), e il grassetto che seguiva resta con gli
        /// asterischi a vista: «Stato :**aperto**». Dove gli asterischi APRONO l'enfasi basta uno spazio (« : **aperto**»,
        /// utente 18/11/2026); dove la CHIUDONO («**Stato :** aperto») uno spazio la romperebbe, e allora si protegge il
        /// due punti («\:»), che nella pagina resta un due punti. Fuori dal codice, per posizione.
        /// </summary>
        internal static string ColonBeforeEmphasis(string markdown)
        {
            var code = MdExplorer.Features.Utilities.MarkdownCodeRegions.Of(markdown);
            return ColonThenAsterisks.Replace(markdown, match =>
            {
                if (code.IsCode(match.Index))
                {
                    return match.Value;
                }
                var after = match.Index + match.Length;
                var opens = after < markdown.Length && !char.IsWhiteSpace(markdown[after]);
                return opens ? ": " + match.Groups["marks"].Value : "\\:" + match.Groups["marks"].Value;
            });
        }
    }
}
