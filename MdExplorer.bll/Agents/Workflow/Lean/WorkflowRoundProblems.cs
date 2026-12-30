using System;
using System.Collections.Generic;
using System.Linq;
using MdExplorer.Features.Services;

namespace MdExplorer.Features.Agents.Workflow.Lean
{
    /// <summary>
    /// Le righe di <c>report</c> (<c>MdeWorkflow.lean</c>) dette alla persona. Sono avvisi, non errori: Lean non c'è su ogni
    /// computer, e lo stesso workflow non può essere valido per uno e non per un altro.
    /// </summary>
    public static class WorkflowRoundProblems
    {
        /// <exception cref="InvalidOperationException">Il risultato non è completo o non si capisce: non vale come «tutto a posto».</exception>
        public static IReadOnlyList<WorkflowIssue> Read(WorkflowDescriptor wf, IEnumerable<string> output)
        {
            var lines = output.Select(l => l.TrimEnd('\r', '\n')).Where(l => l.Length > 0).ToList();
            if (lines.LastOrDefault() != "end") throw new InvalidOperationException("Lean gave no complete result: " + string.Join(" | ", lines.Take(5)));
            var problems = lines.SkipLast(1).Select(l => l.Split('\t')).ToList();
            return problems.Where(p => p[0] != "early").Select(p => One(wf, p))
                // Lo stesso ingresso può aspettare più step: si dice una volta sola, con tutti.
                .Concat(problems.Where(p => p[0] == "early").GroupBy(p => (Step: p[1], Source: p[3])).Select(g => Early(wf, g.Key.Step, g.Key.Source, g.Select(p => p[2]))))
                .ToList();
        }

        private static WorkflowIssue One(WorkflowDescriptor wf, string[] p)
        {
            var step = Step(wf, p[1]);
            if (p[0] == "never")
                return Warning(wf, step,
                    UiText.Say($"«{step.Label}» non parte in nessun giro possibile.", $"«{step.Label}» does not start in any possible round."),
                    UiText.Say("guarda che cosa aspetta: quegli step, o quel pulsante, non arrivano mai", "look at what it waits for: those steps, or that button, never come"));
            if (p[0] != "stuck" || p.Length != 5) throw new InvalidOperationException("Lean gave an unknown line: " + string.Join(" ", p));

            var when = p[3].Split(',', StringSplitOptions.RemoveEmptyEntries).Select(x => Pressed(wf, x))
                .Concat(p[4].Split(',', StringSplitOptions.RemoveEmptyEntries).Select(x => UiText.Say($"«{Step(wf, x).Label}» scartato", $"«{Step(wf, x).Label}» skipped"))).ToList();
            var how = when.Count == 0 ? "" : UiText.Say(" Succede con: ", " It happens with: ") + string.Join(", ", when) + ".";
            return Warning(wf, step,
                UiText.Say($"il giro può fermarsi su «{step.Label}»: gli tocca, ma «{p[2]}» non gli arriverà mai.{how}",
                           $"the round can stop at «{step.Label}»: it is its turn, but «{p[2]}» will never arrive.{how}"),
                UiText.Say($"fai partire '{step.Id}' solo dove '{p[2]}' arriva (per esempio dal pulsante che lo porta), oppure toglilo da '{step.Id}'",
                           $"start '{step.Id}' only where '{p[2]}' arrives (for example from the button that carries it), or remove it from '{step.Id}'"));
        }

        private static WorkflowIssue Early(WorkflowDescriptor wf, string id, string source, IEnumerable<string> inputs)
        {
            var (step, from) = (Step(wf, id), Step(wf, source));
            var names = string.Join(", ", inputs.Distinct().Select(i => $"«{i}»"));
            return Warning(wf, step,
                UiText.Say($"«{step.Label}» può essere chiamato prima che «{from.Label}» gli abbia dato {names}: resta in attesa, e parte solo dopo.",
                           $"«{step.Label}» can be called before «{from.Label}» has given it {names}: it waits, and starts only afterwards."),
                UiText.Say($"se deve aspettarlo, scrivilo: '{source}' in \"after\" con \"wait\": \"all\"; altrimenti togli l'ingresso",
                           $"if it must wait for it, write it: '{source}' in \"after\" with \"wait\": \"all\"; otherwise remove the input"));
        }

        private static string Pressed(WorkflowDescriptor wf, string pressed)
        {
            var dot = pressed.IndexOf('.');
            var step = Step(wf, pressed.Substring(0, dot));
            var button = pressed.Substring(dot + 1);
            var label = step.Outcomes.FirstOrDefault(o => o.Id == button)?.Label ?? button;
            return UiText.Say($"«{label}» in «{step.Label}»", $"«{label}» in «{step.Label}»");
        }

        private static WorkflowStep Step(WorkflowDescriptor wf, string id) => wf.Step(id) ?? throw new InvalidOperationException($"Lean named an unknown step: '{id}'.");

        private static WorkflowIssue Warning(WorkflowDescriptor wf, WorkflowStep step, string message, string fix)
            => new() { Severity = WorkflowSeverity.Warning, Path = $"steps[{wf.Steps.IndexOf(step)}]", Message = message, Fix = fix };
    }
}
