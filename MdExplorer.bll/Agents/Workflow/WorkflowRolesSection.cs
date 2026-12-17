using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace MdExplorer.Features.Agents.Workflow
{
    /// <summary>
    /// La sezione «Chi avvia i workflow» + «Chi fa e chi approva i passi» del documento delle responsabilità (09-10/12/2026). MDE la
    /// calcola, MarkAgent la scrive: il workflow dice il ruolo (<c>launch.by</c>, <c>approval.by</c>, il ruolo di un passo di una persona), il documento
    /// delle responsabilità dice chi ha il ruolo. Chi apre le responsabilità vede così anche chi avvia e chi approva, senza
    /// scriverlo a mano in due posti. Vive fra due marcatori; il resto del documento non si tocca.
    /// </summary>
    public static class WorkflowRolesSection
    {
        public const string Start = "<!-- mde:workflow-roles:start -->";
        public const string End = "<!-- mde:workflow-roles:end -->";

        /// <summary>Il documento è in italiano se la tabella dei ruoli ha l'intestazione italiana.</summary>
        public static bool IsItalian(string markdown)
            => markdown != null && markdown.IndexOf("| Ruolo", StringComparison.OrdinalIgnoreCase) >= 0;

        /// <summary>La sezione, marcatori compresi. Nessun workflow: null (la sezione non serve).</summary>
        public static string Render(IReadOnlyList<WorkflowDescriptor> workflows, IReadOnlyList<OwnershipEntry> entries, bool italian)
        {
            if (workflows == null || workflows.Count == 0) return null;
            entries ??= Array.Empty<OwnershipEntry>();
            string T(string it, string en) => italian ? it : en;

            string Role(string role)
            {
                var people = entries.Where(e => string.Equals(e.Role?.Trim(), role?.Trim(), StringComparison.OrdinalIgnoreCase))
                    .Select(e => e.Responsible?.Trim()).Where(p => !string.IsNullOrEmpty(p))
                    .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
                return people.Count == 0
                    ? $"{Cell(role)} ({T("nessuno ha il ruolo", "nobody has the role")})"
                    : $"{Cell(role)} ({Cell(string.Join(", ", people))})";
            }
            string AgentOwner(string agent)
            {
                var owners = entries.Where(e => e.Agents.Any(a => string.Equals(a, agent, StringComparison.OrdinalIgnoreCase)))
                    .Select(e => string.IsNullOrWhiteSpace(e.Responsible) ? e.Role : $"{e.Role} ({e.Responsible})")
                    .Where(x => !string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
                return owners.Count == 0 ? T("nessun responsabile", "no owner") : Cell(string.Join(", ", owners));
            }

            string People(string role)
            {
                var people = entries.Where(e => string.Equals(e.Role?.Trim(), role?.Trim(), StringComparison.OrdinalIgnoreCase))
                    .Select(e => e.Responsible?.Trim()).Where(p => !string.IsNullOrEmpty(p))
                    .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
                return people.Count == 0 ? T("nessuno ha il ruolo", "nobody has the role") : Cell(string.Join(", ", people));
            }
            string Title(WorkflowDescriptor wf)
                => string.IsNullOrWhiteSpace(wf.Title) ? T("Workflow senza titolo", "Untitled workflow") : wf.Title.Trim();
            var ordered = workflows.OrderBy(w => w.Title, StringComparer.CurrentCultureIgnoreCase).ToList();

            // Due tabelle (10/12/2026): chi avvia sta in una tabella sua, una riga per ruolo; poi i passi di ogni workflow.
            var sb = new StringBuilder();
            sb.AppendLine(Start);
            sb.AppendLine(T("## Chi avvia i workflow", "## Who starts the workflows"));
            sb.AppendLine();
            sb.AppendLine(T("| Workflow | Ruolo | Persone |", "| Workflow | Role | People |"));
            sb.AppendLine("|---|---|---|");
            foreach (var wf in ordered)
            {
                if (wf.LaunchBy.Count == 0)
                    sb.AppendLine($"| {Cell(Title(wf))} | — | {T("chiunque abbia il progetto", "anyone who has the project")} |");
                foreach (var role in wf.LaunchBy)
                    sb.AppendLine($"| {Cell(Title(wf))} | {Cell(role)} | {People(role)} |");
            }
            sb.AppendLine();
            sb.AppendLine(T("## Chi fa e chi approva gli step", "## Who does and who approves the steps"));
            foreach (var wf in ordered)
            {
                sb.AppendLine();
                sb.AppendLine("### " + Title(wf));
                sb.AppendLine();
                sb.AppendLine(T("| Step | Lo fa | Lo approva |", "| Step | Done by | Approved by |"));
                sb.AppendLine("|---|---|---|");
                foreach (var step in wf.Steps)
                {
                    string doneBy, approvedBy;
                    if (!string.IsNullOrWhiteSpace(step.Agent))
                    {
                        doneBy = $"`{step.Agent}` — {AgentOwner(step.Agent)}";
                        approvedBy = string.IsNullOrWhiteSpace(step.ApprovalBy)
                            ? T("chi risponde dell'agente", "the agent's owner")
                            : Role(step.ApprovalBy);
                    }
                    else
                    {
                        // Una persona o un programma: ne risponde un ruolo, e i documenti entrano con l'esito.
                        doneBy = string.IsNullOrWhiteSpace(step.Role) ? "—"
                            : step.IsProgram ? $"`{step.Run}` — {Role(step.Role)}" : Role(step.Role);
                        approvedBy = "—";
                    }
                    sb.AppendLine($"| {Cell(step.Label)} | {doneBy} | {approvedBy} |");
                }
            }
            sb.Append(End);
            return sb.ToString();
        }

        /// <summary>
        /// Il documento con la sezione al suo posto: fra i marcatori se ci sono, altrimenti in fondo. <paramref name="section"/>
        /// null toglie la sezione. Le righe vanno a capo come nel resto del documento.
        /// </summary>
        public static string Apply(string markdown, string section)
        {
            markdown ??= "";
            var newline = markdown.Contains("\r\n") ? "\r\n" : "\n";
            if (section != null) section = section.Replace("\r\n", "\n").Replace("\n", newline);
            var s = markdown.IndexOf(Start, StringComparison.Ordinal);
            var e = s < 0 ? -1 : markdown.IndexOf(End, s, StringComparison.Ordinal);
            if (s >= 0 && e > s)
            {
                var before = markdown.Substring(0, s);
                var after = markdown.Substring(e + End.Length);
                if (section != null) return before + section + after;
                return before.TrimEnd('\r', '\n') + newline + after.TrimStart('\r', '\n');
            }
            if (section == null) return markdown;
            return markdown.TrimEnd('\r', '\n') + newline + newline + section + newline;
        }

        private static string Cell(string text) => (text ?? "").Replace("|", "\\|").Replace("\r", " ").Replace("\n", " ").Trim();
    }
}
