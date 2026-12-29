using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace MdExplorer.Features.Services.Ocr
{
    public enum ExcelCellKind : byte { Text, Number, Other }

    /// <summary>Una cella piena: il testo è quello di una tabella markdown (punto nei decimali, date come 2026-12-29).</summary>
    public readonly struct ExcelCell
    {
        public ExcelCell(int column, string text, ExcelCellKind kind)
        {
            Column = column;
            Text = text;
            Kind = kind;
        }

        public int Column { get; }
        public string Text { get; }
        public ExcelCellKind Kind { get; }
    }

    /// <summary>Una riga con almeno una cella piena; le celle vanno da sinistra a destra.</summary>
    public sealed class ExcelRow
    {
        public ExcelRow(int number, ExcelCell[] cells)
        {
            Number = number;
            Cells = cells;
        }

        public int Number { get; }
        public ExcelCell[] Cells { get; }
    }

    /// <summary>Una zona di un foglio, estremi compresi, con i numeri di Excel (righe e colonne da 1).</summary>
    public readonly struct ExcelRegion
    {
        public ExcelRegion(int firstRow, int lastRow, int firstColumn, int lastColumn)
        {
            FirstRow = firstRow;
            LastRow = lastRow;
            FirstColumn = firstColumn;
            LastColumn = lastColumn;
        }

        public int FirstRow { get; }
        public int LastRow { get; }
        public int FirstColumn { get; }
        public int LastColumn { get; }
        public int Columns => LastColumn - FirstColumn + 1;

        public bool Contains(int row, int column) => row >= FirstRow && row <= LastRow && column >= FirstColumn && column <= LastColumn;

        public override string ToString() => Letters(FirstColumn) + FirstRow + ":" + Letters(LastColumn) + LastRow;

        private static string Letters(int column)
        {
            var letters = string.Empty;
            for (; column > 0; column = (column - 1) / 26)
            {
                letters = (char)('A' + (column - 1) % 26) + letters;
            }
            return letters;
        }
    }

    /// <summary>Un gruppo di righe senza righe vuote in mezzo.</summary>
    public sealed class ExcelBlock
    {
        public ExcelRegion Region { get; set; }

        /// <summary>La riga di intestazione, se si riconosce con certezza; altrimenti null.</summary>
        public int? HeaderRow { get; set; }
    }

    /// <summary>Com'è fatto un foglio, senza i suoi dati.</summary>
    public sealed class ExcelSheetProfile
    {
        public ExcelRegion Region { get; set; }
        public int FilledRows { get; set; }
        public int FilledCells { get; set; }

        /// <summary>Le righe di titolo o di nota sopra la tabella.</summary>
        public List<int> NoteRows { get; set; }

        /// <summary>L'intestazione della tabella che segue le note, se si riconosce con certezza; altrimenti null.</summary>
        public int? HeaderRow { get; set; }
        public List<ExcelBlock> Blocks { get; set; }
        public IReadOnlyList<ExcelRegion> Merged { get; set; }

        /// <summary>Una tabella sola con la sua intestazione: basta l'algoritmo. Altrimenti il foglio va capito.</summary>
        public bool Simple { get; set; }
    }

    /// <summary>
    /// Le celle di un foglio e le quattro operazioni con cui lo si porta altrove (sprint 2026-12-29-Conversione-Office-E-Ordine, D6):
    /// <see cref="Examine"/>, <see cref="Read"/>, l'esportazione (<see cref="WriteCsv"/>, <see cref="ToTable"/>) e
    /// <see cref="Missing"/>. Chi le usa dice dove stanno i dati; i valori li copia sempre questa classe.
    /// </summary>
    public sealed class ExcelSheet
    {
        private readonly IReadOnlyList<ExcelRow> _rows;
        private readonly IReadOnlyList<ExcelRegion> _merged;

        internal ExcelSheet(string name, IReadOnlyList<ExcelRow> rows, IReadOnlyList<ExcelRegion> merged)
        {
            Name = name;
            _rows = rows;
            _merged = merged;
        }

        public string Name { get; }
        public bool Empty => _rows.Count == 0;

        /// <summary>Le righe piene di una zona, con le sole celle che ne fanno parte.</summary>
        public IEnumerable<ExcelRow> Read(ExcelRegion region)
        {
            foreach (var row in _rows)
            {
                if (row.Number > region.LastRow) yield break;
                if (row.Number < region.FirstRow) continue;
                var inside = row.Cells[0].Column >= region.FirstColumn && row.Cells[row.Cells.Length - 1].Column <= region.LastColumn
                    ? row.Cells
                    : row.Cells.Where(cell => cell.Column >= region.FirstColumn && cell.Column <= region.LastColumn).ToArray();
                if (inside.Length > 0) yield return inside == row.Cells ? row : new ExcelRow(row.Number, inside);
            }
        }

        public ExcelSheetProfile Examine()
        {
            if (Empty)
            {
                throw new InvalidOperationException($"The sheet \"{Name}\" has no filled cells");
            }
            var notes = _rows.TakeWhile(row => row.Cells.Length == 1).ToList();
            var header = HeaderAt(notes.Count, _rows.Count);
            var blocks = new List<ExcelBlock>();
            for (var start = 0; start < _rows.Count;)
            {
                var end = start + 1;
                while (end < _rows.Count && _rows[end].Number == _rows[end - 1].Number + 1) end++;
                var first = start;
                while (first < end && _rows[first].Cells.Length == 1) first++;
                blocks.Add(new ExcelBlock { Region = RegionOf(start, end), HeaderRow = HeaderAt(first, end) ? _rows[first].Number : (int?)null });
                start = end;
            }
            // Le note possono essere staccate dalla tabella: dopo l'intestazione, invece, una riga vuota è già un dubbio.
            var together = header && Enumerable.Range(notes.Count + 1, _rows.Count - notes.Count - 1).All(i => _rows[i].Number == _rows[i - 1].Number + 1);
            return new ExcelSheetProfile
            {
                Region = RegionOf(0, _rows.Count),
                FilledRows = _rows.Count,
                FilledCells = _rows.Sum(row => row.Cells.Length),
                NoteRows = header ? notes.Select(row => row.Number).ToList() : new List<int>(),
                HeaderRow = header ? _rows[notes.Count].Number : (int?)null,
                Blocks = blocks,
                Merged = _merged,
                Simple = together && !_merged.Any(region => region.LastRow >= _rows[notes.Count].Number)
            };
        }

        /// <summary>
        /// Una zona in CSV come lo apre con un doppio clic un Excel italiano: «;», UTF-8 con BOM, virgola nei decimali. Dove il
        /// foglio ha righe vuote ne resta una, perché spesso separa due tabelle.
        /// </summary>
        public void WriteCsv(ExcelRegion region, string path)
        {
            using (var file = new FileStream(path, FileMode.CreateNew, FileAccess.Write))
            using (var writer = new StreamWriter(file, new UTF8Encoding(true)) { NewLine = "\r\n" })
            {
                var previous = 0;
                foreach (var row in Read(region))
                {
                    if (previous > 0 && row.Number > previous + 1) writer.WriteLine();
                    previous = row.Number;
                    var column = region.FirstColumn;
                    foreach (var cell in row.Cells)
                    {
                        for (; column < cell.Column; column++) writer.Write(';');
                        writer.Write(CsvField(cell));
                    }
                    for (; column < region.LastColumn; column++) writer.Write(';');
                    writer.WriteLine();
                }
            }
        }

        /// <summary>Una zona come tabella markdown: la prima riga piena fa da intestazione.</summary>
        /// <param name="maxRows">Quante righe al più, intestazione esclusa.</param>
        public string ToTable(ExcelRegion region, int maxRows = int.MaxValue)
        {
            var table = new StringBuilder();
            var written = 0;
            foreach (var row in Read(region))
            {
                if (written > maxRows) break;
                table.Append('|');
                var next = 0;
                for (var column = region.FirstColumn; column <= region.LastColumn; column++)
                {
                    var filled = next < row.Cells.Length && row.Cells[next].Column == column;
                    table.Append(' ').Append(filled ? TableCell(row.Cells[next++].Text) : string.Empty).Append(" |");
                }
                table.Append('\n');
                if (written++ == 0)
                {
                    table.Append('|').Append(string.Concat(Enumerable.Repeat(" --- |", region.Columns))).Append('\n');
                }
            }
            return table.ToString();
        }

        /// <summary>Quante celle piene non stanno in nessuna delle zone già esportate: alla fine devono essere zero.</summary>
        public int Missing(IReadOnlyCollection<ExcelRegion> exported)
        {
            return _rows.Sum(row => row.Cells.Count(cell => !exported.Any(region => region.Contains(row.Number, cell.Column))));
        }

        // Un'intestazione è certa se ha almeno due celle, tutte di testo e diverse fra loro, se sotto ci sono dati e se ogni
        // colonna usata sotto ha il suo nome.
        private bool HeaderAt(int index, int end)
        {
            if (index + 1 >= end || _rows[index].Cells.Length < 2)
            {
                return false;
            }
            var cells = _rows[index].Cells;
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (cells.Any(cell => cell.Kind != ExcelCellKind.Text || !names.Add(cell.Text)))
            {
                return false;
            }
            var columns = new HashSet<int>(cells.Select(cell => cell.Column));
            for (var i = index + 1; i < end; i++)
            {
                if (_rows[i].Cells.Any(cell => !columns.Contains(cell.Column))) return false;
            }
            return true;
        }

        private ExcelRegion RegionOf(int start, int end)
        {
            int left = int.MaxValue, right = 0;
            for (var i = start; i < end; i++)
            {
                left = Math.Min(left, _rows[i].Cells[0].Column);
                right = Math.Max(right, _rows[i].Cells[_rows[i].Cells.Length - 1].Column);
            }
            return new ExcelRegion(_rows[start].Number, _rows[end - 1].Number, left, right);
        }

        private static string CsvField(ExcelCell cell)
        {
            var text = cell.Kind == ExcelCellKind.Number ? cell.Text.Replace('.', ',') : cell.Text;
            return text.IndexOfAny(new[] { ';', '"', '\n', '\r' }) >= 0 ? "\"" + text.Replace("\"", "\"\"") + "\"" : text;
        }

        private static string TableCell(string text)
        {
            return text.Replace("\\", "\\\\").Replace("|", "\\|").Replace("\r\n", "\n").Replace("\n", "<br>").Trim();
        }
    }
}
