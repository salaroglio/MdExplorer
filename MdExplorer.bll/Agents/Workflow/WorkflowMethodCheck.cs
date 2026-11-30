using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using MdExplorer.Features.Services;

namespace MdExplorer.Features.Agents.Workflow
{
    /// <summary>
    /// I controlli del metodo «prima il workflow, poi gli agenti» (sprint 2026-11-30, F2): ogni variabile arriva a chi la
    /// usa da dove il workflow dice, e prima che la usi. Ogni problema dice <b>che cosa fare</b> (<c>fix</c>), non solo che
    /// cosa non va: è ciò che permette a MarkAgent di correggere da solo e di spiegarlo al cliente.
    /// </summary>
    public static class WorkflowMethodCheck
    {
        /// <summary>Il blocco proposto si legge com'è scritto: «», apostrofi e accenti non diventano \uXXXX.</summary>
        private static readonly JsonSerializerOptions Readable = new() { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

        /// <summary>
        /// Un workflow v4 unito alle schede (<see cref="WorkflowBinder"/>): origini che combaciano con le schede, valori che
        /// arrivano prima di essere usati, valori calcolati che nessuno riceve, variabili che nessuno usa.
        /// </summary>
        public static IList<WorkflowIssue> Check(WorkflowDescriptor wf)
        {
            var issues = new List<WorkflowIssue>();
            if (wf == null || wf.Version < 4) return issues;

            foreach (var (name, origin) in wf.Origins)
            {
                var step = origin.Kind == WorkflowVariableOriginKind.Launch ? null : wf.Step(origin.Step);
                if (step == null || step.IsPerson || !Bound(wf, step)) continue;   // passo che non c'è o persona: lo dice la lettura
                if (origin.Kind == WorkflowVariableOriginKind.Step)
                    ComputedBy(wf, name, step, issues);
                else
                    CarriedByReply(wf, name, origin, step, issues);
            }

            foreach (var gap in WorkflowVariableSources.Unreachable(wf))
            {
                var i = wf.Steps.FindIndex(s => s.Id == gap.StepId);
                var from = gap.Origin == null ? null : wf.Step(gap.Origin.Step);
                // Una risposta da cui non parte nessun passo l'ha già detto CarriedByReply: il valore non entra nel giro.
                if (from == null || gap.Origin.Kind == WorkflowVariableOriginKind.Button && !from.IsPerson
                    && !WorkflowVariableSources.StartedBy(wf, from.Id, gap.Origin.Button).Any()) continue;
                var what = gap.Origin.Kind == WorkflowVariableOriginKind.Step
                    ? UiText.Say($"che calcola '{from.Id}'", $"which '{from.Id}' computes")
                    : UiText.Say($"che porta il pulsante '{gap.Origin.Button}' di '{from.Id}'", $"which the button '{gap.Origin.Button}' of '{from.Id}' carries");
                issues.Add(Error($"steps[{i}]",
                    UiText.Say($"il passo '{gap.StepId}' usa {{{gap.Variable}}}, {what}: '{from.Id}' non viene prima di '{gap.StepId}', e il valore non gli arriverebbe.",
                               $"step '{gap.StepId}' uses {{{gap.Variable}}}, {what}: '{from.Id}' does not come before '{gap.StepId}', and the value would not reach it."),
                    UiText.Say($"fai partire '{gap.StepId}' dopo '{from.Id}' (\"trigger\": {{ \"after\": [\"{from.Id}\"] }}, o dopo un passo che viene dopo '{from.Id}'), oppure togli {{{gap.Variable}}} da '{gap.StepId}'",
                               $"start '{gap.StepId}' after '{from.Id}' (\"trigger\": {{ \"after\": [\"{from.Id}\"] }}, or after a step that comes after '{from.Id}'), or remove {{{gap.Variable}}} from '{gap.StepId}'")));
            }

            for (var i = 0; i < wf.Steps.Count; i++)
            {
                var step = wf.Steps[i];
                if (step.IsPerson || !Bound(wf, step)) continue;
                var skill = wf.Cards.Agents[step.Agent].Skill(step.Skill);
                foreach (var value in (skill.Values ?? new List<Yaml.Models.AgentCardValue>()).Where(v => !step.Computes.ContainsKey(v.Id)))
                    issues.Add(Warning($"steps[{i}].values",
                        UiText.Say($"il lavoro '{skill.Id}' calcola '{value.Id}' ({value.Description}), ma nessuna variabile del giro lo riceve: l'agente lo calcolerebbe per niente.",
                                   $"job '{skill.Id}' computes '{value.Id}' ({value.Description}), but no round variable receives it: the agent would compute it for nothing."),
                        UiText.Say($"dichiara la variabile: \"{value.Id}\": {{ \"description\": …, \"from\": \"{step.Id}\" }}, o collegalo a una che c'è: \"values\": {{ \"{value.Id}\": \"<variabile>\" }}",
                                   $"declare the variable: \"{value.Id}\": {{ \"description\": …, \"from\": \"{step.Id}\" }}, or link it to an existing one: \"values\": {{ \"{value.Id}\": \"<variable>\" }}")));
            }

            var used = wf.Steps.SelectMany(WorkflowVariableSources.Used).ToHashSet(StringComparer.Ordinal);
            foreach (var name in wf.Variables.Keys.Where(n => !used.Contains(n)))
                issues.Add(Warning($"variables.{name}",
                    UiText.Say($"nessun passo usa {{{name}}}: il giro se la porta dietro per niente.", $"no step uses {{{name}}}: the round carries it for nothing."),
                    UiText.Say($"usala in un ingresso, nel \"brief\" o nel \"task\" di un passo, oppure toglila", $"use it in an input, a \"brief\" or a \"task\" of a step, or remove it")));
            return issues;
        }

        /// <summary>
        /// Un workflow v3: le variabili non dicono da dove vengono. Un avviso solo, con il blocco <c>variables</c> della v4 già
        /// compilato dalle origini che MDE deduce: MarkAgent lo applica, il cliente vede che cosa cambia.
        /// </summary>
        public static WorkflowIssue Conversion(WorkflowDescriptor wf)
        {
            if (wf == null || wf.Version != 3 || wf.Variables.Count == 0) return null;
            var deduced = WorkflowVariableSources.DeducedOrigins(wf);
            var block = string.Join(", ", deduced.Select(v =>
                $"{JsonSerializer.Serialize(v.Name, Readable)}: {{ \"description\": {JsonSerializer.Serialize(v.Description, Readable)}, \"from\": {JsonSerializer.Serialize(v.From ?? "?", Readable)} }}"));
            var notes = new List<string>();
            foreach (var v in deduced.Where(v => v.From == null))
                notes.Add(UiText.Say($"{{{v.Name}}} non arriva da nessuna parte: scegli da dove (\"launch\", \"<passo>\" se lo calcola un agente, \"<passo>.<pulsante>\")",
                                     $"{{{v.Name}}} comes from nowhere: choose where from (\"launch\", \"<step>\" if an agent computes it, \"<step>.<button>\")"));
            foreach (var v in deduced.Where(v => v.Ambiguous))
                notes.Add(UiText.Say($"{{{v.Name}}} la portano più pulsanti: in v4 una variabile ha una sola origine, dividila in due",
                                     $"{{{v.Name}}} is carried by more than one button: in v4 a variable has one origin, split it in two"));
            return Warning("mde_workflow",
                UiText.Say("versione 3: le variabili non dicono da dove vengono, e ogni ingresso va collegato a mano. Con la 4 lo dicono, e MDE collega per nome.",
                           "version 3: variables do not say where they come from, and every input is linked by hand. With version 4 they do, and MDE links by name."),
                UiText.Say("\"mde_workflow\": 4 e \"variables\": { ", "\"mde_workflow\": 4 and \"variables\": { ") + block + " }"
                + (notes.Count > 0 ? " — " + string.Join("; ", notes) : ""));
        }

        /// <summary>Il passo di un agente è unito alla sua scheda (il lavoro c'è): altrimenti l'errore l'ha già dato l'unione.</summary>
        private static bool Bound(WorkflowDescriptor wf, WorkflowStep step)
            => step.Agent != null && wf.Cards != null && wf.Cards.Agents.TryGetValue(step.Agent, out var card) && card.Skill(step.Skill) != null;

        /// <summary>«from»: un passo. Il suo lavoro deve calcolare un valore che va alla variabile.</summary>
        private static void ComputedBy(WorkflowDescriptor wf, string name, WorkflowStep step, List<WorkflowIssue> issues)
        {
            // Calcolata; o collegata nel passo a un valore che la scheda non ha, e quell'errore l'ha già dato l'unione.
            if (step.Computes.ContainsValue(name) || step.Values.ContainsValue(name)) return;
            var skill = wf.Cards.Agents[step.Agent].Skill(step.Skill);
            var values = skill.Values ?? new List<Yaml.Models.AgentCardValue>();
            var free = values.Where(v => !step.Computes.ContainsKey(v.Id)).Select(v => v.Id).ToList();
            // Un altro passo la calcola già, con lo stesso nome: quasi sempre è l'origine scritta male (prova con MarkAgent, 30/11).
            var other = wf.Steps.FirstOrDefault(s => s != step && !s.IsPerson && Bound(wf, s)
                && (wf.Cards.Agents[s.Agent].Skill(s.Skill).Values ?? new List<Yaml.Models.AgentCardValue>()).Any(v => v.Id == name));
            issues.Add(Error($"variables.{name}.from",
                UiText.Say($"{{{name}}} la calcola '{step.Id}', ma il lavoro '{skill.Id}' di '{step.Agent}' non calcola nessun valore per lei.",
                           $"{{{name}}} is computed by '{step.Id}', but job '{skill.Id}' of '{step.Agent}' computes no value for it."),
                other != null
                    ? UiText.Say($"la calcola già il passo '{other.Id}' (lavoro '{other.Skill}' di '{other.Agent}'): \"from\": \"{other.Id}\"",
                                 $"step '{other.Id}' already computes it (job '{other.Skill}' of '{other.Agent}'): \"from\": \"{other.Id}\"")
                : free.Count > 0
                    ? UiText.Say($"collega un valore del lavoro nel passo '{step.Id}': \"values\": {{ \"{WorkflowBinder.Closest(name, free).First()}\": \"{name}\" }} (valori liberi: {string.Join(", ", free)})",
                                 $"link a value of the job in step '{step.Id}': \"values\": {{ \"{WorkflowBinder.Closest(name, free).First()}\": \"{name}\" }} (free values: {string.Join(", ", free)})")
                    : UiText.Say($"dichiaralo nella scheda di '{step.Agent}': a2a.skills[{skill.Id}].values: - {{ id: {name}, description: … }}",
                                 $"declare it in the card of '{step.Agent}': a2a.skills[{skill.Id}].values: - {{ id: {name}, description: … }}")));
        }

        /// <summary>«from»: il pulsante di un agente. La sua scheda lo dichiara e lo fa portare, e almeno un passo parte da lì.</summary>
        private static void CarriedByReply(WorkflowDescriptor wf, string name, WorkflowVariableOrigin origin, WorkflowStep step, List<WorkflowIssue> issues)
        {
            var card = wf.Cards.Agents[step.Agent];
            var reply = card.Reply(origin.Button);
            var path = $"variables.{name}.from";
            if (reply == null)
            {
                issues.Add(Error(path, UiText.Say($"la scheda di '{step.Agent}' non dichiara il pulsante '{origin.Button}'.", $"the card of '{step.Agent}' does not declare the button '{origin.Button}'."),
                    card.Replies.Count == 0
                        ? UiText.Say("dichiaralo in a2a.replies della scheda, o scegli un'altra origine", "declare it in a2a.replies of the card, or choose another origin")
                        : UiText.Say("pulsanti della scheda: ", "buttons of the card: ") + string.Join(", ", card.Replies.Select(r => r.Id))));
                return;
            }
            var carried = (reply.Values ?? new List<string>())
                .Concat(new[] { reply.Label, reply.Description, reply.Message }.Where(x => !string.IsNullOrEmpty(x))
                    .SelectMany(x => WorkflowParser.Placeholder.Matches(x).Select(m => m.Groups[1].Value)));
            if (!carried.Contains(name, StringComparer.Ordinal))
                issues.Add(Error(path, UiText.Say($"il pulsante '{reply.Id}' di '{step.Agent}' non porta {{{name}}}.", $"the button '{reply.Id}' of '{step.Agent}' does not carry {{{name}}}."),
                    UiText.Say($"nella scheda: aggiungi '{name}' ai values del pulsante '{reply.Id}'", $"in the card: add '{name}' to the values of the button '{reply.Id}'")));
            if (!WorkflowVariableSources.StartedBy(wf, step.Id, reply.Id).Any())
                issues.Add(Error(path, UiText.Say($"nessun passo parte dal pulsante '{reply.Id}' di '{step.Id}': premendolo, il valore non entrerebbe nel giro.", $"no step starts from the button '{reply.Id}' of '{step.Id}': pressing it, the value would not enter the round."),
                    UiText.Say($"fai partire un passo da lì: \"trigger\": {{ \"reply\": \"{reply.Id}\", \"to\": \"{step.Id}\" }}", $"start a step from it: \"trigger\": {{ \"reply\": \"{reply.Id}\", \"to\": \"{step.Id}\" }}")));
        }

        private static WorkflowIssue Error(string path, string message, string fix) =>
            new() { Severity = WorkflowSeverity.Error, Path = path, Message = message, Fix = fix };

        private static WorkflowIssue Warning(string path, string message, string fix) =>
            new() { Severity = WorkflowSeverity.Warning, Path = path, Message = message, Fix = fix };
    }
}
