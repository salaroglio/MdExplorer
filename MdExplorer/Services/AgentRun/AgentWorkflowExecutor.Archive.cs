using System;
using System.Collections.Generic;
using System.Linq;
using MdExplorer.Abstractions.Models.Agents;
using MdExplorer.Features.Agents;
using MdExplorer.Features.Agents.Workflow;
using MdExplorer.Features.Agents.Workflow.Scheduler;
using MdExplorer.Features.Services;
using Microsoft.Extensions.Logging;

namespace MdExplorer.Services.AgentRun
{
    /// <summary>I giri fuori dalla posta, con i turni (senza trattini, minuscoli) dei loro messaggi.</summary>
    public sealed class ArchivedRoundSet
    {
        public HashSet<string> Ids { get; } = new(StringComparer.Ordinal);
        public HashSet<string> Runs { get; } = new(StringComparer.Ordinal);

        /// <summary>Il messaggio è di uno di questi giri: scritto da un suo turno, o nato da un suo step.</summary>
        public bool Holds(string runId, string roundId)
            => !string.IsNullOrEmpty(roundId) && Ids.Contains(roundId)
               || !string.IsNullOrEmpty(runId) && Runs.Contains(runId.Replace("-", "").ToLowerInvariant());
    }

    /// <summary>Messaggi e archivio dei giri nel registro condiviso (sprint 2026-12-22).</summary>
    public partial class AgentWorkflowExecutor
    {
        public void RecordMessage(RunTokenClaims claims, Guid messageId, string body, string repliesJson)
        {
            if (claims == null) throw new ArgumentNullException(nameof(claims));
            var projectPath = claims.ProjectPath;
            try
            {
                var link = claims.TriggerMessageId != null ? LinkOfMessage(claims.TriggerMessageId.Value) : LinkOfRun(projectPath, claims.RunId.ToString("N"));
                if (link == null || !_store.IsAvailable(projectPath)) return;
                var replies = string.IsNullOrWhiteSpace(repliesJson) ? null
                    : System.Text.Json.JsonSerializer.Deserialize<List<ResolvedReply>>(repliesJson)?.Select(r => r.Label).ToList();
                var message = new RoundMessage
                {
                    Id = messageId, At = DateTime.UtcNow, Step = link.Step, Round = link.Round, Attempt = link.Attempt,
                    Run = claims.RunId.ToString("N"), Agent = claims.AgentName, Body = body, Replies = replies?.Count > 0 ? replies : null,
                };
                if (message.IsLong)
                    _logger.LogWarning("[Workflow] giro {Round}: il messaggio di {Agent} è molto lungo ({Kb} KB). Si salva intero.", link.RoundId, claims.AgentName, message.Bytes / 1024);
                Locked(projectPath, () =>
                {
                    RoundLedger.AddMessage(_store.Root(projectPath), link.RoundId, message);
                    CommitAndPublish(projectPath, link.RoundId, $"giro {link.RoundId}: messaggio di {claims.AgentName}");
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "[Workflow] il messaggio {Id} di {Agent} non è entrato nel registro del giro: resta solo nella posta di questo computer.", messageId, claims.AgentName);
            }
        }

        public IReadOnlyList<RoundMessage> RoundMessages(string projectPath, string roundId)
            => _store.IsAvailable(projectPath) ? RoundLedger.Messages(_store.Root(projectPath), roundId) : Array.Empty<RoundMessage>();

        public void ArchiveRounds(string projectPath, IReadOnlyCollection<string> roundIds, bool archived)
        {
            if (roundIds == null || roundIds.Count == 0) return;
            // Prima si scarica: chi archivia deve contare anche gli eventi arrivati da altri computer.
            try { RefreshLedger(projectPath); }
            catch (Exception ex) { _logger.LogWarning(ex, "[Workflow] il registro dei giri non si è aggiornato da origin: si archivia con quello che c'è"); }
            var rounds = Rounds(projectPath).ToDictionary(r => r.Id, StringComparer.Ordinal);
            var todo = new List<string>();
            foreach (var id in roundIds.Distinct(StringComparer.Ordinal))
            {
                if (!rounds.TryGetValue(id, out var round))
                    throw new InvalidOperationException(UiText.Say($"Il giro '{id}' non c'è nel registro di questo progetto.", $"Round '{id}' is not in this project's ledger."));
                if (archived && !round.Finished && !round.Stopped && !round.Cancelled)
                    throw new InvalidOperationException(UiText.Say($"Il giro è ancora in corso ({round.StepsDone} su {round.StepsTotal} step): si archivia quando è concluso o fermo.",
                        $"The round is still in progress ({round.StepsDone} of {round.StepsTotal} steps): it can be archived when it is finished or stopped."));
                if (archived == (round.ArchivedBy != null)) continue;   // è già così per tutti
                if (round.WhyNotArchive != null) throw new UnauthorizedAccessException(round.WhyNotArchive);
                todo.Add(id);
            }
            if (todo.Count == 0) return;
            var me = Me(projectPath);
            Locked(projectPath, () =>
            {
                foreach (var id in todo) RoundLedger.Archive(_store.Root(projectPath), id, me, archived, DateTime.UtcNow);
                var what = archived ? "archiviato" : "riportato in posta";
                if (todo.Count == 1) { CommitAndPublish(projectPath, todo[0], $"giro {todo[0]}: {what}"); return; }
                // Più giri insieme: un commit solo.
                var problem = _store.PublishPath(projectPath, RoundLedger.Folder, $"{todo.Count} giri: {what}");
                if (problem != null) _logger.LogWarning("[Workflow] {Count} giri: {Problem} (partirà con la prossima pubblicazione).", todo.Count, problem);
                else _bell.Ring(projectPath, todo[0]);
            });
            _logger.LogInformation("[Workflow] {Count} giri: archiviati={Archived} da {Me}", todo.Count, archived, me);
        }

        public ArchivedRoundSet ArchivedRounds(string projectPath, ICollection<string> markedHere)
        {
            var set = new ArchivedRoundSet();
            if (Workflows(projectPath) is not { Count: > 0 } || !_store.IsAvailable(projectPath)) return set;
            var root = _store.Root(projectPath);
            foreach (var id in RoundLedger.RoundIds(root))
            {
                try
                {
                    var shared = RoundLedger.HasArchivings(root, id);
                    if (!shared && !markedHere.Contains(id)) continue;
                    var round = RoundLedger.Load(root, id);
                    if (shared && round.ArchivedBy == null) continue;
                    set.Ids.Add(id);
                    foreach (var run in round.Steps.Values.SelectMany(s => s.Events).Where(e => !string.IsNullOrEmpty(e.Run)))
                        set.Runs.Add(RunKey(run.Run));
                }
                catch (Exception ex) { _logger.LogError(ex, "[Workflow] giro {Round} illeggibile", id); }
            }
            return set;
        }

        /// <summary>
        /// Perché chi guarda non può archiviare il giro per tutti; null se può. Può chi l'ha avviato, chi ha il ruolo che avvia il
        /// workflow, e chi ha un ruolo in un suo step: ne risponde, lo esegue o lo approva.
        /// </summary>
        private string WhyNotArchiver(string projectPath, WorkflowDescriptor wf, Func<IReadOnlyList<string>> launchByToday, RoundState round,
            Lazy<IReadOnlyList<OwnershipEntry>> table, string me)
        {
            if (string.IsNullOrWhiteSpace(me))
                return UiText.Say("Per archiviare un giro serve l'email git del progetto: il registro dice chi l'ha archiviato.",
                    "Archiving a round needs the project's git email: the log says who archived it.");
            var can = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            void Add(string email) { if (!string.IsNullOrWhiteSpace(email)) can.Add(email.Trim()); }
            Add(round.Header.StartedBy);
            foreach (var role in launchByToday() ?? Array.Empty<string>())
                foreach (var p in AgentOwnerRule.Members(table.Value, role)) Add(p.Email);
            foreach (var step in wf.Steps)
            {
                foreach (var p in step.IsAgent ? Team(projectPath, table.Value, step.Agent) : AgentOwnerRule.Members(table.Value, step.Role)) Add(p.Email);
                if (step.ApprovalBy != null)
                    foreach (var p in AgentOwnerRule.Members(table.Value, step.ApprovalBy)) Add(p.Email);
            }
            if (can.Contains(me.Trim())) return null;
            var who = string.Join(", ", can.OrderBy(e => e, StringComparer.OrdinalIgnoreCase));
            return UiText.Say($"Il giro lo archivia, per tutti, chi l'ha avviato o ha un ruolo in un suo step ({who}).",
                $"The round is archived, for everyone, by whoever started it or has a role in one of its steps ({who}).");
        }
    }
}
