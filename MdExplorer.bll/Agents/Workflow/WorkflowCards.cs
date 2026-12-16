using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using MdExplorer.Features.Services;
using MdExplorer.Features.Yaml;
using MdExplorer.Features.Yaml.Models;

namespace MdExplorer.Features.Agents.Workflow
{
    /// <summary>
    /// Le interfacce delle schede che un workflow nomina (D8): per ogni agente il percorso della scheda, i suoi lavori con
    /// ingressi, documenti letti e uscite, e i pulsanti. È ciò che il workflow unisce ai suoi passi, ed è anche ciò che un
    /// giro salva accanto al workflow: una scheda cambiata a giro aperto non cambia il giro (domanda 7 dello sprint v3).
    /// </summary>
    public class WorkflowCardSet
    {
        private static readonly JsonSerializerOptions Json = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
            WriteIndented = true,
        };

        /// <summary>Le schede lette, per nome dell'agente.</summary>
        public Dictionary<string, WorkflowCard> Agents { get; set; } = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>Gli agenti la cui scheda non si è potuta leggere, con il motivo.</summary>
        public Dictionary<string, string> Problems { get; set; } = new(StringComparer.OrdinalIgnoreCase);

        public string ToJson() => JsonSerializer.Serialize(this, Json);

        public static WorkflowCardSet FromJson(string json)
        {
            var set = JsonSerializer.Deserialize<WorkflowCardSet>(json, Json)
                      ?? throw new InvalidOperationException(UiText.Say("le schede salvate nel giro sono vuote.", "the cards saved in the round are empty."));
            // Il dizionario letto dal JSON confronta i nomi con le maiuscole: si rifà come quello di Load.
            return new WorkflowCardSet
            {
                Agents = new Dictionary<string, WorkflowCard>(set.Agents ?? new(), StringComparer.OrdinalIgnoreCase),
                Problems = new Dictionary<string, string>(set.Problems ?? new(), StringComparer.OrdinalIgnoreCase),
            };
        }

        /// <summary>Le schede degli agenti nominati, lette dal progetto. Una scheda che manca o non si legge va in <see cref="Problems"/>.</summary>
        public static WorkflowCardSet Load(string projectRoot, IEnumerable<string> agents) => Load(ProjectFiles.Disk(projectRoot), agents);

        /// <summary>Le schede degli agenti nominati, lette dai file del progetto: la cartella o un commit (F4a).</summary>
        public static WorkflowCardSet Load(ProjectFiles files, IEnumerable<string> agents)
        {
            var set = new WorkflowCardSet();
            var parser = new YamlAgentCardParser();
            foreach (var agent in agents.Where(a => !string.IsNullOrWhiteSpace(a)).Distinct(StringComparer.OrdinalIgnoreCase))
            {
                var found = FindCard(files, agent, out var problem);
                if (found == null)
                {
                    set.Problems[agent] = problem;
                    continue;
                }
                var parsed = parser.GetDescriptor(files.ReadText(found));
                if (!parsed.IsValid || parsed.Card == null)
                {
                    set.Problems[agent] = UiText.Say($"la scheda '{found}' non si legge: {parsed.RegistrationError ?? "manca il blocco a2a:"}",
                        $"the card '{found}' cannot be read: {parsed.RegistrationError ?? "the a2a: block is missing"}");
                    continue;
                }
                if (!string.Equals(parsed.Card.Name, agent, StringComparison.OrdinalIgnoreCase))
                {
                    set.Problems[agent] = UiText.Say($"la scheda '{found}' si chiama '{parsed.Card.Name}', non '{agent}'.", $"the card '{found}' is named '{parsed.Card.Name}', not '{agent}'.");
                    continue;
                }
                set.Agents[agent] = new WorkflowCard
                {
                    Path = found,
                    Skills = parsed.Card.Skills?.ToList() ?? new List<AgentCardSkill>(),
                    Replies = parsed.Card.Replies?.ToList() ?? new List<AgentCardReply>(),
                    Prompt = parsed.Prompt,
                };
            }
            return set;
        }

        /// <summary>
        /// La scheda di un agente, dalla radice del progetto: <c>&lt;nome&gt;.agent.md</c>, prima nel posto solito
        /// (<c>.github/agents</c>) poi ovunque nel progetto, mai nelle scrivanie degli agenti. Null, con il motivo, se non
        /// c'è o se ce n'è più d'una: non si sceglie a caso.
        /// </summary>
        public static string FindCard(string projectRoot, string agent, out string problem) => FindCard(ProjectFiles.Disk(projectRoot), agent, out problem);

        /// <summary>La scheda di un agente nei file del progetto: la cartella o un commit (F4a). Stesse regole.</summary>
        public static string FindCard(ProjectFiles files, string agent, out string problem)
        {
            problem = null;
            if (!files.DirectoryExists(""))
            {
                problem = UiText.Say($"la cartella del progetto '{files.Where}' non esiste.", $"the project folder '{files.Where}' does not exist.");
                return null;
            }
            var fileName = agent + ".agent.md";
            if (files.FileExists(".github/agents/" + fileName)) return ".github/agents/" + fileName;

            var found = files.FindByName(fileName, new[] { ".git", ".worktrees", "node_modules", ".md" }, 2);
            if (found.Count == 1) return found[0];
            problem = found.Count == 0
                ? UiText.Say($"nel progetto non c'è la scheda '{fileName}'.", $"the project has no card '{fileName}'.")
                : UiText.Say($"nel progetto ci sono più schede '{fileName}': ne serve una sola.", $"the project has more than one card '{fileName}': only one is allowed.");
            return null;
        }
    }

    /// <summary>L'interfaccia di una scheda: dove sta, i suoi lavori, i suoi pulsanti.</summary>
    public class WorkflowCard
    {
        public string Path { get; set; }
        public List<AgentCardSkill> Skills { get; set; } = new();
        public List<AgentCardReply> Replies { get; set; } = new();
        /// <summary>
        /// Il prompt dell'agente con i suoi <c>&lt;parametri&gt;</c>: quando il
        /// workflow avvia l'agente, l'incarico è questo prompt con i parametri riempiti. Sta nella copia che il giro salva:
        /// un prompt cambiato a giro aperto non cambia il giro.
        /// </summary>
        public string Prompt { get; set; }

        public AgentCardSkill Skill(string id) => Skills.FirstOrDefault(s => s.Id == id);
        public AgentCardReply Reply(string id) => Replies.FirstOrDefault(r => string.Equals(r.Id, id, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// L'unione del workflow con le schede (D8): ogni passo di un agente prende dalla sua skill le uscite e i documenti
    /// letti, e si controlla che i puntini combacino — ogni ingresso della skill riceve un valore e uno solo, le uscite
    /// nominate esistono, i pulsanti sono proposti dal lavoro sotto cui stanno e i loro valori arrivano al giro.
    /// </summary>
    public static class WorkflowBinder
    {
        public static IList<WorkflowIssue> Bind(WorkflowDescriptor wf, WorkflowCardSet cards)
        {
            var issues = new List<WorkflowIssue>();
            if (wf == null) return issues;
            wf.Cards = cards;

            for (var i = 0; i < wf.Steps.Count; i++)
            {
                var step = wf.Steps[i];
                if (step.IsPerson || step.Agent == null) continue;
                var path = $"steps[{i}]";
                if (!cards.Agents.TryGetValue(step.Agent, out var card))
                {
                    issues.Add(Error($"{path}.agent", cards.Problems.TryGetValue(step.Agent, out var why)
                        ? why
                        : UiText.Say($"la scheda di '{step.Agent}' non è stata letta.", $"the card of '{step.Agent}' was not read.")));
                    continue;
                }
                // «Un agente, un lavoro»: il passo nomina l'agente, e il lavoro è il suo, l'unico della scheda.
                step.Skill = card.Skills[0].Id;
                if (card.Prompt == null)
                {
                    issues.Add(Error($"{path}.agent", UiText.Say($"la scheda di '{step.Agent}' ({card.Path}) non ha il suo prompt: è il modo in cui l'agente lavora, e il workflow riempie i suoi parametri.", $"the card of '{step.Agent}' ({card.Path}) has no prompt: it is how the agent works, and the workflow fills its parameters."),
                        UiText.Say("scrivi il prompt dell'agente (sezione «## Prompt template» in fondo alla scheda, con «## Parameters» e i <parametri>): skill mde-agent", "write the agent's prompt (section «## Prompt template» at the end of the card, with «## Parameters» and the <parameters>): skill mde-agent")));
                    continue;
                }
                var skill = card.Skills[0];

                var declared = skill.Inputs ?? new List<AgentCardInput>();
                foreach (var input in declared.Where(d => !step.Inputs.ContainsKey(d.Id)))
                {
                    // v4: un ingresso col nome di una variabile del giro la riceve senza scriverlo; il controllo lo mostra.
                    if (wf.Variables.ContainsKey(input.Id))
                    {
                        step.Inputs[input.Id] = new WorkflowInput { Text = "{" + input.Id + "}", Implicit = true };
                        issues.Add(Info($"{path}.inputs", UiText.Say($"l'ingresso '{input.Id}' del lavoro '{skill.Id}' riceve la variabile {{{input.Id}}}: stesso nome.", $"the input '{input.Id}' of job '{skill.Id}' receives the variable {{{input.Id}}}: same name.")));
                        continue;
                    }
                    issues.Add(Error($"{path}.inputs", UiText.Say($"l'ingresso '{input.Id}' del lavoro '{skill.Id}' non riceve niente ({input.Description}).", $"the input '{input.Id}' of job '{skill.Id}' receives nothing ({input.Description})."),
                        UiText.Say($"aggiungi \"{input.Id}\": un testo con le {{variabili}} o {{ \"from\": \"step.uscita\" }}", $"add \"{input.Id}\": a text with {{variables}} or {{ \"from\": \"step.output\" }}")
                              + (wf.Variables.Count > 0 ? UiText.Say(" — variabili del giro: ", " — round variables: ") + string.Join(", ", Closest(input.Id, wf.Variables.Keys)) : "")));
                }
                BindValues(wf, step, skill, path, issues);
                foreach (var name in step.Inputs.Keys.Where(n => declared.All(d => d.Id != n)))
                    issues.Add(Error($"{path}.inputs.{name}", UiText.Say($"il lavoro '{skill.Id}' di '{step.Agent}' non ha l'ingresso '{name}'.", $"job '{skill.Id}' of '{step.Agent}' has no input '{name}'."),
                        declared.Count == 0
                            ? UiText.Say("il lavoro non dichiara ingressi: ciò che vuoi aggiungere va nel \"brief\"", "the job declares no inputs: what you want to add goes in the \"brief\"")
                            : UiText.Say("ingressi del lavoro: ", "inputs of the job: ") + string.Join(", ", declared.Select(d => d.Id))));

                step.Outputs.Clear();
                step.Produces.Clear();
                foreach (var o in skill.Outputs ?? new List<AgentCardOutput>())
                {
                    step.Outputs.Add(new WorkflowOutput { Id = o.Id, Path = o.Path, Note = o.Note, Action = o.Action ?? "writes" });
                    step.Produces.Add(o.Path);
                }
                step.Reads.Clear();
                foreach (var rd in skill.Reads ?? new List<AgentCardRead>())
                    step.Reads.Add(new WorkflowRead { Path = rd.Path, Section = rd.Section, Note = rd.Note });

                if (step.ApprovalBy != null && step.Outputs.Count == 0)
                    issues.Add(Error($"{path}.approval", UiText.Say($"il lavoro '{skill.Id}' non consegna documenti: non c'è niente da approvare.", $"job '{skill.Id}' delivers no documents: there is nothing to approve."),
                        UiText.Say("togli \"approval\", o dichiara le uscite del lavoro nella scheda", "remove \"approval\", or declare the job's outputs in the card")));
            }

            for (var i = 0; i < wf.Steps.Count; i++)
            {
                var step = wf.Steps[i];
                CheckReply(wf, cards, step, $"steps[{i}]", issues);
                foreach (var (name, input) in step.Inputs)
                    for (var k = 0; k < input.From.Count; k++)
                    {
                        var dot = input.From[k].IndexOf('.');
                        var source = wf.Step(input.From[k].Substring(0, dot));
                        var output = input.From[k].Substring(dot + 1);
                        // Un passo sconosciuto lo dice già la lettura; uno di un agente senza scheda, l'errore sulla scheda.
                        if (source == null || (!source.IsPerson && (source.Agent == null || !cards.Agents.ContainsKey(source.Agent)))) continue;
                        if (source.Outputs.Any(o => o.Id == output)) continue;
                        var where = input.From.Count == 1 ? $"steps[{i}].inputs.{name}.from" : $"steps[{i}].inputs.{name}.from[{k}]";
                        issues.Add(Error(where, UiText.Say($"lo step '{source.Id}' non ha l'uscita '{output}'.", $"step '{source.Id}' has no output '{output}'."),
                            source.Outputs.Count == 0
                                ? UiText.Say($"'{source.Id}' non consegna documenti", $"'{source.Id}' delivers no documents")
                                : UiText.Say("uscite dello step: ", "outputs of the step: ") + string.Join(", ", source.Outputs.Select(o => o.Id))));
                    }
            }

            // Un ciclo ripete un lavoro finché non è approvato, o lo fa un numero di volte approvando ogni giro: senza uscite
            // non c'è niente da approvare, e il ciclo non finirebbe mai.
            for (var l = 0; l < wf.Loops.Count; l++)
                for (var j = 0; j < wf.Loops[l].Steps.Count; j++)
                {
                    var step = wf.Step(wf.Loops[l].Steps[j]);
                    if (step == null || step.IsPerson || step.Agent == null || !cards.Agents.ContainsKey(step.Agent) || step.Outputs.Count > 0) continue;
                    if (cards.Agents[step.Agent].Skill(step.Skill) == null) continue;
                    issues.Add(Error($"loops[{l}].steps[{j}]", UiText.Say($"lo step '{step.Id}' non consegna documenti: un ciclo aspetta un'approvazione che non arriverebbe.", $"step '{step.Id}' delivers no documents: a loop waits for an approval that would never come."),
                        UiText.Say("togli lo step dal ciclo, o dichiara le uscite del lavoro nella scheda", "remove the step from the loop, or declare the job's outputs in the card")));
                }

            // Le origini sono dichiarate, e i controlli del metodo dicono che cosa fare (errori, non avvisi).
            issues.AddRange(WorkflowMethodCheck.Check(wf));
            return issues;
        }

        /// <summary>Un pulsante sotto il messaggio di un agente: lo dichiara la scheda, lo propone il lavoro, i suoi valori arrivano al giro.</summary>
        private static void CheckReply(WorkflowDescriptor wf, WorkflowCardSet cards, WorkflowStep step, string path, List<WorkflowIssue> issues)
        {
            var t = step.Trigger;
            if (t?.Kind != WorkflowTriggerKind.Reply || t.ReplyId == null || t.FromStep == null) return;
            var source = wf.Step(t.FromStep);
            if (source == null || source.IsPerson || source.Agent == null || !cards.Agents.TryGetValue(source.Agent, out var card)) return;
            var skill = card.Skill(source.Skill);
            if (skill == null) return;

            var reply = card.Reply(t.ReplyId);
            if (reply == null)
            {
                issues.Add(Error($"{path}.trigger.reply", UiText.Say($"la scheda di '{source.Agent}' non dichiara la risposta '{t.ReplyId}'.", $"the card of '{source.Agent}' does not declare the reply '{t.ReplyId}'."),
                    card.Replies.Count == 0
                        ? UiText.Say("aggiungila in a2a.replies della scheda", "add it to a2a.replies in the card")
                        : UiText.Say("risposte dichiarate: ", "declared replies: ") + string.Join(", ", card.Replies.Select(d => d.Id))));
                return;
            }
            if (skill.Replies == null || !skill.Replies.Contains(reply.Id, StringComparer.OrdinalIgnoreCase))
                issues.Add(Error($"{path}.trigger.reply", UiText.Say($"il lavoro '{skill.Id}' di '{source.Agent}' non propone la risposta '{t.ReplyId}': il pulsante non comparirebbe.", $"job '{skill.Id}' of '{source.Agent}' does not propose the reply '{t.ReplyId}': the button would never appear."),
                    UiText.Say($"aggiungi '{reply.Id}' a replies del lavoro '{skill.Id}' nella scheda", $"add '{reply.Id}' to the replies of job '{skill.Id}' in the card")));

            // I valori del pulsante diventano variabili del giro: ognuno deve essere dichiarato, o si perderebbe.
            var carried = (reply.Values ?? new List<string>())
                .Concat(new[] { reply.Label, reply.Description, reply.Message }
                    .Where(x => !string.IsNullOrEmpty(x))
                    .SelectMany(x => WorkflowParser.Placeholder.Matches(x).Select(m => m.Groups[1].Value)))
                .Distinct(StringComparer.Ordinal).ToList();
            // Una variabile ha una sola origine; un pulsante che ne porta una che viene da altrove la riempirebbe due volte.
            foreach (var name in carried.Where(n => wf.Origins.TryGetValue(n, out var o)
                                                        && !(o.Kind == WorkflowVariableOriginKind.Button && o.Step == source.Id && string.Equals(o.Button, reply.Id, StringComparison.OrdinalIgnoreCase))))
                    issues.Add(Error($"{path}.trigger.reply",
                        UiText.Say($"il pulsante '{t.ReplyId}' porta {{{name}}}, che viene da «{wf.Origins[name]}»: una variabile ha una sola origine.",
                                   $"the button '{t.ReplyId}' carries {{{name}}}, which comes from «{wf.Origins[name]}»: a variable has one origin."),
                        UiText.Say($"se è il pulsante a darla: \"from\": \"{source.Id}.{reply.Id}\"; altrimenti dai al valore del pulsante un altro nome",
                                   $"if the button gives it: \"from\": \"{source.Id}.{reply.Id}\"; otherwise give the button's value another name")));
            foreach (var name in carried.Where(n => !wf.Variables.ContainsKey(n)))
                issues.Add(Error($"{path}.trigger.reply",
                    UiText.Say($"il pulsante '{t.ReplyId}' porta il valore '{{{name}}}', che non è una variabile del workflow: agli step successivi non arriverebbe.",
                        $"the button '{t.ReplyId}' carries the value '{{{name}}}', which is not a workflow variable: it would not reach the next steps."),
                    UiText.Say($"dichiaralo in \"variables\": {{ \"{name}\": {{ \"description\": \"che cos'è\", \"from\": \"{source.Id}.{reply.Id}\" }} }}",
                        $"declare it in \"variables\": {{ \"{name}\": {{ \"description\": \"what it is\", \"from\": \"{source.Id}.{reply.Id}\" }} }}")));
        }

        /// <summary>
        /// I valori che il lavoro calcola (<c>a2a.values</c>) e le variabili del giro a cui vanno: quelle scritte nel
        /// passo (<c>values</c>), e per nome quella che ha la sua origine in questo passo. Solo v4.
        /// </summary>
        private static void BindValues(WorkflowDescriptor wf, WorkflowStep step, AgentCardSkill skill, string path, List<WorkflowIssue> issues)
        {
            step.Computes.Clear();
            var declared = skill.Values ?? new List<AgentCardValue>();
            foreach (var (value, variable) in step.Values)
            {
                if (declared.Any(d => d.Id == value)) { step.Computes[value] = variable; continue; }
                issues.Add(Error($"{path}.values.{value}", UiText.Say($"il lavoro '{skill.Id}' di '{step.Agent}' non calcola il valore '{value}'.", $"job '{skill.Id}' of '{step.Agent}' does not compute the value '{value}'."),
                    declared.Count == 0
                        ? UiText.Say($"dichiaralo nella scheda: a2a.values: - {{ id: {value}, description: … }}", $"declare it in the card: a2a.values: - {{ id: {value}, description: … }}")
                        : UiText.Say("valori del lavoro: ", "values of the job: ") + string.Join(", ", declared.Select(d => d.Id))));
            }
            foreach (var d in declared.Where(d => !step.Values.ContainsKey(d.Id)))
            {
                if (!wf.Origins.TryGetValue(d.Id, out var origin) || origin.Kind != WorkflowVariableOriginKind.Step || origin.Step != step.Id) continue;
                step.Computes[d.Id] = d.Id;
                issues.Add(Info($"{path}.values", UiText.Say($"il valore '{d.Id}' che calcola '{step.Agent}' va alla variabile {{{d.Id}}}: stesso nome.", $"the value '{d.Id}' computed by '{step.Agent}' goes to the variable {{{d.Id}}}: same name.")));
            }
        }

        /// <summary>I nomi in ordine di somiglianza con <paramref name="name"/>: il più simile prima, per il suggerimento.</summary>
        internal static IEnumerable<string> Closest(string name, IEnumerable<string> names)
            => names.OrderBy(n => Distance(name, n)).ThenBy(n => n, StringComparer.Ordinal);

        private static int Distance(string a, string b)
        {
            var d = new int[a.Length + 1, b.Length + 1];
            for (var i = 0; i <= a.Length; i++) d[i, 0] = i;
            for (var j = 0; j <= b.Length; j++) d[0, j] = j;
            for (var i = 1; i <= a.Length; i++)
                for (var j = 1; j <= b.Length; j++)
                    d[i, j] = Math.Min(Math.Min(d[i - 1, j] + 1, d[i, j - 1] + 1), d[i - 1, j - 1] + (a[i - 1] == b[j - 1] ? 0 : 1));
            return d[a.Length, b.Length];
        }

        /// <summary>
        /// Il tipo dei parametri degli agenti (sprint 2026-12-15-Tipo-Di-Dato-Obbligatorio, F2): ogni parametro del prompt
        /// di un agente del workflow dichiara <c>type:</c>, e una variabile che arriva intera a un parametro
        /// (<c>"{x}"</c>, o per stesso nome) ha il tipo che il parametro aspetta. Come <see cref="MissingTypes"/>, vale per il
        /// controllo e per l'avvio di un giro nuovo, non per i giri aperti né per il disegno (D4).
        /// </summary>
        public static IList<WorkflowIssue> ParameterTypes(WorkflowDescriptor wf)
        {
            var issues = new List<WorkflowIssue>();
            if (wf?.Cards == null) return issues;
            var untypedSeen = new HashSet<string>(StringComparer.Ordinal);
            for (var i = 0; i < wf.Steps.Count; i++)
            {
                var step = wf.Steps[i];
                if (step.IsPerson || step.Agent == null || !wf.Cards.Agents.TryGetValue(step.Agent, out var card)) continue;
                var skill = step.Skill != null ? card.Skill(step.Skill) : card.Skills.Count == 1 ? card.Skills[0] : null;
                foreach (var input in skill?.Inputs ?? new List<AgentCardInput>())
                {
                    var param = input.Id.ToUpperInvariant();
                    if (input.DeclaredType == null)
                    {
                        if (untypedSeen.Add(step.Agent + "/" + input.Id))
                            issues.Add(Error($"steps[{i}].agent",
                                UiText.Say($"il parametro {param} di '{step.Agent}' non dichiara il tipo di dato ({card.Path}).",
                                           $"the parameter {param} of '{step.Agent}' does not declare its data type ({card.Path})."),
                                UiText.Say($"nella scheda: «# @param {param} — … , type: text|file|dir|out-file|files» (skill mde-agent)",
                                           $"in the card: «# @param {param} — … , type: text|file|dir|out-file|files» (skill mde-agent)")));
                        continue;
                    }
                    if (!step.Inputs.TryGetValue(input.Id, out var given)) continue;
                    var variable = WorkflowVariableSources.WholeVariable(given?.Text);
                    if (variable == null || !wf.VariableTypes.TryGetValue(variable, out var declared)) continue;
                    var wanted = VariableTypeFor(input.DeclaredType);
                    if (wanted == declared) continue;
                    issues.Add(Error($"variables.{variable}.type",
                        UiText.Say($"{{{variable}}} nel workflow è {TypeName(declared)} (\"type\": \"{declared}\"), ma il parametro {param} di '{step.Agent}' che la riceve aspetta {TypeName(wanted)} (type: {input.DeclaredType}).",
                                   $"{{{variable}}} in the workflow is {TypeName(declared)} (\"type\": \"{declared}\"), but the parameter {param} of '{step.Agent}' that receives it expects {TypeName(wanted)} (type: {input.DeclaredType})."),
                        UiText.Say($"metti \"type\": \"{wanted}\" nella variabile, oppure correggi «type: {input.DeclaredType}» nella scheda di '{step.Agent}' — step {step.Id}",
                                   $"write \"type\": \"{wanted}\" in the variable, or correct «type: {input.DeclaredType}» in the card of '{step.Agent}' — step {step.Id}")));
                }
            }
            return issues;
        }

        /// <summary>Il tipo di variabile che un parametro aspetta: <c>out-file</c> riceve un documento, gli altri lo stesso nome.</summary>
        internal static string VariableTypeFor(string paramType) => paramType == "out-file" ? "file" : paramType;

        private static string TypeName(string type) => type switch
        {
            "dir" => UiText.Say("una cartella", "a folder"),
            "file" => UiText.Say("un documento", "a document"),
            "files" => UiText.Say("più documenti", "several documents"),
            _ => UiText.Say("un testo", "a text"),
        };

        /// <summary>
        /// Ogni variabile dichiara il suo tipo di dato (sprint 2026-12-15-Tipo-Di-Dato-Obbligatorio, F1): senza, MDE lo
        /// ricaverebbe dai parametri degli agenti, e un errore resterebbe nascosto fino all'avvio. Il rimedio propone il tipo
        /// ricavato (<see cref="WorkflowVariableSources.TypeOf"/>), che la maschera sa scrivere.
        /// Vale per il controllo e per l'avvio di un giro nuovo, non per i giri già aperti né per il disegno (D4).
        /// </summary>
        public static IList<WorkflowIssue> MissingTypes(WorkflowDescriptor wf)
        {
            var issues = new List<WorkflowIssue>();
            if (wf == null) return issues;
            foreach (var name in wf.Variables.Keys.Where(n => !wf.VariableTypes.ContainsKey(n)))
            {
                var question = UiText.Say($"{{{name}}} non dichiara il tipo di dato: è un testo, un documento, una cartella o più documenti?",
                                          $"{{{name}}} does not declare its data type: is it a text, a document, a folder or several documents?");
                var derived = WorkflowVariableSources.DerivedType(wf, name);
                if (derived == null)
                {
                    // I parametri che la ricevono non sono d'accordo: il pulsante non sceglie, lo dice.
                    var who = string.Join(", ", WorkflowVariableSources.Receivers(wf, name)
                        .Select(r => UiText.Say($"{r.Parameter} di '{r.Agent}' (step {r.Step}) aspetta {TypeName(r.Type)}", $"{r.Parameter} of '{r.Agent}' (step {r.Step}) expects {TypeName(r.Type)}")));
                    issues.Add(Error($"variables.{name}.type", question,
                        UiText.Say($"gli agenti che la ricevono non sono d'accordo: {who}. Correggi la scheda sbagliata, oppure scegli il tipo nella maschera «Variabili e impostazioni»",
                                   $"the agents that receive it disagree: {who}. Correct the wrong card, or choose the type in the «Variables and settings» mask")));
                    continue;
                }
                issues.Add(Error($"variables.{name}.type", question,
                    UiText.Say($"\"type\": \"{derived}\" ({(derived == "text" ? "nessun agente la riceve come documento o cartella" : "ricavato dai parametri degli agenti")}); nella maschera «Variabili e impostazioni»: «Scrivi i tipi ricavati»",
                               $"\"type\": \"{derived}\" ({(derived == "text" ? "no agent receives it as a document or a folder" : "derived from the agents' parameters")}); in the «Variables and settings» mask: «Write the derived types»")));
            }
            return issues;
        }

        private static WorkflowIssue Error(string path, string message, string fix = null) =>
            new() { Severity = WorkflowSeverity.Error, Path = path, Message = message, Fix = fix };

        private static WorkflowIssue Info(string path, string message) =>
            new() { Severity = WorkflowSeverity.Info, Path = path, Message = message };
    }
}
