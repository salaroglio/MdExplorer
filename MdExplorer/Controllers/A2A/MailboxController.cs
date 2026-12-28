using System;
using System.Collections.Generic;
using System.Linq;
using Ad.Tools.Dal.Extensions;
using MdExplorer.Abstractions.DB;
using MdExplorer.Abstractions.Entities.UserDB;
using MdExplorer.Features.Agents;
using MdExplorer.Services.AgentRegistry;
using MdExplorer.Services.AgentRun;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using MdExplorer.Features.Services;

namespace MdExplorer.Controllers.A2A
{
    /// <summary>
    /// La porta <b>dell'umano</b> sulla mailbox della città (§13 Fase 4a). A differenza di
    /// <see cref="A2AMessagingController"/> (autenticato come <i>agente</i> via RunToken),
    /// questo è il canale UI: la pagina MDE — servita dal Service stesso, loopback — legge la
    /// inbox dei messaggi <c>to:user</c>, li marca come letti, e <b>risponde</b> risvegliando
    /// l'agente nella <i>stessa</i> conversazione (hop esente, §9). Il mittente di una risposta
    /// è sempre <c>user</c>, la fonte fidata ammessa ovunque. Protetto come gli altri A2A dalla
    /// guardia R12 (<c>/api/A2A/*</c> loopback + anti-CSRF).
    /// </summary>
    [ApiController]
    [Route("api/A2A/mailbox")]
    public class MailboxController : ControllerBase
    {
        private const int BodyPreviewMax = 280;
        private const int DefaultTake = 100;

        private readonly IUserSettingsDB _session;
        private readonly IAgentMailbox _mailbox;
        private readonly IAgentRegistryService _registry;
        private readonly ILogger<MailboxController> _logger;

        private readonly IAgentWorkflowExecutor _workflow;

        public MailboxController(
            IUserSettingsDB session,
            IAgentMailbox mailbox,
            IAgentRegistryService registry,
            ILogger<MailboxController> logger,
            IAgentWorkflowExecutor workflow)
        {
            _workflow = workflow;
            _session = session;
            _mailbox = mailbox;
            _registry = registry;
            _logger = logger;
        }

        /// <summary>
        /// La inbox dell'umano: i messaggi indirizzati a <c>user</c>, più recenti prima.
        /// <paramref name="includeRead"/> false (default) = solo non-letti (quelli del badge).
        /// Filtro opzionale per progetto.
        /// </summary>
        [HttpGet("inbox")]
        public IActionResult Inbox(
            [FromQuery] string? projectPath,
            [FromQuery] bool includeRead = false,
            [FromQuery] int take = DefaultTake,
            [FromQuery] bool archived = false)
        {
            try
            {
                // Filtri a livello SQL (destinatario 'user' — il valore in DB è sempre la
                // costante, scritta dal codice — e non-letti); il path (comparazione
                // normalizzata, non traducibile) si applica in memoria sul set già ridotto.
                // Lettura dentro una transazione esplicita (igiene della sessione UserDB).
                _session.BeginTransaction();
                var query = _session.GetDal<AgentMessage>().GetList()
                    .Where(m => m.ToAgent == ConversationHopGuard.UserRecipient);
                // La posta mostra ciò che non è archiviato; con archived=true mostra SOLO l'archivio.
                // I messaggi di un giro archiviato (anche da un collega) stanno con lui: si guardano dopo, fuori dalla query.
                if (!archived) query = query.Where(m => m.ArchivedAt == null);
                if (!includeRead)
                    query = query.Where(m => m.ReadAt == null);
                var fetched = query.OrderByDescending(m => m.CreatedAt).ToList();

                // Il badge conta i non-letti: se la pagina è già "solo non-letti" riusa la
                // fetch, altrimenti una seconda query mirata (mai l'intera tabella).
                var unreadAll = !includeRead
                    ? fetched
                    : _session.GetDal<AgentMessage>().GetList()
                        .Where(m => m.ToAgent == ConversationHopGuard.UserRecipient && m.ReadAt == null)
                        .ToList();
                _session.Commit();

                var held = InArchivedRound();
                fetched = FilterByProject(fetched, projectPath).Where(m => archived ? m.ArchivedAt != null || held(m) : !held(m)).ToList();
                var page = fetched.Take(Math.Clamp(take, 1, 500)).ToList();
                var context = ReadMailContext(page);
                var items = page.Select(m => ToInboxDto(m, context)).ToList();
                // Gli incarichi da avviare contano come non letti: aspettano la persona, come un messaggio nuovo.
                var toStart = archived ? new List<AgentMessage>() : AwaitingOwner(projectPath);
                var unread = FilterByProject(unreadAll, projectPath).Count(m => !held(m)) + toStart.Count;

                return Ok(new { messages = items, unread, todo = TodoCount(projectPath), toStart = toStart.Select(ToStartDto).ToList() });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "[Mailbox] Inbox query fallita");
                return StatusCode(500, new { error = ex.Message });
            }
        }

        /// <summary>Conteggio dei non-letti (badge), opzionalmente per progetto.</summary>
        [HttpGet("inbox/count")]
        public IActionResult UnreadCount([FromQuery] string? projectPath)
        {
            try
            {
                _session.BeginTransaction();
                var unreadAll = _session.GetDal<AgentMessage>().GetList()
                    .Where(m => m.ToAgent == ConversationHopGuard.UserRecipient && m.ReadAt == null)
                    .ToList();
                _session.Commit();
                var held = InArchivedRound();
                var unread = FilterByProject(unreadAll, projectPath).Count(m => !held(m)) + AwaitingOwner(projectPath).Count;
                return Ok(new { unread, todo = TodoCount(projectPath) });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "[Mailbox] Conteggio non-letti fallito");
                return StatusCode(500, new { error = ex.Message });
            }
        }

        /// <summary>
        /// Marca come letti tutti i messaggi <c>to:user</c> ancora aperti di un progetto: la posta si svuota
        /// in un gesto. Non cancella niente — «mostra tutti» li fa rivedere — e non tocca conversazioni,
        /// richieste da approvare o messaggi in coda verso gli agenti.
        /// </summary>
        [HttpPost("inbox/read-all")]
        public IActionResult MarkAllRead([FromQuery] string? projectPath)
        {
            if (string.IsNullOrWhiteSpace(projectPath))
                return BadRequest(new { error = UiText.Say("projectPath è obbligatorio.", "projectPath is required.") });
            try
            {
                var dal = _session.GetDal<AgentMessage>();
                _session.BeginTransaction();
                var open = FilterByProject(
                    dal.GetList().Where(m => m.ToAgent == ConversationHopGuard.UserRecipient && m.ReadAt == null).ToList(),
                    projectPath).ToList();
                var now = DateTime.UtcNow;
                foreach (var message in open)
                {
                    message.ReadAt = now;
                    dal.Save(message);
                }
                _session.Commit();
                return Ok(new { read = open.Count });
            }
            catch (Exception ex)
            {
                _session.Rollback();
                _logger.LogError(ex, "[Mailbox] MarkAllRead fallito per {Project}", projectPath);
                return StatusCode(500, new { error = ex.Message });
            }
        }

        /// <summary>
        /// Archivia un messaggio <c>to:user</c>: esce dall'elenco della posta (e dal badge, perché archiviarlo è
        /// averlo visto). Non lo cancella: <c>archived=true</c> sulla inbox lo fa rivedere, e si può ripristinare.
        /// </summary>
        [HttpPost("inbox/{messageId}/archive")]
        public IActionResult Archive(Guid messageId) => SetArchived(messageId, true);

        /// <summary>Riporta in posta un messaggio archiviato.</summary>
        [HttpPost("inbox/{messageId}/unarchive")]
        public IActionResult Unarchive(Guid messageId) => SetArchived(messageId, false);

        private IActionResult SetArchived(Guid messageId, bool archived)
        {
            try
            {
                var dal = _session.GetDal<AgentMessage>();
                _session.BeginTransaction();
                var msg = dal.GetList().FirstOrDefault(m => m.Id == messageId);
                if (msg == null)
                {
                    _session.Commit();
                    return NotFound(new { error = UiText.Say($"Messaggio '{messageId}' non trovato.", $"Message '{messageId}' not found.") });
                }
                if (!string.Equals(msg.ToAgent, ConversationHopGuard.UserRecipient, StringComparison.OrdinalIgnoreCase))
                {
                    _session.Commit();
                    return BadRequest(new { error = UiText.Say("Solo i messaggi indirizzati a 'user' si archiviano.", "Only messages addressed to 'user' can be archived.") });
                }

                var now = DateTime.UtcNow;
                msg.ArchivedAt = archived ? (msg.ArchivedAt ?? now) : (DateTime?)null;
                if (archived && msg.ReadAt == null) msg.ReadAt = now;
                dal.Save(msg);
                _session.Commit();
                return Ok(new { archived = msg.ArchivedAt != null });
            }
            catch (Exception ex)
            {
                _session.Rollback();
                _logger.LogError(ex, "[Mailbox] archiviazione fallita per {Id}", messageId);
                return StatusCode(500, new { error = ex.Message });
            }
        }

        /// <summary>
        /// Archivia i messaggi indicati («Archivia i letti»: la posta manda quelli letti della sezione Messaggi). Solo messaggi
        /// alla persona; gli altri id si ignorano dicendolo nel conteggio.
        /// </summary>
        [HttpPost("inbox/archive-many")]
        public IActionResult ArchiveMany([FromBody] ArchiveManyRequest? request)
        {
            var ids = (request?.MessageIds ?? new List<Guid>()).Distinct().ToList();
            if (ids.Count == 0) return BadRequest(new { error = UiText.Say("Nessun messaggio da archiviare.", "No messages to archive.") });
            try
            {
                var dal = _session.GetDal<AgentMessage>();
                _session.BeginTransaction();
                var found = dal.GetList().Where(m => ids.Contains(m.Id) && m.ToAgent == ConversationHopGuard.UserRecipient && m.ArchivedAt == null).ToList();
                var now = DateTime.UtcNow;
                foreach (var m in found) { m.ArchivedAt = now; m.ReadAt ??= now; dal.Save(m); }
                _session.Commit();
                return Ok(new { archived = found.Count });
            }
            catch (Exception ex)
            {
                _session.Rollback();
                _logger.LogError(ex, "[Mailbox] archiviazione di {Count} messaggi fallita", ids.Count);
                return StatusCode(500, new { error = ex.Message });
            }
        }

        /// <summary>
        /// Archivia un giro concluso o fermo, con tutti i suoi messaggi (P3): esce dalla sezione «Giri» e va nell'archivio. Un
        /// giro ancora in corso no: avrebbe passi che aspettano qualcuno, e sparirebbero dalla vista. Fermo = nessun passo può
        /// più andare avanti senza che qualcuno ne faccia ripartire uno rifiutato (15/10/2026).
        /// </summary>
        [HttpPost("rounds/{roundId}/archive")]
        public IActionResult ArchiveRound(string roundId, [FromQuery] string? projectPath)
        {
            if (string.IsNullOrWhiteSpace(projectPath)) return BadRequest(new { error = UiText.Say("projectPath è obbligatorio.", "projectPath is required.") });
            var round = _workflow.Rounds(projectPath).FirstOrDefault(r => r.Id == roundId);
            if (round == null) return NotFound(new { error = UiText.Say($"Il giro '{roundId}' non c'è nel registro di questo progetto.", $"Round '{roundId}' is not in this project's ledger.") });
            if (!round.Finished && !round.Stopped && !round.Cancelled) return Conflict(new { error = UiText.Say($"Il giro è ancora in corso ({round.StepsDone} su {round.StepsTotal} step): si archivia quando è concluso o fermo.", $"The round is still in progress ({round.StepsDone} of {round.StepsTotal} steps): it can be archived once it is finished or stopped.") });
            return SetRoundArchived(projectPath, round, true);
        }

        /// <summary>
        /// «Annulla il giro» (30/11/2026): lo annulla chi l'ha lanciato, con un perché facoltativo. Niente del giro riparte, su
        /// nessun computer; qui gli incarichi escono dalla posta, i turni in corso si fermano, e il giro va nell'archivio.
        /// </summary>
        [HttpPost("rounds/{roundId}/cancel")]
        public async System.Threading.Tasks.Task<IActionResult> CancelRound(string roundId, [FromQuery] string? projectPath, [FromBody] CancelRoundRequest? body)
        {
            if (string.IsNullOrWhiteSpace(projectPath)) return BadRequest(new { error = UiText.Say("projectPath è obbligatorio.", "projectPath is required.") });
            try
            {
                // D18: le correzioni scelte entrano prima nel ramo di partenza; quelle che restano si perdono con il ramo del giro.
                if (body?.Carry is { Count: > 0 }) await _workflow.CarryBeforeCancelAsync(projectPath, roundId, body.Carry);
                _workflow.Cancel(projectPath, roundId, body?.Note);
            }
            catch (UnauthorizedAccessException ex) { return StatusCode(403, new { error = ex.Message }); }
            catch (InvalidOperationException ex) { return Conflict(new { error = ex.Message }); }
            var round = _workflow.Rounds(projectPath).FirstOrDefault(r => r.Id == roundId);
            if (round == null) return NotFound(new { error = UiText.Say($"Il giro '{roundId}' non c'è nel registro di questo progetto.", $"Round '{roundId}' is not in this project's ledger.") });
            return SetRoundArchived(projectPath, round, true);
        }

        /// <summary>«Fai ripartire» un passo non riuscito di un giro (08/12/2026): torna «da avviare» al suo responsabile.</summary>
        [HttpPost("rounds/{roundId}/steps/{stepId}/retry")]
        public IActionResult RetryStep(string roundId, string stepId, [FromQuery] string? projectPath)
        {
            if (string.IsNullOrWhiteSpace(projectPath)) return BadRequest(new { error = UiText.Say("projectPath è obbligatorio.", "projectPath is required.") });
            try { _workflow.RetryFailed(projectPath, roundId, stepId); }
            catch (InvalidOperationException ex) { return Conflict(new { error = ex.Message }); }
            return Ok(new { retried = true, step = stepId });
        }

        public class CancelRoundRequest
        {
            public string? Note { get; set; }
            /// <summary>D18: le correzioni del ramo del giro da portare nel ramo di partenza prima di annullare.</summary>
            public List<StructureChoice>? Carry { get; set; }
        }

        /// <summary>Riporta in posta un giro archiviato, con i suoi messaggi.</summary>
        [HttpPost("rounds/{roundId}/unarchive")]
        public IActionResult UnarchiveRound(string roundId, [FromQuery] string? projectPath)
        {
            if (string.IsNullOrWhiteSpace(projectPath)) return BadRequest(new { error = UiText.Say("projectPath è obbligatorio.", "projectPath is required.") });
            var round = _workflow.Rounds(projectPath).FirstOrDefault(r => r.Id == roundId);
            if (round == null) return NotFound(new { error = UiText.Say($"Il giro '{roundId}' non c'è nel registro di questo progetto.", $"Round '{roundId}' is not in this project's ledger.") });
            return SetRoundArchived(projectPath, round, false);
        }

        /// <summary>
        /// Archivia (o riporta in posta) il giro nel registro condiviso: vale per tutto il progetto (22/12/2026). I suoi messaggi
        /// lo seguono senza un segno proprio, così se il giro riparte tornano con lui.
        /// </summary>
        private IActionResult SetRoundArchived(string projectPath, MdExplorer.Services.AgentRun.RoundSummary round, bool archived)
        {
            try { _workflow.ArchiveRounds(projectPath, new[] { round.Id }, archived); }
            catch (UnauthorizedAccessException ex) { return StatusCode(403, new { error = ex.Message }); }
            catch (InvalidOperationException ex) { return Conflict(new { error = ex.Message }); }
            var runs = round.Runs.Select(r => r.ToLowerInvariant()).ToHashSet();
            try
            {
                _session.BeginTransaction();
                var marks = _session.GetDal<ArchivedRound>();
                var existing = marks.GetList().ToList().Where(a => a.RoundId == round.Id && AgentPathComparer.Equals(a.ProjectPath, projectPath)).ToList();
                // I segni di prima del 22/12/2026, solo di questo computer: non se ne scrivono più.
                if (!archived)
                    foreach (var e in existing) marks.Delete(e);

                var dal = _session.GetDal<AgentMessage>();
                var messages = dal.GetList().Where(m => m.ToAgent == ConversationHopGuard.UserRecipient && m.RunId != null).ToList()
                    .Where(m => AgentPathComparer.Equals(m.ProjectPath, projectPath) && runs.Contains(m.RunId.Replace("-", "").ToLowerInvariant()))
                    .ToList();
                var now = DateTime.UtcNow;
                var changed = 0;
                foreach (var m in messages)
                {
                    if (archived && m.ArchivedAt == null) { m.ReadAt ??= now; dal.Save(m); changed++; }
                    else if (!archived && m.ArchivedAt != null) { m.ArchivedAt = null; dal.Save(m); changed++; }
                }
                _session.Commit();
                _logger.LogInformation("[Mailbox] giro {Round} {What}, {Count} messaggi", round.Id, archived ? "archiviato" : "riportato in posta", changed);
                return Ok(new { roundId = round.Id, archived, messages = changed });
            }
            catch (Exception ex)
            {
                _session.Rollback();
                _logger.LogError(ex, "[Mailbox] giro {Round}: archiviazione non riuscita", round.Id);
                return StatusCode(500, new { error = ex.Message });
            }
        }

        /// <summary>
        /// Archivia tutto ciò che è CHIUSO nella posta del progetto (16/10/2026): i messaggi a te e i giri conclusi o fermi, con i
        /// loro messaggi. Niente che aspetti qualcuno sparisce: restano i giri in corso con i loro messaggi, gli incarichi da
        /// avviare, i lavori da approvare e i messaggi con pulsanti ancora da premere. La risposta dice quanto ha archiviato per
        /// tipo e quanto resta, così uno «0» non fa credere che la posta sia vuota (prima archiviava solo i messaggi a te, e
        /// con giri e incarichi in posta rispondeva 0).
        /// </summary>
        [HttpPost("inbox/archive-all")]
        public IActionResult ArchiveAll([FromQuery] string? projectPath)
        {
            if (string.IsNullOrWhiteSpace(projectPath))
                return BadRequest(new { error = UiText.Say("projectPath è obbligatorio.", "projectPath is required.") });
            try
            {
                var rounds = _workflow.Rounds(projectPath);
                // Vale per tutti: si archiviano anche i giri che finora erano archiviati solo su questo computer.
                var closedRounds = rounds.Where(CanArchiveForAll).ToList();
                var openRounds = rounds.Where(r => !r.Finished && !r.Stopped && !r.Cancelled).ToList();
                // Chiusi, ma li può archiviare solo chi li ha avviati o ha un ruolo nei loro step: restano, con i loro messaggi.
                var alreadyOut = _workflow.ArchivedRounds(projectPath, ArchivedRoundIds(projectPath));
                var notMine = rounds.Where(r => (r.Finished || r.Stopped || r.Cancelled) && r.WhyNotArchive != null && !alreadyOut.Ids.Contains(r.Id)).ToList();
                var closedRuns = closedRounds.SelectMany(r => r.Runs).Select(r => r.Replace("-", "").ToLowerInvariant()).ToHashSet();
                var notMineRuns = notMine.SelectMany(r => r.Runs).Select(r => r.Replace("-", "").ToLowerInvariant()).ToHashSet();
                _workflow.ArchiveRounds(projectPath, closedRounds.Select(r => r.Id).ToList(), true);
                string Run(string run) => run.Replace("-", "").ToLowerInvariant();
                var openRuns = openRounds.SelectMany(r => r.Runs).Select(Run).ToHashSet();

                // Prima di aprire la transazione: Answered legge per conto suo.
                _session.BeginTransaction();
                var inMail = FilterByProject(
                    _session.GetDal<AgentMessage>().GetList().Where(m => m.ToAgent == ConversationHopGuard.UserRecipient && m.ArchivedAt == null).ToList(),
                    projectPath).ToList();
                _session.Commit();
                inMail = inMail.Where(m => !alreadyOut.Holds(m.RunId, m.WorkflowRound) && !(m.RunId != null && notMineRuns.Contains(Run(m.RunId)))).ToList();
                var inOpenRound = inMail.Where(m => m.RunId != null && openRuns.Contains(Run(m.RunId))).Select(m => m.Id).ToHashSet();
                var awaitingChoice = inMail.Where(m => !inOpenRound.Contains(m.Id) && !(m.RunId != null && closedRuns.Contains(Run(m.RunId))) && HasReplies(m) && !Answered(m)).Select(m => m.Id).ToHashSet();
                var toArchive = inMail.Where(m => !inOpenRound.Contains(m.Id) && !awaitingChoice.Contains(m.Id)).Select(m => m.Id).ToHashSet();

                var now = DateTime.UtcNow;
                _session.BeginTransaction();
                var dal = _session.GetDal<AgentMessage>();
                var messages = dal.GetList().Where(m => toArchive.Contains(m.Id)).ToList();
                foreach (var message in messages)
                {
                    // Quelli di un giro lo seguono: il loro archivio è il suo.
                    if (message.RunId == null || !closedRuns.Contains(Run(message.RunId))) message.ArchivedAt = now;
                    message.ReadAt ??= now;
                    dal.Save(message);
                }
                _session.Commit();

                var remaining = new
                {
                    roundsInProgress = openRounds.Count,
                    roundsOfOthers = notMine.Count,
                    messagesInRoundsInProgress = inOpenRound.Count,
                    messagesAwaitingChoice = awaitingChoice.Count,
                    toStart = AwaitingOwner(projectPath).Count,
                    todo = TodoCount(projectPath),
                };
                _logger.LogInformation("[Mailbox] archivia tutto in {Project}: {Messages} messaggi, {Rounds} giri; restano {Remaining}",
                    projectPath, messages.Count, closedRounds.Count, remaining);
                return Ok(new { archived = messages.Count, messages = messages.Count, rounds = closedRounds.Count, remaining });
            }
            catch (Exception ex)
            {
                _session.Rollback();
                _logger.LogError(ex, "[Mailbox] ArchiveAll fallito per {Project}", projectPath);
                return StatusCode(500, new { error = ex.Message });
            }
        }

        /// <summary>
        /// «Archivia i giri chiusi» (22/12/2026): tutti quelli conclusi, fermi o annullati che la persona può archiviare, per tutto
        /// il progetto e in un commit solo. I messaggi fuori dai giri non si toccano.
        /// </summary>
        [HttpPost("rounds/archive-closed")]
        public IActionResult ArchiveClosedRounds([FromQuery] string? projectPath)
        {
            if (string.IsNullOrWhiteSpace(projectPath)) return BadRequest(new { error = UiText.Say("projectPath è obbligatorio.", "projectPath is required.") });
            var ids = _workflow.Rounds(projectPath).Where(CanArchiveForAll).Select(r => r.Id).ToList();
            try { _workflow.ArchiveRounds(projectPath, ids, true); }
            catch (UnauthorizedAccessException ex) { return StatusCode(403, new { error = ex.Message }); }
            catch (InvalidOperationException ex) { return Conflict(new { error = ex.Message }); }
            return Ok(new { rounds = ids.Count });
        }

        private static bool CanArchiveForAll(MdExplorer.Services.AgentRun.RoundSummary r)
            => (r.Finished || r.Stopped || r.Cancelled) && r.ArchivedBy == null && r.WhyNotArchive == null;

        /// <summary>
        /// Dice se un messaggio è di un giro archiviato. Il registro si legge solo per i messaggi di un giro, una volta per progetto.
        /// Va usato fuori da una transazione.
        /// </summary>
        private Func<AgentMessage, bool> InArchivedRound()
        {
            var known = new Dictionary<string, ArchivedRoundSet>(StringComparer.Ordinal);
            return m =>
            {
                if (m.ProjectPath == null || string.IsNullOrEmpty(m.RunId) && string.IsNullOrEmpty(m.WorkflowRound)) return false;
                if (!known.TryGetValue(m.ProjectPath, out var set))
                {
                    try { set = _workflow.ArchivedRounds(m.ProjectPath, ArchivedRoundIds(m.ProjectPath)); }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "[Mailbox] registro dei giri di {Project} illeggibile: i suoi messaggi restano in posta", m.ProjectPath);
                        set = new ArchivedRoundSet();
                    }
                    known[m.ProjectPath] = set;
                }
                return set.Holds(m.RunId, m.WorkflowRound);
            };
        }

        private HashSet<string> ArchivedRoundIds(string projectPath)
        {
            _session.BeginTransaction();
            var ids = _session.GetDal<ArchivedRound>().GetList().ToList()
                .Where(a => AgentPathComparer.Equals(a.ProjectPath, projectPath)).Select(a => a.RoundId).ToHashSet(StringComparer.Ordinal);
            _session.Commit();
            return ids;
        }

        /// <summary>Marca un messaggio <c>to:user</c> come letto (toglie dal badge).</summary>
        [HttpPost("inbox/{messageId}/read")]
        public IActionResult MarkRead(Guid messageId)
        {
            try
            {
                var dal = _session.GetDal<AgentMessage>();
                _session.BeginTransaction();
                var msg = dal.GetList().FirstOrDefault(m => m.Id == messageId);
                if (msg == null)
                {
                    _session.Commit();
                    return NotFound(new { error = UiText.Say($"Messaggio '{messageId}' non trovato.", $"Message '{messageId}' not found.") });
                }
                if (!string.Equals(msg.ToAgent, ConversationHopGuard.UserRecipient, StringComparison.OrdinalIgnoreCase))
                {
                    _session.Commit();
                    return BadRequest(new { error = UiText.Say("Solo i messaggi indirizzati a 'user' possono essere marcati come letti.", "Only messages addressed to 'user' can be marked as read.") });
                }

                if (msg.ReadAt == null)
                {
                    msg.ReadAt = DateTime.UtcNow;
                    dal.Save(msg);
                }
                _session.Commit();
                return Ok(new { read = true, readAt = msg.ReadAt });
            }
            catch (Exception ex)
            {
                _session.Rollback();
                _logger.LogError(ex, "[Mailbox] MarkRead fallito per {Id}", messageId);
                return StatusCode(500, new { error = ex.Message });
            }
        }

        /// <summary>
        /// L'umano risponde in un thread: risveglia l'agente che gli aveva scritto per ultimo,
        /// <b>nella stessa conversazione</b> (contextId invariato → hop esente, §9). Il mittente
        /// è <c>user</c>: non spoofabile qui, è la fonte fidata. Marca come letti i messaggi
        /// <c>to:user</c> ancora aperti in quel thread. Fail-loud se il thread non esiste o non
        /// c'è un agente a cui rispondere.
        /// </summary>
        [HttpPost("reply")]
        public IActionResult Reply([FromBody] MailboxReplyRequest request)
        {
            if (request == null || string.IsNullOrWhiteSpace(request.ConversationId))
                return BadRequest(new { error = UiText.Say("conversationId è obbligatorio.", "conversationId is required.") });
            if (string.IsNullOrWhiteSpace(request.Body))
                return BadRequest(new { error = UiText.Say("body è obbligatorio.", "body is required.") });
            if (!Guid.TryParse(request.ConversationId, out var convId))
                return BadRequest(new { error = UiText.Say($"conversationId non valido: '{request.ConversationId}'.", $"Invalid conversationId: '{request.ConversationId}'.") });

            _session.BeginTransaction();
            var conversation = _session.GetDal<AgentConversation>().GetList()
                .FirstOrDefault(c => c.Id == convId);

            // Il messaggio a cui si risponde: quello indicato, se c'è (in un thread con più messaggi i pulsanti di
            // ciascuno valgono per lui); altrimenti l'ultimo che un agente ha scritto a 'user' nel thread.
            Guid? answeredId = null;
            if (!string.IsNullOrWhiteSpace(request.MessageId))
            {
                if (!Guid.TryParse(request.MessageId, out var mid))
                    return BadRequest(new { error = UiText.Say($"messageId non valido: '{request.MessageId}'.", $"Invalid messageId: '{request.MessageId}'.") });
                answeredId = mid;
            }
            AgentMessage lastToUser = null;
            if (conversation != null)
            {
                var toUser = _session.GetDal<AgentMessage>().GetList()
                    .Where(m => m.ConversationId == convId && m.ToAgent == ConversationHopGuard.UserRecipient);
                if (answeredId != null)
                {
                    var wanted = answeredId.Value;
                    toUser = toUser.Where(m => m.Id == wanted);
                }
                lastToUser = toUser.OrderByDescending(m => m.CreatedAt).FirstOrDefault();
            }
            _session.Commit();

            if (conversation == null)
                return NotFound(new { error = UiText.Say($"Conversazione '{convId}' non trovata.", $"Conversation '{convId}' not found.") });
            if (lastToUser == null)
                return UnprocessableEntity(new { error = answeredId == null
                    ? UiText.Say("In questo thread nessun agente ha scritto a 'user': non c'è un destinatario a cui rispondere.", "No agent has written to 'user' in this thread: there is no one to reply to.")
                    : UiText.Say($"Il messaggio {answeredId} non è un messaggio a te in questo thread.", $"Message {answeredId} is not a message to you in this thread.") });

            var toAgent = lastToUser.FromAgent;

            // Il «tocca a te» di un passo di una persona (workflow v3, F4): un pulsante è il suo esito e chiude il passo; non
            // c'è un agente a cui rispondere, né testo libero.
            if (MdExplorer.Features.Agents.AgentTexts.IsWorkflowQuestion(lastToUser.TriggerSource))
            {
                if (request.Choice != true)
                    return UnprocessableEntity(new { error = UiText.Say("Questo step si chiude con uno dei suoi pulsanti.", "This step is closed with one of its buttons.") });
                var outcomes = string.IsNullOrWhiteSpace(lastToUser.Replies)
                    ? new List<ResolvedReply>()
                    : System.Text.Json.JsonSerializer.Deserialize<List<ResolvedReply>>(lastToUser.Replies) ?? new List<ResolvedReply>();
                var outcome = outcomes.FirstOrDefault(r => string.Equals(r.Message?.Trim(), request.Body.Trim(), StringComparison.Ordinal));
                if (outcome == null)
                    return UnprocessableEntity(new { error = UiText.Say($"'{request.Body.Trim()}' non è un esito di questo step.", $"'{request.Body.Trim()}' is not an outcome of this step.") });
                try { _workflow.TryReply(conversation.ProjectPath, lastToUser, outcome, request.Assign, request.Values); }
                catch (InvalidOperationException ex) { return UnprocessableEntity(new { error = ex.Message }); }
                return Ok(new { accepted = true, conversationId = convId.ToString(), toAgent, workflow = true });
            }

            // L'ordine lo garantisce il servizio, non l'agente: finché l'artefatto del turno che ha scritto quel
            // messaggio non è approvato, la risposta non parte. Rispondere prima farebbe proseguire un lavoro
            // la cui base nessuno ha ancora approvato; rifiutato, quel ramo è chiuso.
            if (!string.IsNullOrEmpty(lastToUser.RunId))
            {
                _session.BeginTransaction();
                var artifact = _session.GetDal<AgentMergeRequest>().GetList().ToList()
                    .FirstOrDefault(r => string.Equals(r.RunId, lastToUser.RunId, StringComparison.OrdinalIgnoreCase));
                _session.Commit();
                if (artifact?.Status == AgentMergeRequest.StatusEnum.Pending)
                    return Conflict(new { error = UiText.Say($"Prima decidi sull'artefatto che '{toAgent}' ha consegnato con questo messaggio: finché non lo approvi, la risposta non parte.", $"First decide on the artifact '{toAgent}' delivered with this message: until you approve it, the reply is not sent.") });
                if (artifact?.Status == AgentMergeRequest.StatusEnum.Rejected)
                    return Conflict(new { error = UiText.Say($"Hai rifiutato l'artefatto di questo lavoro di '{toAgent}': è un ramo chiuso, non c'è niente a cui rispondere. Per riprovare, rilancia l'agente.", $"You rejected the artifact of this work by '{toAgent}': it is a closed branch, there is nothing to reply to. To try again, launch the agent again.") });
            }

            // Un pulsante invia il messaggio che la scheda dichiara: deve essere uno di quelli proposti, così come sono.
            // Il testo libero invece arriva all'agente con il suo messaggio di prima citato: si sveglia senza ricordi.
            var proposed = string.IsNullOrWhiteSpace(lastToUser.Replies)
                ? new List<ResolvedReply>()
                : System.Text.Json.JsonSerializer.Deserialize<List<ResolvedReply>>(lastToUser.Replies) ?? new List<ResolvedReply>();
            string body;
            if (request.Choice == true)
            {
                var chosen = proposed.FirstOrDefault(r => string.Equals(r.Message?.Trim(), request.Body.Trim(), StringComparison.Ordinal));
                if (chosen == null)
                    return UnprocessableEntity(new { error = UiText.Say($"'{request.Body.Trim()}' non è una delle risposte che '{toAgent}' ti ha proposto con quel messaggio.", $"'{request.Body.Trim()}' is not one of the replies '{toAgent}' offered you with that message.") });
                body = chosen.Message;

                // Con un workflow il pulsante è una scelta che lo schedulatore esegue (W14): fa partire i passi che il
                // workflow lega a questo pulsante, in un giro (uno per pulsante, W19). L'agente non riceve il messaggio.
                bool handled;
                try { handled = _workflow.TryReply(conversation.ProjectPath, lastToUser, chosen, request.Assign); }
                catch (InvalidOperationException ex) { return UnprocessableEntity(new { error = ex.Message }); }
                if (handled)
                {
                    MarkThreadToUserRead(convId);
                    _logger.LogInformation("[Mailbox] «{Reply}» eseguito dallo schedulatore (giro del workflow)", chosen.Label);
                    return Ok(new { accepted = true, conversationId = convId.ToString(), toAgent, workflow = true });
                }
            }
            else
            {
                body = AgentReplyResolver.QuoteFreeReply(request.Body, lastToUser.Body, proposed,
                    Microsoft.Extensions.DependencyInjection.ServiceProviderServiceExtensions.GetRequiredService<MdExplorer.Features.Services.IUiLanguage>(HttpContext.RequestServices).Current);
            }

            // Da qui la risposta sveglia l'agente: ri-validazione del destinatario dalle fonti (§6/§7), la cache non è mai
            // l'autorità. Un pulsante che il workflow esegue (sopra) non lo sveglia: lì la fiducia che conta è quella dei
            // passi che fa partire, controllata quando partono (in un giro, anche la fiducia data per il giro).
            var recipient = _registry.RefreshCatalog(conversation.ProjectPath)
                .FirstOrDefault(e => e.IsCitizen && string.Equals(e.Name, toAgent, StringComparison.OrdinalIgnoreCase));
            if (recipient == null)
                return NotFound(new { error = UiText.Say($"L'agente '{toAgent}' non è più un cittadino del progetto: impossibile rispondergli.", $"Agent '{toAgent}' is no longer a citizen of the project: you cannot reply to it.") });
            if (!recipient.Trusted)
                return StatusCode(403, new { error = UiText.Say($"L'agente '{toAgent}' non è più trusted: impossibile rispondergli.", $"Agent '{toAgent}' is no longer trusted: you cannot reply to it.") });

            var result = _mailbox.Enqueue(new EnqueueRequest
            {
                ProjectPath = conversation.ProjectPath,
                FromAgent = ConversationHopGuard.UserRecipient,   // 'user': fonte fidata, hop esente
                ToAgent = toAgent,
                Body = body,
                ContextId = convId.ToString(),                     // stesso thread → risveglio nella conversazione
                HopLimitOverride = recipient.MaxHops,
            });

            if (!result.Accepted)
                return StatusCode(409, new { error = result.RejectionReason });

            // La risposta chiude la "pratica": i messaggi to:user ancora aperti nel thread
            // escono dal badge (l'umano li ha gestiti rispondendo).
            MarkThreadToUserRead(convId);

            _logger.LogInformation("[Mailbox] user -> {To} accodato in conversazione {Conv} (task {Task})",
                toAgent, convId, result.TaskId);
            return Ok(new
            {
                accepted = true,
                taskId = result.TaskId,
                conversationId = result.ConversationId.ToString(),
                toAgent,
            });
        }

        // ---- 4b: osservabilità e governance dei thread ----

        /// <summary>
        /// I thread di conversazione (§8), più recenti prima. Filtro opzionale per progetto.
        /// Ogni voce porta lo stato, il budget hop consumato (x/limit) e i partecipanti,
        /// per l'osservabilità umana e le azioni di governo (kill/reopen).
        /// </summary>
        // ---- Incarichi da avviare (workflow degli agenti) ----

        /// <summary>
        /// Avvia un incarico che aspettava il responsabile dell'agente, dalla schermata di lancio: con le sue indicazioni,
        /// e con il motore e il modello scelti lì. Il messaggio torna in coda e il dispatcher lo prende al prossimo giro.
        /// </summary>
        [HttpPost("to-start/{messageId}/start")]
        public IActionResult StartAssignment(Guid messageId, [FromBody] StartAssignmentRequest? request)
        {
            string provider = null;
            if (!string.IsNullOrWhiteSpace(request?.Provider))
            {
                if (!MdExplorer.Services.AgentRun.AgentEngineChoice.TryParseProvider(request.Provider, out var engine))
                    return BadRequest(new { error = UiText.Say($"Motore '{request.Provider}' sconosciuto: claude, copilot, opencode oppure codex.", $"Unknown engine '{request.Provider}': claude, copilot, opencode or codex.") });
                provider = MdExplorer.Utilities.MarkAgentEngines.IdOf(engine);
            }
            // Gli entry point: l'incarico è il prompt dell'agente riempito anche con quelli; uno obbligatorio che manca ferma l'avvio.
            _session.BeginTransaction();
            var held = _session.GetDal<AgentMessage>().GetList().FirstOrDefault(m => m.Id == messageId);
            _session.Commit();
            string body = null;
            if (held != null)
            {
                try { body = _workflow.StartBody(held, request?.Entries ?? new Dictionary<string, string>()); }   // l'avvio vero: un facoltativo vuoto resta «non indicato»
                catch (MdExplorer.Services.AgentRun.StepTakenException taken) { return TakenConflict(taken, held); }
                catch (InvalidOperationException ex) { return BadRequest(new { error = ex.Message }); }
                if (request?.AutoStart != null)
                    _workflow.SetAutoStart(held.ProjectPath, held.ToAgent, request.AutoStart.Value);
            }
            return UpdateAwaiting(messageId, m =>
            {
                if (body != null) m.Body = body;
                m.OwnerStartedAt = DateTime.UtcNow;
                m.OwnerNote = string.IsNullOrWhiteSpace(request?.Note) ? null : request.Note.Trim();
                m.StartProvider = provider;
                m.StartModel = string.IsNullOrWhiteSpace(request?.Model) ? null : request.Model.Trim();
                m.DeferredReason = null;
                m.NextAttemptAt = null;
            }, "avviato", m => _workflow.OnOwnerStarted(m, request?.Entries));
        }

        /// <summary>
        /// La scelta del responsabile (D7/D9): i passi di questo suo agente partono da soli, senza «Avvia». Sta nel suo MDE,
        /// non nel workflow. Un entry point obbligatorio senza valore ferma comunque il passo.
        /// </summary>
        [HttpPost("to-start/auto")]
        public IActionResult SetAutoStart([FromBody] AutoStartRequest request)
        {
            if (string.IsNullOrWhiteSpace(request?.ProjectPath) || string.IsNullOrWhiteSpace(request.Agent))
                return BadRequest(new { error = UiText.Say("projectPath e agent sono obbligatori.", "projectPath and agent are required.") });
            _workflow.SetAutoStart(request.ProjectPath, request.Agent, request.Enabled);
            return Ok(new { agent = request.Agent, autoStart = request.Enabled });
        }

        /// <summary>
        /// I passi che un pulsante farebbe partire e chi ne può rispondere (W22): se un agente ha un team, chi preme sceglie
        /// a chi va prima di premere.
        /// </summary>
        [HttpGet("reply-targets")]
        public IActionResult ReplyTargets([FromQuery] Guid messageId, [FromQuery] string replyId)
        {
            _session.BeginTransaction();
            var msg = _session.GetDal<AgentMessage>().GetList().FirstOrDefault(m => m.Id == messageId);
            _session.Commit();
            if (msg == null) return NotFound(new { error = UiText.Say($"Messaggio {messageId} inesistente.", $"Message {messageId} does not exist.") });
            var targets = _workflow.ReplyTargets(msg.ProjectPath, msg, replyId);
            return Ok(new
            {
                targets = targets.Select(t => new
                {
                    step = t.Step, label = t.Label, agent = t.Agent, needsChoice = t.NeedsChoice,
                    owners = t.Owners.Select(o => new { name = o.Name, email = o.Email }).ToList(),
                }).ToList(),
            });
        }

        /// <summary>
        /// Chi ha un passo «da avviare» lo passa a un collega che risponde dello stesso agente (W22). Il passo esce dalla sua
        /// posta e va sul computer del collega; il registro del giro dice chi l'ha passato a chi.
        /// </summary>
        [HttpPost("to-start/{messageId}/pass")]
        public IActionResult PassAssignment(Guid messageId, [FromBody] PassAssignmentRequest? request)
        {
            if (string.IsNullOrWhiteSpace(request?.To))
                return BadRequest(new { error = UiText.Say("Scegli a chi passarlo.", "Choose who to hand it to.") });
            _session.BeginTransaction();
            var msg = _session.GetDal<AgentMessage>().GetList().FirstOrDefault(m => m.Id == messageId);
            _session.Commit();
            if (msg == null) return NotFound(new { error = UiText.Say($"Messaggio {messageId} inesistente.", $"Message {messageId} does not exist.") });
            if (msg.State != AgentMessage.StateEnum.Pending || msg.DeferredReason != AgentMessage.DeferredReasonEnum.AwaitingOwner)
                return Conflict(new { error = UiText.Say("Questo incarico non aspetta più di essere avviato: forse l'ha già avviato o rifiutato qualcuno.", "This assignment is no longer waiting to be started: someone may have already started or declined it.") });
            try { _workflow.PassTo(msg, request.To, request.Note); }
            catch (InvalidOperationException ex) { return Conflict(new { error = ex.Message }); }
            return Ok(new { messageId, toAgent = msg.ToAgent, state = "passato", to = request.To.Trim().ToLowerInvariant() });
        }

        /// <summary>
        /// Il responsabile non avvia l'incarico, e dice perché. Il messaggio si chiude; chi lo aspettava vede «rifiutato
        /// dal responsabile» con il motivo. Niente riparte da solo, come dopo il rifiuto di un artefatto.
        /// </summary>
        [HttpPost("to-start/{messageId}/decline")]
        public IActionResult DeclineAssignment(Guid messageId, [FromBody] DeclineAssignmentRequest? request)
        {
            if (string.IsNullOrWhiteSpace(request?.Reason))
                return BadRequest(new { error = UiText.Say("Scrivi perché non lo avvii: chi l'ha chiesto lo legge.", "Write why you are not starting it: whoever asked for it will read this.") });
            return UpdateAwaiting(messageId, m =>
            {
                m.State = AgentMessage.StateEnum.Failed;
                m.OwnerDeclinedAt = DateTime.UtcNow;
                m.Error = UiText.Say("Rifiutato dal responsabile: ", "Declined by the owner: ") + request.Reason.Trim();
                m.ProcessedAt = DateTime.UtcNow;
                m.DeferredReason = null;
                m.NextAttemptAt = null;
            }, "rifiutato", m => _workflow.OnOwnerDeclined(m, request.Reason.Trim()));
        }

        private IActionResult UpdateAwaiting(Guid messageId, Action<AgentMessage> change, string what, Action<AgentMessage> recorded = null)
        {
            _session.BeginTransaction();
            var peek = _session.GetDal<AgentMessage>().GetList().FirstOrDefault(m => m.Id == messageId);
            _session.Commit();
            if (peek == null)
                return NotFound(new { error = UiText.Say($"Messaggio {messageId} inesistente.", $"Message {messageId} does not exist.") });
            // Di chi è il passo si chiede FUORI dalla transazione: la risposta legge altro (l'identità, nel database), e una
            // seconda transazione aperta dentro questa aspetterebbe il suo blocco fino al timeout.
            var notYours = _workflow.NotYours(peek);
            if (notYours != null)
                return Conflict(new { error = notYours });

            string NoLongerWaiting() => UiText.Say("Questo incarico non aspetta più di essere avviato: forse l'ha già avviato o rifiutato qualcuno.", "This assignment is no longer waiting to be started: someone may have already started or declined it.");
            if (peek.State != AgentMessage.StateEnum.Pending || peek.DeferredReason != AgentMessage.DeferredReasonEnum.AwaitingOwner)
                return Conflict(new { error = NoLongerWaiting() });

            // Un passo di un giro: PRIMA il gesto va nel registro del giro (chi l'ha avviato, con quali indicazioni, o perché
            // no), POI l'incarico cambia. Al contrario (fino al 01/12/2026) un registro che non si scriveva lasciava partire
            // l'agente senza che il giro lo sapesse: il passo restava «da avviare» e veniva riproposto, mentre l'agente
            // lavorava. Ora se il registro non si scrive l'incarico resta com'era, e chi ha premuto lo legge.
            if (recorded != null)
            {
                var intent = new AgentMessage
                {
                    Id = peek.Id, ProjectPath = peek.ProjectPath, FromAgent = peek.FromAgent, ToAgent = peek.ToAgent, Body = peek.Body,
                    WorkflowRound = peek.WorkflowRound, WorkflowStep = peek.WorkflowStep, WorkflowRoundNo = peek.WorkflowRoundNo,
                    WorkflowAttempt = peek.WorkflowAttempt, State = peek.State, DeferredReason = peek.DeferredReason,
                };
                change(intent);
                try { recorded(intent); }
                catch (MdExplorer.Services.AgentRun.StepTakenException taken) { return TakenConflict(taken, peek); }
                catch (MdExplorer.Services.AgentRun.ClaimNotPublishedException offline)
                {
                    return Conflict(new { error = offline.Message, offline = true });
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "[Mailbox] gesto sull'incarico {Id} non registrato nel giro {Round}: l'incarico resta com'era", messageId, peek.WorkflowRound);
                    return Conflict(new { error = UiText.Say(
                        $"Il registro del giro non si è aggiornato, quindi l'incarico è rimasto com'era: {ex.Message} Riprova fra qualche secondo.",
                        $"The round log was not updated, so the assignment stayed as it was: {ex.Message} Try again in a few seconds.") });
                }
            }

            _session.BeginTransaction();
            var dal = _session.GetDal<AgentMessage>();
            var msg = dal.GetList().FirstOrDefault(m => m.Id == messageId);
            if (msg == null || msg.State != AgentMessage.StateEnum.Pending || msg.DeferredReason != AgentMessage.DeferredReasonEnum.AwaitingOwner)
            {
                _session.Commit();
                return Conflict(new { error = NoLongerWaiting() });
            }
            change(msg);
            dal.Save(msg);
            _session.Commit();
            _logger.LogInformation("[Mailbox] incarico {Id} per '{Agent}' {What} dal responsabile", messageId, msg.ToAgent, what);
            return Ok(new { messageId, toAgent = msg.ToAgent, state = what });
        }

        /// <summary>
        /// Quante cose aspettano una decisione della persona (P2, «La posta in ordine»): i «da avviare», le richieste da
        /// approvare o ferme dopo un rifiuto, le richieste dei colleghi, e i messaggi con pulsanti a cui non ha ancora
        /// risposto (se il loro artefatto è da approvare, conta già la richiesta). È il numero del badge: un messaggio da
        /// leggere non è una richiesta.
        /// </summary>
        private int TodoCount(string? projectPath)
        {
            _session.BeginTransaction();
            var requests = _session.GetDal<AgentMergeRequest>().GetList().ToList()
                .Where(r => r.Status == AgentMergeRequest.StatusEnum.Pending || r.Status == AgentMergeRequest.StatusEnum.Rejected)
                .ToList();
            var federation = _session.GetDal<FederationRequest>().GetList()
                .Where(r => r.Status == FederationRequest.StatusEnum.Pending).ToList();
            var withReplies = _session.GetDal<AgentMessage>().GetList()
                .Where(m => m.ToAgent == ConversationHopGuard.UserRecipient && m.ArchivedAt == null && m.Replies != null)
                .ToList();
            var emptyHanded = _session.GetDal<AgentMessage>().GetList()
                .Where(m => m.ToAgent == ConversationHopGuard.UserRecipient && m.ArchivedAt == null && m.ReadAt == null
                            && (m.TriggerSource == MdExplorer.Features.Agents.AgentTexts.NothingDeliveredSource
                                || m.TriggerSource == MdExplorer.Features.Agents.AgentTexts.RunFailedSource) && m.Replies == null)
                .ToList();
            _session.Commit();

            bool InProject(string path) => string.IsNullOrWhiteSpace(projectPath) || AgentPathComparer.Equals(path, projectPath);
            // Una consegna che decide un altro (chi approva per ruolo, F5) non è da fare qui.
            var stopped = requests.Where(r => InProject(r.ProjectPath) && !DecidedElsewhere(r) && !Superseded(r)).ToList();
            var pendingRuns = stopped.Where(r => r.Status == AgentMergeRequest.StatusEnum.Pending && !string.IsNullOrEmpty(r.RunId))
                .Select(r => r.RunId).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var held = InArchivedRound();
            var choices = withReplies.Where(m => InProject(m.ProjectPath) && HasReplies(m) && !held(m)
                                                 && !(m.RunId != null && pendingRuns.Contains(m.RunId)) && !Answered(m)).Count();
            // Le modifiche al workflow che tocca a te fare («Il passo in vista», F4). Senza progetto non si sa in quale registro guardare.
            var changes = 0;
            if (!string.IsNullOrWhiteSpace(projectPath))
            {
                try { changes = _workflow.ChangeRequests(projectPath).Count(c => c.Mine && c.Request.Status == MdExplorer.Features.Agents.Workflow.WorkflowChangeRequest.Pending); }
                catch (Exception ex) { _logger.LogWarning(ex, "[Posta] richieste di modifica di {Project} non lette", projectPath); }
            }
            return AwaitingOwner(projectPath).Count + stopped.Count + federation.Count(r => InProject(r.ProjectPath)) + choices + changes
                   + emptyHanded.Count(m => InProject(m.ProjectPath) && !held(m));
        }

        /// <summary>Un rifiuto il cui passo del giro è già ripartito non è più da fare.</summary>
        private bool Superseded(AgentMergeRequest r)
        {
            try { return _workflow.IsSuperseded(r); }
            catch (Exception ex) { _logger.LogWarning(ex, "[Mailbox] non so se la richiesta {Id} è stata rifatta", r.Id); return false; }
        }

        private bool DecidedElsewhere(AgentMergeRequest r)
        {
            if (r.Status != AgentMergeRequest.StatusEnum.Pending) return false;
            try { return (_workflow.NotYours(r) ?? (HttpContext?.RequestServices?.GetService(typeof(IAgentDeliveryShare)) as IAgentDeliveryShare)?.CannotDecide(r)) != null; }
            catch (Exception ex) { _logger.LogWarning(ex, "[Mailbox] chi decide la richiesta {Id} non si legge", r.Id); return false; }
        }

        private static bool HasReplies(AgentMessage m)
        {
            if (string.IsNullOrWhiteSpace(m.Replies)) return false;
            try { return (System.Text.Json.JsonSerializer.Deserialize<List<ResolvedReply>>(m.Replies)?.Count ?? 0) > 0; }
            catch (System.Text.Json.JsonException) { return false; }
        }

        /// <summary>
        /// La persona ha già risposto a questo messaggio: con un pulsante del workflow (il giro che ha aperto c'è nel registro)
        /// o scrivendo all'agente dopo di lui nella stessa conversazione.
        /// </summary>
        private bool Answered(AgentMessage m)
        {
            if (MdExplorer.Features.Agents.AgentTexts.IsWorkflowQuestion(m.TriggerSource))
            {
                try { return _workflow.IsPersonStepClosed(m); }
                catch (Exception ex) { _logger.LogWarning(ex, "[Mailbox] step {Step} del giro {Round} non letto", m.WorkflowStep, m.WorkflowRound); return false; }
            }
            if (!string.IsNullOrEmpty(m.RunId))
            {
                try { if (_workflow.ProgressOfRun(m.ProjectPath, m.RunId).Count > 0) return true; }
                catch (Exception ex) { _logger.LogWarning(ex, "[Mailbox] giri del turno {Run} non letti", m.RunId); }
            }
            _session.BeginTransaction();
            var later = _session.GetDal<AgentMessage>().GetList()
                .Any(x => x.ConversationId == m.ConversationId && x.FromAgent == ConversationHopGuard.UserRecipient && x.CreatedAt > m.CreatedAt);
            _session.Commit();
            return later;
        }

        /// <summary>I messaggi parcheggiati «in attesa del responsabile», del progetto (o di tutti).</summary>
        private List<AgentMessage> AwaitingOwner(string projectPath)
        {
            _session.BeginTransaction();
            var all = _session.GetDal<AgentMessage>().GetList()
                .Where(m => m.State == AgentMessage.StateEnum.Pending && m.DeferredReason == AgentMessage.DeferredReasonEnum.AwaitingOwner)
                .OrderBy(m => m.CreatedAt)
                .ToList();
            _session.Commit();
            return FilterByProject(all, projectPath).ToList();
        }

        private object ToStartDto(AgentMessage m)
        {
            var agent = _registry.GetCatalog(m.ProjectPath)
                .FirstOrDefault(e => string.Equals(e.Name, m.ToAgent, StringComparison.OrdinalIgnoreCase));
            string step = null;
            try
            {
                var metadata = HttpContext?.RequestServices?.GetService(typeof(MdExplorer.Services.IProjectMetadataService)) as MdExplorer.Services.IProjectMetadataService;
                var workflows = MdExplorer.Features.Agents.Workflow.WorkflowDocument.LoadAll(m.ProjectPath, metadata?.GetAgentCity(m.ProjectPath)?.WorkflowDocs, metadata?.GetAgentCity(m.ProjectPath)?.OwnershipDoc, out _);
                var isApproval = string.Equals(m.TriggerSource, "approval", StringComparison.OrdinalIgnoreCase);
                // Un incarico dello schedulatore sa di quale passo è (lo dice il registro del suo giro); gli altri si
                // riconoscono dalla regola, su tutti i workflow.
                step = workflows == null || workflows.Count == 0 ? null
                    : m.WorkflowStep != null ? _workflow?.StepLabel(m.ProjectPath, m.WorkflowRound, m.WorkflowStep)
                    : MdExplorer.Features.Agents.Workflow.WorkflowStartPolicy.StepFor(workflows, m.FromAgent, m.ToAgent, isApproval).Step?.Label;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "[Mailbox] step del workflow per {Id} non letto: la riga resta senza titolo", m.Id);
            }
            var team = m.WorkflowRound == null ? Array.Empty<AgentOwnerPerson>() : Team(m);
            return new
            {
                id = m.Id,
                conversationId = m.ConversationId,
                // Il giro dell'incarico: prima di avviare si guarda la sua copia, se ne ha una (D20).
                workflowRound = m.WorkflowRound,
                fromAgent = m.FromAgent,
                toAgent = m.ToAgent,
                body = m.Body,
                // Perché il passo si rifà: il motivo di un rifiuto o la nota di un ritorno (D17). L'agente la riceve partendo.
                reworkNote = m.ReworkNote,
                createdAt = m.CreatedAt,
                runId = m.RunId,
                step,
                agentFilePath = agent?.AgentFilePath,
                // A chi lo si può passare: chi risponde dello stesso agente con te (W22).
                passTo = m.WorkflowRound == null ? new List<object>() : TeamMates(m, team),
                // Il primo disponibile (17/12/2026): a chi è aperto lo step, me compreso; vuoto se ne risponde uno solo.
                openTo = OpenTo(m, team),
                // Gli entry point del passo: che cosa il responsabile deve (o può) scrivere prima di avviarlo (01/12/2026).
                entries = _workflow.EntryPoints(m).Select(e => new { id = e.Id, label = e.Label, required = e.Required, value = e.Value }).ToList(),
                // La scheda del passo per chi ne risponde (11/12/2026): chi passa il lavoro, ingressi con l'origine, consegne.
                sheet = _workflow.StepSheet(m),
                // La sua scelta: i passi di questo agente partono da soli (D7).
                autoStart = _workflow.AutoStart(m.ProjectPath, m.ToAgent),
            };
        }

        /// <summary>
        /// Il primo disponibile: l'ha preso un altro. Non è un guasto: 409 con chi e da quando; la richiesta è già ritirata.
        /// </summary>
        private IActionResult TakenConflict(MdExplorer.Services.AgentRun.StepTakenException taken, AgentMessage m)
            => Conflict(new { error = taken.Message, taken = new { by = taken.By, name = NameOf(Team(m), taken.By), at = taken.At } });

        /// <summary>Chi risponde dell'agente del messaggio, dalla tabella dei responsabili (letta una volta).</summary>
        private IReadOnlyList<AgentOwnerPerson> Team(AgentMessage m)
        {
            try
            {
                var ownership = HttpContext?.RequestServices?.GetService(typeof(MdExplorer.Services.IProjectOwnershipService)) as MdExplorer.Services.IProjectOwnershipService;
                return AgentOwnerRule.Decide(ownership?.GetActiveOwnership(m.ProjectPath), m.ToAgent, Me(m.ProjectPath)).Owners;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "[Mailbox] responsabili di '{Agent}' per {Id} non letti", m.ToAgent, m.Id);
                return Array.Empty<AgentOwnerPerson>();
            }
        }

        private string Me(string projectPath)
            => (HttpContext?.RequestServices?.GetService(typeof(MdExplorer.Services.Federation.IEffectiveOwnerIdentity)) as MdExplorer.Services.Federation.IEffectiveOwnerIdentity)
                ?.ResolveEmail(projectPath);

        private static string NameOf(IReadOnlyList<AgentOwnerPerson> team, string email)
            => string.IsNullOrWhiteSpace(email) ? null : team.FirstOrDefault(o => string.Equals(o.Email, email, StringComparison.OrdinalIgnoreCase))?.Name;

        private List<object> OpenTo(AgentMessage m, IReadOnlyList<AgentOwnerPerson> team)
        {
            try
            {
                return (_workflow?.OpenTo(m) ?? Array.Empty<string>())
                    .Select(e => (object)new { name = NameOf(team, e), email = e }).ToList();
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "[Mailbox] a chi è aperto lo step di {Id}: non letto", m.Id);
                return new List<object>();
            }
        }

        private List<object> TeamMates(AgentMessage m, IReadOnlyList<AgentOwnerPerson> team)
        {
            var me = Me(m.ProjectPath);
            return team.Where(o => !string.Equals(o.Email, me, StringComparison.OrdinalIgnoreCase))
                .Select(o => (object)new { name = o.Name, email = o.Email }).ToList();
        }

        [HttpGet("conversations")]
        public IActionResult Conversations([FromQuery] string? projectPath, [FromQuery] int take = DefaultTake)
        {
            try
            {
                _session.BeginTransaction();
                var allConvs = _session.GetDal<AgentConversation>().GetList()
                    .OrderByDescending(c => c.LastActivityAt)
                    .ToList();
                _session.Commit();

                var convs = allConvs.AsEnumerable();
                if (!string.IsNullOrWhiteSpace(projectPath))
                    convs = convs.Where(c => AgentPathComparer.Equals(c.ProjectPath, projectPath));

                var ordered = convs
                    .Take(Math.Clamp(take, 1, 500))
                    .ToList();

                // Messaggi dei soli thread in pagina (IN a livello SQL, non l'intera tabella),
                // per contare e ricavare i partecipanti.
                var ids = ordered.Select(c => c.Id).ToList();
                _session.BeginTransaction();
                var pageMsgs = ids.Count == 0
                    ? new List<AgentMessage>()
                    : _session.GetDal<AgentMessage>().GetList()
                        .Where(m => ids.Contains(m.ConversationId))
                        .ToList();
                _session.Commit();
                var msgsByConv = pageMsgs
                    .GroupBy(m => m.ConversationId)
                    .ToDictionary(g => g.Key, g => g.ToList());

                var items = ordered.Select(c =>
                {
                    msgsByConv.TryGetValue(c.Id, out var msgs);
                    msgs ??= new List<AgentMessage>();
                    var participants = msgs
                        .SelectMany(m => new[] { m.FromAgent, m.ToAgent })
                        .Where(n => !string.IsNullOrWhiteSpace(n))
                        .Distinct(StringComparer.OrdinalIgnoreCase)
                        .OrderBy(n => n, StringComparer.OrdinalIgnoreCase)
                        .ToList();
                    return new
                    {
                        id = c.Id,
                        projectPath = c.ProjectPath,
                        startedBy = c.StartedBy,
                        status = c.Status,
                        hopCount = c.HopCount,
                        hopLimit = c.HopLimit,
                        messageCount = msgs.Count,
                        participants,
                        startedAt = c.StartedAt,
                        lastActivityAt = c.LastActivityAt,
                        federationId = c.FederationId,
                        remoteOwner = c.RemoteOwner,
                        remoteAgent = c.RemoteAgent,
                        scope = c.Scope,
                        federated = c.FederationId != null,
                    };
                }).ToList();

                return Ok(new { conversations = items });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "[Mailbox] Conversations query fallita");
                return StatusCode(500, new { error = ex.Message });
            }
        }

        /// <summary>I messaggi di un thread, dal più vecchio al più recente (ordine di lettura).</summary>
        [HttpGet("conversations/{conversationId}/messages")]
        public IActionResult ConversationMessages(Guid conversationId)
        {
            try
            {
                _session.BeginTransaction();
                var conv = _session.GetDal<AgentConversation>().GetList()
                    .FirstOrDefault(c => c.Id == conversationId);
                var threadMsgs = conv == null
                    ? new List<AgentMessage>()
                    : _session.GetDal<AgentMessage>().GetList()
                        .Where(m => m.ConversationId == conversationId)
                        .OrderBy(m => m.CreatedAt)
                        .ToList();
                _session.Commit();
                if (conv == null)
                    return NotFound(new { error = UiText.Say($"Conversazione '{conversationId}' non trovata.", $"Conversation '{conversationId}' not found.") });

                var messages = threadMsgs
                    .Select(m => new
                    {
                        id = m.Id,
                        fromAgent = m.FromAgent,
                        toAgent = m.ToAgent,
                        body = m.Body,
                        topics = AgentTopics.Split(m.Topics),
                        state = m.State,
                        createdAt = m.CreatedAt,
                        processedAt = m.ProcessedAt,
                        readAt = m.ReadAt,
                        error = m.Error,
                    })
                    .ToList();

                return Ok(new
                {
                    conversation = new
                    {
                        id = conv.Id,
                        projectPath = conv.ProjectPath,
                        startedBy = conv.StartedBy,
                        status = conv.Status,
                        hopCount = conv.HopCount,
                        hopLimit = conv.HopLimit,
                        startedAt = conv.StartedAt,
                        lastActivityAt = conv.LastActivityAt,
                        federationId = conv.FederationId,
                        remoteOwner = conv.RemoteOwner,
                        remoteAgent = conv.RemoteAgent,
                        scope = conv.Scope,
                        federated = conv.FederationId != null,
                    },
                    messages,
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "[Mailbox] ConversationMessages query fallita");
                return StatusCode(500, new { error = ex.Message });
            }
        }

        /// <summary>
        /// Kill switch (§9): l'umano termina un thread. Il mailbox già rifiuta ogni
        /// accodamento successivo su una conversazione <c>killed</c>. Idempotente.
        /// </summary>
        [HttpPost("conversations/{conversationId}/kill")]
        public IActionResult Kill(Guid conversationId)
        {
            try
            {
                var dal = _session.GetDal<AgentConversation>();
                _session.BeginTransaction();
                var conv = dal.GetList().FirstOrDefault(c => c.Id == conversationId);
                if (conv == null)
                {
                    _session.Commit();
                    return NotFound(new { error = UiText.Say($"Conversazione '{conversationId}' non trovata.", $"Conversation '{conversationId}' not found.") });
                }

                var wasKilled = conv.Status == AgentConversation.StatusEnum.Killed;
                if (!wasKilled)
                {
                    conv.Status = AgentConversation.StatusEnum.Killed;
                    conv.LastActivityAt = DateTime.UtcNow;
                    dal.Save(conv);
                }
                _session.Commit();
                if (!wasKilled)
                    _logger.LogInformation("[Mailbox] Conversazione {Conv} terminata (killed) dall'umano", conversationId);
                return Ok(new { status = conv.Status });
            }
            catch (Exception ex)
            {
                _session.Rollback();
                _logger.LogError(ex, "[Mailbox] Kill fallito per {Conv}", conversationId);
                return StatusCode(500, new { error = ex.Message });
            }
        }

        /// <summary>
        /// Riapertura di un thread <c>exhausted</c> (§9): solo l'umano, hop azzerati, torna
        /// <c>active</c>. Fail-loud su stati diversi da exhausted (un thread active/killed non
        /// si "riapre").
        /// </summary>
        [HttpPost("conversations/{conversationId}/reopen")]
        public IActionResult Reopen(Guid conversationId)
        {
            try
            {
                var dal = _session.GetDal<AgentConversation>();
                _session.BeginTransaction();
                var conv = dal.GetList().FirstOrDefault(c => c.Id == conversationId);
                if (conv == null)
                {
                    _session.Commit();
                    return NotFound(new { error = UiText.Say($"Conversazione '{conversationId}' non trovata.", $"Conversation '{conversationId}' not found.") });
                }

                if (conv.Status != AgentConversation.StatusEnum.Exhausted)
                {
                    _session.Commit();
                    return UnprocessableEntity(new { error = UiText.Say($"Solo una conversazione 'exhausted' può essere riaperta (stato attuale: '{conv.Status}').", $"Only an 'exhausted' conversation can be reopened (current state: '{conv.Status}').") });
                }

                conv.Status = AgentConversation.StatusEnum.Active;
                conv.HopCount = 0;
                conv.LastActivityAt = DateTime.UtcNow;
                dal.Save(conv);
                _session.Commit();
                _logger.LogInformation("[Mailbox] Conversazione {Conv} riaperta dall'umano (hop azzerati)", conversationId);
                return Ok(new { status = conv.Status, hopCount = conv.HopCount });
            }
            catch (Exception ex)
            {
                _session.Rollback();
                _logger.LogError(ex, "[Mailbox] Reopen fallito per {Conv}", conversationId);
                return StatusCode(500, new { error = ex.Message });
            }
        }

        private void MarkThreadToUserRead(Guid convId)
        {
            try
            {
                var dal = _session.GetDal<AgentMessage>();
                _session.BeginTransaction();
                var open = dal.GetList()
                    .Where(m => m.ConversationId == convId
                                && m.ToAgent == ConversationHopGuard.UserRecipient
                                && m.ReadAt == null)
                    .ToList();
                var now = DateTime.UtcNow;
                foreach (var m in open) { m.ReadAt = now; dal.Save(m); }
                _session.Commit();
            }
            catch (Exception ex)
            {
                _session.Rollback();
                _logger.LogWarning(ex, "[Mailbox] Marcatura letti del thread {Conv} fallita (best-effort)", convId);
            }
        }

        // Il confronto path (AgentPathComparer normalizza) non è traducibile in SQL: si
        // applica in memoria, sempre su un set già ridotto dai filtri SQL.
        private static IEnumerable<AgentMessage> FilterByProject(IEnumerable<AgentMessage> messages, string projectPath)
            => string.IsNullOrWhiteSpace(projectPath)
                ? messages
                : messages.Where(m => AgentPathComparer.Equals(m.ProjectPath, projectPath));

        /// <summary>Ciò che serve a dire, per ogni messaggio, cosa la persona può rispondere e se può farlo adesso.</summary>
        private sealed class MailContext
        {
            /// <summary>I turni lanciati a mano in una copia, di cui si conoscono i valori.</summary>
            public HashSet<string> Launches { get; } = new(StringComparer.OrdinalIgnoreCase);
            /// <summary>Per turno di lavoro: lo stato della richiesta di approvazione del suo artefatto.</summary>
            public Dictionary<string, string> ArtifactByRun { get; } = new(StringComparer.OrdinalIgnoreCase);
            /// <summary>Gli agenti la cui scheda dichiara risposte (chiave: progetto + nome).</summary>
            public HashSet<string> DeclaresReplies { get; } = new(StringComparer.OrdinalIgnoreCase);
            /// <summary>Per turno di lavoro: i lavori che quel turno ha chiesto ad altri agenti, con lo stato di ciascuno.</summary>
            public Dictionary<string, List<object>> AwaitedByRun { get; } = new(StringComparer.OrdinalIgnoreCase);
        }

        /// <summary>
        /// A che punto è un lavoro chiesto a un altro agente, per chi lo aspetta. Deriva da due fatti certi: lo
        /// stato dell'incarico e la richiesta di approvazione che quell'incarico ha prodotto.
        /// </summary>
        private static string AwaitedState(AgentMessage assignment, AgentMergeRequest artifact)
        {
            // Prima di lavorare, l'incarico può aspettare il responsabile dell'agente; e lui può non avviarlo.
            if (assignment.State == AgentMessage.StateEnum.Pending && assignment.DeferredReason == AgentMessage.DeferredReasonEnum.AwaitingOwner)
                return "tostart";
            if (assignment.State == AgentMessage.StateEnum.Failed && assignment.OwnerDeclinedAt != null)
                return "declined";
            var running = assignment.State == AgentMessage.StateEnum.Pending || assignment.State == AgentMessage.StateEnum.Delivered;
            if (artifact?.Status == AgentMergeRequest.StatusEnum.Rejected) return running ? "reworking" : "rejected";
            if (running) return "working";
            if (assignment.State == AgentMessage.StateEnum.Failed) return "failed";
            if (artifact == null) return "done";
            if (artifact.Status == AgentMergeRequest.StatusEnum.Pending) return "approval";
            if (artifact.Status == AgentMergeRequest.StatusEnum.Merged) return "approved";
            return "failed";
        }

        private MailContext ReadMailContext(IReadOnlyCollection<AgentMessage> messages)
        {
            var context = new MailContext();
            var runs = messages.Select(m => m.RunId).Where(r => !string.IsNullOrEmpty(r)).ToHashSet(StringComparer.OrdinalIgnoreCase);
            if (runs.Count > 0)
            {
                _session.BeginTransaction();
                foreach (var r in _session.GetDal<AgentMergeRequest>().GetList().ToList()
                             .Where(r => !string.IsNullOrEmpty(r.RunId) && runs.Contains(r.RunId)))
                    context.ArtifactByRun[r.RunId] = r.Status;
                context.Launches.UnionWith(_session.GetDal<AgentLaunch>().GetList().Select(l => l.RunId).ToList().Where(runs.Contains));
                _session.Commit();
            }
            if (runs.Count > 0)
            {
                // Ciò che ogni turno ha chiesto ad altri agenti, e a che punto è: per chi aspetta.
                _session.BeginTransaction();
                var assignments = _session.GetDal<AgentMessage>().GetList().ToList()
                    .Where(m => !string.IsNullOrEmpty(m.RunId) && runs.Contains(m.RunId)
                                && !string.Equals(m.ToAgent, ConversationHopGuard.UserRecipient, StringComparison.OrdinalIgnoreCase))
                    .OrderBy(m => m.CreatedAt).ToList();
                var byTrigger = _session.GetDal<AgentMergeRequest>().GetList().ToList()
                    .Where(r => !string.IsNullOrEmpty(r.TriggerMessageId))
                    .GroupBy(r => r.TriggerMessageId, StringComparer.OrdinalIgnoreCase)
                    .ToDictionary(g => g.Key, g => g.OrderByDescending(r => r.CreatedAt).First(), StringComparer.OrdinalIgnoreCase);
                _session.Commit();
                foreach (var a in assignments)
                {
                    byTrigger.TryGetValue(a.Id.ToString(), out var artifact);
                    if (!context.AwaitedByRun.TryGetValue(a.RunId, out var list))
                        context.AwaitedByRun[a.RunId] = list = new List<object>();
                    var state = AwaitedState(a, artifact);
                    var note = state == "declined" ? a.Error : artifact?.Status == AgentMergeRequest.StatusEnum.Rejected ? artifact.Note : null;
                    list.Add(new { messageId = a.Id, agent = a.ToAgent, state, note });
                }
            }

            // I giri che il pulsante sotto un messaggio ha aperto: chi l'ha premuto li segue da lì, passo per passo (dal registro).
            foreach (var m in messages.Where(m => !string.IsNullOrEmpty(m.RunId) && m.Replies != null && !context.AwaitedByRun.ContainsKey(m.RunId)))
            {
                try
                {
                    var progress = _workflow.ProgressOfRun(m.ProjectPath, m.RunId);
                    if (progress.Count > 0)
                        context.AwaitedByRun[m.RunId] = progress.Select(p => (object)new
                        {
                            messageId = p.Id, agent = p.Agent, person = p.Person, state = p.State, note = p.Note,
                            label = p.Label, owner = p.Owner, round = p.Round, silent = p.Silent,
                        }).ToList();
                }
                catch (Exception ex) { _logger.LogWarning(ex, "[Mailbox] avanzamento del giro per {Run} non letto", m.RunId); }
            }

            foreach (var projectPath in messages.Select(m => m.ProjectPath).Where(p => !string.IsNullOrEmpty(p)).Distinct())
                foreach (var e in _registry.GetCatalog(projectPath).Where(e => e.DeclaresReplies))
                    context.DeclaresReplies.Add(projectPath + "\n" + e.Name);
            return context;
        }

        private object ToInboxDto(AgentMessage m) => ToInboxDto(m, null);

        /// <summary>Il turno di questo messaggio ha una consegna: per un «finito senza file», è arrivata rieseguendolo.</summary>
        private static bool HasArtifact(AgentMessage m, MailContext context)
            => context != null && !string.IsNullOrEmpty(m.RunId) && context.ArtifactByRun.ContainsKey(m.RunId);

        private object ToInboxDto(AgentMessage m, MailContext context) => new
        {
            // Le risposte che l'agente propone: i pulsanti sotto il messaggio.
            replies = string.IsNullOrWhiteSpace(m.Replies)
                ? new List<MdExplorer.Features.Agents.ResolvedReply>()
                : System.Text.Json.JsonSerializer.Deserialize<List<MdExplorer.Features.Agents.ResolvedReply>>(m.Replies),
            // La scheda dell'agente dichiara le sue risposte: allora non c'è un campo libero, perché promettere
            // una conversazione a un agente che accetta solo quelle sarebbe falso.
            declaresReplies = MdExplorer.Features.Agents.AgentTexts.IsWorkflowQuestion(m.TriggerSource)
                              || context != null && context.DeclaresReplies.Contains(m.ProjectPath + "\n" + m.FromAgent),
            // Il «tocca a te» di un passo di una persona: i pulsanti sono i suoi esiti e chiudono il passo.
            personStep = MdExplorer.Features.Agents.AgentTexts.IsWorkflowQuestion(m.TriggerSource),
            // Un agente lanciato a mano che ha finito senza consegnare file: da fare finché non si apre.
            nothingDelivered = m.TriggerSource == MdExplorer.Features.Agents.AgentTexts.NothingDeliveredSource && !HasArtifact(m, context),
            // Il lancio da cui si può entrare nella sua copia per rieseguirlo; null = non c'è (di una versione precedente).
            launchRun = m.TriggerSource == MdExplorer.Features.Agents.AgentTexts.NothingDeliveredSource && !HasArtifact(m, context)
                && context != null && context.Launches.Contains(m.RunId ?? "") ? m.RunId : null,
            // Un lavoro andato male, di qualunque tipo: la riga è rossa.
            failed = MdExplorer.Features.Agents.AgentTexts.IsFailure(m.TriggerSource)
                && !(m.TriggerSource == MdExplorer.Features.Agents.AgentTexts.NothingDeliveredSource && HasArtifact(m, context)),
            // «Rifai o tieni?» dopo un ritorno a un passo precedente (D17): i pulsanti decidono, non chiudono un passo.
            recheck = m.TriggerSource == MdExplorer.Features.Agents.AgentTexts.RecheckSource,
            // L'artefatto del turno che ha scritto questo messaggio: pending = ancora da decidere, rejected =
            // rifiutato. In entrambi i casi non si risponde (vedi Reply). null = nessun artefatto.
            artifact = context != null && !string.IsNullOrEmpty(m.RunId) && context.ArtifactByRun.TryGetValue(m.RunId, out var artifactStatus)
                ? artifactStatus : null,
            // I lavori che questo turno ha chiesto ad altri agenti, con il loro stato: per chi li aspetta.
            awaited = context != null && !string.IsNullOrEmpty(m.RunId) && context.AwaitedByRun.TryGetValue(m.RunId, out var awaitedWorks)
                ? awaitedWorks : new List<object>(),
            id = m.Id,
            conversationId = m.ConversationId,
            fromAgent = m.FromAgent,
            projectPath = m.ProjectPath,
            body = m.Body,
            bodyPreview = Preview(m.Body),
            // Un messaggio molto lungo si segnala: è intero, qui e nel registro del giro.
            longKb = MdExplorer.Features.Agents.Workflow.Scheduler.RoundMessage.LongKb(m.Body),
            topics = AgentTopics.Split(m.Topics),
            createdAt = m.CreatedAt,
            readAt = m.ReadAt,
            read = m.ReadAt != null,
            archived = m.ArchivedAt != null,
            runId = m.RunId,
            // A un messaggio con pulsanti la persona ha già risposto: non è più «da fare» (P1).
            answered = HasReplies(m) && Answered(m),
            // D20: il giro del passo, e se il passo si chiude dalla copia del giro («Entra nel giro»).
            workflowRound = m.WorkflowRound,
            roundCopy = m.TriggerSource == MdExplorer.Features.Agents.AgentTexts.PersonStepSource && !string.IsNullOrEmpty(m.WorkflowRound)
                        && !string.Equals(_workflow.RoundWorkFolder(m.ProjectPath, m.WorkflowRound), m.ProjectPath, StringComparison.Ordinal),
        };

        private static string Preview(string body)
            => string.IsNullOrEmpty(body) || body.Length <= BodyPreviewMax
                ? body
                : body.Substring(0, BodyPreviewMax) + "…";
    }

    /// <summary>
    /// Corpo della risposta umana. Campi nullable di proposito (memoria
    /// <c>dto_nullable_implicit_required</c>): con reference type non-nullable la validazione
    /// automatica di <c>[ApiController]</c> risponderebbe 400 con messaggi generici prima dei
    /// nostri controlli fail-loud espliciti.
    /// </summary>
    public class StartAssignmentRequest
    {
        /// <summary>Le indicazioni del responsabile: l'agente le riceve insieme all'incarico.</summary>
        public string? Note { get; set; }
        /// <summary>claude, copilot, opencode, codex; vuoto = quello della scheda o del progetto.</summary>
        public string? Provider { get; set; }
        public string? Model { get; set; }
        /// <summary>Gli entry point del passo, per ingresso (01/12/2026): quelli obbligatori servono tutti.</summary>
        public Dictionary<string, string>? Entries { get; set; }
        /// <summary>«D'ora in poi i passi di questo agente partono da soli»: la scelta del responsabile; null = non toccarla.</summary>
        public bool? AutoStart { get; set; }
    }

    public class AutoStartRequest
    {
        public string? ProjectPath { get; set; }
        public string? Agent { get; set; }
        public bool Enabled { get; set; }
    }

    public class DeclineAssignmentRequest
    {
        public string? Reason { get; set; }
    }

    public class MailboxReplyRequest
    {
        public string? ConversationId { get; set; }
        public string? Body { get; set; }
        /// <summary>true = un pulsante: <c>Body</c> è il messaggio di una delle risposte proposte. Altrimenti testo libero.</summary>
        public bool? Choice { get; set; }
        /// <summary>Il messaggio a cui si risponde. Senza, l'ultimo che un agente ha scritto alla persona nel thread.</summary>
        public string? MessageId { get; set; }
        /// <summary>Con un workflow: a chi va ogni passo che il pulsante fa partire (id del passo → email), per gli agenti di un team.</summary>
        public Dictionary<string, string>? Assign { get; set; }
        /// <summary>L'esito del passo di una persona: i valori che porta (nome → valore), scritti da lei.</summary>
        public Dictionary<string, string>? Values { get; set; }
    }

    public class ArchiveManyRequest
    {
        public List<Guid>? MessageIds { get; set; }
    }

    public class PassAssignmentRequest
    {
        /// <summary>L'email del collega che risponde dello stesso agente.</summary>
        public string? To { get; set; }
        public string? Note { get; set; }
    }
}
