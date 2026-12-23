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
        /// <summary>
        /// L'origine della domanda «Rifai o tieni?» (D17, 06/12/2026): un passo già fatto dipende da un passo rifatto dopo un
        /// ritorno. Come il «tocca a te», i suoi pulsanti rispondono al workflow, non a un agente.
        /// </summary>
        public const string RecheckSource = "workflow-recheck";
        /// <summary>
        /// Il messaggio di un agente lanciato a mano che ha finito senza consegnare file (23/12/2026): nessuna richiesta da
        /// approvare lo accompagna, quindi resta tra le cose da fare finché la persona non lo apre.
        /// </summary>
        public const string NothingDeliveredSource = "nothing-delivered";
        /// <summary>Il lavoro di un agente non è riuscito: turno finito in errore, o lavoro fatto e non pubblicato (23/12/2026).</summary>
        public const string RunFailedSource = "run-failed";

        /// <summary>Un messaggio che racconta un lavoro andato male: in posta è rosso, e resta da fare finché non viene aperto.</summary>
        public static bool IsFailure(string triggerSource) => triggerSource == NothingDeliveredSource || triggerSource == RunFailedSource;
        public const string RecheckRedo = "rifai";
        public const string RecheckKeep = "tieni";

        /// <summary>Un messaggio del workflow alla persona i cui pulsanti chiudono qualcosa nel giro: il «tocca a te» o «Rifai o tieni?».</summary>
        public static bool IsWorkflowQuestion(string triggerSource) => triggerSource == PersonStepSource || triggerSource == RecheckSource;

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
                    // Un entry point ancora da dare: lo vede solo il responsabile, nell'anteprima prima di avviare. Anche quello
                    // facoltativo (08/12/2026: prima l'anteprima diceva «(non indicato)» quando il campo era ancora da riempire).
                    : input.Pending && input.Ask == Workflow.WorkflowInput.AskRequired ? Say($"‹{input.Id}: da indicare all'avvio›", $"‹{input.Id}: to give when starting›")
                    : input.Pending && !input.Answered ? Say($"‹{input.Id}: facoltativo, si indica all'avvio›", $"‹{input.Id}: optional, given when starting›")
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

            text.Append(Say($"\n\nGiro {roundId}, step «{action.Step.Label}»", $"\n\nRound {roundId}, step «{action.Step.Label}»"));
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
                ? "\n\nValori da calcolare: consegnali a MdExplorer con lo strumento SetRoundValue (un valore per chiamata) prima di finire. Lo step non finisce senza, e gli step dopo li ricevono:"
                : "\n\nValues to compute: deliver them to MdExplorer with the SetRoundValue tool (one value per call) before you finish. The step does not finish without them, and the steps after receive them:");
            foreach (var v in values)
                text.Append($"\n- {v.Id}" + (string.IsNullOrWhiteSpace(v.Description) ? "" : ": " + v.Description.Trim()));
            return text.ToString();
        }

        public static string Assignment(string lang, SchedulerAction action, string roundId)
        {
            // Un agente fa un lavoro solo, con il suo prompt: senza prompt il workflow non si unisce alla scheda, e il passo
            // non parte. Arrivare qui senza vuol dire un giro di prima (forma vecchia): si dice, invece di inventare il testo.
            if (action.Prompt == null)
                throw new System.InvalidOperationException(MdExplorer.Features.Services.UiText.Say(
                    $"Lo step «{action.Step?.Label}» non ha il prompt della scheda: il giro {roundId} è di prima della forma «un agente, un lavoro». Annullalo e avvia di nuovo il workflow.",
                    $"Step «{action.Step?.Label}» has no prompt from the card: round {roundId} predates the «one agent, one job» form. Cancel it and start the workflow again."));
            return PromptAssignment(lang, action, roundId);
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
            text.Append(Say("\n\nChiudi lo step con uno dei pulsanti qui sotto.", "\n\nClose the step with one of the buttons below."));
            text.Append(Say($"\n\nGiro {roundId}, step «{step.Label}».", $"\n\nRound {roundId}, step «{step.Label}»."));
            return text.ToString();
        }

        /// <summary>Il pulsante che avvia uno step programma, sotto il suo messaggio.</summary>
        public const string ProgramRunReply = "run";

        /// <summary>
        /// Lo step programma da avviare (sprint «Lo step programma»): programma, argomenti già sostituiti, isolamento, file che
        /// entrano nel ramo del giro. Termini da workflow, forma impersonale.
        /// </summary>
        public static string ProgramTurn(string lang, SchedulerAction action, string roundId)
        {
            var it = IsItalian(lang);
            string Say(string i, string e) => it ? i : e;
            var step = action.Step;
            var text = new StringBuilder(Say($"Step programma da avviare: «{step.Label}» (responsabile {step.Owner}).",
                                             $"Program step to start: «{step.Label}» (owner {step.Owner})."));
            text.Append(Say("\n\nProgramma: ", "\n\nProgram: ") + step.Run);
            if (action.Args.Count > 0)
            {
                text.Append(Say("\nArgomenti:", "\nArguments:"));
                foreach (var a in action.Args) text.Append($"\n- `{a}`");
            }
            text.Append(Say("\nIsolamento: ", "\nIsolation: ") + step.Sandbox switch
            {
                Workflow.WorkflowSandbox.Strict => Say("isolato, senza rete", "isolated, no network"),
                Workflow.WorkflowSandbox.Network => Say("isolato, con la rete", "isolated, with network"),
                Workflow.WorkflowSandbox.Off => Say("non isolato (richiede «esegui codice» nel progetto)", "not isolated (requires «run code» in the project)"),
                _ => step.Sandbox,
            });
            if (action.Outputs.Count > 0)
            {
                text.Append(Say("\n\nFile che entrano nel ramo del giro:", "\n\nFiles that enter the round branch:"));
                foreach (var o in action.Outputs)
                    text.Append($"\n- {o.Id}: {o.Path}" + (string.IsNullOrWhiteSpace(o.Note) ? "" : " — " + o.Note.Trim()));
            }
            text.Append(Say("\n\nEsito dal codice di uscita: 0 = completato, altro = non riuscito. Tempo massimo: 10 minuti.",
                            "\n\nOutcome from the exit code: 0 = done, anything else = failed. Time limit: 10 minutes."));
            text.Append(Say($"\n\nGiro {roundId}, step «{step.Label}».", $"\n\nRound {roundId}, step «{step.Label}»."));
            return text.ToString();
        }

        /// <summary>«Rifai o tieni?» (D17): che cosa è stato rifatto prima del passo, la nota del ritorno, che cosa fanno i due pulsanti.</summary>
        public static string RecheckQuestion(string lang, SchedulerAction action, string roundId)
        {
            var it = IsItalian(lang);
            string Say(string i, string e) => it ? i : e;
            var step = action.Step;
            var changed = string.Join("», «", action.ChangedBy.Select(s => s.Label));
            var text = new StringBuilder(Say(
                $"«{changed}» è stato rifatto: si era tornati indietro con questa nota: {action.Return.Note}",
                $"«{changed}» has been redone: the round went back with this note: {action.Return.Note}"));
            text.Append(Say($"\n\nIl tuo step «{step.Label}» si basava sulla versione di prima. Decidi tu:",
                            $"\n\nYour step «{step.Label}» was based on the previous version. You decide:"));
            text.Append(Say("\n- Rifai: l'agente rifà il lavoro sul nuovo risultato e riceve la nota.",
                            "\n- Redo: the agent redoes the work on the new result and receives the note."));
            text.Append(Say("\n- Tieni il mio lavoro: quello già approvato resta valido e il giro va avanti.",
                            "\n- Keep my work: what was already approved stays valid and the round goes on."));
            text.Append(Say($"\n\nGiro {roundId}, step «{step.Label}».", $"\n\nRound {roundId}, step «{step.Label}»."));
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
