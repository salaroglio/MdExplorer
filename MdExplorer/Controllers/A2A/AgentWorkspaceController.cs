using System;
using System.Linq;
using System.Threading.Tasks;
using MdExplorer.Service;
using MdExplorer.Services.AgentRun;
using MdExplorer.Services.DatabaseManager;
using MdExplorer.Services.FileSystemWatcherManager;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using MdExplorer.Features.Services;

namespace MdExplorer.Controllers.A2A
{
    /// <summary>
    /// Lavorare nella copia di un agente «come dopo un cambio di ramo»: la finestra viene ripuntata sulla sua
    /// scrivania, e da lì albero, indice, ricerca, documenti e modifiche sono quelli della copia.
    /// <para>
    /// Entrare apre la <b>sessione d'intervento</b>: la scrivania resta di chi è entrato e l'agente va in coda,
    /// così nessun turno la ripulisce mentre una persona ci lavora. Uscire pretende che non resti niente di non
    /// salvato: chi esce autorizza commit e pubblicazione in un gesto solo, oppure resta dentro.
    /// </para>
    /// <para>Il progetto resta lo stesso per tutto ciò che è della città (posta, registro, fiducia): cambia solo
    /// la cartella su cui lavora <b>questa finestra</b>.</para>
    /// </summary>
    [ApiController]
    [Route("api/AgentWorkspace")]
    [MdExplorer.Services.Git.UserGitOperation]   // N6: il commit automatico di MDE aspetta il suo turno
    public class AgentWorkspaceController : ControllerBase
    {
        private readonly IAgentWorktreeManager _worktree;
        private readonly IAgentWorktreeHoldService _sessions;
        private readonly IDatabaseManager _databaseManager;
        private readonly IFileSystemWatcherManager _watchers;
        private readonly IServiceProvider _services;
        private readonly IWorkingChangesService _changes;
        private readonly MdExplorer.Services.Git.ISafePushService _push;
        private readonly IAgentMergeRequestService _requests;
        private readonly MdExplorer.Services.Git.IRepoSyncService _sync;
        private readonly AgentMessageDispatcher _dispatcher;
        private readonly IAgentWorkflowExecutor _workflow;
        private readonly MdExplorer.Services.MarkDiagram.MarkAgentBriefings _briefings;
        private readonly ILogger<AgentWorkspaceController> _logger;

        public AgentWorkspaceController(
            IAgentWorktreeManager worktree,
            IAgentWorktreeHoldService sessions,
            IDatabaseManager databaseManager,
            IFileSystemWatcherManager watchers,
            IServiceProvider services,
            IWorkingChangesService changes,
            MdExplorer.Services.Git.ISafePushService push,
            IAgentMergeRequestService requests,
            MdExplorer.Services.Git.IRepoSyncService sync,
            AgentMessageDispatcher dispatcher,
            IAgentWorkflowExecutor workflow,
            MdExplorer.Services.MarkDiagram.MarkAgentBriefings briefings,
            ILogger<AgentWorkspaceController> logger)
        {
            _dispatcher = dispatcher;
            _workflow = workflow;
            _briefings = briefings;
            _worktree = worktree;
            _sessions = sessions;
            _databaseManager = databaseManager;
            _watchers = watchers;
            _services = services;
            _changes = changes;
            _push = push;
            _requests = requests;
            _sync = sync;
            _logger = logger;
        }

        /// <summary>Il motivo con cui si apre la sessione entrando: serve solo a chi lo legge.</summary>
        private const string InsideReason = "lavoro nella copia dell'agente";

        /// <summary>
        /// La copia in cui la persona sta lavorando: ogni sessione aperta lo è, con qualunque motivo. Finché si guardava il
        /// motivo, quella aperta da «Ci metto mano» su una consegna non si riconosceva: dopo una ricarica la finestra tornava al
        /// progetto e l'agente restava bloccato (28/12/2026). Più sessioni: l'ultima aperta.
        /// </summary>
        private async Task<WorktreeSlot?> InsideCopyAsync(string projectPath)
            => (await _worktree.ListSlotsAsync(projectPath)).Where(x => x.Held && x.Agent != null)
                .OrderByDescending(x => _sessions.HeldSince(projectPath, x.Agent)).FirstOrDefault();

        /// <summary>
        /// La copia in cui si era entrati e da cui non si è ancora usciti (null = nessuna). La finestra può essere
        /// stata ricaricata: lo stato sta qui, nella sessione d'intervento, e la finestra lo riprende.
        /// </summary>
        [HttpGet("current")]
        public async Task<IActionResult> Current([FromQuery] string projectPath)
        {
            if (string.IsNullOrWhiteSpace(projectPath)) return Ok(new { agent = (string?)null, round = (object?)null });
            var inside = await InsideCopyAsync(projectPath);
            object? round = null;
            if (inside == null && InsideRound.TryGetValue(RoundKey(projectPath), out var roundId))
            {
                try
                {
                    var r = _workflow.RoundToEnter(projectPath, roundId);
                    round = new { roundId = r.RoundId, title = r.Title, branch = r.Branch };
                }
                catch (InvalidOperationException) { InsideRound.TryRemove(RoundKey(projectPath), out _); }
            }
            return Ok(new { agent = inside?.Agent, round });
        }

        public sealed class WorkspaceRequest
        {
            public string? ProjectPath { get; set; }
            public string? AgentName { get; set; }
            public string? ConnectionId { get; set; }
            /// <summary>Chi esce ha visto cosa c'è da salvare e ha detto «committa e pubblica».</summary>
            public bool? Authorized { get; set; }
            public string? CommitMessage { get; set; }
            /// <summary>
            /// Uscita con «Annulla»: niente commit né pubblicazione, la finestra torna al progetto e il lavoro torna in coda
            /// all'agente (come <c>AgentReview/requests/{id}/release?discard=true</c>).
            /// </summary>
            public bool? Discard { get; set; }
            /// <summary>D20: il giro nella cui copia si entra o si salva.</summary>
            public string? RoundId { get; set; }
        }

        /// <summary>
        /// D20: in quale giro lavora ogni finestra (per progetto). Sta qui, nel servizio, come la sessione d'intervento della
        /// copia di un agente: la finestra ricaricata lo riprende.
        /// </summary>
        private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, string> InsideRound = new(StringComparer.Ordinal);

        private static string RoundKey(string projectPath) => System.IO.Path.GetFullPath(projectPath ?? ".").TrimEnd(System.IO.Path.DirectorySeparatorChar);

        /// <summary>Entra nella copia dell'agente: sessione d'intervento aperta, finestra ripuntata.</summary>
        [HttpPost("enter")]
        public async Task<IActionResult> Enter([FromBody] WorkspaceRequest body)
        {
            if (string.IsNullOrWhiteSpace(body?.ProjectPath) || string.IsNullOrWhiteSpace(body.AgentName)
                || string.IsNullOrWhiteSpace(body.ConnectionId))
                return BadRequest(new { error = UiText.Say("projectPath, agentName e connectionId sono obbligatori.", "projectPath, agentName and connectionId are required.") });

            var desk = (await _worktree.ListSlotsAsync(body.ProjectPath)).FirstOrDefault(
                x => string.Equals(x.Agent, body.AgentName, StringComparison.OrdinalIgnoreCase));
            if (desk == null)
                return UnprocessableEntity(new
                {
                    error = UiText.Say(
                        $"'{body.AgentName}' non ha una copia di lavoro in questo momento: la sua scrivania è passata a un " +
                        "altro agente. Il suo lavoro si riapre dalla posta, con «Ci metto mano».",
                        $"'{body.AgentName}' has no working copy right now: its desk has passed to another agent. " +
                        "Its work can be reopened from the mail, with «Take it over»."),
                });
            if (desk.Running && !desk.Held)
                return UnprocessableEntity(new
                {
                    error = UiText.Say($"'{body.AgentName}' sta lavorando adesso: aspetta che finisca, poi entra nella sua copia.", $"'{body.AgentName}' is working right now: wait until it finishes, then enter its copy."),
                });

            // Prima la sessione, poi la finestra: se la sessione fallisse, ci si troverebbe a lavorare in una
            // copia che un agente può ancora ripulire.
            _sessions.Open(body.ProjectPath, body.AgentName, InsideReason);

            try
            {
                ProjectsManager.PointAtWorkingCopy(_services, desk.Path, body.ProjectPath);
                if (_watchers.HasWatcher(body.ConnectionId)) _watchers.UnregisterWatcher(body.ConnectionId); // C2: prima del database
                _databaseManager.RegisterConnection(body.ConnectionId, desk.Path);
                _watchers.RegisterWatcher(body.ConnectionId, desk.Path);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "[Workspace] ingresso nella copia di '{Agent}' fallito.", body.AgentName);
                Back(body);
                _sessions.Close(body.ProjectPath, body.AgentName, discardWork: false);
                return UnprocessableEntity(new { error = UiText.Say($"Non riesco ad aprire la copia di '{body.AgentName}': {ex.Message}", $"I can't open the copy of '{body.AgentName}': {ex.Message}") });
            }

            _logger.LogInformation("[Workspace] la finestra {Connection} lavora nella copia di '{Agent}': {Path}",
                body.ConnectionId, body.AgentName, desk.Path);
            await BriefMarkAsync(body, desk);
            return Ok(new { worktreePath = desk.Path, branch = desk.Branch, slot = desk.Index });
        }

        public sealed class TakeLaunchRequest
        {
            public string? ProjectPath { get; set; }
            public string? Run { get; set; }
        }

        /// <summary>
        /// «Ci metto mano» su un lancio a mano finito senza consegnare file, o in errore (28/12/2026): rimette la sua copia su un posto di
        /// lavoro. Nella copia si entra poi con <c>enter</c>, come per una consegna.
        /// </summary>
        [HttpPost("take-launch")]
        public async Task<IActionResult> TakeLaunch([FromBody] TakeLaunchRequest body, System.Threading.CancellationToken ct)
        {
            if (string.IsNullOrWhiteSpace(body?.ProjectPath) || string.IsNullOrWhiteSpace(body.Run))
                return BadRequest(new { error = UiText.Say("projectPath e run sono obbligatori.", "projectPath and run are required.") });
            try
            {
                var (agent, notice) = await _dispatcher.TakeLaunchAsync(body.ProjectPath, body.Run, InsideReason, ct);
                return Ok(new { agent, notice });
            }
            catch (InvalidOperationException ex)
            {
                _logger.LogWarning("[Workspace] copia del lancio {Run} non riaperta: {Why}", body.Run, ex.Message);
                return UnprocessableEntity(new { error = ex.Message });
            }
        }

        /// <summary>
        /// MarkAgent lavora nella cartella della finestra, quindi adesso nella copia: glielo si dice (02/12/2026), con il
        /// ramo, la scheda dell'agente e il passo del giro di cui si sta rivedendo la consegna. Arriva in testa al prossimo
        /// messaggio dell'utente, come gli altri ragguagli. Senza, lavorava nel posto giusto senza saperlo.
        /// </summary>
        private async Task BriefMarkAsync(WorkspaceRequest body, WorktreeSlot desk)
        {
            try
            {
                var plan = await _dispatcher.PlanCopyRerunAsync(body.ProjectPath, body.AgentName);
                var text = new System.Text.StringBuilder();
                text.Append(UiText.Say(
                    $"L'utente ha premuto «Ci metto mano»: questa finestra, e quindi anche tu, ora lavora nella COPIA DI LAVORO dell'agente «{body.AgentName}» " +
                    $"(cartella {desk.Path}, ramo git {desk.Branch}), non nel progetto {body.ProjectPath}. Ciò che modifichi qui resta su quel ramo ed entra nel " +
                    "progetto solo quando l'utente autorizza la consegna.",
                    $"The user pressed «Take it over»: this window, and so you too, now works in the WORKING COPY of the agent «{body.AgentName}» " +
                    $"(folder {desk.Path}, git branch {desk.Branch}), not in the project {body.ProjectPath}. What you change here stays on that branch and enters the " +
                    "project only when the user approves the delivery."));
                if (plan.CardPath != null)
                    text.Append(UiText.Say($" La scheda dell'agente è {plan.CardPath}: è quella da ritoccare se il suo lavoro non va bene.",
                                           $" The agent's card is {plan.CardPath}: that is the one to adjust if its work is not right."));
                if (plan.RoundId != null)
                {
                    var round = _workflow.Rounds(body.ProjectPath).FirstOrDefault(r => r.Id == plan.RoundId);
                    var step = _workflow.StepLabel(body.ProjectPath, plan.RoundId, plan.StepId) ?? plan.StepId;
                    var values = round == null ? "" : string.Join("; ", round.NamedValues.Select(v => v.Key + " = " + v.Value.Replace("\n", ", ")));
                    text.Append(UiText.Say($" La consegna è dello step «{step}» di un giro di «{round?.Title ?? plan.RoundId}»", $" The delivery belongs to the step «{step}» of a round of «{round?.Title ?? plan.RoundId}»"));
                    if (values.Length > 0) text.Append(UiText.Say($", con questi valori: {values}", $", with these values: {values}"));
                    text.Append('.');
                }
                if (plan.Manual)
                {
                    var given = string.Join("; ", plan.Values.Select(v => v.Key + " = " + v.Value.Replace("\n", ", ")));
                    text.Append(UiText.Say(" L'agente è stato lanciato a mano, fuori da un workflow", " The agent was launched by hand, outside a workflow"));
                    if (given.Length > 0) text.Append(UiText.Say($", con questi valori: {given}", $", with these values: {given}"));
                    if (plan.NothingDelivered) text.Append(UiText.Say(", e non è arrivato a una consegna", ", and it did not get to a delivery"));
                    text.Append('.');
                }
                text.Append(UiText.Say(
                    " Non lanciare tu l'agente: dopo le modifiche, di' all'utente di premere «Riesegui l'agente» nella striscia sopra il documento; " +
                    "l'agente rifà lo stesso incarico con la scheda di questa copia. Poi «Torna al tuo lavoro» e «Autorizza».",
                    " Do not launch the agent yourself: after the changes, tell the user to press «Run the agent again» in the strip above the document; " +
                    "the agent redoes the same assignment with the card of this copy. Then «Back to your work» and «Approve»."));
                _briefings.Add(body.ConnectionId, text.ToString(), 2400);
            }
            catch (Exception ex) { _logger.LogWarning(ex, "[Workspace] ragguaglio a MarkAgent sull'ingresso nella copia non preparato."); }
        }

        /// <summary>Che cosa si rilancerebbe nella copia: il passo, il giro con i suoi valori, e se la scheda chiede altro.</summary>
        [HttpPost("rerun-plan")]
        public async Task<IActionResult> RerunPlan([FromBody] WorkspaceRequest body)
        {
            if (string.IsNullOrWhiteSpace(body?.ProjectPath) || string.IsNullOrWhiteSpace(body.AgentName))
                return BadRequest(new { error = UiText.Say("projectPath e agentName sono obbligatori.", "projectPath and agentName are required.") });
            var plan = await _dispatcher.PlanCopyRerunAsync(body.ProjectPath, body.AgentName);
            var round = plan.RoundId == null ? null : _workflow.Rounds(body.ProjectPath).FirstOrDefault(r => r.Id == plan.RoundId);
            return Ok(new
            {
                whyNot = plan.WhyNot,
                running = plan.Running,
                agent = plan.Agent,
                cardPath = plan.CardPath,
                workflow = round?.Title,
                step = plan.RoundId == null ? null : _workflow.StepLabel(body.ProjectPath, plan.RoundId, plan.StepId) ?? plan.StepId,
                manual = plan.Manual,
                nothingDelivered = plan.NothingDelivered,
                launchedAt = plan.LaunchedAt == null ? (DateTime?)null : DateTime.SpecifyKind(plan.LaunchedAt.Value, DateTimeKind.Utc),
                promptFromCard = plan.PromptFromCard,
                values = (plan.Manual ? plan.Values : round?.NamedValues ?? Array.Empty<System.Collections.Generic.KeyValuePair<string, string>>())
                    .Select(v => new { name = v.Key, value = v.Value }).ToList(),
                cardChanged = plan.CardChanged,
                toolsTrusted = plan.ToolsTrusted,
                toolsNow = plan.ToolsNow,
                // L'incarico che l'agente riceverà, e i parametri nuovi del prompt della copia da dare (04/12/2026).
                assignment = plan.AssignmentText,
                newValues = plan.NewValues.Select(v => new { id = v.Id, label = v.Label }).ToList(),
            });
        }

        public sealed class RerunRequest
        {
            public string? ProjectPath { get; set; }
            public string? AgentName { get; set; }
            public string? ConnectionId { get; set; }
            public string? Note { get; set; }
            public bool AcceptCardChanges { get; set; }
            /// <summary>I valori dei parametri che il prompt della copia ha in più del giro.</summary>
            public System.Collections.Generic.Dictionary<string, string>? Values { get; set; }
        }

        /// <summary>«Riesegui l'agente»: l'agente rifà il suo incarico nella copia, con la scheda della copia.</summary>
        [HttpPost("rerun")]
        public async Task<IActionResult> Rerun([FromBody] RerunRequest body)
        {
            if (string.IsNullOrWhiteSpace(body?.ProjectPath) || string.IsNullOrWhiteSpace(body.AgentName))
                return BadRequest(new { error = UiText.Say("projectPath e agentName sono obbligatori.", "projectPath and agentName are required.") });
            var problem = await _dispatcher.StartCopyRerunAsync(body.ProjectPath, body.AgentName, body.Note, body.AcceptCardChanges, body.Values);
            if (problem != null) return UnprocessableEntity(new { error = problem });
            if (!string.IsNullOrWhiteSpace(body.ConnectionId))
                _briefings.Add(body.ConnectionId, UiText.Say(
                    $"L'utente ha rilanciato l'agente «{body.AgentName}» in questa copia: sta rifacendo il suo incarico con la scheda di adesso. Finché lavora non modificare i file della copia.",
                    $"The user relaunched the agent «{body.AgentName}» in this copy: it is redoing its assignment with the card as it is now. While it works do not change the files of the copy."));
            return Ok(new { started = true });
        }

        /// <summary>Ciò che resta da salvare in una copia: file senza commit e commit non pubblicati, per repository.</summary>
        private sealed class PendingWork
        {
            public System.Collections.Generic.List<RepoChanges> Dirty { get; } = new();
            /// <summary>Submodule con commit da pubblicare (il loro «avanti» è rispetto al loro ramo remoto).</summary>
            public System.Collections.Generic.List<RepoChanges> SubmodulesAhead { get; } = new();
            /// <summary>Commit della copia non ancora sul ramo pubblicato dell'agente.</summary>
            public int RootUnpublished { get; set; }
            public bool Any => Dirty.Count > 0 || SubmodulesAhead.Count > 0 || RootUnpublished > 0;
        }

        private async Task<PendingWork> ReadPendingAsync(string projectPath, string agentName, WorktreeSlot desk)
        {
            var work = new PendingWork();
            var view = await _changes.GetAsync(projectPath, agentName);
            foreach (var r in view?.Repos ?? Array.Empty<RepoChanges>())
            {
                if (r.Uncommitted.Count > 0) work.Dirty.Add(r);
                if (!string.IsNullOrEmpty(r.Path) && r.Ahead > 0) work.SubmodulesAhead.Add(r);
            }
            work.RootUnpublished = await _worktree.UnpublishedCommitsAsync(desk.Path, _requests.PublishedBranchOf(desk.Branch));
            return work;
        }

        private static object Describe(PendingWork work, string agentName)
        {
            string Name(RepoChanges r) => string.IsNullOrEmpty(r.Path) ? agentName : r.Label;
            var unpublished = work.SubmodulesAhead.Select(r => new { repo = r.Path, label = Name(r), commits = r.Ahead }).ToList();
            if (work.RootUnpublished > 0) unpublished.Insert(0, new { repo = "", label = agentName, commits = work.RootUnpublished });
            return new
            {
                uncommitted = work.Dirty.Select(r => new { repo = r.Path, label = Name(r), files = r.Uncommitted.Select(f => f.Path).ToList() }).ToList(),
                unpublished,
            };
        }

        /// <summary>
        /// Cosa c'è da salvare nella copia prima di uscirne: è ciò che la finestra di uscita mostra a chi deve
        /// autorizzare. Il lavoro che l'agente ha già consegnato non conta: è già pubblicato.
        /// </summary>
        [HttpPost("pending")]
        public async Task<IActionResult> Pending([FromBody] WorkspaceRequest body)
        {
            if (string.IsNullOrWhiteSpace(body?.ProjectPath) || string.IsNullOrWhiteSpace(body.AgentName))
                return BadRequest(new { error = UiText.Say("projectPath e agentName sono obbligatori.", "projectPath and agentName are required.") });
            var desk = (await _worktree.ListSlotsAsync(body.ProjectPath)).FirstOrDefault(
                x => string.Equals(x.Agent, body.AgentName, StringComparison.OrdinalIgnoreCase));
            if (desk == null) return Ok(Describe(new PendingWork(), body.AgentName));
            return Ok(Describe(await ReadPendingAsync(body.ProjectPath, body.AgentName, desk), body.AgentName));
        }

        /// <summary>
        /// Torna al progetto. Se nella copia c'è qualcosa da salvare serve l'<b>autorizzazione</b> di chi esce
        /// (<c>authorized</c>, con il messaggio del commit): allora il servizio committa, pubblica sul ramo
        /// dell'agente, aggiorna la richiesta di approvazione, e solo dopo riporta la finestra sul progetto. Senza
        /// autorizzazione risponde 409 con ciò che resta da salvare; se commit o pubblicazione non riescono si
        /// resta dentro, con il motivo.
        /// </summary>
        [HttpPost("leave")]
        public async Task<IActionResult> Leave([FromBody] WorkspaceRequest body)
        {
            if (string.IsNullOrWhiteSpace(body?.ProjectPath) || string.IsNullOrWhiteSpace(body.AgentName)
                || string.IsNullOrWhiteSpace(body.ConnectionId))
                return BadRequest(new { error = UiText.Say("projectPath, agentName e connectionId sono obbligatori.", "projectPath, agentName and connectionId are required.") });

            var published = new System.Collections.Generic.List<string>();
            var committed = new System.Collections.Generic.List<string>();
            string notice = null;
            var desk = (await _worktree.ListSlotsAsync(body.ProjectPath)).FirstOrDefault(
                x => string.Equals(x.Agent, body.AgentName, StringComparison.OrdinalIgnoreCase));
            if (_dispatcher.IsRerunningInCopy(body.ProjectPath, body.AgentName))
                return Conflict(new { error = UiText.Say($"'{body.AgentName}' sta rilavorando in questa copia: aspetta che finisca, poi esci.", $"'{body.AgentName}' is reworking in this copy: wait until it finishes, then leave.") });
            if (desk != null && body.Discard != true)
            {
                var work = await ReadPendingAsync(body.ProjectPath, body.AgentName, desk);
                string Name(RepoChanges r) => string.IsNullOrEmpty(r.Path) ? body.AgentName : r.Label;

                if (work.Any && body.Authorized != true)
                    return Conflict(new
                    {
                        error = UiText.Say($"Nella copia di '{body.AgentName}' c'è lavoro da salvare: serve la tua autorizzazione per farne il commit e pubblicarlo.", $"There is unsaved work in the copy of '{body.AgentName}': your authorization is needed to commit and publish it."),
                        needsAuthorization = true,
                        pending = Describe(work, body.AgentName),
                    });

                if (work.Dirty.Count > 0 && string.IsNullOrWhiteSpace(body.CommitMessage))
                    return Conflict(new { error = UiText.Say("Manca il messaggio del commit.", "The commit message is missing.") });

                // Prima i submodule, poi chi li contiene: il commit del padre registra la loro nuova versione.
                foreach (var repo in work.Dirty.OrderByDescending(r => r.Depth))
                {
                    var dir = string.IsNullOrEmpty(repo.Path)
                        ? desk.Path
                        : System.IO.Path.Combine(desk.Path, repo.Path.Replace('/', System.IO.Path.DirectorySeparatorChar));
                    var problem = await _worktree.CommitAllAsync(dir, body.CommitMessage);
                    if (problem != null)
                        return Conflict(new { error = UiText.Say($"Non riesco a fare il commit in '{Name(repo)}': {problem}. Resti nella copia.", $"I can't commit in '{Name(repo)}': {problem}. You stay in the copy.") });
                    committed.Add(Name(repo));
                }

                // Niente deve restare fuori da un commit: se resta, non si esce.
                var left = await _worktree.UncommittedAsync(desk.Path);
                if (left.Count > 0)
                    return Conflict(new
                    {
                        error = UiText.Say($"Dopo il commit nella copia di '{body.AgentName}' restano {left.Count} file senza commit. Resti nella copia.", $"After the commit in the copy of '{body.AgentName}', {left.Count} files are still uncommitted. You stay in the copy."),
                        uncommitted = left,
                    });

                // Committato non basta: è il ramo pubblicato che l'approvazione fonde e che un collega vede.
                work = await ReadPendingAsync(body.ProjectPath, body.AgentName, desk);
                foreach (var repo in work.SubmodulesAhead.OrderByDescending(r => r.Depth))
                {
                    var pushed = await _sync.PushAsync(body.ProjectPath, body.AgentName, repo.Path);
                    if (!pushed.Success)
                        return Conflict(new { error = NotPublished(body.AgentName, Name(repo), pushed.Refused ?? pushed.Message) });
                    published.Add(Name(repo));
                }

                if (work.RootUnpublished > 0)
                {
                    var missingTarget = await _worktree.TargetMissingOnOriginAsync(desk.Path, desk.Branch);
                    if (missingTarget != null)
                        notice = UiText.Say(
                            $"Il ramo di destinazione '{missingTarget}' non è più su origin: il lavoro è pubblicato su '{desk.Branch}', senza richiesta di approvazione.",
                            $"The target branch '{missingTarget}' is no longer on origin: the work is published on '{desk.Branch}', without an approval request.");
                    // Sul ramo che l'agente aveva pubblicato: la richiesta di approvazione resta una, e ora parla
                    // anche di ciò che la persona ha corretto.
                    var problem = await _requests.PublishCopyAsync(body.ProjectPath, body.AgentName, desk.Path, desk.Branch);
                    if (problem != null)
                        return Conflict(new { error = NotPublished(body.AgentName, body.AgentName, problem) });
                    published.Insert(0, body.AgentName);
                }
            }

            Back(body);
            var closed = _sessions.Close(body.ProjectPath, body.AgentName, discardWork: body.Discard == true);
            _logger.LogInformation("[Workspace] la finestra {Connection} torna al progetto {Path}.", body.ConnectionId, body.ProjectPath);
            _briefings.Add(body.ConnectionId, UiText.Say(
                $"L'utente è uscito dalla copia di lavoro dell'agente «{body.AgentName}»: questa finestra, e quindi anche tu, lavora di nuovo nel progetto {body.ProjectPath}, sul suo ramo."
                + (notice != null ? " " + notice : published.Count > 0 ? " Le correzioni fatte nella copia sono pubblicate sul ramo dell'agente e aspettano l'autorizzazione dell'utente." : ""),
                $"The user left the working copy of the agent «{body.AgentName}»: this window, and so you too, works again in the project {body.ProjectPath}, on its branch."
                + (notice != null ? " " + notice : published.Count > 0 ? " The corrections made in the copy are published on the agent's branch and wait for the user's approval." : "")));
            return Ok(new { closed.Closed, closed.Message, committed, published, notice });
        }

        private static string NotPublished(string agentName, string what, string why)
            => UiText.Say(
                $"Il lavoro nella copia di '{agentName}' ha il commit ma non riesco a pubblicarlo ('{what}': {why}). " +
                "Resti nella copia: riprova quando il problema è risolto.",
                $"The work in the copy of '{agentName}' is committed but I can't publish it ('{what}': {why}). " +
                "You stay in the copy: try again once the problem is solved.");

        /// <summary>
        /// Prima che un agente parta: che cosa, nella cartella della persona, l'agente NON vedrebbe. La sua copia
        /// nasce da <c>origin</c>, quindi i file senza commit e i commit non pubblicati restano fuori.
        /// </summary>
        [HttpPost("project-pending")]
        public async Task<IActionResult> ProjectPending([FromBody] WorkspaceRequest body)
        {
            if (string.IsNullOrWhiteSpace(body?.ProjectPath))
                return BadRequest(new { error = UiText.Say("projectPath è obbligatorio.", "projectPath is required.") });
            var folder = StartFolder(body);
            // Un giro con la sua copia, che su questo computer non c'è: nessun lavoro del giro può essere rimasto fuori.
            if (!System.IO.Directory.Exists(folder))
                return Ok(new { uncommitted = Array.Empty<object>(), unpublished = Array.Empty<object>() });
            return await FolderPendingAsync(folder);
        }

        public sealed class LaunchCheckRequest
        {
            public string? ProjectPath { get; set; }
            public string? AgentFilePath { get; set; }
            public string? AgentName { get; set; }
            public string? RoundId { get; set; }
            /// <summary>Lancio a mano dalla finestra; altrimenti è uno step o una risposta dalla posta.</summary>
            public bool Manual { get; set; }
            /// <summary>false = l'agente lavora nella cartella del progetto e vede tutto.</summary>
            public bool Isolated { get; set; } = true;
            public string? Prompt { get; set; }
            public System.Collections.Generic.Dictionary<string, string>? ParameterValues { get; set; }
            public string? Engine { get; set; }
        }

        /// <summary>I controlli di Brigitte prima del lancio: gli ostacoli, vuoto = si può partire.</summary>
        [HttpPost("launch-check")]
        public async Task<IActionResult> LaunchCheck([FromBody] LaunchCheckRequest body, [FromServices] IAgentLaunchCheck check, System.Threading.CancellationToken ct)
        {
            if (string.IsNullOrWhiteSpace(body?.ProjectPath) || !System.IO.Directory.Exists(body.ProjectPath))
                return BadRequest(new { error = UiText.Say("projectPath è obbligatorio.", "projectPath is required.") });
            var problems = await check.CheckAsync(new AgentLaunchPlan(body.ProjectPath, body.AgentFilePath, body.AgentName, body.Isolated, body.Manual,
                body.RoundId, body.Prompt, body.ParameterValues, body.Engine), ct);
            if (problems.Count > 0)
                _logger.LogInformation("[LaunchCheck] ostacoli prima del lancio: {Codes}", string.Join(", ", problems.Select(p => p.Code)));
            return Ok(new { problems = problems.Select(p => new { code = p.Code, stops = p.Stops, text = p.Text }) });
        }

        /// <summary>
        /// Dove sta il lavoro che l'agente non vedrebbe. Per un passo di un giro con il suo ramo (D20) è la copia del giro: l'agente
        /// parte dal ramo del giro, e quello che c'è di non salvato nella cartella del progetto il giro non lo vede comunque.
        /// Per tutto il resto la cartella del progetto.
        /// </summary>
        private string StartFolder(WorkspaceRequest body)
            => string.IsNullOrWhiteSpace(body.RoundId) ? body.ProjectPath : _workflow.RoundWorkFolder(body.ProjectPath, body.RoundId);

        private async Task<IActionResult> FolderPendingAsync(string folder)
        {
            var view = await _changes.GetAsync(folder, null);
            if (view?.Problem != null || view?.NotAGitRepository == true)
                return Ok(new { uncommitted = Array.Empty<object>(), unpublished = Array.Empty<object>() });
            var repos = view?.Repos ?? Array.Empty<RepoChanges>();
            string Name(RepoChanges r) => string.IsNullOrEmpty(r.Path) ? "progetto" : r.Label;
            return Ok(new
            {
                uncommitted = repos.Where(r => r.Uncommitted.Count > 0)
                    .Select(r => new { repo = r.Path, label = Name(r), files = r.Uncommitted.Select(f => f.Path).ToList() }).ToList(),
                unpublished = repos.Where(r => r.Ahead > 0)
                    .Select(r => new { repo = r.Path, label = Name(r), commits = r.Ahead }).ToList(),
            });
        }

        /// <summary>
        /// La persona ha scelto di salvare prima di far partire l'agente: commit di ciò che è cambiato (i submodule
        /// prima, poi chi li contiene) e pubblicazione di tutto. Se qualcosa non riesce lo si dice, e l'agente non parte.
        /// </summary>
        [HttpPost("project-save")]
        public async Task<IActionResult> ProjectSave([FromBody] WorkspaceRequest body)
        {
            if (string.IsNullOrWhiteSpace(body?.ProjectPath))
                return BadRequest(new { error = UiText.Say("projectPath è obbligatorio.", "projectPath is required.") });
            var folder = StartFolder(body);
            if (!System.IO.Directory.Exists(folder))
                return UnprocessableEntity(new { error = UiText.Say("Su questo computer la copia del giro non c'è: non c'è niente da salvare per il giro.",
                                                                    "This computer does not have the round copy: there is nothing to save for the round.") });
            return await SaveFolderAsync(folder, body.CommitMessage, UiText.Say("L'agente non è partito.", "The agent did not start."));
        }

        /// <summary>Commit di ciò che è cambiato in <paramref name="folder"/> (submodule prima) e pubblicazione; <paramref name="stopped"/> chiude ogni rifiuto.</summary>
        private async Task<IActionResult> SaveFolderAsync(string folder, string? commitMessage, string stopped)
        {
            var body = new WorkspaceRequest { ProjectPath = folder, CommitMessage = commitMessage };
            var view = await _changes.GetAsync(body.ProjectPath, null);
            var dirty = (view?.Repos ?? Array.Empty<RepoChanges>()).Where(r => r.Uncommitted.Count > 0).ToList();
            if (dirty.Count > 0 && string.IsNullOrWhiteSpace(body.CommitMessage))
                return Conflict(new { error = UiText.Say("Manca il messaggio del commit.", "The commit message is missing.") });

            foreach (var repo in dirty.OrderByDescending(r => r.Depth))
            {
                var dir = string.IsNullOrEmpty(repo.Path)
                    ? body.ProjectPath
                    : System.IO.Path.Combine(body.ProjectPath, repo.Path.Replace('/', System.IO.Path.DirectorySeparatorChar));
                var problem = await _worktree.CommitAllAsync(dir, body.CommitMessage);
                if (problem != null)
                    return Conflict(new { error = UiText.Say(
                        $"Non riesco a fare il commit in '{(string.IsNullOrEmpty(repo.Path) ? "progetto" : repo.Label)}': {problem}. {stopped}",
                        $"I can't commit in '{(string.IsNullOrEmpty(repo.Path) ? "project" : repo.Label)}': {problem}. {stopped}") });
            }

            // origin può essere più avanti della cartella: è la condizione normale durante un giro, perché ogni
            // «Autorizza» pubblica senza passare di qui. Prima si scarica ciò che manca, poi si pubblica; se lo
            // scaricamento non riesce (un conflitto) lo si dice, e l'agente non parte.
            view = await _changes.GetAsync(body.ProjectPath, null);
            if ((view?.Repos ?? Array.Empty<RepoChanges>()).Any(r => r.Behind > 0))
            {
                var pulled = await _sync.PullAllAsync(body.ProjectPath);
                if (!pulled.Success)
                    return Conflict(new
                    {
                        error = UiText.Say(
                            "Committato, ma su origin c'è lavoro che non riesco a scaricare nella tua cartella: " +
                            $"{pulled.Refused ?? pulled.Message} {stopped}",
                            "Committed, but origin has work I can't download into your folder: " +
                            $"{pulled.Refused ?? pulled.Message} {stopped}"),
                    });
            }

            var pushed = await _push.PushEverythingAsync(body.ProjectPath, null);
            if (pushed.Refused != null)
                return Conflict(new { error = UiText.Say($"Committato, ma non pubblicato: {pushed.Refused} {stopped}", $"Committed, but not published: {pushed.Refused} {stopped}") });
            if (!pushed.Success)
                return Conflict(new { error = UiText.Say($"Commit fatto, ma la pubblicazione si è interrotta: controlla il pannello «in attesa di push». {stopped}", $"Committed, but publishing was interrupted: check the «to push» panel. {stopped}") });
            return Ok(new { saved = true });
        }

        // ---- D20: la copia del giro ----

        /// <summary>
        /// Entra nella copia del giro (la crea, se su questo computer non c'è): la finestra la punta come la copia di un agente.
        /// Da dentro la copia di un agente non si entra: prima se ne esce, con il suo salvataggio.
        /// </summary>
        [HttpPost("round-enter")]
        public async Task<IActionResult> RoundEnter([FromBody] WorkspaceRequest body)
        {
            if (string.IsNullOrWhiteSpace(body?.ProjectPath) || string.IsNullOrWhiteSpace(body.RoundId) || string.IsNullOrWhiteSpace(body.ConnectionId))
                return BadRequest(new { error = UiText.Say("projectPath, roundId e connectionId sono obbligatori.", "projectPath, roundId and connectionId are required.") });
            var agentCopy = await InsideCopyAsync(body.ProjectPath);
            if (agentCopy != null)
                return Conflict(new { error = UiText.Say($"Sei nella copia di '{agentCopy.Agent}': esci prima da lì («Torna al mio lavoro»), poi entra nel giro.",
                                                         $"You are in the copy of '{agentCopy.Agent}': leave it first («Back to my work»), then enter the round.") });
            RoundCopy copy;
            try
            {
                _workflow.SweepRoundCopies(body.ProjectPath);
                copy = _workflow.EnsureRoundCopy(body.ProjectPath, body.RoundId);
            }
            catch (InvalidOperationException ex) { return UnprocessableEntity(new { error = ex.Message }); }

            try
            {
                ProjectsManager.PointAtWorkingCopy(_services, copy.Path, body.ProjectPath);
                if (_watchers.HasWatcher(body.ConnectionId)) _watchers.UnregisterWatcher(body.ConnectionId); // C2: prima del database
                _databaseManager.RegisterConnection(body.ConnectionId, copy.Path);
                _watchers.RegisterWatcher(body.ConnectionId, copy.Path);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "[Workspace] ingresso nella copia del giro {Round} fallito.", body.RoundId);
                Back(body);
                return UnprocessableEntity(new { error = UiText.Say($"Non riesco ad aprire la copia del giro: {ex.Message}", $"I can't open the round copy: {ex.Message}") });
            }
            InsideRound[RoundKey(body.ProjectPath)] = copy.RoundId;
            _logger.LogInformation("[Workspace] la finestra {Connection} lavora nella copia del giro {Round}: {Path}", body.ConnectionId, copy.RoundId, copy.Path);
            _briefings.Add(body.ConnectionId, UiText.Say(
                $"L'utente è entrato nella COPIA DEL GIRO «{copy.Title}» ({copy.RoundId}): questa finestra, e quindi anche tu, ora lavora nella cartella {copy.Path}, " +
                $"sul ramo git {copy.Branch}, non nel progetto {body.ProjectPath}. Ciò che si scrive qui entra nel giro quando l'utente chiude il suo step " +
                "(MDE gli mostra che cosa entra e chiede l'autorizzazione): non fare commit né pubblicazioni tu.",
                $"The user entered the ROUND COPY «{copy.Title}» ({copy.RoundId}): this window, and so you too, now works in the folder {copy.Path}, " +
                $"on the git branch {copy.Branch}, not in the project {body.ProjectPath}. What is written here enters the round when the user closes their step " +
                "(MDE shows them what enters and asks for approval): do not commit or publish yourself."), 1200);
            return Ok(new { roundId = copy.RoundId, title = copy.Title, branch = copy.Branch, path = copy.Path });
        }

        /// <summary>
        /// Torna al progetto dalla copia del giro. La copia resta com'è, con il lavoro non salvato: la persona la ritrova quando
        /// rientra, e il giro la vede quando lei chiude il suo passo.
        /// </summary>
        [HttpPost("round-leave")]
        public IActionResult RoundLeave([FromBody] WorkspaceRequest body)
        {
            if (string.IsNullOrWhiteSpace(body?.ProjectPath) || string.IsNullOrWhiteSpace(body.ConnectionId))
                return BadRequest(new { error = UiText.Say("projectPath e connectionId sono obbligatori.", "projectPath and connectionId are required.") });
            InsideRound.TryRemove(RoundKey(body.ProjectPath), out var roundId);
            Back(body);
            _logger.LogInformation("[Workspace] la finestra {Connection} torna al progetto {Path} dalla copia del giro {Round}.", body.ConnectionId, body.ProjectPath, roundId);
            _briefings.Add(body.ConnectionId, UiText.Say(
                $"L'utente è uscito dalla copia del giro: questa finestra, e quindi anche tu, lavora di nuovo nel progetto {body.ProjectPath}, sul suo ramo.",
                $"The user left the round copy: this window, and so you too, works again in the project {body.ProjectPath}, on its branch."));
            return Ok(new { left = roundId });
        }

        /// <summary>Che cosa, nella copia del giro, non è salvato né pubblicato: la finestra di chiusura del passo lo mostra.</summary>
        [HttpPost("round-pending")]
        public async Task<IActionResult> RoundPending([FromBody] WorkspaceRequest body)
        {
            var (folder, problem) = PersonFolder(body);
            return problem ?? await FolderPendingAsync(folder!);
        }

        /// <summary>
        /// La persona ha autorizzato: commit dove scrive per il giro (la copia del giro, o la cartella per un giro senza ramo suo)
        /// e pubblicazione, prima di chiudere il passo.
        /// </summary>
        [HttpPost("round-save")]
        public async Task<IActionResult> RoundSave([FromBody] WorkspaceRequest body)
        {
            var (folder, problem) = PersonFolder(body);
            return problem ?? await SaveFolderAsync(folder!, body!.CommitMessage, UiText.Say("Lo step non è chiuso.", "The step is not closed."));
        }

        /// <summary>Dove la persona scrive per il giro; il rifiuto se non si sa, o se su questo computer la copia del giro non c'è.</summary>
        private (string? Folder, IActionResult? Problem) PersonFolder(WorkspaceRequest? body)
        {
            if (string.IsNullOrWhiteSpace(body?.ProjectPath) || string.IsNullOrWhiteSpace(body.RoundId))
                return (null, BadRequest(new { error = UiText.Say("projectPath e roundId sono obbligatori.", "projectPath and roundId are required.") }));
            var folder = _workflow.RoundWorkFolder(body.ProjectPath, body.RoundId);
            if (!System.IO.Directory.Exists(folder))
                return (null, UnprocessableEntity(new { error = UiText.Say("Su questo computer la copia del giro non c'è ancora: premi «Entra nel giro», scrivi lì, poi chiudi lo step.",
                                                                            "This computer does not have the round copy yet: press «Enter the round», write there, then close the step."), enterRound = true }));
            return (folder, null);
        }

        private void Back(WorkspaceRequest body)
        {
            ProjectsManager.PointAtWorkingCopy(_services, body.ProjectPath, body.ProjectPath);
            if (_watchers.HasWatcher(body.ConnectionId)) _watchers.UnregisterWatcher(body.ConnectionId); // C2: prima del database
            _databaseManager.RegisterConnection(body.ConnectionId, body.ProjectPath);
            _watchers.RegisterWatcher(body.ConnectionId, body.ProjectPath);
        }
    }
}
