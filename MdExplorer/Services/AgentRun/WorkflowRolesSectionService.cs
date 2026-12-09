using System;
using System.IO;
using System.Linq;
using System.Text;
using MdExplorer.Features.Agents;
using MdExplorer.Features.Agents.Workflow;

namespace MdExplorer.Services.AgentRun
{
    /// <summary>La sezione «Chi avvia i workflow e chi approva», calcolata per un progetto. MDE NON la scrive: la scrive MarkAgent.</summary>
    public sealed class WorkflowRolesSectionResult
    {
        /// <summary>Il documento delle responsabilità, dalla radice del progetto.</summary>
        public string Document { get; init; }
        /// <summary>La sezione da mettere fra i marcatori, marcatori compresi; null se il progetto non ha workflow (la sezione va tolta).</summary>
        public string Section { get; init; }
        /// <summary>La sezione che c'è adesso nel documento è già questa.</summary>
        public bool UpToDate { get; init; }
        /// <summary>Il documento ha già i marcatori della sezione.</summary>
        public bool HasSection { get; init; }
    }

    /// <summary>
    /// Calcola la sezione «Chi avvia i workflow e chi approva» del documento delle responsabilità (09/12/2026). Il calcolo è
    /// deterministico e sta qui; il documento lo scrive MarkAgent quando la persona glielo chiede (skill mde-ownership), mai MDE
    /// da solo: MDE non modifica i documenti dell'utente.
    /// </summary>
    public interface IWorkflowRolesSectionService
    {
        /// <summary>Throws InvalidOperationException con il motivo, se non si può calcolare (città spenta, documento assente o illeggibile).</summary>
        WorkflowRolesSectionResult Compose(string projectPath);
    }

    public sealed class WorkflowRolesSectionService : IWorkflowRolesSectionService
    {
        private readonly IProjectMetadataService _metadata;

        public WorkflowRolesSectionService(IProjectMetadataService metadata) => _metadata = metadata;

        public WorkflowRolesSectionResult Compose(string projectPath)
        {
            static string Say(string it, string en) => MdExplorer.Features.Services.UiText.Say(it, en);
            var city = _metadata.GetAgentCity(projectPath);
            if (city == null || !city.Enabled)
                throw new InvalidOperationException(Say("La città degli agenti di questo progetto è spenta: non ci sono workflow né responsabilità da leggere.",
                                                        "This project's agent city is off: there are no workflows nor responsibilities to read."));
            if (string.IsNullOrWhiteSpace(city.OwnershipDoc))
                throw new InvalidOperationException(Say("Il progetto non dichiara il documento delle responsabilità (agentCity.ownershipDoc in .development.yml).",
                                                        "The project declares no responsibilities document (agentCity.ownershipDoc in .development.yml)."));
            var document = city.OwnershipDoc.Replace('\\', '/').TrimStart('/');
            var docPath = Path.Combine(projectPath, document);
            if (!File.Exists(docPath))
                throw new InvalidOperationException(Say($"Il documento delle responsabilità '{document}' non c'è.", $"The responsibilities document '{document}' does not exist."));
            var markdown = File.ReadAllText(docPath, Encoding.UTF8);
            var parsed = OwnershipDocParser.Parse(markdown);
            if (!parsed.IsOwnershipDoc)
                throw new InvalidOperationException(Say($"'{document}' non è un documento delle responsabilità (manca 'mde_type: ownership').",
                                                        $"'{document}' is not a responsibilities document ('mde_type: ownership' is missing)."));
            if (parsed.HasErrors)
                throw new InvalidOperationException(Say($"'{document}' ha errori: {string.Join(" ", parsed.Errors)}", $"'{document}' has errors: {string.Join(" ", parsed.Errors)}"));
            var workflows = (city.WorkflowDocs?.Count ?? 0) == 0
                ? Array.Empty<WorkflowDescriptor>()
                : WorkflowDocument.LoadAll(projectPath, city.WorkflowDocs, city.OwnershipDoc, out _).Select(w => w.Descriptor).ToArray();
            var section = WorkflowRolesSection.Render(workflows, parsed.Entries.Concat(parsed.OpenRoles).ToList(), WorkflowRolesSection.IsItalian(markdown));
            var hasSection = markdown.Contains(WorkflowRolesSection.Start, StringComparison.Ordinal);
            return new WorkflowRolesSectionResult
            {
                Document = document,
                Section = section,
                HasSection = hasSection,
                UpToDate = WorkflowRolesSection.Apply(markdown, section) == markdown,
            };
        }
    }
}
