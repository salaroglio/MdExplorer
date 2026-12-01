using System.Collections.Generic;
using System.Linq;
using System.Text;
using MdExplorer.Features.Agents.Workflow.Scheduler;

namespace MdExplorer.Features.Agents
{
    /// <summary>
    /// I testi che MdExplorer scrive agli agenti e alla persona nella posta, nella lingua dell'interfaccia (16/10/2026).
    /// <para>
    /// Le etichette in testa ai messaggi agli agenti sono il protocollo con le schede: <c>[INCARICO]</c>/<c>[ASSIGNMENT]</c> e
    /// <c>[RISPOSTA LIBERA]</c>/<c>[FREE REPLY]</c>. Una scheda deve riconoscerle tutte e due, perché su un progetto lavorano
    /// persone con lingue diverse e ogni computer scrive nella sua.
    /// </para>
    /// </summary>
    public static class AgentTexts
    {
        public const string AssignmentIt = "[INCARICO]";
        public const string AssignmentEn = "[ASSIGNMENT]";
        public const string FreeReplyIt = "[RISPOSTA LIBERA]";
        public const string FreeReplyEn = "[FREE REPLY]";
        /// <summary>Il mittente del «tocca a te» di un passo di una persona: non è un agente, è il workflow.</summary>
        public const string PersonStepSender = "workflow";
        /// <summary>L'origine (<c>TriggerSource</c>) del «tocca a te»: i suoi pulsanti chiudono il passo, non svegliano un agente.</summary>
        public const string PersonStepSource = "person-step";

        /// <summary>«it» o qualunque altra cosa (inglese): come <c>IUiLanguage.Current</c>.</summary>
        public static bool IsItalian(string lang) => lang == "it";

        public static string Pick(string lang, string it, string en) => IsItalian(lang) ? it : en;

        /// <summary>
        /// L'incarico di un passo del workflow, composto da MDE (workflow v3, F3): il lavoro della scheda, gli ingressi
        /// risolti (i file con il commit approvato), le uscite da consegnare, il brief del workflow, il giro e il passo.
        /// </summary>
        /// <summary>
        /// L'incarico di un agente «un lavoro, un prompt» (sprint 2026-12-01-Il-Workflow-Al-Centro, D5): il SUO prompt, con i
        /// parametri riempiti dal workflow (variabili del giro, file dei passi prima, entry point del responsabile), poi il
        /// contesto del giro: da dove vengono i file, che cosa consegna, quali valori calcola, giro e passo. È lo stesso prompt
        /// con cui l'agente lavora quando lo lancia una persona: cambia solo chi riempie i parametri.
        /// </summary>
        private static string PromptAssignment(string lang, SchedulerAction action, string roundId)
        {
            var it = IsItalian(lang);
            string Say(string i, string e) => it ? i : e;
            var values = new Dictionary<string, string>();
            foreach (var input in action.Inputs)
                // Più documenti (una variabile «files») stanno nel giro uno per riga: nel prompt diventano un elenco in linea.
                values[input.Id] = (input.Text == null ? null : string.Join(", ", input.Text.Split('\n').Select(x => x.Trim()).Where(x => x.Length > 0)))
                    ?? (input.Files.Count > 0 ? string.Join(", ", input.Files.Select(f => f.Path))
                    // Un entry point obbligatorio ancora da dare: lo vede solo il responsabile, nell'anteprima prima di avviare.
                    : input.Pending && input.Ask == Workflow.WorkflowInput.AskRequired ? Say($"‹{input.Id}: da indicare all'avvio›", $"‹{input.Id}: to give when starting›")
                    : Say("(non indicato)", "(not given)"));
            var text = new StringBuilder((it ? AssignmentIt : AssignmentEn) + "\n\n"
                + MdExplorer.Features.Execution.AgentPromptComposer.Substitute(action.Prompt, values).Trim());

            var files = action.Inputs.Where(i => i.Files.Count > 0).ToList();
            if (files.Count > 0)
            {
                text.Append(Say("\n\nI file che ricevi:", "\n\nThe files you receive:"));
                foreach (var input in files)
                    foreach (var f in input.Files)
                        text.Append($"\n- {f.Path} — " + Say($"uscita «{f.Output}» di «{f.StepLabel}», approvata", $"output «{f.Output}» of «{f.StepLabel}», approved")
                                    + (f.Commit == null ? "" : Say($" nel commit {f.Commit}", $" in commit {f.Commit}")));
            }

            if (action.Outputs.Count > 0)
            {
                text.Append(Say("\n\nConsegni:", "\n\nYou deliver:"));
                foreach (var o in action.Outputs)
                {
                    var verb = o.Action switch
                    {
                        "updates" => Say("aggiorni", "you update"),
                        "downloads" => Say("scarichi", "you download"),
                        _ => Say("scrivi", "you write"),
                    };
                    text.Append($"\n- {o.Id}: {o.Path} ({verb})"
                        + (o.Path.Contains('*') ? Say("; il «*» del nome lo completi tu", "; you fill in the «*» of the name") : "")
                        + (string.IsNullOrWhiteSpace(o.Note) ? "" : " — " + o.Note.Trim()));
                }
            }

            text.Append(ValuesToDeliver(lang, action.Values));

            if (!string.IsNullOrWhiteSpace(action.Brief))
                text.Append(Say("\n\nIndicazioni del workflow: ", "\n\nWorkflow notes: ") + action.Brief.Trim());

            text.Append(Say($"\n\nGiro {roundId}, passo «{action.Step.Label}»", $"\n\nRound {roundId}, step «{action.Step.Label}»"));
            if (action.Round > 1) text.Append(Say($", giro {action.Round}", $", round {action.Round}"));
            if (action.Attempt > 1) text.Append(Say($", tentativo {action.Attempt}", $", attempt {action.Attempt}"));
            return text.Append('.').ToString();
        }

        /// <summary>
        /// I valori che il lavoro calcola per il giro (v4, metodo del 30/11/2026): come consegnarli, uno per chiamata, prima di
        /// finire. Vuoto se non ce ne sono.
        /// </summary>
        public static string ValuesToDeliver(string lang, IReadOnlyList<Yaml.Models.AgentCardValue> values)
        {
            if (values == null || values.Count == 0) return "";
            var it = IsItalian(lang);
            var text = new StringBuilder(it
                ? "\n\nValori da calcolare: consegnali a MdExplorer con lo strumento SetRoundValue (un valore per chiamata) prima di finire. Il passo non finisce senza, e i passi dopo li ricevono:"
                : "\n\nValues to compute: deliver them to MdExplorer with the SetRoundValue tool (one value per call) before you finish. The step does not finish without them, and the steps after receive them:");
            foreach (var v in values)
                text.Append($"\n- {v.Id}" + (string.IsNullOrWhiteSpace(v.Description) ? "" : ": " + v.Description.Trim()));
            return text.ToString();
        }

        public static string Assignment(string lang, SchedulerAction action, string roundId)
        {
            var it = IsItalian(lang);
            string Say(string i, string e) => it ? i : e;
            var description = (action.SkillDescription ?? "").Trim().TrimEnd('.');
            if (action.Prompt != null) return PromptAssignment(lang, action, roundId);
            var text = new StringBuilder((it ? AssignmentIt : AssignmentEn) + " "
                + Say($"Lavoro «{action.Skill}» della tua scheda", $"Job «{action.Skill}» of your card")
                + (description.Length > 0 ? ": " + description : "") + ".");

            if (action.Inputs.Count > 0)
            {
                text.Append(Say("\n\nIngressi:", "\n\nInputs:"));
                foreach (var input in action.Inputs)
                {
                    var head = "\n- " + input.Id + (string.IsNullOrWhiteSpace(input.Description) ? "" : $" ({input.Description.Trim()})");
                    if (input.Text != null) { text.Append(head + ": " + input.Text); continue; }
                    text.Append(head + ":");
                    foreach (var f in input.Files)
                        text.Append($"\n  - {f.Path} — " + Say($"uscita «{f.Output}» di «{f.StepLabel}», approvata", $"output «{f.Output}» of «{f.StepLabel}», approved")
                                    + (f.Commit == null ? "" : Say($" nel commit {f.Commit}", $" in commit {f.Commit}")));
                }
            }

            if (action.Outputs.Count > 0)
            {
                text.Append(Say("\n\nConsegni:", "\n\nYou deliver:"));
                foreach (var o in action.Outputs)
                {
                    var verb = o.Action switch
                    {
                        "updates" => Say("aggiorni", "you update"),
                        "downloads" => Say("scarichi", "you download"),
                        _ => Say("scrivi", "you write"),
                    };
                    text.Append($"\n- {o.Id}: {o.Path} ({verb})"
                        + (o.Path.Contains('*') ? Say("; il «*» del nome lo completi tu", "; you fill in the «*» of the name") : "")
                        + (string.IsNullOrWhiteSpace(o.Note) ? "" : " — " + o.Note.Trim()));
                }
            }

            text.Append(ValuesToDeliver(lang, action.Values));

            if (!string.IsNullOrWhiteSpace(action.Brief))
                text.Append(Say("\n\nIndicazioni del workflow: ", "\n\nWorkflow notes: ") + action.Brief.Trim());

            text.Append(Say($"\n\nGiro {roundId}, passo «{action.Step.Label}»", $"\n\nRound {roundId}, step «{action.Step.Label}»"));
            if (action.Round > 1) text.Append(Say($", giro {action.Round}", $", round {action.Round}"));
            if (action.Attempt > 1) text.Append(Say($", tentativo {action.Attempt}", $", attempt {action.Attempt}"));
            return text.Append('.').ToString();
        }

        /// <summary>
        /// «Tocca a te»: il passo di una persona (workflow v3, F4). Il compito, che cosa riceve (con le versioni approvate),
        /// che cosa scrive prima di chiudere, e come si chiude: con uno dei pulsanti.
        /// </summary>
        public static string PersonTurn(string lang, SchedulerAction action, string roundId)
        {
            var it = IsItalian(lang);
            string Say(string i, string e) => it ? i : e;
            var step = action.Step;
            var text = new StringBuilder(Say($"Tocca a te: «{step.Label}» (ruolo {step.Person}).", $"Your turn: «{step.Label}» (role {step.Person})."));
            if (!string.IsNullOrWhiteSpace(action.Task)) text.Append("\n\n" + action.Task.Trim());
            if (action.Inputs.Count > 0)
            {
                text.Append(Say("\n\nChe cosa ricevi:", "\n\nWhat you receive:"));
                foreach (var input in action.Inputs)
                {
                    if (input.Text != null) { text.Append($"\n- {input.Id}: {input.Text}"); continue; }
                    text.Append($"\n- {input.Id}:");
                    foreach (var f in input.Files)
                        text.Append($"\n  - {f.Path} — " + Say($"uscita «{f.Output}» di «{f.StepLabel}», approvata", $"output «{f.Output}» of «{f.StepLabel}», approved")
                                    + (f.Commit == null ? "" : Say($" nel commit {f.Commit}", $" in commit {f.Commit}")));
                }
            }
            if (action.Outputs.Count > 0)
            {
                text.Append(Say("\n\nPrima di chiudere scrivi, fai il commit e pubblica:", "\n\nBefore closing, write, commit and publish:"));
                foreach (var o in action.Outputs)
                    text.Append($"\n- {o.Id}: {o.Path}" + (string.IsNullOrWhiteSpace(o.Note) ? "" : " — " + o.Note.Trim()));
            }
            text.Append(Say("\n\nChiudi il passo con uno dei pulsanti qui sotto.", "\n\nClose the step with one of the buttons below."));
            text.Append(Say($"\n\nGiro {roundId}, passo «{step.Label}».", $"\n\nRound {roundId}, step «{step.Label}»."));
            return text.ToString();
        }

        /// <summary>La persona ha scritto con parole sue a un messaggio che proponeva pulsanti.</summary>
        public static string FreeReply(string lang, string personText, string quotedPrevious, IReadOnlyList<ResolvedReply> offered)
        {
            var it = IsItalian(lang);
            var replies = offered == null || offered.Count == 0
                ? (it ? "nessuna" : "none")
                : string.Join("; ", offered.Select(r => it ? $"«{r.Label}» (messaggio: {r.Message})" : $"«{r.Label}» (message: {r.Message})"));
            return it
                ? $"{FreeReplyIt} {(personText ?? "").Trim()}\n\nLa persona ti ha scritto con parole sue, rispondendo a questo tuo messaggio:\n{quotedPrevious}\n\nRisposte che le avevi proposto come pulsanti: {replies}."
                : $"{FreeReplyEn} {(personText ?? "").Trim()}\n\nThe person wrote to you in their own words, replying to this message of yours:\n{quotedPrevious}\n\nReplies you had offered as buttons: {replies}.";
        }
    }
}
