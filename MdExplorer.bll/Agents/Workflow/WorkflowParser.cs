using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using MdExplorer.Features.Services;

namespace MdExplorer.Features.Agents.Workflow
{
    /// <summary>
    /// Legge un <c>*.workflow.json</c> (standard v3) e ne verifica la struttura, senza guardare il progetto. Tolleranza
    /// zero: una chiave sconosciuta è un errore con il suo percorso, mai ignorata, perché un errore di battitura in una
    /// regola («strat» invece di «start») cambierebbe il comportamento in silenzio. Non si ferma al primo problema: li
    /// raccoglie tutti, così chi corregge (una persona o un LLM) lo fa in un giro solo.
    /// </summary>
    public static class WorkflowParser
    {
        /// <summary>
        /// La versione che questo MdExplorer scrive e conosce: la 4 (metodo del 30/11/2026) dice da dove viene ogni variabile
        /// e collega per nome; un passo nomina l'agente, che fa un lavoro solo. Le versioni di prima non si leggono più
        /// (08/12/2026): l'errore dice come convertirle.
        /// </summary>
        public const int SupportedVersion = 4;

        private static readonly Regex KebabId = new(@"^[a-z0-9]+(-[a-z0-9]+)*$", RegexOptions.Compiled);
        private static readonly Regex VariableName = new(@"^[a-z][a-z0-9_]*$", RegexOptions.Compiled);
        /// <summary>Il nome di un ingresso di una skill: minuscole, cifre, '_' e '-', comincia con una lettera.</summary>
        private static readonly Regex InputName = new(@"^[a-z][a-z0-9_-]*$", RegexOptions.Compiled);
        /// <summary>L'uscita di un passo: <c>passo.uscita</c>.</summary>
        private static readonly Regex OutputRef = new(@"^([a-z0-9]+(?:-[a-z0-9]+)*)\.([a-z][a-z0-9_-]*)$", RegexOptions.Compiled);
        /// <summary>Un segnaposto in un brief: <c>{codice}</c>.</summary>
        public static readonly Regex Placeholder = new(@"\{([^{}\s]+)\}", RegexOptions.Compiled);

        private static readonly string[] TopKeys = { "mde_workflow", "title", "description", "launch", "branch", "variables", "steps", "loops" };
        private static readonly string[] StepKeys = { "id", "agent", "skill", "person", "title", "trigger", "start", "brief", "task", "inputs", "values", "outcomes", "produces", "approval", "optional", "run", "args", "owner", "sandbox" };
        private static readonly string[] AgentOnly = { "brief", "approval", "optional", "values" };
        private static readonly string[] VariableKeys = { "description", "from", "type", "default" };
        private static readonly string[] PersonOnly = { "task", "outcomes", "produces" };
        /// <summary>Le chiavi dello step programma (sprint «Lo step programma», 17/12/2026).</summary>
        private static readonly string[] ProgramOnly = { "run", "args", "owner", "sandbox" };
        /// <summary>Le estensioni che MDE sa lanciare; senza estensione (o .exe) il file si lancia da sé.</summary>
        public static readonly string[] ProgramExtensions = { ".py", ".ps1", ".sh", ".js", ".mjs", ".exe", "" };
        private static readonly string[] OutcomeKeys = { "id", "label", "values" };
        private static readonly string[] PersonOutputKeys = { "id", "path", "note" };
        private static readonly string[] TriggerKeys = { "launch", "reply", "to", "after", "wait" };
        private static readonly string[] LoopKeys = { "id", "steps", "until", "max", "restart", "times" };

        public static WorkflowCheckResult Parse(string json)
        {
            var result = new WorkflowCheckResult();
            JsonDocument doc;
            try
            {
                doc = JsonDocument.Parse(json ?? string.Empty, new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Disallow });
            }
            catch (JsonException ex)
            {
                Error(result, "", UiText.Say($"non è JSON valido: {ex.Message}", $"is not valid JSON: {ex.Message}"));
                return result;
            }

            using (doc)
            {
                var root = doc.RootElement;
                if (root.ValueKind != JsonValueKind.Object)
                {
                    Error(result, "", UiText.Say("il workflow è un oggetto JSON ({ … }).", "the workflow is a JSON object ({ … })."));
                    return result;
                }

                var wf = new WorkflowDescriptor();
                result.Descriptor = wf;

                if (!root.TryGetProperty("mde_workflow", out var version))
                    Error(result, "mde_workflow", UiText.Say("manca la versione dello standard.", "the version of the standard is missing."), UiText.Say($"aggiungi \"mde_workflow\": {SupportedVersion}", $"add \"mde_workflow\": {SupportedVersion}"));
                else if (version.ValueKind != JsonValueKind.Number || !version.TryGetInt32(out var v))
                    Error(result, "mde_workflow", UiText.Say("la versione è un numero intero.", "the version is an integer."), $"\"mde_workflow\": {SupportedVersion}");
                else if (v == 1)
                {
                    // La v1 descriveva chi manda l'incarico (assignment/approval); con lo schedulatore il passo parte quando i
                    // precedenti sono finiti. La conversione è meccanica: si dice qual è, invece di indovinarla.
                    Error(result, "mde_workflow", UiText.Say("versione 1 non più supportata: con lo schedulatore gli step partono quando i precedenti sono finiti.", "version 1 is no longer supported: with the scheduler, steps start when the previous ones are finished."),
                        UiText.Say("\"mde_workflow\": 2; ogni \"assignment\": \"x\" e \"approval\": [\"x\", …] diventa \"after\": [\"x\", …]; ogni step che non è un lancio ha un \"brief\"; i cicli: \"until\": \"approved\" con \"max\" e \"restart\", oppure \"times\"", "\"mde_workflow\": 2; every \"assignment\": \"x\" and \"approval\": [\"x\", …] becomes \"after\": [\"x\", …]; every step that is not a launch has a \"brief\"; loops: \"until\": \"approved\" with \"max\" and \"restart\", or \"times\""));
                    return result;
                }
                else if (v == 2)
                {
                    // La v2 metteva nel workflow ciò che ora dichiara la scheda (D8): le uscite e il testo dell'incarico.
                    Error(result, "mde_workflow", UiText.Say("versione 2 non più supportata: le uscite di uno step e ciò che riceve ora li dichiara la scheda dell'agente.", "version 2 is no longer supported: a step's outputs and what it receives are now declared by the agent's card."),
                        UiText.Say("\"mde_workflow\": 3; ogni step di un agente ha \"skill\" (l'id del lavoro nella scheda); \"produces\" diventa \"outputs\" della skill nella scheda; il \"brief\" diventa \"inputs\" (un valore per ogni ingresso della skill: un testo con le {variabili} o { \"from\": \"step.uscita\" }), e resta solo per ciò che aggiunge; gli step delle persone si scrivono con \"person\", \"task\" e \"outcomes\"",
                            "\"mde_workflow\": 3; every agent step has \"skill\" (the id of the job in the card); \"produces\" becomes the skill's \"outputs\" in the card; the \"brief\" becomes \"inputs\" (one value per skill input: a text with {variables} or { \"from\": \"step.output\" }) and stays only for what it adds; people's steps are written with \"person\", \"task\" and \"outcomes\""));
                    return result;
                }
                else if (v == 3)
                {
                    // La v3 nominava il lavoro della scheda (skill) e chi avvia il passo (start); le variabili erano solo testo.
                    Error(result, "mde_workflow", UiText.Say("versione 3 non più supportata: un agente fa un lavoro solo, con il suo prompt, e ogni variabile dice da dove viene.", "version 3 is no longer supported: an agent does one job, with its prompt, and every variable says where it comes from."),
                        UiText.Say("\"mde_workflow\": 4; togli \"skill\" e \"start\" dagli step (lo step nomina l'agente; il suo avvio lo sceglie chi ne risponde); ogni variabile diventa { \"description\": …, \"from\": … } con \"launch\" (e \"type\", \"default\"), \"<step>.<pulsante>\" o \"<step>\"; un ingresso con il nome di una variabile la riceve da solo. Skill mde-workflow",
                            "\"mde_workflow\": 4; remove \"skill\" and \"start\" from the steps (the step names the agent; its owner chooses how it starts); every variable becomes { \"description\": …, \"from\": … } with \"launch\" (and \"type\", \"default\"), \"<step>.<button>\" or \"<step>\"; an input named like a variable receives it by itself. Skill mde-workflow"));
                    return result;
                }
                else if (v != SupportedVersion)
                {
                    // Senza una versione che si conosce, il resto darebbe solo errori a cascata.
                    Error(result, "mde_workflow", v > SupportedVersion
                            ? UiText.Say($"versione {v}: è più nuova di questo MdExplorer, che conosce fino alla {SupportedVersion}.", $"version {v}: it is newer than this MdExplorer, which knows up to version {SupportedVersion}.")
                            : UiText.Say($"versione {v} non supportata: questo MdExplorer conosce la {SupportedVersion}.", $"version {v} is not supported: this MdExplorer knows version {SupportedVersion}."),
                        v > SupportedVersion ? UiText.Say("aggiorna MdExplorer", "update MdExplorer") : null);
                    return result;
                }
                else
                    wf.Version = v;

                UnknownKeys(result, root, "", TopKeys);
                wf.Title = RequiredString(result, root, "title", "title");
                wf.Description = OptionalString(result, root, "description", "description");
                ReadLaunch(result, root, wf);

                if (root.TryGetProperty("variables", out var variables))
                {
                    if (variables.ValueKind != JsonValueKind.Object)
                        Error(result, "variables", UiText.Say("le variabili sono un oggetto: nome → che cos'è (per esempio { \"codice\": \"il codice del bando\" }).", "variables are an object: name → what it is (for example { \"code\": \"the tender code\" })."));
                    else
                        foreach (var p in variables.EnumerateObject())
                        {
                            if (!VariableName.IsMatch(p.Name))
                                Error(result, "variables." + p.Name, UiText.Say($"'{p.Name}' non è un nome di variabile (minuscole, cifre e '_', comincia con una lettera).", $"'{p.Name}' is not a variable name (lowercase letters, digits and '_', starting with a letter)."));
                            else
                                ReadVariable(result, wf, p);
                        }
                }
                ReadBranch(result, root, wf);

                if (!root.TryGetProperty("steps", out var steps))
                    Error(result, "steps", UiText.Say("mancano gli step.", "the steps are missing."), UiText.Say("aggiungi \"steps\": [ … ] con almeno uno step", "add \"steps\": [ … ] with at least one step"));
                else if (steps.ValueKind != JsonValueKind.Array)
                    Error(result, "steps", UiText.Say("gli step sono una lista ([ … ]).", "steps are a list ([ … ])."));
                else
                {
                    var i = 0;
                    foreach (var s in steps.EnumerateArray())
                    {
                        var step = ReadStep(result, s, $"steps[{i}]");
                        if (step != null) wf.Steps.Add(step);
                        i++;
                    }
                    if (i == 0) Error(result, "steps", UiText.Say("serve almeno uno step.", "at least one step is needed."));
                }

                if (root.TryGetProperty("loops", out var loops))
                {
                    if (loops.ValueKind != JsonValueKind.Array)
                        Error(result, "loops", UiText.Say("i cicli sono una lista ([ … ]).", "loops are a list ([ … ])."));
                    else
                    {
                        var i = 0;
                        foreach (var l in loops.EnumerateArray())
                        {
                            var loop = ReadLoop(result, l, $"loops[{i}]");
                            if (loop != null) wf.Loops.Add(loop);
                            i++;
                        }
                    }
                }

                CheckVariables(result, wf);
                CheckGraph(result, wf);
            }
            return result;
        }

        private static WorkflowStep ReadStep(WorkflowCheckResult r, JsonElement e, string path)
        {
            if (e.ValueKind != JsonValueKind.Object)
            {
                Error(r, path, UiText.Say("uno step è un oggetto ({ \"id\": …, \"agent\": …, \"trigger\": …, \"inputs\": … }).", "a step is an object ({ \"id\": …, \"agent\": …, \"trigger\": …, \"inputs\": … })."));
                return null;
            }
            UnknownKeys(r, e, path, StepKeys);
            // Le chiavi della versione 3 che la 4 non ha più: un errore che dice che cosa fare, non «chiave sconosciuta».
            if (e.TryGetProperty("skill", out _))
                Error(r, path + ".skill", UiText.Say("«skill» non c'è più: un agente fa un lavoro solo, e lo step nomina l'agente.", "«skill» is gone: an agent does one job, and the step names the agent."),
                    UiText.Say("togli \"skill\"; un agente che faceva più lavori diventa più agenti", "remove \"skill\"; an agent that did several jobs becomes several agents"));
            if (e.TryGetProperty("start", out _))
                Error(r, path + ".start", UiText.Say("«start» non c'è più: lo step lo avvia il responsabile del suo agente, che può sceglierne l'avvio automatico.", "«start» is gone: the step is started by its agent's owner, who can choose to start it automatically."),
                    UiText.Say("togli \"start\"", "remove \"start\""));
            var step = new WorkflowStep
            {
                Id = RequiredId(r, e, "id", path + ".id"),
                Title = OptionalString(r, e, "title", path + ".title"),
                Trigger = ReadTrigger(r, e, path + ".trigger"),
            };

            var hasAgent = e.TryGetProperty("agent", out _);
            var hasPerson = e.TryGetProperty("person", out _);
            var hasRun = e.TryGetProperty("run", out _);
            var kinds = (hasAgent ? 1 : 0) + (hasPerson ? 1 : 0) + (hasRun ? 1 : 0);
            if (kinds != 1)
            {
                Error(r, path, kinds > 1
                        ? UiText.Say("uno step è di un agente (\"agent\"), di una persona (\"person\") o un programma (\"run\"): uno solo.", "a step belongs to an agent (\"agent\"), to a person (\"person\") or is a program (\"run\"): only one.")
                        : UiText.Say("lo step non dice chi lo fa.", "the step does not say who does it."),
                    UiText.Say("\"agent\" per il lavoro di un agente, \"person\" (un ruolo di responsabilita.md) + \"task\" + \"outcomes\" per il compito di una persona, \"run\" + \"owner\" per un programma del repository",
                        "\"agent\" for an agent's job, \"person\" (a role in responsabilita.md) + \"task\" + \"outcomes\" for a person's task, \"run\" + \"owner\" for a program of the repository"));
                return step;
            }

            if (hasAgent) ReadAgentStep(r, e, path, step);
            else if (hasPerson) ReadPersonStep(r, e, path, step);
            else ReadProgramStep(r, e, path, step);

            if (e.TryGetProperty("inputs", out var inputs))
            {
                if (inputs.ValueKind != JsonValueKind.Object)
                    Error(r, path + ".inputs", UiText.Say("gli ingressi sono un oggetto: nome dell'ingresso → valore.", "inputs are an object: input name → value."));
                else
                    foreach (var p in inputs.EnumerateObject())
                    {
                        var ip = $"{path}.inputs.{p.Name}";
                        if (!InputName.IsMatch(p.Name))
                        {
                            Error(r, ip, UiText.Say($"'{p.Name}' non è il nome di un ingresso (minuscole, cifre, '_' e '-', comincia con una lettera).", $"'{p.Name}' is not an input name (lowercase letters, digits, '_' and '-', starting with a letter)."));
                            continue;
                        }
                        var input = ReadInput(r, p.Value, ip);
                        if (input != null) step.Inputs[p.Name] = input;
                    }
            }

            if (step.Agent != null && e.TryGetProperty("values", out var values))
            {
                if (values.ValueKind != JsonValueKind.Object)
                    Error(r, path + ".values", UiText.Say("i valori sono un oggetto: valore del lavoro → variabile del giro (solo dove i nomi non combaciano).", "values are an object: the job's value → round variable (only where the names differ)."));
                else
                    foreach (var p in values.EnumerateObject())
                    {
                        var vp = $"{path}.values.{p.Name}";
                        if (!InputName.IsMatch(p.Name))
                            Error(r, vp, UiText.Say($"'{p.Name}' non è il nome di un valore (minuscole, cifre, '_' e '-', comincia con una lettera).", $"'{p.Name}' is not a value name (lowercase letters, digits, '_' and '-', starting with a letter)."));
                        else if (p.Value.ValueKind != JsonValueKind.String || !VariableName.IsMatch(p.Value.GetString() ?? ""))
                            Error(r, vp, UiText.Say("il valore va a una variabile: il suo nome, senza graffe.", "the value goes to a variable: its name, without braces."), $"\"{p.Name}\": \"{p.Name.Replace('-', '_')}\"");
                        else if (p.Value.GetString() == p.Name)
                            Error(r, vp, UiText.Say($"'{p.Name}' ha già il nome della variabile: il collegamento c'è da solo.", $"'{p.Name}' already has the variable's name: the link is there by itself."),
                                UiText.Say("togli la riga", "remove the line"));
                        else
                            step.Values[p.Name] = p.Value.GetString();
                    }
            }
            return step;
        }

        private static void RejectProgramKeys(WorkflowCheckResult r, JsonElement e, string path)
        {
            foreach (var key in ProgramOnly.Where(k => k != "run" && e.TryGetProperty(k, out _)))
                Error(r, $"{path}.{key}", UiText.Say($"«{key}» è dello step programma (\"run\").", $"«{key}» belongs to a program step (\"run\")."));
        }

        private static void ReadAgentStep(WorkflowCheckResult r, JsonElement e, string path, WorkflowStep step)
        {
            RejectProgramKeys(r, e, path);
            foreach (var key in PersonOnly.Where(k => e.TryGetProperty(k, out _)))
                Error(r, $"{path}.{key}", key == "produces"
                        ? UiText.Say("le uscite di un agente le dichiara la sua scheda: \"outputs\" della skill.", "an agent's outputs are declared by its card: the skill's \"outputs\".")
                        : UiText.Say($"«{key}» è dello step di una persona.", $"«{key}» belongs to a person's step."),
                    key == "produces" ? UiText.Say("togli \"produces\" e dichiara le uscite nella scheda", "remove \"produces\" and declare the outputs in the card") : null);

            step.Agent = RequiredId(r, e, "agent", path + ".agent");
            step.Brief = OptionalString(r, e, "brief", path + ".brief");
            if (e.TryGetProperty("optional", out var optional))
            {
                if (optional.ValueKind is JsonValueKind.True or JsonValueKind.False) step.Optional = optional.GetBoolean();
                else Error(r, path + ".optional", UiText.Say("«optional» è true o false.", "«optional» is true or false."));
            }

            if (e.TryGetProperty("approval", out var approval))
            {
                if (approval.ValueKind != JsonValueKind.Object)
                    Error(r, path + ".approval", UiText.Say("l'approvazione è un oggetto: { \"by\": \"<ruolo>\" }.", "the approval is an object: { \"by\": \"<role>\" }."));
                else
                {
                    UnknownKeys(r, approval, path + ".approval", new[] { "by" });
                    step.ApprovalBy = RequiredString(r, approval, "by", path + ".approval.by");
                }
            }
        }

        /// <summary>Chi può avviare il workflow: <c>"launch": { "by": "Ruolo" }</c> o <c>{ "by": ["Ruolo", …] }</c>.</summary>
        private static void ReadLaunch(WorkflowCheckResult r, JsonElement root, WorkflowDescriptor wf)
        {
            if (!root.TryGetProperty("launch", out var launch)) return;
            var shape = UiText.Say("chi avvia il workflow è un oggetto: { \"by\": \"<ruolo>\" } o { \"by\": [\"<ruolo>\", …] }.",
                                   "who starts the workflow is an object: { \"by\": \"<role>\" } or { \"by\": [\"<role>\", …] }.");
            if (launch.ValueKind != JsonValueKind.Object) { Error(r, "launch", shape); return; }
            UnknownKeys(r, launch, "launch", new[] { "by" });
            if (!launch.TryGetProperty("by", out var by)) { Error(r, "launch.by", UiText.Say("manca il ruolo che avvia il workflow.", "the role that starts the workflow is missing."), shape); return; }
            var roles = by.ValueKind switch
            {
                JsonValueKind.String => new[] { by.GetString() },
                JsonValueKind.Array => by.EnumerateArray().Select(x => x.ValueKind == JsonValueKind.String ? x.GetString() : null).ToArray(),
                _ => null,
            };
            if (roles == null || roles.Length == 0 || roles.Any(string.IsNullOrWhiteSpace)) { Error(r, "launch.by", shape); return; }
            foreach (var role in roles.Select(x => x.Trim()).Distinct(StringComparer.OrdinalIgnoreCase)) wf.LaunchBy.Add(role);
        }

        /// <summary>
        /// Il nome del ramo di un giro (16/12/2026): <c>"branch": { "from": [ … ] }</c> compone l'ultima parte del nome con
        /// i valori di variabili iniziali di testo e con la data (<c>@date</c>), uniti da «-». Una sola variabile si può
        /// scrivere anche come testo. Senza, l'ultima parte è la data.
        /// </summary>
        private static void ReadBranch(WorkflowCheckResult r, JsonElement root, WorkflowDescriptor wf)
        {
            if (!root.TryGetProperty("branch", out var branch)) return;
            var initial = wf.Origins.Where(o => o.Value.Kind == WorkflowVariableOriginKind.Launch).Select(o => o.Key).OrderBy(n => n, StringComparer.Ordinal).ToList();
            var example = initial.Count == 0 ? $"\"{RoundBranchDate}\"" : $"\"{initial[0]}\", \"{RoundBranchDate}\"";
            var fix = UiText.Say($"\"branch\": {{ \"from\": [{example}] }} — variabili iniziali di testo ({(initial.Count == 0 ? "nessuna" : string.Join(", ", initial))}) e {RoundBranchDate}, la data",
                                 $"\"branch\": {{ \"from\": [{example}] }} — initial text variables ({(initial.Count == 0 ? "none" : string.Join(", ", initial))}) and {RoundBranchDate}, the date");
            var shape = UiText.Say("il ramo del giro è un oggetto: { \"from\": [ \"<variabile iniziale>\" | \"@date\", … ] }.", "the round branch is an object: { \"from\": [ \"<initial variable>\" | \"@date\", … ] }.");
            if (branch.ValueKind != JsonValueKind.Object) { Error(r, "branch", shape, fix); return; }
            UnknownKeys(r, branch, "branch", new[] { "from" });
            if (!branch.TryGetProperty("from", out var from)) { Error(r, "branch.from", UiText.Say("mancano i pezzi del nome.", "the pieces of the name are missing."), fix); return; }
            var pieces = from.ValueKind switch
            {
                JsonValueKind.String => new[] { from.GetString() },
                JsonValueKind.Array => from.EnumerateArray().Select(x => x.ValueKind == JsonValueKind.String ? x.GetString() : null).ToArray(),
                _ => null,
            };
            if (pieces == null || pieces.Length == 0 || pieces.Any(string.IsNullOrWhiteSpace)) { Error(r, "branch.from", shape, fix); return; }
            var ok = true;
            foreach (var piece in pieces.Select(x => x.Trim()))
            {
                if (piece == RoundBranchDate) continue;
                if (!wf.Origins.TryGetValue(piece, out var origin) || origin.Kind != WorkflowVariableOriginKind.Launch)
                {
                    Error(r, "branch.from", UiText.Say($"'{piece}' non è una variabile iniziale del workflow né {RoundBranchDate}: il nome del ramo nasce all'avvio, dai valori iniziali.",
                                                       $"'{piece}' is neither an initial variable of the workflow nor {RoundBranchDate}: the branch name is made at the start, from the initial values."), fix);
                    ok = false;
                }
                else if (wf.VariableTypes.TryGetValue(piece, out var type) && type != "text")
                {
                    Error(r, "branch.from", UiText.Say($"{{{piece}}} è di tipo «{type}»: nel nome di un ramo va un testo, non un percorso.",
                                                       $"{{{piece}}} has type «{type}»: a branch name takes a text, not a path."), fix);
                    ok = false;
                }
            }
            var trimmed = pieces.Select(x => x.Trim()).ToList();
            if (trimmed.Distinct(StringComparer.Ordinal).Count() != trimmed.Count)
            {
                Error(r, "branch.from", UiText.Say("un pezzo del nome compare due volte.", "a piece of the name appears twice."), fix);
                ok = false;
            }
            if (ok) wf.BranchPieces.AddRange(trimmed);
        }

        /// <summary>Il pezzo del nome del ramo che vale la data dell'avvio.</summary>
        public const string RoundBranchDate = "@date";

        private static void ReadPersonStep(WorkflowCheckResult r, JsonElement e, string path, WorkflowStep step)
        {
            foreach (var key in AgentOnly.Where(k => e.TryGetProperty(k, out _)))
                Error(r, $"{path}.{key}", UiText.Say($"«{key}» è dello step di un agente: lo step di una persona aspetta lei.", $"«{key}» belongs to an agent's step: a person's step waits for the person."));
            RejectProgramKeys(r, e, path);

            step.Person = RequiredString(r, e, "person", path + ".person");
            step.Task = RequiredString(r, e, "task", path + ".task");
            if (step.Trigger?.Kind == WorkflowTriggerKind.Launch)
                Error(r, path + ".trigger.launch", UiText.Say("lo step di una persona non si lancia: parte da un pulsante o dopo altri step.", "a person's step is not launched: it starts from a button or after other steps."),
                    UiText.Say("usa \"reply\" + \"to\" oppure \"after\"", "use \"reply\" + \"to\" or \"after\""));

            if (!e.TryGetProperty("outcomes", out var outcomes))
                Error(r, path + ".outcomes", UiText.Say("mancano gli esiti: i pulsanti con cui la persona chiude lo step.", "the outcomes are missing: the buttons the person closes the step with."),
                    UiText.Say("per esempio \"outcomes\": [ { \"id\": \"fatto\", \"label\": \"Fatto\" } ]", "for example \"outcomes\": [ { \"id\": \"done\", \"label\": \"Done\" } ]"));
            else if (outcomes.ValueKind != JsonValueKind.Array)
                Error(r, path + ".outcomes", UiText.Say("gli esiti sono una lista ([ … ]).", "outcomes are a list ([ … ])."));
            else
            {
                var i = 0;
                foreach (var o in outcomes.EnumerateArray())
                {
                    var op = $"{path}.outcomes[{i++}]";
                    if (o.ValueKind != JsonValueKind.Object)
                    {
                        Error(r, op, UiText.Say("un esito è un oggetto: { \"id\": …, \"label\": … }.", "an outcome is an object: { \"id\": …, \"label\": … }."));
                        continue;
                    }
                    UnknownKeys(r, o, op, OutcomeKeys);
                    var outcome = new WorkflowOutcome { Id = RequiredId(r, o, "id", op + ".id"), Label = RequiredString(r, o, "label", op + ".label") };
                    if (outcome.Id != null && step.Outcomes.Any(x => x.Id == outcome.Id))
                        Error(r, op + ".id", UiText.Say($"l'esito '{outcome.Id}' c'è già.", $"the outcome '{outcome.Id}' is already there."));
                    ReadNames(r, o, "values", op + ".values", outcome.Values);
                    step.Outcomes.Add(outcome);
                }
                if (i == 0) Error(r, path + ".outcomes", UiText.Say("serve almeno un esito.", "at least one outcome is needed."));
            }

            ReadProduces(r, e, path, step);
        }

        /// <summary>I documenti che lo step di una persona o un programma dichiara di scrivere: [ { "id", "path", "note" } ].</summary>
        private static void ReadProduces(WorkflowCheckResult r, JsonElement e, string path, WorkflowStep step)
        {
            if (e.TryGetProperty("produces", out var produces))
            {
                if (produces.ValueKind != JsonValueKind.Array)
                    Error(r, path + ".produces", UiText.Say("i documenti della persona sono una lista: [ { \"id\": …, \"path\": … } ].", "the person's documents are a list: [ { \"id\": …, \"path\": … } ]."));
                else
                {
                    var i = 0;
                    foreach (var p in produces.EnumerateArray())
                    {
                        var pp = $"{path}.produces[{i++}]";
                        if (p.ValueKind != JsonValueKind.Object)
                        {
                            Error(r, pp, UiText.Say("un documento è un oggetto: { \"id\": …, \"path\": …, \"note\": … }.", "a document is an object: { \"id\": …, \"path\": …, \"note\": … }."));
                            continue;
                        }
                        UnknownKeys(r, p, pp, PersonOutputKeys);
                        var id = RequiredString(r, p, "id", pp + ".id");
                        if (id != null && !InputName.IsMatch(id))
                        {
                            Error(r, pp + ".id", UiText.Say($"'{id}' non è un nome (minuscole, cifre, '_' e '-', comincia con una lettera).", $"'{id}' is not a name (lowercase letters, digits, '_' and '-', starting with a letter)."));
                            id = null;
                        }
                        var output = new WorkflowOutput { Id = id, Note = OptionalString(r, p, "note", pp + ".note") };
                        var value = RequiredString(r, p, "path", pp + ".path");
                        if (value != null && PathProblem(r, value, pp + ".path")) value = null;
                        output.Path = value;
                        if (output.Id != null && step.Outputs.Any(x => x.Id == output.Id))
                            Error(r, pp + ".id", UiText.Say($"il documento '{output.Id}' c'è già.", $"the document '{output.Id}' is already there."));
                        step.Outputs.Add(output);
                        if (value != null) step.Produces.Add(value);
                    }
                }
            }
        }

        /// <summary>
        /// Lo step programma (sprint «Lo step programma», 17/12/2026): un programma del repository, con gli argomenti presi
        /// dalle variabili del giro, di cui risponde un ruolo. Niente ingressi da altri step né esiti con nome: gli argomenti
        /// sono le sue entrate, il codice di uscita il suo esito (D11).
        /// </summary>
        private static void ReadProgramStep(WorkflowCheckResult r, JsonElement e, string path, WorkflowStep step)
        {
            foreach (var key in AgentOnly.Concat(new[] { "task", "outcomes", "inputs" }).Where(k => e.TryGetProperty(k, out _)))
                Error(r, $"{path}.{key}", UiText.Say($"«{key}» non è dello step programma: riceve le variabili del giro negli argomenti (\"args\").",
                                                     $"«{key}» does not belong to a program step: it receives the round variables in its arguments (\"args\")."));

            var run = RequiredString(r, e, "run", path + ".run");
            if (run != null && !PathProblem(r, run, path + ".run"))
            {
                var ext = System.IO.Path.GetExtension(run).ToLowerInvariant();
                if (run.Contains('*'))
                    Error(r, path + ".run", UiText.Say($"'{run}': il programma è un file solo, senza '*'.", $"'{run}': the program is one file, without '*'."));
                else if (ext is ".cmd" or ".bat")
                    Error(r, path + ".run", UiText.Say($"'{run}': i file .cmd e .bat non si eseguono, perché cmd rilegge gli argomenti e un valore con '&' lancerebbe un altro comando.",
                                                       $"'{run}': .cmd and .bat files are not run, because cmd re-reads the arguments and a value with '&' would start another command."),
                        UiText.Say("riscrivilo come script .ps1", "rewrite it as a .ps1 script"));
                else if (!ProgramExtensions.Contains(ext))
                    Error(r, path + ".run", UiText.Say($"'{run}': MDE non sa come lanciare un file '{ext}'.", $"'{run}': MDE does not know how to start a '{ext}' file."),
                        UiText.Say("estensioni: .py, .ps1, .sh, .js, .mjs, .exe, o un eseguibile senza estensione", "extensions: .py, .ps1, .sh, .js, .mjs, .exe, or an executable without extension"));
                else
                    step.Run = run;
            }
            // Lo step resta un programma anche con «run» sbagliato: i controlli dopo non lo scambiano per un agente.
            step.Run ??= run ?? "";

            if (e.TryGetProperty("args", out var args))
            {
                if (args.ValueKind != JsonValueKind.Array)
                    Error(r, path + ".args", UiText.Say("gli argomenti sono una lista di testi, uno per argomento: [\"--codice\", \"{codice}\"].", "the arguments are a list of texts, one per argument: [\"--code\", \"{code}\"]."));
                else
                {
                    var i = 0;
                    foreach (var a in args.EnumerateArray())
                    {
                        var ap = $"{path}.args[{i++}]";
                        if (a.ValueKind != JsonValueKind.String)
                            Error(r, ap, UiText.Say("un argomento è un testo.", "an argument is a text."), UiText.Say("scrivilo tra virgolette", "write it in quotes"));
                        else
                            step.Args.Add(a.GetString());
                    }
                }
            }

            step.Owner = RequiredString(r, e, "owner", path + ".owner");
            var sandbox = OptionalString(r, e, "sandbox", path + ".sandbox");
            if (sandbox != null)
            {
                if (WorkflowSandbox.All.Contains(sandbox.Trim())) step.Sandbox = sandbox.Trim();
                else Error(r, path + ".sandbox", UiText.Say($"'{sandbox}' non è un isolamento.", $"'{sandbox}' is not an isolation."),
                    UiText.Say("strict (solo la sua copia, senza rete), network (con la rete) o off (senza isolamento: serve «esegui codice» nel progetto)",
                               "strict (only its own copy, no network), network (with the network) or off (no isolation: needs «run code» in the project)"));
            }
            ReadProduces(r, e, path, step);
        }

        private static WorkflowInput ReadInput(WorkflowCheckResult r, JsonElement v, string path)
        {
            if (v.ValueKind == JsonValueKind.String)
            {
                if (string.IsNullOrWhiteSpace(v.GetString()))
                {
                    Error(r, path, UiText.Say("il testo dell'ingresso è vuoto.", "the input text is empty."));
                    return null;
                }
                return new WorkflowInput { Text = v.GetString().Trim() };
            }
            if (v.ValueKind != JsonValueKind.Object)
            {
                Error(r, path, UiText.Say("un ingresso è un testo (con le {variabili}), { \"from\": \"step.uscita\" } oppure un entry point { \"ask\": \"required\" }.", "an input is a text (with {variables}), { \"from\": \"step.output\" } or an entry point { \"ask\": \"required\" }."));
                return null;
            }
            if (v.TryGetProperty("ask", out var ask))
            {
                // Un entry point: il valore lo dà il responsabile quando avvia il passo (01/12/2026).
                UnknownKeys(r, v, path, new[] { "ask", "label" });
                var kind = ask.ValueKind == JsonValueKind.String ? ask.GetString()?.Trim() : null;
                if (kind != WorkflowInput.AskRequired && kind != WorkflowInput.AskOptional)
                {
                    Error(r, path + ".ask", UiText.Say("un entry point è \"required\" (senza, lo step non parte) o \"optional\".", "an entry point is \"required\" (without it the step does not start) or \"optional\"."),
                        "{ \"ask\": \"required\" }");
                    return null;
                }
                return new WorkflowInput { Ask = kind, Label = OptionalString(r, v, "label", path + ".label") };
            }
            UnknownKeys(r, v, path, new[] { "from" });
            if (!v.TryGetProperty("from", out var from))
            {
                Error(r, path + ".from", UiText.Say("manca \"from\": da quale uscita viene l'ingresso.", "\"from\" is missing: which output the input comes from."));
                return null;
            }
            var input = new WorkflowInput();
            var refs = from.ValueKind == JsonValueKind.Array ? from.EnumerateArray().ToList() : new List<JsonElement> { from };
            for (var i = 0; i < refs.Count; i++)
            {
                var rp = from.ValueKind == JsonValueKind.Array ? $"{path}.from[{i}]" : path + ".from";
                var text = refs[i].ValueKind == JsonValueKind.String ? refs[i].GetString()?.Trim() : null;
                if (text == null || !OutputRef.IsMatch(text))
                    Error(r, rp, UiText.Say("è l'uscita di uno step, scritta \"step.uscita\" (per esempio \"tecnica.scheda\").", "it is a step's output, written \"step.output\" (for example \"technical.sheet\")."));
                else if (input.From.Contains(text))
                    Error(r, rp, UiText.Say($"'{text}' è già nella lista.", $"'{text}' is already in the list."));
                else
                    input.From.Add(text);
            }
            if (refs.Count == 0) Error(r, path + ".from", UiText.Say("la lista è vuota.", "the list is empty."));
            return input;
        }

        /// <summary>Un percorso dalla radice del progetto: con '/', senza '..', '*' solo nel nome del file. True = c'è un problema (già detto).</summary>
        private static bool PathProblem(WorkflowCheckResult r, string value, string path)
        {
            if (value.Contains('\\'))
                Error(r, path, UiText.Say($"'{value}': nei percorsi si usa la barra '/'.", $"'{value}': paths use the slash '/'."), UiText.Say("scrivi ", "write ") + value.Replace('\\', '/'));
            else if (value.StartsWith("/") || value.Split('/').Contains(".."))
                Error(r, path, UiText.Say($"'{value}' esce dal progetto o parte dalla radice del disco.", $"'{value}' goes outside the project or starts from the root of the disk."), UiText.Say("scrivi il percorso dalla radice del progetto, senza '/' iniziale e senza '..'", "write the path from the project root, without a leading '/' and without '..'"));
            else if (value.Split('/').Take(value.Split('/').Length - 1).Any(seg => seg.Contains('*')))
                Error(r, path, UiText.Say($"'{value}': '*' è ammesso solo nel nome del file, non nelle cartelle.", $"'{value}': '*' is allowed only in the file name, not in folders."));
            else
                return false;
            return true;
        }

        /// <summary>Una lista di nomi di variabili (facoltativa).</summary>
        private static void ReadNames(WorkflowCheckResult r, JsonElement e, string key, string path, List<string> into)
        {
            if (!e.TryGetProperty(key, out var list)) return;
            if (list.ValueKind != JsonValueKind.Array)
            {
                Error(r, path, UiText.Say("è una lista di nomi di variabili, per esempio [\"codice\"].", "it is a list of variable names, for example [\"code\"]."));
                return;
            }
            var i = 0;
            foreach (var n in list.EnumerateArray())
            {
                var np = $"{path}[{i++}]";
                var name = n.ValueKind == JsonValueKind.String ? n.GetString() : null;
                if (name == null || !VariableName.IsMatch(name))
                    Error(r, np, UiText.Say("è il nome di una variabile (minuscole, cifre e '_', comincia con una lettera).", "it is a variable name (lowercase letters, digits and '_', starting with a letter)."));
                else if (into.Contains(name))
                    Error(r, np, UiText.Say($"'{name}' è già nella lista.", $"'{name}' is already in the list."));
                else
                    into.Add(name);
            }
        }

        private static WorkflowTrigger ReadTrigger(WorkflowCheckResult r, JsonElement step, string path)
        {
            if (!step.TryGetProperty("trigger", out var e))
            {
                Error(r, path, UiText.Say("manca cosa fa partire lo step.", "what starts the step is missing."), UiText.Say("per esempio \"trigger\": { \"launch\": true }", "for example \"trigger\": { \"launch\": true }"));
                return null;
            }
            if (e.ValueKind != JsonValueKind.Object)
            {
                Error(r, path, UiText.Say("il trigger è un oggetto, per esempio { \"after\": [\"ricerca\"] }.", "the trigger is an object, for example { \"after\": [\"search\"] }."));
                return null;
            }
            // Le forme della v1: si dice con che cosa si sostituiscono, invece di un generico «chiave sconosciuta».
            foreach (var old in new[] { "assignment", "approval" })
                if (e.TryGetProperty(old, out _))
                    Error(r, path + "." + old, UiText.Say($"«{old}» era della versione 1: nella 2 uno step parte quando i precedenti sono finiti.", $"«{old}» belonged to version 1: in version 2 a step starts when the previous ones are finished."),
                        UiText.Say("usa \"after\": [\"<id dello step>\", …]", "use \"after\": [\"<step id>\", …]"));
            UnknownKeys(r, e, path, TriggerKeys.Concat(new[] { "assignment", "approval" }).ToArray());

            var forms = new[] { "launch", "reply", "after" }.Where(k => e.TryGetProperty(k, out _)).ToList();
            if (forms.Count != 1)
            {
                if (forms.Count > 1 || !e.EnumerateObject().Any(p => p.Name == "assignment" || p.Name == "approval"))
                    Error(r, path, forms.Count == 0
                            ? UiText.Say("il trigger non dice cosa fa partire lo step.", "the trigger does not say what starts the step.")
                            : UiText.Say($"il trigger ha più forme insieme ({string.Join(", ", forms)}): uno step parte in un modo solo.", $"the trigger has more than one form at once ({string.Join(", ", forms)}): a step starts in one way only."),
                        UiText.Say("usa una sola tra launch, reply, after", "use only one of launch, reply, after"));
                return null;
            }

            var t = new WorkflowTrigger();
            switch (forms[0])
            {
                case "launch":
                    t.Kind = WorkflowTriggerKind.Launch;
                    if (e.GetProperty("launch").ValueKind != JsonValueKind.True)
                        Error(r, path + ".launch", UiText.Say("si scrive \"launch\": true.", "it is written \"launch\": true."));
                    break;
                case "reply":
                    t.Kind = WorkflowTriggerKind.Reply;
                    t.ReplyId = RequiredId(r, e, "reply", path + ".reply");
                    t.FromStep = RequiredId(r, e, "to", path + ".to");
                    break;
                case "after":
                    t.Kind = WorkflowTriggerKind.After;
                    var after = e.GetProperty("after");
                    if (after.ValueKind != JsonValueKind.Array)
                        Error(r, path + ".after", UiText.Say("\"after\" è la lista degli step che devono essere finiti, per esempio [\"ricerca\"].", "\"after\" is the list of steps that must be finished, for example [\"search\"]."));
                    else
                    {
                        var i = 0;
                        foreach (var s in after.EnumerateArray())
                        {
                            var sp = $"{path}.after[{i++}]";
                            if (s.ValueKind != JsonValueKind.String || !KebabId.IsMatch(s.GetString() ?? ""))
                                Error(r, sp, UiText.Say("è l'id di uno step (kebab-case).", "it is a step id (kebab-case)."));
                            else if (t.After.Contains(s.GetString()))
                                Error(r, sp, UiText.Say($"'{s.GetString()}' è già nella lista.", $"'{s.GetString()}' is already in the list."));
                            else
                                t.After.Add(s.GetString());
                        }
                        if (i == 0) Error(r, path + ".after", UiText.Say("la lista è vuota: dopo quali step parte questo?", "the list is empty: after which steps does this one start?"));
                    }
                    var wait = OptionalString(r, e, "wait", path + ".wait");
                    if (wait == "any") t.Wait = WorkflowWait.Any;
                    else if (wait != null && wait != "all")
                        Error(r, path + ".wait", UiText.Say($"'{wait}' non è un modo di attendere.", $"'{wait}' is not a way of waiting."), UiText.Say("usa all (tutti) oppure any (il primo)", "use all (every one) or any (the first)"));
                    break;
            }
            if (t.Kind != WorkflowTriggerKind.Reply && e.TryGetProperty("to", out _))
                Error(r, path + ".to", UiText.Say("\"to\" serve solo con \"reply\": dice sotto il messaggio di quale step sta il pulsante.", "\"to\" is only for \"reply\": it says under the message of which step the button sits."));
            if (t.Kind != WorkflowTriggerKind.After && e.TryGetProperty("wait", out _))
                Error(r, path + ".wait", UiText.Say("\"wait\" serve solo con \"after\".", "\"wait\" is only for \"after\"."));
            return t;
        }

        private static WorkflowLoop ReadLoop(WorkflowCheckResult r, JsonElement e, string path)
        {
            if (e.ValueKind != JsonValueKind.Object)
            {
                Error(r, path, UiText.Say("un ciclo è un oggetto: { \"id\": …, \"steps\": […], \"until\": \"approved\", … } oppure { …, \"times\": 3 }.", "a loop is an object: { \"id\": …, \"steps\": […], \"until\": \"approved\", … } or { …, \"times\": 3 }."));
                return null;
            }
            foreach (var old in new[] { "on", "then" })
                if (e.TryGetProperty(old, out _))
                    Error(r, path + "." + old, UiText.Say($"«{old}» era della versione 1.", $"«{old}» belonged to version 1."), UiText.Say("un ciclo «fino a che» si scrive \"until\": \"approved\", con \"max\" (facoltativo) e \"restart\"", "an «until» loop is written \"until\": \"approved\", with \"max\" (optional) and \"restart\""));
            UnknownKeys(r, e, path, LoopKeys.Concat(new[] { "on", "then" }).ToArray());
            var loop = new WorkflowLoop { Id = RequiredId(r, e, "id", path + ".id") };

            if (!e.TryGetProperty("steps", out var steps) || steps.ValueKind != JsonValueKind.Array)
                Error(r, path + ".steps", UiText.Say("manca la lista degli step a cui si applica il ciclo.", "the list of steps the loop applies to is missing."));
            else
            {
                var i = 0;
                foreach (var s in steps.EnumerateArray())
                {
                    var sp = $"{path}.steps[{i++}]";
                    if (s.ValueKind != JsonValueKind.String || !KebabId.IsMatch(s.GetString() ?? ""))
                        Error(r, sp, UiText.Say("è l'id di uno step (kebab-case).", "it is a step id (kebab-case)."));
                    else
                        loop.Steps.Add(s.GetString());
                }
                if (i == 0) Error(r, path + ".steps", UiText.Say("la lista è vuota.", "the list is empty."));
            }

            var hasUntil = e.TryGetProperty("until", out var until);
            var hasTimes = e.TryGetProperty("times", out var times);
            if (hasUntil == hasTimes)
            {
                Error(r, path, hasUntil
                        ? UiText.Say("un ciclo è «fino a che» (until) oppure «for» (times), non tutti e due.", "a loop is «until» (until) or «for» (times), not both.")
                        : UiText.Say("il ciclo non dice che tipo è.", "the loop does not say what kind it is."),
                    UiText.Say("\"until\": \"approved\" (rifai finché non è approvato) oppure \"times\": 3 (fai 3 giri)", "\"until\": \"approved\" (redo until approved) or \"times\": 3 (do 3 rounds)"));
                return loop;
            }

            if (hasUntil)
            {
                loop.Kind = WorkflowLoopKind.UntilApproved;
                if (until.ValueKind != JsonValueKind.String || until.GetString() != "approved")
                    Error(r, path + ".until", UiText.Say("un ciclo «fino a che» si ripete finché il lavoro non è approvato.", "an «until» loop repeats until the work is approved."), "\"until\": \"approved\"");
                if (e.TryGetProperty("max", out var max))
                {
                    if (max.ValueKind != JsonValueKind.Number || !max.TryGetInt32(out var m) || m < 1)
                        Error(r, path + ".max", UiText.Say("è un numero intero da 1 in su; se non c'è un limite, togli \"max\".", "it is an integer from 1 up; if there is no limit, remove \"max\"."));
                    else
                        loop.Max = m;
                }
                var restart = RequiredString(r, e, "restart", path + ".restart");
                if (restart == "manual") loop.Restart = WorkflowStart.Manual;
                else if (restart == "auto") loop.Restart = WorkflowStart.Auto;
                else if (restart != null)
                    Error(r, path + ".restart", UiText.Say($"'{restart}' non è un modo di ripartire.", $"'{restart}' is not a way of restarting."), UiText.Say("manual (la persona preme «Fai ripartire») oppure auto (riparte da solo)", "manual (the person presses «Restart») or auto (it restarts by itself)"));
            }
            else
            {
                loop.Kind = WorkflowLoopKind.Times;
                if (times.ValueKind != JsonValueKind.Number || !times.TryGetInt32(out var n) || n < 2)
                    Error(r, path + ".times", UiText.Say("è un numero intero da 2 in su: un giro solo non è un ciclo.", "it is an integer from 2 up: a single round is not a loop."));
                else
                    loop.Times = n;
                foreach (var k in new[] { "max", "restart" })
                    if (e.TryGetProperty(k, out _))
                        Error(r, path + "." + k, UiText.Say($"«{k}» serve ai cicli «fino a che» (until): un «for» fa esattamente \"times\" giri.", $"«{k}» is for «until» loops (until): a «for» does exactly \"times\" rounds."));
            }
            return loop;
        }

        /// <summary>
        /// Ogni {variabile} usata (brief, compito, testo di un ingresso) e ogni valore portato da un esito è dichiarato:
        /// altrimenti l'agente riceverebbe le parentesi così come sono, o il valore non arriverebbe ai passi dopo.
        /// </summary>
        private static void CheckVariables(WorkflowCheckResult r, WorkflowDescriptor wf)
        {
            for (var i = 0; i < wf.Steps.Count; i++)
            {
                var step = wf.Steps[i];
                var texts = new List<(string Text, string Path)> { (step.Brief, $"steps[{i}].brief"), (step.Task, $"steps[{i}].task") };
                texts.AddRange(step.Inputs.Where(kv => kv.Value.Text != null).Select(kv => (kv.Value.Text, $"steps[{i}].inputs.{kv.Key}")));
                texts.AddRange(step.Args.Select((a, k) => (a, $"steps[{i}].args[{k}]")));
                // Più documenti non entrano in un argomento solo: il programma riceverebbe un testo su più righe.
                for (var k = 0; k < step.Args.Count; k++)
                    foreach (Match m in Placeholder.Matches(step.Args[k] ?? ""))
                        if (wf.VariableTypes.TryGetValue(m.Groups[1].Value, out var type) && type == "files")
                            Error(r, $"steps[{i}].args[{k}]", UiText.Say($"{{{m.Groups[1].Value}}} è di tipo «files» (più documenti): non entra in un argomento solo.",
                                                                         $"{{{m.Groups[1].Value}}} is of type «files» (several documents): it does not fit in one argument."),
                                UiText.Say("dai al programma la cartella (tipo \"dir\") o un documento alla volta (tipo \"file\")", "give the program the folder (type \"dir\") or one document at a time (type \"file\")"));
                foreach (var (text, path) in texts.Where(t => t.Text != null))
                    foreach (Match m in Placeholder.Matches(text))
                        Undeclared(r, wf, m.Groups[1].Value, path);
                for (var o = 0; o < step.Outcomes.Count; o++)
                    foreach (var name in step.Outcomes[o].Values)
                        Undeclared(r, wf, name, $"steps[{i}].outcomes[{o}].values");
                foreach (var (value, variable) in step.Values)
                    Undeclared(r, wf, variable, $"steps[{i}].values.{value}");
            }
            CheckOrigins(r, wf);
        }

        /// <summary>Una variabile v4: <c>{ "description": …, "from": "launch" | "passo" | "passo.pulsante" }</c>.</summary>
        private static void ReadVariable(WorkflowCheckResult r, WorkflowDescriptor wf, JsonProperty p)
        {
            var path = "variables." + p.Name;
            var fix = UiText.Say($"\"{p.Name}\": {{ \"description\": \"che cos'è\", \"from\": \"launch\" }} — \"from\" è \"launch\" (la dà chi lancia), \"<step>\" (la calcola l'agente di quello step) o \"<step>.<pulsante>\" (la porta un pulsante o un esito)",
                                 $"\"{p.Name}\": {{ \"description\": \"what it is\", \"from\": \"launch\" }} — \"from\" is \"launch\" (given by whoever launches), \"<step>\" (computed by that step's agent) or \"<step>.<button>\" (carried by a button or an outcome)");
            if (p.Value.ValueKind != JsonValueKind.Object)
            {
                Error(r, path, UiText.Say("nella versione 4 una variabile dice che cos'è e da dove viene.", "in version 4 a variable says what it is and where it comes from."), fix);
                // La variabile c'è, le manca l'origine: chi la usa non riceve anche «non dichiarata».
                if (p.Value.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(p.Value.GetString())) wf.Variables[p.Name] = p.Value.GetString().Trim();
                return;
            }
            UnknownKeys(r, p.Value, path, VariableKeys);
            var description = RequiredString(r, p.Value, "description", path + ".description");
            var from = RequiredString(r, p.Value, "from", path + ".from");
            if (description != null) wf.Variables[p.Name] = description.Trim();
            var type = OptionalString(r, p.Value, "type", path + ".type");
            if (type != null)
            {
                if (WorkflowDescriptor.VariableTypeNames.Contains(type.Trim())) wf.VariableTypes[p.Name] = type.Trim();
                else Error(r, path + ".type", UiText.Say($"'{type}' non è un tipo di variabile.", $"'{type}' is not a variable type."),
                    UiText.Say("text (un testo), file (un documento), dir (una cartella) o files (più documenti, in ordine)", "text, file (one document), dir (a folder) or files (several documents, in order)"));
            }
            var proposed = OptionalString(r, p.Value, "default", path + ".default");
            if (proposed != null)
            {
                if (from?.Trim() == "launch") wf.VariableDefaults[p.Name] = proposed.Trim();
                else Error(r, path + ".default", UiText.Say("un valore proposto ha senso solo per una variabile iniziale: questa non la dà chi avvia.", "a proposed value only makes sense for an initial variable: this one is not given by whoever starts."),
                    UiText.Say("togli \"default\", oppure \"from\": \"launch\"", "remove \"default\", or \"from\": \"launch\""));
            }
            if (from == null) return;
            from = from.Trim();
            if (from == "launch")
                wf.Origins[p.Name] = new WorkflowVariableOrigin { Kind = WorkflowVariableOriginKind.Launch };
            else if (KebabId.IsMatch(from))
                wf.Origins[p.Name] = new WorkflowVariableOrigin { Kind = WorkflowVariableOriginKind.Step, Step = from };
            else if (OutputRef.Match(from) is { Success: true } m)
                wf.Origins[p.Name] = new WorkflowVariableOrigin { Kind = WorkflowVariableOriginKind.Button, Step = m.Groups[1].Value, Button = m.Groups[2].Value };
            else
                Error(r, path + ".from", UiText.Say($"'{from}' non è un'origine.", $"'{from}' is not an origin."), fix);
        }

        /// <summary>
        /// Le origini nominano cose che esistono: il passo; per un pulsante, l'esito del passo di una persona (quello di un
        /// agente lo dichiara la sua scheda: lo controlla l'unione); per un valore calcolato, il passo di un agente.
        /// </summary>
        private static void CheckOrigins(WorkflowCheckResult r, WorkflowDescriptor wf)
        {
            foreach (var (name, origin) in wf.Origins)
            {
                if (origin.Kind == WorkflowVariableOriginKind.Launch)
                {
                    if (!wf.Steps.Any(s => s.Trigger?.Kind == WorkflowTriggerKind.Launch))
                        Error(r, $"variables.{name}.from", UiText.Say("il workflow non si apre con un lancio: nessuno darebbe questo valore.", "the workflow does not open with a launch: no one would give this value."),
                            UiText.Say("dai la variabile a un pulsante o a uno step che la calcola", "have a button or a step that computes it carry the variable"));
                    continue;
                }
                var step = wf.Step(origin.Step);
                if (step == null)
                {
                    Error(r, $"variables.{name}.from", UiText.Say($"'{origin.Step}' non è l'id di nessun step.", $"'{origin.Step}' is not the id of any step."), Known(wf.Steps.Select(s => s.Id).Where(id => id != null)));
                    continue;
                }
                if (step.IsProgram)
                {
                    Error(r, $"variables.{name}.from", UiText.Say($"'{step.Id}' è uno step programma: non dà variabili al giro.", $"'{step.Id}' is a program step: it gives no variables to the round."),
                        UiText.Say("la variabile la dà chi lancia (\"launch\"), un agente o l'esito di una persona", "the variable is given by whoever launches (\"launch\"), an agent or a person's outcome"));
                    continue;
                }
                if (origin.Kind == WorkflowVariableOriginKind.Step && step.IsPerson)
                    Error(r, $"variables.{name}.from", UiText.Say($"'{step.Id}' è lo step di una persona: i suoi valori li porta un esito.", $"'{step.Id}' is a person's step: its values are carried by an outcome."),
                        UiText.Say($"\"from\": \"{step.Id}.<esito>\"", $"\"from\": \"{step.Id}.<outcome>\""));
                if (origin.Kind == WorkflowVariableOriginKind.Button && step.IsPerson)
                {
                    var outcome = step.Outcomes.FirstOrDefault(o => o.Id == origin.Button);
                    if (outcome == null)
                        Error(r, $"variables.{name}.from", UiText.Say($"lo step '{step.Id}' non ha l'esito '{origin.Button}'.", $"step '{step.Id}' has no outcome '{origin.Button}'."),
                            UiText.Say("esiti dello step: ", "outcomes of the step: ") + string.Join(", ", step.Outcomes.Select(o => o.Id)));
                    else if (!outcome.Values.Contains(name))
                        Error(r, $"variables.{name}.from", UiText.Say($"l'esito '{origin.Button}' dello step '{step.Id}' non porta {{{name}}}.", $"outcome '{origin.Button}' of step '{step.Id}' does not carry {{{name}}}."),
                            UiText.Say($"aggiungi \"{name}\" ai \"values\" dell'esito", $"add \"{name}\" to the outcome's \"values\""));
                }
            }
            // Un esito che porta una variabile la cui origine dice un'altra cosa: una variabile ha una sola origine.
            for (var i = 0; i < wf.Steps.Count; i++)
                for (var o = 0; o < wf.Steps[i].Outcomes.Count; o++)
                    foreach (var name in wf.Steps[i].Outcomes[o].Values)
                        if (wf.Origins.TryGetValue(name, out var origin) && origin.Step != wf.Steps[i].Id   // stesso passo scritto male: l'ha già detto l'origine
                            && !(origin.Kind == WorkflowVariableOriginKind.Button && origin.Step == wf.Steps[i].Id && origin.Button == wf.Steps[i].Outcomes[o].Id))
                            Error(r, $"steps[{i}].outcomes[{o}].values", UiText.Say($"{{{name}}} viene da «{origin}», non da questo esito: una variabile ha una sola origine.", $"{{{name}}} comes from «{origin}», not from this outcome: a variable has one origin."),
                                UiText.Say("due origini = due variabili: dai a questa un altro nome", "two origins = two variables: give this one another name"));
            for (var i = 0; i < wf.Steps.Count; i++)
                foreach (var (value, variable) in wf.Steps[i].Values)
                    if (wf.Origins.TryGetValue(variable, out var origin) && !(origin.Kind == WorkflowVariableOriginKind.Step && origin.Step == wf.Steps[i].Id))
                        Error(r, $"steps[{i}].values.{value}", UiText.Say($"{{{variable}}} viene da «{origin}», non da questo step.", $"{{{variable}}} comes from «{origin}», not from this step."),
                            UiText.Say($"in \"variables\": \"{variable}\": {{ …, \"from\": \"{wf.Steps[i].Id}\" }}", $"in \"variables\": \"{variable}\": {{ …, \"from\": \"{wf.Steps[i].Id}\" }}"));
        }

        private static void Undeclared(WorkflowCheckResult r, WorkflowDescriptor wf, string name, string path)
        {
            if (wf.Variables.ContainsKey(name)) return;
            Error(r, path, UiText.Say($"'{{{name}}}' non è una variabile dichiarata.", $"'{{{name}}}' is not a declared variable."),
                wf.Variables.Count == 0
                    ? UiText.Say($"dichiarala in \"variables\": {{ \"{name}\": {{ \"description\": \"che cos'è\", \"from\": \"launch\" }} }}", $"declare it in \"variables\": {{ \"{name}\": {{ \"description\": \"what it is\", \"from\": \"launch\" }} }}")
                    : UiText.Say("variabili dichiarate: ", "declared variables: ") + string.Join(", ", wf.Variables.Keys));
        }

        /// <summary>Riferimenti, unicità, raggiungibilità, assenza di cicli nascosti: ciò che si vede solo guardando tutti i passi.</summary>
        private static void CheckGraph(WorkflowCheckResult r, WorkflowDescriptor wf)
        {
            var index = new Dictionary<string, int>();
            for (var i = 0; i < wf.Steps.Count; i++)
            {
                var id = wf.Steps[i].Id;
                if (id == null) continue;
                if (index.ContainsKey(id))
                    Error(r, $"steps[{i}].id", UiText.Say($"'{id}' è già l'id di steps[{index[id]}]: gli id sono unici.", $"'{id}' is already the id of steps[{index[id]}]: ids are unique."));
                else
                    index[id] = i;
            }

            for (var i = 0; i < wf.Steps.Count; i++)
            {
                var t = wf.Steps[i].Trigger;
                if (t == null) continue;
                var where = t.Kind == WorkflowTriggerKind.Reply ? ".to" : ".after";
                foreach (var src in t.Sources.Where(s => s != null))
                {
                    if (!index.ContainsKey(src))
                        Error(r, $"steps[{i}].trigger{where}", UiText.Say($"'{src}' non è l'id di nessun step.", $"'{src}' is not the id of any step."), Known(index.Keys));
                    else if (src == wf.Steps[i].Id)
                        Error(r, $"steps[{i}].trigger{where}", UiText.Say("uno step non può partire da sé stesso: per ripeterlo si dichiara un ciclo in \"loops\".", "a step cannot start from itself: to repeat it, declare a loop in \"loops\"."));
                }
            }

            var loopIds = new HashSet<string>();
            var looped = new Dictionary<string, string>();
            for (var i = 0; i < wf.Loops.Count; i++)
            {
                var loop = wf.Loops[i];
                if (loop.Id != null && !loopIds.Add(loop.Id))
                    Error(r, $"loops[{i}].id", UiText.Say($"'{loop.Id}' è già l'id di un altro ciclo.", $"'{loop.Id}' is already the id of another loop."));
                for (var j = 0; j < loop.Steps.Count; j++)
                {
                    var stepId = loop.Steps[j];
                    if (!index.ContainsKey(stepId))
                    {
                        Error(r, $"loops[{i}].steps[{j}]", UiText.Say($"'{stepId}' non è l'id di nessun step.", $"'{stepId}' is not the id of any step."), Known(index.Keys));
                        continue;
                    }
                    // Un ciclo per tipo: «for» e «fino a che» insieme hanno un senso (ogni giro si rifà finché non è approvato),
                    // due dello stesso tipo no (quale dei due conta?).
                    var key = stepId + "|" + loop.Kind;
                    if (looped.TryGetValue(key, out var other))
                        Error(r, $"loops[{i}].steps[{j}]", UiText.Say($"'{stepId}' è già nel ciclo '{other}', dello stesso tipo: uno step sta al più in un ciclo «fino a che» e in un «for».", $"'{stepId}' is already in loop '{other}', of the same kind: a step is in at most one «until» loop and one «for»."));
                    else
                        looped[key] = loop.Id;
                    // Le uscite di un agente stanno nella scheda: «fino a che è approvato» senza uscite lo dice la verifica di
                    // progetto, quando le schede sono unite. Una persona invece non consegna niente da approvare.
                    if (wf.Step(stepId).IsProgram)
                        Error(r, $"loops[{i}].steps[{j}]", UiText.Say($"'{stepId}' è uno step programma: i cicli ripetono il lavoro di un agente.", $"'{stepId}' is a program step: loops repeat an agent's work."));
                    else if (wf.Step(stepId).IsPerson)
                        Error(r, $"loops[{i}].steps[{j}]", UiText.Say($"'{stepId}' è lo step di una persona: i cicli ripetono il lavoro di un agente.", $"'{stepId}' is a person's step: loops repeat an agent's work."));
                }
            }

            for (var i = 0; i < wf.Steps.Count; i++)
            {
                var t = wf.Steps[i].Trigger;
                // Il pulsante di un passo di una persona è uno dei suoi esiti; quello di un agente lo dichiara la sua scheda.
                if (t?.Kind != WorkflowTriggerKind.Reply || t.FromStep == null || t.ReplyId == null) continue;
                var source = wf.Step(t.FromStep);
                if (source?.IsProgram == true)
                    Error(r, $"steps[{i}].trigger.reply", UiText.Say($"'{source.Id}' è uno step programma: non ha pulsanti.", $"'{source.Id}' is a program step: it has no buttons."),
                        UiText.Say($"\"after\": [\"{source.Id}\"]", $"\"after\": [\"{source.Id}\"]"));
                else if (source?.IsPerson == true && !source.Outcomes.Any(o => o.Id == t.ReplyId))
                    Error(r, $"steps[{i}].trigger.reply", UiText.Say($"'{t.ReplyId}' non è un esito dello step '{source.Id}'.", $"'{t.ReplyId}' is not an outcome of step '{source.Id}'."),
                        UiText.Say("esiti: ", "outcomes: ") + string.Join(", ", source.Outcomes.Select(o => o.Id)));
            }

            // Un ingresso può ricevere solo l'uscita di un passo che viene prima: altrimenti al momento di partire non c'è.
            var sources = wf.Steps.Where(s => s.Id != null && index.ContainsKey(s.Id))
                .ToDictionary(s => s.Id, s => s.Trigger?.Sources.Where(x => x != null).ToList() ?? new List<string>());
            for (var i = 0; i < wf.Steps.Count; i++)
            {
                var step = wf.Steps[i];
                if (step.Id == null || !sources.ContainsKey(step.Id)) continue;
                var before = Ancestors(step.Id, sources);
                foreach (var (name, input) in step.Inputs)
                    for (var k = 0; k < input.From.Count; k++)
                    {
                        var from = input.From[k];
                        var of = from.Substring(0, from.IndexOf('.'));
                        var where = input.From.Count == 1 ? $"steps[{i}].inputs.{name}.from" : $"steps[{i}].inputs.{name}.from[{k}]";
                        if (!index.ContainsKey(of))
                            Error(r, where, UiText.Say($"'{of}' non è l'id di nessun step.", $"'{of}' is not the id of any step."), Known(index.Keys));
                        else if (!before.Contains(of))
                            Error(r, where, UiText.Say($"'{of}' non viene prima di '{step.Id}': quando '{step.Id}' parte, la sua uscita non c'è ancora.", $"'{of}' does not come before '{step.Id}': when '{step.Id}' starts, its output is not there yet."),
                                UiText.Say("fai partire lo step dopo di lui (\"after\"), o prendi l'uscita di uno step che viene prima", "start the step after it (\"after\"), or take the output of a step that comes before"));
                    }
            }

            if (!wf.Steps.Any(s => s.Trigger?.Kind == WorkflowTriggerKind.Launch))
            {
                Error(r, "steps", UiText.Say("nessun step parte da un lancio della persona: il workflow non comincerebbe mai.", "no step starts from a launch by the person: the workflow would never begin."),
                    UiText.Say("il primo step ha \"trigger\": { \"launch\": true }, \"start\": \"manual\"", "the first step has \"trigger\": { \"launch\": true }, \"start\": \"manual\""));
                return;
            }

            // Grafo: arco da ogni passo sorgente al passo che fa partire.
            var next = wf.Steps.Where(s => s.Id != null && index.ContainsKey(s.Id)).ToDictionary(s => s.Id, _ => new List<string>());
            foreach (var s in wf.Steps.Where(s => s.Id != null && s.Trigger != null))
                foreach (var src in s.Trigger.Sources.Where(x => x != null && next.ContainsKey(x) && x != s.Id))
                    next[src].Add(s.Id);

            // Nessun ritorno tra i passi: le ripetizioni si dichiarano in «loops», dove si vedono e si contano.
            var state = new Dictionary<string, int>();
            foreach (var id in next.Keys)
            {
                var cycle = FindCycle(id, next, state, new Stack<string>());
                if (cycle != null)
                {
                    Error(r, $"steps[{index[cycle[0]]}]", UiText.Say($"gli step si fanno partire a vicenda: {string.Join(" → ", cycle)}.", $"the steps start each other: {string.Join(" → ", cycle)}."),
                        UiText.Say("gli step formano una catena senza ritorni; per ripetere uno step dichiara un ciclo in \"loops\" (until o times)", "steps form a chain with no way back; to repeat a step, declare a loop in \"loops\" (until or times)"));
                    break;
                }
            }

            var reached = new HashSet<string>();
            var queue = new Queue<string>(wf.Steps.Where(s => s.Trigger?.Kind == WorkflowTriggerKind.Launch && s.Id != null).Select(s => s.Id));
            while (queue.Count > 0)
            {
                var id = queue.Dequeue();
                if (!reached.Add(id)) continue;
                if (next.TryGetValue(id, out var outs)) foreach (var o in outs) queue.Enqueue(o);
            }
            foreach (var s in wf.Steps.Where(s => s.Id != null && index.ContainsKey(s.Id) && !reached.Contains(s.Id)))
                Error(r, $"steps[{index[s.Id]}]", UiText.Say($"lo step '{s.Id}' non parte mai: nessuna catena lo raggiunge da un lancio.", $"step '{s.Id}' never starts: no chain reaches it from a launch."));
        }

        /// <summary>I passi da cui uno dipende, anche alla lontana: le sorgenti delle sue sorgenti.</summary>
        private static HashSet<string> Ancestors(string id, Dictionary<string, List<string>> sources)
        {
            var seen = new HashSet<string>();
            var stack = new Stack<string>(sources.TryGetValue(id, out var first) ? first : new List<string>());
            while (stack.Count > 0)
            {
                var s = stack.Pop();
                if (!seen.Add(s)) continue;
                if (sources.TryGetValue(s, out var more)) foreach (var m in more) stack.Push(m);
            }
            return seen;
        }

        private static List<string> FindCycle(string id, Dictionary<string, List<string>> next, Dictionary<string, int> state, Stack<string> path)
        {
            if (state.TryGetValue(id, out var st))
            {
                if (st == 2) return null;
                var trail = path.Reverse().ToList();
                var from = trail.IndexOf(id);
                return trail.Skip(from).Append(id).ToList();
            }
            state[id] = 1;
            path.Push(id);
            foreach (var n in next[id])
            {
                var c = FindCycle(n, next, state, path);
                if (c != null) return c;
            }
            path.Pop();
            state[id] = 2;
            return null;
        }

        // ---- lettura dei valori ----

        private static void UnknownKeys(WorkflowCheckResult r, JsonElement e, string path, string[] known)
        {
            var shown = known.Where(k => k != "assignment" && k != "approval" && k != "on" && k != "then");
            foreach (var p in e.EnumerateObject().Where(p => !known.Contains(p.Name)))
                Error(r, Join(path, p.Name), UiText.Say($"chiave sconosciuta '{p.Name}'.", $"unknown key '{p.Name}'."), UiText.Say("chiavi ammesse qui: ", "keys allowed here: ") + string.Join(", ", shown));
        }

        private static string RequiredString(WorkflowCheckResult r, JsonElement e, string key, string path)
        {
            if (!e.TryGetProperty(key, out var v))
            {
                Error(r, path, UiText.Say($"manca '{key}'.", $"'{key}' is missing."));
                return null;
            }
            if (v.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(v.GetString()))
            {
                Error(r, path, UiText.Say($"'{key}' è una stringa non vuota.", $"'{key}' is a non-empty string."));
                return null;
            }
            return v.GetString().Trim();
        }

        private static string OptionalString(WorkflowCheckResult r, JsonElement e, string key, string path)
        {
            if (!e.TryGetProperty(key, out var v)) return null;
            if (v.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(v.GetString()))
            {
                Error(r, path, UiText.Say($"'{key}' è una stringa non vuota; se non serve, toglila.", $"'{key}' is a non-empty string; if it is not needed, remove it."));
                return null;
            }
            return v.GetString().Trim();
        }

        private static string RequiredId(WorkflowCheckResult r, JsonElement e, string key, string path)
        {
            var v = RequiredString(r, e, key, path);
            if (v != null && !KebabId.IsMatch(v))
            {
                Error(r, path, UiText.Say($"'{v}' non è kebab-case (minuscole, cifre e trattini).", $"'{v}' is not kebab-case (lowercase letters, digits and hyphens)."));
                return null;
            }
            return v;
        }

        private static string Join(string path, string key) => string.IsNullOrEmpty(path) ? key : path + "." + key;
        private static string Known(IEnumerable<string> ids) => UiText.Say("step esistenti: ", "existing steps: ") + string.Join(", ", ids);
        private static string KindName(WorkflowTriggerKind k) => k.ToString().ToLowerInvariant();

        private static void Error(WorkflowCheckResult r, string path, string message, string fix = null) =>
            r.Issues.Add(new WorkflowIssue { Severity = WorkflowSeverity.Error, Path = path, Message = message, Fix = fix });

        private static void Warning(WorkflowCheckResult r, string path, string message, string fix = null) =>
            r.Issues.Add(new WorkflowIssue { Severity = WorkflowSeverity.Warning, Path = path, Message = message, Fix = fix });
    }
}
