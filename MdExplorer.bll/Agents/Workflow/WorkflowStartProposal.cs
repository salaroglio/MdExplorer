using System;
using System.Collections.Generic;
using System.Linq;

namespace MdExplorer.Features.Agents.Workflow
{
    /// <summary>
    /// I valori che MarkAgent propone per avviare un workflow (15/12/2026): li ricava dalla chat, e la finestra di avvio si
    /// apre già compilata. Qui si controlla ciò che è certo: ogni nome è una variabile iniziale del workflow, e quali
    /// variabili restano senza valore. L'avvio lo conferma la persona.
    /// </summary>
    public sealed class WorkflowStartProposal
    {
        /// <summary>I valori proposti, per variabile iniziale, col nome scritto come nel workflow.</summary>
        public IReadOnlyDictionary<string, string> Values { get; init; }
        /// <summary>Le variabili iniziali rimaste senza valore: né proposto qui, né scritto nel workflow.</summary>
        public IReadOnlyList<string> Missing { get; init; }
        /// <summary>Le variabili che la finestra compila col valore proposto dal workflow, perché qui non ne è arrivato uno.</summary>
        public IReadOnlyList<string> FromWorkflow { get; init; }

        /// <summary>
        /// Controlla i valori contro le variabili iniziali. Un nome che non è una variabile iniziale è un errore di chi
        /// propone: si rifiuta dicendo i nomi giusti, non lo si scarta in silenzio.
        /// </summary>
        public static WorkflowStartProposal Build(IReadOnlyList<WorkflowVariableSources.LaunchVariable> variables,
            IReadOnlyDictionary<string, string> values)
        {
            variables ??= Array.Empty<WorkflowVariableSources.LaunchVariable>();
            var proposed = new Dictionary<string, string>(StringComparer.Ordinal);
            var unknown = new List<string>();
            foreach (var pair in values ?? new Dictionary<string, string>())
            {
                var name = (pair.Key ?? "").Trim();
                var variable = variables.FirstOrDefault(v => v.Name == name);
                if (variable == null) { unknown.Add(name); continue; }
                var value = (pair.Value ?? "").Trim();
                if (value.Length == 0) continue;
                // Più documenti: uno per riga, senza righe vuote.
                if (variable.Type == "files")
                    value = string.Join("\n", value.Replace("\r", "").Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0));
                proposed[name] = value;
            }
            if (unknown.Count > 0)
            {
                var names = variables.Count > 0 ? string.Join(", ", variables.Select(v => v.Name)) : "—";
                throw new InvalidOperationException(MdExplorer.Features.Services.UiText.Say(
                    $"{string.Join(", ", unknown)}: non è una variabile iniziale di questo workflow. Le variabili iniziali sono: {names}.",
                    $"{string.Join(", ", unknown)}: not an initial variable of this workflow. The initial variables are: {names}."));
            }
            return new WorkflowStartProposal
            {
                Values = proposed,
                FromWorkflow = variables.Where(v => !proposed.ContainsKey(v.Name) && !string.IsNullOrWhiteSpace(v.Default)).Select(v => v.Name).ToList(),
                Missing = variables.Where(v => !proposed.ContainsKey(v.Name) && string.IsNullOrWhiteSpace(v.Default)).Select(v => v.Name).ToList(),
            };
        }
    }
}
