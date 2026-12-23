using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MdExplorer.Abstractions.Entities.UserDB;
using MdExplorer.Features.Agents;
using MdExplorer.Services.AgentRun;
using MdExplorer.Utilities;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using MdExplorer.Features.Services;

namespace MdExplorer.Controllers.A2A
{
    /// <summary>
    /// La revisione del lavoro degli agenti: cosa hanno prodotto, e cosa ne fai.
    /// <para>
    /// Tre gesti, non uno: <b>autorizzo</b> (fonde), <b>rifiuto</b> (non distrugge nulla, il
    /// branch resta), <b>ci metto mano</b> (apre il worktree sul filesystem e mette l'agente in
    /// coda). Il terzo è quello che rende il rifiuto qualcosa di più di un "no": senza, un
    /// lavoro bocciato resterebbe in un limbo che nessuno riprende.
    /// </para>
    /// <para>Canale UI: loopback, come gli altri controller della città.</para>
    /// </summary>
    [ApiController]
    [Route("api/AgentReview")]
    public class AgentReviewController : ControllerBase
    {
        private readonly IAgentMergeRequestService _requests;
        private readonly IAgentWorktreeManager _worktree;
        private readonly IAgentWorktreeHoldService _sessions;
        private readonly IAgentApprovalNotifier _notifier;
        private readonly IAgentWorkflowExecutor _workflow;
        private readonly IAgentDeliveryShare _share;
        private readonly ILogger<AgentReviewController> _logger;

        public AgentReviewController(
            IAgentMergeRequestService requests,
            IAgentWorktreeManager worktree,
            IAgentWorktreeHoldService sessions,
            IAgentApprovalNotifier notifier,
            IAgentWorkflowExecutor workflow,
            ILogger<AgentReviewController> logger,
            IAgentDeliveryShare share)
        {
            _share = share;
            _workflow = workflow;
            _requests = requests;
            _worktree = worktree;
            _sessions = sessions;
            _notifier = notifier;
            _logger = logger;
        }

        /// <summary>Richieste in attesa di decisione, con i file toccati già dentro.</summary>
        [HttpGet("requests")]
        public async Task<IActionResult> Pending([FromQuery] string projectPath)
        {
            if (string.IsNullOrWhiteSpace(projectPath))
                return BadRequest(new { error = UiText.Say("projectPath è obbligatorio", "projectPath is required") });

            // Ogni richiesta in attesa segue il suo ramo su origin: la pagina mostra la versione che si fonderebbe.
            var pending = new List<AgentMergeRequest>();
            // Quella di un collega che questa persona non può (più) decidere non è cosa sua: non si mostra.
            foreach (var r in _requests.Pending(projectPath).Where(r => r.LaunchedBy == null || _share.CannotDecide(r) == null)) pending.Add(await _requests.FollowPublishedAsync(r));
            // Da decidere, più i lavori rifiutati che qualcuno aspetta: sono fermi, e a farli ripartire è la persona.
            var list = pending.Concat(_requests.Stopped(projectPath)).Select(r => ToDto(r)).ToList();
            return Ok(new { requests = list });
        }

        /// <summary>
        /// Dove sono i documenti che un messaggio cita: in una consegna ancora da approvare (e di chi), già
        /// nel progetto, oppure da nessuna parte. Serve alla posta per mostrare, sotto un messaggio, gli
        /// artefatti che l'agente dice di aver scritto, e per sapere da dove aprirli.
        /// </summary>
        [HttpPost("artifacts")]
        public async Task<IActionResult> Artifacts([FromBody] ArtifactsRequest body)
        {
            if (string.IsNullOrWhiteSpace(body?.ProjectPath))
                return BadRequest(new { error = UiText.Say("projectPath è obbligatorio", "projectPath is required") });

            var pending = _requests.Pending(body.ProjectPath)
                .Select(r => new { Request = r, Files = _requests.FilesOf(r) })
                .ToList();
            var root = System.IO.Path.GetFullPath(body.ProjectPath);
            var roundBranch = string.IsNullOrWhiteSpace(body.RoundId) ? null : _workflow.RoundBranchOf(body.ProjectPath, body.RoundId);

            var artifacts = new List<object>();
            foreach (var path in (body.Paths ?? new List<string>())
                .Where(p => !string.IsNullOrWhiteSpace(p))
                .Select(p => p.Replace('\\', '/').Trim().TrimStart('/'))
                .Distinct(StringComparer.OrdinalIgnoreCase))
            {
                artifacts.Add(await Locate(path));
            }
            return Ok(new { artifacts });

            async Task<object> Locate(string path)
            {
                {
                    // Prima la consegna dello stesso agente, poi quella di chiunque.
                    var delivery = pending
                        .Where(x => x.Files.Any(f => string.Equals(f.Path, path, StringComparison.OrdinalIgnoreCase)))
                        .OrderByDescending(x => string.Equals(x.Request.AgentName, body.Agent, StringComparison.OrdinalIgnoreCase))
                        .FirstOrDefault();
                    if (delivery != null)
                        return (object)new { path, state = "pending", requestId = delivery.Request.Id, agentName = delivery.Request.AgentName };

                    // Il messaggio è di un giro con il suo ramo (D20): il documento del giro sta lì, nella sua copia o sul ramo
                    // del giro su origin; nel progetto c'è, se c'è, la versione di prima. Si apre entrando nel giro.
                    if (roundBranch != null)
                    {
                        var copy = System.IO.Path.GetFullPath(_workflow.RoundWorkFolder(body.ProjectPath, body.RoundId!));
                        var inCopy = System.IO.Path.GetFullPath(System.IO.Path.Combine(copy, path));
                        if ((inCopy.StartsWith(copy + System.IO.Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) && System.IO.File.Exists(inCopy))
                            || await _worktree.ReadFileAtAsync(root, "origin/" + roundBranch, path) != null)
                            return new { path, state = "inRound", requestId = (Guid?)null, agentName = (string)null, roundId = body.RoundId };
                    }

                    var full = System.IO.Path.GetFullPath(System.IO.Path.Combine(root, path));
                    var inside = full.StartsWith(root + System.IO.Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
                    if (inside && System.IO.File.Exists(full))
                        return new { path, state = "inProject", requestId = (Guid?)null, agentName = (string)null };

                    // Approvato ma non ancora nella cartella: sta sul ramo corrente com'è su origin (lì entra il lavoro
                    // autorizzato, 04/12/2026), e arriva con «Scarica tutto». Dirlo è diverso da «non trovato».
                    var current = await _worktree.CurrentBranchAsync(root);
                    var approved = inside && current != null && await _worktree.ReadFileAtAsync(root, "origin/" + current, path) != null;
                    return new { path, state = approved ? "toPull" : "missing", requestId = (Guid?)null, agentName = (string)null };
                }
            }
        }

        public sealed class ArtifactsRequest
        {
            public string? ProjectPath { get; set; }
            /// <summary>L'agente che ha scritto il messaggio: a parità di percorso vale la sua consegna.</summary>
            public string? Agent { get; set; }
            public List<string>? Paths { get; set; }
            /// <summary>Il giro del messaggio: con un ramo suo, i documenti del giro si cercano lì (D20).</summary>
            public string? RoundId { get; set; }
        }

        /// <summary>
        /// Autorizza: la richiesta viene fusa nel ramo principale e, se la scheda dell'agente lo dichiara
        /// (<c>on_approval_notify</c>), la persona avvisa il collega.
        /// <para>
        /// Con <b>più di un destinatario</b> la persona deve scegliere (<c>notify</c>) oppure dire che non
        /// avvisa nessuno (<c>nobody</c>): senza scelta non si fonde niente e la risposta elenca i candidati.
        /// La scelta si controlla <b>prima</b> del merge, così non resta un lavoro fuso a metà strada.
        /// </para>
        /// </summary>
        [HttpPost("requests/{id}/approve")]
        public async Task<IActionResult> Approve(Guid id, [FromBody] ApproveRequest? body = null)
        {
            try
            {
                var request = _requests.Get(id);
                if (request == null)
                    return UnprocessableEntity(new { error = UiText.Say($"Richiesta di merge {id} inesistente.", $"Merge request {id} does not exist.") });

                if (await DecidedByColleague(request) is { } decided) return Conflict(new { error = decided, code = "already-decided" });
                var candidates = _notifier.CandidatesFor(request.ProjectPath, request.AgentName);
                string recipient = null;

                if (candidates.Count > 0 && body?.Nobody != true)
                {
                    if (!string.IsNullOrWhiteSpace(body?.Notify))
                    {
                        var chosen = candidates.FirstOrDefault(c =>
                            string.Equals(c.Name, body.Notify.Trim(), StringComparison.OrdinalIgnoreCase));
                        if (chosen == null)
                            return UnprocessableEntity(new
                            {
                                error = UiText.Say($"'{body.Notify}' non è tra i destinatari di '{request.AgentName}'.", $"'{body.Notify}' is not among the recipients of '{request.AgentName}'."),
                                code = "recipient-unknown",
                                candidates = candidates.Select(ToCandidateDto).ToList(),
                            });
                        if (!chosen.Available)
                            return UnprocessableEntity(new
                            {
                                error = chosen.Reason,
                                code = "recipient-unavailable",
                                candidates = candidates.Select(ToCandidateDto).ToList(),
                            });
                        recipient = chosen.Name;
                    }
                    else if (candidates.Count == 1 && candidates[0].Available)
                    {
                        recipient = candidates[0].Name;
                    }
                    else
                    {
                        // Più destinatari, o l'unico non raggiungibile: la decisione è della persona.
                        return Conflict(new
                        {
                            error = candidates.Count == 1
                                ? candidates[0].Reason
                                : UiText.Say($"'{request.AgentName}' può passare il lavoro a più colleghi: scegli a chi, o approva senza avvisare nessuno.",
                                    $"'{request.AgentName}' can hand the work to several colleagues: choose who, or approve without notifying anyone."),
                            code = "choose-recipient",
                            needsChoice = true,
                            candidates = candidates.Select(ToCandidateDto).ToList(),
                        });
                    }
                }

                var r = await _requests.ApproveAsync(id, body?.Commit, HttpContext.RequestAborted);
                if (r.Status != AgentMergeRequest.StatusEnum.Merged)
                {
                    // Autorizzata ma non fusa: e' una condizione da dire, non da nascondere
                    // dietro un 200 che sembra un successo. Se non e' fusa, nessuno viene avvisato.
                    return StatusCode(409, ToDto(r));
                }

                ApprovalNotice notice = null;
                if (recipient != null)
                    notice = _notifier.Notify(r.ProjectPath, r.AgentName, recipient,
                        _requests.FilesOf(r).Select(f => f.Path));

                // D11 (04/12/2026): il lavoro appena autorizzato si vede subito nella cartella, se è sul ramo in cui è entrato e
                // si può portarla avanti senza fondere né toccare le modifiche in corso.
                var into = await _requests.IntoBranchAsync(r, HttpContext.RequestAborted);
                var folder = await _requests.BringFolderForwardAsync(r, into, HttpContext.RequestAborted);
                return Ok(ToDto(r, notice, into, folder));
            }
            catch (InvalidOperationException ex)
            {
                return UnprocessableEntity(new { error = ex.Message });
            }
        }

        /// <summary>
        /// Prima di decidere si guarda il registro: un collega può averlo appena fatto (consegne condivise, 23/12/2026). Null se
        /// è ancora da decidere. Con origin irraggiungibile si va avanti: due autorizzazioni non fanno danni.
        /// </summary>
        private async Task<string> DecidedByColleague(AgentMergeRequest request)
        {
            if (request == null || request.Status != AgentMergeRequest.StatusEnum.Pending || _workflow?.IsRoundDelivery(request) == true) return null;
            try { await _share.SyncAsync(request.ProjectPath); }
            catch (Exception ex) { _logger.LogWarning(ex, "[Review] registro delle consegne non aggiornato prima della decisione su {Id}", request.Id); }
            var now = _requests.Get(request.Id);
            if (now == null || now.Status == AgentMergeRequest.StatusEnum.Pending) return null;
            if (now.DecidedBy == null) return UiText.Say("Consegna già unita al progetto.", "Delivery already merged into the project.");
            return now.Status == AgentMergeRequest.StatusEnum.Merged
                ? UiText.Say($"Consegna già autorizzata da {now.DecidedBy}.", $"Delivery already approved by {now.DecidedBy}.")
                : UiText.Say($"Consegna già rifiutata da {now.DecidedBy}: {now.Note}", $"Delivery already rejected by {now.DecidedBy}: {now.Note}");
        }

        /// <summary>Rifiuta. Il branch resta: il lavoro non si butta, si riprende.</summary>
        [HttpPost("requests/{id}/reject")]
        public async Task<IActionResult> Reject(Guid id, [FromBody] RejectRequest body)
        {
            try
            {
                // D18: le correzioni scelte entrano prima nel ramo in cui la consegna sarebbe entrata; il motivo serve comunque.
                if (string.IsNullOrWhiteSpace(body?.Note))
                    return UnprocessableEntity(new { error = UiText.Say("Per rifiutare serve il motivo: è ciò che l'agente legge se il lavoro riparte.", "To decline you need a reason: it is what the agent reads if the work restarts.") });
                if (await DecidedByColleague(_requests.Get(id)) is { } decided) return Conflict(new { error = decided, code = "already-decided" });
                if (body.Carry is { Count: > 0 })
                    await _workflow.CarryFromDeliveryAsync(_requests.Get(id), body.Carry);
                return Ok(ToDto(_requests.Reject(id, body.Note)));
            }
            catch (InvalidOperationException ex) { return UnprocessableEntity(new { error = ex.Message }); }
        }

        /// <summary>D18: i file del workflow cambiati nella consegna, rispetto al ramo in cui entrerebbe.</summary>
        [HttpGet("requests/{id}/structure")]
        public IActionResult DeliveryStructure(Guid id, [FromQuery] string[]? extra)
        {
            var request = _requests.Get(id);
            if (request == null) return NotFound(new { error = UiText.Say($"Consegna '{id}' non trovata.", $"Delivery '{id}' not found.") });
            try { return Ok(_workflow.DeliveryStructure(request, extra)); }
            catch (InvalidOperationException ex) { return Conflict(new { error = ex.Message }); }
        }

        [HttpGet("requests/{id}/structure/diff")]
        public IActionResult DeliveryStructureDiff(Guid id, [FromQuery] string? path)
        {
            var request = _requests.Get(id);
            if (request == null) return NotFound(new { error = UiText.Say($"Consegna '{id}' non trovata.", $"Delivery '{id}' not found.") });
            if (string.IsNullOrWhiteSpace(path)) return BadRequest(new { error = UiText.Say("path è obbligatorio.", "path is required.") });
            try { return Ok(new { diff = _workflow.DeliveryStructureDiff(request, path) }); }
            catch (InvalidOperationException ex) { return Conflict(new { error = ex.Message }); }
        }

        /// <summary>
        /// «Fai ripartire» un lavoro rifiutato che qualcuno aspetta: l'incarico torna in coda con il motivo del rifiuto.
        /// </summary>
        [HttpPost("requests/{id}/rework")]
        public IActionResult Rework(Guid id)
        {
            try { return Ok(ToDto(_requests.Rework(id))); }
            catch (InvalidOperationException ex) { return UnprocessableEntity(new { error = ex.Message }); }
        }

        /// <summary>«Torna a un passo precedente» (D17): i passi di un agente prima di quello della consegna.</summary>
        [HttpGet("requests/{id}/return-targets")]
        public IActionResult ReturnTargets(Guid id)
        {
            var request = _requests.Get(id);
            if (request == null) return NotFound(new { error = UiText.Say($"Consegna '{id}' non trovata.", $"Delivery '{id}' not found.") });
            return Ok(_workflow.ReturnTargets(request));
        }

        /// <summary>
        /// «Torna a un passo precedente» (D17): la consegna si chiude e il passo scelto si rifà con la nota; i passi dopo si
        /// rifanno, o li decide chi ne risponde.
        /// </summary>
        [HttpPost("requests/{id}/return")]
        public async Task<IActionResult> ReturnToStep(Guid id, [FromBody] ReturnToStepRequest body)
        {
            var request = _requests.Get(id);
            if (request == null) return NotFound(new { error = UiText.Say($"Consegna '{id}' non trovata.", $"Delivery '{id}' not found.") });
            // Chi è dentro la copia sta lavorando su questa consegna: prima ne esce, poi si decide.
            if (_sessions.IsHeld(request.ProjectPath, request.AgentName))
                return UnprocessableEntity(new { error = UiText.Say("Sei dentro la copia di questo agente: torna al tuo lavoro, poi torna allo step precedente.", "You are inside this agent's copy: go back to your work, then go back to the earlier step.") });
            try
            {
                if (string.IsNullOrWhiteSpace(body?.Note))
                    return UnprocessableEntity(new { error = UiText.Say("Scrivi che cosa manca: è la nota che riceve l'agente che rifà lo step.", "Write what is missing: it is the note the agent redoing the step receives.") });
                // D18: le correzioni scelte entrano prima nel ramo del giro, così il passo rifatto le trova.
                if (body.Carry is { Count: > 0 }) await _workflow.CarryFromDeliveryAsync(request, body.Carry);
                return Ok(_workflow.ReturnToStep(request, body.Step, body.Note));
            }
            catch (ArgumentException ex) { return UnprocessableEntity(new { error = ex.Message }); }
            catch (InvalidOperationException ex) { return UnprocessableEntity(new { error = ex.Message }); }
        }

        public sealed class ReturnToStepRequest
        {
            public string? Step { get; set; }
            public string? Note { get; set; }
            /// <summary>D18: le correzioni da portare nel ramo del giro prima di chiudere la consegna.</summary>
            public List<StructureChoice>? Carry { get; set; }
        }

        /// <summary>
        /// «Ci metto mano»: rimette il lavoro dell'agente su un posto di lavoro, se non c'è più, e apre la sessione
        /// d'intervento (l'agente non tocca quella copia finché non si chiude). Nella copia si entra poi dalla finestra.
        /// </summary>
        [HttpPost("requests/{id}/take")]
        public async Task<IActionResult> Take(Guid id)
        {
            var r = _requests.Get(id);
            if (r == null) return NotFound(new { error = UiText.Say("Richiesta inesistente.", "Request does not exist.") });

            // I posti di lavoro sono pochi e si riciclano: quello dove l'agente ha prodotto
            // questo lavoro può essere già passato a un altro. Il lavoro però è un branch, quindi
            // si rimette su un posto — è la ragione per cui non basta comporre un percorso.
            string worktreePath;
            try
            {
                worktreePath = await _worktree.MaterializeForReviewAsync(
                    r.ProjectPath, r.AgentName, r.LocalBranch);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "[Review] impossibile rimettere '{Branch}' su un posto di lavoro.", r.LocalBranch);
                return UnprocessableEntity(new { error = ex.Message });
            }

            // Prima la sessione, poi la cartella: se aprissimo prima il file manager e la
            // sessione fallisse, l'utente si troverebbe a modificare un worktree che l'agente
            // può ancora ripulire.
            _sessions.Open(r.ProjectPath, r.AgentName, $"revisione di {r.PublishedBranch}");
            // Da qui il posto lo protegge la sessione. La prenotazione serviva solo fino a qui: lasciata lì, a sessione
            // chiusa il posto risultava «sta lavorando» per ore e non si poteva più entrare nella copia dell'agente.
            _worktree.ReleaseSlot(worktreePath);

            // Il file manager non si apre più (23/11/2026): la cartella da sola non diceva che cosa farne. Nella copia
            // si entra dalla finestra di MDE (api/AgentWorkspace/enter), ed è Mark a spiegarlo.
            const bool opened = false;

            return Ok(new
            {
                worktreePath,
                folderOpened = opened,
                sessionOpen = true,
                agentQueued = true,
            });
        }

        /// <summary>
        /// Chiude la sessione d'intervento. <c>discard=true</c> = ho annullato: la richiesta
        /// torna in coda perché l'agente la rifaccia.
        /// </summary>
        [HttpPost("requests/{id}/release")]
        public IActionResult Release(Guid id, [FromQuery] bool discard = false)
        {
            var r = _requests.Get(id);
            if (r == null) return NotFound(new { error = UiText.Say("Richiesta inesistente.", "Request does not exist.") });

            var result = _sessions.Close(r.ProjectPath, r.AgentName, discard);
            return Ok(new { result.Closed, result.Requeued, result.Message });
        }

        private static object ToCandidateDto(ApprovalRecipient c) => new
        {
            name = c.Name,
            role = c.Role,
            available = c.Available,
            reason = c.Reason,
        };

        private (int? Left, string Why) ReworkOf(AgentMergeRequest r)
        {
            if (r.Status != AgentMergeRequest.StatusEnum.Rejected || !_requests.SomeoneIsWaitingFor(r)) return (null, null);
            var left = _requests.ReworksLeft(r, out var why);
            return (left, left == 0 ? why : null);
        }

        private bool CanReturn(AgentMergeRequest r)
        {
            if (r.Status != AgentMergeRequest.StatusEnum.Pending || _workflow == null) return false;
            try { return _workflow.ReturnTargets(r).Count > 0; }
            catch (Exception ex) { _logger.LogWarning(ex, "[AgentReview] step precedenti di {Id} non letti", r.Id); return false; }
        }

        private object ToDto(AgentMergeRequest r, ApprovalNotice notice = null, string into = null, FolderUpdate folder = null) => new
        {
            id = r.Id,
            agentName = r.AgentName,
            branch = r.PublishedBranch,
            headSha = r.HeadSha,
            createdAt = r.CreatedAt,
            status = r.Status,
            note = r.Note,
            // Consegne condivise: chi l'ha lanciata (null = da questo computer) e, se questa persona non può decidere, perché.
            launchedBy = r.LaunchedBy,
            cannotDecide = r.Status == AgentMergeRequest.StatusEnum.Pending ? _share.CannotDecide(r) : null,
            // Il turno di lavoro che l'ha prodotta: lo stesso scritto sul messaggio dell'agente.
            runId = r.RunId,
            // Qualcuno aspetta questo artefatto (l'aveva chiesto un altro agente): rifiutarlo lo fa rifare.
            someoneWaiting = _requests.SomeoneIsWaitingFor(r),
            // Rifiutato: quante volte il workflow lascia ancora farlo ripartire (null = senza limite) e, a zero, perché.
            reworksLeft = ReworkOf(r).Left,
            reworkBlocked = ReworkOf(r).Why,
            // Da approvare, di un passo di un giro con passi di un agente prima: si può tornare a uno di loro (D17).
            canReturn = CanReturn(r),
            // D18: una consegna di un passo di un giro; chiuderla senza autorizzarla lascia fuori le sue correzioni.
            inRound = r.Status == AgentMergeRequest.StatusEnum.Pending && _workflow != null && _workflow.IsRoundDelivery(r),
            // Sessione d'intervento in corso su questo agente: la UI deve poter mostrare
            // "ci stai lavorando" invece di riproporre "prendi in mano".
            sessionOpen = _sessions.IsHeld(r.ProjectPath, r.AgentName),
            files = _requests.FilesOf(r).Select(f => new { change = f.Change, path = f.Path }).ToList(),
            // Che cosa fa l'agente che ha consegnato (dalla sua scheda): chi approva deve poterlo rileggere qui.
            agentSummary = _notifier.SummaryOf(r.ProjectPath, r.AgentName),
            // A chi può passare il lavoro la persona che approva (vuota = nessun avviso): la UI la mostra
            // PRIMA di «Approva» e chiede la scelta se i candidati sono più d'uno.
            notifyCandidates = r.Status == AgentMergeRequest.StatusEnum.Pending
                ? _notifier.CandidatesFor(r.ProjectPath, r.AgentName).Select(ToCandidateDto).ToList()
                : new System.Collections.Generic.List<object>(),
            // Esito dell'avviso dopo «Approva»; assente se non c'era nessuno da avvisare.
            notice = notice == null ? null : new { notified = notice.Notified, recipient = notice.Recipient, error = notice.Error },
            // Dopo «Approva» (04/12/2026): il ramo in cui il lavoro è entrato, e se la cartella del progetto è stata portata avanti.
            into,
            folder = folder == null ? null : new { updated = folder.Done, sameBranch = folder.SameBranch, problem = folder.Problem },
        };

        public class ApproveRequest
        {
            /// <summary>A quale collega passare il lavoro (obbligatorio se i candidati sono più d'uno).</summary>
            public string? Notify { get; set; }

            /// <summary>Approva senza avvisare nessuno.</summary>
            public bool Nobody { get; set; }

            /// <summary>La versione che la persona ha visto (l'<c>headSha</c> della richiesta mostrata): si approva quella.</summary>
            public string? Commit { get; set; }
        }

        public class RejectRequest
        {
            /// <summary>Il motivo del rifiuto: obbligatorio, è ciò che l'agente legge per rifare il lavoro.</summary>
            public string? Note { get; set; }
            /// <summary>D18: le correzioni da portare nel ramo in cui la consegna sarebbe entrata, prima di rifiutarla.</summary>
            public List<StructureChoice>? Carry { get; set; }
        }
    }
}
