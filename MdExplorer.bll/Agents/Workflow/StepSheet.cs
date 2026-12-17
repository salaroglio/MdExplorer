using System;
using System.Collections.Generic;
using System.Linq;
using MdExplorer.Features.Agents.Workflow.Scheduler;
using MdExplorer.Features.Yaml.Models;

namespace MdExplorer.Features.Agents.Workflow
{
    /// <summary>
    /// La scheda di un passo per chi ne risponde («Il passo in vista», D6): le stesse cose che l'incarico dà all'agente,
    /// divise per la persona. Chi le passa il lavoro, che cosa riceve il suo agente e da dove, che cosa deve dare lei
    /// avviando, che cosa farà e consegnerà l'agente, chi approva e chi usa ogni consegna.
    /// </summary>
    public class StepSheet
    {
        public string Step { get; set; }
        public string Label { get; set; }
        public string Agent { get; set; }
        /// <summary>Chi passa il lavoro: i passi che fanno partire questo. Vuoto = lo fa partire chi avvia il workflow.</summary>
        public List<StepSheetNeighbour> From { get; } = new();
        /// <summary>Il pulsante che fa partire il passo, se parte da un pulsante: la sua etichetta.</summary>
        public string Button { get; set; }
        /// <summary>Chi ha premuto quel pulsante in questo giro; null se non è un pulsante o il registro non lo dice.</summary>
        public StepSheetPerson PressedBy { get; set; }
        /// <summary>Con più passi prima: basta il primo che finisce (<c>wait: any</c>).</summary>
        public bool AnyOfFrom { get; set; }
        /// <summary>Gli ingressi del lavoro, nell'ordine della scheda: quelli che l'agente riceve e quelli che dà la persona.</summary>
        public List<StepSheetInput> Inputs { get; } = new();
        /// <summary>Che cosa fa il lavoro, dalla scheda dell'agente.</summary>
        public string Job { get; set; }
        /// <summary>Che cosa il workflow aggiunge al lavoro, con le variabili del giro sostituite.</summary>
        public string Brief { get; set; }
        public List<StepSheetDelivery> Deliveries { get; } = new();
        public List<StepSheetValue> Values { get; } = new();
        /// <summary>I documenti fissi che il lavoro legge sempre, dalla scheda dell'agente.</summary>
        public List<StepSheetRead> Reads { get; } = new();
        /// <summary>Chi approva la consegna: un ruolo scritto nel workflow, o chi risponde dell'agente.</summary>
        public StepSheetApproval Approval { get; set; }
        /// <summary>Perché il passo non può partire (una variabile o un file che manca); null se può.</summary>
        public string Blocked { get; set; }
    }

    /// <summary>Una modifica chiesta e non ancora fatta fra questo passo e un vicino: il passo da vicino la mostra tratteggiata.</summary>
    public class StepSheetPending
    {
        public string Other { get; set; }
        public string OtherLabel { get; set; }
        /// <summary>True: riguarda ciò che il passo riceve (il vicino sta prima); false: ciò che dà (il vicino sta dopo).</summary>
        public bool Incoming { get; set; }
        public string What { get; set; }
        /// <summary>Chi deve farla.</summary>
        public string WaitingFor { get; set; }
    }

    public class StepSheetNeighbour
    {
        public string Step { get; set; }
        public string Label { get; set; }
        /// <summary>L'agente del passo, o il ruolo della persona che lo fa.</summary>
        public string Who { get; set; }
        public bool Person { get; set; }
        /// <summary>Per chi usa una consegna: il parametro in cui la riceve.</summary>
        public string Input { get; set; }
    }

    public class StepSheetRead
    {
        public string Path { get; set; }
        public string Section { get; set; }
        public string Note { get; set; }
    }

    public class StepSheetInput
    {
        /// <summary>Le consegne da cui arriva (ingresso di file): il passo che le scrive, e in <c>Input</c> il nome della consegna.</summary>
        public List<StepSheetNeighbour> Sources { get; } = new();
        public string Id { get; set; }
        public string Description { get; set; }
        /// <summary><c>entry</c> (lo dà chi avvia il passo), <c>files</c> (documenti di altri passi), <c>text</c> (un valore).</summary>
        public string Kind { get; set; }
        /// <summary>Il valore per questo giro; null per i file e per un entry point non ancora dato.</summary>
        public string Value { get; set; }
        public bool Required { get; set; }
        /// <summary>Entry point: che cosa si chiede alla persona.</summary>
        public string Ask { get; set; }
        /// <summary>Un valore: le variabili del giro da cui viene, con la loro origine. Vuota = è scritto fisso nel workflow.</summary>
        public List<StepSheetVariable> Variables { get; } = new();
        public List<StepSheetFile> Files { get; } = new();
    }

    public class StepSheetVariable
    {
        public string Name { get; set; }
        /// <summary><c>launch</c> (chi avvia il workflow), <c>button</c> (un pulsante di un passo), <c>step</c> (la calcola un passo).</summary>
        public string Origin { get; set; }
        public string Step { get; set; }
        public string StepLabel { get; set; }
        public string Button { get; set; }
    }

    public class StepSheetFile
    {
        public string Path { get; set; }
        public string Step { get; set; }
        public string StepLabel { get; set; }
        public string Output { get; set; }
        public string Commit { get; set; }
    }

    public class StepSheetDelivery
    {
        public string Id { get; set; }
        public string Path { get; set; }
        /// <summary><c>writes</c>, <c>updates</c>, <c>downloads</c>.</summary>
        public string Action { get; set; }
        public string Note { get; set; }
        /// <summary>I passi che ricevono questa consegna.</summary>
        public List<StepSheetNeighbour> UsedBy { get; } = new();
    }

    public class StepSheetValue
    {
        public string Id { get; set; }
        public string Description { get; set; }
        /// <summary>La variabile del giro in cui il valore finisce.</summary>
        public string Variable { get; set; }
        public List<StepSheetNeighbour> UsedBy { get; } = new();
    }

    public class StepSheetApproval
    {
        /// <summary>Il ruolo che approva; null se non si sa (nessuna riga delle responsabilità cita l'agente).</summary>
        public string Role { get; set; }
        /// <summary>True: il workflow dà l'approvazione a un ruolo diverso da chi risponde dell'agente (<c>approvalBy</c>).</summary>
        public bool ByWorkflow { get; set; }
        public List<StepSheetPerson> People { get; } = new();
    }

    public class StepSheetPerson
    {
        public string Name { get; set; }
        public string Email { get; set; }
        /// <summary>È la persona che sta guardando la scheda.</summary>
        public bool Me { get; set; }
    }

    public static class StepSheets
    {
        /// <summary>
        /// La scheda dall'incarico che lo schedulatore ha composto per il passo (<see cref="WorkflowScheduler.Resume"/>).
        /// Si calcola quando serve, dal workflow e dal giro di adesso: non si conserva con il messaggio.
        /// </summary>
        /// <param name="round">Il giro, per dire chi ha premuto il pulsante che fa partire il passo. Null = non si dice.</param>
        /// <param name="me">L'email di chi guarda, per dire «tu» fra chi approva. Null = non si dice.</param>
        public static StepSheet Of(WorkflowDescriptor wf, SchedulerAction action, IEnumerable<OwnershipEntry> ownership,
            RoundState round = null, string me = null)
        {
            if (wf == null) throw new ArgumentNullException(nameof(wf));
            var step = action?.Step ?? throw new ArgumentNullException(nameof(action));
            var sheet = new StepSheet
            {
                Step = step.Id, Label = step.Label, Agent = step.Agent,
                Job = Clean(action.SkillDescription), Brief = Clean(action.Brief),
                Blocked = action.Kind == SchedulerActionKind.Blocked ? action.Reason : null,
            };

            foreach (var id in step.Trigger?.Sources ?? Enumerable.Empty<string>())
                if (wf.Step(id) is { } source) sheet.From.Add(Neighbour(source));
            sheet.AnyOfFrom = step.Trigger?.Kind == WorkflowTriggerKind.After && step.Trigger.Wait == WorkflowWait.Any && sheet.From.Count > 1;
            if (step.Trigger?.Kind == WorkflowTriggerKind.Reply)
            {
                sheet.Button = ButtonLabel(wf, step.Trigger.FromStep, step.Trigger.ReplyId, round);
                sheet.PressedBy = PressedBy(round, step.Trigger, ownership);
            }

            foreach (var input in action.Inputs)
            {
                step.Inputs.TryGetValue(input.Id, out var declared);
                var line = new StepSheetInput
                {
                    Id = input.Id, Description = Clean(input.Description), Value = input.Text,
                    Kind = input.Ask != null ? "entry" : input.Files.Count > 0 || declared?.From.Count > 0 ? "files" : "text",
                    Required = input.Ask == WorkflowInput.AskRequired,
                    Ask = input.Ask == null ? null : Clean(input.Label) ?? Clean(input.Description) ?? input.Id,
                };
                // Da quali consegne arriva, com'è scritto nel workflow: vale anche prima che i file ci siano.
                foreach (var reference in declared?.From ?? Enumerable.Empty<string>())
                {
                    var dot = reference.IndexOf('.');
                    if (dot <= 0 || wf.Step(reference.Substring(0, dot)) is not { } producer) continue;
                    var source = Neighbour(producer);
                    source.Input = reference.Substring(dot + 1);
                    line.Sources.Add(source);
                }
                foreach (var f in input.Files)
                    line.Files.Add(new StepSheetFile { Path = f.Path, Step = f.Step, StepLabel = f.StepLabel, Output = f.Output, Commit = f.Commit });
                if (line.Kind == "text" && declared?.Text != null)
                    foreach (var name in WorkflowParser.Placeholder.Matches(declared.Text).Select(m => m.Groups[1].Value).Distinct())
                        line.Variables.Add(Variable(wf, name, round));
                sheet.Inputs.Add(line);
            }

            foreach (var o in action.Outputs)
            {
                var delivery = new StepSheetDelivery { Id = o.Id, Path = o.Path, Action = o.Action, Note = Clean(o.Note) };
                var reference = step.Id + "." + o.Id;
                foreach (var s in wf.Steps)
                    foreach (var i in s.Inputs.Where(i => i.Value.From.Contains(reference)))
                    {
                        var user = Neighbour(s);
                        user.Input = i.Key;
                        delivery.UsedBy.Add(user);
                    }
                sheet.Deliveries.Add(delivery);
            }

            foreach (var v in action.Values)
            {
                step.Computes.TryGetValue(v.Id, out var variable);
                var value = new StepSheetValue { Id = v.Id, Description = Clean(v.Description), Variable = variable };
                if (variable != null)
                    value.UsedBy.AddRange(wf.Steps.Where(s => s.Id != step.Id && Uses(s, variable)).Select(Neighbour));
                sheet.Values.Add(value);
            }

            foreach (var r in step.Reads.Where(r => !WorkflowPlantuml.IsSkill(r.Path)))
                sheet.Reads.Add(new StepSheetRead { Path = r.Path, Section = Clean(r.Section), Note = Clean(r.Note) });

            sheet.Approval = Approval(step, ownership);
            foreach (var p in sheet.Approval.People)
                p.Me = !string.IsNullOrWhiteSpace(me) && string.Equals(p.Email, me.Trim(), StringComparison.OrdinalIgnoreCase);
            return sheet;
        }

        /// <summary>Chi ha premuto, per ultimo, il pulsante che fa partire il passo: dal registro del giro.</summary>
        private static StepSheetPerson PressedBy(RoundState round, WorkflowTrigger trigger, IEnumerable<OwnershipEntry> ownership)
        {
            if (round == null || trigger.FromStep == null || !round.Steps.TryGetValue(trigger.FromStep, out var record)) return null;
            var pressed = record.Events.LastOrDefault(e => e.Type == RoundEventType.Replied
                && string.Equals(e.Reply, trigger.ReplyId, StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(e.By));
            if (pressed == null) return null;
            var email = pressed.By.Trim();
            var name = (ownership ?? Enumerable.Empty<OwnershipEntry>())
                .FirstOrDefault(e => string.Equals(e?.GitEmail?.Trim(), email, StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(e.Responsible))?.Responsible;
            return new StepSheetPerson { Name = name, Email = email };
        }

        private static StepSheetApproval Approval(WorkflowStep step, IEnumerable<OwnershipEntry> ownership)
        {
            var list = ownership?.ToList() ?? new List<OwnershipEntry>();
            var byWorkflow = !string.IsNullOrWhiteSpace(step.ApprovalBy);
            var approval = new StepSheetApproval
            {
                ByWorkflow = byWorkflow,
                Role = byWorkflow ? step.ApprovalBy.Trim() : AgentOwnerRule.RoleOf(list, step.Agent),
            };
            var people = byWorkflow ? AgentOwnerRule.Members(list, step.ApprovalBy) : AgentOwnerRule.Decide(list, step.Agent, null).Owners;
            approval.People.AddRange(people.Select(p => new StepSheetPerson { Name = p.Name, Email = p.Email }));
            return approval;
        }

        private static StepSheetVariable Variable(WorkflowDescriptor wf, string name, RoundState round)
        {
            var v = new StepSheetVariable { Name = name, Origin = "launch" };
            if (!wf.Origins.TryGetValue(name, out var origin)) return v;
            v.Origin = origin.Kind switch
            {
                WorkflowVariableOriginKind.Button => "button",
                WorkflowVariableOriginKind.Step => "step",
                _ => "launch",
            };
            if (origin.Step == null) return v;
            v.Step = origin.Step;
            v.StepLabel = wf.Step(origin.Step)?.Label ?? origin.Step;
            if (origin.Kind == WorkflowVariableOriginKind.Button) v.Button = ButtonLabel(wf, origin.Step, origin.Button, round);
            return v;
        }

        /// <summary>
        /// L'etichetta di un pulsante: l'esito di una persona, o la risposta dichiarata nella scheda dell'agente. I segnaposto
        /// dell'etichetta («Avvia il giro su {codice}») prendono i valori con cui il pulsante è stato premuto in questo giro;
        /// quelli che il giro non ha ancora restano scritti.
        /// </summary>
        internal static string ButtonLabel(WorkflowDescriptor wf, string stepId, string button, RoundState round)
        {
            var source = wf.Step(stepId);
            if (source == null || button == null) return button;
            if (!source.IsAgent)
                return source.Outcomes.FirstOrDefault(o => string.Equals(o.Id, button, StringComparison.OrdinalIgnoreCase))?.Label ?? button;
            var label = wf.Cards != null && wf.Cards.Agents.TryGetValue(source.Agent, out var card) ? card.Reply(button)?.Label : null;
            if (string.IsNullOrWhiteSpace(label)) return button;
            Dictionary<string, string> given = null;
            if (round != null && round.Steps.TryGetValue(stepId, out var record))
                given = record.Events.LastOrDefault(e => e.Type == RoundEventType.Replied
                    && string.Equals(e.Reply, button, StringComparison.OrdinalIgnoreCase))?.Values;
            return WorkflowParser.Placeholder.Replace(label.Trim(),
                m => given != null && given.TryGetValue(m.Groups[1].Value, out var v) && !string.IsNullOrWhiteSpace(v) ? v : m.Value);
        }

        private static bool Uses(WorkflowStep s, string variable)
        {
            bool In(string text) => text != null && WorkflowParser.Placeholder.Matches(text).Any(m => m.Groups[1].Value == variable);
            return In(s.Brief) || In(s.Task) || s.Inputs.Values.Any(i => In(i.Text));
        }

        private static StepSheetNeighbour Neighbour(WorkflowStep s) => new()
        {
            Step = s.Id, Label = s.Label, Person = s.IsPerson, Who = s.Kind switch { WorkflowStepKind.Person => s.Person, WorkflowStepKind.Program => s.Run, _ => s.Agent },
        };

        private static string Clean(string text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();
    }
}
