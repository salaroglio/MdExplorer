using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using MdExplorer.Features.Services.Ocr;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using A = DocumentFormat.OpenXml.Drawing;
using Xdr = DocumentFormat.OpenXml.Drawing.Spreadsheet;

namespace MdExplorer.Features.Tests.Ocr
{
    /// <summary>I formati di Office 97-2003 e le immagini dei fogli (sprint 2026-12-29-Conversione-Office-E-Ordine, F1).</summary>
    [TestClass]
    public class LegacyOffice_Should
    {
        private string _folder;

        [TestInitialize]
        public void Setup()
        {
            _folder = Path.Combine(Path.GetTempPath(), "mde-legacy-" + Path.GetRandomFileName());
            Directory.CreateDirectory(_folder);
        }

        [TestCleanup]
        public void Cleanup() => Directory.Delete(_folder, true);

        private static string Sample(string name)
        {
            for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
            {
                var candidate = Path.Combine(dir.FullName, "MdExplorer.Features.Tests", "Ocr", "Files", name);
                if (File.Exists(candidate)) return candidate;
            }
            throw new FileNotFoundException(name);
        }

        private WordAttachmentTreeResult Convert(string path) =>
            new WordAttachmentTree(_folder, full => "/" + Path.GetRelativePath(_folder, full).Replace('\\', '/'), null, (b, e, p) => "non serve").Convert(path, "Doc");

        [TestMethod]
        public void TurnAnOldWordIntoMarkdown_WithHeadingsListsAndTables()
        {
            var result = Convert(Sample("office97.doc"));

            StringAssert.Contains(result.Markdown, "# Relazione di prova\n");
            StringAssert.Contains(result.Markdown, "Testo con **grassetto** e accenti: città, perché.");
            StringAssert.Contains(result.Markdown, "- uno\n- due\n");
            StringAssert.Contains(result.Markdown, "1. primo\n2. secondo\n");
            StringAssert.Contains(result.Markdown, "| A1 | Vite |");
            Assert.AreEqual(0, result.Warnings.Count, string.Join(" | ", result.Warnings));
        }

        [TestMethod]
        public void TurnAnOldExcelIntoMarkdown_WithDatesAndNumbers()
        {
            var result = Convert(Sample("office97.xls"));

            StringAssert.Contains(result.Markdown, "# office97.xls\n");
            StringAssert.Contains(result.Markdown, "| Codice | Data | Importo |\n| --- | --- | --- |\n| A1 | 2026-12-01 | 12.5 |\n");
            Assert.AreEqual(0, result.Warnings.Count, string.Join(" | ", result.Warnings));
        }

        [TestMethod]
        public void SayWhatToDo_WhenTheFileCannotBeRead()
        {
            var broken = Path.Combine(_folder, "Rotto.doc");
            File.WriteAllText(broken, "{\\rtf1 non e' un Word 97}");

            var error = Assert.ThrowsExactly<InvalidDataException>(() => Convert(broken));

            StringAssert.Contains(error.Message, "Rotto.doc");
            StringAssert.Contains(error.Message, ".docx");
        }

        [TestMethod]
        public void GiveBackTheTextWrittenAsAFieldInstruction_AndLeaveTheRealInstructions()
        {
            XNamespace w = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";
            XElement Char(string type) => new XElement(w + "fldChar", new XAttribute(w + "fldCharType", type));
            XElement Instruction(string text) => new XElement(w + "instrText", text);
            var document = new XDocument(new XElement(w + "body",
                Char("begin"), Instruction("PAGEREF _Toc1"), Char("separate"), Instruction("risultato"), Char("end"), Instruction("testo perso")));

            Assert.AreEqual(2, LegacyOffice.TextTakenForInstructions(document));

            CollectionAssert.AreEqual(new[] { "PAGEREF _Toc1" }, document.Descendants(w + "instrText").Select(e => e.Value).ToList());
            CollectionAssert.AreEqual(new[] { "risultato", "testo perso" }, document.Descendants(w + "t").Select(e => e.Value).ToList());
        }

        [TestMethod]
        public void PutTheImagesOfASheetUnderItsTable()
        {
            var path = Path.Combine(_folder, "Foto.xlsx");
            using (var document = SpreadsheetDocument.Create(path, DocumentFormat.OpenXml.SpreadsheetDocumentType.Workbook))
            {
                var workbook = document.AddWorkbookPart();
                workbook.Workbook = new Workbook(new Sheets());
                var part = workbook.AddNewPart<WorksheetPart>();
                part.Worksheet = new Worksheet(new SheetData(new Row(new Cell
                { CellReference = "A1", DataType = CellValues.InlineString, InlineString = new InlineString(new Text("Pezzo")) }) { RowIndex = 1 }));
                workbook.Workbook.Sheets.Append(new Sheet { Name = "Foglio", SheetId = 1, Id = workbook.GetIdOfPart(part) });
                var drawings = part.AddNewPart<DrawingsPart>();
                drawings.WorksheetDrawing = new Xdr.WorksheetDrawing();
                // Scritte al contrario: contano le righe a cui sono ancorate.
                foreach (var (row, alt) in new[] { (20, "sotto"), (3, "sopra") })
                {
                    var image = drawings.AddImagePart(ImagePartType.Png);
                    using (var content = new MemoryStream(new byte[] { 1, 2, (byte)row })) image.FeedData(content);
                    drawings.WorksheetDrawing.Append(new Xdr.OneCellAnchor(
                        new Xdr.FromMarker(new Xdr.ColumnId("1"), new Xdr.ColumnOffset("0"), new Xdr.RowId(row.ToString()), new Xdr.RowOffset("0")),
                        new Xdr.Picture(new Xdr.NonVisualPictureProperties(new Xdr.NonVisualDrawingProperties { Id = 1, Name = "x", Description = alt }),
                            new Xdr.BlipFill(new A.Blip { Embed = drawings.GetIdOfPart(image) }))));
                }
            }

            var result = Convert(path);

            StringAssert.Contains(result.Markdown, "| Pezzo |\n| --- |\n\n![sopra](/assets/Doc_img/img1.png)\n\n![sotto](/assets/Doc_img/img2.png)\n");
            Assert.AreEqual(3, File.ReadAllBytes(Path.Combine(_folder, "assets", "Doc_img", "img1.png"))[2]);
        }
    }
}
