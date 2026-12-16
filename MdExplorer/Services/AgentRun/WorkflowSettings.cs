using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using MdExplorer.Features.Agents.Workflow;
using MdExplorer.Features.Services;

namespace MdExplorer.Services.AgentRun
{
    /// <summary>
    /// Le impostazioni di un workflow (sprint 2026-12-01-Il-Workflow-Al-Centro, D6): le sue variabili e, passo per passo, da
    /// dove riceve il valore ogni parametro dell'agente. È la pagina in cui si fanno i <b>legami</b>, e ciò che si sceglie
    /// finisce nel <c>*.workflow.json</c>. Funziona anche su un workflow che ha errori: è qui che li si corregge.
    /// </summary>
    public static class WorkflowSettings
    {
        public sealed class View
        {
            public string Document { get; init; }
            public string JsonPath { get; init; }
            public string Title { get; init; }
            public int Version { get; init; }
            public bool Valid { get; init; }
            public List<VariableView> Variables { get; init; } = new();
            public List<StepView> Steps { get; init; } = new();
            public List<IssueView> Issues { get; init; } = new();
            /// <summary>Le schede degli agenti degli step che il controllo segnala: quelle da armonizzare con MarkAgent.</summary>
            public List<string> CardsToHarmonize { get; init; } = new();
            /// <summary>Il nome del ramo dei giri (16/12/2026): la parte fissa <c>workflow/&lt;workflow&gt;/</c>.</summary>
            public string BranchBase { get; init; }
            /// <summary>I pezzi dell'ultima parte, in ordine (variabili e <c>@date</c>); vuoto: la data.</summary>
            public List<string> BranchPieces { get; init; } = new();
            /// <summary>Le variabili iniziali di testo: possono diventare pezzi del nome.</summary>
            public List<string> BranchChoices { get; init; } = new();
        }

        public sealed class VariableView
        {
            public string Name { get; init; }
            public string Description { get; init; }
            /// <summary><c>launch</c>, <c>&lt;passo&gt;</c> o <c>&lt;passo&gt;.&lt;pulsante&gt;</c>; null in un workflow v3.</summary>
            public string From { get; init; }
            /// <summary>Data all'avvio del workflow: è una variabile iniziale.</summary>
            public bool Initial { get; init; }
            /// <summary>text, file, dir, files: il tipo che vale (dichiarato, o ricavato dai parametri degli agenti).</summary>
            public string Type { get; init; }
            /// <summary>Il tipo è scritto nel workflow (altrimenti è ricavato).</summary>
            public bool TypeDeclared { get; init; }
            /// <summary>Senza tipo, e gli agenti che la ricevono ne aspettano di diversi: il tipo lo sceglie la persona.</summary>
            public bool TypeConflict { get; init; }
            /// <summary>Il valore proposto all'avvio (solo variabili iniziali); null = nessuno.</summary>
            public string Default { get; init; }
            /// <summary>Dove è usata e da dove nasce: ciò che toglierla o rinominarla tocca.</summary>
            public List<WorkflowVariableUse> Uses { get; init; } = new();
        }

        public sealed class StepView
        {
            public string Id { get; init; }
            public string Label { get; init; }
            public string Agent { get; init; }
            public string Person { get; init; }
            /// <summary>Parte con l'avvio del workflow.</summary>
            public bool First { get; init; }
            /// <summary>Perché i parametri non si conoscono (scheda che manca, senza prompt…); null se ci sono.</summary>
            public string Problem { get; init; }
            public List<ParameterView> Parameters { get; init; } = new();
            /// <summary>Le uscite dei passi che vengono prima, come <c>passo.uscita</c>: ciò che un parametro può ricevere.</summary>
            public List<string> Outputs { get; init; } = new();
            /// <summary>I pulsanti dello step che possono portare un valore: gli esiti di una persona, le risposte della scheda di un agente.</summary>
            public List<string> Buttons { get; init; } = new();
        }

        public sealed class ParameterView
        {
            public string Id { get; init; }
            public string Description { get; init; }
            /// <summary><c>name</c> (per nome), <c>variable</c>, <c>text</c>, <c>from</c>, <c>ask-required</c>, <c>ask-optional</c>, <c>none</c>.</summary>
            public string Kind { get; init; }
            /// <summary>La variabile, il testo, o le uscite separate da virgola.</summary>
            public string Value { get; init; }
            /// <summary>Entry point: che cosa chiedere al responsabile.</summary>
            public string Label { get; init; }
        }

        public sealed class IssueView
        {
            public string Severity { get; init; }
            public string Path { get; init; }
            public string Message { get; init; }
            public string Fix { get; init; }
        }

        public const string KindName = "name", KindVariable = "variable", KindText = "text", KindFrom = "from",
                            KindAskRequired = "ask-required", KindAskOptional = "ask-optional", KindNone = "none";

        private static readonly JsonSerializerOptions Write = new()
        {
            WriteIndented = true,
            Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        };

        /// <summary>Il workflow com'è adesso: variabili, passi con i parametri e i loro legami, e ciò che il controllo dice.</summary>
        public static View Read(string projectPath, string document, string ownershipDoc)
        {
            var jsonPath = WorkflowDocument.JsonPathOf(projectPath, document);
            var text = File.ReadAllText(Full(projectPath, jsonPath));
            var check = WorkflowFile.WithRequiredTypes(WorkflowFile.Read(projectPath, text, ownershipDoc));
            var wf = check.Descriptor;
            JsonObject raw = null;
            try { raw = JsonNode.Parse(text) as JsonObject; } catch (JsonException) { /* lo dice il controllo */ }

            var view = new View
            {
                Document = document.Trim().Replace('\\', '/').TrimStart('/'),
                JsonPath = jsonPath,
                BranchBase = MdExplorer.Features.Agents.Workflow.Scheduler.RoundBranchName.Base(jsonPath),
                Title = wf?.Title,
                Version = wf?.Version ?? 0,
                Valid = check.IsValid,
                Issues = check.Issues.Where(i => i.Severity != WorkflowSeverity.Info).Select(i => new IssueView
                {
                    Severity = i.Severity == WorkflowSeverity.Error ? "error" : "warning", Path = i.Path, Message = i.Message, Fix = i.Fix,
                }).ToList(),
            };
            if (wf == null) return view;
            view.BranchPieces.AddRange(wf.BranchPieces);
            view.BranchChoices.AddRange(MdExplorer.Features.Agents.Workflow.WorkflowVariableSources.AskedAtLaunch(wf).Where(x => x.Type == "text").Select(x => x.Name));
            view.CardsToHarmonize.AddRange(WorkflowHarmonizeBriefing.CardsOf(wf, check.Issues));

            // Prima le iniziali, poi quelle che il giro incontra, step dopo step.
            foreach (var name in WorkflowVariableEdit.InRoundOrder(wf))
            {
                var description = wf.Variables[name];
                var origin = wf.Origins.TryGetValue(name, out var o) ? o : null;
                view.Variables.Add(new VariableView { Name = name, Description = description, From = origin?.ToString(), Initial = origin?.Kind == WorkflowVariableOriginKind.Launch,
                    Type = WorkflowVariableSources.TypeOf(wf, name), TypeDeclared = wf.VariableTypes.ContainsKey(name),
                    TypeConflict = !wf.VariableTypes.ContainsKey(name) && WorkflowVariableSources.DerivedType(wf, name) == null,
                    Default = wf.VariableDefaults.TryGetValue(name, out var proposed) ? proposed : null,
                    Uses = WorkflowVariableEdit.Uses(wf, name) });
            }

            var rawSteps = (raw?["steps"] as JsonArray)?.OfType<JsonObject>().ToList() ?? new List<JsonObject>();
            foreach (var step in wf.Steps.Where(s => s.Id != null))
            {
                var rawInputs = rawSteps.FirstOrDefault(s => (string)s["id"] == step.Id)?["inputs"] as JsonObject;
                string problem = null;
                var parameters = new List<ParameterView>();
                if (!step.IsPerson)
                {
                    var card = wf.Cards != null && step.Agent != null && wf.Cards.Agents.TryGetValue(step.Agent, out var c) ? c : null;
                    var skill = card?.Skills.FirstOrDefault();
                    if (card == null)
                        problem = wf.Cards != null && wf.Cards.Problems.TryGetValue(step.Agent ?? "", out var why) ? why
                            : UiText.Say($"la scheda di '{step.Agent}' non è stata letta: correggi prima gli errori qui sotto.", $"the card of '{step.Agent}' was not read: fix the errors below first.");
                    else if (card.Prompt == null || skill == null)
                        problem = UiText.Say($"'{step.Agent}' non ha ancora il suo prompt: senza, non ha parametri da collegare.", $"'{step.Agent}' has no prompt yet: without it, it has no parameters to link.");
                    else
                        foreach (var input in skill.Inputs ?? new List<Features.Yaml.Models.AgentCardInput>())
                            parameters.Add(Parameter(wf, input.Id, input.Description, rawInputs?[input.Id]));
                }
                view.Steps.Add(new StepView
                {
                    Id = step.Id, Label = step.Label, Agent = step.Agent, Person = step.Person,
                    First = step.Trigger?.Kind == WorkflowTriggerKind.Launch, Problem = problem, Parameters = parameters,
                    Outputs = Before(wf, step.Id).SelectMany(s => s.Outputs.Where(o => o.Id != null).Select(o => s.Id + "." + o.Id)).ToList(),
                    Buttons = step.Agent == null
                        ? step.Outcomes.Where(o => o.Id != null).Select(o => o.Id).ToList()
                        : (wf.Cards != null && wf.Cards.Agents.TryGetValue(step.Agent, out var itsCard) ? itsCard.Replies.Where(r => r.Id != null).Select(r => r.Id).ToList() : new List<string>()),
                });
            }
            return view;
        }

        private static ParameterView Parameter(WorkflowDescriptor wf, string id, string description, JsonNode raw)
        {
            string kind, value = null, label = null;
            if (raw == null)
                kind = wf.Variables.ContainsKey(id) ? KindName : KindNone;
            else if (raw is JsonValue v && v.TryGetValue<string>(out var text))
            {
                var single = WorkflowParser.Placeholder.Match(text);
                if (single.Success && single.Value == text.Trim()) { kind = KindVariable; value = single.Groups[1].Value; }
                else { kind = KindText; value = text; }
            }
            else if (raw is JsonObject o && o["ask"] != null)
            {
                kind = (string)o["ask"] == WorkflowInput.AskOptional ? KindAskOptional : KindAskRequired;
                label = (string)o["label"];
            }
            else if (raw is JsonObject f && f["from"] != null)
            {
                kind = KindFrom;
                value = f["from"] is JsonArray list ? string.Join(", ", list.Select(x => (string)x)) : (string)f["from"];
            }
            else kind = KindNone;
            return new ParameterView { Id = id, Description = description, Kind = kind, Value = value, Label = label };
        }

        /// <summary>I passi che vengono prima di <paramref name="stepId"/>, seguendo i trigger.</summary>
        private static List<WorkflowStep> Before(WorkflowDescriptor wf, string stepId)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var queue = new Queue<string>(new[] { stepId });
            while (queue.Count > 0)
                foreach (var source in wf.Step(queue.Dequeue())?.Trigger?.Sources ?? Enumerable.Empty<string>())
                    if (source != null && source != stepId && seen.Add(source)) queue.Enqueue(source);
            return wf.Steps.Where(s => s.Id != null && seen.Contains(s.Id)).ToList();
        }

        /// <summary>
        /// Scrive nel <c>*.workflow.json</c> da dove riceve il valore un parametro di un passo. <paramref name="kind"/> come in
        /// <see cref="ParameterView.Kind"/>; «per nome» e «non collegato» tolgono la riga.
        /// </summary>
        public static void SetInput(string projectPath, string document, string stepId, string inputId, string kind, string value, string label)
        {
            Edit(projectPath, document, root =>
            {
                var step = (root["steps"] as JsonArray)?.OfType<JsonObject>().FirstOrDefault(s => (string)s["id"] == stepId)
                    ?? throw new InvalidOperationException(UiText.Say($"Lo step '{stepId}' non c'è nel workflow.", $"Step '{stepId}' is not in the workflow."));
                if (string.IsNullOrWhiteSpace(inputId))
                    throw new InvalidOperationException(UiText.Say("Manca il nome del parametro.", "The parameter name is missing."));
                var inputs = step["inputs"] as JsonObject;
                JsonNode node;
                switch (kind)
                {
                    case KindName:
                    case KindNone:
                        node = null;
                        break;
                    case KindVariable:
                        if (string.IsNullOrWhiteSpace(value)) throw new InvalidOperationException(UiText.Say("Scegli la variabile.", "Choose the variable."));
                        node = JsonValue.Create("{" + value.Trim().Trim('{', '}') + "}");
                        break;
                    case KindText:
                        if (string.IsNullOrWhiteSpace(value)) throw new InvalidOperationException(UiText.Say("Scrivi il testo.", "Write the text."));
                        node = JsonValue.Create(value.Trim());
                        break;
                    case KindFrom:
                        var outputs = (value ?? "").Split(',').Select(x => x.Trim()).Where(x => x.Length > 0).ToList();
                        if (outputs.Count == 0) throw new InvalidOperationException(UiText.Say("Scegli il documento di uno step precedente.", "Choose the document of an earlier step."));
                        node = new JsonObject { ["from"] = outputs.Count == 1 ? JsonValue.Create(outputs[0]) : new JsonArray(outputs.Select(x => (JsonNode)JsonValue.Create(x)).ToArray()) };
                        break;
                    case KindAskRequired:
                    case KindAskOptional:
                        var ask = new JsonObject { ["ask"] = kind == KindAskRequired ? WorkflowInput.AskRequired : WorkflowInput.AskOptional };
                        if (!string.IsNullOrWhiteSpace(label)) ask["label"] = label.Trim();
                        node = ask;
                        break;
                    default:
                        throw new InvalidOperationException(UiText.Say($"'{kind}' non è un modo di collegare un parametro.", $"'{kind}' is not a way to link a parameter."));
                }
                if (node == null)
                {
                    inputs?.Remove(inputId);
                    if (inputs != null && inputs.Count == 0) step.Remove("inputs");
                    return;
                }
                if (inputs == null) step["inputs"] = inputs = new JsonObject();
                inputs[inputId] = node;
            });
        }

        /// <summary>
        /// Aggiunge o cambia una <b>variabile iniziale</b> (data all'avvio del workflow), o la toglie. Le variabili dei pulsanti
        /// e quelle calcolate dagli agenti nascono dalle schede e dai passi: si cambiano lì (o con MarkAgent).
        /// </summary>
        public static void SetInitialVariable(string projectPath, string document, string name, string description, bool remove, string type = null)
        {
            Edit(projectPath, document, root =>
            {
                if ((int?)root["mde_workflow"] < 4)
                    throw new InvalidOperationException(UiText.Say("Il workflow è in versione 3: prima va portato alla 4 (lo propone il controllo, lo applica MarkAgent).", "The workflow is version 3: convert it to version 4 first (the check proposes it, MarkAgent applies it)."));
                var key = (name ?? "").Trim();
                if (!System.Text.RegularExpressions.Regex.IsMatch(key, "^[a-z][a-z0-9_]*$"))
                    throw new InvalidOperationException(UiText.Say($"'{key}' non è un nome di variabile: minuscole, cifre e '_', comincia con una lettera.", $"'{key}' is not a variable name: lowercase letters, digits and '_', starting with a letter."));
                var variables = root["variables"] as JsonObject;
                if (remove)
                {
                    variables?.Remove(key);
                    WorkflowBranchPieces.Remove(root, key);
                    return;
                }
                if (string.IsNullOrWhiteSpace(description))
                    throw new InvalidOperationException(UiText.Say("Scrivi che cos'è la variabile.", "Write what the variable is."));
                if (variables == null) root["variables"] = variables = new JsonObject();
                if (variables[key] is JsonObject existing && (string)existing["from"] is { } from && from != "launch")
                    throw new InvalidOperationException(UiText.Say($"{{{key}}} viene da «{from}», non dall'avvio: non è una variabile iniziale.", $"{{{key}}} comes from «{from}», not from the start: it is not an initial variable."));
                var kind = string.IsNullOrWhiteSpace(type) ? null : type.Trim();
                if (kind != null && !WorkflowDescriptor.VariableTypeNames.Contains(kind))
                    throw new InvalidOperationException(UiText.Say($"'{kind}' non è un tipo di variabile: text, file, dir o files.", $"'{kind}' is not a variable type: text, file, dir or files."));
                WorkflowBranchPieces.RefuseNonText(root, key, kind);
                var node = new JsonObject { ["description"] = description.Trim(), ["from"] = "launch" };
                if (kind != null) node["type"] = kind;
                // Senza un tipo nuovo resta quello scritto: il tipo è obbligatorio, cambiare la descrizione non lo toglie.
                else if ((variables[key] as JsonObject)?["type"] is JsonValue keptType) node["type"] = keptType.DeepClone();
                // Il valore proposto resta: qui si cambiano descrizione e tipo.
                if ((variables[key] as JsonObject)?["default"] is JsonValue kept) node["default"] = kept.DeepClone();
                variables[key] = node;
            });
        }

        /// <summary>
        /// Scrive il tipo di dato di una variabile, qualunque sia la sua origine (F1): il tipo è obbligatorio per tutte.
        /// </summary>
        public static void SetVariableType(string projectPath, string document, string name, string type)
        {
            var kind = (type ?? "").Trim();
            if (!WorkflowDescriptor.VariableTypeNames.Contains(kind))
                throw new InvalidOperationException(UiText.Say($"'{kind}' non è un tipo di dato: text, file, dir o files.", $"'{kind}' is not a data type: text, file, dir or files."));
            Edit(projectPath, document, root =>
            {
                var key = (name ?? "").Trim();
                if ((root["variables"] as JsonObject)?[key] is not JsonObject node)
                    throw new InvalidOperationException(UiText.Say($"{{{key}}} non è una variabile del workflow.", $"{{{key}}} is not a variable of the workflow."));
                WorkflowBranchPieces.RefuseNonText(root, key, kind);
                node["type"] = kind;
            });
        }

        /// <summary>
        /// «Scrivi i tipi ricavati»: a ogni variabile senza tipo scrive quello che MDE ricava dai parametri degli agenti
        /// (<see cref="WorkflowVariableSources.TypeOf"/>). Lo chiede la persona; torna le variabili scritte, con il tipo.
        /// </summary>
        public static IReadOnlyList<(string Name, string Type)> WriteDerivedTypes(string projectPath, string document, string ownershipDoc)
        {
            var jsonPath = WorkflowDocument.JsonPathOf(projectPath, document);
            var wf = WorkflowFile.Read(projectPath, File.ReadAllText(Full(projectPath, jsonPath)), ownershipDoc).Descriptor
                     ?? throw new InvalidOperationException(UiText.Say("Il workflow non si legge: prima va sistemato ciò che dice il controllo.", "The workflow cannot be read: first fix what the check reports."));
            // Solo dove gli agenti sono d'accordo: dove non lo sono, decide la persona (il controllo dice chi aspetta che cosa).
            var written = wf.Variables.Keys.Where(n => !wf.VariableTypes.ContainsKey(n))
                            .Select(n => (Name: n, Type: WorkflowVariableSources.DerivedType(wf, n))).Where(x => x.Type != null).ToList();
            if (written.Count == 0) return written;
            Edit(projectPath, document, root =>
            {
                foreach (var (n, t) in written)
                    if ((root["variables"] as JsonObject)?[n] is JsonObject node) node["type"] = t;
            });
            return written;
        }

        /// <summary>
        /// Crea una variabile con la sua origine (<see cref="WorkflowVariableEdit.Create"/>). Torna la scheda dell'agente da
        /// aggiornare, quando l'origine è una sua risposta o un suo valore; null se il JSON basta.
        /// </summary>
        public static string CreateVariable(string projectPath, string document, string name, string description, string from, string type, string ownershipDoc)
        {
            var jsonPath = WorkflowDocument.JsonPathOf(projectPath, document);
            var wf = WorkflowFile.Read(projectPath, File.ReadAllText(Full(projectPath, jsonPath)), ownershipDoc).Descriptor;
            string card = null;
            Edit(projectPath, document, root => card = WorkflowVariableEdit.Create(root, wf, name, description, from, type));
            return card;
        }

        /// <summary>Il contesto per MarkAgent: che cosa dice il controllo, le schede coinvolte, l'eventuale rinomina chiesta.</summary>
        public static string HarmonizeBriefing(string projectPath, string document, string ownershipDoc, string renameFrom, string renameTo)
        {
            var jsonPath = WorkflowDocument.JsonPathOf(projectPath, document);
            var check = WorkflowFile.Read(projectPath, File.ReadAllText(Full(projectPath, jsonPath)), ownershipDoc);
            var rename = string.IsNullOrWhiteSpace(renameFrom) ? ((string, string)?)null : (renameFrom.Trim(), (renameTo ?? "").Trim());
            if (rename == null && !check.Issues.Any(i => i.Severity != WorkflowSeverity.Info))
                throw new InvalidOperationException(UiText.Say("Il controllo non segnala niente: non c'è niente da armonizzare.", "The check reports nothing: there is nothing to bring in line."));
            return WorkflowHarmonizeBriefing.Build(check.Descriptor, document.Trim().Replace('\\', '/').TrimStart('/'), jsonPath, check.Issues.ToList(), rename);
        }

        /// <summary>
        /// Rinomina una variabile in tutto il <c>*.workflow.json</c> (<see cref="WorkflowVariableEdit.Rename"/>). Le schede
        /// degli agenti non si toccano: dove un parametro la riceveva per nome, lo step scrive il legame.
        /// </summary>
        public static void RenameVariable(string projectPath, string document, string name, string newName, string ownershipDoc)
        {
            var jsonPath = WorkflowDocument.JsonPathOf(projectPath, document);
            var wf = WorkflowFile.Read(projectPath, File.ReadAllText(Full(projectPath, jsonPath)), ownershipDoc).Descriptor;
            Edit(projectPath, document, root => WorkflowVariableEdit.Rename(root, wf, name, newName));
        }

        /// <summary>
        /// I valori proposti delle variabili iniziali: quelli dati si scrivono nel workflow (<c>default</c>), uno vuoto si
        /// toglie; le variabili non nominate restano come sono. Solo variabili iniziali che esistono.
        /// </summary>
        public static void SetDefaults(string projectPath, string document, IDictionary<string, string> values)
        {
            if (values == null || values.Count == 0) return;
            Edit(projectPath, document, root =>
            {
                var variables = root["variables"] as JsonObject;
                foreach (var (name, value) in values)
                {
                    if (variables?[name] is not JsonObject variable || (string)variable["from"] != "launch")
                        throw new InvalidOperationException(UiText.Say($"{{{name}}} non è una variabile iniziale di questo workflow: non ha un valore proposto.", $"{{{name}}} is not an initial variable of this workflow: it has no proposed value."));
                    if (string.IsNullOrWhiteSpace(value)) variable.Remove("default");
                    else variable["default"] = value.Trim();
                }
            });
        }

        /// <summary>
        /// I pezzi dell'ultima parte del nome del ramo dei giri (16/12/2026): variabili iniziali di testo e <c>@date</c>, uniti
        /// da «-» (<c>"branch": { "from": [ … ] }</c>). Nessun pezzo: la chiave si toglie, e l'ultima parte è la data.
        /// </summary>
        public static void SetBranchPieces(string projectPath, string document, IReadOnlyList<string> pieces)
        {
            Edit(projectPath, document, root =>
            {
                var list = (pieces ?? Array.Empty<string>()).Where(p => !string.IsNullOrWhiteSpace(p)).Select(p => p.Trim()).ToList();
                if (list.Count == 0) { root.Remove("branch"); return; }
                if (list.Distinct(StringComparer.Ordinal).Count() != list.Count)
                    throw new InvalidOperationException(UiText.Say("Un pezzo del nome del ramo compare due volte.", "A piece of the branch name appears twice."));
                foreach (var name in list.Where(p => p != WorkflowParser.RoundBranchDate))
                {
                    var variable = (root["variables"] as JsonObject)?[name] as JsonObject;
                    if (variable == null || (string)variable["from"] != "launch")
                        throw new InvalidOperationException(UiText.Say($"{{{name}}} non è una variabile iniziale di questo workflow: il nome del ramo non può venire da lì.", $"{{{name}}} is not an initial variable of this workflow: the branch name cannot come from it."));
                    var type = (string)variable["type"];
                    if (type != null && type != "text")
                        throw new InvalidOperationException(UiText.Say($"{{{name}}} è di tipo «{type}»: nel nome di un ramo va un testo.", $"{{{name}}} has type «{type}»: a branch name takes a text."));
                }
                WorkflowBranchPieces.Write(root, list);
            });
        }

        private static void Edit(string projectPath, string document, Action<JsonObject> change)
        {
            var file = Full(projectPath, WorkflowDocument.JsonPathOf(projectPath, document));
            JsonObject root;
            try { root = JsonNode.Parse(File.ReadAllText(file)) as JsonObject; }
            catch (JsonException ex) { throw new InvalidOperationException(UiText.Say($"Il workflow non è JSON valido ({ex.Message}): correggilo prima a mano o con MarkAgent.", $"The workflow is not valid JSON ({ex.Message}): fix it first by hand or with MarkAgent.")); }
            if (root == null)
                throw new InvalidOperationException(UiText.Say("Il workflow non è un oggetto JSON.", "The workflow is not a JSON object."));
            change(root);
            File.WriteAllText(file, root.ToJsonString(Write) + "\n");
        }

        private static string Full(string projectPath, string relative)
            => Path.Combine(projectPath, relative.Replace('/', Path.DirectorySeparatorChar));
    }
}
