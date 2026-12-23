using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Ad.Tools.Dal.Extensions;
using MdExplorer.Abstractions.DB;
using MdExplorer.Abstractions.Entities.UserDB;
using MdExplorer.Features.Agents;
using MdExplorer.Features.Agents.Workflow.Scheduler;
using MdExplorer.Features.Services;
using MdExplorer.Hubs;
using MdExplorer.Services.Federation;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace MdExplorer.Services.AgentRun
{
    /// <summary>
    /// Le consegne degli agenti lanciati a mano, condivise fra i computer del progetto (sprint 2026-12-23). La richiesta di
    /// approvazione nasce nel database di chi ha lanciato: qui la sua scheda va nel registro <c>mde/giri</c>, chi risponde
    /// dello stesso agente la ritrova nella sua posta e la decide con il proprio nome, e la decisione la chiude a tutti.
    /// Gli step di un giro non passano di qui: hanno già il registro del loro giro.
    /// </summary>
    public interface IAgentDeliveryShare
    {
        /// <summary>
        /// Allinea questo computer con il registro: pubblica le consegne nate qui, prende quelle dei colleghi che questa persona
        /// può decidere, chiude quelle già decise. <paramref name="refresh"/> falso = il registro è appena stato scaricato.
        /// </summary>
        Task SyncAsync(string projectPath, bool refresh = true);

        /// <summary>Come <see cref="SyncAsync"/>, senza aspettare: un problema va nel log e si riprova al controllo periodico.</summary>
        void Kick(string projectPath);

        /// <summary>Una consegna è stata decisa qui: la decisione va nel registro.</summary>
        void Decided(AgentMergeRequest request);

        /// <summary>
        /// Perché la persona di questo computer non può decidere la consegna; null se può. Decide chi risponde dell'agente (D9);
        /// se non ne risponde nessuno, chi l'ha lanciato. Le consegne di un giro hanno la loro regola.
        /// </summary>
        string CannotDecide(AgentMergeRequest request);
    }

    public sealed class AgentDeliveryShare : IAgentDeliveryShare
    {
        /// <summary>Ogni quanto si riguarda su origin il ramo di destinazione: serve solo ad accorgersi di un'unione fatta fuori da MDE.</summary>
        private static readonly TimeSpan BaseCheck = TimeSpan.FromMinutes(5);

        private readonly IServiceScopeFactory _scopeFactory;
        private readonly IRoundStore _store;
        private readonly IAgentWorkflowExecutor _workflow;
        private readonly IAgentWorktreeManager _worktree;
        private readonly IAgentWakeGuard _guard;
        private readonly IEffectiveOwnerIdentity _identity;
        private readonly IProjectMetadataService _metadata;
        private readonly IWorkflowBell _bell;
        private readonly IAgentMailbox _mailbox;
        private readonly IHubContext<MonitorMDHub> _hub;
        private readonly ILogger<AgentDeliveryShare> _logger;

        private readonly ConcurrentDictionary<string, SemaphoreSlim> _gates = new(StringComparer.OrdinalIgnoreCase);
        private readonly ConcurrentDictionary<string, DateTime> _nextBaseCheck = new(StringComparer.OrdinalIgnoreCase);
        private readonly ConcurrentDictionary<string, byte> _told = new(StringComparer.OrdinalIgnoreCase);

        public AgentDeliveryShare(IServiceScopeFactory scopeFactory, IRoundStore store, IAgentWorkflowExecutor workflow, IAgentWorktreeManager worktree,
            IAgentWakeGuard guard, IEffectiveOwnerIdentity identity, IProjectMetadataService metadata, IWorkflowBell bell, IAgentMailbox mailbox,
            IHubContext<MonitorMDHub> hub, ILogger<AgentDeliveryShare> logger)
        {
            _scopeFactory = scopeFactory;
            _store = store;
            _workflow = workflow;
            _worktree = worktree;
            _guard = guard;
            _identity = identity;
            _metadata = metadata;
            _bell = bell;
            _mailbox = mailbox;
            _hub = hub;
            _logger = logger;
        }

        public string CannotDecide(AgentMergeRequest request)
        {
            if (request == null || _workflow.IsRoundDelivery(request)) return null;
            var verdict = _guard.Check(request.ProjectPath, request.AgentName);
            if (verdict == null || verdict.Kind == AgentOwnerKind.Mine) return null;
            if (verdict.Kind == AgentOwnerKind.Unassigned)
                return request.LaunchedBy == null || Same(request.LaunchedBy, Me(request.ProjectPath)) ? null
                    : UiText.Say($"L'agente «{request.AgentName}» non ha un responsabile: decide chi l'ha lanciato ({request.LaunchedBy}).",
                        $"The agent «{request.AgentName}» has no owner: the person who launched it decides ({request.LaunchedBy}).");
            var who = string.Join(", ", verdict.Owners.Select(AgentOwnerVerdict.Describe));
            return UiText.Say($"Decide chi risponde dell'agente «{request.AgentName}»: {who}.", $"Decided by the owners of the agent «{request.AgentName}»: {who}.");
        }

        public void Kick(string projectPath) => _ = Task.Run(async () =>
        {
            try { await SyncAsync(projectPath); }
            catch (Exception ex) { _logger.LogError(ex, "[Consegne] {Project}: allineamento non riuscito, si riprova al prossimo controllo", projectPath); }
        });

        public async Task SyncAsync(string projectPath, bool refresh = true)
        {
            if (!Shares(projectPath)) return;
            var gate = _gates.GetOrAdd(projectPath, _ => new SemaphoreSlim(1, 1));
            await gate.WaitAsync();
            try
            {
                var waiting = Requests(projectPath).Where(r => r.Status == AgentMergeRequest.StatusEnum.Pending && !_workflow.IsRoundDelivery(r)).ToList();
                // Senza niente da pubblicare il registro non si crea: nasce con la prima consegna, di chiunque sia.
                if (!waiting.Any(r => r.LaunchedBy == null) && !_store.Exists(projectPath)) return;
                if (refresh) _store.Refresh(projectPath, work => _store.Exclusive(projectPath, () => { work(); return 0; }));

                await PublishMine(projectPath, waiting);
                foreach (var branch in DeliveryLedger.LoadAll(_store.Root(projectPath)))
                {
                    try { await Align(projectPath, branch); }
                    catch (Exception ex) { _logger.LogError(ex, "[Consegne] {Project}: la consegna su '{Branch}' non si allinea", projectPath, branch.Branch); }
                }
            }
            finally { gate.Release(); }
        }

        public void Decided(AgentMergeRequest request)
        {
            if (request == null || !Shares(request.ProjectPath) || _workflow.IsRoundDelivery(request)) return;
            var known = _store.Exists(request.ProjectPath)
                ? DeliveryLedger.LoadAll(_store.Root(request.ProjectPath)).FirstOrDefault(b => b.Branch == request.PublishedBranch) : null;
            // Mai condivisa: nessun collega la conosce, non c'è niente da chiudere.
            if (known == null) return;
            WriteDecision(request);
        }

        // ---- pubblicare ----

        private async Task PublishMine(string projectPath, IReadOnlyList<AgentMergeRequest> waiting)
        {
            var root = _store.Root(projectPath);
            var known = DeliveryLedger.LoadAll(root).SelectMany(b => b.Cards).Select(c => c.Branch + "|" + c.Commit).ToHashSet(StringComparer.Ordinal);
            var me = Me(projectPath);
            var added = new List<string>();
            foreach (var r in waiting.Where(r => r.LaunchedBy == null && !string.IsNullOrWhiteSpace(r.HeadSha) && !known.Contains(r.PublishedBranch + "|" + r.HeadSha)))
            {
                if (string.IsNullOrWhiteSpace(me))
                {
                    if (_told.TryAdd(projectPath + "|me", 0)) _logger.LogWarning("[Consegne] {Project}: senza un'email git le consegne restano solo su questo computer", projectPath);
                    return;
                }
                using var scope = _scopeFactory.CreateScope();
                var into = await scope.ServiceProvider.GetRequiredService<IAgentMergeRequestService>().IntoBranchAsync(r);
                // Un ramo non più su origin, o già unito: non c'è niente che un collega possa decidere.
                if (!Fetch(projectPath, r.PublishedBranch) || !Contains(projectPath, "refs/remotes/origin/" + r.PublishedBranch, r.HeadSha)) continue;
                if (Fetch(projectPath, into) && Contains(projectPath, "refs/remotes/origin/" + into, r.HeadSha))
                {
                    Close(r, AgentMergeRequest.StatusEnum.Merged, null, null);
                    continue;
                }
                _store.Exclusive(projectPath, () => DeliveryLedger.Add(root, new DeliveryCard
                {
                    Agent = r.AgentName, Branch = r.PublishedBranch, Commit = r.HeadSha, Base = into, Run = r.RunId, By = me, At = DateTime.UtcNow,
                }));
                added.Add(r.AgentName);
            }
            // Anche ciò che l'altra volta non era partito: committato qui e mai arrivato su origin.
            if (added.Count > 0 || _store.HasUnpublished(projectPath))
                Publish(projectPath, added.Count > 0 ? "consegna di " + string.Join(", ", added) : "consegne degli agenti");
        }

        private void WriteDecision(AgentMergeRequest r)
        {
            var by = r.DecidedBy ?? Me(r.ProjectPath);
            if (string.IsNullOrWhiteSpace(by) || string.IsNullOrWhiteSpace(r.HeadSha)) return;
            var approved = r.Status == AgentMergeRequest.StatusEnum.Merged;
            _store.Exclusive(r.ProjectPath, () => DeliveryLedger.Decide(_store.Root(r.ProjectPath), new DeliveryDecision
            {
                Branch = r.PublishedBranch, Commit = r.HeadSha, Outcome = approved ? DeliveryDecision.Approved : DeliveryDecision.Rejected,
                Note = r.Note, By = by, At = r.DecidedAt ?? DateTime.UtcNow,
            }));
            Publish(r.ProjectPath, $"consegna di {r.AgentName} {(approved ? "autorizzata" : "rifiutata")}");
        }

        private void Publish(string projectPath, string message)
        {
            var problem = _store.Exclusive(projectPath, () =>
                Directory.Exists(Path.Combine(_store.Root(projectPath), DeliveryLedger.Folder.Replace('/', Path.DirectorySeparatorChar)))
                    ? _store.PublishPath(projectPath, DeliveryLedger.Folder, message) : null);
            if (problem == null) _bell.Ring(projectPath, "consegne");
            else _logger.LogWarning("[Consegne] {Project}: «{Message}» non è arrivata su origin, si riprova al prossimo controllo: {Why}", projectPath, message, problem);
        }

        // ---- allineare ----

        private async Task Align(string projectPath, BranchDeliveries branch)
        {
            var card = branch.Last;
            if (card == null) return;
            var local = Requests(projectPath).FirstOrDefault(r => string.Equals(r.PublishedBranch, branch.Branch, StringComparison.OrdinalIgnoreCase));
            if (local != null && _workflow.IsRoundDelivery(local)) return;
            var pending = local?.Status == AgentMergeRequest.StatusEnum.Pending;

            // Chi ha deciso ha visto il commit scritto nella decisione: vale per quello e per ciò che contiene.
            var about = branch.Decisions.Where(d => Covers(projectPath, d.Commit, card.Commit)).ToList();
            // Il lavoro autorizzato è già nel ramo di destinazione: un rifiuto arrivato insieme non lo toglie (D5).
            var decision = about.FirstOrDefault(d => d.Outcome == DeliveryDecision.Approved) ?? about.LastOrDefault();
            if (decision != null)
            {
                if (local == null) return;
                var status = decision.Outcome == DeliveryDecision.Approved ? AgentMergeRequest.StatusEnum.Merged : AgentMergeRequest.StatusEnum.Rejected;
                var concerned = local.HeadSha == card.Commit || Covers(projectPath, decision.Commit, local.HeadSha);
                var overruled = local.Status == AgentMergeRequest.StatusEnum.Rejected && status == AgentMergeRequest.StatusEnum.Merged;
                if (!concerned || (!pending && !overruled)) return;
                Close(local, status, decision.By, decision.Note);
                // Lo si dice a chi l'ha lanciata, e a chi l'aveva rifiutata mentre un altro la autorizzava.
                if ((local.LaunchedBy == null || overruled) && !Same(decision.By, Me(projectPath))) Tell(local, decision, overruled);
                return;
            }

            // Decisa qui, ma la decisione non è mai arrivata nel registro (origin irraggiungibile, o decisa durante la pubblicazione).
            if (local?.DecidedBy != null && local.HeadSha == card.Commit
                && local.Status is AgentMergeRequest.StatusEnum.Merged or AgentMergeRequest.StatusEnum.Rejected)
            {
                WriteDecision(local);
                return;
            }

            if (AlreadyIn(projectPath, card))
            {
                if (pending && Covers(projectPath, card.Commit, local.HeadSha)) Close(local, AgentMergeRequest.StatusEnum.Merged, null, null);
                return;
            }

            // Da decidere. Già in posta (questa versione, o una corretta dopo): niente da fare. Una mia segue il suo ramo da sola.
            if (local != null && (pending ? local.LaunchedBy == null || Covers(projectPath, local.HeadSha, card.Commit) : local.HeadSha == card.Commit)) return;
            await Adopt(projectPath, card);
        }

        /// <summary>La consegna di un collega entra nella posta di questo computer, se questa persona la può decidere.</summary>
        private async Task Adopt(string projectPath, DeliveryCard card)
        {
            var candidate = new AgentMergeRequest { ProjectPath = projectPath, AgentName = card.Agent, PublishedBranch = card.Branch, RunId = card.Run, LaunchedBy = card.By };
            if (CannotDecide(candidate) != null) return;
            var (head, files) = Fetch(projectPath, card.Branch) && Fetch(projectPath, card.Base)
                ? await _worktree.PublishedStateAsync(projectPath, card.Branch, card.Base) : (null, null);
            if (head == null)
            {
                if (_told.TryAdd($"{projectPath}|{card.Id}", 0))
                    _logger.LogWarning("[Consegne] {Project}: la consegna di '{Agent}' è su '{Branch}' verso '{Base}', che su origin non si trovano", projectPath, card.Agent, card.Branch, card.Base);
                return;
            }
            using var scope = _scopeFactory.CreateScope();
            var opened = scope.ServiceProvider.GetRequiredService<IAgentMergeRequestService>().Open(projectPath, card.Agent, card.Branch, "origin/" + card.Branch,
                head, files, card.Run, baseBranch: card.Base, launchedBy: card.By);
            _logger.LogInformation("[Consegne] {Project}: la consegna di '{Agent}' lanciato da {By} si può decidere da qui", projectPath, card.Agent, card.By);
            await _hub.Clients.All.SendAsync("agentMergeRequested", new
            {
                projectPath, agentName = card.Agent, branch = card.Branch, files = files.Count, requestId = opened.Id, runId = card.Run, launchedBy = card.By,
            });
        }

        private void Close(AgentMergeRequest request, string status, string by, string note)
        {
            using (var scope = _scopeFactory.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<IUserSettingsDB>();
                db.Clear();
                db.BeginTransaction();
                try
                {
                    var dal = db.GetDal<AgentMergeRequest>();
                    var r = dal.GetList().First(x => x.Id == request.Id);
                    r.Status = status;
                    r.DecidedAt = DateTime.UtcNow;
                    r.DecidedBy = by;
                    r.Note = note;
                    dal.Save(r);
                    db.Commit();
                }
                catch { db.Rollback(); throw; }
            }
            _logger.LogInformation("[Consegne] {Project}: la consegna di '{Agent}' è chiusa ({Status}, {By})", request.ProjectPath, request.AgentName, status, by ?? "unita fuori da MdExplorer");
            _ = _hub.Clients.All.SendAsync("agentMergeClosed", new { projectPath = request.ProjectPath, requestId = request.Id });
        }

        private void Tell(AgentMergeRequest request, DeliveryDecision decision, bool overruled)
        {
            var body = decision.Outcome == DeliveryDecision.Rejected
                ? UiText.Say($"Consegna rifiutata da {decision.By}: {decision.Note}", $"Delivery rejected by {decision.By}: {decision.Note}")
                : overruled
                    ? UiText.Say($"Consegna autorizzata da {decision.By} prima del rifiuto: il lavoro è nel progetto.", $"Delivery approved by {decision.By} before the rejection: the work is in the project.")
                    : UiText.Say($"Consegna autorizzata da {decision.By}: il lavoro è nel progetto.", $"Delivery approved by {decision.By}: the work is in the project.");
            var sent = _mailbox.Enqueue(new EnqueueRequest
            {
                ProjectPath = request.ProjectPath, FromAgent = request.AgentName, ToAgent = ConversationHopGuard.UserRecipient, Body = body,
            });
            if (!sent.Accepted) _logger.LogWarning("[Consegne] avviso per la consegna di '{Agent}' non accettato: {Why}", request.AgentName, sent.RejectionReason);
        }

        // ---- git e database ----

        /// <summary>Si condivide dove ci sono dei colleghi: città accesa, repository git, un origin.</summary>
        private bool Shares(string projectPath)
            => _metadata.GetAgentCity(projectPath)?.Enabled == true && _store.IsAvailable(projectPath)
               && GitCli.Run(projectPath, "remote", "get-url", "origin").Code == 0;

        private bool AlreadyIn(string projectPath, DeliveryCard card)
        {
            var key = projectPath + "|" + card.Base;
            var now = DateTime.UtcNow;
            if (!_nextBaseCheck.TryGetValue(key, out var next) || now >= next)
            {
                _nextBaseCheck[key] = now + BaseCheck;
                Fetch(projectPath, card.Base);
            }
            return Contains(projectPath, "refs/remotes/origin/" + card.Base, card.Commit);
        }

        /// <summary><paramref name="newer"/> è <paramref name="older"/>, o lo contiene. Un commit che qui non c'è vale solo per sé stesso.</summary>
        private static bool Covers(string projectPath, string newer, string older)
            => !string.IsNullOrWhiteSpace(newer) && !string.IsNullOrWhiteSpace(older)
               && (string.Equals(newer, older, StringComparison.OrdinalIgnoreCase) || Contains(projectPath, newer, older));

        private static bool Contains(string projectPath, string tip, string commit)
            => GitCli.Run(projectPath, "merge-base", "--is-ancestor", commit, tip).Code == 0;

        private static bool Fetch(string projectPath, string branch)
            => GitCli.Run(projectPath, "fetch", "--quiet", "origin", $"+refs/heads/{branch}:refs/remotes/origin/{branch}").Code == 0;

        private List<AgentMergeRequest> Requests(string projectPath)
        {
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<IUserSettingsDB>();
            db.Clear();
            db.BeginTransaction();
            var list = db.GetDal<AgentMergeRequest>().GetList().ToList().Where(r => AgentPathComparer.Equals(r.ProjectPath, projectPath)).ToList();
            db.Commit();
            return list;
        }

        private string Me(string projectPath) => _identity.ResolveEmail(projectPath);
        private static bool Same(string a, string b) => string.Equals(a?.Trim(), b?.Trim(), StringComparison.OrdinalIgnoreCase);
    }
}
