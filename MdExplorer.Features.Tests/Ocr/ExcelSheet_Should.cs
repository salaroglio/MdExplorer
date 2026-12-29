using System.Collections.Generic;
using System.IO;
using System.Linq;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using MdExplorer.Features.Services.Ocr;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace MdExplorer.Features.Tests.Ocr
{
    /// <summary>La libreria Excel: come riconosce la forma di un foglio (sprint 2026-12-29-Conversione-Office-E-Ordine, F2).</summary>
    [TestClass]
    public class ExcelSheet_Should
    {
        private string _folder;

        [TestInitialize]
        public void Setup() => Directory.CreateDirectory(_folder = Path.Combine(Path.GetTempPath(), "mde-sheet-" + Path.GetRandomFileName()));

        [TestCleanup]
        public void Cleanup() => Directory.Delete(_folder, true);

        // Una riga per stringa: le celle divise da «|», vuote se non c'è niente; i numeri sono numeri.
        private string Workbook(string[] rows, string merged = null, string name = "Dati")
        {
            var path = Path.Combine(_folder, "f.xlsx");
            using (var document = SpreadsheetDocument.Create(path, SpreadsheetDocumentType.Workbook))
            {
                var workbook = document.AddWorkbookPart();
                workbook.Workbook = new Workbook(new Sheets());
                var data = new SheetData();
                for (var r = 0; r < rows.Length; r++)
                {
                    var row = new Row { RowIndex = (uint)(r + 1) };
                    var cells = rows[r].Split('|');
                    for (var c = 0; c < cells.Length; c++)
                    {
                        if (cells[c].Length == 0) continue;
                        var reference = (c < 26 ? "" : ((char)('A' + c / 26 - 1)).ToString()) + (char)('A' + c % 26) + (r + 1);
                        row.Append(double.TryParse(cells[c], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out _)
                            ? new Cell { CellReference = reference, CellValue = new CellValue(cells[c]) }
                            : new Cell { CellReference = reference, DataType = CellValues.InlineString, InlineString = new InlineString(new Text(cells[c])) });
                    }
                    data.Append(row);
                }
                var part = workbook.AddNewPart<WorksheetPart>();
                part.Worksheet = new Worksheet(data);
                if (merged != null) part.Worksheet.Append(new MergeCells(new MergeCell { Reference = merged }));
                workbook.Workbook.Sheets.Append(new Sheet { Name = name, SheetId = 1, Id = workbook.GetIdOfPart(part) });
            }
            return path;
        }

        private ExcelSheet Load(string[] rows, string merged = null)
        {
            using (var workbook = new ExcelWorkbook(Workbook(rows, merged))) return workbook.Load(workbook.Sheets.Single());
        }

        private string Convert(string path) => ExcelToMarkdown.Convert(path, "F.xlsx", Path.Combine(_folder, "assets"), "F",
            full => "/" + Path.GetRelativePath(_folder, full).Replace('\\', '/'), new List<string>(), (b, e, f) => "non serve");

        [TestMethod]
        public void RecogniseATableWithItsNotesAbove()
        {
            var profile = Load(new[] { "Listino 2026", "", "Codice|Prezzo", "A1|12.5", "A2|3" }, "A1:B1").Examine();

            Assert.IsTrue(profile.Simple);
            Assert.AreEqual(3, profile.HeaderRow);
            CollectionAssert.AreEqual(new[] { 1 }, profile.NoteRows);
            Assert.AreEqual("A1:B5", profile.Region.ToString());
        }

        [TestMethod]
        public void DoubtWhatAnAlgorithmCannotUnderstand()
        {
            var two = Load(new[] { "Codice|Prezzo", "A1|12", "", "Nome|Citta", "Rossi|Roma" }).Examine();
            Assert.IsFalse(two.Simple, "due tabelle");
            CollectionAssert.AreEqual(new int?[] { 1, 4 }, two.Blocks.Select(block => block.HeaderRow).ToArray());

            Assert.IsFalse(Load(new[] { "Anno|Vendite", "|Nord|Sud", "2026|1|2" }, "B1:C1").Examine().Simple, "intestazione doppia");
            Assert.IsNull(Load(new[] { "Nota", "A1|12", "A2|3" }).Examine().HeaderRow, "la prima riga ha già dei numeri");
            Assert.AreEqual(0, Load(new[] { "Nota", "A1|12", "A2|3" }).Examine().NoteRows.Count, "senza intestazione certa le note restano con i dati");
        }

        [TestMethod]
        public void CountTheCellsNoRegionHasTaken()
        {
            var sheet = Load(new[] { "a|b", "c||d" });

            Assert.AreEqual(1, sheet.Missing(new[] { new ExcelRegion(1, 2, 1, 2) }));
            Assert.AreEqual(0, sheet.Missing(new[] { new ExcelRegion(1, 1, 1, 2), new ExcelRegion(2, 2, 1, 3) }));
        }

        [TestMethod]
        public void WriteTheNotesAsTextAboveTheTable()
        {
            var markdown = Convert(Workbook(new[] { "# Listino *2026*", "Codice|Prezzo", "A1|12.5" }));

            StringAssert.Contains(markdown, "## Dati\n\n\\# Listino \\*2026\\*\n\n| Codice | Prezzo |\n| --- | --- |\n| A1 | 12.5 |\n");
        }

        [TestMethod]
        public void PutASheetWithTooManyColumnsInACsv_WithAllOfThem()
        {
            var header = string.Join("|", Enumerable.Range(1, 45).Select(i => "c" + i));
            var markdown = Convert(Workbook(new[] { header, string.Join("|", Enumerable.Range(1, 45)) }, name: "Vendite / Nord (2026)"));

            StringAssert.Contains(markdown, "(/assets/F-Vendite-Nord-2026.csv)");
            StringAssert.Contains(markdown, "| c40 |\n");
            Assert.IsFalse(markdown.Contains("c41"));
            StringAssert.Contains(File.ReadAllText(Path.Combine(_folder, "assets", "F-Vendite-Nord-2026.csv")), ";c45\r\n1;2;");
        }
    }
}
