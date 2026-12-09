using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Ad.Tools.Dal.Extensions;
using MdExplorer.Abstractions.DB;
using MdExplorer.Abstractions.Entities.UserDB;
using MdExplorer.Abstractions.Models.Agents;
using MdExplorer.Abstractions.Services;
using MdExplorer.Features.Agents;
using MdExplorer.Features.Federation;
using MdExplorer.Hubs;
using MdExplorer.Services.AgentRegistry;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace MdExplorer.Services.AgentRun
{
    /// <summary>
    /// Il dispatcher della mailbox (§8): hosted <see cref="BackgroundService"/> che consegna
    /// i messaggi <c>pending</c> garantendo <b>at-least-once</b>. <b>Fase 3 step 3</b>:
    /// consegna ai destinatari <b>algoritmici</b> (in-process) e ai messaggi per <c>user</c>
    /// (persistiti per la UI); il risveglio degli agenti LLM arriva nello step successivo.
    /// <list type="bullet">
    /// <item>recovery all'avvio: <c>delivered</c> non conclusi → <c>pending</c> (riconsegna);</item>
    /// <item>fallimento run → backoff (Attempts+1) fino a 3, poi <c>failed</c> fail-loud;</item>
    /// <item>ri-validazione del destinatario dalle fonti a ogni consegna (la cache non è
    /// mai l'autorità).</item>
    /// </list>
    /// </summary>
    public partial class AgentMessageDispatcher : BackgroundService
    {
        private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(2);
        private const int MaxAttempts = 3;
        private const int BatchSize = 20;
        private const int OutputSummaryMax = 2000;

        // Anteprima del corpo nella notifica push all'umano: la UI carica il testo pieno
        // dalla inbox su richiesta, il push porta solo un assaggio.
        private const int BodyPreviewMax = 280;
        private const string MailboxReceivedEvent = "agentMessageReceived";
        /// <summary>Un incarico aspetta che il responsabile dell'agente lo avvii (workflow).</summary>
        private const string StartRequestedEvent = "agentStartRequested";

        // Retention: i messaggi conclusi (processed/failed) vengono purgati dopo questa finestra,
        // altrimenti la tabella cresce all'infinito. La purga gira all'avvio e poi a intervalli.
        private static readonly TimeSpan RetentionWindow = TimeSpan.FromDays(14);
        private static readonly TimeSpan PurgeInterval = TimeSpan.FromHours(1);
        private DateTime _nextPurgeUtc = DateTime.MinValue;

        private readonly IServiceScopeFactory _scopeFactory;
        private readonly IAgentRegistryService _registry;
        private readonly IEnumerable<IAlgorithmicAgent> _algorithmicAgents;
        private readonly ILlmAgentWaker _llmWaker;
        private readonly IProjectOwnershipService _ownership;
        private readonly IAgentRunGate _runGate;
        private readonly IAgentAvailabilityPolicy _availability;
        private readonly MdExplorer.Services.AgentMemory.IAgentMemoryService _memory;
        private readonly MdExplorer.Services.AgentMemory.IFusekiConnectionResolver _fusekiResolver;
        private readonly IAgentWorktreeManager _worktree;
        private readonly IAgentWorktreePreference _worktreePref;
        private readonly ISubmoduleGateService _submoduleGate;
        private readonly IDeliverableMergeGate _mergeGate;
        private readonly IAgentMergeRequestService _mergeRequests;
        private readonly IAgentDeliveryReporter _deliveryReporter;
        private readonly IAgentWakeGuard _wakeGuard;
        private readonly IAgentMessageForwarder _forwarder;
        /// <summary>La lingua dell'interfaccia: gli avvisi in posta la seguono (16/10/2026).</summary>
        private readonly MdExplorer.Features.Services.IUiLanguage _language;
        private readonly IAgentMailbox _mailbox;
        private readonly IAgentWorkflowExecutor _workflow;
        /// <summary>I messaggi per cui il ramo del giro è già stato scaricato (D16): i tentativi dopo non lo riscaricano.</summary>
        private readonly System.Collections.Concurrent.ConcurrentDictionary<Guid, byte> _fetchedFor = new();
        /// <summary>Gli avvisi di fiducia automatica nel giro già dati (D14).</summary>
        private readonly System.Collections.Concurrent.ConcurrentDictionary<string, byte> _trustToldFor = new();
        private readonly MdExplorer.Services.IProjectMetadataService _projectMetadata;
        private readonly MdExplorer.Services.Federation.IFederationSender _federationSender;
        private readonly IHubContext<MonitorMDHub> _hubContext;
        private readonly ILogger<AgentMessageDispatcher> _logger;

        // Quanti fatti al massimo iniettare al risveglio: abbastanza per il contesto, non tanti
        // da riempire il prompt (antidoto al context rot — SPARQL mirata, non un blob).
        private const int MemoryRecallLimit = 20;

        // Attesa prima di riprovare un messaggio parcheggiato: breve, così appena la
        // condizione si libera (slot Copilot, fine manutenzione) la ripresa è rapida.
        private static readonly TimeSpan DeferDelay = TimeSpan.FromSeconds(5);

        public AgentMessageDispatcher(
            IServiceScopeFactory scopeFactory,
            IAgentRegistryService registry,
            IEnumerable<IAlgorithmicAgent> algorithmicAgents,
            ILlmAgentWaker llmWaker,
            IProjectOwnershipService ownership,
            IAgentRunGate runGate,
            IAgentAvailabilityPolicy availability,
            MdExplorer.Services.AgentMemory.IAgentMemoryService memory,
            MdExplorer.Services.AgentMemory.IFusekiConnectionResolver fusekiResolver,
            IAgentWorktreeManager worktree,
            IAgentWorktreePreference worktreePref,
            ISubmoduleGateService submoduleGate,
            IDeliverableMergeGate mergeGate,
            IAgentMergeRequestService mergeRequests,
            IAgentDeliveryReporter deliveryReporter,
            IAgentWakeGuard wakeGuard,
            IAgentMessageForwarder forwarder,
            IAgentMailbox mailbox,
            MdExplorer.Services.IProjectMetadataService projectMetadata,
            MdExplorer.Services.Federation.IFederationSender federationSender,
            IHubContext<MonitorMDHub> hubContext,
            ILogger<AgentMessageDispatcher> logger,
            IAgentWorkflowExecutor workflow,
            MdExplorer.Features.Services.IUiLanguage language)
        {
            _language = language;
            _workflow = workflow;
            _scopeFactory = scopeFactory;
            _wakeGuard = wakeGuard;
            _forwarder = forwarder;
            _mailbox = mailbox;
            _registry = registry;
            _algorithmicAgents = algorithmicAgents;
            _llmWaker = llmWaker;
            _ownership = ownership;
            _runGate = runGate;
            _availability = availability;
            _memory = memory;
            _fusekiResolver = fusekiResolver;
            _worktree = worktree;
            _worktreePref = worktreePref;
            _submoduleGate = submoduleGate;
            _mergeGate = mergeGate;
            _mergeRequests = mergeRequests;
            _deliveryReporter = deliveryReporter;
            _projectMetadata = projectMetadata;
            _federationSender = federationSender;
            _hubContext = hubContext;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            RecoverInterrupted();
            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    PurgeOldMessagesIfDue();
                    await DeliverPendingAsync(stoppingToken);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "[Dispatcher] Ciclo di consegna fallito");
                }
                try { await Task.Delay(PollInterval, stoppingToken); }
                catch (OperationCanceledException) { break; }
            }
        }

        /// <summary>Recovery all'avvio: i messaggi rimasti <c>delivered</c> (Service fermato a metà) tornano <c>pending</c>.</summary>
        private void RecoverInterrupted()
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<IUserSettingsDB>();
                db.BeginTransaction();
                var dal = db.GetDal<AgentMessage>();
                var stuck = dal.GetList()
                    .Where(m => m.State == AgentMessage.StateEnum.Delivered)
                    .ToList();
                foreach (var m in stuck)
                {
                    m.State = AgentMessage.StateEnum.Pending;
                    dal.Save(m);
                }
                db.Commit();
                if (stuck.Count > 0)
                    _logger.LogInformation("[Dispatcher] Recovery: {N} messaggi 'delivered' interrotti → 'pending'", stuck.Count);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "[Dispatcher] Recovery all'avvio fallito");
            }
        }

        /// <summary>
        /// Purga periodica dei messaggi conclusi (processed/failed) più vecchi della finestra
        /// di retention: senza, la tabella cresce all'infinito. Gira all'avvio e poi ogni ora.
        /// I messaggi pending/delivered non si toccano mai (sono lavoro in corso).
        /// </summary>
        private void PurgeOldMessagesIfDue()
        {
            var now = DateTime.UtcNow;
            if (now < _nextPurgeUtc) return;
            _nextPurgeUtc = now + PurgeInterval;

            var cutoff = now - RetentionWindow;
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<IUserSettingsDB>();
                db.BeginTransaction();
                var dal = db.GetDal<AgentMessage>();
                var old = dal.GetList()
                    .Where(m => (m.State == AgentMessage.StateEnum.Processed || m.State == AgentMessage.StateEnum.Failed)
                                && m.ProcessedAt != null && m.ProcessedAt < cutoff)
                    .ToList();
                foreach (var m in old)
                    dal.Delete(m);
                db.Commit();
                if (old.Count > 0)
                    _logger.LogInformation("[Dispatcher] Retention: purgati {N} messaggi conclusi più vecchi di {Days}gg", old.Count, RetentionWindow.TotalDays);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "[Dispatcher] Purga retention fallita");
            }
        }

        private async Task DeliverPendingAsync(CancellationToken ct)
        {
            var now = DateTime.UtcNow;
            List<Guid> pendingIds;
            using (var scope = _scopeFactory.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<IUserSettingsDB>();
                db.BeginTransaction();
                // Filtro a livello DB (non ToList poi Where): solo i pending il cui backoff è
                // scaduto (NextAttemptAt null o passato) vengono ripescati.
                pendingIds = db.GetDal<AgentMessage>().GetList()
                    .Where(m => m.State == AgentMessage.StateEnum.Pending
                                && (m.NextAttemptAt == null || m.NextAttemptAt <= now))
                    .OrderBy(m => m.CreatedAt)
                    .Take(BatchSize)
                    .Select(m => m.Id)
                    .ToList();
                db.Commit();
            }

            foreach (var id in pendingIds)
            {
                if (ct.IsCancellationRequested) return;
                await DeliverOneAsync(id, ct);
            }
        }

        private async Task DeliverOneAsync(Guid messageId, CancellationToken ct)
        {
            // 1) marca 'delivered' (il run parte) e leggi i dati necessari
            AgentMessage snapshot;
            using (var scope = _scopeFactory.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<IUserSettingsDB>();
                db.BeginTransaction();
                var dal = db.GetDal<AgentMessage>();
                var msg = dal.GetList().FirstOrDefault(m => m.Id == messageId);
                if (msg == null || msg.State != AgentMessage.StateEnum.Pending) { db.Commit(); return; }
                msg.State = AgentMessage.StateEnum.Delivered;
                dal.Save(msg);
                db.Commit();
                snapshot = Clone(msg);
            }

            // 2) messaggio verso l'umano (§13 Fase 4a): persistito per la inbox e notificato
            // via SignalR così la UI mostra toast + badge. Il messaggio resta 'processed'
            // (consegna conclusa) ma non-letto (ReadAt null) finché l'utente non lo apre.
            if (string.Equals(snapshot.ToAgent, ConversationHopGuard.UserRecipient, StringComparison.OrdinalIgnoreCase))
            {
                MarkProcessed(messageId);
                await NotifyUserMailboxAsync(snapshot);
                return;
            }

            // 3) ri-valida il destinatario dalle fonti (§6/§7): cittadino + trusted
            var catalog = _registry.RefreshCatalog(snapshot.ProjectPath);
            var entry = catalog
                .FirstOrDefault(e => e.IsCitizen && string.Equals(e.Name, snapshot.ToAgent, StringComparison.OrdinalIgnoreCase));

            // D16 del ramo del workflow (06/12/2026): per un passo di un giro con il suo ramo, la scheda dell'agente e le
            // responsabilità si leggono dal ramo del giro al suo ultimo commit, non dalla cartella. Il ramo si scarica alla prima
            // consegna di questo messaggio; i tentativi dopo (un'attesa di risorse) usano quello già scaricato.
            MdExplorer.Features.Agents.Workflow.ProjectFiles roundFiles = null;
            string roundCard = null;
            if (!string.IsNullOrWhiteSpace(snapshot.WorkflowRound)
                && (entry == null || string.Equals(entry.Kind, AgentIdentity.KindEnum.Llm, StringComparison.OrdinalIgnoreCase)))
            {
                try { roundFiles = _workflow.RoundFiles(snapshot.ProjectPath, snapshot.WorkflowRound, fetch: _fetchedFor.TryAdd(messageId, 0)); }
                catch (InvalidOperationException ex)
                {
                    RetryOrFail(messageId, ex.Message);
                    return;
                }
                if (roundFiles != null)
                {
                    var fromBranch = AgentFromRoundBranch(snapshot, roundFiles, entry, out roundCard, out var problem);
                    if (fromBranch == null)
                    {
                        MarkFailed(messageId, problem);
                        return;
                    }
                    entry = fromBranch;
                }
            }
            if (entry == null)
            {
                MarkFailed(messageId, MdExplorer.Features.Services.UiText.Say(
                    $"L'agente «{snapshot.ToAgent}» non è più nella città degli agenti di questo progetto: la sua scheda manca o non è valida. Che cosa fare: controlla la scheda nel pannello «Città degli agenti», poi fai ripartire il lavoro.",
                    $"The agent «{snapshot.ToAgent}» is no longer in this project's agent city: its card is missing or not valid. What to do: check the card in the «City of agents» panel, then restart the work."));
                return;
            }

            // Dove lavora un agente: sul computer di chi risponde del suo output, e da nessun'altra parte.
            // Prima della fiducia, perché l'agente di un altro qui non è abilitato per definizione, e
            // «non è fidato» sarebbe la risposta sbagliata. Nemmeno il «forza-ora» dell'umano lo scavalca:
            // non è una politica di disponibilità, è di chi è l'agente.
            // Vale per gli agenti LLM, quelli che scrivono qualcosa di cui una persona risponde: un agente
            // algoritmico è un pezzo dell'applicazione, uguale su ogni computer.
            var isLlm = string.Equals(entry.Kind, AgentIdentity.KindEnum.Llm, StringComparison.OrdinalIgnoreCase);
            var owner = isLlm ? _wakeGuard.Check(snapshot.ProjectPath, entry.Name, roundFiles) : null;
            if (owner != null && !owner.CanWorkHere)
            {
                // Di un altro: il messaggio va al suo computer, dove lui lo accetta e il suo agente parte.
                // Qui la consegna è conclusa. Se la strada non c'è, aspetta — mai un ripiego su questo computer.
                var road = owner.Kind == AgentOwnerKind.SomeoneElse
                    ? await ForwardToOwnerAsync(snapshot, owner, ct)
                    : MdExplorer.Services.Federation.RelayDelivery.NotSent;
                if (road != MdExplorer.Services.Federation.RelayDelivery.NotSent)
                {
                    MarkProcessed(messageId);
                    // Accodato: il computer del collega è spento. Lo si dice alla persona, che altrimenti lo crederebbe
                    // già arrivato. Se l'esito non torna entro 24 ore, OverdueWorkWatcher la avvisa di nuovo.
                    if (road == MdExplorer.Services.Federation.RelayDelivery.Queued)
                        TellQueuedForOwner(snapshot, owner);
                    return;
                }
                ParkForOwner(messageId, snapshot, owner);
                return;
            }

            // D14: nel giro, la fiducia è automatica per un agente che le responsabilità assegnano a questa persona: quelle del
            // ramo del giro, o della cartella per un giro senza il suo ramo (08/12/2026: prima valeva solo col ramo, e nel giro
            // senza ramo il primo passo falliva con «non è fidato»). Se strumenti o interfaccia non sono quelli di cui si era
            // fidata, glielo si dice.
            if (!entry.Trusted && !string.IsNullOrWhiteSpace(snapshot.WorkflowRound) && owner?.Kind == AgentOwnerKind.Mine)
            {
                TellTrustedForRound(snapshot, entry);
                entry.Trusted = true;
                entry.Enabled = true;
            }
            if (!entry.Trusted && roundFiles != null)
            {
                MarkFailed(messageId, MdExplorer.Features.Services.UiText.Say(
                    $"La scheda dell'agente «{snapshot.ToAgent}» nel ramo del giro non è quella di cui ti sei fidato (strumenti o interfaccia diversi, o un agente nuovo), e la fiducia automatica vale solo per gli agenti che le responsabilità del ramo del giro assegnano a te, con la città degli agenti accesa. Che cosa fare: assegnati l'agente nel documento delle responsabilità del ramo del giro, poi fai ripartire il lavoro.",
                    $"The card of the agent «{snapshot.ToAgent}» in the round branch is not the one you trusted (different tools or interface, or a new agent), and automatic trust only covers the agents the responsibilities of the round branch assign to you, with the agent city on. What to do: assign the agent to yourself in the responsibilities document of the round branch, then restart the work."));
                return;
            }
            if (!entry.Trusted)
            {
                MarkFailed(messageId, MdExplorer.Features.Services.UiText.Say(
                    $"L'agente «{snapshot.ToAgent}» non è fidato su questo computer, quindi non ha lavorato. Che cosa fare: nel pannello «Città degli agenti» premi «Concedi trust» e poi «Mi fido» per questo agente, poi fai ripartire il lavoro.",
                    $"The agent «{snapshot.ToAgent}» is not trusted on this computer, so it did not work. What to do: in the «City of agents» panel press «Trust» and then «I trust it» for this agent, then restart the work."));
                return;
            }

            // Backstop autorizzativo (§6): la whitelist accepts_messages_from del destinatario
            // vale per OGNI percorso di accodamento (gateway incluso), non solo per il send
            // autenticato — e viene ri-verificata qui perché la card può cambiare tra
            // accodamento e consegna.
            if (!MessageAuthorization.IsSenderAccepted(entry.AcceptsMessagesFrom, snapshot.FromAgent))
            {
                MarkFailed(messageId, MdExplorer.Features.Services.UiText.Say($"'{snapshot.FromAgent}' non è tra i mittenti accettati da '{snapshot.ToAgent}' (accepts_messages_from).", $"'{snapshot.FromAgent}' is not among the senders accepted by '{snapshot.ToAgent}' (accepts_messages_from)."));
                return;
            }

            // Il workflow del progetto può dire che questo incarico lo avvia il responsabile dell'agente: allora il
            // messaggio aspetta la sua schermata di lancio. Siamo già sul computer giusto (la regola del responsabile
            // è passata), quindi è qui che la persona lo trova nella posta.
            if (isLlm && snapshot.OwnerStartedAt == null && HoldForOwner(messageId, snapshot))
                return;

            // 4) risveglio LLM (§7 passo 5): RunToken nell'ambiente + messaggio come DATO fra delimitatori.
            if (string.Equals(entry.Kind, AgentIdentity.KindEnum.Llm, StringComparison.OrdinalIgnoreCase))
            {
                await WakeLlmAgentAsync(messageId, snapshot, entry, catalog, ct, roundCard, roundFiles);
                return;
            }

            var agent = _algorithmicAgents?.FirstOrDefault(a => string.Equals(SafeName(a), snapshot.ToAgent, StringComparison.OrdinalIgnoreCase));
            if (agent == null)
            {
                MarkFailed(messageId, MdExplorer.Features.Services.UiText.Say($"Implementazione algoritmica di '{snapshot.ToAgent}' non registrata.", $"Algorithmic implementation of '{snapshot.ToAgent}' is not registered."));
                return;
            }

            // 5) esecuzione in-process
            var startedAt = DateTime.UtcNow;
            AgentTaskResult result;
            try
            {
                var context = new AgentTaskContext
                {
                    ProjectPath = snapshot.ProjectPath,
                    ConversationId = snapshot.ConversationId.ToString(),
                    A2ATaskId = snapshot.A2ATaskId,
                    FromAgent = snapshot.FromAgent,
                    Message = snapshot.Body,
                    Topics = AgentTopics.Split(snapshot.Topics),
                };
                result = await agent.ExecuteAsync(context, ct) ?? AgentTaskResult.Fail(MdExplorer.Features.Services.UiText.Say("Nessun risultato prodotto.", "No result produced."));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "[Dispatcher] Esecuzione di '{Agent}' fallita", snapshot.ToAgent);
                result = AgentTaskResult.Fail(MdExplorer.Features.Services.UiText.Say($"Eccezione: {ex.Message}", $"Exception: {ex.Message}"));
            }

            LogExecution(snapshot, startedAt, result);

            if (result.Success)
            {
                MarkProcessed(messageId);
            }
            else
            {
                // backoff: Attempts+1, torna pending fino a MaxAttempts, poi failed.
                RetryOrFail(messageId, result.Error);
            }
        }

        /// <summary>
        /// Sveglia un agente LLM su un messaggio (§7 passo 5). Legge il corpo dell'agente,
        /// costruisce la rubrica dei colleghi fidati, delega a <see cref="ILlmAgentWaker"/>
        /// (RunToken + prompt di risveglio con delimitatori) e mappa l'esito su processed /
        /// retry-or-fail. Fail-loud se il file dell'agente non è più leggibile.
        /// </summary>
        private async Task WakeLlmAgentAsync(
            Guid messageId, AgentMessage snapshot, AgentRegistryEntry entry,
            IReadOnlyList<AgentRegistryEntry> catalog, CancellationToken ct,
            string roundCard = null, MdExplorer.Features.Agents.Workflow.ProjectFiles roundFiles = null)
        {
            // Coda differita (§12.5) — cause DI POLITICA per prime (manutenzione WIP via git,
            // pausa utente locale): se l'agente è indisponibile, parcheggia senza nemmeno
            // tentare uno slot Copilot. Il "forza-ora" dell'umano (ForcedAt, Fase 6d) scavalca
            // la politica — altrimenti la leva sarebbe un no-op: la condizione che ha causato
            // il parcheggio è ancora lì e riparcheggerebbe subito. Il tetto risorse resta.
            if (snapshot.ForcedAt == null)
            {
                var policyDefer = _availability.CheckDeferral(snapshot.ProjectPath, entry.Name);
                if (policyDefer != null)
                {
                    Defer(messageId, policyDefer);
                    return;
                }
            }
            else
            {
                _logger.LogInformation("[Dispatcher] messaggio {Id} forzato dall'umano: differimenti di politica saltati", messageId);
            }

            // Poi la causa DI RISORSA: tetto istanze Copilot. Il parcheggio non consuma tentativi
            // (come lo shutdown): torna pending e riprova a slot libero.
            var gate = _runGate.TryEnter(snapshot.ProjectPath, entry.Name);
            if (!gate.Admitted)
            {
                Defer(messageId, gate.DeferredReason);
                return;
            }

            using var slot = gate.Slot;

            if (roundCard == null && (string.IsNullOrWhiteSpace(entry.AgentFilePath) || !File.Exists(entry.AgentFilePath)))
            {
                MarkFailed(messageId, MdExplorer.Features.Services.UiText.Say($"File dell'agente LLM '{entry.Name}' non trovato: '{entry.AgentFilePath}'.", $"File of LLM agent '{entry.Name}' not found: '{entry.AgentFilePath}'."));
                return;
            }

            string agentContent = roundCard;
            try
            {
                agentContent ??= await File.ReadAllTextAsync(entry.AgentFilePath, ct);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
            catch (Exception ex)
            {
                RetryOrFail(messageId, MdExplorer.Features.Services.UiText.Say($"Lettura del file agente '{entry.Name}' fallita: {ex.Message}", $"Reading the agent file '{entry.Name}' failed: {ex.Message}"));
                return;
            }

            // R8: una scheda scritta male, o senza tools:/runtime: quando il progetto li chiede, non parte. Ritentare non serve:
            // va corretta la scheda.
            var cardError = MdExplorer.Features.Agents.AgentCardRules.LaunchError(
                new MdExplorer.Features.Yaml.YamlAgentCardParser().GetDescriptor(agentContent), entry.Name,
                _projectMetadata.GetAgentCards(snapshot.ProjectPath)?.RequireToolsAndRuntime == true);
            if (cardError != null)
            {
                MarkFailed(messageId, cardError);
                return;
            }

            var roster = BuildRoster(catalog, entry.Name, snapshot.ProjectPath);
            // Ownership del progetto (§12.3): iniettata come routing hint SOLO se la
            // federazione è attiva e il doc è valido (il servizio ritorna null altrimenti).
            var ownership = roundFiles != null ? SafeGetOwnership(snapshot.ProjectPath, roundFiles) : SafeGetOwnership(snapshot.ProjectPath);
            // Memoria rilevante (§11 Fase 5c): SPARQL mirata sui topic del messaggio → i fatti
            // che questo agente (e la città) ha già appreso. Best-effort fail-loud: Fuseki giù
            // → run SENZA memoria + warning, mai un finto successo silenzioso.
            var memory = await SafeRecallMemoryAsync(snapshot, entry, ct);

            // Fase 7c — isolamento d'esecuzione: se il progetto ha attivato useAgentWorktrees, il
            // turno gira in un worktree isolato (branch fresco per-attività). SOLO il cwd cambia:
            // claims del RunToken, MDE_PROJECT_PATH, memoria e registry restano sul progetto vero.
            string workingDirectory = null;
            if (UseWorktree(snapshot.ProjectPath))
            {
                var rc = ResolveRunContext(snapshot);

                // Catena LOCALE: il mittente ha lasciato il suo ramo sulla conversazione, e il
                // destinatario si siede dove ha lavorato lui — senza fetch, senza reset, senza
                // clean. Quelle servono a ripulire un posto che arriva da un lavoro ESTRANEO; qui
                // quello che c'e' sopra e' il motivo per cui questo agente e' stato chiamato, e
                // ripulirlo cancellerebbe la consegna.
                WorktreePrepareResult prep;
                if (!string.IsNullOrWhiteSpace(rc.ChainBranch))
                {
                    prep = await _worktree.ContinueChainAsync(snapshot.ProjectPath, rc.ChainBranch, ct);
                    if (prep.Busy)
                    {
                        // Non e' un errore: e' un «non adesso». Aspetta senza consumare tentativi,
                        // come gia' si aspetta quando i posti sono pieni.
                        Defer(messageId, AgentMessage.DeferredReasonEnum.ChainBusy);
                        _logger.LogInformation("[Dispatcher] '{Agent}' aspetta il suo turno nella catena: {Why}.", entry.Name, prep.Error);
                        return;
                    }
                    if (!prep.Success)
                    {
                        // La scrivania non c'e' piu': inventarsi un posto pulito sarebbe peggio,
                        // il destinatario lavorerebbe senza quello che gli e' stato passato.
                        RetryOrFail(messageId, MdExplorer.Features.Services.UiText.Say($"catena non continuabile: {prep.Error}", $"the chain cannot continue: {prep.Error}"));
                        return;
                    }
                }
                else
                {
                    // Il ramo in cui entrerà il lavoro (F0 del ramo del workflow, 04/12/2026): quello del giro, o quello corrente
                    // del progetto. Un giro nato prima non lo ricorda: i suoi passi entravano nel ramo predefinito.
                    var (target, noTarget) = await TargetBranchForAsync(snapshot, ct);
                    // Fase 7d.5 — sync al ref di handoff dell'origine (se presente) come parte del prepare.
                    prep = target == null ? WorktreePrepareResult.Fail(noTarget)
                        : await _worktree.PrepareForRunAsync(snapshot.ProjectPath, entry.Name, rc.ActivityId, baseBranch: target, handoffRef: rc.HandoffRef, ct: ct);
                }
                if (prep.Busy)
                {
                    // Nessuna scrivania adesso, o lo stesso agente sta già lavorando: è un «aspetta», non un
                    // errore. Il messaggio torna in coda senza consumare tentativi.
                    Defer(messageId, AgentMessage.DeferredReasonEnum.Resources);
                    _logger.LogInformation("[Dispatcher] '{Agent}' aspetta una scrivania: {Why}", entry.Name, prep.Error);
                    return;
                }
                if (!prep.Success)
                {
                    var reason = prep.MergeConflict ? FederationReason.MergeConflictWithMain
                               : prep.SyncFailed ? FederationReason.GitSyncFailed
                               : null;
                    // Run federato (lato destinazione) + causa codificata → riporta l'esito not-ready
                    // all'origine al posto dell'agente (che non parte) e chiudi: conflitto/sync non si
                    // auto-risolvono, un retry sarebbe inutile.
                    if (!string.IsNullOrEmpty(rc.RemoteOwner) && rc.RequestId != null && reason != null)
                    {
                        await ReportToOriginAsync(snapshot.ProjectPath, rc, FederationVerdict.NotReady, reason);
                        MarkFailed(messageId, MdExplorer.Features.Services.UiText.Say($"preparazione worktree fallita ({reason}): esito not-ready riportato all'origine.", $"worktree preparation failed ({reason}): not-ready outcome reported to the origin."));
                    }
                    else
                    {
                        RetryOrFail(messageId, prep.MergeConflict
                            ? MdExplorer.Features.Services.UiText.Say($"worktree in conflitto di merge dell'handoff ({FederationReason.MergeConflictWithMain})", $"worktree in merge conflict from the handoff ({FederationReason.MergeConflictWithMain})")
                            : MdExplorer.Features.Services.UiText.Say($"preparazione worktree per '{entry.Name}' fallita: {prep.Error}", $"worktree preparation for '{entry.Name}' failed: {prep.Error}"));
                    }
                    return;
                }
                workingDirectory = prep.WorktreePath;
            }

            // Il posto di lavoro resta prenotato per tutta la durata del turno, comunque
            // vada: senza questo, un run che fallisce prima di committare terrebbe occupata
            // una delle due scrivanie finché la prenotazione non scade da sola.
            try
            {
                var startedAt = DateTime.UtcNow;
                // L'identificativo del turno: finisce nel RunToken (quindi sui messaggi che l'agente scrive) e sulla
                // richiesta di approvazione del suo artefatto. È ciò che li lega.
                var runId = Guid.NewGuid();
                LlmWakeOutcome outcome;
                try
                {
                    outcome = await _llmWaker.WakeAsync(new LlmWakeRequest
                    {
                        RunId = runId,
                        TriggerMessageId = messageId,
                        AgentName = entry.Name,
                        AgentFileContent = agentContent,
                        ProjectPath = snapshot.ProjectPath,
                        WorkingDirectory = workingDirectory,
                        ConversationId = snapshot.ConversationId.ToString(),
                        FromAgent = snapshot.FromAgent,
                        MessageBody = WithOwnerNote(snapshot, WithReworkNote(snapshot)),
                        Topics = AgentTopics.Split(snapshot.Topics),
                        Roster = roster,
                        Ownership = ownership,
                        RetrievedMemory = memory,
                        // Autorizzazione dei tool (Fase B): cosa l'agente ha dichiarato e se
                        // l'umano si fida. Il runner su provider ne deriva i tool da esporre.
                        DeclaredTools = entry.Tools?.ToList() ?? new List<string>(),   // cittadino senza manifesto = sola lettura, non «tutto»
                        Trusted = entry.Trusted,
                        // Il motore e il modello scelti dal responsabile avviando vincono su quelli della scheda. Se ha
                        // cambiato motore, il modello della scheda non vale più: decide il suo, o il predefinito.
                        RuntimeProvider = snapshot.StartProvider ?? entry.RuntimeProvider,
                        RuntimeModel = snapshot.StartProvider != null ? snapshot.StartModel : snapshot.StartModel ?? entry.RuntimeModel,
                        GitIdentity = await _worktree.AgentGitIdentityAsync(snapshot.ProjectPath, entry.Name, ct),
                    }, ct);
                }
                catch (OperationCanceledException) when (ct.IsCancellationRequested)
                {
                    // Shutdown: lascia il messaggio 'delivered', la recovery lo rimette 'pending'.
                    throw;
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "[Dispatcher] Risveglio LLM di '{Agent}' fallito", entry.Name);
                    outcome = LlmWakeOutcome.Fail(ex.Message);
                }

                LogLlmExecution(snapshot, entry, startedAt, outcome);

                if (outcome.Success)
                {
                    MarkProcessed(messageId);
                    // Lavoro federato: l'origine aspetta l'esito, e senza dopo 24 ore avviserebbe la sua persona che
                    // il lavoro non è stato processato. Il turno è finito: lo si dice (17/10/2026).
                    var done = ResolveRunContext(snapshot);
                    if (!string.IsNullOrEmpty(done.RemoteOwner) && done.RequestId != null)
                        await ReportToOriginAsync(snapshot.ProjectPath, done, FederationVerdict.Completed, null);
                }
                else
                {
                    RetryOrFail(messageId, outcome.Error);

                    // Il turno non è arrivato in fondo (budget di iterazioni esaurito, provider in
                    // errore). Se è un lavoro federato, l'origine sta aspettando: dirle "not-ready"
                    // quando i tentativi sono finiti è l'unico modo perché la sua memoria impari il
                    // vero. Tacere qui significa lasciarla in attesa; dire "success" — come faceva
                    // il contratto a stringa — significa rinforzarle la fiducia su un fallimento.
                    if (IsTerminallyFailed(messageId))
                    {
                        var rc = ResolveRunContext(snapshot);
                        if (!string.IsNullOrEmpty(rc.RemoteOwner) && rc.RequestId != null)
                        {
                            try
                            {
                                await ReportToOriginAsync(
                                    snapshot.ProjectPath, rc, FederationVerdict.NotReady, FederationReason.AgentTurnIncomplete);
                            }
                            catch (Exception ex)
                            {
                                _logger.LogWarning(ex,
                                    "[Dispatcher] impossibile riportare all'origine il turno incompleto di '{Agent}'.", entry.Name);
                            }
                        }
                    }
                    return;   // nessun deliverable da un turno non concluso
                }

                // Fase 7d.2 — deliverable: a run riuscito nel worktree, pubblica il branch d'attività su
                // origin (commit → push refspec). Best-effort: un push mancato non fallisce il run già concluso.
                AgentMergeRequest openedRequest = null;
                if (outcome.Success && workingDirectory != null)
                {
                    // Fase 7e.1 — gate del codice: rilevato PRIMA del commit del deliverable, perché il
                    // commit azzererebbe lo `git status` del submodule (sia i contenuti sporchi sia un
                    // nuovo commit dentro il submodule). Se toccato → apri il gate umano e NON auto-merge:
                    // il codice non pushato non deve mai atterrare nel default (pointer irrisolvibile).
                    bool codeTouched = false;
                    try { codeTouched = await _submoduleGate.RecordTouchedAsync(snapshot.ProjectPath, entry.Name, workingDirectory, ct); }
                    catch (Exception ex) { _logger.LogWarning(ex, "[Dispatcher] rilevamento tocco submodule per '{Agent}' fallito.", entry.Name); }

                    HandoffPushResult pushed = null;
                    try
                    {
                        var attempt = await _worktree.TryCommitAndPushBranchAsync(snapshot.ProjectPath, entry.Name, $"deliverable {entry.Name}", ct);
                        pushed = attempt?.Pushed;

                        // Un lavoro che c'è e non è stato pubblicato si dice all'umano: prima restava solo
                        // nel log e il run sembrava riuscito senza aver prodotto niente (REGOLA #2).
                        if (attempt?.Error != null)
                            _deliveryReporter.ReportNotPublished(snapshot.ProjectPath, entry.Name, attempt, snapshot.ConversationId.ToString());
                    }
                    catch (Exception ex) { _logger.LogWarning(ex, "[Dispatcher] push deliverable per '{Agent}' fallito (best-effort).", entry.Name); }

                    // Il deliverable-DOC non entra piu' in main da solo: PROPONE. Il gate meccanico
                    // resta — sara' il posto dove una CI o un agente-revisore pre-qualificheranno il
                    // lavoro — ma il suo "si'" apre una richiesta che decide l'umano.
                    // Il codice non passa mai di qui: il suo merge e' umano per disegno (§7e).
                    if (pushed != null && !codeTouched)
                    {
                        try
                        {
                            if (await _mergeGate.ShouldMergeAsync(snapshot.ProjectPath, entry.Name, pushed.Branch, ct))
                            {
                                var changed = await _worktree.ChangedFilesAsync(snapshot.ProjectPath, entry.Name, ct);
                                openedRequest = _mergeRequests.Open(snapshot.ProjectPath, entry.Name,
                                    pushed.Branch, pushed.LocalBranch, pushed.HeadSha, changed, runId.ToString("N"),
                                    messageId.ToString(), pushed.Base);

                                // La UI si accende: c'e' qualcosa da decidere.
                                try
                                {
                                    await _hubContext.Clients.All.SendAsync("agentMergeRequested", new
                                    {
                                        projectPath = snapshot.ProjectPath,
                                        agentName = entry.Name,
                                        branch = pushed.Branch,
                                        files = changed.Count,
                                        requestId = openedRequest?.Id,
                                        runId = runId.ToString("N"),
                                    });
                                }
                                catch (Exception ex)
                                {
                                    // Best-effort: la richiesta e' gia' persistita e la vista la
                                    // ripesca comunque; un push mancato non perde nulla.
                                    _logger.LogWarning(ex, "[Dispatcher] notifica di richiesta merge non inviata.");
                                }
                            }
                        }
                        catch (Exception ex) { _logger.LogWarning(ex, "[Dispatcher] apertura richiesta di merge per '{Agent}' fallita.", entry.Name); }
                    }
                }

                // Un incarico dello schedulatore: il registro del giro sa com'è finito, e lo schedulatore decide cosa viene dopo.
                if (snapshot.WorkflowRound != null)
                {
                    try
                    {
                        _workflow.OnRunEnded(snapshot.ProjectPath, entry.Name, runId.ToString("N"), messageId, openedRequest,
                            outcome.Success, outcome.Success ? null : outcome.Error);
                    }
                    catch (Exception ex) { _logger.LogError(ex, "[Dispatcher] registro del giro {Round} non aggiornato per '{Agent}'", snapshot.WorkflowRound, entry.Name); }
                }
            }
            finally
            {
                if (workingDirectory != null) _worktree.ReleaseSlot(workingDirectory);
            }
        }

        /// <summary>
        /// Notifica push all'umano di un messaggio a lui indirizzato (§13 Fase 4a). Broadcast su
        /// <see cref="MonitorMDHub"/>: le finestre aperte mostrano toast + badge. Best-effort —
        /// il messaggio è già persistito nella inbox, quindi un push mancato non perde nulla
        /// (la UI lo ripesca dalla inbox); logghiamo e proseguiamo, mai fail del run per questo.
        /// </summary>
        private async Task NotifyUserMailboxAsync(AgentMessage snapshot)
        {
            try
            {
                await _hubContext.Clients.All.SendAsync(MailboxReceivedEvent, new
                {
                    conversationId = snapshot.ConversationId.ToString(),
                    messageId = snapshot.Id.ToString(),
                    fromAgent = snapshot.FromAgent,
                    projectPath = snapshot.ProjectPath,
                    bodyPreview = Preview(snapshot.Body),
                    topics = AgentTopics.Split(snapshot.Topics),
                    createdAt = snapshot.CreatedAt,
                });
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "[Dispatcher] Notifica SignalR mailbox (to:user) fallita per {Id}", snapshot.Id);
            }
        }

        private static string Preview(string body)
            => string.IsNullOrEmpty(body) || body.Length <= BodyPreviewMax
                ? body
                : body.Substring(0, BodyPreviewMax) + "…";

        /// <summary>Ownership del progetto per l'iniezione (§12.3); best-effort, mai fa fallire il run.</summary>
        private IReadOnlyList<MdExplorer.Features.Agents.OwnershipEntry> SafeGetOwnership(string projectPath, MdExplorer.Features.Agents.Workflow.ProjectFiles files)
        {
            try { return _ownership.GetActiveOwnership(projectPath, files); }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "[Dispatcher] Caricamento ownership da {Where} fallito per '{Project}'", files.Where, projectPath);
                return null;
            }
        }

        /// <summary>
        /// L'agente di un passo di un giro com'è nel ramo del giro (D16): la sua scheda letta da lì, con la fiducia della scheda
        /// della cartella se la parte importante (interfaccia e strumenti) è la stessa (la stessa regola del catalogo: se è
        /// cambiata, la fiducia decade). Un agente che esiste solo nel ramo non ha fiducia. Null, con il perché, se nel ramo la
        /// scheda non c'è o non è valida.
        /// </summary>
        private AgentRegistryEntry AgentFromRoundBranch(AgentMessage snapshot, MdExplorer.Features.Agents.Workflow.ProjectFiles files,
            AgentRegistryEntry inFolder, out string content, out string problem)
        {
            content = null;
            var relative = MdExplorer.Features.Agents.Workflow.WorkflowCardSet.FindCard(files, snapshot.ToAgent, out var notFound);
            if (relative == null)
            {
                problem = MdExplorer.Features.Services.UiText.Say(
                    $"Nel ramo del giro «{files.Where}» la scheda dell'agente «{snapshot.ToAgent}» non c'è ({notFound}). Che cosa fare: rimettila nel ramo del giro, autorizzala, poi fai ripartire il lavoro.",
                    $"In the round branch «{files.Where}» the card of the agent «{snapshot.ToAgent}» is missing ({notFound}). What to do: put it back in the round branch, authorize it, then restart the work.");
                return null;
            }
            content = files.ReadText(relative);
            var path = Path.Combine(snapshot.ProjectPath, relative.Replace('/', Path.DirectorySeparatorChar));
            var card = DiscoveredAgentCard.FromLlmCard(new MdExplorer.Features.Yaml.YamlAgentCardParser().GetDescriptor(content ?? ""), path);
            var existing = inFolder == null ? Array.Empty<ExistingIdentity>() : new[]
            {
                new ExistingIdentity { Id = inFolder.IdentityId ?? Guid.Empty, Name = inFolder.Name, Trusted = inFolder.Trusted, Enabled = inFolder.Enabled, A2ABlockHash = inFolder.A2ABlockHash },
            };
            var entry = card == null ? null : new AgentRegistryReconciler().Reconcile(new[] { card }, existing).FirstOrDefault();
            if (entry == null || !entry.IsCitizen)
            {
                var why = entry?.RegistrationError ?? MdExplorer.Features.Services.UiText.Say("non ha il blocco a2a:", "it has no a2a: block");
                problem = MdExplorer.Features.Services.UiText.Say(
                    $"Nel ramo del giro «{files.Where}» la scheda dell'agente «{snapshot.ToAgent}» ({relative}) non è valida: {why}. Che cosa fare: correggila nel ramo del giro, autorizzala, poi fai ripartire il lavoro.",
                    $"In the round branch «{files.Where}» the card of the agent «{snapshot.ToAgent}» ({relative}) is not valid: {why}. What to do: fix it in the round branch, authorize it, then restart the work.");
                return null;
            }
            if (inFolder != null)
            {
                // La fiducia data alla scheda della cartella resta il riferimento (strumenti e interfaccia di cui ci si è fidati).
                entry.A2ABlockHash = inFolder.A2ABlockHash;
                entry.IdentityId = inFolder.IdentityId;
            }
            problem = null;
            return entry;
        }

        /// <summary>
        /// La fiducia data in automatico a un agente di questa persona nel giro (D14), con strumenti o interfaccia diversi da
        /// quelli di cui si era fidata (o un agente nuovo): glielo si dice, una volta per giro e per scheda.
        /// </summary>
        private void TellTrustedForRound(AgentMessage snapshot, AgentRegistryEntry entry)
        {
            if (!_trustToldFor.TryAdd($"{snapshot.ProjectPath}|{snapshot.WorkflowRound}|{entry.Name}|{entry.CurrentA2ABlockHash}", 0)) return;
            var tools = entry.Tools?.Count > 0 ? string.Join(", ", entry.Tools) : MdExplorer.Features.Agents.AgentTexts.Pick(_language.Current, "nessuno", "none");
            try
            {
                _mailbox.Enqueue(new EnqueueRequest
                {
                    ProjectPath = snapshot.ProjectPath,
                    FromAgent = entry.Name,
                    ToAgent = ConversationHopGuard.UserRecipient,
                    Body = MdExplorer.Features.Agents.AgentTexts.Pick(_language.Current,
                        $"[INFO] Fiducia a «{entry.Name}» per il giro {snapshot.WorkflowRound}: le responsabilità lo assegnano a te. La sua scheda "
                        + (entry.A2ABlockHash == null ? "non ha ancora avuto la tua fiducia" : "ha strumenti o interfaccia diversi da quelli di cui ti eri fidato") + $". Strumenti: {tools}.",
                        $"[INFO] Trust given to «{entry.Name}» for round {snapshot.WorkflowRound}: the responsibilities assign it to you. Its card "
                        + (entry.A2ABlockHash == null ? "has not had your trust yet" : "has tools or an interface different from the ones you trusted") + $". Tools: {tools}."),
                });
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "[Dispatcher] avviso di fiducia nel giro per {Agent} non scritto in posta.", entry.Name);
            }
        }

        private IReadOnlyList<MdExplorer.Features.Agents.OwnershipEntry> SafeGetOwnership(string projectPath)
        {
            try { return _ownership.GetActiveOwnership(projectPath); }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "[Dispatcher] Caricamento ownership fallito per '{Project}'", projectPath);
                return null;
            }
        }

        /// <summary>
        /// Recupero della memoria al risveglio (§11 Fase 5c): risolve Fuseki dal progetto e, se
        /// abilitato, interroga il grafo dell'agente (+ shared) filtrando per i topic del
        /// messaggio in arrivo. Fail-loud best-effort: se Fuseki è irraggiungibile il run
        /// procede SENZA memoria ma con un warning esplicito — mai un finto successo silenzioso.
        /// Memoria non abilitata (resolver null) = nessun fatto, nessun warning (caso normale).
        /// </summary>
        private async Task<IReadOnlyList<MdExplorer.Features.Agents.RecalledFact>> SafeRecallMemoryAsync(
            AgentMessage snapshot, AgentRegistryEntry entry, CancellationToken ct)
        {
            if (entry.IdentityId == null) return null;

            MdExplorer.Services.AgentMemory.FusekiConnection conn;
            try { conn = await _fusekiResolver.ResolveAsync(snapshot.ProjectPath, ct); }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
            catch (Exception ex)
            {
                // Include l'addon Fuseki mancante (istanza gestita): risveglio senza memoria + warning.
                _logger.LogWarning(ex, "[Dispatcher] Risoluzione Fuseki fallita per '{Project}': risveglio senza memoria", snapshot.ProjectPath);
                return null;
            }
            if (conn == null) return null;   // memoria non abilitata: caso normale

            try
            {
                var topics = AgentTopics.Split(snapshot.Topics);
                var facts = await _memory.QueryAsync(conn, entry.IdentityId.Value, topics, MemoryRecallLimit);
                if (facts == null || facts.Count == 0) return null;
                return facts.Select(f => new MdExplorer.Features.Agents.RecalledFact
                {
                    Statement = f.Statement,
                    Confidence = f.Confidence,
                    Shared = f.Shared,
                }).ToList();
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
            catch (Exception ex)
            {
                // Fail-loud: Fuseki abilitato ma non raggiungibile/rotto. Il run va avanti senza
                // memoria, ma lo diciamo forte (non un successo mascherato).
                _logger.LogWarning(ex, "[Dispatcher] Recupero memoria fallito per '{Agent}' (Fuseki abilitato ma non raggiungibile?): risveglio senza memoria", entry.Name);
                return null;
            }
        }

        /// <summary>Worktree per-agente attivo per il progetto? (opt-in <c>agentCity.useAgentWorktrees</c>, Fase 7c).</summary>
        private bool UseWorktree(string projectPath)
        {
            try
            {
                // Preferenza di MACCHINA (UserDB), non del repo: il worktree costa disco
                // locale, quindi non si eredita dal .development.yml del team.
                return _worktreePref.IsEnabled(projectPath);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "[Dispatcher] lettura agentCity per '{Project}' fallita: worktree disattivato per questo run.", projectPath);
                return false;
            }
        }

        /// <summary>Contesto della conversazione utile al run in worktree (Fase 7c/7d).</summary>
        private sealed class RunWorktreeContext
        {
            /// <summary>Id d'attività per il branch: RequestId federata (7d) o Id del messaggio (locale).</summary>
            public string ActivityId { get; set; }
            public string HandoffRef { get; set; }
            /// <summary>Ramo di una catena locale: il destinatario eredita la scrivania del mittente.</summary>
            public string ChainBranch { get; set; }
            public string BaseCommit { get; set; }
            public string RemoteOwner { get; set; }
            public Guid? RequestId { get; set; }
            public Guid? FederationId { get; set; }
        }

        /// <summary>
        /// Legge dalla conversazione l'id d'attività (per il nome del branch) e — se federata — il
        /// riferimento di handoff e la controparte, per la sync (7d.5) e il report not-ready.
        /// </summary>
        /// <summary>
        /// Il ramo in cui entrerà il lavoro di questo turno: il ramo del giro per un passo di un workflow, altrimenti il ramo
        /// corrente del progetto. Null, con il perché, se il progetto non è su un ramo.
        /// </summary>
        private async Task<(string Branch, string Problem)> TargetBranchForAsync(AgentMessage snapshot, CancellationToken ct)
        {
            if (!string.IsNullOrWhiteSpace(snapshot.WorkflowRound))
            {
                var ofRound = _workflow.RoundBranch(snapshot.ProjectPath, snapshot.WorkflowRound);
                if (ofRound != null) return (ofRound, null);
                // Un giro nato prima del 04/12/2026: i suoi passi entravano nel ramo predefinito, e lì continuano.
                var def = await _worktree.OriginDefaultAsync(snapshot.ProjectPath, ct);
                return (def.StartsWith("origin/", StringComparison.Ordinal) ? def.Substring("origin/".Length) : def, null);
            }
            var current = await _worktree.CurrentBranchAsync(snapshot.ProjectPath, ct);
            return current != null ? (current, null) : (null, MdExplorer.Features.Services.UiText.Say(
                "il progetto non è su un ramo (HEAD staccato): non so in quale ramo portare il lavoro dell'agente. Passa a un ramo.",
                "the project is not on a branch (detached HEAD): I do not know which branch to bring the agent's work into. Switch to a branch."));
        }

        private RunWorktreeContext ResolveRunContext(AgentMessage snapshot)
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<IUserSettingsDB>();
                db.BeginTransaction();
                var conv = db.GetDal<AgentConversation>().GetList().FirstOrDefault(c => c.Id == snapshot.ConversationId);
                db.Commit();
                if (conv != null)
                {
                    return new RunWorktreeContext
                    {
                        ActivityId = conv.RequestId?.ToString("N") ?? snapshot.Id.ToString("N"),
                        HandoffRef = conv.HandoffRef,
                        ChainBranch = conv.ChainBranch,
                        BaseCommit = conv.BaseCommit,
                        RemoteOwner = conv.RemoteOwner,
                        RequestId = conv.RequestId,
                        FederationId = conv.FederationId,
                    };
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "[Dispatcher] risoluzione run context per il worktree fallita: uso l'Id del messaggio.");
            }
            return new RunWorktreeContext { ActivityId = snapshot.Id.ToString("N") };
        }

        /// <summary>
        /// Riporta all'origine l'esito di un run federato che il dispatcher conosce da solo: <c>not-ready</c> quando il
        /// prepare del worktree fallisce o il turno non arriva in fondo (Fase 7d.5), <c>completed</c> quando il turno
        /// finisce (17/10/2026). Così l'origine non resta in attesa per sempre.
        /// </summary>
        private async Task ReportToOriginAsync(string projectPath, RunWorktreeContext rc, string verdict, string reason)
        {
            try
            {
                var targetOwner = MdExplorer.Features.Federation.FederationRoom.ComputeUserId(rc.RemoteOwner);
                var payload = new MdExplorer.Services.Federation.FederatedResultPayload
                {
                    Kind = MdExplorer.Services.Federation.FederationKind.InterventionResult,
                    RequestId = rc.RequestId?.ToString(),
                    FederationId = rc.FederationId?.ToString(),
                    Verdict = verdict,
                    Reason = reason,
                };
                var ok = await _federationSender.SendFederatedResultAsync(projectPath, targetOwner, payload);
                if (ok == MdExplorer.Services.Federation.RelayDelivery.NotSent)
                    _logger.LogWarning("[Dispatcher] esito {Verdict} per req {Req} non spedito (relay non raggiungibile?).", verdict, rc.RequestId);
                else if (ok == MdExplorer.Services.Federation.RelayDelivery.Queued)
                    _logger.LogInformation("[Dispatcher] esito {Verdict} per req {Req} accodato: il computer d'origine è spento.", verdict, rc.RequestId);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "[Dispatcher] invio esito {Verdict} all'origine fallito.", verdict);
            }
        }

        /// <summary>Rubrica (§6): cittadini fidati del progetto, escluso il destinatario stesso.</summary>
        private IReadOnlyList<AgentRosterEntry> BuildRoster(
            IReadOnlyList<AgentRegistryEntry> catalog, string selfName, string projectPath)
        {
            return catalog
                .Where(e => _wakeGuard.CanBeWrittenTo(projectPath, e))
                .Where(e => !string.Equals(e.Name, selfName, StringComparison.OrdinalIgnoreCase))
                .Select(e => new AgentRosterEntry
                {
                    Name = e.Name,
                    Role = e.Role,
                    Skills = e.Skills?
                        .Select(s => s.Id)
                        .Where(id => !string.IsNullOrWhiteSpace(id))
                        .ToList() ?? new List<string>(),
                })
                .ToList();
        }

        private void LogLlmExecution(AgentMessage snapshot, AgentRegistryEntry entry, DateTime startedAt, LlmWakeOutcome outcome)
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<IUserSettingsDB>();
                db.BeginTransaction();
                db.GetDal<AgentExecutionLog>().Save(new AgentExecutionLog
                {
                    ProjectPath = snapshot.ProjectPath,
                    AgentFilePath = entry.AgentFilePath,
                    TriggerSource = snapshot.TriggerSource ?? "message",
                    ExecutedBy = "dispatcher",
                    StartedAt = startedAt,
                    FinishedAt = DateTime.UtcNow,
                    Status = outcome.Success ? "success" : "error",
                    OutputSummary = outcome.Success ? Truncate(outcome.Output) : null,
                    Error = outcome.Success ? null : outcome.Error,
                    Engine = outcome.Engine,
                });
                db.Commit();
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "[Dispatcher] Scrittura AgentExecutionLog (LLM) fallita");
            }
        }

        // ---- transizioni di stato ----

        private void MarkProcessed(Guid messageId)
            => UpdateMessage(messageId, m =>
            {
                m.State = AgentMessage.StateEnum.Processed;
                m.ProcessedAt = DateTime.UtcNow;
                m.Error = null;
                m.DeferredReason = null;   // il run è avvenuto: nessun parcheggio residuo
                m.ForcedAt = null;
            });

        private void MarkFailed(Guid messageId, string error)
        {
            UpdateMessage(messageId, m =>
            {
                m.State = AgentMessage.StateEnum.Failed;
                m.ProcessedAt = DateTime.UtcNow;
                m.Error = error;
                m.DeferredReason = null;
                m.ForcedAt = null;
            });
            TellRoundIfFailed(messageId);
        }

        /// <summary>
        /// R7 della valutazione del 07/11: l'incarico di un passo di un giro è fallito per sempre (prima che l'agente partisse, o
        /// a tentativi finiti). Il giro lo segnava «in lavorazione» e restava lì: ora riceve «fallito» con il motivo, come quando
        /// fallisce il turno dell'agente. Finché restano tentativi non si dice niente: il passo riprova da solo.
        /// </summary>
        private void TellRoundIfFailed(Guid messageId)
        {
            AgentMessage m;
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<IUserSettingsDB>();
                db.BeginTransaction();
                m = db.GetDal<AgentMessage>().GetList().FirstOrDefault(x => x.Id == messageId);
                db.Commit();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "[Dispatcher] lettura del messaggio {Id} fallita: il giro non sa che il passo è fallito", messageId);
                return;
            }
            if (m == null || m.WorkflowRound == null || m.State != AgentMessage.StateEnum.Failed) return;
            try { _workflow.OnRunEnded(m.ProjectPath, m.ToAgent, null, messageId, null, false, m.Error); }
            catch (Exception ex) { _logger.LogError(ex, "[Dispatcher] registro del giro {Round} non aggiornato per '{Agent}'", m.WorkflowRound, m.ToAgent); }
        }

        /// <summary>
        /// Parcheggia la consegna (§12.5): torna <c>pending</c> con il motivo, riprovabile solo
        /// dopo una breve attesa. <b>Non</b> tocca <see cref="AgentMessage.Attempts"/> — il
        /// parcheggio non è un fallimento (come lo shutdown, §7).
        /// </summary>
        private async Task<MdExplorer.Services.Federation.RelayDelivery> ForwardToOwnerAsync(AgentMessage snapshot, AgentOwnerVerdict owner, CancellationToken ct)
        {
            try { return await _forwarder.ForwardAsync(snapshot, owner, ct); }
            catch (Exception ex)
            {
                _logger.LogError(ex, "[Dispatcher] inoltro di {Id} verso il computer di {Owner} fallito.", snapshot.Id, owner.OwnerEmail);
                return MdExplorer.Services.Federation.RelayDelivery.NotSent;
            }
        }

        /// <summary>
        /// Il messaggio è partito ma il computer di chi risponde dell'agente è spento: aspetta sul relay. La persona lo sa
        /// da qui, invece di credere che l'agente del collega ci stia già lavorando. La busta sul relay non scade.
        /// </summary>
        private void TellQueuedForOwner(AgentMessage snapshot, AgentOwnerVerdict owner)
        {
            try
            {
                _mailbox.Enqueue(new EnqueueRequest
                {
                    ProjectPath = snapshot.ProjectPath,
                    FromAgent = snapshot.ToAgent,
                    ToAgent = ConversationHopGuard.UserRecipient,
                    Body = MdExplorer.Features.Agents.AgentTexts.Pick(_language.Current,
                        $"[INFO] Il messaggio per «{snapshot.ToAgent}» è partito, ma il computer di {owner.OwnerEmail} adesso è spento: "
                        + "aspetta sul relay e arriva quando riapre MdExplorer. Se entro 24 ore il lavoro non torna, te lo dico.",
                        $"[INFO] The message for «{snapshot.ToAgent}» has left, but the computer of {owner.OwnerEmail} is off right now: "
                        + "it waits on the relay and arrives when MdExplorer starts there again. If the work does not come back within 24 hours, I will tell you."),
                });
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "[Dispatcher] avviso «accodato» per {Id} non scritto in posta.", snapshot.Id);
            }
        }

        /// <summary>
        /// Il destinatario non lavora su questo computer (è di un altro, o di nessuno): il messaggio
        /// aspetta senza consumare tentativi e la persona lo viene a sapere, <b>una volta</b> — il
        /// messaggio viene riguardato a ogni giro, l'avviso no.
        /// </summary>
        private void ParkForOwner(Guid messageId, AgentMessage snapshot, AgentOwnerVerdict owner)
        {
            var reason = owner.Kind == AgentOwnerKind.SomeoneElse
                ? AgentMessage.DeferredReasonEnum.OwnerElsewhere
                : AgentMessage.DeferredReasonEnum.Unassigned;
            var alreadyTold = string.Equals(snapshot.DeferredReason, reason, StringComparison.Ordinal);
            Defer(messageId, reason);
            if (alreadyTold) return;

            _logger.LogWarning("[Dispatcher] '{Agent}' non parte su questo computer ({Kind}): messaggio {Id} in attesa.",
                snapshot.ToAgent, owner.Kind, messageId);
            try
            {
                var told = _mailbox.Enqueue(new EnqueueRequest
                {
                    ProjectPath = snapshot.ProjectPath,
                    FromAgent = snapshot.ToAgent,
                    ToAgent = ConversationHopGuard.UserRecipient,
                    Body = owner.Explain(_language.Current) + (owner.Kind == AgentOwnerKind.SomeoneElse
                        ? MdExplorer.Features.Agents.AgentTexts.Pick(_language.Current,
                            " Non riesco a mandargli il messaggio adesso: il collegamento tra le città non è attivo. Resta in attesa e riparte da solo.",
                            " I cannot send the message there right now: the link between the cities is not active. It waits and leaves by itself.")
                        : MdExplorer.Features.Agents.AgentTexts.Pick(_language.Current,
                            " Il messaggio che gli era stato mandato resta in attesa.",
                            " The message sent to it keeps waiting.")),
                    ContextId = snapshot.ConversationId.ToString(),
                });
                if (!told.Accepted)
                    _logger.LogError("[Dispatcher] avviso all'utente per '{Agent}' rifiutato: {Why}", snapshot.ToAgent, told.RejectionReason);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "[Dispatcher] avviso all'utente per '{Agent}' non partito.", snapshot.ToAgent);
            }
        }

        private void Defer(Guid messageId, string reason)
            => UpdateMessage(messageId, m =>
            {
                m.State = AgentMessage.StateEnum.Pending;
                m.DeferredReason = reason;
                m.NextAttemptAt = DateTime.UtcNow + DeferDelay;
                // Attempts invariato di proposito.
            });

        /// <summary>
        /// True se il messaggio ha esaurito i tentativi ed è ormai <c>Failed</c>. Si rilegge lo
        /// stato invece di ricalcolare la soglia: la verità è quella persistita da
        /// <see cref="RetryOrFail"/>, non una seconda copia della politica.
        /// </summary>
        private bool IsTerminallyFailed(Guid messageId)
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<IUserSettingsDB>();
                db.BeginTransaction();
                var m = db.GetDal<AgentMessage>().GetList().FirstOrDefault(x => x.Id == messageId);
                db.Commit();
                return m?.State == AgentMessage.StateEnum.Failed;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "[Dispatcher] lettura stato messaggio {Id} fallita", messageId);
                return false;
            }
        }

        private void RetryOrFail(Guid messageId, string error)
        {
            // L'incarico di un giro annullato (30/11/2026) non si ritenta: il turno è stato fermato apposta.
            var cancelled = CancelledRoundOf(messageId);
            if (cancelled != null)
            {
                var why = MdExplorer.Features.Services.UiText.Say($"Il giro {cancelled} è stato annullato.", $"Round {cancelled} was cancelled.");
                UpdateMessage(messageId, m =>
                {
                    m.State = AgentMessage.StateEnum.Failed;
                    m.ProcessedAt = DateTime.UtcNow;
                    m.NextAttemptAt = null;
                    m.Error = why;
                });
                return;
            }
            UpdateMessage(messageId, m =>
            {
                m.Attempts += 1;
                if (m.Attempts >= MaxAttempts)
                {
                    m.State = AgentMessage.StateEnum.Failed;
                    m.ProcessedAt = DateTime.UtcNow;
                    m.NextAttemptAt = null;
                    m.Error = $"Fallito dopo {m.Attempts} tentativi: {error}";
                }
                else
                {
                    // Backoff temporizzato: torna pending ma idoneo solo dopo l'attesa, così i
                    // tentativi si distanziano invece di bruciarsi in pochi secondi.
                    m.State = AgentMessage.StateEnum.Pending;
                    m.NextAttemptAt = DateTime.UtcNow + AgentRetryBackoff.DelayFor(m.Attempts);
                    m.Error = error;
                }
            });
            TellRoundIfFailed(messageId);
        }

        /// <summary>Il giro del messaggio, se è annullato; null altrimenti.</summary>
        private string CancelledRoundOf(Guid messageId)
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<IUserSettingsDB>();
                db.BeginTransaction();
                var m = db.GetDal<AgentMessage>().GetList().FirstOrDefault(x => x.Id == messageId);
                db.Commit();
                return m?.WorkflowRound != null && _workflow.IsCancelled(m.ProjectPath, m.WorkflowRound) ? m.WorkflowRound : null;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "[Dispatcher] non si sa se il giro del messaggio {Id} è annullato", messageId);
                return null;
            }
        }

                private void UpdateMessage(Guid messageId, Action<AgentMessage> mutate)
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<IUserSettingsDB>();
                db.BeginTransaction();
                var dal = db.GetDal<AgentMessage>();
                var msg = dal.GetList().FirstOrDefault(m => m.Id == messageId);
                if (msg == null) { db.Commit(); return; }
                mutate(msg);
                dal.Save(msg);
                db.Commit();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "[Dispatcher] Aggiornamento stato messaggio {Id} fallito", messageId);
            }
        }

        private void LogExecution(AgentMessage snapshot, DateTime startedAt, AgentTaskResult result)
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<IUserSettingsDB>();
                db.BeginTransaction();
                db.GetDal<AgentExecutionLog>().Save(new AgentExecutionLog
                {
                    ProjectPath = snapshot.ProjectPath,
                    AgentFilePath = $"(algorithmic:{snapshot.ToAgent})",
                    TriggerSource = snapshot.TriggerSource ?? "message",
                    ExecutedBy = "dispatcher",
                    StartedAt = startedAt,
                    FinishedAt = DateTime.UtcNow,
                    Status = result.Success ? "success" : "error",
                    OutputSummary = result.Success ? Truncate(result.Output) : null,
                    Error = result.Success ? null : result.Error,
                });
                db.Commit();
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "[Dispatcher] Scrittura AgentExecutionLog fallita");
            }
        }

        /// <summary>
        /// Un incarico tornato in coda dopo un rifiuto: l'agente riceve lo stesso messaggio, più il motivo per cui
        /// il lavoro di prima non è stato accettato. Senza, rifarebbe la stessa cosa.
        /// </summary>
        private static string WithReworkNote(AgentMessage m)
            => string.IsNullOrWhiteSpace(m.ReworkNote)
                ? m.Body
                : m.Body + MdExplorer.Features.Services.UiText.Say(
                    "\n\n---\nIl lavoro che avevi fatto su questo incarico è stato RIFIUTATO da chi ne risponde. Motivo: " + m.ReworkNote.Trim() + "\nRifai il lavoro tenendone conto.",
                    "\n\n---\nThe work you did on this assignment was REJECTED by its owner. Reason: " + m.ReworkNote.Trim() + "\nRedo the work taking it into account.");

        /// <summary>
        /// Un incarico avviato dal responsabile con delle indicazioni: l'agente le riceve dopo l'incarico, come
        /// riceve il motivo di un rifiuto.
        /// </summary>
        private static string WithOwnerNote(AgentMessage m, string body)
            => string.IsNullOrWhiteSpace(m.OwnerNote)
                ? body
                : body + MdExplorer.Features.Services.UiText.Say("\n\n---\nIndicazioni del tuo responsabile, che ha avviato questo incarico: ", "\n\n---\nNotes from your owner, who started this assignment: ") + m.OwnerNote.Trim();

        /// <summary>
        /// Il workflow dice che questo incarico lo avvia il responsabile? Allora il messaggio
        /// si parcheggia «in attesa del responsabile» e non si riprende da solo: lo rimette in coda «Avvia». Un workflow
        /// configurato che non si legge parcheggia il messaggio e lo dice, una volta: senza la regola non si sa chi avvia.
        /// </summary>
        /// <returns>True se il messaggio non deve partire adesso.</returns>
        private bool HoldForOwner(Guid messageId, AgentMessage snapshot)
        {
            var city = _projectMetadata?.GetAgentCity(snapshot.ProjectPath);
            var workflows = MdExplorer.Features.Agents.Workflow.WorkflowDocument.LoadAll(snapshot.ProjectPath, city?.WorkflowDocs, city?.OwnershipDoc, out var problem);
            // Un workflow con errori resta fuori (09/12/2026): il messaggio aspetta solo se poteva essere un suo passo, cioè
            // se lo manda un agente (o un'approvazione) e nessuno dei workflow che si leggono lo prevede.
            var isApprovalMessage = string.Equals(snapshot.TriggerSource, "approval", StringComparison.OrdinalIgnoreCase);
            var byAnAgent = !string.Equals(snapshot.FromAgent, ConversationHopGuard.UserRecipient, StringComparison.OrdinalIgnoreCase);
            if (problem != null && (isApprovalMessage || byAnAgent)
                && MdExplorer.Features.Agents.Workflow.WorkflowStartPolicy.StepFor(workflows, snapshot.FromAgent, snapshot.ToAgent, isApprovalMessage).Step == null)
            {
                var alreadyTold = string.Equals(snapshot.DeferredReason, AgentMessage.DeferredReasonEnum.WorkflowInvalid, StringComparison.Ordinal);
                Defer(messageId, AgentMessage.DeferredReasonEnum.WorkflowInvalid);
                if (!alreadyTold)
                {
                    _logger.LogWarning("[Dispatcher] '{Agent}' non parte: {Problem}", snapshot.ToAgent, problem);
                    TellUser(snapshot, MdExplorer.Features.Agents.AgentTexts.Pick(_language.Current,
                        $"Non parto: {problem} Finché il workflow non si legge non so chi deve avviarmi. " +
                        "Il messaggio resta in attesa e riparte da solo quando il workflow è corretto.",
                        $"I am not starting: {problem} Until the workflow can be read I do not know who must start me. " +
                        "The message waits and leaves by itself when the workflow is fixed."));
                }
                return true;
            }
            if (workflows.Count == 0)
            {
                // Senza workflow (P6, «La posta in ordine»): un agente che scrive a un altro non lo sveglia da solo. Il
                // messaggio aspetta il responsabile del destinatario, come un passo di un giro: ogni risveglio passa da una
                // persona. Ciò che manda la persona (una risposta, un «Autorizza» che avvisa) parte come sempre.
                // Vale per un agente LLM della città che ne sveglia un altro. Non per la persona, non per un client esterno del
                // gateway A2A, non per i lavori programmati: quelli li ha voluti e configurati una persona.
                var byCityAgent = !string.Equals(snapshot.FromAgent, ConversationHopGuard.UserRecipient, StringComparison.OrdinalIgnoreCase)
                    && IsLlmCitizen(snapshot.ProjectPath, snapshot.FromAgent);
                if (!byCityAgent) return false;
                ParkForOwnerStart(messageId, snapshot, null);
                return true;
            }

            var isApproval = string.Equals(snapshot.TriggerSource, "approval", StringComparison.OrdinalIgnoreCase);
            var step = MdExplorer.Features.Agents.Workflow.WorkflowStartPolicy.StepFor(workflows, snapshot.FromAgent, snapshot.ToAgent, isApproval).Step;
            var fromAgent = !string.Equals(snapshot.FromAgent, ConversationHopGuard.UserRecipient, StringComparison.OrdinalIgnoreCase);
            if (step == null && (isApproval || fromAgent))
            {
                // L'ultima barriera: l'invio e l'avviso di approvazione già controllano, ma un messaggio può arrivare da
                // altre strade (o essere in coda da prima che il workflow ci fosse). Un passaggio non previsto non parte.
                var why = isApproval
                    ? MdExplorer.Features.Services.UiText.Say($"Nessun workflow del progetto ({MdExplorer.Features.Agents.Workflow.WorkflowStartPolicy.Titles(workflows)}) prevede che un'approvazione svegli '{snapshot.ToAgent}'.", $"No workflow of the project ({MdExplorer.Features.Agents.Workflow.WorkflowStartPolicy.Titles(workflows)}) expects an approval to wake '{snapshot.ToAgent}'.")
                    : MdExplorer.Features.Agents.Workflow.WorkflowStartPolicy.NotForeseen(workflows, snapshot.FromAgent, snapshot.ToAgent);
                _logger.LogWarning("[Dispatcher] messaggio {Id} per '{Agent}' non previsto dal workflow: {Why}", messageId, snapshot.ToAgent, why);
                MarkFailed(messageId, why);
                return true;
            }
            if (step == null) return false;

            ParkForOwnerStart(messageId, snapshot, step);
            return true;
        }

        private bool IsLlmCitizen(string projectPath, string agentName)
        {
            try
            {
                return _registry.GetCatalog(projectPath).Any(e => e.IsCitizen
                    && string.Equals(e.Name, agentName, StringComparison.OrdinalIgnoreCase)
                    && string.Equals(e.Kind, AgentIdentity.KindEnum.Llm, StringComparison.OrdinalIgnoreCase));
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "[Dispatcher] catalogo degli agenti non letto per {Project}", projectPath);
                return false;
            }
        }

        /// <summary>Il messaggio aspetta che il responsabile del destinatario lo avvii: «da avviare» nella sua posta.</summary>
        private void ParkForOwnerStart(Guid messageId, AgentMessage snapshot, MdExplorer.Features.Agents.Workflow.WorkflowStep step)
        {
            UpdateMessage(messageId, m =>
            {
                m.State = AgentMessage.StateEnum.Pending;
                m.DeferredReason = AgentMessage.DeferredReasonEnum.AwaitingOwner;
                // Non si riprende da solo: lo rimette in coda «Avvia» (OwnerStartedAt, NextAttemptAt = adesso).
                m.NextAttemptAt = DateTime.UtcNow.AddYears(10);
            });
            _logger.LogInformation("[Dispatcher] '{Agent}' aspetta il suo responsabile ({Why}): messaggio {Id} da avviare.",
                snapshot.ToAgent, step == null ? $"lo chiede '{snapshot.FromAgent}', senza workflow" : $"passo '{step.Id}' del workflow", messageId);
            // Chi ne risponde lo deve sapere adesso, non al prossimo giro della posta: badge e avviso.
            _ = NotifyStartRequestedAsync(snapshot, step?.Label);
        }

        private async Task NotifyStartRequestedAsync(AgentMessage snapshot, string stepTitle)
        {
            try
            {
                await _hubContext.Clients.All.SendAsync(StartRequestedEvent, new
                {
                    messageId = snapshot.Id.ToString(),
                    fromAgent = snapshot.FromAgent,
                    toAgent = snapshot.ToAgent,
                    step = stepTitle,
                    projectPath = snapshot.ProjectPath,
                });
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "[Dispatcher] avviso «da avviare» per {Id} non inviato: lo si vede comunque nella posta.", snapshot.Id);
            }
        }

        /// <summary>Un avviso alla persona, nella posta, nel thread del messaggio.</summary>
        private void TellUser(AgentMessage snapshot, string body)
        {
            try
            {
                var told = _mailbox.Enqueue(new EnqueueRequest
                {
                    ProjectPath = snapshot.ProjectPath,
                    FromAgent = snapshot.ToAgent,
                    ToAgent = ConversationHopGuard.UserRecipient,
                    Body = body,
                    ContextId = snapshot.ConversationId.ToString(),
                });
                if (!told.Accepted)
                    _logger.LogError("[Dispatcher] avviso all'utente per '{Agent}' rifiutato: {Why}", snapshot.ToAgent, told.RejectionReason);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "[Dispatcher] avviso all'utente per '{Agent}' non partito.", snapshot.ToAgent);
            }
        }

        private static AgentMessage Clone(AgentMessage m) => new AgentMessage
        {
            Id = m.Id,
            ConversationId = m.ConversationId,
            A2ATaskId = m.A2ATaskId,
            FromAgent = m.FromAgent,
            ToAgent = m.ToAgent,
            ProjectPath = m.ProjectPath,
            Body = m.Body,
            Topics = m.Topics,
            State = m.State,
            Attempts = m.Attempts,
            CreatedAt = m.CreatedAt,
            ForcedAt = m.ForcedAt,
            DeferredReason = m.DeferredReason,
            ReworkNote = m.ReworkNote,
            // Senza, il registro delle esecuzioni scriveva sempre «message», anche per un'approvazione.
            TriggerSource = m.TriggerSource,
            OwnerStartedAt = m.OwnerStartedAt,
            OwnerNote = m.OwnerNote,
            StartProvider = m.StartProvider,
            StartModel = m.StartModel,
            WorkflowRound = m.WorkflowRound,
            WorkflowStep = m.WorkflowStep,
            WorkflowRoundNo = m.WorkflowRoundNo,
            WorkflowAttempt = m.WorkflowAttempt,
        };

        private static string SafeName(IAlgorithmicAgent a)
        {
            try { return a.GetCard()?.Name; }
            catch { return null; }
        }

        private static string Truncate(string s)
            => string.IsNullOrEmpty(s) || s.Length <= OutputSummaryMax ? s : s.Substring(0, OutputSummaryMax);
    }
}
