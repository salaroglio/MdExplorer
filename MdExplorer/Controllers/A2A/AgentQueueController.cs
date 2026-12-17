using System;
using System.Linq;
using Ad.Tools.Dal.Extensions;
using MdExplorer.Abstractions.DB;
using MdExplorer.Abstractions.Entities.UserDB;
using MdExplorer.Features.Agents;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using MdExplorer.Features.Services;

namespace MdExplorer.Controllers.A2A
{
    /// <summary>
    /// La coda di lavoro di un singolo agente (§12.5 / Fase 6d): i messaggi ancora da
    /// consegnare — inclusi quelli <b>parcheggiati</b> (deferred:resources/maintenance/user) —
    /// e le richieste federate in attesa di gate a lui indirizzate. Dà all'umano la vista e le
    /// leve (forza-ora, scarta) sul perché un agente non sta ancora girando. Loopback + R12.
    /// </summary>
    [ApiController]
    [Route("api/A2A/agents")]
    public class AgentQueueController : ControllerBase
    {
        private const int BodyPreviewMax = 200;

        private readonly IUserSettingsDB _session;
        private readonly ILogger<AgentQueueController> _logger;
        private readonly MdExplorer.Services.AgentRun.IAgentWorkflowExecutor _workflow;

        public AgentQueueController(IUserSettingsDB session, ILogger<AgentQueueController> logger,
            MdExplorer.Services.AgentRun.IAgentWorkflowExecutor workflow)
        {
            _session = session;
            _logger = logger;
            _workflow = workflow;
        }

        [HttpGet("{name}/queue")]
        public IActionResult Queue(string name, [FromQuery] string? projectPath)
        {
            if (string.IsNullOrWhiteSpace(name))
                return BadRequest(new { error = UiText.Say("name è obbligatorio.", "name is required.") });

            try
            {
                // Stato filtrato a livello SQL (i non-conclusi sono pochi); nome agente
                // (case-insensitive) e path (normalizzato) in memoria sul set ridotto.
                // Letture in transazione esplicita (igiene della sessione UserDB).
                _session.BeginTransaction();
                var openMessages = _session.GetDal<AgentMessage>().GetList()
                    .Where(m => m.State == AgentMessage.StateEnum.Pending || m.State == AgentMessage.StateEnum.Delivered)
                    .ToList();
                var pendingRequests = _session.GetDal<FederationRequest>().GetList()
                    .Where(r => r.Status == FederationRequest.StatusEnum.Pending)
                    .ToList();
                _session.Commit();

                // Messaggi non conclusi per l'agente (pending/delivered), col motivo del parcheggio.
                var messages = openMessages
                    .Where(m => string.Equals(m.ToAgent, name, StringComparison.OrdinalIgnoreCase)
                                && (string.IsNullOrWhiteSpace(projectPath) || AgentPathComparer.Equals(m.ProjectPath, projectPath)))
                    .OrderBy(m => m.CreatedAt)
                    .Select(m => new
                    {
                        id = m.Id,
                        conversationId = m.ConversationId,
                        fromAgent = m.FromAgent,
                        state = m.State,
                        deferredReason = m.DeferredReason,
                        // Uno step di un workflow in attesa di «Avvia»: parte solo dalla posta, con la presa in carico.
                        workflowStep = IsHeldWorkflowStep(m),
                        topics = AgentTopics.Split(m.Topics),
                        bodyPreview = Preview(m.Body),
                        attempts = m.Attempts,
                        createdAt = m.CreatedAt,
                        nextAttemptAt = m.NextAttemptAt,
                    })
                    .ToList();

                // Richieste federate in attesa di gate, a lui indirizzate.
                var federated = pendingRequests
                    .Where(r => string.Equals(r.TargetAgent, name, StringComparison.OrdinalIgnoreCase)
                                && (string.IsNullOrWhiteSpace(projectPath) || AgentPathComparer.Equals(r.ProjectPath, projectPath)))
                    .OrderBy(r => r.CreatedAt)
                    .Select(r => new
                    {
                        id = r.Id,
                        fromOwner = r.FromOwner,
                        fromAgent = r.FromAgent,
                        scope = r.Scope,
                        message = r.Message,
                        createdAt = r.CreatedAt,
                    })
                    .ToList();

                return Ok(new { agent = name, messages, federatedPending = federated });
            }
            catch (Exception ex)
            {
                // Rollback come in Force/Discard: una transazione appesa sulla sessione UserDB
                // condivisa può rompere il Commit di un controller successivo (igiene sessione).
                _session.Rollback();
                _logger.LogError(ex, "[AgentQueue] query fallita per '{Agent}'", name);
                return StatusCode(500, new { error = ex.Message });
            }
        }

        /// <summary>
        /// Forza-ora un messaggio parcheggiato: azzera l'attesa e il motivo, e marca
        /// <c>ForcedAt</c> così il dispatcher <b>salta i differimenti di politica</b>
        /// (maintenance/user) fino alla conclusione — senza il flag la policy rileggerebbe la
        /// stessa condizione e riparcheggerebbe subito (no-op silenzioso). Il tetto risorse
        /// resta. Vale solo per un messaggio ancora <c>pending</c> (non scavalca il gate
        /// federato, che vive in FederationRequest, non qui).
        /// </summary>
        [HttpPost("queue/{messageId}/force")]
        public IActionResult Force(Guid messageId)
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
                if (msg.State != AgentMessage.StateEnum.Pending)
                {
                    _session.Commit();
                    return UnprocessableEntity(new { error = UiText.Say($"Solo un messaggio 'pending' può essere forzato (stato: '{msg.State}').", $"Only a 'pending' message can be forced (state: '{msg.State}').") });
                }

                // Uno step di un workflow parte solo con «Avvia» nella posta: lì si prende in carico e il registro scrive «avviato».
                if (IsHeldWorkflowStep(msg))
                {
                    _session.Commit();
                    return Conflict(new { error = UiText.Say(
                        "Step di un workflow: avvio dalla posta.",
                        "Workflow step: start it from the mail.") });
                }
                msg.NextAttemptAt = null;
                msg.DeferredReason = null;
                msg.ForcedAt = DateTime.UtcNow;
                dal.Save(msg);
                _session.Commit();
                _logger.LogInformation("[AgentQueue] messaggio {Id} forzato (riprova immediata)", messageId);
                return Ok(new { forced = true });
            }
            catch (Exception ex)
            {
                _session.Rollback();
                _logger.LogError(ex, "[AgentQueue] force fallito per {Id}", messageId);
                return StatusCode(500, new { error = ex.Message });
            }
        }

        /// <summary>Scarta un messaggio in coda: marcato <c>failed</c>, non verrà consegnato.</summary>
        [HttpPost("queue/{messageId}/discard")]
        public IActionResult Discard(Guid messageId)
        {
            // Il passo di un giro lo scarta solo chi ne risponde: il registro del giro lo scrive un computer solo. Si chiede
            // FUORI dalla transazione, come per «Rifiuta» nella posta.
            _session.BeginTransaction();
            var peek = _session.GetDal<AgentMessage>().GetList().FirstOrDefault(m => m.Id == messageId);
            _session.Commit();
            var notYours = peek?.WorkflowRound != null ? _workflow.NotYours(peek) : null;
            if (notYours != null)
                return Conflict(new { error = notYours });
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
                // Solo un messaggio ANCORA in coda (pending) si può scartare. Un 'delivered' è
                // GIÀ in esecuzione (turno LLM partito): scartarlo non ferma il run e verrebbe
                // sovrascritto dal dispatcher a fine turno (MarkProcessed) — fail-loud invece di
                // illudere l'utente che l'agente non girerà.
                if (msg.State != AgentMessage.StateEnum.Pending)
                {
                    _session.Commit();
                    return UnprocessableEntity(new { error = UiText.Say($"Solo un messaggio 'pending' può essere scartato (stato: '{msg.State}'): un messaggio già in consegna non si ferma dalla coda.", $"Only a 'pending' message can be discarded (state: '{msg.State}'): a message already being delivered cannot be stopped from the queue.") });
                }

                msg.State = AgentMessage.StateEnum.Failed;
                msg.DeferredReason = null;
                msg.ForcedAt = null;
                msg.ProcessedAt = DateTime.UtcNow;
                msg.Error = "Scartato dall'utente dalla coda dell'agente.";
                dal.Save(msg);
                _session.Commit();
                _logger.LogInformation("[AgentQueue] messaggio {Id} scartato dall'utente", messageId);
                // R7 della valutazione del 07/11: il passo di un giro scartato va nel registro come «non avviato», come
                // «Rifiuta» nella posta. Se il passo è facoltativo, chi lo aspetta parte; altrimenti resta fermo e lo si vede.
                if (msg.WorkflowRound != null)
                {
                    try { _workflow.OnOwnerDeclined(msg, UiText.Say("Scartato dalla coda dell'agente.", "Discarded from the agent's queue.")); }
                    catch (Exception ex) { _logger.LogError(ex, "[AgentQueue] scarto di {Id} non registrato nel giro {Round}", messageId, msg.WorkflowRound); }
                }
                return Ok(new { discarded = true });
            }
            catch (Exception ex)
            {
                _session.Rollback();
                _logger.LogError(ex, "[AgentQueue] discard fallito per {Id}", messageId);
                return StatusCode(500, new { error = ex.Message });
            }
        }

        private static string Preview(string body)
            => string.IsNullOrEmpty(body) || body.Length <= BodyPreviewMax
                ? body
                : body.Substring(0, BodyPreviewMax) + "…";
        /// <summary>Step di un workflow che aspetta «Avvia» nella posta: non si forza dalla coda.</summary>
        private static bool IsHeldWorkflowStep(AgentMessage m)
            => m.WorkflowRound != null && m.DeferredReason == AgentMessage.DeferredReasonEnum.AwaitingOwner;
    }
}
