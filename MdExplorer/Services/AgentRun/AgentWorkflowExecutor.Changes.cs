using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using MdExplorer.Features.Agents;
using MdExplorer.Features.Agents.Workflow;
using MdExplorer.Features.Agents.Workflow.Scheduler;
using Microsoft.Extensions.Logging;
using UiText = MdExplorer.Features.Services.UiText;

namespace MdExplorer.Services.AgentRun
{
    /// <summary>Una richiesta di modifica com'è per chi guarda: con i nomi dei passi, chi deve farla e se tocca a lui.</summary>
    public sealed class ChangeRequestView
    {
        public WorkflowChangeRequest Request { get; init; }
        public string WorkflowTitle { get; init; }
        public string StepLabel { get; init; }
        public string OtherLabel { get; init; }
        public string OtherAgent { get; init; }
        /// <summary>Chi ha chiesto, con il nome se le responsabilità lo dicono.</summary>
        public string ByName { get; init; }
        /// <summary>Chi risponde dell'agente del passo vicino: chi deve fare la modifica.</summary>
        public IReadOnlyList<AgentOwnerPerson> Owners { get; init; } = Array.Empty<AgentOwnerPerson>();
        /// <summary>Tocca a chi guarda farla.</summary>
        public bool Mine { get; init; }
        /// <summary>L'ha chiesta chi guarda.</summary>
        public bool AskedByMe { get; init; }
    }

    /// <summary>L'esito di «vale subito» su un giro.</summary>
    public sealed class RoundAdoption
    {
        /// <summary>True: il giro ha preso il workflow di adesso.</summary>
        public bool Adopted { get; init; }
        /// <summary>Che cosa è successo, in una frase per la persona.</summary>
        public string Message { get; init; }
        public IReadOnlyList<string> Changed { get; init; } = Array.Empty<string>();
        public IReadOnlyList<string> ToRedo { get; init; } = Array.Empty<string>();
    }

    /// <summary>«Chiedi una modifica» (D7) e «vale subito» (D8) dello sprint «Il passo in vista».</summary>
    public partial class AgentWorkflowExecutor
    {
        private WorkflowDescriptor WorkflowOfChange(string projectPath, WorkflowChangeRequest r)
            => !string.IsNullOrWhiteSpace(r.Round)
                ? WorkflowFor(projectPath, r.Round)
                : Workflows(projectPath)?.FirstOrDefault(w => Same((w.Document ?? "").Replace('\\', '/').Trim('/'), (r.Workflow ?? "").Replace('\\', '/').Trim('/')))?.Descriptor;

        private ChangeRequestView ViewOf(string projectPath, WorkflowChangeRequest r, IReadOnlyList<OwnershipEntry> ownership, string me)
        {
            WorkflowDescriptor wf = null;
            try { wf = WorkflowOfChange(projectPath, r); }
            catch (Exception ex) { _logger.LogWarning(ex, "[Workflow] richiesta di modifica {Id}: il suo workflow non si legge", r.Id); }
            var step = wf?.Step(r.Step);
            var other = wf?.Step(r.Other);
            var verdict = other == null || !other.IsAgent ? null : AgentOwnerRule.Decide(ownership, other.Agent, me);
            var asker = (ownership ?? Array.Empty<OwnershipEntry>()).FirstOrDefault(e => Same(e.GitEmail, r.By))?.Responsible;
            return new ChangeRequestView
            {
                Request = r, WorkflowTitle = wf?.Title, StepLabel = step?.Label ?? r.Step, OtherLabel = other?.Label ?? r.Other, OtherAgent = other?.Agent,
                ByName = string.IsNullOrWhiteSpace(asker) ? r.By : asker,
                Owners = verdict?.Owners ?? Array.Empty<AgentOwnerPerson>(),
                Mine = verdict?.Kind == AgentOwnerKind.Mine,
                AskedByMe = Same(r.By, me),
            };
        }

        public IReadOnlyList<ChangeRequestView> ChangeRequests(string projectPath)
        {
            if (string.IsNullOrWhiteSpace(projectPath) || !_store.IsAvailable(projectPath)) return Array.Empty<ChangeRequestView>();
            var ownership = _ownership.GetActiveOwnership(projectPath);
            var me = Me(projectPath);
            return WorkflowChangeLedger.All(_store.Root(projectPath)).Select(r => ViewOf(projectPath, r, ownership, me)).ToList();
        }

        public ChangeRequestView AskChange(string projectPath, string document, string roundId, string step, string other, string direction, string what, string why)
        {
            if (!_store.IsAvailable(projectPath))
                throw new InvalidOperationException(UiText.Say("Le richieste di modifica viaggiano nel registro dei giri, che vive in git: il progetto non è un repository git.",
                                                               "Change requests travel in the round ledger, which lives in git: the project is not a git repository."));
            var me = Me(projectPath);
            if (string.IsNullOrWhiteSpace(me))
                throw new InvalidOperationException(UiText.Say("Non si sa chi sei: manca l'email di git di questo progetto.", "It is not known who you are: this project's git email is missing."));
            if (direction != WorkflowChangeRequest.Before && direction != WorkflowChangeRequest.After)
                throw new InvalidOperationException(UiText.Say("La richiesta dice se riguarda chi viene prima o chi viene dopo.", "The request says whether it concerns who comes before or who comes after."));
            if (string.IsNullOrWhiteSpace(what))
                throw new InvalidOperationException(UiText.Say("Scrivi che cosa serve.", "Write what is needed."));
            var request = new WorkflowChangeRequest
            {
                Id = WorkflowChangeLedger.NewId(DateTime.UtcNow), Workflow = string.IsNullOrWhiteSpace(roundId) ? document : null,
                Round = string.IsNullOrWhiteSpace(roundId) ? null : roundId, Step = step, Other = other, Direction = direction,
                What = what.Trim(), Why = string.IsNullOrWhiteSpace(why) ? null : why.Trim(), By = me, At = DateTime.UtcNow,
            };
            var wf = WorkflowOfChange(projectPath, request)
                     ?? throw new InvalidOperationException(UiText.Say("Il workflow della richiesta non si legge.", "The workflow of the request cannot be read."));
            var mine = wf.Step(step) ?? throw new InvalidOperationException(UiText.Say($"Il workflow non ha lo step '{step}'.", $"The workflow has no step '{step}'."));
            var neighbour = wf.Step(other) ?? throw new InvalidOperationException(UiText.Say($"Il workflow non ha lo step '{other}'.", $"The workflow has no step '{other}'."));
            if (neighbour.IsProgram)
                throw new InvalidOperationException(UiText.Say($"«{neighbour.Label}» è un programma: non ha una scheda da cambiare.", $"«{neighbour.Label}» is a program: it has no card to change."));
            if (neighbour.IsPerson)
                throw new InvalidOperationException(UiText.Say($"«{neighbour.Label}» lo fa una persona: non ha una scheda da cambiare.", $"«{neighbour.Label}» is done by a person: it has no card to change."));
            var ownership = _ownership.GetActiveOwnership(projectPath);
            if (AgentOwnerRule.Decide(ownership, neighbour.Agent, me).Owners.Count == 0)
                throw new InvalidOperationException(UiText.Say($"Nessuno risponde di '{neighbour.Agent}': la richiesta non avrebbe a chi arrivare. Assegnalo nelle responsabilità.",
                                                               $"Nobody answers for '{neighbour.Agent}': the request would reach no one. Assign it in the responsibilities."));
            Write(projectPath, request, $"modifica chiesta: «{mine.Label}» a «{neighbour.Label}»");
            return ViewOf(projectPath, request, ownership, me);
        }

        public (ChangeRequestView Request, RoundAdoption Adoption) DecideChange(string projectPath, string id, bool done, string note)
        {
            var me = Me(projectPath);
            var ownership = _ownership.GetActiveOwnership(projectPath);
            var request = WorkflowChangeLedger.Find(_store.Root(projectPath), id)
                          ?? throw new InvalidOperationException(UiText.Say($"La richiesta '{id}' non c'è nel registro.", $"The request '{id}' is not in the ledger."));
            var view = ViewOf(projectPath, request, ownership, me);
            if (!view.Mine)
                throw new InvalidOperationException(UiText.Say($"La modifica la fa chi risponde di '{view.OtherAgent}': {string.Join(", ", view.Owners.Select(o => o.Name ?? o.Email))}.",
                                                               $"The change is made by who answers for '{view.OtherAgent}': {string.Join(", ", view.Owners.Select(o => o.Name ?? o.Email))}."));
            if (request.Status != WorkflowChangeRequest.Pending)
                throw new InvalidOperationException(UiText.Say("La richiesta è già stata decisa.", "The request has already been decided."));
            if (!done && string.IsNullOrWhiteSpace(note))
                throw new InvalidOperationException(UiText.Say("Scrivi perché non la fai: chi ha chiesto lo legge.", "Write why you are not doing it: who asked reads it."));

            // Fatta in un giro aperto: il giro prende subito il workflow di adesso (D8). Se non può, la richiesta resta aperta.
            RoundAdoption adoption = null;
            if (done && request.Round != null)
            {
                adoption = AdoptWorkflow(projectPath, request.Round);
                if (!adoption.Adopted) return (view, adoption);
            }
            request.Status = done ? WorkflowChangeRequest.Done : WorkflowChangeRequest.Declined;
            request.DecidedBy = me;
            request.DecidedAt = DateTime.UtcNow;
            request.Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
            Write(projectPath, request, $"modifica {(done ? "fatta" : "non fatta")}: {request.Id}");
            return (ViewOf(projectPath, request, ownership, me), adoption);
        }

        public void MarkChangeSeen(string projectPath, string id)
        {
            var request = WorkflowChangeLedger.Find(_store.Root(projectPath), id)
                          ?? throw new InvalidOperationException(UiText.Say($"La richiesta '{id}' non c'è nel registro.", $"The request '{id}' is not in the ledger."));
            if (!Same(request.By, Me(projectPath)))
                throw new InvalidOperationException(UiText.Say("La toglie dalla posta chi l'ha chiesta.", "Who asked removes it from the mail."));
            if (request.Status == WorkflowChangeRequest.Pending)
                throw new InvalidOperationException(UiText.Say("La richiesta è ancora aperta.", "The request is still open."));
            request.Seen = true;
            Write(projectPath, request, $"modifica vista: {request.Id}");
        }

        private void Write(string projectPath, WorkflowChangeRequest request, string message)
        {
            var problem = _store.Exclusive(projectPath, () =>
            {
                WorkflowChangeLedger.Save(_store.Root(projectPath), request);
                return _store.PublishPath(projectPath, WorkflowChangeLedger.RelativePath(request.Id), message);
            });
            // Scritta ma non pubblicata: resta su questo computer e parte alla prossima pubblicazione del registro. Lo si dice.
            if (problem != null)
                _logger.LogWarning("[Workflow] {Project}: richiesta di modifica {Id} scritta ma non pubblicata: {Problem}", projectPath, request.Id, problem);
        }

        /// <summary>Il contesto di una richiesta per MarkAgent: la richiesta, i due passi con le loro interfacce, i file da toccare, chi fa che cosa.</summary>
        public string ChangeBriefing(string projectPath, string id)
        {
            var request = WorkflowChangeLedger.Find(_store.Root(projectPath), id)
                          ?? throw new InvalidOperationException(UiText.Say($"La richiesta '{id}' non c'è nel registro.", $"The request '{id}' is not in the ledger."));
            var wf = WorkflowOfChange(projectPath, request)
                     ?? throw new InvalidOperationException(UiText.Say("Il workflow della richiesta non si legge.", "The workflow of the request cannot be read."));
            var ownership = _ownership.GetActiveOwnership(projectPath);
            var view = ViewOf(projectPath, request, ownership, Me(projectPath));
            var before = request.Direction == WorkflowChangeRequest.Before;
            var giver = wf.Step(before ? request.Other : request.Step);
            var receiver = wf.Step(before ? request.Step : request.Other);
            string json = null;
            try { json = request.Round != null ? RoundLedger.Load(_store.Root(projectPath), request.Round).Header?.Workflow : Workflows(projectPath)?.FirstOrDefault(w => Same((w.Document ?? "").Replace('\\', '/').Trim('/'), (request.Workflow ?? "").Replace('\\', '/').Trim('/')))?.JsonPath; }
            catch (Exception ex) { _logger.LogWarning(ex, "[Workflow] richiesta {Id}: file del workflow non trovato", id); }

            var text = new StringBuilder();
            text.AppendLine(UiText.Say(
                $"L'utente sta per fare una MODIFICA AL WORKFLOW «{wf.Title}» chiesta da {view.ByName}. Aiutalo a farla, e non fare altro.",
                $"The user is about to make a CHANGE TO THE WORKFLOW «{wf.Title}» asked by {view.ByName}. Help them make it, and do nothing else."));
            text.AppendLine(UiText.Say(
                before ? $"Richiesta: allo step «{view.StepLabel}» manca qualcosa dallo step che viene prima, «{view.OtherLabel}»."
                       : $"Richiesta: lo step «{view.StepLabel}» deve dare di più allo step che viene dopo, «{view.OtherLabel}».",
                before ? $"Request: the step «{view.StepLabel}» lacks something from the step before it, «{view.OtherLabel}»."
                       : $"Request: the step «{view.StepLabel}» must give more to the step after it, «{view.OtherLabel}»."));
            text.AppendLine(UiText.Say($"Che cosa serve: {request.What}", $"What is needed: {request.What}"));
            if (request.Why != null) text.AppendLine(UiText.Say($"Perché: {request.Why}", $"Why: {request.Why}"));
            text.AppendLine(Interface(wf, giver, UiText.Say("Lo step che dà", "The step that gives")));
            text.AppendLine(Interface(wf, receiver, UiText.Say("Lo step che riceve", "The step that receives")));
            if (json != null) text.AppendLine(UiText.Say($"Il file del workflow è {json}.", $"The workflow file is {json}."));
            text.AppendLine(UiText.Say(
                "Come si fa: ciò che uno step dà (un documento consegnato, un valore del giro) si dichiara nella scheda del suo agente; il legame, cioè " +
                "da dove arriva un parametro dello step che riceve, si scrive nel file del workflow fra gli ingressi di quello step, e lo scrive chi risponde " +
                $"dello step che riceve («{receiver.Label}»). L'utente risponde di '{view.OtherAgent}': tocca la sua scheda; se il legame è di un'altra persona, " +
                "diglielo e fermati lì. Niente messaggi diretti fra agenti: tutto passa da documenti e valori dichiarati. Alla fine riassumi in una riga che cosa hai cambiato.",
                "How it is done: what a step gives (a delivered document, a round value) is declared in its agent's card; the binding, that is where a " +
                "parameter of the receiving step comes from, is written in the workflow file among that step's inputs, by who answers for the receiving " +
                $"step («{receiver.Label}»). The user answers for '{view.OtherAgent}': touch their card; if the binding belongs to someone else, say so and " +
                "stop there. No direct messages between agents: everything goes through declared documents and values. At the end, sum up in one line what you changed."));
            return text.ToString();
        }

        private static string Interface(WorkflowDescriptor wf, WorkflowStep s, string title)
        {
            if (s.IsPerson) return $"{title}: «{s.Label}» ({s.Person}).";
            if (s.IsProgram) return $"{title}: «{s.Label}» (program {s.Run} {string.Join(" ", s.Args)}).";
            var card = wf.Cards != null && wf.Cards.Agents.TryGetValue(s.Agent, out var c) ? c.Path : null;
            var inputs = s.Inputs.Select(i => i.Key + (i.Value.From.Count > 0 ? " ← " + string.Join(", ", i.Value.From) : i.Value.Ask != null ? " ← (entry point)" : i.Value.Text != null ? " = " + i.Value.Text : ""));
            var outputs = s.Outputs.Select(o => $"{o.Id} ({o.Path})");
            return $"{title}: «{s.Label}» [{s.Id}], agent '{s.Agent}'" + (card == null ? "" : $", card {card}") +
                   $". Inputs: {(s.Inputs.Count == 0 ? "—" : string.Join("; ", inputs))}. Deliveries: {(s.Outputs.Count == 0 ? "—" : string.Join("; ", outputs))}." +
                   (s.Computes.Count == 0 ? "" : $" Values: {string.Join("; ", s.Computes.Select(v => v.Key + " → " + v.Value))}.");
        }

        /// <summary>Le richieste ancora aperte che toccano un passo: il passo da vicino le mostra tratteggiate.</summary>
        private IReadOnlyList<ChangeRequestView> PendingChangesOf(string projectPath, string document, string roundId, string step)
        {
            if (!_store.IsAvailable(projectPath)) return Array.Empty<ChangeRequestView>();
            var wanted = (document ?? "").Replace('\\', '/').Trim('/');
            return ChangeRequests(projectPath)
                .Where(v => v.Request.Status == WorkflowChangeRequest.Pending && (Same(v.Request.Step, step) || Same(v.Request.Other, step))
                            && (v.Request.Round != null ? Same(v.Request.Round, roundId) : roundId == null && Same((v.Request.Workflow ?? "").Replace('\\', '/').Trim('/'), wanted)))
                .ToList();
        }

        /// <summary>
        /// «Vale subito» (D8): il giro aperto prende il workflow com'è adesso — dal suo ramo, se ne ha uno (pubblicato su origin),
        /// altrimenti dalla cartella. Accoglie legami e interfacce; non un cambio dei passi o di ciò che li fa partire (A3).
        /// </summary>
        public RoundAdoption AdoptWorkflow(string projectPath, string roundId)
        {
            var born = WorkflowFor(projectPath, roundId)
                       ?? throw new InvalidOperationException(UiText.Say($"Il workflow del giro {roundId} non si legge.", $"The workflow of round {roundId} cannot be read."));
            var round = RoundLedger.Load(_store.Root(projectPath), roundId);
            if (round.Cancelled != null || round.Ended != null)
                throw new InvalidOperationException(UiText.Say($"Il giro {roundId} è chiuso.", $"Round {roundId} is closed."));
            if (RoundLedger.LoadWorkflowSnapshot(_store.Root(projectPath), roundId) == null)
                return new RoundAdoption { Adopted = true, Message = UiText.Say("Il giro legge già il workflow com'è adesso.", "The round already reads the workflow as it is now.") };

            string json;
            WorkflowDescriptor now;
            var files = RoundFiles(projectPath, roundId, fetch: true);
            if (files != null)
            {
                json = files.ReadText(round.Header.Workflow)
                       ?? throw new InvalidOperationException(UiText.Say($"Nel ramo del giro non c'è {round.Header.Workflow}.", $"The round branch has no {round.Header.Workflow}."));
                var parsed = WorkflowFile.ReadBound(files, json);
                if (!parsed.IsValid)
                    return new RoundAdoption { Message = UiText.Say($"Nel ramo del giro («{files.Where}») il workflow ha errori: {parsed.Issues.First(i => i.Severity == WorkflowSeverity.Error).Message}",
                                                                    $"In the round branch («{files.Where}») the workflow has errors: {parsed.Issues.First(i => i.Severity == WorkflowSeverity.Error).Message}") };
                now = parsed.Descriptor;
            }
            else
            {
                var current = CurrentOf(projectPath, roundId);
                if (current == null)
                    return new RoundAdoption { Message = UiText.Say("Il workflow com'è adesso nella cartella ha errori, o non è più fra quelli del progetto: correggilo prima.",
                                                                    "The workflow as it is now in the folder has errors, or is no longer among the project's: fix it first.") };
                now = current.Descriptor;
                json = ProjectFiles.Disk(projectPath).ReadText(current.JsonPath);
            }

            var check = WorkflowAdoptions.Check(born, now, WorkflowScheduler.Views(born, round));
            if (check.Refused != null)
                return new RoundAdoption { Message = UiText.Say($"Il giro resta com'è: {check.Refused}.", $"The round stays as it is: {check.Refused}.") };
            if (!check.Any)
                return new RoundAdoption
                {
                    Adopted = true,
                    // Con un ramo suo il giro legge quello, su origin: una modifica fatta e non ancora pubblicata lì non si vede.
                    Message = files != null
                        ? UiText.Say($"Per questo giro non cambia niente: nel ramo «{files.Where}» legami e interfacce sono gli stessi. Una modifica al workflow vale quando è pubblicata in quel ramo.",
                                     $"Nothing changes for this round: in the branch «{files.Where}» bindings and interfaces are the same. A change to the workflow applies once it is published in that branch.")
                        : UiText.Say("Per questo giro non cambia niente: legami e interfacce sono gli stessi.", "Nothing changes for this round: bindings and interfaces are the same."),
                };

            var problem = _store.Exclusive(projectPath, () =>
            {
                RoundLedger.ReplaceSnapshots(_store.Root(projectPath), roundId, json, now.Cards.ToJson());
                return _store.Publish(projectPath, roundId, $"giro {roundId}: workflow aggiornato a giro aperto ({string.Join(", ", check.Changed.Select(s => s.Id))})");
            });
            if (problem != null)
                _logger.LogWarning("[Workflow] giro {Round}: workflow aggiornato qui ma non pubblicato: {Problem}", roundId, problem);
            _logger.LogInformation("[Workflow] giro {Round}: workflow aggiornato a giro aperto, step {Steps}", roundId, string.Join(", ", check.Changed.Select(s => s.Id)));
            Evaluate(projectPath, roundId);

            var changed = check.Changed.Select(s => s.Label ?? s.Id).ToList();
            var redo = check.AlreadyDone.Select(s => s.Label ?? s.Id).ToList();
            var message = UiText.Say($"Il giro ha preso la modifica: vale per {string.Join(", ", changed.Select(c => "«" + c + "»"))}.",
                                     $"The round took the change: it applies to {string.Join(", ", changed.Select(c => "«" + c + "»"))}.");
            if (redo.Count > 0)
                message += " " + UiText.Say($"{string.Join(", ", redo.Select(c => "«" + c + "»"))} in questo giro {(redo.Count == 1 ? "è già partito" : "sono già partiti")}: per avere il nuovo si {(redo.Count == 1 ? "rifà" : "rifanno")} con «Torna a uno step precedente».",
                                            $"{string.Join(", ", redo.Select(c => "«" + c + "»"))} already started in this round: to get the new, redo with «Return to a previous step».");
            return new RoundAdoption { Adopted = true, Message = message, Changed = changed, ToRedo = redo };
        }
    }
}
