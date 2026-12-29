using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using DocumentFormat.OpenXml.Packaging;

namespace MdExplorer.Features.Services.Ocr
{
    /// <summary>
    /// Un Excel (.xlsx, .xlsm) in markdown, senza AI: ogni foglio visibile è un capitolo. Fino a <see cref="MaxRows"/> righe e
    /// <see cref="MaxColumns"/> colonne la tabella è nel documento; oltre, tutte le righe vanno in un CSV e nel documento ne
    /// restano le prime <see cref="PreviewRows"/>. Titoli e note sopra la tabella diventano testo, se si riconoscono con certezza.
    /// <para>
    /// Le immagini di un foglio stanno sotto la sua tabella. Quello che in una tabella markdown non c'è non viene portato:
    /// i grafici (si dice che c'erano), i colori, le celle unite (il valore resta nella prima cella).
    /// </para>
    /// </summary>
    public static class ExcelToMarkdown
    {
        public const int MaxRows = 500;
        public const int MaxColumns = 40;
        public const int PreviewRows = 20;

        /// <param name="assets">La cartella delle immagini e dei CSV; creata solo se servono.</param>
        /// <param name="baseName">Il nome del markdown, senza estensione: lo portano immagini e CSV.</param>
        /// <param name="link">Da un percorso completo a come lo scrive un collegamento del progetto.</param>
        public static string Convert(string xlsxPath, string title, string assets, string baseName, Func<string, string> link,
            List<string> warnings, Func<byte[], string, string, string> metafileToPng)
        {
            var images = 0;
            var imagesDirectory = Path.Combine(assets, baseName + "_img");
            var markdown = new StringBuilder("# " + OneLine(title) + "\n");
            using (var workbook = new ExcelWorkbook(xlsxPath))
            {
                var written = 0;
                foreach (var reference in workbook.Sheets.Where(sheet => !sheet.Hidden))
                {
                    var sheet = workbook.Load(reference);
                    var drawings = Drawings(reference.Part, sheet.Name, warnings, imagesDirectory, link(imagesDirectory), metafileToPng, ref images);
                    if (sheet.Empty && drawings.Length == 0)
                    {
                        continue;
                    }
                    written++;
                    markdown.Append("\n## ").Append(sheet.Name).Append("\n\n");
                    if (!sheet.Empty)
                    {
                        AppendCells(markdown, sheet, assets, baseName, link);
                        if (drawings.Length > 0) markdown.Append('\n');
                    }
                    markdown.Append(drawings);
                }

                if (written == 0)
                {
                    markdown.Append('\n').Append(UiText.Say("_Il file Excel non ha celle piene._", "_The Excel file has no filled cells._")).Append('\n');
                }
                var hidden = workbook.Sheets.Count(sheet => sheet.Hidden);
                if (hidden > 0)
                {
                    warnings.Add(UiText.Say(
                        $"L'Excel «{OneLine(title)}» ha {hidden} fogli nascosti: non sono stati convertiti.",
                        $"The Excel file \"{OneLine(title)}\" has {hidden} hidden sheets: they were not converted."));
                }
            }
            return markdown.ToString();
        }

        private static void AppendCells(StringBuilder markdown, ExcelSheet sheet, string assets, string baseName, Func<string, string> link)
        {
            var profile = sheet.Examine();
            var all = profile.Region;
            var exported = new List<ExcelRegion>();
            foreach (var number in profile.NoteRows)
            {
                var row = new ExcelRegion(number, number, all.FirstColumn, all.LastColumn);
                markdown.Append(Paragraph(sheet.Read(row).Single().Cells.Single().Text)).Append("\n\n");
                exported.Add(row);
            }

            var data = all;
            if (profile.HeaderRow != null)
            {
                var below = sheet.Read(new ExcelRegion(profile.HeaderRow.Value, all.LastRow, all.FirstColumn, all.LastColumn)).First().Cells;
                data = new ExcelRegion(profile.HeaderRow.Value, all.LastRow, below[0].Column, below[below.Length - 1].Column);
            }
            exported.Add(data);
            var missing = sheet.Missing(exported);
            if (missing > 0)
            {
                throw new InvalidOperationException($"{missing} filled cells of the sheet \"{sheet.Name}\" would be left out of the conversion");
            }

            var rows = profile.FilledRows - profile.NoteRows.Count;
            if (rows <= MaxRows && data.Columns <= MaxColumns)
            {
                markdown.Append(sheet.ToTable(data));
                return;
            }

            Directory.CreateDirectory(assets);
            var csv = FreeCsv(assets, baseName + "-" + FileName(sheet.Name));
            sheet.WriteCsv(data, csv);
            var dataRows = profile.HeaderRow != null ? rows - 1 : rows;
            var fewerRows = rows - 1 > PreviewRows;
            var fewerColumns = data.Columns > MaxColumns;
            var shown = fewerRows && fewerColumns ? UiText.Say($"le prime {PreviewRows} righe e {MaxColumns} colonne", $"the first {PreviewRows} rows and {MaxColumns} columns")
                : fewerRows ? UiText.Say($"le prime {PreviewRows} righe", $"the first {PreviewRows} rows")
                : UiText.Say($"le prime {MaxColumns} colonne", $"the first {MaxColumns} columns");
            markdown.Append(UiText.Say(
                $"{dataRows} righe e {data.Columns} colonne. Tutti i dati: [{Path.GetFileName(csv)}]({link(csv)}). Qui sotto {shown}.",
                $"{dataRows} rows and {data.Columns} columns. All the data: [{Path.GetFileName(csv)}]({link(csv)}). Below are {shown}.")).Append("\n\n");
            markdown.Append(sheet.ToTable(
                new ExcelRegion(data.FirstRow, data.LastRow, data.FirstColumn, Math.Min(data.LastColumn, data.FirstColumn + MaxColumns - 1)), PreviewRows));
        }

        private static string FreeCsv(string folder, string name)
        {
            var path = Path.Combine(folder, name + ".csv");
            for (var i = 2; File.Exists(path); i++)
            {
                path = Path.Combine(folder, name + "-" + i + ".csv");
            }
            return path;
        }

        // Il nome di un foglio può avere spazi e segni che in un collegamento o in un file danno fastidio.
        private static string FileName(string sheet)
        {
            var name = Regex.Replace(sheet, @"[^\w]+", "-").Trim('-');
            return name.Length == 0 ? "foglio" : name;
        }

        // Il testo di una cella come paragrafo: i segni che markdown leggerebbe come formattazione restano segni.
        private static string Paragraph(string text)
        {
            var lines = text.Replace("\r\n", "\n").Split('\n').Select(line => Regex.Replace(
                Regex.Replace(line.Trim(), @"[\\`*_\[\]<>|#~$]", @"\$0"), @"^([-+=]|\d+(?=[.)]))", match => char.IsDigit(match.Value[0]) ? match.Value + "\\" : "\\" + match.Value));
            return string.Join("<br>", lines);
        }

        // Le immagini del foglio dall'alto in basso, ognuna su una riga sua, e quanti grafici c'erano.
        private static string Drawings(WorksheetPart sheet, string name, List<string> warnings, string directory, string linkPrefix,
            Func<byte[], string, string, string> metafileToPng, ref int images)
        {
            var part = sheet.DrawingsPart;
            if (part?.WorksheetDrawing == null)
            {
                return string.Empty;
            }
            var text = new StringBuilder();
            var pictures = part.WorksheetDrawing.Descendants<DocumentFormat.OpenXml.Drawing.Spreadsheet.Picture>()
                .Select(picture => (Picture: picture, From: picture.Ancestors().SelectMany(a => a.Elements<DocumentFormat.OpenXml.Drawing.Spreadsheet.FromMarker>()).FirstOrDefault()))
                .OrderBy(p => Number(p.From?.RowId?.Text)).ThenBy(p => Number(p.From?.ColumnId?.Text));
            foreach (var (picture, _) in pictures)
            {
                var id = picture.BlipFill?.Blip?.Embed?.Value;
                if (id == null || !part.TryGetPartById(id, out var found) || !(found is ImagePart image))
                {
                    warnings.Add(UiText.Say($"Un'immagine del foglio «{name}» è un collegamento a un file esterno: non è stata portata.",
                        $"An image of the sheet \"{name}\" is a link to an external file: it was not carried over."));
                    continue;
                }
                byte[] bytes;
                using (var source = image.GetStream())
                using (var buffer = new System.IO.MemoryStream())
                {
                    source.CopyTo(buffer);
                    bytes = buffer.ToArray();
                }
                var file = OfficeImageFile.Write(bytes, image.ContentType, directory, ++images, metafileToPng, out var whyNotPng);
                if (whyNotPng != null)
                {
                    warnings.Add(UiText.Say($"Un'immagine del foglio «{name}» è rimasta in formato EMF o WMF, che nella pagina non si vede: {whyNotPng}.",
                        $"An image of the sheet \"{name}\" stayed in EMF or WMF format, which a page cannot show: {whyNotPng}."));
                }
                var alt = OneLine(picture.NonVisualPictureProperties?.NonVisualDrawingProperties?.Description?.Value).Replace("[", "(").Replace("]", ")");
                text.Append("![").Append(alt).Append("](").Append(linkPrefix).Append('/').Append(file).Append(")\n\n");
            }
            var charts = part.ChartParts.Count() + part.ExtendedChartParts.Count();
            if (charts > 0)
            {
                var said = charts == 1
                    ? UiText.Say("In questo foglio c'è un grafico, che si vede solo nell'Excel originale.", "This sheet has a chart, which can only be seen in the original Excel file.")
                    : UiText.Say($"In questo foglio ci sono {charts} grafici, che si vedono solo nell'Excel originale.", $"This sheet has {charts} charts, which can only be seen in the original Excel file.");
                text.Append("> ").Append(said).Append("\n\n");
                warnings.Add($"{name}: {said}");
            }
            return text.ToString().TrimEnd('\n') + (text.Length > 0 ? "\n" : string.Empty);
        }

        private static int Number(string text) => int.TryParse(text, out var number) ? number : int.MaxValue;

        private static string OneLine(string text) => Regex.Replace(text ?? string.Empty, @"\s+", " ").Trim();
    }
}
