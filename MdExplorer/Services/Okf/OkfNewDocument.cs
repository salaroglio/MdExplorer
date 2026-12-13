using MdExplorer.Features.Okf;
using MdExplorer.Features.Services;

namespace MdExplorer.Services.Okf
{
    /// <summary>
    /// I documenti che MDE crea in un progetto nato OKF o migrato nascono già nella forma compatibile (sprint
    /// 2026-12-13-Progetti-Conformi-A-OKF, F3): <c>type</c> al primo livello e le chiavi di MDE sotto <c>mde:</c>. È la
    /// stessa trasformazione della migrazione, applicata a un documento solo, così le due forme non possono divergere.
    /// </summary>
    public static class OkfNewDocument
    {
        /// <summary>Il progetto scrive i documenti nuovi nella forma compatibile con OKF.</summary>
        public static bool AppliesTo(IProjectMetadataService metadata, string projectRoot) => Applies(metadata.GetOkf(projectRoot));

        private static bool Applies(MdExplorer.Service.Models.OkfConfig okf) => okf != null && (okf.Native || okf.Migrated);

        /// <summary>Come <see cref="Shape(IProjectMetadataService,string,string,string)"/>, per chi ha solo la cartella del progetto.</summary>
        public static string Shape(string projectRoot, string relativePath, string text)
            => Applies(ProjectMetadataService.ReadOkf(projectRoot)) ? ShapeText(relativePath, text) : text;

        /// <summary>Porta alla forma del progetto un documento che MDE ha appena scritto su disco (le conversioni).</summary>
        public static void ShapeFile(string projectRoot, string fullPath)
        {
            if (!Applies(ProjectMetadataService.ReadOkf(projectRoot)) || !System.IO.File.Exists(fullPath)) return;
            var text = System.IO.File.ReadAllText(fullPath);
            var shaped = ShapeText(System.IO.Path.GetRelativePath(projectRoot, fullPath), text);
            if (!ReferenceEquals(shaped, text) && shaped != text) System.IO.File.WriteAllText(fullPath, shaped);
        }

        /// <summary>
        /// Il testo del documento nuovo nella forma del progetto: invariato nei progetti di prima; nella forma compatibile
        /// con OKF negli altri. Un testo che non si riesce a portare alla forma nuova è un errore di MDE: si dice, non si
        /// scrive il documento nella forma vecchia in silenzio.
        /// </summary>
        public static string Shape(IProjectMetadataService metadata, string projectRoot, string relativePath, string text)
        {
            return AppliesTo(metadata, projectRoot) ? ShapeText(relativePath, text) : text;
        }

        private static string ShapeText(string relativePath, string text)
        {
            var result = OkfMigration.Migrate(new OkfFile((relativePath ?? string.Empty).Replace('\\', '/').TrimStart('/'), text));
            if (result.Outcome == OkfMigrationOutcome.Refused)
                throw new System.InvalidOperationException(UiText.Say(
                    $"Il documento nuovo «{relativePath}» non si può scrivere nella forma compatibile con OKF: {result.Reason}",
                    $"The new document «{relativePath}» cannot be written in the OKF-compatible form: {result.Reason}"));
            return result.Outcome == OkfMigrationOutcome.Migrated ? result.NewText : text;
        }
    }
}
