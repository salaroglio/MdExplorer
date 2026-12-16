using System;
using System.IO;

namespace MdExplorer.Features.Agents.Workflow
{
    /// <summary>
    /// Lo schema JSON del workflow (sprint 2026-12-15-Tipo-Di-Dato-Obbligatorio, F3): il formato di un
    /// <c>*.workflow.json</c> per chi lo scrive fuori da MDE (un editor, un altro strumento). Il controllo che fa fede resta
    /// <see cref="WorkflowParser"/> con l'unione delle schede, che vede anche ciò che uno schema non vede e dà il rimedio
    /// (D7); un test tiene allineati schema e parser. Incorporato nella libreria; MDE ne scrive una copia nella cartella di
    /// sistema del progetto (<c>.md/schemas/</c>), fuori da git e fuori dal perimetro di OKF (D3).
    /// </summary>
    public static class WorkflowSchema
    {
        public const string FileName = "workflow-4.schema.json";
        private const string ResourceName = "MdExplorer.Features.Agents.Workflow.Schemas." + FileName;

        private static readonly Lazy<string> Text = new(() =>
        {
            using var stream = typeof(WorkflowSchema).Assembly.GetManifestResourceStream(ResourceName)
                ?? throw new InvalidOperationException($"Manca lo schema del workflow incorporato ({ResourceName}). / The embedded workflow schema is missing ({ResourceName}).");
            using var reader = new StreamReader(stream);
            return reader.ReadToEnd();
        });

        /// <summary>Il testo dello schema.</summary>
        public static string Json => Text.Value;

        /// <summary>Dove sta la copia nel progetto: <c>.md/schemas/workflow-4.schema.json</c>.</summary>
        public static string ProjectCopyPath(string projectRoot) => Path.Combine(projectRoot, ".md", "schemas", FileName);

        /// <summary>
        /// Scrive la copia nel progetto se manca o è diversa (un MDE più nuovo la aggiorna). Restituisce true se l'ha scritta.
        /// </summary>
        public static bool WriteProjectCopy(string projectRoot)
        {
            var path = ProjectCopyPath(projectRoot);
            if (File.Exists(path) && File.ReadAllText(path) == Json) return false;
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, Json);
            return true;
        }
    }
}
