using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using MdExplorer.Features.Services;

namespace MdExplorer.Features.Agents.Workflow
{
    /// <summary>Un punto del workflow in cui una variabile è usata o nasce.</summary>
    public sealed class WorkflowVariableUse
    {
        public const string Parameter = "parameter", Input = "input", Task = "task", Brief = "brief",
                            Outcome = "outcome", Computed = "computed", Reply = "reply";

        public string Step { get; init; }
        public string StepLabel { get; init; }
        /// <summary>L'agente dello step; null se lo step è di una persona.</summary>
        public string Agent { get; init; }
        /// <summary>
        /// <c>parameter</c> (il parametro dell'agente con lo stesso nome la riceve), <c>input</c> (un ingresso scritto la cita),
        /// <c>task</c>, <c>brief</c>, <c>outcome</c> (la porta l'esito di una persona), <c>computed</c> (la calcola l'agente),
        /// <c>reply</c> (la porta una risposta dell'agente, dichiarata nella sua scheda).
        /// </summary>
        public string Kind { get; init; }
        /// <summary>Il parametro, l'ingresso, l'esito, il valore della scheda o la risposta; null per compito e brief.</summary>
        public string Detail { get; init; }
        /// <summary>La scheda dell'agente, quando l'uso passa da lei (parametro, valore calcolato, risposta).</summary>
        public string Card { get; init; }
    }

    /// <summary>
    /// Le modifiche a una variabile che toccano più punti del <c>*.workflow.json</c> (sprint 2026-12-15, variabili del workflow):
    /// dove è usata, e la rinomina. Lavora solo sul JSON: le schede degli agenti sono documenti dell'utente e non si toccano
    /// qui (le armonizza MarkAgent su richiesta).
    /// </summary>
    public static class WorkflowVariableEdit
    {
        public static readonly Regex Name = new("^[a-z][a-z0-9_]*$", RegexOptions.Compiled);

        /// <summary>Tutti i punti in cui <paramref name="name"/> è usata o nasce, nell'ordine degli step.</summary>
        public static List<WorkflowVariableUse> Uses(WorkflowDescriptor wf, string name)
        {
            var uses = new List<WorkflowVariableUse>();
            if (wf == null || string.IsNullOrEmpty(name)) return uses;
            wf.Origins.TryGetValue(name, out var origin);
            foreach (var step in wf.Steps.Where(s => s.Id != null))
            {
                var card = Card(wf, step);
                WorkflowVariableUse Use(string kind, string detail = null, bool viaCard = false) => new()
                {
                    Step = step.Id, StepLabel = step.Label ?? step.Id, Agent = step.Agent, Kind = kind, Detail = detail, Card = viaCard ? card?.Path : null,
                };
                if (Cites(step.Task, name)) uses.Add(Use(WorkflowVariableUse.Task));
                if (Cites(step.Brief, name)) uses.Add(Use(WorkflowVariableUse.Brief));
                foreach (var (id, input) in step.Inputs.Where(kv => !kv.Value.Implicit && Cites(kv.Value.Text, name)))
                    uses.Add(Use(WorkflowVariableUse.Input, id));
                // Il legame «per nome»: il parametro dell'agente si chiama come la variabile e lo step non scrive altro.
                if (ByName(step, name)) uses.Add(Use(WorkflowVariableUse.Parameter, name, viaCard: true));
                foreach (var outcome in step.Outcomes.Where(o => o.Values.Contains(name, StringComparer.Ordinal)))
                    uses.Add(Use(WorkflowVariableUse.Outcome, outcome.Id));
                foreach (var (value, variable) in step.Values.Where(kv => kv.Value == name))
                    uses.Add(Use(WorkflowVariableUse.Computed, value, viaCard: true));
                // Il valore calcolato «per nome»: la scheda dichiara un valore che si chiama come la variabile.
                if (ComputedByName(origin, step, name)) uses.Add(Use(WorkflowVariableUse.Computed, name, viaCard: true));
                if (ReplyOfAgent(wf, origin) && origin.Step == step.Id)
                    uses.Add(Use(WorkflowVariableUse.Reply, origin.Button, viaCard: true));
            }
            return uses;
        }

        /// <summary>
        /// Rinomina una variabile in tutto il workflow: la dichiarazione, le <c>{variabile}</c> in compiti, brief e ingressi,
        /// gli esiti e i valori calcolati che la portano. Dove un parametro di un agente la riceveva «per nome», lo step
        /// scrive il legame (<c>"parametro": "{nuovo}"</c>): la scheda resta com'è e l'agente riceve lo stesso valore.
        /// </summary>
        public static void Rename(JsonObject root, WorkflowDescriptor wf, string name, string newName)
        {
            var from = (name ?? "").Trim();
            var to = (newName ?? "").Trim();
            if (root["variables"] is not JsonObject variables || !variables.ContainsKey(from))
                throw new InvalidOperationException(UiText.Say($"{{{from}}} non è una variabile del workflow.", $"{{{from}}} is not a variable of the workflow."));
            if (!Name.IsMatch(to))
                throw new InvalidOperationException(UiText.Say($"'{to}' non è un nome di variabile: minuscole, cifre e '_', comincia con una lettera.", $"'{to}' is not a variable name: lowercase letters, digits and '_', starting with a letter."));
            if (to == from) return;
            if (variables.ContainsKey(to))
                throw new InvalidOperationException(UiText.Say($"{{{to}}} c'è già nel workflow: scegli un altro nome.", $"{{{to}}} is already in the workflow: choose another name."));
            if (wf == null)
                throw new InvalidOperationException(UiText.Say("Il workflow ha errori che impediscono di leggerlo: correggili prima di rinominare.", "The workflow has errors that prevent reading it: fix them before renaming."));
            if (wf.Origins.TryGetValue(from, out var origin) && ReplyOfAgent(wf, origin))
                throw new InvalidOperationException(UiText.Say(
                    $"{{{from}}} la porta la risposta «{origin.Button}» dell'agente '{wf.Step(origin.Step)?.Agent}': il nome è scritto nella sua scheda. Va rinominata lì e nel workflow insieme: chiedilo a MarkAgent.",
                    $"{{{from}}} is carried by the reply «{origin.Button}» of agent '{wf.Step(origin.Step)?.Agent}': the name is written in its card. Rename it there and in the workflow together: ask MarkAgent."));

            // La dichiarazione, al suo posto nell'elenco.
            var declared = variables.ToList();
            foreach (var kv in declared) variables.Remove(kv.Key);
            foreach (var kv in declared) variables[kv.Key == from ? to : kv.Key] = kv.Value;

            foreach (var step in (root["steps"] as JsonArray)?.OfType<JsonObject>() ?? Enumerable.Empty<JsonObject>())
            {
                var parsed = wf.Step((string)step["id"]);
                // Prima il legame per nome, letto sul workflow com'era.
                if (parsed != null && ByName(parsed, from))
                {
                    if (step["inputs"] is not JsonObject inputs) step["inputs"] = inputs = new JsonObject();
                    inputs[from] = JsonValue.Create("{" + to + "}");
                }
                // Lo stesso per il valore calcolato per nome: il valore della scheda tiene il suo nome, lo step dice dove va.
                if (parsed != null && ComputedByName(origin, parsed, from))
                {
                    if (step["values"] is not JsonObject values) step["values"] = values = new JsonObject();
                    values[from] = JsonValue.Create(to);
                }
                foreach (var key in new[] { "task", "brief" })
                    if (step[key] is JsonValue text && text.TryGetValue<string>(out var s) && Cites(s, from))
                        step[key] = JsonValue.Create(Replace(s, from, to));
                if (step["inputs"] is JsonObject written)
                    foreach (var kv in written.ToList())
                        if (kv.Value is JsonValue v && v.TryGetValue<string>(out var s) && Cites(s, from))
                            written[kv.Key] = JsonValue.Create(Replace(s, from, to));
                if (step["values"] is JsonObject computed)
                    foreach (var kv in computed.ToList())
                        if (kv.Value is JsonValue v && v.TryGetValue<string>(out var s) && s == from)
                            computed[kv.Key] = JsonValue.Create(to);
                foreach (var outcome in (step["outcomes"] as JsonArray)?.OfType<JsonObject>() ?? Enumerable.Empty<JsonObject>())
                    if (outcome["values"] is JsonArray carried)
                        for (var i = 0; i < carried.Count; i++)
                            if (carried[i] is JsonValue v && v.TryGetValue<string>(out var s) && s == from)
                                carried[i] = JsonValue.Create(to);
            }
        }

        private static bool ReplyOfAgent(WorkflowDescriptor wf, WorkflowVariableOrigin origin)
            => origin?.Kind == WorkflowVariableOriginKind.Button && wf.Step(origin.Step)?.Agent != null;

        private static bool ComputedByName(WorkflowVariableOrigin origin, WorkflowStep step, string name)
            => origin?.Kind == WorkflowVariableOriginKind.Step && origin.Step == step.Id && !step.Values.Values.Contains(name, StringComparer.Ordinal);

        /// <summary>Unendo workflow e schede, il legame per nome diventa un ingresso <see cref="WorkflowInput.Implicit"/>.</summary>
        private static bool ByName(WorkflowStep step, string name)
            => step.Inputs.TryGetValue(name, out var input) && input.Implicit;

        private static WorkflowCard Card(WorkflowDescriptor wf, WorkflowStep step)
            => wf.Cards != null && step.Agent != null && wf.Cards.Agents.TryGetValue(step.Agent, out var card) ? card : null;

        private static bool Cites(string text, string name)
            => text != null && WorkflowParser.Placeholder.Matches(text).Any(m => m.Groups[1].Value == name);

        private static string Replace(string text, string from, string to)
            => WorkflowParser.Placeholder.Replace(text, m => m.Groups[1].Value == from ? "{" + to + "}" : m.Value);
    }
}
