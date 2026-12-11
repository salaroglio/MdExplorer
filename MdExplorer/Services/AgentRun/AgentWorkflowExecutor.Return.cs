using System;
using System.Collections.Generic;
using System.Linq;
using MdExplorer.Abstractions.DB;
using MdExplorer.Abstractions.Entities.UserDB;
using MdExplorer.Features.Agents;
using MdExplorer.Features.Agents.Workflow;
using MdExplorer.Features.Agents.Workflow.Scheduler;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Ad.Tools.Dal.Extensions;
using UiText = MdExplorer.Features.Services.UiText;

namespace MdExplorer.Services.AgentRun
{
    /// <summary>Un passo a cui si può tornare dalla consegna di un altro (D17): viene prima e lo fa un agente.</summary>
    public sealed class ReturnTarget
    {
        public string Step { get; init; }
        public string Label { get; init; }
        public string Agent { get; init; }
        /// <summary>Chi risponde dell'agente: se sono io, il passo riparte subito; altrimenti gli arriva «da avviare».</summary>
        public string Owner { get; init; }
        public bool Mine { get; init; }
    }

    /// <summary>Che cosa ha fatto un ritorno, per dirlo alla persona.</summary>
    public sealed class ReturnDone
    {
        public string To { get; init; }
        public bool StartedHere { get; init; }
        public string Owner { get; init; }
        /// <summary>I passi dopo che ricominciano (erano in corso) e quelli già fatti su cui deciderà chi ne risponde.</summary>
        public IReadOnlyList<string> Reopened { get; init; } = Array.Empty<string>();
        public IReadOnlyList<string> ToDecide { get; init; } = Array.Empty<string>();
    }

    /// <summary>«Torna al passo» (D17 del ramo del workflow, 06/12/2026).</summary>
    public partial class AgentWorkflowExecutor
    {
        public IReadOnlyList<ReturnTarget> ReturnTargets(AgentMergeRequest request)
        {
            var (wf, round, link, _) = ReturnContext(request, requirePending: false);
            if (wf == null) return Array.Empty<ReturnTarget>();
            var me = Me(request.ProjectPath);
            var before = AncestorsOf(wf, link.Step);
            return wf.Steps.Where(s => s.Id != null && before.Contains(s.Id) && !s.IsPerson)
                .Select(s =>
                {
                    var owner = OwnerOf(request.ProjectPath, wf, round, s);
                    return new ReturnTarget { Step = s.Id, Label = s.Label, Agent = s.Agent, Owner = owner.Email, Mine = Same(owner.Email, me) };
                }).ToList();
        }

        public ReturnDone ReturnToStep(AgentMergeRequest request, string toStep, string note)
        {
            if (string.IsNullOrWhiteSpace(note))
                throw new ArgumentException(UiText.Say("Scrivi che cosa manca: l'agente dello step a cui torni riceve la nota.", "Write what is missing: the agent of the step you go back to receives the note."));
            var (wf, _, link, why) = ReturnContext(request, requirePending: true);
            if (wf == null) throw new InvalidOperationException(why);
            var from = wf.Step(link.Step);
            var to = wf.Step(toStep);
            if (to == null || to.IsPerson || !AncestorsOf(wf, from.Id).Contains(to.Id))
                throw new InvalidOperationException(UiText.Say($"«{to?.Label ?? toStep}» non è uno step di un agente che viene prima di «{from.Label}».",
                                                            $"«{to?.Label ?? toStep}» is not an agent's step that comes before «{from.Label}»."));
            var projectPath = request.ProjectPath;
            var me = Me(projectPath);
            var closedWhy = UiText.Say($"Si è tornati a «{to.Label}»: {note.Trim()}", $"The round went back to «{to.Label}»: {note.Trim()}");

            RoundReturn back = null;
            var startHere = false;
            string owner = null;
            Locked(projectPath, () =>
            {
                var round = RoundLedger.Load(_store.Root(projectPath), link.RoundId);
                if (round.Cancelled != null) throw new InvalidOperationException(WhyCancelled(round.Cancelled));
                var views = WorkflowScheduler.Views(wf, round);
                var reopened = new Dictionary<string, int>(StringComparer.Ordinal)
                {
                    [to.Id] = round.MaxAttemptOf(to.Id) + 1,
                    [from.Id] = round.MaxAttemptOf(from.Id) + 1,
                };
                var affected = new Dictionary<string, int>(StringComparer.Ordinal);
                foreach (var id in WorkflowScheduler.DownstreamOf(wf, to.Id).Where(id => id != from.Id))
                {
                    var v = views[id];
                    switch (v.Status)
                    {
                        case StepStatus.NotStarted: break;   // partirà come sempre, sul nuovo risultato
                        case StepStatus.Finished or StepStatus.RoundApproved or StepStatus.Recheck or StepStatus.RecheckWaiting:
                            affected[id] = v.Attempt; break;
                        default:
                            reopened[id] = round.MaxAttemptOf(id) + 1; break;   // in corso: era sulla vecchia versione
                    }
                }
                back = RoundLedger.Return(_store.Root(projectPath), link.RoundId, new RoundReturn
                {
                    Id = RoundLedger.NewReturnId(DateTime.UtcNow), At = DateTime.UtcNow, By = me,
                    From = from.Id, To = to.Id, Note = note.Trim(), Reopened = reopened, Affected = affected,
                });
                CommitAndPublish(projectPath, link.RoundId, $"giro {link.RoundId}: da «{from.Label}» si torna a «{to.Label}»");
                round = RoundLedger.Load(_store.Root(projectPath), link.RoundId);

                // La consegna da cui si torna, e quel che qui lavorava sulla vecchia versione, si chiudono adesso.
                CloseSuperseded(projectPath, round, back, closedWhy, request.Id);
                _told.TryAdd($"{projectPath}|{link.RoundId}|return|{back.Id}", 0);

                var o = OwnerOf(projectPath, wf, round, to);
                owner = o.Email ?? o.Problem;
                startHere = Same(o.Email, me);
                if (startHere)
                    Execute(projectPath, link.RoundId, WorkflowScheduler.Reopen(wf, round, to), startedBy: me, resumed: false);
                return 0;
            });
            // Il passo di un collega gli arriva «da avviare» dal suo computer; i passi dopo aspettano.
            Evaluate(projectPath, link.RoundId);
            _logger.LogInformation("[Workflow] giro {Round}: da «{From}» si torna a «{To}» ({Who})", link.RoundId, from.Label, to.Label, me);
            return new ReturnDone
            {
                To = to.Label, StartedHere = startHere, Owner = owner,
                Reopened = back.Reopened.Keys.Where(k => k != to.Id && k != from.Id).Select(k => wf.Step(k)?.Label ?? k).ToList(),
                ToDecide = back.Affected.Keys.Select(k => wf.Step(k)?.Label ?? k).ToList(),
            };
        }

        /// <summary>
        /// Chiude qui quello che un ritorno ha superato: le consegne da approvare, gli incarichi e i turni dei passi che ricominciano,
        /// sui tentativi di prima. Su ogni computer, una volta per ritorno (anche su quello di chi torna indietro).
        /// </summary>
        private void CloseSuperseded(string projectPath, RoundState round, RoundReturn back, string why, Guid? alsoRequest = null)
        {
            var old = back.Reopened.SelectMany(kv => round.Record(kv.Key)?.Events.Where(e => e.Attempt < kv.Value && !string.IsNullOrEmpty(e.Run))
                                                     ?? Enumerable.Empty<RoundEvent>())
                .Select(e => e.Run.Replace("-", "").ToLowerInvariant()).ToHashSet();
            var working = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            using (var scope = _scopeFactory.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<IUserSettingsDB>();
                db.BeginTransaction();
                var dal = db.GetDal<AgentMessage>();
                foreach (var m in dal.GetList().ToList().Where(m => m.WorkflowRound == round.Header.Id && AgentPathComparer.Equals(m.ProjectPath, projectPath)
                                                                   && m.WorkflowStep != null && back.Reopened.TryGetValue(m.WorkflowStep, out var floor)
                                                                   && (m.WorkflowAttempt ?? 1) < floor))
                {
                    if (m.ToAgent == ConversationHopGuard.UserRecipient)
                    {
                        if (m.ArchivedAt == null) { m.ArchivedAt = DateTime.UtcNow; m.ReadAt ??= DateTime.UtcNow; dal.Save(m); }
                        continue;
                    }
                    if (m.State != AgentMessage.StateEnum.Pending && m.State != AgentMessage.StateEnum.Delivered) continue;
                    if (m.State == AgentMessage.StateEnum.Delivered) working.Add(m.ToAgent);
                    m.State = AgentMessage.StateEnum.Failed;
                    m.Error = why;
                    m.ProcessedAt = DateTime.UtcNow;
                    m.DeferredReason = null;
                    m.NextAttemptAt = null;
                    dal.Save(m);
                }
                db.Commit();
            }
            var requests = CloseRequests(projectPath, alsoRequest == null ? null : new[] { alsoRequest.Value }, old, why);
            var stopped = 0;
            foreach (var a in _board.Running(projectPath))
                if (a.RunId != null && old.Contains(a.RunId.Replace("-", "").ToLowerInvariant()) || working.Contains(a.AgentName ?? ""))
                    if (_board.Stop(a.Id)) stopped++;
            _logger.LogInformation("[Workflow] giro {Round}, ritorno {Return}: qui chiuse {Requests} consegne, fermati {Turns} turni",
                round.Header.Id, back.Id, requests, stopped);
        }

        /// <summary>I ritorni che questo computer non ha ancora applicato: chiude quel che hanno superato. Dentro Evaluate, sotto il lock.</summary>
        private void ApplyReturns(string projectPath, RoundState round)
        {
            foreach (var back in round.Returns)
                if (_told.TryAdd($"{projectPath}|{round.Header.Id}|return|{back.Id}", 0))
                    CloseSuperseded(projectPath, round, back, UiText.Say($"Si è tornati a uno step precedente: {back.Note}", $"The round went back to an earlier step: {back.Note}"));
        }

        /// <summary>«Rifai o tieni?» al responsabile di un passo già fatto (D17): un messaggio con due pulsanti.</summary>
        private void AskRecheck(string projectPath, string roundId, SchedulerAction action)
        {
            var step = action.Step;
            var redo = new ResolvedReply { Id = AgentTexts.RecheckRedo, Label = AgentTexts.Pick(_language.Current, "Rifai", "Redo"), Message = AgentTexts.RecheckRedo, Description = "" };
            var keep = new ResolvedReply { Id = AgentTexts.RecheckKeep, Label = AgentTexts.Pick(_language.Current, "Tieni il mio lavoro", "Keep my work"), Message = AgentTexts.RecheckKeep, Description = "" };
            var result = _mailbox.Enqueue(new EnqueueRequest
            {
                ProjectPath = projectPath,
                FromAgent = AgentTexts.PersonStepSender,
                ToAgent = ConversationHopGuard.UserRecipient,
                Body = AgentTexts.RecheckQuestion(_language.Current, action, roundId),
                Replies = System.Text.Json.JsonSerializer.Serialize(new[] { redo, keep }),
                TriggerSource = AgentTexts.RecheckSource,
                WorkflowRound = roundId,
                WorkflowStep = step.Id,
                WorkflowRoundNo = action.Round,
                WorkflowAttempt = action.Attempt,
            });
            if (!result.Accepted)
            {
                _logger.LogError("[Workflow] giro {Round}: la domanda su «{Step}» non è entrata in posta: {Why}", roundId, step.Label, result.RejectionReason);
                return;
            }
            Write(projectPath, roundId, step, new RoundEvent
            {
                Type = RoundEventType.Rechecked, At = DateTime.UtcNow, By = Me(projectPath), Round = action.Round, Attempt = action.Attempt, Note = action.Return.Id,
            }, $"giro {roundId}: «{step.Label}» — rifare o tenere?");
        }

        /// <summary>La risposta a «Rifai o tieni?»: «Tieni» scrive che il lavoro vale; «Rifai» fa ripartire l'agente.</summary>
        private void AnswerRecheck(AgentMessage message, ResolvedReply chosen)
        {
            var projectPath = message.ProjectPath;
            var wf = WorkflowFor(projectPath, message.WorkflowRound);
            var step = wf?.Step(message.WorkflowStep)
                ?? throw new InvalidOperationException(UiText.Say("Lo step di questa domanda non c'è più nel workflow del giro.", "The step of this question is no longer in the round's workflow."));
            var me = Me(projectPath);
            Locked(projectPath, () =>
            {
                var round = RoundLedger.Load(_store.Root(projectPath), message.WorkflowRound);
                if (round.Cancelled != null) throw new InvalidOperationException(WhyCancelled(round.Cancelled));
                var owner = OwnerOf(projectPath, wf, round, step);
                if (!Same(owner.Email, me))
                    throw new InvalidOperationException(UiText.Say($"«{step.Label}» lo decide chi ne risponde ({owner.Email ?? owner.Problem}).", $"«{step.Label}» is decided by its owner ({owner.Email ?? owner.Problem})."));
                var view = WorkflowScheduler.View(wf, round, step);
                if (view.Status != StepStatus.Recheck)
                    throw new InvalidOperationException(UiText.Say($"«{step.Label}» non aspetta più questa decisione ({view.Status}).", $"«{step.Label}» is no longer waiting for this decision ({view.Status})."));
                var back = round.LastReturnFor(step.Id);
                if (chosen.Id == AgentTexts.RecheckKeep)
                    Write(projectPath, message.WorkflowRound, step, new RoundEvent
                    {
                        Type = RoundEventType.Kept, At = DateTime.UtcNow, By = me, Round = view.Round, Attempt = view.Attempt, Note = back.Id,
                    }, $"giro {message.WorkflowRound}: «{step.Label}» tenuto com'era");
                else if (chosen.Id == AgentTexts.RecheckRedo)
                    Execute(projectPath, message.WorkflowRound, WorkflowScheduler.RedoAfterReturn(wf, round, step), startedBy: me, resumed: false);
                else
                    throw new InvalidOperationException(UiText.Say($"'{chosen.Id}' non è una risposta a questa domanda.", $"'{chosen.Id}' is not an answer to this question."));
                return 0;
            });
            MarkRead(message.Id);
            Evaluate(projectPath, message.WorkflowRound);
        }

        /// <summary>La domanda «Rifai o tieni?» ha avuto risposta, o non serve più.</summary>
        private bool IsRecheckClosed(AgentMessage message)
        {
            var wf = WorkflowFor(message.ProjectPath, message.WorkflowRound);
            var step = wf?.Step(message.WorkflowStep);
            if (step == null) return true;
            var round = RoundLedger.Load(_store.Root(message.ProjectPath), message.WorkflowRound);
            return round.Cancelled != null || WorkflowScheduler.View(wf, round, step).Status != StepStatus.Recheck;
        }

        /// <summary>
        /// La consegna da cui si torna: pending, di un giro aperto, di un passo di un agente. Null (con il perché) se non è di un giro.
        /// </summary>
        private (WorkflowDescriptor Wf, RoundState Round, Link Link, string Why) ReturnContext(AgentMergeRequest request, bool requirePending)
        {
            var none = UiText.Say("Questa consegna non è di uno step di un giro: non c'è uno step precedente a cui tornare.", "This delivery is not a step of a round: there is no earlier step to go back to.");
            if (request == null) return (null, null, null, none);
            if (requirePending && request.Status != AgentMergeRequest.StatusEnum.Pending)
                return (null, null, null, UiText.Say("Questa consegna è già decisa: si torna indietro da una consegna ancora da approvare.", "This delivery has already been decided: you go back from a delivery still to be approved."));
            var link = LinkOfRun(request.ProjectPath, request.RunId);
            if (link == null) return (null, null, null, none);
            var wf = WorkflowFor(request.ProjectPath, link.RoundId);
            if (wf?.Step(link.Step) == null) return (null, null, null, none);
            var round = RoundLedger.Load(_store.Root(request.ProjectPath), link.RoundId);
            if (round.Cancelled != null) return (null, null, null, WhyCancelled(round.Cancelled));
            if (round.Ended != null) return (null, null, null, UiText.Say("Il giro è già chiuso.", "The round is already closed."));
            if (link.Attempt < round.FloorOf(link.Step)) return (null, null, null, UiText.Say("Questa consegna è già stata superata da un ritorno.", "This delivery has already been superseded by a return."));
            return (wf, round, link, null);
        }

        /// <summary>I passi da cui uno dipende, anche alla lontana.</summary>
        private static HashSet<string> AncestorsOf(WorkflowDescriptor wf, string stepId)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var stack = new Stack<string>(WorkflowScheduler.DependenciesOf(wf.Step(stepId)));
            while (stack.Count > 0)
            {
                var id = stack.Pop();
                if (id == stepId || !seen.Add(id)) continue;
                var s = wf.Step(id);
                if (s != null) foreach (var d in WorkflowScheduler.DependenciesOf(s)) stack.Push(d);
            }
            return seen;
        }
    }
}
