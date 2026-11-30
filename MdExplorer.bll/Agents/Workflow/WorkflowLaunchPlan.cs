using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace MdExplorer.Features.Agents.Workflow
{
    /// <summary>
    /// Che cosa comporta lanciare a mano un agente che apre il giro di un workflow (il suo passo ha <c>trigger.launch</c>):
    /// le variabili da chiedere a chi lancia (<see cref="WorkflowVariableSources.AskedAtLaunch"/>) e gli ingressi del primo
    /// passo, compilati con quei valori.
    ///
    /// <para>
    /// 30/11/2026: prima la finestra di lancio dava solo un testo libero, i valori servivano a scrivere il prompt e poi si
    /// perdevano; il giro si apriva senza variabili e i passi dopo restavano fermi per sempre. Ora la finestra li chiede per
    /// nome, il giro li tiene nell'evento di avvio, e il primo agente li riceve come i passi dopo ricevono i loro.
    /// </para>
    /// </summary>
    public sealed class WorkflowLaunchPlan
    {
        public string WorkflowTitle { get; init; }
        public WorkflowStep Step { get; init; }
        public IReadOnlyList<WorkflowVariableSources.LaunchVariable> Variables { get; init; } = Array.Empty<WorkflowVariableSources.LaunchVariable>();

        /// <summary>Il piano del lancio di <paramref name="agentName"/> nel workflow; null se lì non ha un passo di lancio.</summary>
        public static WorkflowLaunchPlan For(WorkflowDescriptor wf, string agentName)
        {
            var step = wf?.Steps.FirstOrDefault(s => s.Trigger?.Kind == WorkflowTriggerKind.Launch
                                                    && string.Equals(s.Agent, agentName, StringComparison.OrdinalIgnoreCase));
            if (step == null) return null;
            return new WorkflowLaunchPlan
            {
                WorkflowTitle = string.IsNullOrWhiteSpace(wf.Title) ? null : wf.Title,
                Step = step,
                Variables = WorkflowVariableSources.AskedAtLaunch(wf),
            };
        }

        /// <summary>Le variabili chieste che in <paramref name="values"/> mancano o sono vuote.</summary>
        public IReadOnlyList<string> Missing(IReadOnlyDictionary<string, string> values)
            => Variables.Where(v => values == null || !values.TryGetValue(v.Name, out var x) || string.IsNullOrWhiteSpace(x))
                        .Select(v => v.Name).ToList();

        /// <summary>I valori da tenere nel giro: solo quelli chiesti, ripuliti dagli spazi ai bordi.</summary>
        public Dictionary<string, string> Kept(IReadOnlyDictionary<string, string> values)
        {
            var kept = new Dictionary<string, string>(StringComparer.Ordinal);
            if (values == null) return kept;
            foreach (var v in Variables)
                if (values.TryGetValue(v.Name, out var x) && !string.IsNullOrWhiteSpace(x))
                    kept[v.Name] = x.Trim();
            return kept;
        }

        /// <summary>
        /// Gli ingressi del primo passo con i valori del lancio, e le indicazioni del workflow: come
        /// <see cref="AgentTexts.Assignment"/> li dà ai passi dopo. Null se il passo non ha né ingressi scritti né brief.
        /// </summary>
        public string InputsText(string lang, IReadOnlyDictionary<string, string> values, string roundId)
        {
            string Say(string it, string en) => AgentTexts.Pick(lang, it, en);
            string Fill(string text) => WorkflowParser.Placeholder.Replace(text, m =>
                values != null && values.TryGetValue(m.Groups[1].Value, out var x) && !string.IsNullOrWhiteSpace(x) ? x.Trim() : m.Value);

            var written = Step.Inputs.Where(kv => kv.Value.Text != null).ToList();
            if (written.Count == 0 && string.IsNullOrWhiteSpace(Step.Brief)) return null;

            var text = new StringBuilder(Say($"Il workflow «{WorkflowTitle ?? Step.Label}» ti dà questi valori",
                                             $"The workflow «{WorkflowTitle ?? Step.Label}» gives you these values"));
            if (written.Count > 0)
            {
                text.Append(Say("\n\nIngressi:", "\n\nInputs:"));
                foreach (var (name, input) in written) text.Append("\n- " + name + ": " + Fill(input.Text));
            }
            if (!string.IsNullOrWhiteSpace(Step.Brief))
                text.Append(Say("\n\nIndicazioni del workflow: ", "\n\nWorkflow notes: ") + Fill(Step.Brief).Trim());
            if (!string.IsNullOrWhiteSpace(roundId))
                text.Append(Say($"\n\nGiro {roundId}, passo «{Step.Label}».", $"\n\nRound {roundId}, step «{Step.Label}»."));
            return text.ToString();
        }
    }
}
