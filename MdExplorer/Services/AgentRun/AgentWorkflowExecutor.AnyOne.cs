using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using MdExplorer.Abstractions.Entities.UserDB;
using MdExplorer.Features.Agents;
using MdExplorer.Features.Agents.Workflow;
using MdExplorer.Features.Agents.Workflow.Scheduler;
using MdExplorer.Features.Services;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging;

namespace MdExplorer.Services.AgentRun
{
    /// <summary>
    /// «Il primo disponibile» (17/12/2026). Lo step di un agente con più responsabili, senza una scelta, è aperto: arriva «da
    /// avviare» nella posta di ognuno di loro (solo nella posta: il file dello step non lo scrive nessuno finché è aperto), e
    /// il primo che preme «Avvia» scrive la sua presa. Vince la prima presa entrata nella storia del registro: git fa da
    /// arbitro, e ogni computer legge la stessa storia. Agli altri la richiesta si ritira, con chi l'ha presa.
    /// </summary>
    public partial class AgentWorkflowExecutor
    {
        private readonly ConcurrentDictionary<string, IReadOnlyList<string>> _claimOrder = new(StringComparer.Ordinal);

        /// <summary>
        /// Mette le prese del giro nell'ordine in cui sono entrate nella storia del registro (quelle non ancora registrate in
        /// fondo, per nome). Si ricalcola solo quando arriva una presa nuova.
        /// </summary>
        private void OrderClaims(string projectPath, RoundState round)
        {
            if (round.Claims.Count == 0) return;
            var root = _store.Root(projectPath);
            // Con un origin conta solo quello che c'è arrivato (revisione del 17/12): una presa rimasta locale per un push
            // fallito non vale, né per chi la fa né per lo schedulatore. Senza origin, il ramo locale.
            var remote = Git(root, "remote", "get-url", "origin").Code == 0;
            var tip = Git(root, "rev-parse", "--verify", "--quiet", remote ? "refs/remotes/origin/" + RoundStore.Branch : "HEAD");
            if (tip.Code != 0)
            {
                round.Claims.Clear();   // il ramo del registro non è ancora su origin: nessuna presa è pubblicata
                return;
            }
            var at = tip.Out.Trim();
            var key = root + "|" + at + "|" + round.Header.Id + "|" + string.Join(",", round.Claims.Select(c => c.File).OrderBy(f => f, StringComparer.Ordinal));
            var order = _claimOrder.GetOrAdd(key, _ =>
            {
                var log = Git(root, "log", "--reverse", "--diff-filter=A", "--format=%x01", "--name-only", at, "--",
                    RoundLedger.Folder + "/" + round.Header.Id);
                if (log.Code != 0)
                    throw new InvalidOperationException(UiText.Say(
                        $"Non riesco a leggere la storia del registro del giro {round.Header.Id}: senza, non si sa chi ha preso per primo uno step ({log.Err.Trim()}).",
                        $"Cannot read the history of the log of round {round.Header.Id}: without it, nobody knows who took a step first ({log.Err.Trim()})."));
                return log.Out.Split('\n').Select(l => l.Trim().TrimStart('\u0001'))
                    .Where(l => l.EndsWith(RoundLedger.ClaimExtension, StringComparison.Ordinal))
                    .Select(l => l[(l.LastIndexOf('/') + 1)..]).Distinct().ToList();
            });
            int Position(RoundClaim c) => ((List<string>)order).IndexOf(c.File);
            var sorted = round.Claims.Where(c => Position(c) >= 0).OrderBy(Position).ToList();
            round.Claims.Clear();
            round.Claims.AddRange(sorted);
        }

        /// <summary>
        /// Gli step aperti offerti anche a me: il «da avviare» nella mia posta, se non c'è già. Gli step aperti che intanto ha
        /// preso un altro: la richiesta esce dalla mia posta. Va chiamato sotto il lock, con i responsabili già calcolati.
        /// </summary>
        private void OfferOpenSteps(string projectPath, string roundId, WorkflowDescriptor wf, RoundState round, IReadOnlyDictionary<string, StepOwner> owners)
        {
            var me = Me(projectPath);
            var views = WorkflowScheduler.Views(wf, round);
            foreach (var step in wf.Steps.Where(s => !s.IsPerson && views[s.Id].Status == StepStatus.NotStarted))
            {
                var owner = owners[step.Id];
                if (!owner.Open)
                {
                    // Preso da un altro prima che partisse: la mia richiesta non vale più.
                    if (owner.Email != null && !Same(owner.Email, me) && round.Claims.Any(c => c.Step == step.Id)
                        && HasPendingAssignment(projectPath, roundId, step.Id))
                        Withdraw(projectPath, roundId, step, owner.Email, taken: true);
                    continue;
                }
                if (!owner.Offered.Contains(me ?? "", StringComparer.OrdinalIgnoreCase)) continue;
                if (HasPendingAssignment(projectPath, roundId, step.Id)) continue;
                var action = WorkflowScheduler.Decide(wf, round, (WorkflowStep s) => s.Id == step.Id)
                    .FirstOrDefault(a => a.Step.Id == step.Id);
                if (action == null) continue;
                if (action.Kind is not (SchedulerActionKind.Start or SchedulerActionKind.Hold))
                {
                    Execute(projectPath, roundId, action, startedBy: null, resumed: false);   // fermo: lo si dice, come agli altri
                    continue;
                }
                Offer(projectPath, roundId, action, owner);
            }
        }

        /// <summary>Il «da avviare» di uno step aperto nella posta di questo computer. Il registro non si scrive (D4).</summary>
        private void Offer(string projectPath, string roundId, SchedulerAction action, StepOwner owner)
        {
            var step = action.Step;
            var me = Me(projectPath);
            var body = MdExplorer.Features.Agents.AgentTexts.Assignment(_language.Current, action, roundId);
            var result = _mailbox.Enqueue(new EnqueueRequest
            {
                ProjectPath = projectPath,
                FromAgent = ConversationHopGuard.UserRecipient,
                ToAgent = step.Agent,
                Body = body,
                TriggerSource = "workflow",
                AwaitOwner = true,
                ReworkNote = action.ReworkNote,
                WorkflowRound = roundId,
                WorkflowStep = step.Id,
                WorkflowRoundNo = action.Round,
                WorkflowAttempt = action.Attempt,
            });
            if (!result.Accepted)
            {
                _logger.LogError("[Workflow] giro {Round}: l'incarico aperto per '{Agent}' (step '{Step}') non è entrato in coda: {Why}",
                    roundId, step.Agent, step.Id, result.RejectionReason);
                return;
            }
            _logger.LogInformation("[Workflow] giro {Round}: «{Step}» da avviare, aperto a {Team}: il primo che lo avvia lo prende",
                roundId, step.Label, string.Join(", ", owner.Offered));
            _ = _hub.Clients.All.SendAsync("agentStartRequested", new
            {
                messageId = result.MessageId.ToString(), fromAgent = ConversationHopGuard.UserRecipient, toAgent = step.Agent,
                step = step.Label, projectPath,
            });
        }

        /// <summary>
        /// Prendo uno step aperto (chi lo avvia, o lo rifiuta): scrivo la mia presa, la pubblico, e guardo chi è arrivato
        /// primo. Throws se lo ha preso un altro, o se la presa non si pubblica: senza, due computer potrebbero far partire
        /// lo stesso agente. Va chiamato sotto il lock. True se lo step è mio per una presa (ora o prima); false se non è mai stato aperto.
        /// </summary>
        private bool Claim(string projectPath, string roundId, WorkflowDescriptor wf, WorkflowStep step)
        {
            var round = RoundLedger.Load(_store.Root(projectPath), roundId);
            OrderClaims(projectPath, round);
            var owner = OwnerOf(projectPath, wf, round, step);
            var me = Me(projectPath);
            if (!owner.Open)
            {
                // Uno step che era aperto ed è già stato preso: mio (da un tentativo di prima) si va avanti; di un altro ci si
                // ferma qui, anche se la mia richiesta non era ancora stata ritirata. Uno step mai aperto non ha prese.
                if (!round.Claims.Any(c => c.Step == step.Id)) return false;
                if (Same(owner.Email, me)) return true;
                Withdraw(projectPath, roundId, step, owner.Email ?? owner.Problem, taken: true);
                throw Taken(step, owner, round);
            }
            if (!owner.Offered.Contains(me ?? "", StringComparer.OrdinalIgnoreCase))
                throw new InvalidOperationException(owner.Problem);
            RoundLedger.Claim(_store.Root(projectPath), roundId, new RoundClaim { Step = step.Id, By = me, At = DateTime.UtcNow });
            var problem = _store.Publish(projectPath, roundId, $"giro {roundId}: «{step.Label}» preso da {me}");
            if (problem != null)
            {
                // La presa resta scritta qui: al prossimo tentativo si ripubblica. Finché non è su origin non si sa chi è primo.
                throw new ClaimNotPublishedException(UiText.Say(
                    $"Presa in carico di «{step.Label}» non riuscita: origin non raggiungibile ({problem}).",
                    $"Claim of «{step.Label}» failed: origin unreachable ({problem})."));
            }
            var after = RoundLedger.Load(_store.Root(projectPath), roundId);
            OrderClaims(projectPath, after);
            var winner = OwnerOf(projectPath, wf, after, step);
            if (!Same(winner.Email, me))
            {
                // Ha vinto un altro: la mia richiesta esce subito dalla posta, con chi l'ha presa.
                Withdraw(projectPath, roundId, step, winner.Email ?? winner.Problem, taken: true);
                throw Taken(step, winner, after);
            }
            _logger.LogInformation("[Workflow] giro {Round}: «{Step}» preso da {Me}, il primo disponibile", roundId, step.Label, me);
            return true;
        }

        private static StepTakenException Taken(WorkflowStep step, StepOwner owner, RoundState round = null)
        {
            var at = round?.Claims.FirstOrDefault(c => c.Step == step.Id && Same(c.By, owner.Email))?.At;
            return new StepTakenException(owner.Email, at, UiText.Say(
                $"«{step.Label}» già in carico a {owner.Email ?? owner.Problem}.",
                $"«{step.Label}» already claimed by {owner.Email ?? owner.Problem}."));
        }

        /// <summary>Le persone a cui è aperto lo step della richiesta; vuoto se lo step non è aperto (ne risponde uno solo).</summary>
        public IReadOnlyList<string> OpenTo(AgentMessage held)
        {
            if (held?.WorkflowRound == null || held.WorkflowStep == null) return Array.Empty<string>();
            var wf = WorkflowFor(held.ProjectPath, held.WorkflowRound);
            var step = wf?.Step(held.WorkflowStep);
            if (step == null) return Array.Empty<string>();
            var round = RoundLedger.Load(_store.Root(held.ProjectPath), held.WorkflowRound);
            OrderClaims(held.ProjectPath, round);
            var owner = OwnerOf(held.ProjectPath, wf, round, step);
            return owner.Open ? owner.Offered.ToList() : Array.Empty<string>();
        }
    }

    /// <summary>Uno step aperto che ha già preso un altro (17/12/2026): chi e quando, per dirlo nella posta.</summary>
    public sealed class StepTakenException : InvalidOperationException
    {
        public string By { get; }
        public DateTime? At { get; }
        public StepTakenException(string by, DateTime? at, string message) : base(message) { By = by; At = at; }
    }

    /// <summary>La presa di uno step aperto non è arrivata su origin (niente rete): non si sa ancora chi è primo.</summary>
    public sealed class ClaimNotPublishedException : InvalidOperationException
    {
        public ClaimNotPublishedException(string message) : base(message) { }
    }
}
