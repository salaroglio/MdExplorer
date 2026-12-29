using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;

namespace MdExplorer.Features.Services.Ocr
{
    /// <summary>
    /// Un Excel (.xlsx, .xlsm) aperto per leggerne i valori: quelli che Excel ha calcolato e salvato, non le formule. Un foglio
    /// si legge quando serve e a flusso, perché può avere centinaia di migliaia di righe.
    /// </summary>
    public sealed class ExcelWorkbook : IDisposable
    {
        private readonly SpreadsheetDocument _document;
        private readonly List<string> _shared;
        private readonly HashSet<uint> _dateStyles;
        private readonly HashSet<uint> _percentStyles;

        public ExcelWorkbook(string path)
        {
            _document = SpreadsheetDocument.Open(path, false);
            var workbook = _document.WorkbookPart;
            _shared = (workbook.SharedStringTablePart?.SharedStringTable?.Elements<SharedStringItem>() ?? Enumerable.Empty<SharedStringItem>())
                .Select(Text).ToList();
            _dateStyles = DateStyles(workbook.WorkbookStylesPart?.Stylesheet, out _percentStyles);
            // Un foglio-grafico non ha celle: non è fra questi.
            Sheets = workbook.Workbook.Sheets.Elements<Sheet>()
                .Select(sheet => (Sheet: sheet, Part: workbook.GetPartById(sheet.Id) as WorksheetPart))
                .Where(sheet => sheet.Part != null)
                .Select(sheet => new ExcelSheetReference(sheet.Sheet.Name?.Value ?? string.Empty,
                    sheet.Sheet.State != null && sheet.Sheet.State.Value != SheetStateValues.Visible, sheet.Part))
                .ToList();
        }

        public IReadOnlyList<ExcelSheetReference> Sheets { get; }

        public void Dispose() => _document.Dispose();

        /// <summary>Legge le celle piene di un foglio.</summary>
        public ExcelSheet Load(ExcelSheetReference sheet)
        {
            var rows = new List<ExcelRow>();
            var merged = new List<ExcelRegion>();
            var previous = 0;
            using (var reader = OpenXmlReader.Create(sheet.Part))
            {
                while (reader.Read())
                {
                    if (reader.ElementType == typeof(Row) && reader.IsStartElement)
                    {
                        var row = (Row)reader.LoadCurrentElement();
                        var number = (int)(row.RowIndex?.Value ?? 0);
                        var position = 0;
                        var cells = new SortedDictionary<int, ExcelCell>();
                        foreach (var cell in row.Elements<Cell>())
                        {
                            var (line, column) = Reference(cell.CellReference?.Value, number, ++position);
                            if (number == 0) number = line;
                            position = column;
                            var value = Value(cell, column);
                            if (value.Text.Length > 0) cells[column] = value;
                        }
                        if (number == 0) number = previous + 1;
                        previous = number;
                        if (cells.Count > 0) rows.Add(new ExcelRow(number, cells.Values.ToArray()));
                    }
                    else if (reader.ElementType == typeof(MergeCell) && reader.IsStartElement)
                    {
                        var ends = (((MergeCell)reader.LoadCurrentElement()).Reference?.Value ?? string.Empty).Split(':');
                        if (ends.Length == 2)
                        {
                            var (top, left) = Reference(ends[0], 0, 0);
                            var (bottom, right) = Reference(ends[1], 0, 0);
                            merged.Add(new ExcelRegion(top, bottom, left, right));
                        }
                    }
                }
            }
            return new ExcelSheet(sheet.Name, rows.OrderBy(row => row.Number).ToList(), merged);
        }

        private ExcelCell Value(Cell cell, int column)
        {
            var raw = cell.CellValue?.Text ?? string.Empty;
            var type = cell.DataType?.Value;
            ExcelCell Words(string text) => new ExcelCell(column, text.Trim(), ExcelCellKind.Text);
            if (type == CellValues.SharedString)
            {
                return Words(int.TryParse(raw, out var index) && index >= 0 && index < _shared.Count ? _shared[index] : string.Empty);
            }
            if (type == CellValues.InlineString)
            {
                return Words(cell.InlineString?.InnerText ?? string.Empty);
            }
            if (type == CellValues.Boolean)
            {
                return new ExcelCell(column, raw == "1" ? UiText.Say("VERO", "TRUE") : UiText.Say("FALSO", "FALSE"), ExcelCellKind.Other);
            }
            if (type == CellValues.String)
            {
                return Words(raw);
            }
            if (type == CellValues.Error || type == CellValues.Date)
            {
                return new ExcelCell(column, raw.Trim(), ExcelCellKind.Other);
            }
            if (raw.Length == 0 || !double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out var number))
            {
                return Words(raw);
            }

            var style = cell.StyleIndex?.Value ?? 0;
            if (_dateStyles.Contains(style) && number >= 0 && number < 2958466)
            {
                var date = DateTime.FromOADate(number);
                return new ExcelCell(column, number < 1 ? date.ToString("HH:mm:ss", CultureInfo.InvariantCulture)
                    : date.TimeOfDay == TimeSpan.Zero ? date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
                    : date.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture), ExcelCellKind.Other);
            }
            // Come lo ha salvato Excel, senza le code del binario (0.30000000000000004).
            return new ExcelCell(column, _percentStyles.Contains(style)
                ? (number * 100).ToString("0.############", CultureInfo.InvariantCulture) + "%"
                : number.ToString("0.###############", CultureInfo.InvariantCulture), ExcelCellKind.Number);
        }

        // Quali stili di cella mostrano una data o un'ora (i formati di serie di Excel e quelli scritti a mano), e quali una percentuale.
        private static HashSet<uint> DateStyles(Stylesheet styles, out HashSet<uint> percentStyles)
        {
            var dates = new HashSet<uint>();
            percentStyles = new HashSet<uint>();
            if (styles?.CellFormats == null)
            {
                return dates;
            }
            var custom = (styles.NumberingFormats?.Elements<NumberingFormat>() ?? Enumerable.Empty<NumberingFormat>())
                .Where(format => format.NumberFormatId != null)
                .ToDictionary(format => format.NumberFormatId.Value, format => format.FormatCode?.Value ?? string.Empty);
            uint index = 0;
            foreach (var format in styles.CellFormats.Elements<CellFormat>())
            {
                var id = format.NumberFormatId?.Value ?? 0;
                if (custom.TryGetValue(id, out var code))
                {
                    var bare = Regex.Replace(code, @"""[^""]*""|\[[^\]]*\]|\\.", string.Empty);
                    if (Regex.IsMatch(bare, "[dmyhs]", RegexOptions.IgnoreCase))
                    {
                        dates.Add(index);
                    }
                    else if (bare.Contains("%"))
                    {
                        percentStyles.Add(index);
                    }
                }
                else if ((id >= 14 && id <= 22) || (id >= 45 && id <= 47))
                {
                    dates.Add(index);
                }
                else if (id == 9 || id == 10)
                {
                    percentStyles.Add(index);
                }
                index++;
            }
            return dates;
        }

        private static string Text(SharedStringItem item)
        {
            // Solo il testo vero: le guide fonetiche (rPh) stanno nello stesso elemento e non si leggono.
            return item.Text != null ? item.Text.Text : string.Concat(item.Elements<Run>().Select(run => run.Text?.Text ?? string.Empty));
        }

        // «BC12» → riga 12, colonna 55. Una cella senza riferimento sta dopo la precedente.
        private static (int Row, int Column) Reference(string reference, int row, int next)
        {
            if (string.IsNullOrEmpty(reference))
            {
                return (row, next);
            }
            var column = 0;
            var i = 0;
            for (; i < reference.Length && char.IsLetter(reference[i]); i++)
            {
                column = column * 26 + (char.ToUpperInvariant(reference[i]) - 'A' + 1);
            }
            return (int.TryParse(reference.Substring(i), out var line) ? line : row, column == 0 ? next : column);
        }
    }

    /// <summary>Un foglio di un Excel, non ancora letto.</summary>
    public sealed class ExcelSheetReference
    {
        internal ExcelSheetReference(string name, bool hidden, WorksheetPart part)
        {
            Name = Regex.Replace(name, @"\s+", " ").Trim();
            Hidden = hidden;
            Part = part;
        }

        public string Name { get; }
        public bool Hidden { get; }
        internal WorksheetPart Part { get; }
    }
}
