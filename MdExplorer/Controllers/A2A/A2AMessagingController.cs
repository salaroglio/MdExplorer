using System;
using System.Collections.Generic;
using System.Linq;
using Ad.Tools.Dal.Extensions;
using MdExplorer.Abstractions.DB;
using MdExplorer.Abstractions.Entities.UserDB;
using MdExplorer.Features.Agents;
using MdExplorer.Features.Federation;
using MdExplorer.Services;
using MdExplorer.Services.AgentRegistry;
using MdExplorer.Services.AgentRun;
using MdExplorer.Services.Federation;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging;
using MdExplorer.Features.Services;

namespace MdExplorer.Controllers.A2A
{
    /// <summary>
    /// Il canale <b>autenticato</b> agente→agente (§7 passo 6, R2). Un agente svegliato da
    /// un messaggio riceve un <c>RunToken</c> nell'ambiente del suo processo; i tool MCP
    /// <c>SendAgentMessage</c>/<c>ListAgents</c> lo presentano qui nell'header
    /// <c>X-MDE-Run-Token</c>. Il Service risale all'identità certificata (<see cref="RunTokenClaims"/>)
    /// e <b>il mittente è quello — non un campo del body</b>: lo spoofing è strutturalmente
    /// impossibile. Il contesto conversazione è quello del token, così gli hop del fan-out
    /// si accumulano e il guardrail anti-loop non è aggirabile. Loopback-only + guardia R12.
    /// </summary>
    [ApiController]
    [Route("api/A2A/messages")]
    public class A2AMessagingController : ControllerBase
    {
        public const string RunTokenHeader = "X-MDE-Run-Token";

        // Tetto anti-flood del ramo agente→umano (§9): l'escalation è hop-esente e senza
        // whitelist, quindi questo è l'unico limite. Conta i non-letti della conversazione:
        // l'umano che legge/risponde libera il budget, un agente in loop si ferma qui.
        private const int MaxUnreadUserMessagesPerConversation = 10;

        private readonly IRunTokenStore _tokens;
        private readonly IAgentRegistryService _registry;
        private readonly IAgentMailbox _mailbox;
        private readonly IProjectOwnershipService _ownership;
        private readonly IFederationSender _federationSender;
        private readonly IUserSettingsDB _session;
        private readonly MdExplorer.Services.AgentRun.IAgentWorktreeManager _worktree;
        private readonly MdExplorer.Services.AgentRun.IAgentWorktreePreference _worktreePref;
        private readonly MdExplorer.Services.AgentRun.ISubmoduleGateService _submoduleGate;
        private readonly IProjectMetadataService _projectMetadata;
        private readonly MdExplorer.Services.Federation.IEffectiveOwnerIdentity _effectiveIdentity;
        private readonly IHubContext<MdExplorer.Hubs.MonitorMDHub> _hubContext;
        private readonly ILogger<A2AMessagingController> _logger;
        private readonly MdExplorer.Services.AgentRun.IAgentWakeGuard _wakeGuard;
        private readonly MdExplorer.Services.AgentRun.IAgentWorkflowExecutor _workflow;

        public A2AMessagingController(
            IRunTokenStore tokens,
            IAgentRegistryService registry,
            IAgentMailbox mailbox,
            IProjectOwnershipService ownership,
            IFederationSender federationSender,
            IUserSettingsDB session,
            MdExplorer.Services.AgentRun.IAgentWorktreeManager worktree,
            MdExplorer.Services.AgentRun.IAgentWorktreePreference worktreePref,
            MdExplorer.Services.AgentRun.ISubmoduleGateService submoduleGate,
            IProjectMetadataService projectMetadata,
            MdExplorer.Services.Federation.IEffectiveOwnerIdentity effectiveIdentity,
            IHubContext<MdExplorer.Hubs.MonitorMDHub> hubContext,
            ILogger<A2AMessagingController> logger,
            MdExplorer.Services.AgentRun.IAgentWakeGuard wakeGuard,
            MdExplorer.Services.AgentRun.IAgentWorkflowExecutor workflow)
        {
            _workflow = workflow;
            _wakeGuard = wakeGuard;
            _hubContext = hubContext;
            _tokens = tokens;
            _registry = registry;
            _mailbox = mailbox;
            _ownership = ownership;
            _federationSender = federationSender;
            _session = session;
            _worktree = worktree;
            _worktreePref = worktreePref;
            _submoduleGate = submoduleGate;
            _projectMetadata = projectMetadata;
            _effectiveIdentity = effectiveIdentity;
            _logger = logger;
        }

        /// <summary>Worktree per-agente attivo per il progetto? (opt-in <c>agentCity.useAgentWorktrees</c>, Fase 7c).</summary>
        private bool UseWorktree(string projectPath)
        {
            // Preferenza di MACCHINA (UserDB): vedi AgentWorktreePreference.
            try { return _worktreePref.IsEnabled(projectPath); }
            catch { return false; }
        }

        /// <summary>
        /// Invia un messaggio a un altro cittadino, a nome dell'agente identificato dal
        /// RunToken. Enforce: destinatario cittadino+trusted e la sua whitelist
        /// <c>accepts_messages_from</c> ammette il mittente (§6). Accoda nella mailbox;
        /// la consegna è asincrona (dispatcher).
        /// </summary>
        [HttpPost("send")]
        public async System.Threading.Tasks.Task<IActionResult> Send([FromBody] SendAgentMessageRequest request)
        {
            var claims = ResolveClaims();
            if (claims == null)
                return Unauthorized(new { error = UiText.Say("RunToken assente o non valido: questo endpoint è riservato agli agenti svegliati da un messaggio.", "RunToken missing or invalid: this endpoint is reserved for agents woken by a message.") });

            if (request == null || string.IsNullOrWhiteSpace(request.ToAgent))
                return BadRequest(new { error = UiText.Say("toAgent è obbligatorio.", "toAgent is required.") });
            if (string.IsNullOrWhiteSpace(request.Message))
                return BadRequest(new { error = UiText.Say("message è obbligatorio.", "message is required.") });

            var to = request.ToAgent.Trim();

            // Escalation all'umano (§9): 'user' è sempre un destinatario valido — non è un
            // cittadino, non ha whitelist, e l'escalation non deve mai morire per trust/budget.
            // Salta i controlli su cittadinanza/accepts e accoda (hop esente lato guard). È la
            // metà "la città parla all'umano" della Fase 4.
            if (string.Equals(to, ConversationHopGuard.UserRecipient, StringComparison.OrdinalIgnoreCase))
            {
                // Anti-flood: essendo hop-esente, senza un tetto un agente in loop (o
                // prompt-injected) potrebbe riempire la inbox e affogare le escalation vere.
                if (Guid.TryParse(claims.ConversationId, out var userConvId))
                {
                    _session.BeginTransaction();
                    var unreadInThread = _session.GetDal<AgentMessage>().GetList()
                        .Count(m => m.ConversationId == userConvId
                                    && m.ToAgent == ConversationHopGuard.UserRecipient
                                    && m.ReadAt == null);
                    _session.Commit();
                    if (unreadInThread >= MaxUnreadUserMessagesPerConversation)
                        return StatusCode(429, new { error = UiText.Say($"Tetto messaggi verso l'umano raggiunto ({MaxUnreadUserMessagesPerConversation} non letti in questa conversazione): attendi che l'umano legga o risponda.", $"Limit of messages to the person reached ({MaxUnreadUserMessagesPerConversation} unread in this conversation): wait until the person reads or replies.") });
                }

                // Le risposte proposte alla persona: si risolvono ADESSO dalla scheda del mittente. Una risposta
                // non dichiarata o un valore mancante rifiutano l'invio con il motivo, così l'agente lo corregge:
                // un pulsante rotto nella posta non lo correggerebbe più nessuno.
                string repliesJson = null;
                var sender = _registry.RefreshCatalog(claims.ProjectPath)
                    .FirstOrDefault(e => string.Equals(e.Name, claims.AgentName, StringComparison.OrdinalIgnoreCase));
                // Chi dichiara risposte dice sempre quali valgono adesso, anche nessuna ([]): un null qui è una dimenticanza.
                var notProposed = AgentReplyResolver.MissingProposal(sender?.Replies, request.Replies != null);
                if (notProposed != null)
                {
                    _logger.LogWarning("[A2A/send] {From} -> user rifiutato: risposte dichiarate ma non passate", claims.AgentName);
                    return BadRequest(new { error = notProposed });
                }
                if (request.Replies != null && request.Replies.Count > 0)
                {
                    var resolved = AgentReplyResolver.Resolve(
                        sender?.Replies,
                        request.Replies.Select(r => (IDictionary<string, string>)r),
                        out var replyError);
                    if (resolved == null)
                        return BadRequest(new { error = replyError });
                    repliesJson = System.Text.Json.JsonSerializer.Serialize(resolved);
                }

                var toUser = _mailbox.Enqueue(new EnqueueRequest
                {
                    Replies = repliesJson,
                    ProjectPath = claims.ProjectPath,
                    FromAgent = claims.AgentName,               // R2: mittente certificato
                    ToAgent = ConversationHopGuard.UserRecipient,
                    Body = request.Message,
                    ContextId = claims.ConversationId,          // stesso thread del risveglio
                    Topics = request.Topics,
                    RunId = claims.RunId.ToString("N"),        // il turno che scrive: lega il messaggio alla sua richiesta di approvazione
                });
                if (!toUser.Accepted)
                    return StatusCode(409, new { error = toUser.RejectionReason });

                // Se il turno è uno step di un giro, il messaggio va anche nel registro condiviso (22/12/2026).
                _workflow.RecordMessage(claims, toUser.MessageId, request.Message, repliesJson);

                _logger.LogInformation("[A2A/send] {From} -> user accodato (task {Task}, risposte proposte: {Replies}, turno {Run}, indizi: {Hints})",
                    claims.AgentName, toUser.TaskId, request.Replies?.Count.ToString() ?? "non indicate", claims.RunId.ToString("N"),
                    // Solo le categorie tecniche: il testo parla dei documenti di chi lavora e nel log non va.
                    MdExplorer.Features.Agents.AgentTurnTechnicalSummary.Classify(request.Message) is { Count: > 0 } hints ? string.Join(", ", hints) : "nessuno");
                return Ok(new
                {
                    accepted = true,
                    taskId = toUser.TaskId,
                    conversationId = toUser.ConversationId.ToString(),
                });
            }

            // Ri-validazione del destinatario dalle fonti (§6/§7): la cache non è mai l'autorità.
            var recipient = _registry.RefreshCatalog(claims.ProjectPath)
                .FirstOrDefault(e => e.IsCitizen && string.Equals(e.Name, to, StringComparison.OrdinalIgnoreCase));
            if (recipient == null)
                return NotFound(new { error = UiText.Say($"Destinatario '{to}' non trovato o non cittadino nel progetto.", $"Recipient '{to}' not found or not a citizen of the project.") });
            // L'agente di un collega qui non è abilitato e non deve esserlo: lavora sul computer del collega, e il
            // messaggio ci arriva (il dispatcher lo inoltra). Non fidato E di questo computer: non gli si scrive.
            var worksElsewhere = _wakeGuard.WorksElsewhere(claims.ProjectPath, recipient);
            if (!recipient.Trusted && !worksElsewhere)
                return StatusCode(403, new { error = UiText.Say($"Destinatario '{to}' non è trusted: non è possibile inviargli messaggi.", $"Recipient '{to}' is not trusted: messages cannot be sent to it.") });

            // Il filtro fine del destinatario (§6): la sua whitelist deve ammettere il mittente
            // CERTIFICATO dal token (non un nome dichiarato dal chiamante).
            if (!MessageAuthorization.IsSenderAccepted(recipient.AcceptsMessagesFrom, claims.AgentName))
                return StatusCode(403, new { error = UiText.Say($"'{claims.AgentName}' non è tra i mittenti accettati da '{to}' (accepts_messages_from).", $"'{claims.AgentName}' is not among the senders accepted by '{to}' (accepts_messages_from).") });

            // Il workflow del progetto, se c'è, è la regola di come si passa il lavoro: un passaggio che non descrive non
            // parte, e l'agente sa perché e cosa può fare. Si dice adesso, a chi scrive, non dopo nella coda.
            var workflows = MdExplorer.Features.Agents.Workflow.WorkflowDocument.LoadAll(
                claims.ProjectPath, _projectMetadata.GetAgentCity(claims.ProjectPath)?.WorkflowDocs, _projectMetadata.GetAgentCity(claims.ProjectPath)?.OwnershipDoc, out var workflowProblem);
            if (workflowProblem != null && workflows.Count == 0)
                return Conflict(new { error = UiText.Say($"Il workflow del progetto non si legge ({workflowProblem}): finché non è corretto non so se questo passaggio è previsto. Dillo alla persona.", $"The project workflow cannot be read ({workflowProblem}): until it is fixed I cannot tell whether this handoff is expected. Tell the person.") });
            if (workflows.Count > 0)
            {
                var titles = MdExplorer.Features.Agents.Workflow.WorkflowStartPolicy.Titles(workflows);
                // Con un workflow i passaggi li fa lo schedulatore (W14): l'agente fa il suo passo e scrive alla persona.
                _logger.LogWarning("[A2A/send] {From} -> {To} rifiutato: con il workflow gli agenti non instradano", claims.AgentName, to);
                return StatusCode(403, new
                {
                    error = UiText.Say(
                        $"Il progetto ha dei workflow ({titles}): i passaggi tra agenti li fa MdExplorer, non gli agenti. " +
                        "Non scrivere a un collega: fai il tuo step e scrivi alla persona (toAgent = user). Chi viene dopo lo fa partire lo schedulatore.",
                        $"The project has workflows ({titles}): MdExplorer hands work between agents, not the agents. " +
                        "Do not write to a colleague: do your step and write to the person (toAgent = user). The scheduler starts whoever comes next."),
                });
            }

            var result = _mailbox.Enqueue(new EnqueueRequest
            {
                ProjectPath = claims.ProjectPath,
                FromAgent = claims.AgentName,               // R2: mittente certificato, non spoofabile
                ToAgent = to,
                Body = request.Message,
                ContextId = claims.ConversationId,          // stessa conversazione → gli hop si accumulano (anti-loop)
                HopLimitOverride = recipient.MaxHops,
                Topics = request.Topics,                    // §8: contesto dichiarato dal mittente
                RunId = claims.RunId.ToString("N"),         // il turno che incarica: chi aspetta vede lo stato di ciò che ha chiesto
            });

            if (!result.Accepted)
                return StatusCode(409, new { error = result.RejectionReason });

            // Catena LOCALE: il destinatario eredita la scrivania e il ramo del mittente invece
            // di aprirne di suoi. «Analizza e poi implementa» e' un solo lavoro, nato da un solo
            // gesto umano: su due rami diventerebbero due richieste di merge per una cosa sola,
            // con la seconda che dipende dalla prima. E non c'e' niente da sincronizzare via
            // origin — il lavoro del mittente e' gia' li' dove il destinatario si siedera'.
            //
            // MA solo se il mittente ha qualcosa da passare. Un coordinatore che incarica più colleghi senza aver
            // scritto niente non ha niente da far ereditare: farli sedere tutti sulla sua scrivania li mette sullo
            // stesso ramo, e le loro consegne diventano un lavoro solo attribuito a lui invece di una per ciascuno.
            // Solo fra agenti di questo computer: una scrivania non si eredita da un computer all'altro.
            if (!worksElsewhere && UseWorktree(claims.ProjectPath))
            {
                try
                {
                    var desk = await _worktree.FindAgentWorktreeAsync(claims.ProjectPath, claims.AgentName);
                    var branch = desk != null ? await _worktree.CurrentBranchAsync(desk) : null;
                    if (!string.IsNullOrWhiteSpace(branch)
                        && await _worktree.HasWorkToHandOverAsync(claims.ProjectPath, claims.AgentName))
                        AttachChainBranchToConversation(result.ConversationId, branch);
                    else if (!string.IsNullOrWhiteSpace(branch))
                        _logger.LogInformation(
                            "[A2A/send] '{From}' non ha lavoro da passare: '{To}' prepara un posto suo, nessuna catena.",
                            claims.AgentName, to);
                }
                catch (Exception ex)
                {
                    // Senza il ramo della catena il destinatario preparera' un posto suo: lavora
                    // lo stesso, ma non vedra' quello che il mittente ha appena scritto. Va detto.
                    _logger.LogError(ex,
                        "[A2A/send] ramo della catena non registrato per '{From}' -> '{To}': il destinatario partira' da un posto pulito.",
                        claims.AgentName, to);
                }
            }

            _logger.LogInformation("[A2A/send] {From} -> {To} accodato (task {Task})", claims.AgentName, to, result.TaskId);
            return Ok(new
            {
                accepted = true,
                taskId = result.TaskId,
                conversationId = result.ConversationId.ToString(),
            });
        }

        /// <summary>
        /// Registra sulla conversazione il ramo su cui vive la catena: il dispatcher lo leggerà
        /// al risveglio del destinatario per farlo sedere dove ha lavorato il mittente.
        /// </summary>
        private void AttachChainBranchToConversation(Guid conversationId, string branch)
        {
            _session.BeginTransaction();
            var dal = _session.GetDal<AgentConversation>();
            var conv = dal.GetList().FirstOrDefault(c => c.Id == conversationId);
            if (conv != null)
            {
                conv.ChainBranch = branch;
                dal.Save(conv);
            }
            _session.Commit();
        }

        /// <summary>
        /// La rubrica runtime dell'agente: i colleghi <b>trusted</b> del suo progetto (escluso
        /// sé stesso), risolti dal token. È il "chi posso contattare" server-side, coerente
        /// con la rubrica iniettata nel prompt di risveglio (§6).
        /// </summary>
        [HttpGet("roster")]
        public IActionResult Roster()
        {
            var claims = ResolveClaims();
            if (claims == null)
                return Unauthorized(new { error = UiText.Say("RunToken assente o non valido.", "RunToken missing or invalid.") });

            var colleagues = _registry.RefreshCatalog(claims.ProjectPath)
                .Where(e => _wakeGuard.CanBeWrittenTo(claims.ProjectPath, e))
                .Where(e => !string.Equals(e.Name, claims.AgentName, StringComparison.OrdinalIgnoreCase))
                .Select(e => new
                {
                    name = e.Name,
                    role = e.Role,
                    kind = e.Kind,
                    skills = (e.Skills ?? new List<AgentRegistrySkill>())
                        .Select(s => s.Id)
                        .Where(id => !string.IsNullOrWhiteSpace(id))
                        .ToList(),
                    acceptsFromYou = MessageAuthorization.IsSenderAccepted(e.AcceptsMessagesFrom, claims.AgentName),
                })
                .ToList();

            return Ok(colleagues);
        }

        /// <summary>
        /// Chiede l'intervento di un agente di un'ALTRA città su un ambito (§12.6, federazione).
        /// L'harness risolve il destinatario dalla tabella di ownership (deterministico, non
        /// l'LLM): ambito → responsabile (gitEmail) + agente. Consuma 1 hop nella conversazione
        /// d'origine, correla i due lati con un <c>FederationId</c>, e spedisce la richiesta
        /// cifrata al relay. A destinazione parte il <b>gate umano</b> (nessun run senza ok).
        /// </summary>
        [HttpPost("request-intervention")]
        public async System.Threading.Tasks.Task<IActionResult> RequestIntervention([FromBody] RequestInterventionRequest request)
        {
            var claims = ResolveClaims();
            if (claims == null)
                return Unauthorized(new { error = UiText.Say("RunToken assente o non valido.", "RunToken missing or invalid.") });
            if (request == null || string.IsNullOrWhiteSpace(request.Scope))
                return BadRequest(new { error = UiText.Say("scope è obbligatorio.", "scope is required.") });
            if (string.IsNullOrWhiteSpace(request.Message))
                return BadRequest(new { error = UiText.Say("message è obbligatorio.", "message is required.") });

            // Ownership del progetto (richiede federazione attiva + doc valido).
            var entries = _ownership.GetActiveOwnership(claims.ProjectPath);
            if (entries == null)
                return StatusCode(409, new { error = UiText.Say("Città non attiva o senza documento di ownership valido.", "City not active or without a valid ownership document.") });

            var rows = OwnershipResolver.Resolve(entries, request.Scope);
            if (rows.Count == 0)
                return NotFound(new { error = UiText.Say($"Il ruolo '{request.Scope}' non è nel documento delle responsabilità del progetto.", $"The role '{request.Scope}' is not in the project's responsibilities document.") });
            // Un ruolo con un team: sceglie chi fa la richiesta (owner), il servizio non indovina.
            if (!string.IsNullOrWhiteSpace(request.Owner))
                rows = rows.Where(r => string.Equals(r.GitEmail, request.Owner.Trim(), StringComparison.OrdinalIgnoreCase)).ToList();
            if (rows.Count == 0)
                return NotFound(new { error = UiText.Say($"'{request.Owner}' non ha il ruolo '{request.Scope}'.", $"'{request.Owner}' does not have the role '{request.Scope}'.") });
            if (rows.Count > 1)
                return Conflict(new
                {
                    error = UiText.Say($"Il ruolo '{request.Scope}' ha più persone: indica chi con owner.", $"The role '{request.Scope}' has more than one person: say who with owner."),
                    owners = rows.Select(r => new { name = r.Responsible, email = r.GitEmail, agents = r.Agents }),
                });
            var entry = rows[0];

            var targetAgent = OwnershipResolver.PickAgent(entry, request.PreferredAgent);
            if (string.IsNullOrWhiteSpace(targetAgent))
                return UnprocessableEntity(new { error = UiText.Say($"L'ambito '{entry.Role}' non elenca alcun agente.", $"Scope '{entry.Role}' lists no agents.") });

            var targetOwnerId = FederationRoom.ComputeUserId(entry.GitEmail);

            // DELEGA INTERNA: il responsabile dell'ambito è l'umano locale. Uscire sul relay
            // significherebbe mandare la busta al VPS perché torni indietro alla stessa città
            // (il relay non esclude il mittente), bruciare latenza e aprire un gate umano per
            // farsi autorizzare da sé stessi. Il gate custodisce la fiducia fra umani DIVERSI:
            // verso di sé non ha niente da custodire. Quindi si accoda in mailbox, come farebbe
            // send_agent_message — stessa conversazione, hop consumato, anti-loop intatto — e
            // l'umano riceve una NOTIFICA, non una richiesta di permesso.
            var localOwnerEmail = _effectiveIdentity.ResolveEmail(claims.ProjectPath);
            if (string.Equals(targetOwnerId, FederationRoom.ComputeUserId(localOwnerEmail), StringComparison.OrdinalIgnoreCase))
            {
                return await DelegateLocallyAsync(claims, entry, targetAgent, request);
            }

            // Hop + correlazione FederationId sulla conversazione d'origine (§12.6). Il
            // guardrail si VALUTA prima del send, ma hop e correlazione si committano solo
            // DOPO un send riuscito: un relay irraggiungibile (503) non deve bruciare il
            // budget hop della conversazione a ogni retry.
            var fedId = Guid.NewGuid();
            AgentConversation conv = null;
            if (Guid.TryParse(claims.ConversationId, out var convId))
            {
                _session.BeginTransaction();
                var dal = _session.GetDal<AgentConversation>();
                conv = dal.GetList().FirstOrDefault(c => c.Id == convId);
                if (conv != null)
                {
                    if (conv.Status == AgentConversation.StatusEnum.Killed)
                    {
                        _session.Commit();
                        return StatusCode(409, new { error = UiText.Say("La conversazione è terminata (killed).", "The conversation has ended (killed).") });
                    }
                    // La richiesta federata è un fan-out: conta 1 hop (non esente). Qui si VALUTA
                    // soltanto (l'incremento vero avviene dopo il send, con re-read fresco).
                    var decision = ConversationHopGuard.Evaluate(claims.AgentName, targetAgent, conv.HopCount, conv.HopLimit);
                    if (!decision.Allowed)
                    {
                        conv.Status = AgentConversation.StatusEnum.Exhausted;
                        dal.Save(conv);
                        _session.Commit();
                        return StatusCode(409, new { error = UiText.Say($"Limite hop raggiunto ({conv.HopLimit}): conversazione esaurita.", $"Hop limit reached ({conv.HopLimit}): conversation exhausted.") });
                    }
                    fedId = conv.FederationId ?? fedId;
                }
                _session.Commit();
            }

            var payload = new FederatedRequestPayload
            {
                // Discriminante di busta ESPLICITO (niente più fallback "null = request-intervention").
                Kind = MdExplorer.Services.Federation.FederationKind.RequestIntervention,
                // Idempotency key FRESCA per ogni chiamata: distingue una redelivery del relay
                // (stesso RequestId → il ricevente la deduplica) da due interventi distinti
                // (RequestId diversi → due gate), anche a parità di testo. FederationId invece
                // resta stabile per la conversazione (correlazione).
                RequestId = Guid.NewGuid().ToString(),
                FederationId = fedId.ToString(),
                // FromOwner dal SEAM identità (impersonata in modalità test, altrimenti git email reale).
                FromOwner = _effectiveIdentity.ResolveEmail(claims.ProjectPath),
                FromAgent = claims.AgentName,               // R2: identità certificata dal token
                Scope = entry.Role,
                TargetAgent = targetAgent,
                Message = request.Message,
                Topics = request.Topics,
            };

            // Fase 7d.5 — passaggio dati via GIT: se l'origine gira in worktree, PRIMA di spedire
            // la richiesta pubblica il branco di lavoro (commit → push) e allega il ref di handoff,
            // così il destinatario potrà sincronizzarsi al lavoro dell'origine (§6: commit→push→richiesta→sync).
            if (UseWorktree(claims.ProjectPath))
            {
                var pushed = await _worktree.CommitAndPushBranchAsync(claims.ProjectPath, claims.AgentName, $"handoff {payload.RequestId}");
                if (pushed != null)
                {
                    payload.HandoffRef = pushed.Branch;
                    payload.BaseCommit = pushed.HeadSha;
                    _logger.LogInformation("[A2A/request-intervention] handoff pubblicato: {Ref}@{Sha}", pushed.Branch, pushed.HeadSha);
                }
            }

            // Fase 7e — se un gate del codice si è chiuso (l'umano ha pushato il submodule toccato),
            // allega lo sha del submodule così B può sincronizzare anche il codice (campo dedicato).
            var submoduleSha = _submoduleGate.GetResolvedSubmoduleSha(claims.ProjectPath);
            if (!string.IsNullOrWhiteSpace(submoduleSha))
                payload.SubmoduleBaseCommit = submoduleSha;

            // Ledger LATO ORIGINE (Fase 7a) — persistito PRIMA del send: l'invariante è "se è stato
            // spedito, il ledger esiste". Altrimenti un esito che torna prima/senza il commit del
            // ledger verrebbe scartato dal filtro anti-avvelenamento e il cerchio non si chiuderebbe
            // mai. Se il Save fallisce, NON spediamo (l'agente ritenta) → nessun orfano su B.
            // OriginAgent = claims certificati (NON StartedBy, che vale spesso "user").
            _session.BeginTransaction();
            _session.GetDal<FederationDispatch>().Save(new FederationDispatch
            {
                RequestId = Guid.Parse(payload.RequestId),
                FederationId = fedId,
                ProjectPath = claims.ProjectPath,
                ConversationId = convId,
                OriginAgent = claims.AgentName,
                TargetOwner = targetOwnerId,
                TargetAgent = targetAgent,
                Topics = AgentTopics.Join(request.Topics),
                Status = FederationDispatch.StatusEnum.Pending,
                CreatedAt = DateTime.UtcNow,
            });
            _session.Commit();

            var sent = await _federationSender.SendFederatedRequestAsync(claims.ProjectPath, targetOwnerId, payload);
            if (sent == RelayDelivery.NotSent)
                return StatusCode(503, new { error = UiText.Say("Nessuna connessione federata attiva per il progetto (città accesa e relay raggiungibile?).", "No active federated connection for the project (is the city on and the relay reachable?).") });

            // Send riuscito: solo ora l'hop è consumato e la correlazione persistita. Ri-leggo la
            // conversazione FRESCA e incremento di 1 (delta), NON riscrivo il valore assoluto
            // calcolato prima del send: due richieste concorrenti sulla stessa conversazione
            // devono sommare entrambi gli hop, non sovrascriversi (altrimenti il guardrail
            // anti-loop regredirebbe). La correlazione non si clobbera se già impostata.
            if (conv != null)
            {
                _session.BeginTransaction();
                var dal = _session.GetDal<AgentConversation>();
                var fresh = dal.GetList().FirstOrDefault(c => c.Id == convId);
                if (fresh != null)
                {
                    fresh.HopCount = fresh.HopCount + 1;
                    fresh.FederationId = fresh.FederationId ?? fedId;
                    fresh.RemoteOwner = entry.GitEmail;
                    fresh.RemoteAgent = targetAgent;
                    fresh.LastActivityAt = DateTime.UtcNow;
                    dal.Save(fresh);
                }
                _session.Commit();
            }

            _logger.LogInformation("[A2A/request-intervention] {From} → ambito '{Scope}' ({Agent}@{Owner}), fed {Fed}",
                claims.AgentName, entry.Role, targetAgent, entry.GitEmail, fedId);
            return Ok(new
            {
                requested = true,
                federationId = fedId.ToString(),
                targetAgent,
                targetOwner = entry.GitEmail,
                delivery = DeliveryId(sent),
                note = DeliveryNote(sent, entry.GitEmail),
            });
        }

        /// <summary>
        /// Delega su un ambito di cui è responsabile l'umano locale: resta in casa.
        /// <para>
        /// Differenze dal percorso federato, tutte volute: <b>nessun relay</b> (il destinatario è
        /// questa stessa città), <b>nessun gate</b> (non c'è una seconda persona di cui guadagnare
        /// la fiducia), <b>stessa conversazione</b> — così gli hop continuano ad accumularsi e il
        /// guardrail anti-loop non è aggirabile delegando a sé stessi in cerchio.
        /// </para>
        /// <para>
        /// Resta però tracciato il <b>perché</b>: l'ambito finisce sulla conversazione, e l'umano
        /// riceve una notifica informativa. Senza, la delega sarebbe indistinguibile da un
        /// messaggio qualunque e si perderebbe l'informazione più utile — che gli agenti stanno
        /// esercitando una riga precisa della tua mappa di ownership.
        /// </para>
        /// </summary>
        private async System.Threading.Tasks.Task<IActionResult> DelegateLocallyAsync(
            RunTokenClaims claims, OwnershipEntry entry, string targetAgent, RequestInterventionRequest request)
        {
            var enqueued = _mailbox.Enqueue(new MdExplorer.Services.AgentRun.EnqueueRequest
            {
                ProjectPath = claims.ProjectPath,
                FromAgent = claims.AgentName,          // R2: identità certificata dal token
                ToAgent = targetAgent,
                Body = request.Message,
                ContextId = claims.ConversationId,      // stessa conversazione: gli hop si sommano
                Topics = request.Topics,
                TriggerSource = "internal-delegation",
            });

            if (!enqueued.Accepted)
            {
                _logger.LogWarning("[A2A/request-intervention] delega interna rifiutata: {Reason}", enqueued.RejectionReason);
                return StatusCode(409, new { error = enqueued.RejectionReason });
            }

            // L'ambito sulla conversazione: è ciò che rende leggibile il risveglio a posteriori.
            {
                var cid = enqueued.ConversationId;
                _session.BeginTransaction();
                var dal = _session.GetDal<AgentConversation>();
                var conv = dal.GetList().FirstOrDefault(c => c.Id == cid);
                if (conv != null)
                {
                    conv.Scope = entry.Role;
                    conv.LastActivityAt = DateTime.UtcNow;
                    dal.Save(conv);
                }
                _session.Commit();
            }

            // Consapevolezza, non permesso: stesso binario dei toast della mailbox.
            try
            {
                await _hubContext.Clients.All.SendAsync("agentDelegationRouted", new
                {
                    projectPath = claims.ProjectPath,
                    scope = entry.Role,
                    fromAgent = claims.AgentName,
                    toAgent = targetAgent,
                    conversationId = enqueued.ConversationId.ToString(),
                });
            }
            catch (Exception ex)
            {
                // La notifica è best-effort: la delega è già persistita, e la conversazione
                // resta visibile nel centro notifiche anche senza il push.
                _logger.LogWarning(ex, "[A2A/request-intervention] notifica di delega interna non inviata");
            }

            _logger.LogInformation(
                "[A2A/request-intervention] delega INTERNA {From} → {Agent} su ambito '{Scope}' (responsabile locale, niente relay)",
                claims.AgentName, targetAgent, entry.Role);

            return Ok(new
            {
                requested = true,
                local = true,
                scope = entry.Role,
                targetAgent,
                targetOwner = entry.GitEmail,
                conversationId = enqueued.ConversationId.ToString(),
            });
        }

        /// <summary>
        /// Il ritorno del cerchio (Fase 7a): l'agente <b>B</b> chiama qui quando conclude un
        /// intervento delegato. Dalla sua conversazione federata (claims certificati) ricava
        /// <c>RequestId</c> + controparte e spedisce all'origine un <c>intervention-result</c>
        /// cifrato. Rotta assoluta: sta col canale autenticato (RunToken), non con la UI loopback.
        /// </summary>
        [HttpPost("~/api/A2A/federation/result")]
        public async System.Threading.Tasks.Task<IActionResult> ReportResult([FromBody] FederationResultRequest request)
        {
            var claims = ResolveClaims();
            if (claims == null)
                return Unauthorized(new { error = UiText.Say("RunToken assente o non valido.", "RunToken missing or invalid.") });
            if (request == null || string.IsNullOrWhiteSpace(request.Verdict))
                return BadRequest(new { error = UiText.Say("verdict è obbligatorio.", "verdict is required.") });

            if (!Guid.TryParse(claims.ConversationId, out var convId))
                return UnprocessableEntity(new { error = UiText.Say("Il RunToken non porta una conversazione valida.", "The RunToken does not carry a valid conversation.") });

            AgentConversation conv;
            _session.BeginTransaction();
            conv = _session.GetDal<AgentConversation>().GetList().FirstOrDefault(c => c.Id == convId);
            _session.Commit();
            if (conv == null)
                return NotFound(new { error = UiText.Say("Conversazione non trovata.", "Conversation not found.") });

            // Deve essere il lato DESTINAZIONE di una federazione: RemoteOwner (l'origine) e
            // RequestId (il ponte di 7a) sono le due precondizioni per correlare l'esito.
            if (string.IsNullOrWhiteSpace(conv.RemoteOwner))
                return UnprocessableEntity(new { error = UiText.Say("La conversazione non è federata: nessun esito da riportare.", "The conversation is not federated: no outcome to report.") });
            if (!conv.RequestId.HasValue)
                return UnprocessableEntity(new { error = UiText.Say("La conversazione federata non porta un RequestId: impossibile correlare l'esito all'origine.", "The federated conversation has no RequestId: the outcome cannot be matched to its origin.") });

            var targetOwnerId = FederationRoom.ComputeUserId(conv.RemoteOwner);

            var payload = new FederatedResultPayload
            {
                Kind = FederationKind.InterventionResult,
                RequestId = conv.RequestId.Value.ToString(),
                FederationId = conv.FederationId?.ToString(),
                Verdict = request.Verdict.Trim(),
                Reason = string.IsNullOrWhiteSpace(request.Reason) ? null : request.Reason.Trim(),
                Topics = request.Topics,
            };

            var sent = await _federationSender.SendFederatedResultAsync(claims.ProjectPath, targetOwnerId, payload);
            if (sent == RelayDelivery.NotSent)
                return StatusCode(503, new { error = UiText.Say("Nessuna connessione federata attiva per il progetto (città accesa e relay raggiungibile?).", "No active federated connection for the project (is the city on and the relay reachable?).") });

            _logger.LogInformation("[A2A/federation/result] {Agent} → esito '{Verdict}' per req {Req} verso {Owner}",
                claims.AgentName, payload.Verdict, payload.RequestId, conv.RemoteOwner);
            return Ok(new { reported = true, requestId = payload.RequestId, verdict = payload.Verdict,
                            delivery = DeliveryId(sent), note = DeliveryNote(sent, conv.RemoteOwner) });
        }


        /// <summary>Per l'agente che ha spedito: «delivered» (il collega ha il computer acceso) o «queued» (spento).</summary>
        private static string DeliveryId(RelayDelivery d) => d == RelayDelivery.Queued ? "queued" : "delivered";

        /// <summary>Quello che l'agente deve sapere, e dire alla persona, quando la busta aspetta sul relay.</summary>
        private static string DeliveryNote(RelayDelivery d, string owner) => d == RelayDelivery.Queued
            ? $"The computer of {owner} is off right now: the request waits on the relay and arrives when MdExplorer starts there. " +
              "It does not expire. Tell the person; do not say it has been received."
            : null;

        private RunTokenClaims ResolveClaims()
        {
            var token = Request.Headers[RunTokenHeader].ToString();
            return string.IsNullOrWhiteSpace(token) ? null : _tokens.Validate(token);
        }
    }

    /// <summary>
    /// Body del RequestIntervention. Campi nullable (memoria dto_nullable_implicit_required):
    /// la validazione automatica risponderebbe 400 prima del check del token.
    /// </summary>
    public class RequestInterventionRequest
    {
        public string? Scope { get; set; }
        public string? Message { get; set; }
        public string? PreferredAgent { get; set; }
        /// <summary>Con un ruolo di più persone: la git email di chi deve intervenire.</summary>
        public string? Owner { get; set; }
        public List<string>? Topics { get; set; }
    }

    /// <summary>
    /// Body dell'<c>intervention-result</c> (Fase 7a). Campi nullable di proposito
    /// (dto_nullable_implicit_required): <c>Verdict</c> non-nullable risponderebbe 400 PRIMA del
    /// check del token — lo validiamo a mano dopo l'auth, così un non autenticato vede 401.
    /// </summary>
    public class FederationResultRequest
    {
        /// <summary>Esito: <c>success</c> | <c>rejected</c> | <c>not-ready</c> (FederationVerdict).</summary>
        public string? Verdict { get; set; }
        /// <summary>Reason codificato opzionale (FederationReason): <c>not-for-me</c>, <c>merge-conflict-with-main</c>, …</summary>
        public string? Reason { get; set; }
        public List<string>? Topics { get; set; }
    }

    /// <summary>
    /// Body del send autenticato. Il mittente NON è qui: viene dal RunToken. Campi
    /// nullable di proposito: la validazione automatica di <c>[ApiController]</c> tratta
    /// i reference type non-nullable come <c>[Required]</c> e risponderebbe 400 PRIMA del
    /// nostro controllo del token — vogliamo invece 401 per un chiamante non autenticato
    /// (vedi memoria dto_nullable_implicit_required).
    /// </summary>
    public class SendAgentMessageRequest
    {
        public string? ToAgent { get; set; }
        public string? Message { get; set; }

        /// <summary>Argomenti dichiarati dal mittente (§8): metadata di contesto, opzionale.</summary>
        public List<string>? Topics { get; set; }

        /// <summary>
        /// Solo verso la persona: le risposte che l'agente le propone. Ogni voce ha <c>id</c> (una risposta
        /// dichiarata in <c>a2a.replies</c> della scheda) più i valori dei segnaposto dei suoi testi.
        /// </summary>
        public List<Dictionary<string, string>>? Replies { get; set; }
    }
}
