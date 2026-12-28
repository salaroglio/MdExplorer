using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Ad.Tools.Dal.Extensions;
using MdExplorer.Abstractions.DB;
using MdExplorer.Abstractions.Entities.UserDB;
using MdExplorer.Features.Agents;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace MdExplorer.Services.AgentRun
{
    /// <summary>Un file toccato dal lavoro dell'agente, come lo vedrà l'umano.</summary>
    public sealed class ChangedFile
    {
        /// <summary><c>added</c> / <c>modified</c> / <c>deleted</c> / <c>renamed</c>.</summary>
        public string Change { get; init; }
        public string Path { get; init; }
    }

    /// <summary>
    /// Le richieste di merge dei deliverable: una «pull request» interna a MDE.
    /// <para>
    /// Il gate meccanico (<see cref="IDeliverableMergeGate"/>) non è stato buttato: resta il
    /// punto dove una CI o un agente-revisore potranno pre-qualificare il lavoro. È cambiato
    /// cosa succede al suo «sì»: prima fondeva, ora <b>propone</b>.
    /// </para>
    /// </summary>
    public interface IAgentMergeRequestService
    {
        /// <summary>
        /// Registra una richiesta per un deliverable pubblicato. Idempotente sul branch: se
        /// l'agente ripubblica la stessa attività, la richiesta esistente si aggiorna invece di
        /// diventare un doppione nell'elenco dell'umano.
        /// </summary>
        /// <param name="runId">Il turno di lavoro che ha prodotto l'artefatto. null = non è un turno a pubblicare
        /// (una persona che corregge): la richiesta resta legata al turno che l'ha aperta.</param>
        /// <param name="launchedBy">Chi ha lanciato l'agente, se la consegna arriva da un altro computer; null = è nata qui.</param>
        AgentMergeRequest Open(string projectPath, string agentName, string publishedBranch,
                               string localBranch, string headSha, IEnumerable<ChangedFile> changed, string runId = null,
                               string triggerMessageId = null, string baseBranch = null, string launchedBy = null);

        /// <summary>Richieste ancora da decidere, più recenti prima.</summary>
        IReadOnlyList<AgentMergeRequest> Pending(string projectPath);

        /// <summary>
        /// Il ramo <b>pubblicato</b> su cui è aperta la richiesta di approvazione di questo ramo locale d'attività
        /// (null = nessuna richiesta in attesa). Il nome locale contiene l'identificativo dell'attività: è unico.
        /// </summary>
        string PublishedBranchOf(string localBranch);

        /// <summary>
        /// Pubblica la testa della copia di un agente dove i colleghi e l'approvazione la cercano: sul ramo della
        /// richiesta in attesa, che viene aggiornata; senza richiesta, come fa l'agente a fine lavoro, aprendone
        /// una. È l'UNICO modo di pubblicare una copia: il nome locale del ramo su origin non esiste, e spingerlo
        /// così com'è creerebbe un secondo ramo che nessuna richiesta guarda. Restituisce null, o il motivo.
        /// </summary>
        Task<string> PublishCopyAsync(string projectPath, string agentName, string deskPath, string localBranch, CancellationToken ct = default);

        AgentMergeRequest Get(Guid id);

        /// <summary>
        /// La richiesta segue il suo ramo: se su origin il ramo pubblicato è a un commit diverso da quello registrato
        /// (un push dalla toolbar dentro la copia, dalla riga di comando, di un collega), la richiesta prende quella
        /// versione e i suoi file. Così la pagina mostra ciò che si fonderebbe, e «Autorizza» fonde ciò che si è visto
        /// (diagnostica ENGM-CE, 21/12/2026: ferma per sempre sulla consegna vecchia). Solo richieste in attesa.
        /// </summary>
        Task<AgentMergeRequest> FollowPublishedAsync(AgentMergeRequest request, CancellationToken ct = default);

        /// <summary>File toccati di una richiesta, decodificati.</summary>
        IReadOnlyList<ChangedFile> FilesOf(AgentMergeRequest request);

        /// <summary>
        /// Autorizza e fonde. L'esito del merge determina lo stato finale. <paramref name="seenCommit"/> è la versione che
        /// la persona ha visto (l'<c>headSha</c> che la pagina ha mostrato): si fonde quella, e solo se è ancora la consegna.
        /// </summary>
        Task<AgentMergeRequest> ApproveAsync(Guid id, string seenCommit, CancellationToken ct = default);

        /// <summary>
        /// Il ramo in cui entra il lavoro di una richiesta (F0 del ramo del workflow, 04/12/2026): quello scritto nella richiesta,
        /// o nel ramo d'attività; per una richiesta nata prima, il ramo predefinito da cui il lavoro partiva.
        /// </summary>
        Task<string> IntoBranchAsync(AgentMergeRequest request, CancellationToken ct = default);

        /// <summary>
        /// Dopo «Autorizza» (D11, 04/12/2026): porta avanti la cartella del progetto se è sul ramo <paramref name="into"/> in cui
        /// il lavoro è appena entrato, solo in avanti e senza toccare le modifiche in corso.
        /// </summary>
        Task<FolderUpdate> BringFolderForwardAsync(AgentMergeRequest request, string into, CancellationToken ct = default);

        /// <summary>
        /// Rifiuta. <b>Non distrugge nulla</b>: il branch resta e il lavoro è ancora lì — da qui
        /// la strada naturale è aprire il worktree e metterci mano.
        /// </summary>
        /// <summary>
        /// Rifiuta, con il motivo (obbligatorio). Rifiutare <b>ferma</b>: niente riparte da solo. Se il lavoro
        /// l'aveva chiesto un altro agente resta «fermo» finché la persona non lo fa ripartire (<see cref="Rework"/>);
        /// se l'aveva chiesto la persona è un ramo chiuso.
        /// </summary>
        AgentMergeRequest Reject(Guid id, string note);

        /// <summary>I lavori rifiutati che qualcuno aspetta e che nessuno sta rifacendo: fermi, in attesa della persona.</summary>
        IReadOnlyList<AgentMergeRequest> Stopped(string projectPath);

        /// <summary>
        /// «Fai ripartire»: l'incarico che aveva prodotto il lavoro rifiutato torna in coda, con il motivo del
        /// rifiuto. È un gesto della persona, che nel frattempo può aver corretto la scheda dell'agente.
        /// </summary>
        AgentMergeRequest Rework(Guid id);

        /// <summary>
        /// Quante volte si può ancora far ripartire questo lavoro rifiutato. Null = nessun limite (il progetto non ha un
        /// workflow); 0 = non si può, e <paramref name="why"/> dice perché (il massimo del ciclo, o nessun ciclo).
        /// </summary>
        int? ReworksLeft(AgentMergeRequest request, out string why);

        /// <summary>Il lavoro di questa richiesta l'aveva chiesto un altro agente: qualcuno lo aspetta.</summary>
        bool SomeoneIsWaitingFor(AgentMergeRequest request);
    }

    public class AgentMergeRequestService : IAgentMergeRequestService
    {
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly IAgentWorktreeManager _worktree;
        private readonly ILogger<AgentMergeRequestService> _logger;

        private readonly IAgentWorkflowExecutor _workflow;
        private readonly IAgentDeliveryShare _share;
        private readonly MdExplorer.Services.Federation.IEffectiveOwnerIdentity _identity;

        public AgentMergeRequestService(
            IServiceScopeFactory scopeFactory,
            IAgentWorktreeManager worktree,
            ILogger<AgentMergeRequestService> logger,
            IAgentWorkflowExecutor workflow,
            IAgentDeliveryShare share,
            MdExplorer.Services.Federation.IEffectiveOwnerIdentity identity)
        {
            _share = share;
            _identity = identity;
            _workflow = workflow;
            _scopeFactory = scopeFactory;
            _worktree = worktree;
            _logger = logger;
        }

        public AgentMergeRequest Open(string projectPath, string agentName, string publishedBranch,
                                      string localBranch, string headSha, IEnumerable<ChangedFile> changed, string runId = null,
                                      string triggerMessageId = null, string baseBranch = null, string launchedBy = null)
        {
            if (string.IsNullOrWhiteSpace(projectPath) || string.IsNullOrWhiteSpace(publishedBranch))
                throw new ArgumentException(MdExplorer.Features.Services.UiText.Say("projectPath e publishedBranch sono obbligatori", "projectPath and publishedBranch are required"));

            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<IUserSettingsDB>();
            db.Clear();
            db.BeginTransaction();
            try
            {
                var dal = db.GetDal<AgentMergeRequest>();

                // Idempotenza sul branch pubblicato: ripubblicare la stessa attività aggiorna la
                // richiesta invece di riempire l'elenco dell'umano di doppioni.
                var existing = dal.GetList().ToList().FirstOrDefault(r =>
                    string.Equals(r.PublishedBranch, publishedBranch, StringComparison.OrdinalIgnoreCase)
                    && AgentPathComparer.Equals(r.ProjectPath, projectPath));

                var isNew = existing == null || !string.Equals(existing.HeadSha, headSha, StringComparison.OrdinalIgnoreCase);
                var request = existing ?? new AgentMergeRequest
                {
                    ProjectPath = projectPath,
                    AgentName = agentName,
                    PublishedBranch = publishedBranch,
                    CreatedAt = DateTime.UtcNow,
                };

                request.LocalBranch = localBranch;
                request.HeadSha = headSha;
                if (!string.IsNullOrWhiteSpace(baseBranch)) request.BaseBranch = baseBranch.Trim();
                request.ChangedFiles = Encode(changed);
                if (!string.IsNullOrWhiteSpace(runId)) request.RunId = runId;
                if (!string.IsNullOrWhiteSpace(runId)) request.TriggerMessageId = triggerMessageId;   // il turno nuovo dice chi l'ha chiesto
                if (launchedBy != null || !string.IsNullOrWhiteSpace(runId)) request.LaunchedBy = launchedBy;   // una correzione non cambia chi ha lanciato
                request.DecidedBy = null;

                if (existing != null)
                {
                    // L'agente ha rilavorato: una richiesta già rifiutata torna in gioco, perché
                    // il contenuto NON è più quello che l'umano aveva bocciato.
                    request.Status = AgentMergeRequest.StatusEnum.Pending;
                    request.DecidedAt = null;
                    request.Note = null;
                }
                else
                {
                    request.Status = AgentMergeRequest.StatusEnum.Pending;
                }

                dal.Save(request);
                db.Commit();

                _logger.LogInformation("[Merge] richiesta {Status} per '{Agent}': {Branch}",
                    existing == null ? "aperta" : "aggiornata", agentName, publishedBranch);
                // Nata o cambiata qui: i colleghi che ne rispondono la trovano nella loro posta.
                if (isNew && request.LaunchedBy == null) _share.Kick(projectPath);
                return request;
            }
            catch
            {
                db.Rollback();
                throw;
            }
        }

        public string PublishedBranchOf(string localBranch)
        {
            if (string.IsNullOrWhiteSpace(localBranch)) return null;
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<IUserSettingsDB>();
            db.Clear();
            db.BeginTransaction();
            var found = db.GetDal<AgentMergeRequest>().GetList().ToList()
                .Where(r => r.Status == AgentMergeRequest.StatusEnum.Pending
                            && string.Equals(r.LocalBranch, localBranch, StringComparison.Ordinal))
                .OrderByDescending(r => r.CreatedAt)
                .FirstOrDefault()?.PublishedBranch;
            db.Commit();
            return found;
        }

        public async Task<string> PublishCopyAsync(
            string projectPath, string agentName, string deskPath, string localBranch, CancellationToken ct = default)
        {
            var published = PublishedBranchOf(localBranch);
            if (published != null)
            {
                var (head, error) = await _worktree.PublishToAsync(deskPath, published, ct);
                if (error != null) return $"'{published}': {error}";
                Open(projectPath, agentName, published, localBranch, head, await _worktree.ChangedFilesAsync(projectPath, agentName, ct));
                return null;
            }

            // Nessuna richiesta in attesa (già decisa, o mai nata). La consegna dell'agente committerebbe a suo
            // nome ciò che trova non committato: qui pubblica una persona, quindi prima deve aver committato lei.
            if ((await _worktree.UncommittedAsync(deskPath, ct)).Count > 0)
                return "ci sono modifiche senza commit: fai il commit prima di pubblicare";
            // Il ramo in cui il lavoro dovrebbe entrare non è più su origin (giro annullato, 18/12/2026): una richiesta
            // verso di lui non si potrebbe approvare. Si pubblica il ramo dell'agente, così il lavoro non si perde, e basta.
            var missing = await _worktree.TargetMissingOnOriginAsync(deskPath, localBranch, ct);
            if (missing != null)
            {
                var (_, pushError) = await _worktree.PublishToAsync(deskPath, localBranch, ct);
                if (pushError != null) return $"'{localBranch}': {pushError}";
                _logger.LogWarning("[MergeRequest] '{Branch}' pubblicato senza richiesta di approvazione: '{Target}' non è su origin", localBranch, missing);
                return null;
            }
            var attempt = await _worktree.TryCommitAndPushBranchAsync(projectPath, agentName, null, ct);
            if (attempt?.Pushed == null) return attempt?.Error ?? "non c'è niente da pubblicare";
            Open(projectPath, agentName, attempt.Pushed.Branch, attempt.Pushed.LocalBranch, attempt.Pushed.HeadSha,
                await _worktree.ChangedFilesAsync(projectPath, agentName, ct), await LaunchOfCopyAsync(projectPath, agentName, ct), baseBranch: attempt.Pushed.Base);
            return null;
        }

        /// <summary>
        /// Il lancio a mano di questa copia, se è nata così: un agente finito senza file non aveva una consegna, e quella che
        /// nasce adesso è sua (28/12/2026). Senza, non si saprebbe più con che valori rieseguirlo.
        /// </summary>
        private async Task<string> LaunchOfCopyAsync(string projectPath, string agentName, CancellationToken ct)
        {
            var run = (await _worktree.ListSlotsAsync(projectPath, ct))
                .FirstOrDefault(x => string.Equals(x.Agent, agentName, StringComparison.OrdinalIgnoreCase))?.Activity;
            if (string.IsNullOrWhiteSpace(run)) return null;
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<IUserSettingsDB>();
            db.Clear();
            db.BeginTransaction();
            var known = db.GetDal<AgentLaunch>().GetList().Where(l => l.RunId == run).ToList().Count > 0;
            db.Commit();
            return known ? run : null;
        }

        public IReadOnlyList<AgentMergeRequest> Pending(string projectPath)
        {
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<IUserSettingsDB>();
            db.Clear();
            db.BeginTransaction();
            var list = db.GetDal<AgentMergeRequest>().GetList().ToList()
                .Where(r => r.Status == AgentMergeRequest.StatusEnum.Pending
                            && AgentPathComparer.Equals(r.ProjectPath, projectPath))
                .OrderByDescending(r => r.CreatedAt)
                .ToList();
            db.Commit();
            return list;
        }

        public AgentMergeRequest Get(Guid id)
        {
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<IUserSettingsDB>();
            db.Clear();
            db.BeginTransaction();
            var r = db.GetDal<AgentMergeRequest>().GetList().FirstOrDefault(x => x.Id == id);
            db.Commit();
            return r;
        }

        public IReadOnlyList<ChangedFile> FilesOf(AgentMergeRequest request) => Decode(request?.ChangedFiles);

        public async Task<AgentMergeRequest> FollowPublishedAsync(AgentMergeRequest request, CancellationToken ct = default)
        {
            if (request == null || request.Status != AgentMergeRequest.StatusEnum.Pending) return request;
            var into = await IntoBranchAsync(request, ct);
            var (head, files) = await _worktree.PublishedStateAsync(request.ProjectPath, request.PublishedBranch, into, ct);
            if (head == null || string.Equals(head, request.HeadSha, StringComparison.OrdinalIgnoreCase)) return request;
            _logger.LogInformation("[Merge] '{Branch}' su origin è a {Head}, la richiesta era a {Old}: la richiesta segue il ramo.",
                request.PublishedBranch, head, request.HeadSha);
            return Open(request.ProjectPath, request.AgentName, request.PublishedBranch, request.LocalBranch, head, files,
                baseBranch: request.BaseBranch);
        }

        public async Task<AgentMergeRequest> ApproveAsync(Guid id, string seenCommit, CancellationToken ct = default)
        {
            var request = Get(id)
                ?? throw new InvalidOperationException(MdExplorer.Features.Services.UiText.Say($"Richiesta di merge {id} inesistente.", $"Merge request {id} does not exist."));

            if (request.Status != AgentMergeRequest.StatusEnum.Pending)
                throw new InvalidOperationException(
                    $"La richiesta è già stata decisa ({request.Status}): non si autorizza due volte.");
            OnlyTheCurrentOwner(request);

            // Si approva una versione, non un ramo: quella che la pagina ha mostrato. Se l'agente ha ripubblicato nel
            // frattempo, la persona non ha visto ciò che approverebbe.
            if (string.IsNullOrWhiteSpace(request.HeadSha))
                throw new InvalidOperationException(MdExplorer.Features.Services.UiText.Say(
                    $"La consegna di '{request.AgentName}' non ha la versione registrata: falla ripubblicare prima di autorizzare.",
                    $"'{request.AgentName}''s delivery has no recorded version: have it republished before approving."));
            if (string.IsNullOrWhiteSpace(seenCommit))
                throw new InvalidOperationException(MdExplorer.Features.Services.UiText.Say(
                    "Manca la versione che hai visto: aggiorna la pagina e autorizza di nuovo.",
                    "The version you saw is missing: reload the page and approve again."));
            if (!string.Equals(seenCommit.Trim(), request.HeadSha, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException(MdExplorer.Features.Services.UiText.Say(
                    $"'{request.AgentName}' ha consegnato una versione nuova da quando hai aperto la pagina: riguardala prima di autorizzare.",
                    $"'{request.AgentName}' delivered a new version since you opened the page: review it before approving."));

            // Il merge è un'operazione LOCALE e vuole il ref locale: il nome pubblicato vive su
            // origin e non ha un ref in casa.
            var into = await IntoBranchAsync(request, ct);
            var merge = await _worktree.MergeDeliverableAsync(
                request.ProjectPath, request.AgentName, request.LocalBranch, request.HeadSha, into, ct);

            // Il ramo è andato oltre la consegna: la richiesta resta da decidere, la persona deve vedere la versione nuova.
            if (merge.Outcome == DeliverableMergeOutcome.Moved)
                throw new InvalidOperationException(MdExplorer.Features.Services.UiText.Say(
                    $"Il lavoro di '{request.AgentName}' è cambiato dopo la consegna che hai visto: non è stato fuso niente. Riguardalo prima di autorizzare.",
                    $"'{request.AgentName}''s work changed after the delivery you saw: nothing was merged. Review it before approving."));

            var merged = merge.Outcome == DeliverableMergeOutcome.Merged;
            return Recorded(Decide(id,
                merged ? AgentMergeRequest.StatusEnum.Merged : AgentMergeRequest.StatusEnum.Failed,
                merged ? null
                       : merge.Outcome == DeliverableMergeOutcome.Conflict
                           ? MdExplorer.Features.Services.UiText.Say($"Il merge è in conflitto con il ramo «{into}»: serve l'intervento manuale.", $"The merge conflicts with the branch «{into}»: manual intervention is needed.")
                           : MdExplorer.Features.Services.UiText.Say("Il merge non è riuscito.", "The merge failed.")), merge.MergeCommit);
        }

        public async Task<FolderUpdate> BringFolderForwardAsync(AgentMergeRequest request, string into, CancellationToken ct = default)
        {
            var folder = await _worktree.FastForwardProjectAsync(request.ProjectPath, into, ct);
            if (folder.SameBranch) return folder;
            // D20: il lavoro di un giro entra nel suo ramo, e la persona lavora nella copia del giro: è quella che va avanti.
            var copy = AgentWorkflowExecutor.RoundCopyOfBranch(request.ProjectPath, into);
            return copy == null ? folder : await _worktree.FastForwardProjectAsync(copy, into, ct);
        }

        public async Task<string> IntoBranchAsync(AgentMergeRequest request, CancellationToken ct = default)
        {
            if (!string.IsNullOrWhiteSpace(request?.BaseBranch)) return request.BaseBranch.Trim();
            var fromBranch = await _worktree.TargetBranchOfAsync(request.ProjectPath, request.LocalBranch, ct);
            if (fromBranch != null) return fromBranch;
            // Una richiesta nata prima del 04/12/2026: il lavoro partiva dal ramo predefinito, e lì entra.
            var def = await _worktree.OriginDefaultAsync(request.ProjectPath, ct);
            return def.StartsWith("origin/", StringComparison.Ordinal) ? def.Substring("origin/".Length) : def;
        }

        public AgentMergeRequest Reject(Guid id, string note)
        {
            if (string.IsNullOrWhiteSpace(note))
                throw new InvalidOperationException(MdExplorer.Features.Services.UiText.Say("Per rifiutare serve il motivo: è ciò che l'agente legge se il lavoro riparte.", "To decline you need a reason: it is what the agent reads if the work restarts."));
            OnlyTheCurrentOwner(Get(id));
            // Rifiutare FERMA. Niente riparte da solo: se la risposta è sballata la causa è spesso nella scheda
            // dell'agente, e ripartire subito rifarebbe lo stesso errore prima che la persona possa correggerla.
            return Recorded(Decide(id, AgentMergeRequest.StatusEnum.Rejected, note.Trim()));
        }

        /// <summary>
        /// Il passo di un giro lo decide solo chi ne risponde adesso: dopo una delega (W17) l'approvazione passa al computer di
        /// chi subentra, e due computer che decidono sullo stesso passo scriverebbero due storie diverse nel registro.
        /// </summary>
        private void OnlyTheCurrentOwner(AgentMergeRequest request)
        {
            var notYours = _workflow?.NotYours(request) ?? _share.CannotDecide(request);
            if (notYours != null) throw new InvalidOperationException(notYours);
        }

        /// <summary>
        /// Una decisione su un artefatto di un giro va nel registro del giro: è ciò che fa andare avanti lo schedulatore.
        /// Un intoppo qui non annulla la decisione (è già presa), ma si vede nel log.
        /// </summary>
        private AgentMergeRequest Recorded(AgentMergeRequest decided, string mergeCommit = null)
        {
            try { _workflow?.OnDecided(decided, mergeCommit); }
            catch (Exception ex) { _logger.LogError(ex, "[Merge] decisione su '{Agent}' non registrata nel giro", decided?.AgentName); }
            if (decided?.Status is AgentMergeRequest.StatusEnum.Merged or AgentMergeRequest.StatusEnum.Rejected)
                try { _share.Decided(decided); }
                catch (Exception ex) { _logger.LogError(ex, "[Merge] decisione su '{Agent}' non condivisa: si riprova al prossimo controllo", decided.AgentName); }
            return decided;
        }

        public bool SomeoneIsWaitingFor(AgentMergeRequest request) => WaitingTrigger(request) != null;

        public IReadOnlyList<AgentMergeRequest> Stopped(string projectPath)
        {
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<IUserSettingsDB>();
            db.Clear();
            db.BeginTransaction();
            var rejected = db.GetDal<AgentMergeRequest>().GetList().ToList()
                .Where(r => r.Status == AgentMergeRequest.StatusEnum.Rejected
                            && !string.IsNullOrEmpty(r.TriggerMessageId)
                            && AgentPathComparer.Equals(r.ProjectPath, projectPath))
                .ToList();
            var messages = db.GetDal<AgentMessage>();
            var stopped = new List<AgentMergeRequest>();
            foreach (var r in rejected)
            {
                if (!Guid.TryParse(r.TriggerMessageId, out var triggerId)) continue;
                var trigger = messages.GetList().FirstOrDefault(m => m.Id == triggerId);
                // Fermo = l'incarico è concluso (nessuno lo sta rifacendo) e l'aveva chiesto un altro agente.
                if (trigger != null && trigger.State == AgentMessage.StateEnum.Processed && !FromThePerson(trigger))
                    stopped.Add(r);
            }
            db.Commit();
            // Un lavoro di un giro rifatto ha un incarico nuovo: il vecchio resta concluso, ma il lavoro non è fermo.
            return stopped.Where(r => _workflow?.IsSuperseded(r) != true)
                .OrderByDescending(r => r.DecidedAt ?? r.CreatedAt).ToList();
        }

        public AgentMergeRequest Rework(Guid id)
        {
            var request = Get(id) ?? throw new InvalidOperationException(MdExplorer.Features.Services.UiText.Say($"Richiesta {id} inesistente.", $"Request {id} does not exist."));
            if (request.Status != AgentMergeRequest.StatusEnum.Rejected)
                throw new InvalidOperationException(MdExplorer.Features.Services.UiText.Say("Si fa ripartire solo un lavoro rifiutato.", "Only declined work can be restarted."));
            OnlyTheCurrentOwner(request);
            // Un passo di un giro lo fa ripartire lo schedulatore: nuovo tentativo nel registro, incarico con il motivo.
            if (_workflow != null && _workflow.TryRework(request))
            {
                _logger.LogInformation("[Merge] lavoro di '{Agent}' fatto ripartire nel suo giro.", request.AgentName);
                return request;
            }
            if (WaitingTrigger(request) == null)
                throw new InvalidOperationException(MdExplorer.Features.Services.UiText.Say(
                    "Questo lavoro non l'aveva chiesto un altro agente: non c'è un incarico da rimettere in coda. Per riprovare, rilancia l'agente.",
                    "No other agent asked for this work: there is no assignment to put back in the queue. To try again, launch the agent again."));
            // Il workflow dice quante volte si rifà: oltre, il lavoro resta fermo. Lo decide il servizio, non il pulsante.
            if (ReworksLeft(request, out var notAgain) == 0)
                throw new InvalidOperationException(notAgain);
            var triggerId = Guid.Parse(request.TriggerMessageId);

            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<IUserSettingsDB>();
            db.Clear();
            db.BeginTransaction();
            try
            {
                var dal = db.GetDal<AgentMessage>();
                var m = dal.GetList().FirstOrDefault(x => x.Id == triggerId)
                    ?? throw new InvalidOperationException(MdExplorer.Features.Services.UiText.Say("L'incarico originale non c'è più: non posso rimetterlo in coda.", "The original assignment is gone: I cannot put it back in the queue."));
                if (m.State != AgentMessage.StateEnum.Processed)
                    throw new InvalidOperationException(MdExplorer.Features.Services.UiText.Say("L'incarico è già in coda o in lavorazione: il lavoro sta ripartendo.", "The assignment is already queued or in progress: the work is restarting."));
                m.State = AgentMessage.StateEnum.Pending;
                m.ProcessedAt = null;
                m.NextAttemptAt = null;
                // Tentativi azzerati: non è un ritentativo dopo un errore, è lo stesso lavoro chiesto di nuovo.
                m.Attempts = 0;
                m.Error = null;
                m.ForcedAt = null;
                m.ReworkNote = request.Note;
                dal.Save(m);
                db.Commit();
            }
            catch
            {
                db.Rollback();
                throw;
            }
            _logger.LogInformation("[Merge] lavoro di '{Agent}' fatto ripartire dalla persona: l'incarico {Message} torna in coda con il motivo del rifiuto.",
                request.AgentName, triggerId);
            return request;
        }

        public int? ReworksLeft(AgentMergeRequest request, out string why)
        {
            why = null;
            // Un passo di un giro: lo dice il registro del giro.
            if (_workflow != null)
            {
                var fromRound = _workflow.ReworksLeft(request, out var linked, out why);
                if (linked) return fromRound;
            }
            var trigger = request == null ? null : WaitingTrigger(request);
            if (trigger == null) return null;

            using var scope = _scopeFactory.CreateScope();
            var metadata = scope.ServiceProvider.GetService<MdExplorer.Services.IProjectMetadataService>();
            var workflows = MdExplorer.Features.Agents.Workflow.WorkflowDocument.LoadAll(
                request.ProjectPath, metadata?.GetAgentCity(request.ProjectPath)?.WorkflowDocs, metadata?.GetAgentCity(request.ProjectPath)?.OwnershipDoc, out var problem);
            // Un workflow con errori resta fuori (09/12/2026): conta solo se il passo non è tra quelli che si leggono.
            var isApprovalEarly = string.Equals(trigger.TriggerSource, "approval", StringComparison.OrdinalIgnoreCase);
            if (problem != null && MdExplorer.Features.Agents.Workflow.WorkflowStartPolicy.StepFor(workflows, trigger.FromAgent, trigger.ToAgent, isApprovalEarly).Step == null)
            {
                why = MdExplorer.Features.Services.UiText.Say($"Il workflow del progetto non si legge ({problem}): finché non è corretto non so quante volte si può rifare.", $"The project's workflow cannot be read ({problem}): until it is fixed I do not know how many times the work can be redone.");
                return 0;
            }
            if (workflows.Count == 0) return null;

            var db = scope.ServiceProvider.GetRequiredService<IUserSettingsDB>();
            db.Clear();
            db.BeginTransaction();
            var key = request.TriggerMessageId;
            var rejections = db.GetDal<AgentMergeRequest>().GetList().ToList()
                .Count(r => r.Status == AgentMergeRequest.StatusEnum.Rejected
                            && string.Equals(r.TriggerMessageId, key, StringComparison.OrdinalIgnoreCase));
            db.Commit();

            var isApproval = string.Equals(trigger.TriggerSource, "approval", StringComparison.OrdinalIgnoreCase);
            var found = MdExplorer.Features.Agents.Workflow.WorkflowStartPolicy.StepFor(workflows, trigger.FromAgent, trigger.ToAgent, isApproval);
            return MdExplorer.Features.Agents.Workflow.WorkflowStartPolicy.ReworksLeft(found.Workflow?.Descriptor, found.Step, Math.Max(1, rejections), out why);
        }

        /// <summary>
        /// Il lavoro l'aveva chiesto la persona (nessuno lo aspetta). Un incarico dello schedulatore è accodato «da user» ma è
        /// un passo di un giro: lo aspettano i passi che vengono dopo.
        /// </summary>
        private static bool FromThePerson(AgentMessage m)
            => m.WorkflowRound == null
               && string.Equals(m.FromAgent, MdExplorer.Features.Agents.ConversationHopGuard.UserRecipient, StringComparison.OrdinalIgnoreCase);

        /// <summary>
        /// Il messaggio che ha fatto partire il turno, se viene da un <b>altro agente</b>: allora qualcuno aspetta
        /// questo artefatto. Un lavoro lanciato dalla persona (a mano, o rispondendo a un messaggio) non ha
        /// nessuno in attesa: rifiutato, è un ramo chiuso.
        /// </summary>
        private AgentMessage WaitingTrigger(AgentMergeRequest request)
        {
            if (request == null || !Guid.TryParse(request.TriggerMessageId, out var triggerId)) return null;
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<IUserSettingsDB>();
            db.Clear();
            db.BeginTransaction();
            var trigger = db.GetDal<AgentMessage>().GetList().FirstOrDefault(m => m.Id == triggerId);
            db.Commit();
            return trigger != null && !FromThePerson(trigger) ? trigger : null;
        }

        private AgentMergeRequest Decide(Guid id, string status, string note)
        {
            var me = _identity.ResolveEmail(Get(id)?.ProjectPath);
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<IUserSettingsDB>();
            db.Clear();
            db.BeginTransaction();
            try
            {
                var dal = db.GetDal<AgentMergeRequest>();
                var r = dal.GetList().FirstOrDefault(x => x.Id == id)
                    ?? throw new InvalidOperationException(MdExplorer.Features.Services.UiText.Say($"Richiesta di merge {id} inesistente.", $"Merge request {id} does not exist."));

                r.Status = status;
                r.DecidedAt = DateTime.UtcNow;
                r.Note = note;
                r.DecidedBy = me;
                dal.Save(r);
                db.Commit();

                _logger.LogInformation("[Merge] richiesta di '{Agent}' → {Status} ({Branch})",
                    r.AgentName, status, r.PublishedBranch);
                return r;
            }
            catch
            {
                db.Rollback();
                throw;
            }
        }

        // ---- codifica dei file toccati -------------------------------------
        // Una riga per file, "<stato>\t<percorso>": leggibile a occhio in DB e senza dipendenze
        // da un serializzatore per una struttura così semplice.

        private static string Encode(IEnumerable<ChangedFile> files)
            => string.Join("\n", (files ?? Enumerable.Empty<ChangedFile>())
                .Where(f => !string.IsNullOrWhiteSpace(f?.Path))
                .Select(f => $"{f.Change}\t{f.Path}"));

        private static IReadOnlyList<ChangedFile> Decode(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return Array.Empty<ChangedFile>();
            return raw.Split('\n', StringSplitOptions.RemoveEmptyEntries)
                .Select(line =>
                {
                    var parts = line.Split('\t', 2);
                    return parts.Length == 2
                        ? new ChangedFile { Change = parts[0], Path = parts[1] }
                        : new ChangedFile { Change = "modified", Path = line };
                })
                .ToList();
        }

        /// <summary>Da <c>git diff --name-status</c> alla forma leggibile.</summary>
        public static IReadOnlyList<ChangedFile> ParseNameStatus(string diffOutput)
        {
            if (string.IsNullOrWhiteSpace(diffOutput)) return Array.Empty<ChangedFile>();

            return diffOutput.Split('\n', StringSplitOptions.RemoveEmptyEntries)
                .Select(line => line.Split('\t', StringSplitOptions.RemoveEmptyEntries))
                .Where(p => p.Length >= 2)
                .Select(p => new ChangedFile
                {
                    Change = p[0].Trim().ToUpperInvariant() switch
                    {
                        "A" => "added",
                        "D" => "deleted",
                        var s when s.StartsWith("R") => "renamed",
                        _ => "modified",
                    },
                    // Su un rename git dà due percorsi: interessa la destinazione.
                    Path = p[^1].Trim(),
                })
                .ToList();
        }
    }
}
