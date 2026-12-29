using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Xml.Linq;
using DocSharp.Binary.DocFileFormat;
using DocSharp.Binary.Spreadsheet.XlsFileFormat;
using DocSharp.Binary.StructuredStorage.Reader;

namespace MdExplorer.Features.Services.Ocr
{
    /// <summary>
    /// I formati di Office 97-2003 portati in quelli di adesso (.doc → .docx, .xls → .xlsx), senza Office: da lì in poi la
    /// conversione in markdown è una sola (sprint 2026-12-29-Conversione-Office-E-Ordine). Lo fa DocSharp (MIT).
    /// </summary>
    public static class LegacyOffice
    {
        private static readonly XNamespace W = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";

        static LegacyOffice()
        {
            // I vecchi file scrivono il testo nelle code page di Windows, che .NET da solo non conosce.
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        }

        public static bool IsLegacyWord(string extension) => string.Equals(extension, ".doc", StringComparison.OrdinalIgnoreCase);

        public static bool IsLegacyExcel(string extension) => string.Equals(extension, ".xls", StringComparison.OrdinalIgnoreCase);

        /// <summary>Scrive in <paramref name="folder"/> la versione di adesso del file; l'originale non si tocca.</summary>
        /// <returns>Il percorso del .docx o .xlsx.</returns>
        /// <exception cref="InvalidDataException">Il file non si legge: il messaggio dice che cosa fare.</exception>
        public static string ToOpenXml(string path, string folder, List<string> warnings)
        {
            var word = IsLegacyWord(Path.GetExtension(path));
            if (!word && !IsLegacyExcel(Path.GetExtension(path)))
            {
                throw new ArgumentException($"{path} is neither a .doc nor a .xls file", nameof(path));
            }
            Directory.CreateDirectory(folder);
            var target = Path.Combine(folder, Path.GetRandomFileName() + (word ? ".docx" : ".xlsx"));

            // Capita che un file di adesso porti l'estensione vecchia.
            using (var file = File.OpenRead(path))
            {
                if (file.ReadByte() == 'P' && file.ReadByte() == 'K')
                {
                    File.Copy(path, target);
                    return target;
                }
            }

            try
            {
                if (word)
                {
                    ConvertWord(path, target);
                    RepairFields(target);
                }
                else
                {
                    ConvertExcel(path, target, warnings);
                }
            }
            // La libreria, su un file che non capisce, cade nei modi più vari: per chi converte vogliono dire tutti la stessa cosa.
            catch (Exception ex) when (!(ex is OutOfMemoryException) && !(ex is UnauthorizedAccessException))
            {
                var app = word ? "Word" : "Excel";
                var extension = word ? ".docx" : ".xlsx";
                throw new InvalidDataException(UiText.Say(
                    $"«{Path.GetFileName(path)}» non si riesce a leggere: può avere una password, essere di Office 95 o precedente, o contenere parti che MdExplorer non conosce. Aprilo con {app}, salvalo come {extension} e converti quello. (Dettaglio: {ex.Message})",
                    $"\"{Path.GetFileName(path)}\" cannot be read: it may have a password, come from Office 95 or earlier, or contain parts MdExplorer does not know. Open it with {app}, save it as {extension} and convert that one. (Detail: {ex.Message})"), ex);
            }
            return target;
        }

        private static void ConvertWord(string path, string target)
        {
            using (var reader = new StructuredStorageReader(path))
            {
                var document = new WordDocument(reader, 0);
                using (var docx = DocSharp.Binary.OpenXmlLib.WordprocessingML.WordprocessingDocument.Create(target,
                    DocSharp.Binary.WordprocessingMLMapping.Converter.DetectOutputType(document)))
                {
                    DocSharp.Binary.WordprocessingMLMapping.Converter.Convert(document, docx);
                }
            }
        }

        private static void ConvertExcel(string path, string target, List<string> warnings)
        {
            using (var reader = new StructuredStorageReader(path))
            {
                var document = new XlsDocument(reader);
                using (var xlsx = DocSharp.Binary.OpenXmlLib.SpreadsheetML.SpreadsheetDocument.Create(target,
                    DocSharp.Binary.SpreadsheetMLMapping.Converter.DetectOutputType(document)))
                {
                    DocSharp.Binary.SpreadsheetMLMapping.Converter.Convert(document, xlsx);
                }
            }
            if (HasPictures(path))
            {
                warnings.Add(UiText.Say(
                    $"«{Path.GetFileName(path)}» contiene immagini, che da un .xls non si possono portare: per averle salvalo come .xlsx e converti quello.",
                    $"\"{Path.GetFileName(path)}\" contains images, which cannot be carried over from a .xls file: to have them, save it as .xlsx and convert that one."));
            }
        }

        // Le immagini di un .xls stanno tutte nel record MSODRAWINGGROUP, ognuna con la sua scheda (OfficeArtFBSE, 0xF007).
        private static bool HasPictures(string path)
        {
            using (var reader = new StructuredStorageReader(path))
            using (var stream = reader.GetStream("Workbook"))
            using (var buffer = new MemoryStream())
            {
                var chunk = new byte[81920];
                int read;
                while ((read = stream.Read(chunk, 0, chunk.Length)) > 0)
                {
                    buffer.Write(chunk, 0, read);
                }
                var bytes = buffer.ToArray();
                for (var at = 0; at + 4 <= bytes.Length;)
                {
                    var id = BitConverter.ToUInt16(bytes, at);
                    var length = BitConverter.ToUInt16(bytes, at + 2);
                    if (id == 0x00EB)
                    {
                        for (var i = at + 4; i + 1 < Math.Min(bytes.Length, at + 4 + length); i++)
                        {
                            if (bytes[i] == 0x07 && bytes[i + 1] == 0xF0) return true;
                        }
                    }
                    at += 4 + length;
                }
            }
            return false;
        }

        private static void RepairFields(string docx)
        {
            using (var zip = ZipFile.Open(docx, ZipArchiveMode.Update))
            {
                var entry = zip.GetEntry("word/document.xml") ?? throw new InvalidDataException("word/document.xml is missing");
                XDocument document;
                using (var source = entry.Open())
                {
                    document = XDocument.Load(source, LoadOptions.PreserveWhitespace);
                }
                if (TextTakenForInstructions(document) == 0)
                {
                    return;
                }
                entry.Delete();
                using (var output = zip.CreateEntry("word/document.xml").Open())
                {
                    document.Save(output, SaveOptions.DisableFormatting);
                }
            }
        }

        /// <summary>
        /// DocSharp a volte scrive come istruzione di un campo (<c>w:instrText</c>) del testo che non lo è: chi legge il .docx lo
        /// salta, e di un documento spariva più di metà senza un errore. Un'istruzione sta solo fra l'inizio di un campo e il suo
        /// separatore: fuori da lì torna testo.
        /// </summary>
        /// <returns>Quanti pezzi sono tornati testo.</returns>
        internal static int TextTakenForInstructions(XDocument document)
        {
            var repaired = 0;
            var fields = new Stack<bool>();   // un campo aperto per voce: true = il separatore è già passato
            foreach (var element in document.Descendants().Where(e => e.Name == W + "fldChar" || e.Name == W + "instrText").ToList())
            {
                if (element.Name == W + "fldChar")
                {
                    switch ((string)element.Attribute(W + "fldCharType"))
                    {
                        case "begin": fields.Push(false); break;
                        case "separate": if (fields.Count > 0) { fields.Pop(); fields.Push(true); } break;
                        case "end": if (fields.Count > 0) fields.Pop(); break;
                    }
                }
                else if (fields.Count == 0 || fields.Peek())
                {
                    element.Name = W + "t";
                    if (element.Value.Length > 0) repaired++;
                }
            }
            return repaired;
        }
    }
}
