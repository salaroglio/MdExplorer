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
                            Outcome = "outcome", Computed = "computed", Reply = "reply", Argument = "argument";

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
    /// <summary>
    /// I pezzi del nome del ramo dei giri nel JSON del workflow (<c>"branch": { "from": … }</c>, 16/12/2026): si leggono e si
    /// scrivono qui, così rinominare o togliere una variabile li tiene allineati.
    /// </summary>
    public static class WorkflowBranchPieces
    {
        public static List<string> Of(JsonObject root)
        {
            var from = (root?["branch"] as JsonObject)?["from"];
            if (from is JsonValue one && one.TryGetValue<string>(out var single)) return new List<string> { single.Trim() };
            return (from as JsonArray)?.Select(x => x is JsonValue v && v.TryGetValue<string>(out var s) ? s.Trim() : null).Where(s => s != null).ToList() ?? new List<string>();
        }

        /// <summary>Scrive i pezzi; nessun pezzo: la chiave si toglie (l'ultima parte del nome torna la data).</summary>
        public static void Write(JsonObject root, IEnumerable<string> pieces)
        {
            var list = pieces.ToList();
            if (list.Count == 0) { root.Remove("branch"); return; }
            var from = new JsonArray();
            foreach (var p in list) from.Add(p);
            root["branch"] = new JsonObject { ["from"] = from };
        }

        /// <summary>Una variabile che cambia nome resta pezzo del nome del ramo, col nome nuovo.</summary>
        public static void Rename(JsonObject root, string from, string to)
        {
            var pieces = Of(root);
            if (pieces.Contains(from)) Write(root, pieces.Select(p => p == from ? to : p));
        }

        /// <summary>Una variabile tolta esce dai pezzi del nome del ramo.</summary>
        public static void Remove(JsonObject root, string name)
        {
            var pieces = Of(root);
            if (pieces.Contains(name)) Write(root, pieces.Where(p => p != name));
        }

        /// <summary>Throws se la variabile è un pezzo del nome del ramo e il tipo nuovo non è un testo.</summary>
        public static void RefuseNonText(JsonObject root, string name, string type)
        {
            if (type == null || type == "text" || !Of(root).Contains(name)) return;
            throw new InvalidOperationException(UiText.Say(
                $"{{{name}}} è un pezzo del nome del ramo dei giri: nel nome di un ramo va un testo, non «{type}». Prima toglila dai pezzi in «Ramo del giro».",
                $"{{{name}}} is a piece of the round branch name: a branch name takes a text, not «{type}». First remove it from the pieces in «Round branch»."));
        }
    }

    public static class WorkflowVariableEdit
    {
        public static readonly Regex Name = new("^[a-z][a-z0-9_]*$", RegexOptions.Compiled);

        /// <summary>
        /// Le variabili nell'ordine in cui il giro le incontra: prima le iniziali, poi quelle che nascono negli step, dal primo
        /// step in giù seguendo i trigger (uno step viene dopo tutti quelli da cui parte). A pari posizione vale l'ordine degli
        /// step nel file, poi quello in cui le variabili sono dichiarate. Quelle senza un'origine valida vanno in fondo.
        /// </summary>
        public static List<string> InRoundOrder(WorkflowDescriptor wf)
        {
            if (wf == null) return new List<string>();
            var index = wf.Steps.Where(s => s.Id != null).Select((s, i) => (s.Id, i)).ToDictionary(x => x.Id, x => x.i, StringComparer.Ordinal);
            // Quanti step vengono prima, seguendo i trigger all'indietro: un antenato ne ha sempre meno dei suoi discendenti.
            int Depth(string stepId)
            {
                var seen = new HashSet<string>(StringComparer.Ordinal);
                var queue = new Queue<string>(new[] { stepId });
                while (queue.Count > 0)
                    foreach (var source in wf.Step(queue.Dequeue())?.Trigger?.Sources ?? Enumerable.Empty<string>())
                        if (source != null && source != stepId && seen.Add(source)) queue.Enqueue(source);
                return seen.Count;
            }
            (int, int, int) Rank(string name)
            {
                if (!wf.Origins.TryGetValue(name, out var o) || o == null) return (2, 0, 0);
                if (o.Kind == WorkflowVariableOriginKind.Launch) return (0, 0, 0);
                if (o.Step == null || !index.TryGetValue(o.Step, out var at)) return (2, 0, 0);
                return (1, Depth(o.Step), at);
            }
            // OrderBy è stabile: a pari rango resta l'ordine della dichiarazione.
            return wf.Variables.Keys.OrderBy(Rank).ToList();
        }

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
                // Lo step programma la riceve in un argomento (sprint «Lo step programma»): detail = la posizione, da 1.
                for (var i = 0; i < step.Args.Count; i++)
                    if (Cites(step.Args[i], name)) uses.Add(Use(WorkflowVariableUse.Argument, (i + 1).ToString()));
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

            // La dichiarazione, al suo posto nell'elenco; e il nome del ramo dei giri, se ne è un pezzo.
            WorkflowBranchPieces.Rename(root, from, to);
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
                if (step["args"] is JsonArray args)
                    for (var i = 0; i < args.Count; i++)
                        if (args[i] is JsonValue a && a.TryGetValue<string>(out var s) && Cites(s, from))
                            args[i] = JsonValue.Create(Replace(s, from, to));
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

        /// <summary>
        /// Crea una variabile con la sua origine: <c>launch</c> (iniziale), <c>&lt;step&gt;.&lt;pulsante&gt;</c> (la porta un pulsante)
        /// o <c>&lt;step&gt;</c> (la calcola l'agente dello step). Scrive solo il JSON. L'esito di una persona riceve il valore qui;
        /// la risposta o il valore di un agente si dichiarano nella sua scheda, che è un documento dell'utente: torna il
        /// percorso della scheda da aggiornare (la sistema MarkAgent su richiesta), o null se il JSON basta.
        /// </summary>
        public static string Create(JsonObject root, WorkflowDescriptor wf, string name, string description, string from, string type)
        {
            if (wf == null)
                throw new InvalidOperationException(UiText.Say("Il workflow non si legge: prima va sistemato ciò che dice il controllo.", "The workflow cannot be read: first fix what the check reports."));
            if ((int?)root["mde_workflow"] < 4)
                throw new InvalidOperationException(UiText.Say("Il workflow è in versione 3: prima va portato alla 4 (lo propone il controllo, lo applica MarkAgent).", "The workflow is version 3: convert it to version 4 first (the check proposes it, MarkAgent applies it)."));
            var key = (name ?? "").Trim();
            if (!Name.IsMatch(key))
                throw new InvalidOperationException(UiText.Say($"'{key}' non è un nome di variabile: minuscole, cifre e '_', comincia con una lettera.", $"'{key}' is not a variable name: lowercase letters, digits and '_', starting with a letter."));
            if (string.IsNullOrWhiteSpace(description))
                throw new InvalidOperationException(UiText.Say("Scrivi che cos'è la variabile.", "Write what the variable is."));
            if (root["variables"] is JsonObject there && there.ContainsKey(key))
                throw new InvalidOperationException(UiText.Say($"{{{key}}} c'è già nel workflow: scegli un altro nome.", $"{{{key}}} is already in the workflow: choose another name."));

            var origin = (from ?? "").Trim();
            // Il tipo di dato è obbligatorio per ogni variabile, qualunque sia l'origine (sprint 2026-12-15-Tipo-Di-Dato-Obbligatorio).
            var kind = (type ?? "").Trim();
            if (!WorkflowDescriptor.VariableTypeNames.Contains(kind))
                throw new InvalidOperationException(kind.Length == 0
                    ? UiText.Say("Scegli il tipo di dato della variabile: un testo, un documento, una cartella o più documenti.", "Choose the variable's data type: a text, a document, a folder or several documents.")
                    : UiText.Say($"'{kind}' non è un tipo di dato: text, file, dir o files.", $"'{kind}' is not a data type: text, file, dir or files."));
            var node = new JsonObject { ["description"] = description.Trim(), ["from"] = origin, ["type"] = kind };
            string card = null;
            if (origin != "launch")
            {
                var dot = origin.IndexOf('.');
                var stepId = dot < 0 ? origin : origin.Substring(0, dot);
                var button = dot < 0 ? null : origin.Substring(dot + 1);
                var step = wf.Step(stepId);
                if (step == null)
                    throw new InvalidOperationException(UiText.Say($"'{stepId}' non è uno step di questo workflow. Gli step sono: {string.Join(", ", wf.Steps.Where(s => s.Id != null).Select(s => s.Id))}.",
                        $"'{stepId}' is not a step of this workflow. The steps are: {string.Join(", ", wf.Steps.Where(s => s.Id != null).Select(s => s.Id))}."));
                if (button == null)
                {
                    if (step.Agent == null)
                        throw new InvalidOperationException(UiText.Say($"Lo step '{stepId}' è di una persona: una persona porta un valore con un pulsante, non lo calcola.", $"Step '{stepId}' belongs to a person: a person carries a value with a button, does not compute it."));
                    card = Card(wf, step)?.Path;
                }
                else if (step.Agent != null)
                {
                    var agentCard = Card(wf, step);
                    if (agentCard?.Reply(button) == null)
                        throw new InvalidOperationException(UiText.Say(
                            $"'{button}' non è una risposta dichiarata nella scheda dell'agente '{step.Agent}'. Le sue risposte: {(agentCard?.Replies.Count > 0 ? string.Join(", ", agentCard.Replies.Select(r => r.Id)) : "nessuna")}.",
                            $"'{button}' is not a reply declared in the card of agent '{step.Agent}'. Its replies: {(agentCard?.Replies.Count > 0 ? string.Join(", ", agentCard.Replies.Select(r => r.Id)) : "none")}."));
                    card = agentCard.Path;
                }
                else
                {
                    // L'esito di una persona è scritto nel workflow: riceve il valore qui.
                    var stepNode = (root["steps"] as JsonArray)?.OfType<JsonObject>().FirstOrDefault(s => (string)s["id"] == stepId);
                    var outcome = (stepNode?["outcomes"] as JsonArray)?.OfType<JsonObject>().FirstOrDefault(o => (string)o["id"] == button);
                    if (outcome == null)
                        throw new InvalidOperationException(UiText.Say($"'{button}' non è un pulsante dello step '{stepId}'. I suoi pulsanti: {string.Join(", ", step.Outcomes.Select(o => o.Id))}.",
                            $"'{button}' is not a button of step '{stepId}'. Its buttons: {string.Join(", ", step.Outcomes.Select(o => o.Id))}."));
                    if (outcome["values"] is not JsonArray values) outcome["values"] = values = new JsonArray();
                    values.Add(key);
                }
            }
            if (root["variables"] is not JsonObject variables) root["variables"] = variables = new JsonObject();
            variables[key] = node;
            return card;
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
