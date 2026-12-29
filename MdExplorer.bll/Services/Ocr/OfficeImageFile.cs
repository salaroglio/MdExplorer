using System;
using System.IO;

namespace MdExplorer.Features.Services.Ocr
{
    /// <summary>Un'immagine di un Word o di un Excel, scritta come file accanto al documento convertito.</summary>
    internal static class OfficeImageFile
    {
        /// <param name="whyNotPng">Per un disegno EMF o WMF rimasto tale, perché non è diventato un PNG; altrimenti null.</param>
        /// <returns>Il nome del file scritto.</returns>
        public static string Write(byte[] bytes, string contentType, string directory, int number,
            Func<byte[], string, string, string> metafileToPng, out string whyNotPng)
        {
            Directory.CreateDirectory(directory);
            whyNotPng = null;
            var extension = ExtensionOf(contentType);
            // I disegni vettoriali di Windows non si vedono in una pagina: escono come PNG, se si riesce.
            if (extension == ".emf" || extension == ".wmf")
            {
                var png = $"img{number}.png";
                whyNotPng = metafileToPng(bytes, extension, Path.Combine(directory, png));
                if (whyNotPng == null)
                {
                    return png;
                }
            }
            var fileName = $"img{number}{extension}";
            File.WriteAllBytes(Path.Combine(directory, fileName), bytes);
            return fileName;
        }

        private static string ExtensionOf(string contentType)
        {
            switch ((contentType ?? string.Empty).ToLowerInvariant())
            {
                case "image/png": return ".png";
                case "image/jpeg": return ".jpg";
                case "image/gif": return ".gif";
                case "image/bmp": return ".bmp";
                case "image/tiff": return ".tiff";
                case "image/svg+xml": return ".svg";
                case "image/x-emf": return ".emf";
                case "image/x-wmf": return ".wmf";
                default:
                    throw new NotSupportedException(UiText.Say(
                        $"Il documento contiene un'immagine di un tipo che MdExplorer non sa salvare: «{contentType}».",
                        $"The document contains an image of a type MdExplorer cannot save: \"{contentType}\"."));
            }
        }
    }
}
