using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using MdExplorer.Features.Services;

namespace MdExplorer.Features.Agents.Workflow.Scheduler
{
    /// <summary>A che punto è un passo in un giro, ricavato dai suoi eventi.</summary>
    public enum StepStatus
    {
        /// <summary>Nessun evento: non è ancora toccato a lui.</summary>
        NotStarted,
        /// <summary>Aspetta che il responsabile lo avvii.</summary>
        Held,
        /// <summary>L'agente sta lavorando.</summary>
        Working,
        /// <summary>Ha consegnato: l'artefatto aspetta l'approvazione.</summary>
        Delivered,
        /// <summary>L'artefatto è stato rifiutato: fermo finché qualcuno (o il ciclo) non lo fa ripartire.</summary>
        Rejected,
        /// <summary>Il responsabile non l'ha avviato.</summary>
        Declined,
        Failed,
        /// <summary>Il passo di una persona: «tocca a te» è nella sua posta, aspetta un esito.</summary>
        Asked,
        /// <summary>Un giro di un ciclo «for» è approvato, ma ne mancano altri.</summary>
        RoundApproved,
        /// <summary>Finito: approvato (o concluso, se non produce artefatti) in tutti i giri che deve fare.</summary>
        Finished,
        /// <summary>
        /// D17: era fatto, ma un passo da cui dipende è stato rifatto dopo un ritorno. Il suo responsabile decide: «Rifai» o
        /// «Tieni il mio lavoro». Chi viene dopo aspetta.
        /// </summary>
        Recheck,
        /// <summary>D17: era fatto, e un passo da cui dipende si sta rifacendo: la domanda arriverà quando sarà finito.</summary>
        RecheckWaiting,
    }

    public class StepView
    {
        public WorkflowStep Step { get; set; }
        public StepStatus Status { get; set; }
        /// <summary>Il giro in corso (o l'ultimo), da 1.</summary>
        public int Round { get; set; } = 1;
        /// <summary>Il tentativo in corso (o l'ultimo) dentro il giro, da 1.</summary>
        public int Attempt { get; set; } = 1;
        /// <summary>Quanti giri il passo deve fare: 1, o <c>times</c> del suo ciclo «for».</summary>
        public int RoundsNeeded { get; set; } = 1;
        /// <summary>Quanti rifiuti nel giro in corso.</summary>
        public int RejectionsInRound { get; set; }
        /// <summary>L'ultimo evento del passo, se c'è.</summary>
        public RoundEvent Last { get; set; }
        /// <summary>I file consegnati nell'ultimo giro approvato: gli ingressi dei passi che vengono dopo.</summary>
        public IReadOnlyList<string> ApprovedFiles { get; set; } = Array.Empty<string>();
        /// <summary>Il commit approvato di quella consegna (M1): la versione che la persona ha visto. Null se il registro non l'ha.</summary>
        public string ApprovedCommit { get; set; }
    }

    /// <summary>Un ingresso dell'incarico, risolto per il giro: un testo, oppure i file approvati di altri passi.</summary>
    public class AssignmentInput
    {
        /// <summary>L'id dell'ingresso nella skill.</summary>
        public string Id { get; set; }
        /// <summary>Che cos'è, dalla scheda.</summary>
        public string Description { get; set; }
        /// <summary>Il testo con le variabili del giro sostituite; null se l'ingresso riceve file.</summary>
        public string Text { get; set; }
        public List<AssignmentFile> Files { get; } = new();
        /// <summary>Un entry point (<c>required</c>/<c>optional</c>): il valore lo dà il responsabile avviando il passo.</summary>
        public string Ask { get; set; }
        /// <summary>Entry point: che cosa chiedere al responsabile.</summary>
        public string Label { get; set; }
        /// <summary>Entry point che non ha ancora un valore.</summary>
        public bool Pending => Ask != null && Text == null;
        /// <summary>Il responsabile ha già dato i valori (l'avvio vero, non l'anteprima): un facoltativo vuoto resta vuoto.</summary>
        public bool Answered { get; set; }
    }

    /// <summary>Un file che un ingresso riceve: l'uscita approvata di un passo, nella versione approvata.</summary>
    public class AssignmentFile
    {
        public string Path { get; set; }
        /// <summary>Il passo che l'ha consegnato, e la sua uscita.</summary>
        public string Step { get; set; }
        public string StepLabel { get; set; }
        public string Output { get; set; }
        /// <summary>Il commit approvato; null se il registro non l'ha (giri di prima di M1).</summary>
        public string Commit { get; set; }
    }

    public enum SchedulerActionKind
    {
        /// <summary>Svegliare l'agente con il brief: il passo parte da solo.</summary>
        Start,
        /// <summary>Mettere il passo «da avviare» nella posta del responsabile.</summary>
        Hold,
        /// <summary>Il passo dovrebbe partire ma non può: c'è un motivo da dire.</summary>
        Blocked,
        /// <summary>Il passo di una persona: «tocca a te» nella sua posta, con il compito e i pulsanti degli esiti.</summary>
        Ask,
        /// <summary>D17: chiedere al responsabile di un passo già fatto «Rifai o tieni?», perché un passo da cui dipende è stato rifatto.</summary>
        Recheck,
    }

    /// <summary>Una cosa da fare per un passo dei miei agenti. L'esecutore la fa e scrive l'evento corrispondente.</summary>
    public class SchedulerAction
    {
        public SchedulerActionKind Kind { get; set; }
        public WorkflowStep Step { get; set; }
        public int Round { get; set; } = 1;
        public int Attempt { get; set; } = 1;
        /// <summary>Il lavoro della scheda che il passo fa, e che cosa fa (dalla scheda).</summary>
        public string Skill { get; set; }
        public string SkillDescription { get; set; }
        /// <summary><see cref="SchedulerActionKind.Ask"/>: il compito della persona, con le variabili sostituite.</summary>
        public string Task { get; set; }
        /// <summary>Il brief con le variabili sostituite: ciò che il workflow aggiunge al lavoro. Null se non c'è.</summary>
        public string Brief { get; set; }
        /// <summary>Gli ingressi del lavoro, nell'ordine della scheda, risolti per il giro.</summary>
        public IReadOnlyList<AssignmentInput> Inputs { get; set; } = Array.Empty<AssignmentInput>();
        /// <summary>Le uscite che il lavoro consegna, dalla scheda.</summary>
        public IReadOnlyList<WorkflowOutput> Outputs { get; set; } = Array.Empty<WorkflowOutput>();
        /// <summary>
        /// Passo di un agente (v4): i valori che il lavoro calcola e consegna a MDE con lo strumento <c>SetRoundValue</c>,
        /// con la loro descrizione dalla scheda. Il passo non finisce senza.
        /// </summary>
        public IReadOnlyList<Yaml.Models.AgentCardValue> Values { get; set; } = Array.Empty<Yaml.Models.AgentCardValue>();
        /// <summary>
        /// Il prompt dell'agente (scheda «un agente, un lavoro», 01/12/2026): l'incarico è questo prompt con i parametri
        /// riempiti dagli <see cref="Inputs"/>. Null per una scheda di prima: l'incarico lo compone MDE.
        /// </summary>
        public string Prompt { get; set; }
        /// <summary>Gli entry point obbligatori che non hanno ancora un valore: il passo non parte senza.</summary>
        public IReadOnlyList<AssignmentInput> MissingEntries => Inputs.Where(i => i.Pending && i.Ask == WorkflowInput.AskRequired).ToList();
        /// <summary>Per un rifacimento: il motivo del rifiuto, che l'agente riceve.</summary>
        public string ReworkNote { get; set; }
        /// <summary><see cref="SchedulerActionKind.Recheck"/>: il ritorno (D17) e i passi rifatti da cui il passo dipende.</summary>
        public RoundReturn Return { get; set; }
        public IReadOnlyList<WorkflowStep> ChangedBy { get; set; } = Array.Empty<WorkflowStep>();
        /// <summary>Step programma (sprint «Lo step programma»): gli argomenti, con le variabili sostituite.</summary>
        public IReadOnlyList<string> Args { get; set; } = Array.Empty<string>();
        /// <summary><see cref="SchedulerActionKind.Blocked"/>: le variabili del giro che mancano (per dire come darle).</summary>
        public IReadOnlyList<string> Missing { get; set; } = Array.Empty<string>();
        /// <summary><see cref="SchedulerActionKind.Blocked"/>: perché.</summary>
        public string Reason { get; set; }

        public override string ToString() => $"{Kind} {Step?.Id} r{Round}a{Attempt}" + (Reason == null ? "" : $": {Reason}");
    }

    /// <summary>
    /// Lo schedulatore: dato il workflow, un giro e quali agenti sono di chi lo esegue, dice che cosa fare adesso. È una
    /// funzione pura e ripetibile: niente file, niente git, niente orologio; chiamata due volte sullo stesso stato dà le
    /// stesse azioni, e un'azione già fatta (il suo evento è nel registro) non torna. Così lo stesso codice può girare in
    /// ogni MDE, ciascuno per i propri agenti (W12), o un giorno su un server per tutti.
    /// </summary>
    public static class WorkflowScheduler
    {
        private static readonly Regex Placeholder = new(@"\{([^{}\s]+)\}", RegexOptions.Compiled);

        /// <summary>Lo stato di un passo nel giro (con i ritorni a un passo precedente, D17).</summary>
        public static StepView View(WorkflowDescriptor wf, RoundState round, WorkflowStep step) => Views(wf, round)[step.Id];

        /// <summary>Lo stato di un passo dai suoi soli eventi, senza guardare i passi da cui dipende.</summary>
        private static StepView BaseView(WorkflowDescriptor wf, RoundState round, WorkflowStep step)
        {
            // «Rifai o tieni?» e «Tieni» (D17) non cambiano lo stato del lavoro: lo dice Views.
            var events = round.EventsOf(step.Id).Where(e => e.Type is not (RoundEventType.Replied or RoundEventType.Assigned
                                                                              or RoundEventType.Rechecked or RoundEventType.Kept)).ToList();
            var forLoop = wf.LoopOf(step.Id, WorkflowLoopKind.Times);
            var view = new StepView { Step = step, RoundsNeeded = forLoop?.Times ?? 1, Last = events.LastOrDefault() };
            if (events.Count == 0) return view;

            view.Round = events.Max(e => e.Round);
            var current = events.Where(e => e.Round == view.Round).ToList();
            view.Attempt = current.Max(e => e.Attempt);
            view.RejectionsInRound = current.Count(e => e.Type == RoundEventType.Rejected);
            var last = current.Where(e => e.Attempt == view.Attempt).Last();

            // Un giro conta quando è approvato (con artefatto) o concluso (senza). Il passo di una persona si chiude con il
            // suo esito: i suoi documenti non passano da un'approvazione (se serve, è un altro passo, decisione A di F0).
            var producing = step.Produces.Count > 0 && step.RequiresApproval;
            var closing = producing ? RoundEventType.Approved : RoundEventType.Done;
            var closedRounds = events.Where(e => e.Type == closing).Select(e => e.Round).Distinct().Count();

            var lastApprovedDelivery = !step.RequiresApproval
                ? events.LastOrDefault(e => e.Type == RoundEventType.Done)
                : events.Where(e => e.Type == RoundEventType.Delivered
                                    && events.Any(a => a.Type == RoundEventType.Approved && a.Round == e.Round && a.Attempt == e.Attempt))
                        .LastOrDefault();
            view.ApprovedFiles = lastApprovedDelivery?.Files?.ToList() ?? (IReadOnlyList<string>)Array.Empty<string>();
            view.ApprovedCommit = lastApprovedDelivery == null ? null
                : events.LastOrDefault(a => a.Type == RoundEventType.Approved && a.Round == lastApprovedDelivery.Round
                                            && a.Attempt == lastApprovedDelivery.Attempt)?.Commit ?? lastApprovedDelivery.Commit;

            view.Status = last.Type switch
            {
                RoundEventType.Held => StepStatus.Held,
                RoundEventType.Asked => StepStatus.Asked,
                RoundEventType.Started => StepStatus.Working,
                // Senza artefatto non c'è niente da approvare: una consegna vuota vale come conclusa.
                RoundEventType.Delivered => producing ? StepStatus.Delivered : StepStatus.Working,
                RoundEventType.Rejected => StepStatus.Rejected,
                RoundEventType.Declined => StepStatus.Declined,
                RoundEventType.Failed => StepStatus.Failed,
                RoundEventType.Approved or RoundEventType.Done =>
                    closedRounds >= view.RoundsNeeded ? StepStatus.Finished : StepStatus.RoundApproved,
                _ => StepStatus.Working,
            };
            return view;
        }

        /// <summary>Lo stato di tutti i passi del giro.</summary>
        public static IReadOnlyDictionary<string, StepView> Views(WorkflowDescriptor wf, RoundState round)
        {
            var views = wf.Steps.Where(s => s.Id != null).ToDictionary(s => s.Id, s => BaseView(wf, round, s));
            if (round.Returns.Count == 0) return views;
            var memo = new Dictionary<string, (Effect Effect, List<WorkflowStep> Changed)>(StringComparer.Ordinal);
            foreach (var step in wf.Steps.Where(s => s.Id != null))
            {
                var back = round.LastReturnFor(step.Id);
                if (back == null || !back.Affected.ContainsKey(step.Id)) continue;
                // Rifatto o tenuto dopo il ritorno: il suo stato è quello dei suoi eventi.
                if (round.EventsOf(step.Id).Any(e => e.Attempt > back.Affected[step.Id] || e.Type == RoundEventType.Kept && e.Note == back.Id)) continue;
                var (effect, _) = Recheck(wf, round, views, back, step, memo, new HashSet<string>(StringComparer.Ordinal));
                if (effect == Effect.Changed) views[step.Id].Status = StepStatus.Recheck;
                else if (effect == Effect.Pending) views[step.Id].Status = StepStatus.RecheckWaiting;
            }
            return views;
        }

        private enum Effect { Unchanged, Changed, Pending }

        /// <summary>I passi da cui uno dipende: quelli che lo fanno partire e quelli da cui riceve file.</summary>
        public static IReadOnlyList<string> DependenciesOf(WorkflowStep step)
            => (step.Trigger?.Sources ?? new List<string>()).Where(x => x != null)
               .Concat(step.Inputs.Values.SelectMany(i => i.From).Select(f => f.Substring(0, f.IndexOf('.'))))
               .Distinct(StringComparer.Ordinal).ToList();

        /// <summary>I passi che vengono dopo <paramref name="stepId"/>, anche alla lontana (lui escluso).</summary>
        public static IReadOnlyCollection<string> DownstreamOf(WorkflowDescriptor wf, string stepId)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var queue = new Queue<string>(new[] { stepId });
            while (queue.Count > 0)
            {
                var current = queue.Dequeue();
                foreach (var next in wf.Steps.Where(s => s.Id != null && s.Id != stepId && DependenciesOf(s).Contains(current)))
                    if (seen.Add(next.Id)) queue.Enqueue(next.Id);
            }
            return seen;
        }

        /// <summary>
        /// Un passo già fatto quando si è tornati indietro (<paramref name="back"/>): il suo lavoro vale ancora? Cambiato se un passo
        /// da cui dipende è stato rifatto; in attesa se uno si sta ancora rifacendo o aspetta una decisione; altrimenti vale.
        /// </summary>
        private static (Effect Effect, List<WorkflowStep> Changed) Recheck(WorkflowDescriptor wf, RoundState round, IReadOnlyDictionary<string, StepView> views,
            RoundReturn back, WorkflowStep step, Dictionary<string, (Effect, List<WorkflowStep>)> memo, HashSet<string> visiting)
        {
            var key = back.Id + "|" + step.Id;
            if (memo.TryGetValue(key, out var known)) return known;
            var events = round.EventsOf(step.Id).ToList();
            var done = back.Affected[step.Id];
            (Effect, List<WorkflowStep>) result;
            if (events.Any(e => e.Type == RoundEventType.Kept && e.Note == back.Id)) result = (Effect.Unchanged, new List<WorkflowStep>());
            else if (events.Any(e => e.Attempt > done)) result = (Passed(views[step.Id]) ? Effect.Changed : Effect.Pending, new List<WorkflowStep>());
            else if (!visiting.Add(step.Id)) result = (Effect.Unchanged, new List<WorkflowStep>());
            else
            {
                var changed = new List<WorkflowStep>();
                var pending = false;
                foreach (var id in DependenciesOf(step))
                {
                    var dep = wf.Step(id);
                    if (dep == null) continue;
                    Effect effect;
                    if (back.Reopened.ContainsKey(id)) effect = Passed(views[id]) ? Effect.Changed : Effect.Pending;
                    else if (back.Affected.ContainsKey(id))
                    {
                        var (e, _) = Recheck(wf, round, views, back, dep, memo, visiting);
                        // Rifatto e finito: per chi dipende da lui è cambiato. Da decidere: aspetta. Tenuto: non cambia.
                        effect = e == Effect.Pending ? Effect.Pending
                               : round.EventsOf(id).Any(x => x.Attempt > back.Affected[id]) ? (Passed(views[id]) ? Effect.Changed : Effect.Pending)
                               : e == Effect.Changed ? Effect.Pending
                               : Effect.Unchanged;
                    }
                    else effect = Effect.Unchanged;
                    if (effect == Effect.Pending) pending = true;
                    if (effect == Effect.Changed) changed.Add(dep);
                }
                result = pending ? (Effect.Pending, changed) : changed.Count > 0 ? (Effect.Changed, changed) : (Effect.Unchanged, changed);
                // Rifatto o tenuto, il passo stesso non è più «da decidere»: il primo ramo sopra lo dice.
            }
            memo[key] = result;
            return result;
        }

        /// <summary>I passi rifatti da cui dipende un passo «da decidere» (D17), per la domanda al suo responsabile.</summary>
        public static IReadOnlyList<WorkflowStep> ChangedFor(WorkflowDescriptor wf, RoundState round, WorkflowStep step)
        {
            var back = round.LastReturnFor(step.Id);
            if (back == null || !back.Affected.ContainsKey(step.Id)) return Array.Empty<WorkflowStep>();
            var views = Views(wf, round);
            return Recheck(wf, round, views, back, step, new Dictionary<string, (Effect, List<WorkflowStep>)>(StringComparer.Ordinal),
                new HashSet<string>(StringComparer.Ordinal)).Changed;
        }

        /// <summary>
        /// Quello che riceve l'agente di un passo che ricomincia dopo un ritorno (D17): la nota, a chi si è tornati; e, per chi
        /// viene dopo, che quel passo è stato rifatto. Null se il passo non ricomincia per un ritorno.
        /// </summary>
        public static string ReturnNote(WorkflowDescriptor wf, RoundState round, WorkflowStep step)
        {
            var back = round.LastReturnFor(step.Id);
            if (back == null) return null;
            if (back.To == step.Id) return back.Note;
            var to = wf.Step(back.To)?.Label ?? back.To;
            return UiText.Say($"Si è tornati a «{to}» con questa nota: {back.Note}. «{to}» è stato rifatto: rifai il tuo lavoro sul suo nuovo risultato.",
                              $"The round went back to «{to}» with this note: {back.Note}. «{to}» has been redone: redo your work on its new result.");
        }

        /// <summary>
        /// Che cosa fare adesso per i passi degli agenti di cui risponde chi esegue (<paramref name="isMine"/>). Gli altri
        /// passi li decide il computer del loro responsabile: qui servono solo a sapere se i miei possono partire.
        /// </summary>
        public static IReadOnlyList<SchedulerAction> Decide(WorkflowDescriptor wf, RoundState round, Func<string, bool> isMine)
        {
            isMine ??= _ => false;
            return Decide(wf, round, (WorkflowStep step) => isMine(step.Agent));
        }

        /// <summary>
        /// Come sopra, passo per passo (W22): con un team, lo stesso agente può avere nello stesso giro passi di persone
        /// diverse, e «è mio» si chiede al passo (<see cref="StepOwners"/>), non all'agente.
        /// </summary>
        public static IReadOnlyList<SchedulerAction> Decide(WorkflowDescriptor wf, RoundState round, Func<WorkflowStep, bool> isMine)
        {
            if (wf == null) throw new ArgumentNullException(nameof(wf));
            if (round == null) throw new ArgumentNullException(nameof(round));
            isMine ??= _ => false;
            // Un giro annullato non fa partire più niente, su nessun computer (30/11/2026).
            if (round.Cancelled != null) return Array.Empty<SchedulerAction>();

            var views = Views(wf, round);
            var variables = round.Variables;
            var actions = new List<SchedulerAction>();

            foreach (var step in wf.Steps.Where(s => s.Id != null && s.Trigger != null && isMine(s)))
            {
                var view = views[step.Id];
                // «Rifai o tieni» (D17) vale per ogni passo già fatto: di un agente, di una persona, di un programma.
                if (view.Status == StepStatus.Recheck)
                {
                    var back = round.LastReturnFor(step.Id);
                    // La domanda si fa una volta per ritorno: il suo evento la ricorda su ogni computer.
                    if (!round.EventsOf(step.Id).Any(e => e.Type == RoundEventType.Rechecked && e.Note == back.Id))
                        actions.Add(new SchedulerAction
                        {
                            Kind = SchedulerActionKind.Recheck, Step = step, Round = view.Round, Attempt = back.Affected[step.Id],
                            Return = back, ChangedBy = ChangedFor(wf, round, step),
                        });
                    continue;
                }
                // Il passo di una persona non si avvia: le tocca, e lo chiude lei con un esito (workflow v3, F4).
                if (step.IsPerson)
                {
                    if (view.Status == StepStatus.NotStarted && TriggerSatisfied(wf, round, views, step))
                        actions.Add(BeginPerson(wf, step, views, variables, round.FloorOf(step.Id)));
                    continue;
                }
                // Lo step programma (sprint «Lo step programma», F2): come lo step di una persona, tocca a chi ne risponde, che
                // lo avvia dalla posta; il programma gira sul suo computer e il suo codice di uscita chiude lo step.
                if (step.IsProgram)
                {
                    if (view.Status == StepStatus.NotStarted && TriggerSatisfied(wf, round, views, step))
                        actions.Add(BeginProgram(step, variables, round.FloorOf(step.Id)));
                    continue;
                }
                // Un lancio a mano lo fa la persona: lo schedulatore non apre i giri, li prosegue. In un giro nato dall'avvio
                // del workflow (01/12/2026) i passi di lancio partono con lui, come gli altri.
                // Dopo un ritorno a lui (D17) riparte anche in un giro aperto da un lancio a mano.
                if (step.Trigger.Kind == WorkflowTriggerKind.Launch && !round.StartedFromWorkflow
                    && round.LastReturnFor(step.Id)?.To != step.Id) continue;

                switch (view.Status)
                {
                    case StepStatus.NotStarted when TriggerSatisfied(wf, round, views, step):
                        // Dopo un ritorno (D17) il passo ricomincia dal primo tentativo che conta, con la nota.
                        actions.Add(Begin(wf, step, views, variables, round: 1, attempt: round.FloorOf(step.Id), reworkNote: ReturnNote(wf, round, step)));
                        break;

                    case StepStatus.RoundApproved:
                        // «For»: il giro successivo, avviato come il passo dice (da solo o dal responsabile).
                        actions.Add(Begin(wf, step, views, variables, view.Round + 1, attempt: round.FloorOf(step.Id), reworkNote: null));
                        break;

                    case StepStatus.Rejected:
                        var until = wf.LoopOf(step.Id, WorkflowLoopKind.UntilApproved);
                        // Riparte da solo solo se l'autore l'ha scritto; altrimenti aspetta «Fai ripartire» della persona.
                        if (until?.Restart != WorkflowStart.Auto) break;
                        if (until.Max != null && view.RejectionsInRound > until.Max.Value)
                        {
                            actions.Add(new SchedulerAction
                            {
                                Kind = SchedulerActionKind.Blocked, Step = step, Round = view.Round, Attempt = view.Attempt,
                                Reason = UiText.Say(
                            $"«{step.Label}» è già stato rifatto {until.Max} {(until.Max == 1 ? "volta" : "volte")} in questo giro: è il massimo del ciclo «{until.Id}». Resta fermo.",
                            $"«{step.Label}» has already been redone {until.Max} {(until.Max == 1 ? "time" : "times")} in this round: that is the most the loop «{until.Id}» allows. It stays stopped."),
                            });
                            break;
                        }
                        // Un rifacimento automatico parte e basta: chi lo avvia l'ha già deciso scrivendo restart: auto.
                        var rework = Begin(wf, step, views, variables, view.Round, view.Attempt + 1, view.Last?.Note, round.EntriesOf(step.Id));
                        if (rework.Kind == SchedulerActionKind.Hold) rework.Kind = SchedulerActionKind.Start;
                        actions.Add(rework);
                        break;
                }
            }
            return actions;
        }

        /// <summary>
        /// Un giro è <b>fermo</b> quando non può più andare avanti da solo né per un gesto che qualcuno ha davanti: nessun passo
        /// in lavorazione, da avviare o da approvare, e nessun passo in attesa che possa ancora partire. Succede quando un passo
        /// è stato rifiutato, non avviato o è fallito, e chi viene dopo lo aspetta; si sblocca solo se qualcuno lo fa ripartire.
        /// Un giro fermo si può archiviare (prima restava in posta per sempre, 15/10/2026).
        /// </summary>
        public static bool IsStopped(WorkflowDescriptor wf, RoundState round, IReadOnlyDictionary<string, StepView> views)
            => wf.Steps.All(step => Passed(views[step.Id]) || !CanStillFinish(wf, round, views, step));

        /// <summary>
        /// Chi lo aspetta può partire: il passo è finito, oppure è facoltativo e una persona l'ha scartato (non avviato, o tolto
        /// dalla coda). Un facoltativo fallito non passa: un errore va guardato, non saltato.
        /// </summary>
        public static bool Passed(StepView view)
            => view.Status == StepStatus.Finished || view.Status == StepStatus.Declined && view.Step?.Optional == true;

        /// <summary>
        /// Il passo può ancora finire senza che nessuno lo faccia ripartire? Sì se è finito o è in corso (da avviare, al lavoro,
        /// da approvare); no se è rifiutato, non avviato o fallito; se non è ancora partito, dipende da cosa lo fa partire:
        /// i passi che aspetta possono ancora finire, oppure il suo pulsante non è ancora stato premuto in questo giro (un altro
        /// pulsante apre un giro nuovo). Un passo che parte solo da un lancio a mano non riparte dentro questo giro.
        /// </summary>
        public static bool CanStillFinish(WorkflowDescriptor wf, RoundState round, IReadOnlyDictionary<string, StepView> views, WorkflowStep step)
            => CanStillFinish(wf, round, views, step, new HashSet<string>(StringComparer.Ordinal));

        private static bool CanStillFinish(WorkflowDescriptor wf, RoundState round, IReadOnlyDictionary<string, StepView> views,
            WorkflowStep step, HashSet<string> visiting)
        {
            switch (views[step.Id].Status)
            {
                case StepStatus.Finished:
                case StepStatus.Declined when step.Optional:
                case StepStatus.Held:
                case StepStatus.Asked:
                case StepStatus.Working:
                case StepStatus.RoundApproved:
                case StepStatus.Delivered:
                case StepStatus.Recheck:
                case StepStatus.RecheckWaiting:
                    return true;
                case StepStatus.NotStarted:
                    break;
                default:   // Rejected, Declined, Failed: fermo finché qualcuno non lo fa ripartire
                    return false;
            }
            // Usa un valore che si dà solo al lancio e il giro non l'ha: non partirà mai (30/11/2026: prima il giro restava
            // «in corso» per sempre, e non si poteva archiviare).
            if (LacksLaunchValues(wf, round, step)) return false;
            if (!visiting.Add(step.Id)) return false;   // un anello di attese non si sblocca da solo
            try
            {
                var t = step.Trigger;
                switch (t?.Kind)
                {
                    case WorkflowTriggerKind.Reply:
                        // Il SUO pulsante è stato premuto: il passo aspetta solo il computer del responsabile, che lo
                        // prende quando si accende (17/10/2026: prima il giro risultava fermo, e archiviabile).
                        if (TriggerSatisfied(wf, round, views, step)) return true;
                        if (round.EventsOf(t.FromStep).Any(e => e.Type == RoundEventType.Replied)) return false;
                        var source = wf.Steps.FirstOrDefault(s => s.Id == t.FromStep);
                        return source != null && CanStillFinish(wf, round, views, source, visiting);
                    case WorkflowTriggerKind.After:
                        var before = t.After.Select(id => wf.Steps.FirstOrDefault(s => s.Id == id)).ToList();
                        bool Can(WorkflowStep b) => b != null && CanStillFinish(wf, round, views, b, visiting);
                        return t.Wait == WorkflowWait.Any ? before.Any(Can) : before.All(Can);
                    case WorkflowTriggerKind.Launch:
                        return round.StartedFromWorkflow;   // parte con l'avvio del workflow: può ancora finire
                    default:
                        return false;
                }
            }
            finally { visiting.Remove(step.Id); }
        }

        /// <summary>
        /// Il passo usa una variabile che si chiede solo al lancio (<see cref="WorkflowVariableSources.AskedAtLaunch"/>) e che
        /// nel giro non c'è: il giro è già aperto, quel valore non arriverà più.
        /// </summary>
        public static bool LacksLaunchValues(WorkflowDescriptor wf, RoundState round, WorkflowStep step)
        {
            var atLaunch = WorkflowVariableSources.AskedAtLaunch(wf).Select(v => v.Name).ToHashSet(StringComparer.Ordinal);
            if (atLaunch.Count == 0) return false;
            var variables = round.Variables;
            return WorkflowVariableSources.Used(step).Any(n => atLaunch.Contains(n) && !variables.ContainsKey(n));
        }

        /// <summary>Quello che fa partire il passo è successo?</summary>
        public static bool TriggerSatisfied(WorkflowDescriptor wf, RoundState round, IReadOnlyDictionary<string, StepView> views, WorkflowStep step)
        {
            // Il passo a cui si è tornati (D17) riparte per il ritorno: anche il primo passo, che altrimenti parte solo all'avvio.
            if (round.LastReturnFor(step.Id) is { } back && back.To == step.Id && back.Reopened.ContainsKey(step.Id)) return true;
            var t = step.Trigger;
            switch (t.Kind)
            {
                case WorkflowTriggerKind.Reply:
                    return round.EventsOf(t.FromStep).Any(e => e.Type == RoundEventType.Replied
                                                               && string.Equals(e.Reply, t.ReplyId, StringComparison.OrdinalIgnoreCase));
                case WorkflowTriggerKind.After:
                    var finished = t.After.Select(a => views.TryGetValue(a, out var v) && Passed(v)).ToList();
                    return t.Wait == WorkflowWait.Any ? finished.Any(f => f) : finished.All(f => f);
                case WorkflowTriggerKind.Launch:
                    // Parte quando si avvia il workflow: il giro nato così l'ha già fatto succedere (01/12/2026).
                    return round.StartedFromWorkflow;
                default:
                    return false;
            }
        }

        /// <summary>
        /// Un passo «da avviare» che passa a un altro computer (una delega, W17): lo stesso incarico che lo schedulatore aveva
        /// preparato, ricostruito dal registro (brief con le variabili del giro, file dei passi da cui parte, motivo di un rifiuto).
        /// </summary>
        public static SchedulerAction Resume(WorkflowDescriptor wf, RoundState round, WorkflowStep step, IReadOnlyDictionary<string, string> entries = null,
            bool open = false)
        {
            var views = Views(wf, round);
            var v = views[step.Id];
            // Uno step aperto (17/12/2026, «il primo disponibile») è «da avviare» solo nella posta: nel registro non è scritto
            // finché qualcuno non lo prende. Si compone come lo comporrebbe lo schedulatore.
            if (open && v.Status == StepStatus.NotStarted && TriggerSatisfied(wf, round, views, step))
            {
                var composed = Begin(wf, step, views, round.Variables, round: 1, attempt: round.FloorOf(step.Id), reworkNote: ReturnNote(wf, round, step), entries ?? round.EntriesOf(step.Id));
                if (composed.Kind == SchedulerActionKind.Start) composed.Kind = SchedulerActionKind.Hold;
                return composed;
            }
            if (v.Status != StepStatus.Held)
                throw new InvalidOperationException(UiText.Say($"«{step.Label}» non è «da avviare» ({v.Status}): non c'è niente da riprendere.", $"«{step.Label}» is not «to start» ({v.Status}): there is nothing to resume."));
            var action = Begin(wf, step, views, round.Variables, v.Round, v.Attempt, v.Last?.Note, entries ?? round.EntriesOf(step.Id));
            if (action.Kind == SchedulerActionKind.Start) action.Kind = SchedulerActionKind.Hold;   // era «da avviare»: lo resta
            return action;
        }

        /// <summary>
        /// «Riesegui l'agente» (04/12/2026): un passo di un agente, già consegnato, rifatto nella sua copia con il prompt
        /// della scheda <b>della copia</b>, dove la persona l'ha ritoccato. Del lancio di prima si tengono i valori del giro: le
        /// variabili, gli entry point dati all'avvio del passo, i file approvati dei passi da cui parte. Un parametro che il
        /// prompt della copia ha in più lo dà chi rilancia (<paramref name="newValues"/>); finché manca resta tra
        /// <see cref="SchedulerAction.MissingEntries"/>, e l'incarico lo mostra «da indicare».
        /// </summary>
        /// <exception cref="InvalidOperationException">L'incarico non si compone più (un ingresso non c'è): il motivo.</exception>
        public static SchedulerAction Redo(WorkflowDescriptor wf, RoundState round, WorkflowStep step, string copyPrompt,
            IReadOnlyDictionary<string, string> newValues = null)
        {
            if (string.IsNullOrWhiteSpace(copyPrompt))
                throw new ArgumentException("the card of the copy has no prompt: there is nothing to redo with.", nameof(copyPrompt));
            if (!step.IsAgent) throw new InvalidOperationException($"step '{step.Id}' is not an agent's step ({step.Kind}).");
            var views = Views(wf, round);
            var v = views[step.Id];
            var action = Begin(wf, step, views, round.Variables, v.Round, v.Attempt, null, round.EntriesOf(step.Id));
            if (action.Kind == SchedulerActionKind.Blocked) throw new InvalidOperationException(action.Reason);
            action.Kind = SchedulerActionKind.Start;   // chi preme «Riesegui l'agente» l'ha già avviato
            action.Prompt = copyPrompt;

            var inputs = action.Inputs.ToList();
            var known = new HashSet<string>(inputs.Select(i => i.Id), StringComparer.OrdinalIgnoreCase);
            foreach (var p in MdExplorer.Features.Execution.ParameterExtractor.Extract(copyPrompt, "markdown"))
            {
                var id = Yaml.YamlAgentCardParser.InputId(p.Name);
                if (!known.Add(id)) continue;
                var added = new AssignmentInput { Id = id, Description = p.Description, Ask = WorkflowInput.AskRequired, Label = p.Description ?? id };
                if (newValues != null && newValues.TryGetValue(id, out var given) && !string.IsNullOrWhiteSpace(given)) added.Text = given.Trim();
                inputs.Add(added);
            }
            action.Inputs = inputs;
            return action;
        }

        /// <summary>
        /// Il «tocca a te» di un passo di una persona, ricomposto dal registro: per rimetterlo in posta su un computer che
        /// non l'ha (un cambio di responsabile) e per sapere, quando chiude, quali versioni ha ricevuto.
        /// </summary>
        public static SchedulerAction Ask(WorkflowDescriptor wf, RoundState round, WorkflowStep step)
        {
            if (step.IsProgram) return BeginProgram(step, round.Variables, Views(wf, round)[step.Id].Attempt);
            if (!step.IsPerson) throw new InvalidOperationException($"step '{step.Id}' is an agent's step, not a person's.");
            return BeginPerson(wf, step, Views(wf, round), round.Variables);
        }

        /// <summary>
        /// Lo step programma da avviare: gli argomenti con le variabili del giro sostituite, uno per voce (nessuna shell li
        /// rilegge). Una variabile che manca ferma lo step e lo dice, come per gli altri step.
        /// </summary>
        public static SchedulerAction BeginProgram(WorkflowStep step, IReadOnlyDictionary<string, string> variables, int attempt = 1)
        {
            if (!step.IsProgram) throw new InvalidOperationException($"step '{step.Id}' is not a program step ({step.Kind}).");
            var missing = new List<string>();
            var args = step.Args.Select(a => Placeholder.Replace(a ?? "", m =>
            {
                if (variables.TryGetValue(m.Groups[1].Value, out var v)) return v;
                missing.Add(m.Groups[1].Value);
                return m.Value;
            })).ToList();
            if (missing.Count > 0) return Blocked(step, 1, attempt, missing, new List<string>());
            return new SchedulerAction { Kind = SchedulerActionKind.Ask, Step = step, Args = args, Outputs = step.Outputs.ToList(), Attempt = attempt };
        }

        /// <summary>
        /// Un passo rifiutato che la persona fa ripartire: lo stesso incarico, al tentativo dopo, con il motivo del rifiuto.
        /// Se non si può comporre (un ingresso non c'è più) si dice perché invece di partire sul niente.
        /// </summary>
        /// <summary>
        /// D17: il passo a cui si è tornati, se è di chi torna indietro, parte subito: l'ha appena chiesto. Dal primo tentativo che
        /// conta, con la nota del ritorno.
        /// </summary>
        public static SchedulerAction Reopen(WorkflowDescriptor wf, RoundState round, WorkflowStep step)
        {
            var views = Views(wf, round);
            var action = Begin(wf, step, views, round.Variables, 1, round.FloorOf(step.Id), ReturnNote(wf, round, step), round.EntriesOf(step.Id));
            if (action.Kind == SchedulerActionKind.Blocked) throw new InvalidOperationException(action.Reason);
            action.Kind = SchedulerActionKind.Start;
            return action;
        }

        /// <summary>D17, «Rifai»: il passo già fatto riparte dopo il tentativo fatto, con che cosa è cambiato prima di lui.</summary>
        public static SchedulerAction RedoAfterReturn(WorkflowDescriptor wf, RoundState round, WorkflowStep step)
        {
            var views = Views(wf, round);
            var v = views[step.Id];
            if (v.Status != StepStatus.Recheck)
                throw new InvalidOperationException(UiText.Say($"«{step.Label}» non è da decidere ({v.Status}).", $"«{step.Label}» is not waiting for a decision ({v.Status})."));
            var back = round.LastReturnFor(step.Id);
            if (step.IsProgram)
            {
                // «Rifai» sullo step programma: torna da avviare al suo responsabile, dal tentativo dopo.
                var again = BeginProgram(step, round.Variables, round.MaxAttemptOf(step.Id) + 1);
                if (again.Kind == SchedulerActionKind.Blocked) throw new InvalidOperationException(again.Reason);
                return again;
            }
            if (step.IsPerson)
            {
                // «Rifai» sul passo di una persona: le torna il «tocca a te», dal tentativo dopo.
                var ask = BeginPerson(wf, step, views, round.Variables, round.MaxAttemptOf(step.Id) + 1);
                if (ask.Kind == SchedulerActionKind.Blocked) throw new InvalidOperationException(ask.Reason);
                return ask;
            }
            var changed = string.Join("», «", ChangedFor(wf, round, step).Select(s => s.Label));
            var note = UiText.Say($"Si è tornati a «{wf.Step(back.To)?.Label ?? back.To}» con questa nota: {back.Note}. Sono stati rifatti «{changed}», da cui dipende il tuo lavoro: aggiornalo sul loro nuovo risultato.",
                                  $"The round went back to «{wf.Step(back.To)?.Label ?? back.To}» with this note: {back.Note}. «{changed}» were redone, and your work depends on them: update it on their new result.");
            var action = Begin(wf, step, views, round.Variables, v.Round, round.MaxAttemptOf(step.Id) + 1, note, round.EntriesOf(step.Id));
            if (action.Kind == SchedulerActionKind.Blocked) throw new InvalidOperationException(action.Reason);
            action.Kind = SchedulerActionKind.Start;   // chi preme «Rifai» l'ha già deciso
            return action;
        }

        /// <summary>
        /// «Fai ripartire» è possibile: il passo non è riuscito, o il suo responsabile non l'ha avviato. Un facoltativo non avviato
        /// no: è stato saltato, e chi lo aspettava è già partito.
        /// </summary>
        public static bool CanRestart(StepView view)
            => view.Status == StepStatus.Failed || view.Status == StepStatus.Declined && !Passed(view);

        /// <summary>
        /// «Fai ripartire» un passo non riuscito (l'agente non ha lavorato o si è fermato con un errore, 08/12/2026): un tentativo
        /// nuovo, con gli stessi ingressi, che torna «da avviare» al suo responsabile (o parte da solo, se lui l'ha scelto).
        /// Prima si poteva solo annullare il giro. Vale anche per uno non avviato dal suo responsabile (22/12/2026).
        /// </summary>
        public static SchedulerAction Retry(WorkflowDescriptor wf, RoundState round, WorkflowStep step)
        {
            var views = Views(wf, round);
            var v = views[step.Id];
            if (!CanRestart(v))
                throw new InvalidOperationException(UiText.Say($"«{step.Label}» non è uno step non riuscito o non avviato ({v.Status}): non c'è niente da far ripartire.", $"«{step.Label}» is not a failed or declined step ({v.Status}): there is nothing to restart."));
            var action = step.IsProgram
                ? BeginProgram(step, round.Variables, v.Attempt + 1)
                : Begin(wf, step, views, round.Variables, v.Round, v.Attempt + 1, null);
            if (action.Kind == SchedulerActionKind.Blocked) throw new InvalidOperationException(action.Reason);
            return action;
        }

        public static SchedulerAction Rework(WorkflowDescriptor wf, RoundState round, WorkflowStep step, string note)
        {
            var views = Views(wf, round);
            var v = views[step.Id];
            var action = Begin(wf, step, views, round.Variables, v.Round, v.Attempt + 1, note, round.EntriesOf(step.Id));
            if (action.Kind == SchedulerActionKind.Blocked) throw new InvalidOperationException(action.Reason);
            action.Kind = SchedulerActionKind.Start;   // chi preme «Fai ripartire» l'ha già avviato
            return action;
        }

        /// <summary>
        /// Avviare un passo: l'incarico composto da MDE (sprint workflow v3, F3) — il lavoro della scheda, i suoi ingressi
        /// risolti (testi con le variabili del giro, file approvati dei passi da cui vengono con il loro commit), le uscite
        /// attese e il brief in aggiunta. Se manca una variabile o un file il passo non parte e si dice perché: un agente che
        /// riceve «{codice}» tra parentesi, o un ingresso vuoto, lavorerebbe sul niente.
        /// </summary>
        /// <summary>
        /// L'incarico di un passo di un agente <b>com'è scritto</b>, fuori da ogni giro («Il passo in vista», F3): gli ingressi
        /// della scheda con il loro legame, senza valori né file, e i testi con i segnaposto ancora da riempire. Serve a
        /// mostrare il passo, non ad avviarlo.
        /// </summary>
        public static SchedulerAction Outline(WorkflowDescriptor wf, WorkflowStep step)
        {
            if (step == null || !step.IsAgent) throw new ArgumentException("an agent's step is required", nameof(step));
            var skill = SkillOf(wf, step);
            var inputs = new List<AssignmentInput>();
            foreach (var declared in skill.Inputs ?? new List<Yaml.Models.AgentCardInput>())
            {
                var input = new AssignmentInput { Id = declared.Id, Description = declared.Description };
                if (step.Inputs.TryGetValue(declared.Id, out var value))
                {
                    input.Ask = value.Ask;
                    input.Label = value.Label;
                    if (value.Ask == null) input.Text = value.Text;
                }
                inputs.Add(input);
            }
            return new SchedulerAction
            {
                Kind = SchedulerActionKind.Hold, Step = step, Round = 1, Attempt = 1, Skill = skill.Id, SkillDescription = skill.Description,
                Brief = step.Brief, Inputs = inputs, Outputs = step.Outputs.ToList(), Values = ValuesOf(skill, step),
            };
        }

        private static SchedulerAction Begin(WorkflowDescriptor wf, WorkflowStep step, IReadOnlyDictionary<string, StepView> views,
            IReadOnlyDictionary<string, string> variables, int round, int attempt, string reworkNote,
            IReadOnlyDictionary<string, string> entries = null)
        {
            var skill = SkillOf(wf, step);
            var missing = new List<string>();
            string Fill(string text) => text == null ? null : Placeholder.Replace(text, m =>
            {
                if (variables.TryGetValue(m.Groups[1].Value, out var v)) return v;
                missing.Add(m.Groups[1].Value);
                return m.Value;
            });

            var brief = Fill(step.Brief);
            var inputs = new List<AssignmentInput>();
            var empty = new List<string>();
            foreach (var declared in skill.Inputs ?? new List<Yaml.Models.AgentCardInput>())
            {
                if (!step.Inputs.TryGetValue(declared.Id, out var value))
                    throw new InvalidOperationException($"step '{step.Id}' has no value for input '{declared.Id}': the workflow was not bound to its cards.");
                var input = new AssignmentInput { Id = declared.Id, Description = declared.Description };
                if (value.Ask != null)
                {
                    // Un entry point: il valore lo dà il responsabile avviando il passo; finché manca, resta in sospeso.
                    input.Ask = value.Ask;
                    input.Label = value.Label;
                    input.Answered = entries != null;
                    if (entries != null && entries.TryGetValue(declared.Id, out var given) && !string.IsNullOrWhiteSpace(given)) input.Text = given.Trim();
                }
                else if (value.Text != null) input.Text = Fill(value.Text);
                else
                {
                    var why = FilesOf(wf, step, views, value, input.Files);
                    if (input.Files.Count == 0) empty.Add(UiText.Say($"l'ingresso «{declared.Id}» non ha file ({why})", $"input «{declared.Id}» has no file ({why})"));
                    else if (why != null) empty.Add(UiText.Say($"l'ingresso «{declared.Id}» è incompleto ({why})", $"input «{declared.Id}» is incomplete ({why})"));
                }
                inputs.Add(input);
            }

            if (missing.Count > 0 || empty.Count > 0)
                return Blocked(step, round, attempt, missing, empty);

            return new SchedulerAction
            {
                // Lo avvia il responsabile del suo agente (che può averne scelto l'avvio automatico, sul suo computer).
                Kind = SchedulerActionKind.Hold,
                Step = step, Round = round, Attempt = attempt, Skill = skill.Id, SkillDescription = skill.Description,
                Brief = brief, Inputs = inputs, Outputs = step.Outputs.ToList(), ReworkNote = reworkNote,
                Values = ValuesOf(skill, step),
                Prompt = wf.Cards.Agents.TryGetValue(step.Agent, out var card) ? card.Prompt : null,
            };
        }

        /// <summary>
        /// Il passo di una persona: il compito con le variabili del giro, gli ingressi risolti come per un agente, i documenti
        /// che scrive, gli esiti. Se manca qualcosa non le tocca e si dice perché: come a un agente.
        /// </summary>
        private static SchedulerAction BeginPerson(WorkflowDescriptor wf, WorkflowStep step, IReadOnlyDictionary<string, StepView> views,
            IReadOnlyDictionary<string, string> variables, int attempt = 1)
        {
            var missing = new List<string>();
            string Fill(string text) => text == null ? null : Placeholder.Replace(text, m =>
            {
                if (variables.TryGetValue(m.Groups[1].Value, out var v)) return v;
                missing.Add(m.Groups[1].Value);
                return m.Value;
            });
            var task = Fill(step.Task);
            var inputs = new List<AssignmentInput>();
            var empty = new List<string>();
            foreach (var (name, value) in step.Inputs)
            {
                var input = new AssignmentInput { Id = name };
                if (value.Text != null) input.Text = Fill(value.Text);
                else
                {
                    var why = FilesOf(wf, step, views, value, input.Files);
                    if (input.Files.Count == 0) empty.Add(UiText.Say($"l'ingresso «{name}» non ha file ({why})", $"input «{name}» has no file ({why})"));
                    else if (why != null) empty.Add(UiText.Say($"l'ingresso «{name}» è incompleto ({why})", $"input «{name}» is incomplete ({why})"));
                }
                inputs.Add(input);
            }
            if (missing.Count > 0 || empty.Count > 0)
                return Blocked(step, 1, attempt, missing, empty);
            return new SchedulerAction
            {
                Kind = SchedulerActionKind.Ask, Step = step, Task = task, Inputs = inputs, Outputs = step.Outputs.ToList(), Attempt = attempt,
            };
        }

        private static SchedulerAction Blocked(WorkflowStep step, int round, int attempt, List<string> missing, List<string> empty)
        {
            var reasons = new List<string>();
            if (missing.Count > 0)
                reasons.Add(UiText.Say($"nel giro manca il valore di {string.Join(", ", missing.Distinct().Select(n => "{" + n + "}"))}",
                                       $"the round is missing the value of {string.Join(", ", missing.Distinct().Select(n => "{" + n + "}"))}"));
            reasons.AddRange(empty);
            return new SchedulerAction
            {
                Kind = SchedulerActionKind.Blocked, Step = step, Round = round, Attempt = attempt,
                Missing = missing.Distinct().ToList(),
                Reason = UiText.Say($"«{step.Label}» non può partire: {string.Join("; ", reasons)}.",
                                    $"«{step.Label}» cannot start: {string.Join("; ", reasons)}."),
            };
        }

        /// <summary>I valori che il lavoro calcola per il giro (quelli collegati a una variabile), nell'ordine della scheda.</summary>
        public static IReadOnlyList<Yaml.Models.AgentCardValue> ValuesOf(Yaml.Models.AgentCardSkill skill, WorkflowStep step)
            => (skill?.Values ?? new List<Yaml.Models.AgentCardValue>()).Where(v => step.Computes.ContainsKey(v.Id)).ToList();

        /// <summary>Il lavoro della scheda che il passo fa. Il workflow deve essere unito alle schede (<see cref="WorkflowBinder"/>).</summary>
        private static Yaml.Models.AgentCardSkill SkillOf(WorkflowDescriptor wf, WorkflowStep step)
        {
            if (wf.Cards == null)
                throw new InvalidOperationException("the workflow is not bound to its agents' cards: read it with WorkflowFile, not WorkflowParser alone.");
            if (!wf.Cards.Agents.TryGetValue(step.Agent, out var card) || card.Skill(step.Skill) == null)
                throw new InvalidOperationException($"step '{step.Id}': the card of '{step.Agent}' has no job '{step.Skill}', but the workflow was bound to it.");
            return card.Skill(step.Skill);
        }

        /// <summary>
        /// I file che un ingresso riceve: per ogni <c>passo.uscita</c>, i file di quell'uscita nella consegna approvata del
        /// passo, con il suo commit. Un'uscita con «*» prende i file consegnati in quel giro che corrispondono; una senza
        /// «*» che il passo non ha toccato resta il suo file. Torna il motivo di ciò che manca, o null.
        /// <para>
        /// Un passo non ancora finito si salta solo se il passo parte «al primo» (<c>wait: any</c>) e lo aspettava: lì è
        /// voluto che gli altri non ci siano. In ogni altro caso manca qualcosa, e si dice che cosa.
        /// </para>
        /// </summary>
        private static string FilesOf(WorkflowDescriptor wf, WorkflowStep step, IReadOnlyDictionary<string, StepView> views,
            WorkflowInput value, List<AssignmentFile> files)
        {
            var problems = new List<string>();
            var skipped = new List<string>();
            var firstOnly = step.Trigger?.Kind == WorkflowTriggerKind.After && step.Trigger.Wait == WorkflowWait.Any;
            foreach (var reference in value.From)
            {
                var dot = reference.IndexOf('.');
                var source = wf.Step(reference.Substring(0, dot));
                var output = source?.Outputs.FirstOrDefault(o => o.Id == reference.Substring(dot + 1));
                if (output == null)
                    throw new InvalidOperationException($"step '{step.Id}': '{reference}' is not an output of the workflow, but the workflow was bound.");
                if (views.TryGetValue(source.Id, out var passed) && passed.Status != StepStatus.Finished && Passed(passed))
                {
                    // Facoltativo e scartato: non porta file, ed è voluto. Gli altri ingressi arrivano lo stesso.
                    skipped.Add(source.Label);
                    continue;
                }
                if (!views.TryGetValue(source.Id, out var view) || view.Status != StepStatus.Finished)
                {
                    if (!(firstOnly && step.Trigger.After.Contains(source.Id)))
                        problems.Add(UiText.Say($"«{source.Label}» non è ancora approvato", $"«{source.Label}» is not approved yet"));
                    continue;
                }
                var found = view.ApprovedFiles.Where(f => Matches(output.Path, f)).ToList();
                if (found.Count == 0 && !output.Path.Contains('*')) found.Add(output.Path);
                if (found.Count == 0)
                {
                    problems.Add(UiText.Say($"«{source.Label}» non ha consegnato nessun file per «{output.Id}» ({output.Path})",
                                            $"«{source.Label}» delivered no file for «{output.Id}» ({output.Path})"));
                    continue;
                }
                files.AddRange(found.Select(f => new AssignmentFile
                {
                    Path = f, Step = source.Id, StepLabel = source.Label, Output = output.Id, Commit = view.ApprovedCommit,
                }));
            }
            if (files.Count == 0 && skipped.Count > 0)
                problems.Add(UiText.Say($"{string.Join(", ", skipped.Select(l => $"«{l}»"))} è stato scartato", $"{string.Join(", ", skipped.Select(l => $"«{l}»"))} was skipped"));
            return problems.Count == 0 ? null : string.Join("; ", problems);
        }

        /// <summary>Il file consegnato corrisponde al percorso dell'uscita? «*» vale per una parte del nome, non per le cartelle.</summary>
        public static bool Matches(string pattern, string path)
            => Regex.IsMatch(path ?? "", "^" + Regex.Escape(pattern).Replace(@"\*", "[^/]*") + "$");
    }
}
