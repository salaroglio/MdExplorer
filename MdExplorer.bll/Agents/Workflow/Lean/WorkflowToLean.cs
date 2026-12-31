using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace MdExplorer.Features.Agents.Workflow.Lean
{
    /// <summary>
    /// Scrive un workflow, già unito alle schede, come lo vuole la libreria <c>MdeWorkflow.lean</c>. La traduzione è fissa,
    /// senza AI. MDE non esegue Lean: qui si prepara solo il testo.
    /// </summary>
    public static class WorkflowToLean
    {
        /// <summary>La libreria con le regole dello schedulatore.</summary>
        public static string Library()
        {
            const string name = "MdExplorer.Features.Agents.Workflow.Lean.MdeWorkflow.lean";
            using var stream = typeof(WorkflowToLean).Assembly.GetManifestResourceStream(name)
                ?? throw new InvalidOperationException($"embedded resource '{name}' is missing.");
            using var reader = new StreamReader(stream, Encoding.UTF8);
            return reader.ReadToEnd();
        }

        /// <summary>Un file Lean completo: la libreria, il workflow e la richiesta del risultato.</summary>
        public static string Program(WorkflowDescriptor wf)
            => Library() + "\nopen MdeWorkflow\n\n" + Definition(wf, "workflow") + "\n#eval report workflow\n";

        /// <param name="name">Il nome della definizione in Lean: lettere, cifre e «_».</param>
        public static string Definition(WorkflowDescriptor wf, string name)
        {
            if (wf == null) throw new ArgumentNullException(nameof(wf));
            if (!Regex.IsMatch(name ?? "", @"\A[A-Za-z][A-Za-z0-9_]*\z")) throw new ArgumentException($"'{name}' is not a Lean name.", nameof(name));
            if (wf.Cards == null && wf.Steps.Any(s => s.IsAgent))
                throw new InvalidOperationException("the workflow is not bound to its agents' cards: read it with WorkflowFile, not WorkflowParser alone.");
            return $"def {name} : Workflow := [\n" + string.Join(",\n", wf.Steps.Select(s => "  " + Step(wf, s))) + "]\n";
        }

        private static string Step(WorkflowDescriptor wf, WorkflowStep step)
        {
            var kind = step.Kind switch
            {
                WorkflowStepKind.Agent => ".agent",
                WorkflowStepKind.Person => ".person",
                WorkflowStepKind.Program => ".program",
                _ => throw new InvalidOperationException($"step '{step.Id}': kind {step.Kind}"),
            };
            // Sotto un agente contano solo i pulsanti da cui parte qualcosa: agli altri risponde l'agente, il giro non cambia.
            var buttons = step.IsPerson
                ? step.Outcomes.Select(o => o.Id)
                : wf.Steps.Where(s => s.Trigger?.Kind == WorkflowTriggerKind.Reply && s.Trigger.FromStep == step.Id).Select(s => s.Trigger.ReplyId).Distinct();
            return $"{{ id := {Text(step.Id)}, kind := {kind}, trigger := {Trigger(step)}, needs := {List(Needs(wf, step))}, " +
                   $"buttons := {List(buttons.Select(Text))}, optional := {(step.Optional ? "true" : "false")} }}";
        }

        private static string Trigger(WorkflowStep step)
        {
            var t = step.Trigger ?? throw new InvalidOperationException($"step '{step.Id}' has no trigger.");
            return t.Kind switch
            {
                WorkflowTriggerKind.Launch => ".launch",
                WorkflowTriggerKind.Reply => $".button {Text(t.FromStep)} {Text(t.ReplyId)}",
                WorkflowTriggerKind.After => (t.Wait == WorkflowWait.Any ? ".afterAny " : ".afterAll ") + List(t.After.Select(Text)),
                _ => throw new InvalidOperationException($"step '{step.Id}': trigger {t.Kind}"),
            };
        }

        private static IEnumerable<string> Needs(WorkflowDescriptor wf, WorkflowStep step)
        {
            foreach (var (name, input) in step.Inputs.Where(i => i.Value.From.Count > 0))
                yield return $"({Text(name)}, .files {List(input.From.Select(f => Text(f.Substring(0, f.IndexOf('.')))))})";

            // Gli argomenti di uno step programma sono testi come gli altri: senza un loro valore lo step non parte.
            var used = WorkflowVariableSources.Used(step)
                .Concat(step.Args.SelectMany(a => WorkflowParser.Placeholder.Matches(a ?? "").Select(m => m.Groups[1].Value)));
            foreach (var name in used.Distinct(StringComparer.Ordinal))
            {
                wf.Origins.TryGetValue(name, out var origin);
                if (origin?.Kind == WorkflowVariableOriginKind.Launch) continue;   // la dà chi avvia: c'è sempre
                yield return $"({Text(name)}, {Source(wf, name, origin)})";
            }
        }

        private static string Source(WorkflowDescriptor wf, string name, WorkflowVariableOrigin origin)
        {
            var step = origin == null ? null : wf.Step(origin.Step);
            if (step == null) return ".nobody";
            if (origin.Kind == WorkflowVariableOriginKind.Step) return $".computed {Text(step.Id)}";
            if (step.IsPerson && step.Outcomes.FirstOrDefault(o => o.Id == origin.Button)?.Values.Contains(name) != true) return ".nobody";
            return $".pressed {Text(step.Id)} {Text(origin.Button)}";
        }

        private static string List(IEnumerable<string> items) => "[" + string.Join(", ", items) + "]";

        /// <summary>
        /// Una stringa di Lean. I nomi vengono da un file del progetto e un file Lean può eseguire comandi: niente di ciò che
        /// c'è scritto deve poter uscire dalle virgolette.
        /// </summary>
        public static string Text(string value)
        {
            var text = new StringBuilder("\"");
            // Per caratteri interi, non per metà: due emoji diverse devono restare diverse. Una metà da sola diventa U+FFFD.
            foreach (var c in (value ?? throw new ArgumentNullException(nameof(value))).EnumerateRunes())
                text.Append(c.Value is '"' or '\\' ? "\\" + c : Rune.IsControl(c) ? $"\\u{c.Value:x4}" : c.ToString());
            return text.Append('"').ToString();
        }
    }
}
