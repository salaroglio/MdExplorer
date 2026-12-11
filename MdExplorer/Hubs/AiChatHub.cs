using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using MdExplorer.Features.Services;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using MdExplorer.Abstractions.Services;
using MdExplorer.bll.Services.AI;
using MdExplorer.bll.Models.AI;
using MdExplorer.Features.Services.AI;
using MdExplorer.Features.Services.AI.ClaudeCode;
using MdExplorer.Features.Services.AI.OpenCode;
using MdExplorer.Features.Services.AI.Codex;
using MdExplorer.Features.Services.AI.CopilotChat;
using MdExplorer.Services.DatabaseManager;
using MdExplorer.Services.FileSystemWatcherManager;

namespace MdExplorer.Hubs
{
    public class AiChatHub : Hub
    {
        private readonly Features.Services.IAiChatService _aiChatService;
        private readonly Features.Services.IModelDownloadService _downloadService;
        private readonly Features.Services.IGeminiApiService _geminiService;
        private readonly ILogger<AiChatHub> _logger;
        private readonly IEnumerable<IAiProvider> _aiProviders;
        private readonly ToolExecutor _toolExecutor;
        private readonly Features.Services.ChatInteractionLogger _chatLogger;
        private readonly IDatabaseManager _databaseManager;
        private readonly IFileSystemWatcherManager _watcherManager;
        private readonly Features.Services.AI.LocalLlamaProvider _localProvider;
        private readonly CopilotChatSessionPool _copilotChatPool;
        private readonly ClaudeCodeSessionPool _claudeCodePool;
        private readonly Services.E2e.E2eLaunchService _e2eLaunch;
        private readonly IHubContext<AiChatHub> _hubContext;
        private readonly OpenCodeSessionPool _openCodePool;
        private readonly CodexSessionPool _codexPool;
        /// <summary>Serve per una cosa sola: sapere quali gruppi di funzionalità MCP accendere per il progetto.</summary>
        private readonly Abstractions.DB.IUserSettingsDB _userSettingsDB;
        private readonly IServiceScopeFactory _scopeFactory;

        // ── Turno in background ─────────────────────────────────────────────────────────────
        // SignalR esegue UNA invocazione alla volta per connessione: un turno di chat tenuto
        // dentro il metodo dell'hub teneva in coda anche CancelPrompt, e lo Stop arrivava solo a
        // risposta finita. Ora il turno gira in background e il metodo torna subito. Ma quando il
        // metodo torna SignalR smaltisce l'hub (Context e Clients lanciano ObjectDisposedException)
        // e lo scope DI dell'invocazione (ToolExecutor, IUserSettingsDB): il turno usa quindi
        // valori catturati prima di tornare e un suo scope. Fuori da un turno valgono gli originali.
        private string _turnConnectionId;
        private IClientProxy _turnCaller;
        private CancellationToken? _turnAborted;
        private ToolExecutor _turnToolExecutor;
        private Abstractions.DB.IUserSettingsDB _turnUserSettingsDB;
        /// <summary>La registrazione del turno nella cronologia: i parser vi mandano chiamate e risultati interi degli strumenti.</summary>
        private Services.ChatHistory.ChatTurnRecording _turnRecording;
        /// <summary>Connessioni a cui si è già detto che il CLI di Claude non dà il testo del ragionamento: una volta sola.</summary>
        private static readonly ConcurrentDictionary<string, byte> _toldNoClaudeThinking = new();
        /// <summary>Connessioni a cui si è già detto che Codex non ha mandato il testo del ragionamento: una volta sola.</summary>
        private static readonly ConcurrentDictionary<string, byte> _toldNoCodexThinking = new();

        private string ConnectionId => _turnConnectionId ?? Context.ConnectionId;
        private IClientProxy Caller => _turnCaller ?? Clients.Caller;
        private CancellationToken ConnectionAborted => _turnAborted ?? Context.ConnectionAborted;
        private ToolExecutor Tools => _turnToolExecutor ?? _toolExecutor;
        private Abstractions.DB.IUserSettingsDB UserSettings => _turnUserSettingsDB ?? _userSettingsDB;

        /// <summary>
        /// Un turno alla volta per connessione, come quando SignalR li metteva in coda: la sessione
        /// del motore (Claude, Copilot, opencode) e lo slot dello Stop sono per connessione, due
        /// turni insieme si pesterebbero. La coda però non blocca più le altre invocazioni.
        /// </summary>
        private static readonly ConcurrentDictionary<string, SemaphoreSlim> _turnGates = new();

        // Static dictionary to store chat mode per connection
        private static readonly ConcurrentDictionary<string, ChatModeInfo> _connectionChatModes =
            new ConcurrentDictionary<string, ChatModeInfo>();

        // Static dictionary to store current document context per connection
        private static readonly ConcurrentDictionary<string, DocumentContext> _connectionDocumentContexts =
            new ConcurrentDictionary<string, DocumentContext>();

        // Maps AiChatHub connectionId → MonitorMDHub connectionId (for project path lookup)
        private static readonly ConcurrentDictionary<string, string> _connectionProjectConnectionIds =
            new ConcurrentDictionary<string, string>();

        // Static dictionary to store conversation history per connection per channel
        private static readonly ConcurrentDictionary<string, ConcurrentDictionary<string, ConversationHistory>> _connectionHistories =
            new ConcurrentDictionary<string, ConcurrentDictionary<string, ConversationHistory>>();

        private class ChatModeInfo
        {
            public Abstractions.Models.AI.ProviderType? ProviderType { get; set; }
            public string ModelId { get; set; }

            // Backward compatibility properties
            public bool UseGemini => ProviderType == Abstractions.Models.AI.ProviderType.Gemini;
            public string GeminiModel => UseGemini ? ModelId : "gemini-1.5-flash";
        }

        private class DocumentContext
        {
            public string CurrentDocumentPath { get; set; }
        }

        private class ConversationHistory
        {
            public List<bll.Models.AI.ConversationMessage> Messages { get; set; } = new List<bll.Models.AI.ConversationMessage>();
        }

        public AiChatHub(
            Features.Services.IAiChatService aiChatService,
            Features.Services.IModelDownloadService downloadService,
            Features.Services.IGeminiApiService geminiService,
            ILogger<AiChatHub> logger,
            IEnumerable<IAiProvider> aiProviders,
            ToolExecutor toolExecutor,
            Features.Services.ChatInteractionLogger chatLogger,
            IDatabaseManager databaseManager,
            IFileSystemWatcherManager watcherManager,
            Features.Services.AI.LocalLlamaProvider localProvider,
            CopilotChatSessionPool copilotChatPool,
            ClaudeCodeSessionPool claudeCodePool,
            OpenCodeSessionPool openCodePool,
            Abstractions.DB.IUserSettingsDB userSettingsDB,
            Services.E2e.E2eLaunchService e2eLaunch,
            IHubContext<AiChatHub> hubContext,
            Services.MarkDiagram.MarkAgentBriefings briefings,
            Services.CodeGraph.ICodeRootService codeRoots,
            Services.CodeGraph.ICodeGraphTurnRefresher turnRefresher,
            IServiceScopeFactory scopeFactory,
            Services.ChatHistory.ChatHistoryRecorder chatHistory,
            ICopilotChatTransportSource copilotTransport,
            CodexSessionPool codexPool = null,
            Services.AI.PreparedPrompts preparedPrompts = null)
        {
            _preparedPrompts = preparedPrompts;
            _codexPool = codexPool;
            _chatHistory = chatHistory;
            _copilotTransport = copilotTransport;
            _scopeFactory = scopeFactory;
            _briefings = briefings;
            _codeRoots = codeRoots;
            _turnRefresher = turnRefresher;
            _e2eLaunch = e2eLaunch;
            _hubContext = hubContext;
            _aiChatService = aiChatService;
            _downloadService = downloadService;
            _geminiService = geminiService;
            _logger = logger;
            _aiProviders = aiProviders;
            _toolExecutor = toolExecutor;
            _chatLogger = chatLogger;
            _databaseManager = databaseManager;
            _watcherManager = watcherManager;
            _localProvider = localProvider;
            _copilotChatPool = copilotChatPool;
            _claudeCodePool = claudeCodePool;
            _openCodePool = openCodePool;
            _userSettingsDB = userSettingsDB;
        }

        /// <summary>
        /// Gets the project path for the current connection via DatabaseManager.
        /// </summary>
        /// <summary>
        /// Gets the project path using the MonitorMDHub connectionId
        /// that was sent by the frontend via SetProjectConnectionId.
        /// </summary>
        private string GetProjectPath() => GetProjectPath(out _);

        /// <summary>
        /// Project path of this chat connection, plus the reason when there is none.
        ///
        /// Two links have to be closed and they break differently, so saying only "path
        /// unknown" costs an hour of guessing every time: either the client never told us
        /// which project connection it belongs to, or it told us one that no open project
        /// answers for (typically a MonitorMDHub id that has since been replaced by a
        /// reconnection). <paramref name="whyNot"/> says which.
        /// </summary>
        private string GetProjectPath(out string whyNot)
        {
            whyNot = null;

            // Use the MonitorMDHub connectionId (sent by frontend) to find the project path
            var hasProjectConnId = _connectionProjectConnectionIds.TryGetValue(ConnectionId, out var projectConnId)
                                   && !string.IsNullOrEmpty(projectConnId);
            if (hasProjectConnId)
            {
                var projectPath = _watcherManager.GetProjectPath(projectConnId);
                if (!string.IsNullOrEmpty(projectPath))
                    return projectPath;
            }

            whyNot = hasProjectConnId
                ? MdExplorer.Features.Services.UiText.Say($"la chat è legata alla connessione di progetto '{projectConnId}', che non corrisponde a nessun progetto aperto "
                  + "(di solito perché quella connessione è stata sostituita da una riconnessione)",
                  $"the chat is bound to the project connection '{projectConnId}', which matches no open project "
                  + "(usually because that connection was replaced by a reconnection)")
                : MdExplorer.Features.Services.UiText.Say("la chat non ha ancora ricevuto quale progetto sta guardando", "the chat has not yet been told which project it is looking at");

            _logger.LogWarning("⚠️ Unable to get project path ({WhyNot}). AiChat connectionId={AiChatConnId}, projectConnId={ProjectConnId}",
                whyNot, ConnectionId, hasProjectConnId ? projectConnId : "not set");
            return string.Empty;
        }

        /// <summary>
        /// Aborts the prompt currently streaming for this connection (user pressed Stop in the
        /// chat). No-op when nothing is in flight. The active PromptAsync unwinds and tells the
        /// Copilot agent to stop (session/cancel); the caller's SendMessage then completes the
        /// turn normally, so whatever was already streamed stays visible.
        /// </summary>
        public Task<bool> CancelPrompt()
        {
            // Si interroga ogni motore: il turno in volo appartiene a uno solo di loro, ma
            // chiedere a entrambi costa nulla ed evita che lo Stop funzioni su un provider e
            // resti muto sull'altro.
            var cancelledCopilot = _copilotChatPool?.CancelActivePrompt(ConnectionId) ?? false;
            var cancelledClaude = _claudeCodePool?.CancelActivePrompt(ConnectionId) ?? false;
            var cancelledOpenCode = _openCodePool?.CancelActivePrompt(ConnectionId) ?? false;
            var cancelledCodex = _codexPool?.CancelActivePrompt(ConnectionId) ?? false;
            var cancelled = cancelledCopilot || cancelledClaude || cancelledOpenCode || cancelledCodex;
            if (!cancelled)
            {
                // Niente in volo per questa connessione. Dirlo al client conta: prima si
                // restituiva sempre "fatto" e la UI spegneva l'indicatore, dando l'impressione
                // di aver fermato qualcosa che invece continuava.
                _logger.LogInformation("[AiChatHub] CancelPrompt: nessun turno in volo per {ConnectionId}", ConnectionId);
            }
            return Task.FromResult(cancelled);
        }

        /// <summary>
        /// Provider/model-unavailable warnings must reach the caller on the SAME path it
        /// listens on. The main chat panel shows system messages (ReceiveMessage), but
        /// private-channel consumers (mark-search, promptlab, ai-selection) only listen to
        /// channel events: without a ReceiveError they would wait forever.
        /// </summary>
        private Task NotifyUnavailableAsync(string channelId, string warning)
        {
            if (channelId == "default")
            {
                return Caller.SendAsync("ReceiveMessage", "system", warning);
            }
            return Caller.SendAsync("ReceiveError", warning, channelId);
        }

        // Per-file cap so a huge document can't blow up the model context; the cut is
        // explicit in the injected text, never silent. Mirrors the old client-side limit.
        private const int ContextFileCharLimit = 30000;

        // Central default text allow-list, used to gate non-markdown context files
        // injected into the AI prompt (see BuildContextBlock). Computed once.
        private static readonly System.Collections.Generic.HashSet<string> _defaultTextExtensions =
            MdExplorer.Abstractions.Services.TextFileClassifier.GetEffectiveExtensions(null);

        /// <summary>
        /// Like <see cref="SendMessage"/> but the caller passes the PATHS of project files to
        /// inject as context instead of their content. The hub reads each file fresh from disk
        /// (the server already has them — no client round-trip, no oversized SignalR payload)
        /// and prepends a context block to the prompt. Used by the Mark Search tab's checkbox
        /// feature. Paths are project-root-relative; the same traversal guard as
        /// MarkSearchController applies. A file that cannot be read fails the whole send with an
        /// actionable channel error (no silent partial context).
        /// </summary>
        public async Task SendMessageWithContext(string message, string channelId, string[] contextFiles)
        {
            channelId = string.IsNullOrEmpty(channelId) ? "default" : channelId;
            if (contextFiles == null || contextFiles.Length == 0)
            {
                await SendMessage(message, channelId);
                return;
            }

            string contextBlock;
            try
            {
                contextBlock = BuildContextBlock(contextFiles);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "[SendMessageWithContext] Failed to read context files");
                await Caller.SendAsync("ReceiveError",
                    MdExplorer.Features.Services.UiText.Say("Lettura dei file di contesto fallita: ", "Reading the context files failed: ") + ex.Message, channelId);
                return;
            }

            await SendMessage(contextBlock + "\n\n" + message, channelId);
        }

        /// <summary>
        /// Reads the given project files fresh from disk and formats them as a context block.
        /// Traversal guard identical to MarkSearchController.GetFileContent: must be inside the
        /// current project and a .md file. Throws on any unreadable/invalid path.
        /// </summary>
        private string BuildContextBlock(string[] contextFiles)
        {
            var projectPath = GetProjectPath();
            if (string.IsNullOrWhiteSpace(projectPath))
            {
                throw new InvalidOperationException(MdExplorer.Features.Services.UiText.Say("Nessun progetto aperto per questa connessione.", "No project open for this connection."));
            }
            var normalizedProject = Path.GetFullPath(projectPath).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;

            var parts = new List<string>();
            foreach (var rawPath in contextFiles)
            {
                if (string.IsNullOrWhiteSpace(rawPath))
                {
                    continue;
                }
                var candidate = rawPath.Replace('\\', Path.DirectorySeparatorChar).Replace('/', Path.DirectorySeparatorChar);
                if (!Path.IsPathRooted(candidate))
                {
                    candidate = Path.Combine(projectPath, candidate.TrimStart(Path.DirectorySeparatorChar));
                }
                candidate = Path.GetFullPath(candidate);

                if (!candidate.StartsWith(normalizedProject, StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidOperationException($"path fuori dal progetto: {rawPath}");
                }
                // Allow markdown OR any eligible non-markdown text file (separate text
                // index). Uses the central default allow-list so the hub stays decoupled
                // from the user DB; anything else still fails loud (no silent fallback).
                var isMarkdown = candidate.EndsWith(".md", StringComparison.OrdinalIgnoreCase);
                if (!isMarkdown && !MdExplorer.Abstractions.Services.TextFileClassifier
                        .IsEligibleTextFile(candidate, _defaultTextExtensions))
                {
                    throw new InvalidOperationException(MdExplorer.Features.Services.UiText.Say($"path non è un file markdown né un file di testo indicizzabile: {rawPath}", $"path is neither a markdown file nor an indexable text file: {rawPath}"));
                }
                if (!System.IO.File.Exists(candidate))
                {
                    throw new FileNotFoundException(MdExplorer.Features.Services.UiText.Say($"file non trovato: {rawPath}", $"file not found: {rawPath}"));
                }

                var relative = candidate.Substring(normalizedProject.Length).Replace(Path.DirectorySeparatorChar, '/');
                var content = System.IO.File.ReadAllText(candidate);
                if (content.Length > ContextFileCharLimit)
                {
                    content = content.Substring(0, ContextFileCharLimit)
                        + $"\n[...TRONCATO: il file è di {content.Length} caratteri, sono mostrati i primi {ContextFileCharLimit}]";
                }
                parts.Add($"<<<FILE {relative}>>>\n{content}\n<<<END FILE>>>");
            }

            var header = "Contesto fornito dall'utente: contenuto INTEGRALE dei file selezionati "
                + "(path relativi alla radice del progetto). Usa questi file come fonte primaria per rispondere alla richiesta.";
            return header + "\n\n" + string.Join("\n", parts);
        }

        /// <summary>La cronologia delle chat (sprint 2026-11-24-Chat-Memorizzate): ogni turno vi scrive quello che manda al client.</summary>
        private readonly Services.ChatHistory.ChatHistoryRecorder _chatHistory;
        /// <summary>SDK o ACP: con ACP una conversazione di Copilot non si riprende.</summary>
        private readonly ICopilotChatTransportSource _copilotTransport;

        /// <summary>«Ragguagli» from the diagram sessions, put at the head of the tab's next message (D9).</summary>
        private readonly Services.MarkDiagram.MarkAgentBriefings _briefings;
        private readonly Services.CodeGraph.ICodeRootService _codeRoots;
        private readonly Services.CodeGraph.ICodeGraphTurnRefresher _turnRefresher;

        /// <summary>
        /// Le radici di codice esterne collegate del progetto (sprint 2026-10-12, F3): le cartelle in cui MarkAgent legge e
        /// scrive oltre al progetto. Cambiate → la sessione si riavvia con --resume alla domanda dopo.
        /// </summary>
        // Niente ripiego: un .development.yml illeggibile è un errore che dice cosa correggere, e arriva nella chat.
        private async Task<IReadOnlyList<string>> LinkedCodeRootsAsync(string projectPath)
            => (await _codeRoots.CreateResolverAsync(projectPath)).Linked.Select(r => r.RootPath).ToList();

        /// <summary>Chat turns in flight per connection: a test launch does not start over one (it would cancel it).</summary>
        private static readonly ConcurrentDictionary<string, int> _chatTurnsInFlight = new();

        private readonly Services.AI.PreparedPrompts _preparedPrompts;

        /// <summary>
        /// Un turno con un prompt che il servizio ha preparato e tenuto (<see cref="Services.AI.PreparedPrompts"/>): la
        /// finestra manda solo l'id, il testo non passa dal canale. Poi è un <see cref="SendMessage"/> come gli altri.
        /// </summary>
        public async Task SendPreparedMessage(string promptId, string channelId = "default")
        {
            string prompt;
            try
            {
                if (_preparedPrompts == null) throw new InvalidOperationException("PreparedPrompts non registrato nei servizi: SendPreparedMessage non può leggere il prompt.");
                prompt = _preparedPrompts.Take(promptId);
            }
            catch (InvalidOperationException ex)
            {
                var channel = string.IsNullOrEmpty(channelId) ? "default" : channelId;
                _logger.LogWarning("[SendPreparedMessage] {Id} su {Channel}: {Message}", promptId, channel, ex.Message);
                await Caller.SendAsync("ReceiveError", ex.Message, channel);
                await Caller.SendAsync("StreamComplete", channel);
                return;
            }
            await SendMessage(prompt, channelId);
        }

        public async Task SendMessage(string message, string channelId = "default")
        {
            // A test launch is running on this connection: a chat turn would cancel it (one Stop slot per
            // connection) or restart the tab session under it. Said, not done.
            if (_e2eLaunch != null && _e2eLaunch.IsRunning(ConnectionId))
            {
                await Caller.SendAsync("ReceiveError",
                    MdExplorer.Features.Services.UiText.Say("È in corso un lancio di test e2e: aspetta che finisca o interrompilo dalla finestra dei test.", "An e2e test run is in progress: wait for it to finish or stop it from the tests window."), string.IsNullOrEmpty(channelId) ? "default" : channelId);
                await Caller.SendAsync("StreamComplete", string.IsNullOrEmpty(channelId) ? "default" : channelId);
                return;
            }
            // What was done in parallel (a change confirmed from «spiega il diagramma») reaches the tab's LLM at the
            // head of the user's message, in the tab's own conversation only: no turn of its own (D9).
            if ((string.IsNullOrEmpty(channelId) || channelId == "default") && _briefings != null
                && _connectionProjectConnectionIds.TryGetValue(ConnectionId, out var monitorConnectionId))
            {
                var briefings = _briefings.TakeAll(monitorConnectionId);
                if (briefings.Count > 0)
                {
                    _logger.LogInformation("[SendMessage] {Count} ragguagli in testa al messaggio del tab", briefings.Count);
                    message = Services.MarkDiagram.MarkAgentBriefings.Block(briefings) + message;
                }
            }
            StartTurnInBackground(channelId, "SendMessage", () => SendMessageCore(message, channelId),
                recording => recording.UserPrompt(message));
        }

        /// <summary>
        /// Avvia un turno di chat in background e torna subito, così l'invocazione SignalR si libera
        /// e lo Stop (<see cref="CancelPrompt"/>) arriva mentre il turno è in corso. Cattura ciò che il
        /// turno usa e che sparisce col Dispose dell'hub; i turni della stessa connessione restano in fila.
        /// </summary>
        /// <param name="record">Quello che il turno registra prima di partire (la domanda dell'utente, una modifica…).</param>
        private void StartTurnInBackground(string channelId, string origin, Func<Task> turn,
            Action<Services.ChatHistory.ChatTurnRecording> record = null)
        {
            channelId = string.IsNullOrEmpty(channelId) ? "default" : channelId;
            var connectionId = Context.ConnectionId;
            var aborted = Context.ConnectionAborted;
            var caller = _hubContext.Clients.Client(connectionId);
            var scope = _scopeFactory.CreateScope();
            _turnConnectionId = connectionId;
            _turnAborted = aborted;
            // La chat si registra mentre succede: il client del turno inoltra tutto e intanto lo scrive nella cronologia.
            var recording = BeginChatRecording(connectionId, channelId);
            record?.Invoke(recording);
            _turnRecording = recording;
            IClientProxy recordingCaller = new Services.ChatHistory.RecordingClientProxy(caller, recording, channelId);
            _turnCaller = recordingCaller;
            _turnToolExecutor = scope.ServiceProvider.GetRequiredService<ToolExecutor>();
            _turnUserSettingsDB = scope.ServiceProvider.GetRequiredService<Abstractions.DB.IUserSettingsDB>();

            var gate = _turnGates.GetOrAdd(connectionId, _ => new SemaphoreSlim(1, 1));
            var logger = _logger;
            // Contato da subito, non quando il turno parte: un lancio e2e non deve infilarsi
            // tra un turno accodato e il suo avvio.
            _chatTurnsInFlight.AddOrUpdate(connectionId, 1, (_, n) => n + 1);

            var announce = recording.TakeThreadToAnnounce();
            _ = Task.Run(async () =>
            {
                try
                {
                    // L'id della chat appena aperta: il client lo tiene per riprenderla dopo una riconnessione. Va al client
                    // così com'è, non nella cronologia (è il nome della chat, non un suo evento).
                    if (announce != null)
                    {
                        try { await caller.SendAsync("ReceiveChatThread", announce.Value.ToString("D")); }
                        catch (Exception ex) { logger.LogWarning(ex, "[{Origin}] id della chat non consegnato al client", origin); }
                    }
                    await gate.WaitAsync(aborted);
                    try { await turn(); }
                    finally { gate.Release(); }
                }
                catch (OperationCanceledException) when (aborted.IsCancellationRequested)
                {
                    // Connessione chiusa mentre il turno era in coda: nessuno a cui rispondere.
                }
                catch (Exception ex)
                {
                    // Il turno gestisce i suoi errori; qui arriva solo ciò che gli è sfuggito. Va detto al
                    // client, altrimenti l'indicatore di streaming resterebbe acceso per sempre.
                    logger.LogError(ex, "[{Origin}] turno in background fallito", origin);
                    try
                    {
                        await recordingCaller.SendAsync("ReceiveError", ex.Message, channelId);
                        await recordingCaller.SendAsync("StreamComplete", channelId);
                    }
                    catch { /* connessione chiusa */ }
                }
                finally
                {
                    recording.Complete();
                    var unsaved = recording.TakeFailureToTell();
                    if (unsaved != null)
                    {
                        try { await caller.SendAsync("ReceiveError", unsaved, channelId); }
                        catch { /* connessione chiusa */ }
                    }
                    _chatTurnsInFlight.AddOrUpdate(connectionId, 0, (_, n) => Math.Max(0, n - 1));
                    scope.Dispose();
                }
            });
        }

        /// <summary>
        /// Apre la registrazione del turno nella cronologia. Non ferma mai il turno: se la chat non si può salvare, la
        /// registrazione lo sa e il motivo arriva al client una volta.
        /// </summary>
        /// <summary>
        /// La domanda per uno dei tre motori agentici, con in fondo le istruzioni del blocco titolo/dettaglio della chat
        /// (sprint 2026-11-24-Chat-Memorizzate, F5): stessa sessione e stesso motore, nessuna chiamata in più. Solo il tab;
        /// i canali laterali (commit, diagrammi…) no. Se il turno non si registra, la domanda resta com'è.
        /// </summary>
        private string WithThreadInstruction(string message, string channelId)
        {
            if (!string.IsNullOrEmpty(channelId) && channelId != "default") return message;
            var instruction = _turnRecording?.ThreadInstruction();
            return instruction == null ? message : message + "\n\n" + instruction;
        }

        private Services.ChatHistory.ChatTurnRecording BeginChatRecording(string connectionId, string channelId)
        {
            var mode = GetChatMode();
            var engine = mode.ProviderType?.ToString().ToLowerInvariant() ?? "local";
            return _chatHistory.BeginTurn(connectionId, GetProjectPath(), engine, mode.ModelId, channelId);
        }

        private async Task SendMessageCore(string message, string channelId)
        {
            // ANNULLAMENTO: un solo punto, fuori dal try così è visibile anche al finally.
            // Prima esisteva solo dentro il ramo Copilot ACP: su OpenAI/Gemini/locale il
            // pulsante Stop non trovava nulla da cancellare e restituiva 'false' a nessuno,
            // mentre il backend continuava a generare.
            using var turnCts = System.Threading.CancellationTokenSource.CreateLinkedTokenSource(ConnectionAborted);
            _copilotChatPool?.RegisterActivePrompt(ConnectionId, turnCts);
            _claudeCodePool?.RegisterActivePrompt(ConnectionId, turnCts);

            try
            {
                channelId = string.IsNullOrEmpty(channelId) ? "default" : channelId;
                _logger.LogInformation("Received chat message (channel={ChannelId}): {Length} caratteri", channelId, message?.Length ?? 0); // mai il testo nel log (06/11/2026)

                // Get chat mode for this connection
                var chatMode = GetChatMode();

                
                // Check if using external AI provider (Gemini or OpenAI)
                if (chatMode.ProviderType.HasValue)
                {
                    _logger.LogInformation($"[SendMessage] Using external provider: {chatMode.ProviderType} with model: {chatMode.ModelId}");

                    // Get the provider dynamically
                    var provider = _aiProviders.FirstOrDefault(p => p.GetProviderType() == chatMode.ProviderType.Value);

                    if (provider == null)
                    {
                        _logger.LogWarning($"[SendMessage] Provider {chatMode.ProviderType} not found!");
                        await NotifyUnavailableAsync(channelId, $"⚠️ {chatMode.ProviderType} provider is not available.");
                        return;
                    }

                    if (!provider.IsAvailable())
                    {
                        _logger.LogWarning($"[SendMessage] Provider {chatMode.ProviderType} is not configured!");
                        await NotifyUnavailableAsync(channelId, $"⚠️ {chatMode.ProviderType} is not configured. Please configure it in Settings.");
                        return;
                    }

                    _logger.LogInformation($"[SendMessage] Using {provider.GetName()}");

                    // Get current document context
                    var docContext = GetDocumentContext();
                    var currentDoc = docContext.CurrentDocumentPath;

                    // Get conversation history and add current message
                    var history = GetOrCreateHistory(ConnectionId, channelId);
                    history.Messages.Add(new bll.Models.AI.ConversationMessage
                    {
                        Role = "user",
                        Content = message
                    });

                    _logger.LogInformation($"[SendMessage] Conversation history has {history.Messages.Count} messages");

                    // Log user message to chat logger
                    _chatLogger?.LogUserMessage(ConnectionId, message, currentDoc, history.Messages.Count);

                    // CopilotCli: use streaming for progressive output
                    if (chatMode.ProviderType == Abstractions.Models.AI.ProviderType.CopilotCli)
                    {
                        string response;
                        try
                        {
                            response = await StreamCopilotCliSessionResponseAsync(WithThreadInstruction(message, channelId), chatMode.ModelId, currentDoc, history, channelId);
                        }
                        catch (CopilotMidStreamException midEx)
                        {
                            _logger.LogError(midEx, "[SendMessage] Copilot interrotto a metà stream");
                            await Caller.SendAsync("ReceiveError",
                                "Copilot stream interrupted: " + (midEx.InnerException?.Message ?? midEx.Message), channelId);
                            response = string.Empty;
                        }
                        catch (Exception acpEx)
                        {
                            _logger.LogError(acpEx, "[SendMessage] Copilot fallito prima dello streaming");
                            await Caller.SendAsync("ReceiveError",
                                MdExplorer.Features.Services.UiText.Say("Copilot non è partito: ", "Copilot did not start: ") + acpEx.Message, channelId);
                            response = string.Empty;
                        }
                        _logger.LogInformation($"[SendMessage] CopilotCli streaming complete, response length: {response?.Length ?? 0}");
                    }
                    else if (chatMode.ProviderType == Abstractions.Models.AI.ProviderType.ClaudeCode)
                    {
                        // Claude Code: sessione persistente col protocollo nativo stream-json.
                        // Nessun fallback su un percorso legacy — non ne esiste uno: se fallisce,
                        // l'utente deve vedere perché, non una risposta arrivata per altra via.
                        string response;
                        try
                        {
                            response = await StreamClaudeCodeResponseAsync(WithThreadInstruction(message, channelId), chatMode.ModelId, currentDoc, history, channelId);
                        }
                        catch (ClaudeCodeMidStreamException midEx)
                        {
                            _logger.LogError(midEx, "[SendMessage] Claude Code interrotto a metà stream");
                            await Caller.SendAsync("ReceiveError",
                                MdExplorer.Features.Services.UiText.Say("Stream di Claude Code interrotto: ", "Claude Code stream interrupted: ") + (midEx.InnerException?.Message ?? midEx.Message), channelId);
                            response = string.Empty;
                        }
                        catch (Exception ccEx)
                        {
                            _logger.LogError(ccEx, "[SendMessage] Claude Code fallito prima dello streaming");
                            await Caller.SendAsync("ReceiveError",
                                MdExplorer.Features.Services.UiText.Say("Claude Code non è partito: ", "Claude Code did not start: ") + ccEx.Message, channelId);
                            response = string.Empty;
                        }
                        _logger.LogInformation($"[SendMessage] Claude Code streaming completato, lunghezza risposta: {response?.Length ?? 0}");
                    }
                    else if (chatMode.ProviderType == Abstractions.Models.AI.ProviderType.OpenCode)
                    {
                        // opencode: sessione sul server condiviso, streaming dagli eventi SSE.
                        // Nessun ripiego su un altro motore: se fallisce, l'utente vede perché.
                        string response;
                        try
                        {
                            response = await StreamOpenCodeResponseAsync(WithThreadInstruction(message, channelId), chatMode.ModelId, currentDoc, history, channelId);
                        }
                        catch (OpenCodeMidStreamException midEx)
                        {
                            _logger.LogError(midEx, "[SendMessage] opencode interrotto a metà stream");
                            await Caller.SendAsync("ReceiveError",
                                MdExplorer.Features.Services.UiText.Say("Stream di opencode interrotto: ", "opencode stream interrupted: ") + (midEx.InnerException?.Message ?? midEx.Message), channelId);
                            response = string.Empty;
                        }
                        catch (Exception ocEx)
                        {
                            _logger.LogError(ocEx, "[SendMessage] opencode fallito prima dello streaming");
                            await Caller.SendAsync("ReceiveError",
                                MdExplorer.Features.Services.UiText.Say("opencode non è partito: ", "opencode did not start: ") + ocEx.Message, channelId);
                            response = string.Empty;
                        }
                        _logger.LogInformation($"[SendMessage] opencode streaming completato, lunghezza risposta: {response?.Length ?? 0}");
                    }
                    else if (chatMode.ProviderType == Abstractions.Models.AI.ProviderType.Codex)
                    {
                        // Codex: un `codex app-server` per sessione, thread conservato fra i turni. Nessun ripiego.
                        string response;
                        try
                        {
                            response = await StreamCodexResponseAsync(WithThreadInstruction(message, channelId), chatMode.ModelId, currentDoc, history, channelId);
                        }
                        catch (CodexMidStreamException midEx)
                        {
                            _logger.LogError(midEx, "[SendMessage] Codex interrotto a metà stream");
                            await Caller.SendAsync("ReceiveError",
                                MdExplorer.Features.Services.UiText.Say("Stream di Codex interrotto: ", "Codex stream interrupted: ") + (midEx.InnerException?.Message ?? midEx.Message), channelId);
                            response = string.Empty;
                        }
                        catch (Exception cxEx)
                        {
                            _logger.LogError(cxEx, "[SendMessage] Codex fallito prima dello streaming");
                            await Caller.SendAsync("ReceiveError",
                                MdExplorer.Features.Services.UiText.Say("Codex non è partito: ", "Codex did not start: ") + cxEx.Message, channelId);
                            response = string.Empty;
                        }
                        _logger.LogInformation($"[SendMessage] Codex streaming completato, lunghezza risposta: {response?.Length ?? 0}");
                    }
                    else
                    {
                        // Other providers: use ChatWithToolsAsync (with tool calling)
                        var tools = FileOperationTools.GetToolDefinitions();
                        var connectionId = ConnectionId;
                        var workspaceRoot = GetProjectPath();

                        _logger.LogInformation($"[SendMessage] Using workspace root: {workspaceRoot}");

                        Func<string, dynamic, Task<object>> toolExecutorFunc =
                            async (toolName, arguments) => await Tools.ExecuteToolAsync(toolName, arguments, workspaceRoot, connectionId, currentDoc);

                        var conversationHistory = history.Messages.Cast<object>().ToList();

                        var response = await provider.ChatWithToolsAsync(
                            message,
                            tools.Cast<object>().ToList(),
                            toolExecutorFunc,
                            chatMode.ModelId,
                            currentDoc,
                            conversationHistory,
                            turnCts.Token);

                        _logger.LogInformation($"[SendMessage] Received response from {provider.GetName()}: {response?.Substring(0, Math.Min(response?.Length ?? 0, 100))}...");

                        history.Messages.Add(new bll.Models.AI.ConversationMessage
                        {
                            Role = "model",
                            Content = response
                        });

                        await Caller.SendAsync("ReceiveStreamChunk", response, channelId);
                    }
                }
                else
                {
                    // Use local model
                    if (!_aiChatService.IsModelLoaded())
                    {
                        await NotifyUnavailableAsync(channelId, "⚠️ No AI model loaded. Please download and select a model from Settings.");
                        return;
                    }

                    // Use LocalLlamaProvider with tool calling support
                    var docContext = GetDocumentContext();
                    var currentDoc = docContext.CurrentDocumentPath;
                    var history = GetOrCreateHistory(ConnectionId, channelId);
                    history.Messages.Add(new bll.Models.AI.ConversationMessage
                    {
                        Role = "user",
                        Content = message
                    });

                    var tools = FileOperationTools.GetToolDefinitions();
                    var connectionId = ConnectionId;
                    var workspaceRoot = GetProjectPath();

                    Func<string, dynamic, Task<object>> toolExecutorFunc =
                        async (toolName, arguments) => await Tools.ExecuteToolAsync(toolName, arguments, workspaceRoot, connectionId, currentDoc);

                    var conversationHistory = history.Messages.Cast<object>().ToList();

                    var response = await _localProvider.ChatWithToolsAsync(
                        message,
                        tools.Cast<object>().ToList(),
                        toolExecutorFunc,
                        null,
                        currentDoc,
                        conversationHistory);

                    // Send thinking content if available
                    if (!string.IsNullOrEmpty(_localProvider.LastThinkingContent))
                    {
                        await Caller.SendAsync("ReceiveThinking", _localProvider.LastThinkingContent, channelId);
                    }

                    history.Messages.Add(new bll.Models.AI.ConversationMessage
                    {
                        Role = "model",
                        Content = response
                    });

                    await Caller.SendAsync("ReceiveStreamChunk", response, channelId);
                }

                await Caller.SendAsync("StreamComplete", channelId);
            }
            catch (OperationCanceledException)
            {
                // Stop premuto dall'utente: il turno finisce PULITO. Mostrarlo come errore
                // rosso in chat sarebbe sbagliato — l'utente ha ottenuto ciò che ha chiesto.
                // Ciò che era già arrivato resta visibile.
                _logger.LogInformation("[AiChatHub] turno annullato dall'utente (channel={Channel})", channelId);
                await Caller.SendAsync("StreamComplete", channelId);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error processing chat message");
                await Caller.SendAsync("ReceiveError", ex.Message, channelId);
            }
            finally
            {
                // Il turno non è più in volo: toglilo dal registro, altrimenti uno Stop
                // successivo cancellerebbe un token morto e riferirebbe "fatto" a vuoto.
                _copilotChatPool?.UnregisterActivePrompt(ConnectionId, turnCts);
                _claudeCodePool?.UnregisterActivePrompt(ConnectionId, turnCts);
            }
        }

        public async Task<object> GetModelStatus()
        {
            var chatMode = GetChatMode();

            // If using external AI provider (Gemini or OpenAI), report it as loaded
            if (chatMode.ProviderType.HasValue)
            {
                var availableModels = await _downloadService.GetAvailableModelsAsync();
                return new
                {
                    isModelLoaded = true,
                    // Copilot without a model = the CLI chooses; say so rather than print nothing.
                    currentModel = chatMode.ProviderType == Abstractions.Models.AI.ProviderType.CopilotCli && string.IsNullOrWhiteSpace(chatMode.ModelId)
                        ? $"{chatMode.ProviderType}: auto"
                        : $"{chatMode.ProviderType}: {chatMode.ModelId}",
                    availableModels = availableModels
                };
            }

            // Otherwise check local model status
            var isLoaded = _aiChatService.IsModelLoaded();
            var modelName = _aiChatService.GetCurrentModelName();
            var availableModels2 = await _downloadService.GetAvailableModelsAsync();

            return new
            {
                isModelLoaded = isLoaded,
                currentModel = modelName,
                availableModels = availableModels2
            };
        }

        public async Task LoadModel(string modelId)
        {
            _logger.LogInformation($"[AiChatHub] LoadModel called with modelId: {modelId}");
            try
            {
                var models = await _downloadService.GetAvailableModelsAsync();
                _logger.LogInformation($"[AiChatHub] Found {models.Length} available models");
                
                var model = Array.Find(models, m => m.Id == modelId);
                
                if (model == null)
                {
                    _logger.LogWarning($"[AiChatHub] Model {modelId} not found in available models");
                    await Caller.SendAsync("ModelLoadError", $"Model {modelId} not found");
                    return;
                }

                _logger.LogInformation($"[AiChatHub] Model found: {model.Name}, IsInstalled: {model.IsInstalled}, LocalPath: {model.LocalPath}");
                
                if (!model.IsInstalled)
                {
                    _logger.LogWarning($"[AiChatHub] Model {model.Name} is not installed");
                    await Caller.SendAsync("ModelLoadError", $"Model {model.Name} is not installed");
                    return;
                }

                await Caller.SendAsync("ModelLoading", model.Name);
                
                _logger.LogInformation($"[AiChatHub] Calling _aiChatService.LoadModelAsync with path: {model.LocalPath} and id: {modelId}");
                var success = await _aiChatService.LoadModelAsync(model.LocalPath, modelId);
                
                _logger.LogInformation($"[AiChatHub] LoadModelAsync returned: {success}");
                
                if (success)
                {
                    var systemPrompt = _aiChatService.GetSystemPrompt();
                    await Caller.SendAsync("ModelLoaded", model.Name, systemPrompt);
                    _logger.LogInformation($"[AiChatHub] Model {model.Name} loaded successfully with system prompt");
                }
                else
                {
                    await Caller.SendAsync("ModelLoadError", $"Failed to load {model.Name}");
                    _logger.LogWarning($"[AiChatHub] Failed to load model {model.Name}");
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"[AiChatHub] Error loading model {modelId}");
                await Caller.SendAsync("ModelLoadError", ex.Message);
            }
        }

        public override async Task OnConnectedAsync()
        {
            _logger.LogInformation($"Client connected: {ConnectionId}");
            await base.OnConnectedAsync();
        }

        public override async Task OnDisconnectedAsync(Exception? exception)
        {
            _logger.LogInformation($"Client disconnected: {ConnectionId}");
            // Clean up connection state
            _connectionChatModes.TryRemove(ConnectionId, out _);
            _connectionDocumentContexts.TryRemove(ConnectionId, out _);
            _connectionHistories.TryRemove(ConnectionId, out _);
            _connectionProjectConnectionIds.TryRemove(ConnectionId, out _);
            _chatHistory.Forget(ConnectionId);
            _toldNoClaudeThinking.TryRemove(ConnectionId, out _);
            _toldNoCodexThinking.TryRemove(ConnectionId, out _);
            // La fila dei turni: chi la sta usando ne tiene il riferimento e la rilascia lo stesso.
            _turnGates.TryRemove(ConnectionId, out _);
            // Kill any persistent Copilot session (SDK or ACP) attached to this connection.
            if (_copilotChatPool != null)
            {
                try { await _copilotChatPool.ReleaseAsync(ConnectionId); }
                catch (Exception ex) { _logger.LogWarning(ex, "Copilot pool release failed for {ConnectionId}", ConnectionId); }
            }
            // Idem per il processo Claude Code: se resta vivo dopo la disconnessione diventa
            // un orfano che nessuno raccoglie più.
            if (_claudeCodePool != null)
            {
                try { await _claudeCodePool.ReleaseAsync(ConnectionId); }
                catch (Exception ex) { _logger.LogWarning(ex, "Rilascio del pool Claude Code fallito per {ConnectionId}", ConnectionId); }
            }
            // Idem per Codex: un `codex app-server` per sessione, che senza rilascio resterebbe orfano.
            if (_codexPool != null)
            {
                try { await _codexPool.ReleaseAsync(ConnectionId); }
                catch (Exception ex) { _logger.LogWarning(ex, "Rilascio del pool Codex fallito per {ConnectionId}", ConnectionId); }
            }
            await base.OnDisconnectedAsync(exception);
        }
        
        /// <summary>
        /// Dopo una riconnessione (connectionId nuovo) il client riaggancia la chat che stava mostrando: i turni dopo
        /// proseguono nella stessa cronologia. Va chiamata dopo <c>SetProjectConnectionId</c>: il progetto serve a
        /// controllare che la chat sia sua. La sessione del motore NON riparte da qui (sprint, F6).
        /// </summary>
        public Task<object> ResumeChatThread(string threadId)
        {
            if (!Guid.TryParse(threadId, out var id))
                return Task.FromResult<object>(new { resumed = false, reason = MdExplorer.Features.Services.UiText.Say(
                    $"«{threadId}» non è l'id di una chat.", $"«{threadId}» is not a chat id.") });
            var outcome = _chatHistory.Resume(ConnectionId, id, GetProjectPath());
            if (!outcome.Resumed)
            {
                _logger.LogWarning("[ResumeChatThread] chat {ThreadId} non ripresa: {Reason}", id, outcome.Reason);
                return Task.FromResult<object>(new { resumed = false, reason = outcome.Reason, problems = outcome.Problems });
            }
            var (engineResumed, notice) = ResumeEngine(outcome);
            return Task.FromResult<object>(new { resumed = true, engineResumed, notice, problems = outcome.Problems });
        }

        /// <summary>
        /// Fa ripartire il motore del tab dalla sessione della chat ripresa (F6): la sessione viva della connessione si
        /// chiude, e la prossima nasce riprendendo quella salvata. Restituisce l'avviso per l'utente quando il motore non
        /// può riprendere (motore diverso, nessuna sessione salvata, Copilot ACP): la cronologia continua lo stesso.
        /// </summary>
        private (bool resumed, string notice) ResumeEngine(Services.ChatHistory.ChatHistoryRecorder.ResumeOutcome outcome)
        {
            var current = GetChatMode().ProviderType?.ToString().ToLowerInvariant();
            if (string.IsNullOrEmpty(outcome.EngineSessionId))
                return (false, MdExplorer.Features.Services.UiText.Say(
                    "Questa chat non ha una sessione del motore salvata: il motore riparte da capo, la cronologia continua.",
                    "This chat has no saved engine session: the engine starts over, the history goes on."));
            if (!string.Equals(current, outcome.Engine, StringComparison.Ordinal))
                return (false, MdExplorer.Features.Services.UiText.Say(
                    $"La chat era con {outcome.Engine}, ora il tab usa {current ?? "il modello locale"}: il motore riparte da capo, la cronologia continua.",
                    $"The chat was with {outcome.Engine}, the tab now uses {current ?? "the local model"}: the engine starts over, the history goes on."));
            if (current == "copilotcli" && _copilotTransport?.Current() == CopilotChatTransport.Acp)
                return (false, MdExplorer.Features.Services.UiText.Say(
                    "Copilot è sul trasporto ACP, che non sa riprendere una conversazione: il motore riparte da capo, la cronologia continua.",
                    "Copilot is on the ACP transport, which cannot resume a conversation: the engine starts over, the history goes on."));

            // Si chiudono le sessioni vive della connessione quando il turno in corso ha lasciato il posto (la stessa fila
            // dei turni di ClearHistory, in sfondo: aspettare qui fermerebbe le altre invocazioni, Stop compreso), poi il
            // pool giusto sa che cosa riprendere alla prossima domanda. Chi riprende una chat non vuole più la risposta in corso.
            var connectionId = ConnectionId;
            var sessionId = outcome.EngineSessionId;
            var gate = _turnGates.GetOrAdd(connectionId, _ => new SemaphoreSlim(1, 1));
            var logger = _logger;
            var client = _hubContext.Clients.Client(connectionId);
            var (copilot, claude, opencode, codex) = (_copilotChatPool, _claudeCodePool, _openCodePool, _codexPool);
            _connectionHistories.TryRemove(connectionId, out _);
            copilot?.CancelActivePrompt(connectionId);
            claude?.CancelActivePrompt(connectionId);
            opencode?.CancelActivePrompt(connectionId);
            codex?.CancelActivePrompt(connectionId);
            _ = Task.Run(async () =>
            {
                await gate.WaitAsync();
                try
                {
                    await Task.WhenAll(
                        copilot?.ReleaseAsync(connectionId) ?? Task.CompletedTask,
                        claude?.ReleaseAsync(connectionId) ?? Task.CompletedTask,
                        opencode?.ReleaseAsync(connectionId) ?? Task.CompletedTask,
                        codex?.ReleaseAsync(connectionId) ?? Task.CompletedTask);
                    switch (current)
                    {
                        case "claudecode": claude?.ResumeNextSession(connectionId, sessionId); break;
                        case "opencode": opencode?.ResumeNextSession(connectionId, sessionId); break;
                        case "codex": codex?.ResumeNextSession(connectionId, sessionId); break;
                        case "copilotcli": copilot?.ResumeNextSession(connectionId, sessionId); break;
                    }
                    logger.LogInformation("[ResumeChatThread] {ConnectionId}: la prossima domanda riprende la sessione {SessionId} di {Engine}", connectionId, sessionId, current);
                }
                catch (Exception ex)
                {
                    logger.LogWarning(ex, "[ResumeChatThread] sessioni del motore non chiuse per {ConnectionId}", connectionId);
                    try
                    {
                        await client.SendAsync("ReceiveMessage", "system", MdExplorer.Features.Services.UiText.Say(
                            "La sessione del motore aperta non si è chiusa: il motore non riparte dalla chat ripresa. ",
                            "The open engine session did not close: the engine does not resume the chat. ") + ex.Message);
                    }
                    catch { /* connessione chiusa */ }
                }
                finally { gate.Release(); }
            });
            return (true, null);
        }

        public Task ClearHistory(string channelId = null)
        {
            if (string.IsNullOrEmpty(channelId))
            {
                // Clear all channels for this connection (backwards compat)
                _logger.LogInformation($"[ClearHistory] Clearing ALL conversation history for connection {ConnectionId}");
                _connectionHistories.TryRemove(ConnectionId, out _);
                // Nuova chat: il turno dopo apre una chat nuova nella cronologia; quella di prima resta.
                _chatHistory.Forget(ConnectionId);

                // Recycle the persistent Copilot session too (SDK or ACP). Its process keeps
                // server-side conversation memory across turns; a "new chat" must start
                // from zero, otherwise a fresh (possibly heavy) task inherits the full
                // history of prior interactions and can saturate the model context window.
                // The next prompt lazily spawns a clean Copilot process. Idem Claude Code e
                // opencode: anche loro tengono la memoria della conversazione.
                //
                // Il turno ora gira in background (StartTurnInBackground), quindi ClearHistory non
                // aspetta più in coda la sua fine: chiudere le sessioni sotto un turno vivo lo
                // romperebbe a metà. Chi pulisce la chat non vuole più quella risposta: la si ferma,
                // e le sessioni si chiudono quando il turno ha lasciato il posto (stessa fila dei turni).
                var connectionId = ConnectionId;
                _copilotChatPool?.CancelActivePrompt(connectionId);
                _claudeCodePool?.CancelActivePrompt(connectionId);
                _openCodePool?.CancelActivePrompt(connectionId);
                _codexPool?.CancelActivePrompt(connectionId);
                var gate = _turnGates.GetOrAdd(connectionId, _ => new SemaphoreSlim(1, 1));
                var logger = _logger;
                var (copilot, claude, opencode, codex) = (_copilotChatPool, _claudeCodePool, _openCodePool, _codexPool);
                _ = Task.Run(async () =>
                {
                    await gate.WaitAsync();
                    try
                    {
                        if (copilot != null)
                        {
                            try { await copilot.ReleaseAsync(connectionId); }
                            catch (Exception ex) { logger.LogWarning(ex, "[ClearHistory] Copilot pool release failed for {ConnectionId}", connectionId); }
                        }
                        if (claude != null)
                        {
                            try { await claude.ReleaseAsync(connectionId); }
                            catch (Exception ex) { logger.LogWarning(ex, "[ClearHistory] rilascio del pool Claude Code fallito per {ConnectionId}", connectionId); }
                        }
                        if (opencode != null)
                        {
                            try { await opencode.ReleaseAsync(connectionId); }
                            catch (Exception ex) { logger.LogWarning(ex, "[ClearHistory] rilascio del pool opencode fallito per {ConnectionId}", connectionId); }
                        }
                        if (codex != null)
                        {
                            try { await codex.ReleaseAsync(connectionId); }
                            catch (Exception ex) { logger.LogWarning(ex, "[ClearHistory] rilascio del pool Codex fallito per {ConnectionId}", connectionId); }
                        }
                    }
                    finally { gate.Release(); }
                });
            }
            else
            {
                // Clear only the specified channel. The Copilot session is per-connection
                // (shared across channels), so it is NOT recycled here — other channels
                // on the same connection may be mid-conversation.
                _logger.LogInformation($"[ClearHistory] Clearing conversation history for connection {ConnectionId}, channel {channelId}");
                if (_connectionHistories.TryGetValue(ConnectionId, out var channels))
                {
                    channels.TryRemove(channelId, out _);
                }
            }
            return Task.CompletedTask;
        }

        public Task SetChatMode(string mode, string modelId)
        {
            _logger.LogInformation($"[SetChatMode] Called with mode: {mode}, modelId: {modelId}, ConnectionId: {ConnectionId}");

            var chatMode = GetChatMode();

            switch (mode?.ToLower())
            {
                case "gemini":
                    chatMode.ProviderType = Abstractions.Models.AI.ProviderType.Gemini;
                    chatMode.ModelId = modelId ?? "gemini-1.5-flash";
                    break;
                case "openai":
                    chatMode.ProviderType = Abstractions.Models.AI.ProviderType.OpenAI;
                    chatMode.ModelId = modelId ?? "gpt-4o";
                    break;
                case "copilotcli":
                    chatMode.ProviderType = Abstractions.Models.AI.ProviderType.CopilotCli;
                    // Null stays null: the CLI chooses (see StreamCopilotCliSessionResponseAsync).
                    chatMode.ModelId = string.IsNullOrWhiteSpace(modelId) ? null : modelId;
                    break;
                case "claudecode":
                    chatMode.ProviderType = Abstractions.Models.AI.ProviderType.ClaudeCode;
                    chatMode.ModelId = modelId ?? MdExplorer.Utilities.MarkAgentEngines.ClaudeDefaultModel;
                    break;
                case "opencode":
                    chatMode.ProviderType = Abstractions.Models.AI.ProviderType.OpenCode;
                    // Null resta null: lo sceglie il server (il suo default e' dichiarato in
                    // /config/providers). Un nome inventato qui sarebbe sbagliato su meta' delle
                    // installazioni, perche' i modelli dipendono dai provider collegati.
                    chatMode.ModelId = string.IsNullOrWhiteSpace(modelId) ? null : modelId;
                    break;
                case "codex":
                    chatMode.ProviderType = Abstractions.Models.AI.ProviderType.Codex;
                    // Null resta null: vale il predefinito che Codex dichiara per l'account (D8).
                    chatMode.ModelId = string.IsNullOrWhiteSpace(modelId) ? null : modelId;
                    break;
                default:
                    chatMode.ProviderType = null; // Local model
                    chatMode.ModelId = null;
                    break;
            }

            _logger.LogInformation($"[SetChatMode] Connection {ConnectionId} - ProviderType: {chatMode.ProviderType}, ModelId: {chatMode.ModelId}");

            // Update the stored mode
            _connectionChatModes[ConnectionId] = chatMode;

            _logger.LogInformation($"[SetChatMode] Total connections tracked: {_connectionChatModes.Count}");

            return Task.CompletedTask;
        }
        
        /// <summary>
        /// Runs the e2e tests of a <c>.e2e.md</c> or of a folder, each in a session of its own with its engine — the
        /// test's <c>e2e.run.engine</c>, otherwise the project's — never the MarkAgent tab's (D10 of sprint
        /// 2026-09-29-Motore-LLM-Unico; first built in 2026-09-26-Test-E2E-Da-Markdown, F4). Everything is sent on
        /// <paramref name="channelId"/>: <c>ReceiveE2eEvent</c> for the structured steps, the usual
        /// <c>ReceiveStreamChunk</c> and <c>ReceiveToolActivity</c> for the agent, <c>StreamComplete</c> at the end.
        /// </summary>
        public async Task RunE2eTests(string targetPath, string channelId)
        {
            channelId = string.IsNullOrEmpty(channelId) ? "e2e" : channelId;
            var connectionId = ConnectionId;
            var client = _hubContext.Clients.Client(connectionId);

            var projectPath = GetProjectPath(out var whyNoProject);
            if (string.IsNullOrEmpty(projectPath))
            {
                await client.SendAsync("ReceiveE2eEvent", new { type = "refused", errors = new[] { MdExplorer.Features.Services.UiText.Say($"Non so in quale progetto lavorare: {whyNoProject}. Riapri il progetto.", $"I do not know which project to work in: {whyNoProject}. Reopen the project.") } }, channelId);
                await client.SendAsync("StreamComplete", channelId);
                return;
            }
            if (_chatTurnsInFlight.TryGetValue(connectionId, out var turns) && turns > 0)
            {
                await client.SendAsync("ReceiveE2eEvent", new { type = "refused", errors = new[] { MdExplorer.Features.Services.UiText.Say("MarkAgent sta rispondendo in chat: aspetta la fine della risposta, poi lancia i test.", "MarkAgent is answering in the chat: wait for the answer to finish, then launch the tests.") } }, channelId);
                await client.SendAsync("StreamComplete", channelId);
                return;
            }
            var (projectEngine, projectModel) = MdExplorer.Service.ProjectsManager.ProjectEngine(UserSettings, projectPath);

            var request = new Services.E2e.E2eLaunchRequest
            {
                ConnectionId = connectionId,
                ProjectPath = projectPath,
                Target = targetPath,
                ProjectEngine = projectEngine,
                ProjectModel = projectModel,
                McpGroupsArgument = MdExplorer.Service.ProjectsManager.McpGroupsArgument(UserSettings, projectPath),
                ConnectionAborted = ConnectionAborted,
            };

            // The launch runs in the background and this call returns at once: SignalR runs one invocation per
            // connection at a time, so a launch held here kept Stop (CancelPrompt) and the chat waiting until it
            // ended — measured on 27/09/2026: Stop sent after 15 s, answered only when the launch finished at 53 s.
            var cts = System.Threading.CancellationTokenSource.CreateLinkedTokenSource(ConnectionAborted);
            _claudeCodePool?.RegisterActivePrompt(connectionId, cts);
            _copilotChatPool?.RegisterActivePrompt(connectionId, cts);
            _openCodePool?.RegisterActivePrompt(connectionId, cts);
            _codexPool?.RegisterActivePrompt(connectionId, cts);
            var logger = _logger;
            var launch = _e2eLaunch;
            var (claude, copilot, opencode, codex) = (_claudeCodePool, _copilotChatPool, _openCodePool, _codexPool);

            _ = Task.Run(async () =>
            {
                try
                {
                    await launch.RunAsync(request, new Services.E2e.E2eLaunchSink
                    {
                        Event = e => client.SendAsync("ReceiveE2eEvent", e, channelId),
                        Chunk = t => client.SendAsync("ReceiveStreamChunk", t, channelId),
                        Tool = t => client.SendAsync("ReceiveToolActivity", t, channelId),
                    }, cts.Token);
                }
                catch (OperationCanceledException) when (cts.IsCancellationRequested)
                {
                    await client.SendAsync("ReceiveE2eEvent", new { type = "cancelled" }, channelId);
                }
                catch (Exception ex)
                {
                    logger.LogError(ex, "[RunE2eTests] {Target}", targetPath);
                    await client.SendAsync("ReceiveError", ex.Message, channelId);
                }
                finally
                {
                    claude?.UnregisterActivePrompt(connectionId, cts);
                    copilot?.UnregisterActivePrompt(connectionId, cts);
                    opencode?.UnregisterActivePrompt(connectionId, cts);
                    codex?.UnregisterActivePrompt(connectionId, cts);
                    cts.Dispose();
                    try { await client.SendAsync("StreamComplete", channelId); } catch { /* connection gone */ }
                }
            });
        }

        private ChatModeInfo GetChatMode()
        {
            return _connectionChatModes.GetOrAdd(ConnectionId, _ => new ChatModeInfo());
        }

        /// <summary>
        /// Sets the MonitorMDHub connectionId so that AiChatHub
        /// can resolve the project path via WatcherManager.
        /// Called by frontend after both hubs are connected.
        /// </summary>
        public Task SetProjectConnectionId(string projectConnectionId)
        {
            _logger.LogInformation("[SetProjectConnectionId] AiChat={AiChatConn} → Project={ProjectConn}",
                ConnectionId, projectConnectionId);
            _connectionProjectConnectionIds[ConnectionId] = projectConnectionId;
            return Task.CompletedTask;
        }

        public Task SetCurrentDocument(string filePath)
        {
            _logger.LogInformation($"[SetCurrentDocument] Called with filePath: {filePath}, ConnectionId: {ConnectionId}");

            var docContext = GetDocumentContext();
            docContext.CurrentDocumentPath = filePath;

            _connectionDocumentContexts[ConnectionId] = docContext;

            _logger.LogInformation($"[SetCurrentDocument] Connection {ConnectionId} - CurrentDocument: {docContext.CurrentDocumentPath}");

            return Task.CompletedTask;
        }

        private DocumentContext GetDocumentContext()
        {
            return _connectionDocumentContexts.GetOrAdd(ConnectionId, _ => new DocumentContext());
        }

        private ConversationHistory GetConversationHistory()
        {
            return GetOrCreateHistory(ConnectionId, "default");
        }

        private ConversationHistory GetOrCreateHistory(string connectionId, string channelId)
        {
            var channels = _connectionHistories.GetOrAdd(connectionId, _ => new ConcurrentDictionary<string, ConversationHistory>());
            return channels.GetOrAdd(channelId, _ => new ConversationHistory());
        }

        /// <summary>
        /// Streams a CopilotCli response progressively to the client.
        /// Builds a composite prompt with system prompt + document context + conversation history,
        /// then streams the output chunk by chunk via SignalR.
        /// Parses the CLI output to separate thinking from response content.
        /// </summary>
        /// <summary>
        /// Streams a Copilot CLI response through the persistent session for this connection —
        /// SDK or ACP, whichever <c>CopilotChatTransport</c> says. The session retains
        /// conversation memory server-side, so we pass only the user message (plus a
        /// once-per-prompt current-document hint).
        /// </summary>
        /// <summary>
        /// Thrown by the Copilot streamer when at least one chunk has been sent to the
        /// client. The caller MUST NOT fall back to the legacy path in this case,
        /// otherwise the client receives duplicated/corrupted output.
        /// </summary>
        private sealed class CopilotMidStreamException : Exception
        {
            public CopilotMidStreamException(Exception inner) : base("Copilot stream failed after first chunk", inner) { }
        }

        /// <summary>
        /// Sollevata dallo streamer di Claude Code quando almeno un frammento è già arrivato al
        /// client. Il chiamante NON deve ritentare per altra strada: il client vedrebbe una
        /// risposta doppia.
        /// </summary>
        private sealed class ClaudeCodeMidStreamException : Exception
        {
            public ClaudeCodeMidStreamException(Exception inner)
                : base(MdExplorer.Features.Services.UiText.Say("Lo stream di Claude Code è fallito dopo il primo frammento", "The Claude Code stream failed after the first chunk"), inner) { }
        }

        private sealed class OpenCodeMidStreamException : Exception
        {
            public OpenCodeMidStreamException(Exception inner)
                : base(MdExplorer.Features.Services.UiText.Say("Lo stream di opencode è fallito dopo il primo frammento", "The opencode stream failed after the first chunk"), inner) { }
        }

        private sealed class CodexMidStreamException : Exception
        {
            public CodexMidStreamException(Exception inner)
                : base(MdExplorer.Features.Services.UiText.Say("Lo stream di Codex è fallito dopo il primo frammento", "The Codex stream failed after the first chunk"), inner) { }
        }


        /// <summary>
        /// Turno di chat servito da <b>Claude Code CLI</b> col suo protocollo nativo
        /// (NDJSON su stdin/stdout), attraverso la sessione persistente del
        /// <see cref="ClaudeCodeSessionPool"/>.
        ///
        /// <para>Gemello di <see cref="StreamCopilotCliSessionResponseAsync"/> e volutamente
        /// separato: parla gli <b>stessi eventi SignalR</b>, così il frontend non cambia di una
        /// riga, ma non condivide codice col percorso Copilot — che resta intatto.</para>
        ///
        /// <para>In più rispetto a Copilot, e solo perché il protocollo lo espone: al termine
        /// del turno manda al client <c>ReceiveClaudeUsage</c> con costo, token e stato delle
        /// finestre di consumo. È un evento nuovo: il client oggi lo ignora senza danno, ed è
        /// il gancio pronto per l'indicatore consumi (F5 del piano).</para>
        /// </summary>
        /// <summary>Il turno con il grafo del codice aggiornato prima e dopo (radici esterne F4): vedi <see cref="Services.CodeGraph.ICodeGraphTurnRefresher"/>.</summary>
        private async Task<string> StreamClaudeCodeResponseAsync(string userMessage, string modelId, string currentDoc, ConversationHistory history, string channelId = "default")
        {
            var projectPath = GetProjectPath(out _);
            if (projectPath != null) await _turnRefresher.BeforeTurnAsync(projectPath);
            try { return await StreamClaudeCodeResponseCoreAsync(userMessage, modelId, currentDoc, history, channelId); }
            finally { if (projectPath != null) _turnRefresher.AfterTurn(projectPath); }
        }

        private async Task<string> StreamClaudeCodeResponseCoreAsync(
            string userMessage,
            string modelId,
            string currentDoc,
            ConversationHistory history,
            string channelId = "default")
        {
            if (_claudeCodePool == null)
            {
                throw new InvalidOperationException(MdExplorer.Features.Services.UiText.Say("ClaudeCodeSessionPool non registrato", "ClaudeCodeSessionPool not registered"));
            }

            var projectPath = GetProjectPath(out var whyNoProject);
            if (string.IsNullOrEmpty(projectPath))
            {
                throw new InvalidOperationException(
                    MdExplorer.Features.Services.UiText.Say("Non so in quale progetto lavorare, e Claude Code va lanciato dentro il progetto, non altrove: "
                    + $"{whyNoProject}. Riapri il progetto.",
                    "I do not know which project to work in, and Claude Code must run inside the project, nowhere else: "
                    + $"{whyNoProject}. Reopen the project."));
            }

            var effectiveModel = string.IsNullOrEmpty(modelId) ? MdExplorer.Utilities.MarkAgentEngines.ClaudeDefaultModel : modelId;
            // MdExplorer's own MCP server, whatever harness the project declares: before, the Claude
            // Code chat never had MdExplorer's tools (McpConfigPath was never set). Null when the MCP
            // executable cannot be found: the session starts without it, and the log says why.
            // I gruppi di funzionalita' MCP scelti per QUESTO progetto: i tool dei gruppi spenti non
            // entrano nel contesto della sessione. Il file si riscrive a ogni sessione, quindi un cambio
            // nelle impostazioni vale dalla prossima chat.
            var options = MdExplorer.Utilities.ClaudeCodeMcp.ChatOptions(
                MdExplorer.Service.ProjectsManager.McpGroupsArgument(UserSettings, projectPath),
                await LinkedCodeRootsAsync(projectPath),
                MdExplorer.Service.ProjectsManager.ChatWebAccessEnabled(UserSettings, projectPath));
            var session = await _claudeCodePool.GetOrCreateAsync(
                ConnectionId, projectPath, effectiveModel, options);

            await Caller.SendAsync("ReceiveStreamMeta",
                new { providerType = "claudecode", modelId = effectiveModel, transport = "stream-json" }, channelId);

            // Senza --thinking-display il CLI in -p manda il ragionamento VUOTO: lo si dice una volta, non lo si nasconde.
            if (string.IsNullOrEmpty(session.ThinkingDisplay) && _toldNoClaudeThinking.TryAdd(ConnectionId, 0))
            {
                await Caller.SendAsync("ReceiveMessage", "system", MdExplorer.Features.Services.UiText.Say(
                    $"Il Claude Code installato ({session.CliVersion ?? "versione sconosciuta"}) non manda il testo del ragionamento: "
                    + "aggiornalo con `npm i -g @anthropic-ai/claude-code` per vederlo qui e averlo nella cronologia.",
                    $"The installed Claude Code ({session.CliVersion ?? "unknown version"}) does not send the reasoning text: "
                    + "update it with `npm i -g @anthropic-ai/claude-code` to see it here and keep it in the history."));
            }

            var promptText = string.IsNullOrEmpty(currentDoc)
                ? userMessage
                : $"[Documento corrente: {currentDoc}]\n\n{userMessage}";

            var responseText = new StringBuilder();
            int chunksSent = 0;

            var promptCts = System.Threading.CancellationTokenSource.CreateLinkedTokenSource(ConnectionAborted);
            _claudeCodePool.RegisterActivePrompt(ConnectionId, promptCts);
            try
            {
                await foreach (var chunk in session.PromptAsync(promptText, promptCts.Token))
                {
                    if (chunk.Kind == ClaudeCodeChunk.KindMessage)
                    {
                        await Caller.SendAsync("ReceiveStreamChunk", chunk.Text, channelId);
                        responseText.Append(chunk.Text);
                        chunksSent++;
                    }
                    else if (chunk.Kind == ClaudeCodeChunk.KindThinking)
                    {
                        await Caller.SendAsync("ReceiveThinking", chunk.Text, channelId);
                    }
                    else if (chunk.Kind == ClaudeCodeChunk.KindTool)
                    {
                        // Attività sui tool: è una riga di stato, non la risposta, e non entra
                        // nel testo finale. Copilot la manda sullo stesso canale, ma solo col
                        // trasporto SDK: sull'ACP questa informazione non esiste.
                        // La chiamata e il risultato interi vanno nella cronologia; a video resta la riga corta.
                        if (chunk.Record != null) _turnRecording?.Tool(chunk.Record);
                        if (!string.IsNullOrEmpty(chunk.Text))
                            await Caller.SendAsync("ReceiveToolActivity", chunk.Text, channelId);
                    }
                }
            }
            catch (OperationCanceledException) when (promptCts.IsCancellationRequested)
            {
                // Stop premuto dall'utente (o connessione caduta): quello che è già arrivato
                // resta, il turno finisce pulito.
                _logger.LogInformation("[AiChatHub] Turno Claude Code annullato dall'utente (frammenti={ChunksSent})", chunksSent);
            }
            catch (Exception ex) when (chunksSent > 0)
            {
                throw new ClaudeCodeMidStreamException(ex);
            }
            finally
            {
                _claudeCodePool.UnregisterActivePrompt(ConnectionId, promptCts);
                promptCts.Dispose();
            }

            // La sessione del motore va nella riga della cronologia: è da lì che il motore potrà ripartire.
            _turnRecording?.EngineSession(session.SessionId);

            // Consuntivo del turno: il dato che su Copilot ACP non esiste.
            try
            {
                var usage = session.LastTurnUsage;
                var rate = session.LastRateLimit;
                if (usage != null || rate != null)
                {
                    await Caller.SendAsync("ReceiveClaudeUsage", new
                    {
                        // Due numeri diversi, tenuti distinti apposta: `total_cost_usd` del
                        // protocollo è il cumulato della sessione, non il costo del turno.
                        turnCostUsd = usage?.TurnCostUsd,
                        sessionCostUsd = usage?.SessionCostUsd,
                        inputTokens = usage?.InputTokens,
                        outputTokens = usage?.OutputTokens,
                        thinkingTokens = usage?.ThinkingTokens,
                        cacheReadTokens = usage?.CacheReadInputTokens,
                        durationMs = usage?.DurationMs,
                        model = usage?.Model ?? session.EffectiveModel,
                        fiveHourUtilization = rate?.FiveHourUtilization,
                        fiveHourResetsAt = rate?.FiveHourResetsAt,
                        sevenDayUtilization = rate?.SevenDayUtilization,
                        sevenDayResetsAt = rate?.SevenDayResetsAt
                    }, channelId);
                }
            }
            catch (Exception ex)
            {
                // La telemetria non deve mai far fallire un turno andato a buon fine.
                _logger.LogWarning(ex, "[AiChatHub] invio del consuntivo Claude Code fallito");
            }

            var finalResponse = responseText.ToString().TrimEnd();
            history.Messages.Add(new bll.Models.AI.ConversationMessage
            {
                Role = "model",
                Content = finalResponse
            });
            return finalResponse;
        }

        /// <summary>
        /// Turno di chat servito da <b>opencode</b>, attraverso la sessione del
        /// <see cref="OpenCodeSessionPool"/> sul server gestito da MdExplorer.
        ///
        /// <para>Gemello di <see cref="StreamClaudeCodeResponseAsync"/>: parla gli <b>stessi
        /// eventi SignalR</b>, così il frontend non cambia di una riga.</para>
        ///
        /// <para>Una differenza vera, che viene dal protocollo: il testo che finisce in
        /// cronologia è quello <b>dichiarato dal server</b> a fine turno, non la somma dei
        /// frammenti. I frammenti servono a far vedere la risposta mentre nasce; se lo stream
        /// SSE ne perdesse uno, la cronologia resterebbe monca senza che nessuno lo sappia.
        /// Quando le due cose non coincidono, il log lo dice.</para>
        /// </summary>
        /// <summary>Il turno con il grafo del codice aggiornato prima e dopo (radici esterne F4): vedi <see cref="Services.CodeGraph.ICodeGraphTurnRefresher"/>.</summary>
        private async Task<string> StreamOpenCodeResponseAsync(string userMessage, string modelId, string currentDoc, ConversationHistory history, string channelId = "default")
        {
            var projectPath = GetProjectPath(out _);
            if (projectPath != null) await _turnRefresher.BeforeTurnAsync(projectPath);
            try { return await StreamOpenCodeResponseCoreAsync(userMessage, modelId, currentDoc, history, channelId); }
            finally { if (projectPath != null) _turnRefresher.AfterTurn(projectPath); }
        }

        private async Task<string> StreamOpenCodeResponseCoreAsync(
            string userMessage,
            string modelId,
            string currentDoc,
            ConversationHistory history,
            string channelId = "default")
        {
            if (_openCodePool == null)
            {
                throw new InvalidOperationException(MdExplorer.Features.Services.UiText.Say("OpenCodeSessionPool non registrato", "OpenCodeSessionPool not registered"));
            }

            var projectPath = GetProjectPath(out var whyNoProject);
            if (string.IsNullOrEmpty(projectPath))
            {
                throw new InvalidOperationException(
                    MdExplorer.Features.Services.UiText.Say("Non so in quale progetto lavorare, e opencode va eseguito dentro il progetto, non altrove: "
                    + $"{whyNoProject}. Riapri il progetto.",
                    "I do not know which project to work in, and opencode must run inside the project, nowhere else: "
                    + $"{whyNoProject}. Reopen the project."));
            }

            var session = await _openCodePool.GetOrCreateAsync(ConnectionId, projectPath, modelId, await LinkedCodeRootsAsync(projectPath));
            // La rotella di MarkAgent, letta a ogni messaggio: il server opencode è uno per tutti i progetti, quindi
            // webfetch/websearch li chiede e la risposta la dà la sessione, con la scelta di QUESTO progetto.
            session.WebAccess = MdExplorer.Service.ProjectsManager.ChatWebAccessEnabled(UserSettings, projectPath);

            await Caller.SendAsync("ReceiveStreamMeta",
                new { providerType = "opencode", modelId = modelId, transport = "serve-sse" }, channelId);

            var promptText = string.IsNullOrEmpty(currentDoc)
                ? userMessage
                : $"[Documento corrente: {currentDoc}]\n\n{userMessage}";

            var streamed = new StringBuilder();
            int chunksSent = 0;

            var promptCts = System.Threading.CancellationTokenSource.CreateLinkedTokenSource(ConnectionAborted);
            _openCodePool.RegisterActivePrompt(ConnectionId, promptCts);
            try
            {
                await foreach (var chunk in session.PromptAsync(promptText, promptCts.Token))
                {
                    if (chunk.Kind == OpenCodeChunk.KindMessage)
                    {
                        await Caller.SendAsync("ReceiveStreamChunk", chunk.Text, channelId);
                        streamed.Append(chunk.Text);
                        chunksSent++;
                    }
                    else if (chunk.Kind == OpenCodeChunk.KindThinking)
                    {
                        await Caller.SendAsync("ReceiveThinking", chunk.Text, channelId);
                    }
                    else if (chunk.Kind == OpenCodeChunk.KindTool)
                    {
                        // La chiamata e il risultato interi vanno nella cronologia; a video resta la riga corta.
                        if (chunk.Record != null) _turnRecording?.Tool(chunk.Record);
                        if (!string.IsNullOrEmpty(chunk.Text))
                            await Caller.SendAsync("ReceiveToolActivity", chunk.Text, channelId);
                    }
                }
            }
            catch (OperationCanceledException) when (promptCts.IsCancellationRequested)
            {
                // Stop premuto dall'utente (o connessione caduta): quello che è già arrivato
                // resta, il turno finisce pulito.
                _logger.LogInformation("[AiChatHub] Turno opencode annullato dall'utente (frammenti={ChunksSent})", chunksSent);
            }
            catch (Exception ex) when (chunksSent > 0)
            {
                throw new OpenCodeMidStreamException(ex);
            }
            finally
            {
                _openCodePool.UnregisterActivePrompt(ConnectionId, promptCts);
                promptCts.Dispose();
            }

            _turnRecording?.EngineSession(session.SessionId);

            // Consuntivo del turno: token e costo, come per Claude Code. Evento diverso perché
            // i campi sono diversi: qui non esistono le finestre di consumo.
            try
            {
                var usage = session.LastTurnUsage;
                if (usage != null)
                {
                    await Caller.SendAsync("ReceiveOpenCodeUsage", new
                    {
                        providerId = usage.ProviderId,
                        modelId = usage.ModelId,
                        inputTokens = usage.InputTokens,
                        outputTokens = usage.OutputTokens,
                        reasoningTokens = usage.ReasoningTokens,
                        cacheReadTokens = usage.CacheReadTokens,
                        totalTokens = usage.TotalTokens,
                        costUsd = usage.CostUsd,
                        durationMs = usage.DurationMs
                    }, channelId);
                }
            }
            catch (Exception ex)
            {
                // La telemetria non deve mai far fallire un turno andato a buon fine.
                _logger.LogWarning(ex, "[AiChatHub] invio del consuntivo opencode fallito");
            }

            var streamedText = streamed.ToString().TrimEnd();
            var authoritative = (session.LastTurnText ?? string.Empty).TrimEnd();
            var finalResponse = string.IsNullOrEmpty(authoritative) ? streamedText : authoritative;
            if (!string.IsNullOrEmpty(authoritative) && authoritative != streamedText && chunksSent > 0)
            {
                _logger.LogWarning(
                    "[AiChatHub] opencode: i frammenti mostrati ({Streamed} caratteri) non coincidono con la risposta "
                    + "dichiarata dal server ({Authoritative}): in cronologia va quella del server",
                    streamedText.Length, authoritative.Length);
            }

            history.Messages.Add(new bll.Models.AI.ConversationMessage
            {
                Role = "model",
                Content = finalResponse
            });
            return finalResponse;
        }

        /// <summary>
        /// Turno di chat servito da <b>Codex</b> (<c>codex app-server</c> su stdio), con la sessione del
        /// <see cref="CodexSessionPool"/>. Gemello di <see cref="StreamClaudeCodeResponseAsync"/> e
        /// <see cref="StreamOpenCodeResponseAsync"/>: stessi eventi SignalR, più <c>ReceiveCodexUsage</c> per token e quota.
        /// Sprint docs-internal/Sprints/2026-11-28-Motore-Codex.md, F2.
        /// </summary>
        private async Task<string> StreamCodexResponseAsync(string userMessage, string modelId, string currentDoc, ConversationHistory history, string channelId = "default")
        {
            var projectPath = GetProjectPath(out _);
            if (projectPath != null) await _turnRefresher.BeforeTurnAsync(projectPath);
            try { return await StreamCodexResponseCoreAsync(userMessage, modelId, currentDoc, history, channelId); }
            finally { if (projectPath != null) _turnRefresher.AfterTurn(projectPath); }
        }

        private async Task<string> StreamCodexResponseCoreAsync(
            string userMessage,
            string modelId,
            string currentDoc,
            ConversationHistory history,
            string channelId = "default")
        {
            if (_codexPool == null)
            {
                throw new InvalidOperationException(MdExplorer.Features.Services.UiText.Say("CodexSessionPool non registrato", "CodexSessionPool not registered"));
            }

            var projectPath = GetProjectPath(out var whyNoProject);
            if (string.IsNullOrEmpty(projectPath))
            {
                throw new InvalidOperationException(
                    MdExplorer.Features.Services.UiText.Say("Non so in quale progetto lavorare, e Codex va lanciato dentro il progetto, non altrove: "
                    + $"{whyNoProject}. Riapri il progetto.",
                    "I do not know which project to work in, and Codex must run inside the project, nowhere else: "
                    + $"{whyNoProject}. Reopen the project."));
            }

            // Server MCP di MdExplorer coi gruppi del progetto, regole sulle approvazioni (niente ssh/scp, niente modifiche
            // native nelle radici di codice), web secondo la rotella: cambiati, il pool riavvia riprendendo il thread.
            var options = MdExplorer.Utilities.CodexChat.ChatOptions(
                MdExplorer.Service.ProjectsManager.McpGroupsArgument(UserSettings, projectPath),
                await LinkedCodeRootsAsync(projectPath),
                MdExplorer.Service.ProjectsManager.ChatWebAccessEnabled(UserSettings, projectPath));
            var session = await _codexPool.GetOrCreateAsync(ConnectionId, projectPath, modelId, options);

            await Caller.SendAsync("ReceiveStreamMeta",
                new { providerType = "codex", modelId = modelId ?? session.EffectiveModel, transport = "app-server" }, channelId);

            var promptText = string.IsNullOrEmpty(currentDoc)
                ? userMessage
                : $"[Documento corrente: {currentDoc}]\n\n{userMessage}";

            var streamed = new StringBuilder();
            int chunksSent = 0;

            var promptCts = System.Threading.CancellationTokenSource.CreateLinkedTokenSource(ConnectionAborted);
            _codexPool.RegisterActivePrompt(ConnectionId, promptCts);
            try
            {
                await foreach (var chunk in session.PromptAsync(promptText, promptCts.Token))
                {
                    if (chunk.Kind == CodexChunk.KindMessage)
                    {
                        await Caller.SendAsync("ReceiveStreamChunk", chunk.Text, channelId);
                        streamed.Append(chunk.Text);
                        chunksSent++;
                    }
                    else if (chunk.Kind == CodexChunk.KindThinking)
                    {
                        await Caller.SendAsync("ReceiveThinking", chunk.Text, channelId);
                    }
                    else if (chunk.Kind == CodexChunk.KindTool)
                    {
                        // La chiamata e il risultato interi vanno nella cronologia; a video resta la riga corta.
                        if (chunk.Record != null) _turnRecording?.Tool(chunk.Record);
                        if (!string.IsNullOrEmpty(chunk.Text))
                            await Caller.SendAsync("ReceiveToolActivity", chunk.Text, channelId);
                    }
                }
            }
            catch (OperationCanceledException) when (promptCts.IsCancellationRequested)
            {
                _logger.LogInformation("[AiChatHub] Turno Codex annullato dall'utente (frammenti={ChunksSent})", chunksSent);
            }
            catch (Exception ex) when (chunksSent > 0)
            {
                throw new CodexMidStreamException(ex);
            }
            finally
            {
                _codexPool.UnregisterActivePrompt(ConnectionId, promptCts);
                promptCts.Dispose();
            }

            _turnRecording?.EngineSession(session.SessionId);

            // Codex spende token di ragionamento ma con alcuni modelli e piani non ne manda il testo (misurato il 28/11 con
            // gpt-6-luna sul piano free): lo si dice una volta, non lo si nasconde.
            if (!session.LastTurnHadReasoning && (session.LastTurnUsage?.ReasoningTokens ?? 0) > 0 && _toldNoCodexThinking.TryAdd(ConnectionId, 0))
            {
                await Caller.SendAsync("ReceiveMessage", "system", MdExplorer.Features.Services.UiText.Say(
                    $"Codex ({session.ModelId ?? session.EffectiveModel ?? "modello predefinito"}) ha ragionato ma non ne ha mandato il testo: qui e nella cronologia resta solo la risposta.",
                    $"Codex ({session.ModelId ?? session.EffectiveModel ?? "default model"}) reasoned but did not send the text of it: here and in the history only the answer stays."));
            }

            try
            {
                var usage = session.LastTurnUsage;
                var quota = session.LastRateLimit;
                if (usage != null)
                {
                    await Caller.SendAsync("ReceiveCodexUsage", new
                    {
                        modelId = usage.Model,
                        inputTokens = usage.InputTokens,
                        cachedInputTokens = usage.CachedInputTokens,
                        outputTokens = usage.OutputTokens,
                        reasoningTokens = usage.ReasoningTokens,
                        totalTokens = usage.TotalTokens,
                        threadTotalTokens = usage.ThreadTotalTokens,
                        contextWindow = usage.ContextWindow,
                        durationMs = usage.DurationMs,
                        planType = quota?.PlanType,
                        primaryUsedPercent = quota?.PrimaryUsedPercent,
                        primaryWindowMinutes = quota?.PrimaryWindowMinutes,
                        primaryResetsAt = quota?.PrimaryResetsAt,
                        secondaryUsedPercent = quota?.SecondaryUsedPercent,
                        secondaryWindowMinutes = quota?.SecondaryWindowMinutes,
                        secondaryResetsAt = quota?.SecondaryResetsAt,
                    }, channelId);
                }
            }
            catch (Exception ex)
            {
                // La telemetria non deve mai far fallire un turno andato a buon fine.
                _logger.LogWarning(ex, "[AiChatHub] invio del consuntivo Codex fallito");
            }

            var finalResponse = streamed.ToString().TrimEnd();
            history.Messages.Add(new bll.Models.AI.ConversationMessage
            {
                Role = "model",
                Content = finalResponse
            });
            return finalResponse;
        }

        /// <summary>Il turno con il grafo del codice aggiornato prima e dopo (radici esterne F4): vedi <see cref="Services.CodeGraph.ICodeGraphTurnRefresher"/>.</summary>
        private async Task<string> StreamCopilotCliSessionResponseAsync(string userMessage, string modelId, string currentDoc, ConversationHistory history, string channelId = "default")
        {
            var projectPath = GetProjectPath(out _);
            if (projectPath != null) await _turnRefresher.BeforeTurnAsync(projectPath);
            try { return await StreamCopilotCliSessionResponseCoreAsync(userMessage, modelId, currentDoc, history, channelId); }
            finally { if (projectPath != null) _turnRefresher.AfterTurn(projectPath); }
        }

        private async Task<string> StreamCopilotCliSessionResponseCoreAsync(
            string userMessage,
            string modelId,
            string currentDoc,
            ConversationHistory history,
            string channelId = "default")
        {
            if (_copilotChatPool == null)
            {
                throw new InvalidOperationException("CopilotChatSessionPool not registered");
            }

            var projectPath = GetProjectPath(out var whyNoProject);
            if (string.IsNullOrEmpty(projectPath))
            {
                throw new InvalidOperationException(
                    MdExplorer.Features.Services.UiText.Say($"Non so in quale progetto lavorare, quindi non avvio Copilot: {whyNoProject}. Riapri il progetto.", $"I do not know which project to work in, so I am not starting Copilot: {whyNoProject}. Reopen the project."));
            }

            // No model = the CLI chooses. There used to be "claude-sonnet-5" here, one of four
            // copies of the same invented default along the way; on an installation that does
            // not have it the CLI answers with another model and says nothing, so the name was
            // not a choice, only a label that could be false.
            var requestedModel = string.IsNullOrWhiteSpace(modelId) ? null : modelId;
            var session = await _copilotChatPool.GetOrCreateAsync(
                ConnectionId, projectPath, requestedModel, await LinkedCodeRootsAsync(projectPath));
            // La rotella di MarkAgent, letta a ogni messaggio: vale subito, senza riavviare la sessione.
            session.WebAccess = MdExplorer.Service.ProjectsManager.ChatWebAccessEnabled(UserSettings, projectPath);

            await Caller.SendAsync("ReceiveStreamMeta",
                new { providerType = "copilotcli", modelId = requestedModel, transport = session.Transport.ToString().ToLowerInvariant() }, channelId);
            // La strada di riserva ACP non manda le chiamate degli strumenti né i risultati: la chat lo scrive, non lo nasconde.
            if (session.Transport == CopilotChatTransport.Acp)
                _turnRecording?.Meta("tools-not-recorded", new
                {
                    transport = "acp",
                    reason = "Copilot ACP non manda chiamate e risultati degli strumenti: in questo turno ci sono solo testo e ragionamento.",
                });
            // Before the answer too: a new session shows the quota straight away.
            await SendCopilotUsageAsync(session, channelId);

            var promptText = string.IsNullOrEmpty(currentDoc)
                ? userMessage
                : $"[Current document: {currentDoc}]\n\n{userMessage}";

            var responseText = new StringBuilder();
            int chunksSent = 0;
            // Link the connection lifetime with a user-cancellable source so the Stop button
            // (CancelPrompt hub method) can abort this in-flight prompt.
            var promptCts = System.Threading.CancellationTokenSource.CreateLinkedTokenSource(ConnectionAborted);
            _copilotChatPool.RegisterActivePrompt(ConnectionId, promptCts);
            try
            {
                await foreach (var chunk in session.PromptAsync(promptText, promptCts.Token))
                {
                    if (chunk.Kind == CopilotChatChunk.KindMessage)
                    {
                        await Caller.SendAsync("ReceiveStreamChunk", chunk.Text, channelId);
                        responseText.Append(chunk.Text);
                        chunksSent++;
                    }
                    else if (chunk.Kind == CopilotChatChunk.KindThinking)
                    {
                        await Caller.SendAsync("ReceiveThinking", chunk.Text, channelId);
                    }
                    else if (chunk.Kind == CopilotChatChunk.KindTool)
                    {
                        // Same channel Claude Code already uses: a status line, not the answer,
                        // and it never enters the final text. On the SDK transport Copilot now
                        // reports its steps; on ACP this never arrives.
                        // La chiamata e il risultato interi vanno nella cronologia; a video resta la riga corta.
                        if (chunk.Record != null) _turnRecording?.Tool(chunk.Record);
                        if (!string.IsNullOrEmpty(chunk.Text))
                            await Caller.SendAsync("ReceiveToolActivity", chunk.Text, channelId);
                    }
                }
            }
            catch (OperationCanceledException) when (promptCts.IsCancellationRequested)
            {
                // User pressed Stop (or the connection dropped). Keep whatever was already
                // streamed and end the turn cleanly instead of surfacing an error.
                _logger.LogInformation("[AiChatHub] Prompt cancelled by user (chunksSent={ChunksSent})", chunksSent);
            }
            catch (Exception ex) when (chunksSent > 0)
            {
                // Already streamed text to the client; do NOT let the caller retry via
                // the legacy path (would double-stream).
                throw new CopilotMidStreamException(ex);
            }
            finally
            {
                _copilotChatPool.UnregisterActivePrompt(ConnectionId, promptCts);
                promptCts.Dispose();
            }

            // Which model really answered. Sent apart from ReceiveStreamMeta because it is only
            // known at the end of the turn, and because it can differ from what was asked: the
            // CLI replaces a model it does not have without saying so. What the user sees must be
            // this, not the name they picked.
            if (!string.IsNullOrWhiteSpace(session.AnsweredModel))
            {
                if (requestedModel != null && !string.Equals(requestedModel, session.AnsweredModel, StringComparison.OrdinalIgnoreCase))
                {
                    _logger.LogWarning("[AiChatHub] Copilot: chiesto {Requested}, ha risposto {Answered}",
                        requestedModel, session.AnsweredModel);
                }
                await Caller.SendAsync("ReceiveAnsweredModel",
                    new { requestedModel, answeredModel = session.AnsweredModel }, channelId);
            }

            _turnRecording?.EngineSession(session.SessionId);
            await SendCopilotUsageAsync(session, channelId);

            var finalResponse = responseText.ToString().TrimEnd();
            history.Messages.Add(new bll.Models.AI.ConversationMessage
            {
                Role = "model",
                Content = finalResponse
            });
            return finalResponse;
        }

        /// <summary>
        /// Quota of the account, the share this conversation took and how full its context is, for
        /// the bar next to MarkAgent's model choice. Names in camelCase on purpose: the client reads
        /// them as they are. A failure here only costs the numbers, never the answer.
        /// </summary>
        private async Task SendCopilotUsageAsync(ICopilotChatSession session, string channelId)
        {
            try
            {
                var usage = await session.GetUsageAsync(ConnectionAborted);
                if (usage == null) return;
                await Caller.SendAsync("ReceiveCopilotUsage", new
                {
                    quotaType = usage.QuotaType,
                    quotaUnlimited = usage.QuotaUnlimited,
                    quotaUsedPercent = usage.QuotaUsedPercent,
                    quotaUsed = usage.QuotaUsed,
                    quotaEntitlement = usage.QuotaEntitlement,
                    quotaResetDate = usage.QuotaResetDate,
                    contextTokens = usage.ContextTokens,
                    contextLimit = usage.ContextLimit,
                    contextPercent = usage.ContextPercent
                }, channelId);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "[AiChatHub] consumi di Copilot non letti");
            }
        }

        public Task EditAndRegenerateFromMessage(int messageIndex, string newContent, string channelId = "default")
        {
            // Rigenera = un turno intero: in background come SendMessage, così lo Stop arriva.
            StartTurnInBackground(channelId, "EditAndRegenerateFromMessage",
                () => EditAndRegenerateFromMessageCore(messageIndex, newContent, channelId),
                recording =>
                {
                    // La chat si scrive solo in coda: la modifica resta come evento, e la domanda nuova dopo.
                    recording.Meta("EditAndRegenerateFromMessage", new { messageIndex });
                    recording.UserPrompt(newContent);
                });
            return Task.CompletedTask;
        }

        private async Task EditAndRegenerateFromMessageCore(int messageIndex, string newContent, string channelId)
        {
            channelId = string.IsNullOrEmpty(channelId) ? "default" : channelId;
            _logger.LogInformation($"[EditAndRegenerateFromMessage] Index: {messageIndex}, NewContent length: {newContent?.Length ?? 0}, ConnectionId: {ConnectionId}, Channel: {channelId}");

            try
            {
                var history = GetOrCreateHistory(ConnectionId, channelId);

                // Validazione indice
                if (messageIndex < 0 || messageIndex >= history.Messages.Count)
                {
                    _logger.LogWarning($"[EditAndRegenerateFromMessage] Invalid message index: {messageIndex}, total messages: {history.Messages.Count}");
                    await Caller.SendAsync("ReceiveError", "Invalid message index", channelId);
                    return;
                }

                var messageToEdit = history.Messages[messageIndex];

                // Verifica che sia un messaggio user
                if (messageToEdit.Role != "user")
                {
                    _logger.LogWarning($"[EditAndRegenerateFromMessage] Cannot edit non-user message at index {messageIndex}");
                    await Caller.SendAsync("ReceiveError", "Can only edit user messages", channelId);
                    return;
                }

                // Aggiorna il contenuto
                messageToEdit.Content = newContent;
                _logger.LogInformation($"[EditAndRegenerateFromMessage] Updated message content");

                // Tronca la history: rimuovi tutti i messaggi DOPO questo indice
                int messagesToRemove = history.Messages.Count - messageIndex - 1;
                if (messagesToRemove > 0)
                {
                    history.Messages.RemoveRange(messageIndex + 1, messagesToRemove);
                    _logger.LogInformation($"[EditAndRegenerateFromMessage] Removed {messagesToRemove} messages after index {messageIndex}");
                }

                _logger.LogInformation($"[EditAndRegenerateFromMessage] Truncated history to {history.Messages.Count} messages");

                // Notifica frontend di rimuovere messaggi
                await Caller.SendAsync("TruncateMessagesAfter", messageIndex, channelId);

                // Rigenera risposta AI
                await RegenerateAiResponse(channelId);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "[EditAndRegenerateFromMessage] Error editing and regenerating message");
                await Caller.SendAsync("ReceiveError", ex.Message, channelId);
            }
        }

        private async Task RegenerateAiResponse(string channelId = "default")
        {
            _logger.LogInformation($"[RegenerateAiResponse] Starting regeneration for channel {channelId}");

            try
            {
                var chatMode = GetChatMode();
                var history = GetOrCreateHistory(ConnectionId, channelId);

                if (history.Messages.Count == 0 || history.Messages[history.Messages.Count - 1].Role != "user")
                {
                    _logger.LogWarning("[RegenerateAiResponse] No user message to regenerate from");
                    await Caller.SendAsync("ReceiveError", "No user message to regenerate from", channelId);
                    return;
                }

                var lastUserMessage = history.Messages[history.Messages.Count - 1].Content;
                _logger.LogInformation("[RegenerateAiResponse] Regenerating from last user message: {Length} caratteri", lastUserMessage?.Length ?? 0); // mai il testo nel log

                // Check if using external AI provider (Gemini or OpenAI)
                if (chatMode.ProviderType.HasValue)
                {
                    _logger.LogInformation($"[RegenerateAiResponse] Using external provider: {chatMode.ProviderType} with model: {chatMode.ModelId}");

                    // Get the provider dynamically
                    var provider = _aiProviders.FirstOrDefault(p => p.GetProviderType() == chatMode.ProviderType.Value);

                    if (provider == null)
                    {
                        _logger.LogWarning($"[RegenerateAiResponse] Provider {chatMode.ProviderType} not found!");
                        await Caller.SendAsync("ReceiveMessage",
                            "system",
                            $"⚠️ {chatMode.ProviderType} provider is not available.");
                        return;
                    }

                    if (!provider.IsAvailable())
                    {
                        _logger.LogWarning($"[RegenerateAiResponse] Provider {chatMode.ProviderType} is not configured!");
                        await Caller.SendAsync("ReceiveMessage",
                            "system",
                            $"⚠️ {chatMode.ProviderType} is not configured. Please configure it in Settings.");
                        return;
                    }

                    _logger.LogInformation($"[RegenerateAiResponse] Using {provider.GetName()}");

                    // Get current document context
                    var docContext = GetDocumentContext();
                    var currentDoc = docContext.CurrentDocumentPath;

                    _logger.LogInformation($"[RegenerateAiResponse] Conversation history has {history.Messages.Count} messages");

                    // CopilotCli: use streaming for progressive output
                    if (chatMode.ProviderType == Abstractions.Models.AI.ProviderType.CopilotCli)
                    {
                        try
                        {
                            await StreamCopilotCliSessionResponseAsync(WithThreadInstruction(lastUserMessage, channelId), chatMode.ModelId, currentDoc, history, channelId);
                        }
                        catch (CopilotMidStreamException midEx)
                        {
                            _logger.LogError(midEx, "[RegenerateAiResponse] Copilot interrotto a metà stream");
                            await Caller.SendAsync("ReceiveError",
                                "Copilot stream interrupted: " + (midEx.InnerException?.Message ?? midEx.Message), channelId);
                        }
                        catch (Exception acpEx)
                        {
                            _logger.LogError(acpEx, "[RegenerateAiResponse] Copilot fallito prima dello streaming");
                            await Caller.SendAsync("ReceiveError",
                                MdExplorer.Features.Services.UiText.Say("Copilot non è partito: ", "Copilot did not start: ") + acpEx.Message, channelId);
                        }
                    }
                    else if (chatMode.ProviderType == Abstractions.Models.AI.ProviderType.ClaudeCode)
                    {
                        try
                        {
                            await StreamClaudeCodeResponseAsync(WithThreadInstruction(lastUserMessage, channelId), chatMode.ModelId, currentDoc, history, channelId);
                        }
                        catch (ClaudeCodeMidStreamException midEx)
                        {
                            _logger.LogError(midEx, "[RegenerateAiResponse] Claude Code interrotto a metà stream");
                            await Caller.SendAsync("ReceiveError",
                                MdExplorer.Features.Services.UiText.Say("Stream di Claude Code interrotto: ", "Claude Code stream interrupted: ") + (midEx.InnerException?.Message ?? midEx.Message), channelId);
                        }
                        catch (Exception ccEx)
                        {
                            _logger.LogError(ccEx, "[RegenerateAiResponse] Claude Code fallito prima dello streaming");
                            await Caller.SendAsync("ReceiveError",
                                MdExplorer.Features.Services.UiText.Say("Claude Code non è partito: ", "Claude Code did not start: ") + ccEx.Message, channelId);
                        }
                    }
                    else if (chatMode.ProviderType == Abstractions.Models.AI.ProviderType.OpenCode)
                    {
                        try
                        {
                            await StreamOpenCodeResponseAsync(WithThreadInstruction(lastUserMessage, channelId), chatMode.ModelId, currentDoc, history, channelId);
                        }
                        catch (OpenCodeMidStreamException midEx)
                        {
                            _logger.LogError(midEx, "[RegenerateAiResponse] opencode interrotto a metà stream");
                            await Caller.SendAsync("ReceiveError",
                                MdExplorer.Features.Services.UiText.Say("Stream di opencode interrotto: ", "opencode stream interrupted: ") + (midEx.InnerException?.Message ?? midEx.Message), channelId);
                        }
                        catch (Exception ocEx)
                        {
                            _logger.LogError(ocEx, "[RegenerateAiResponse] opencode fallito prima dello streaming");
                            await Caller.SendAsync("ReceiveError",
                                MdExplorer.Features.Services.UiText.Say("opencode non è partito: ", "opencode did not start: ") + ocEx.Message, channelId);
                        }
                    }
                    else if (chatMode.ProviderType == Abstractions.Models.AI.ProviderType.Codex)
                    {
                        try
                        {
                            await StreamCodexResponseAsync(WithThreadInstruction(lastUserMessage, channelId), chatMode.ModelId, currentDoc, history, channelId);
                        }
                        catch (CodexMidStreamException midEx)
                        {
                            _logger.LogError(midEx, "[RegenerateAiResponse] Codex interrotto a metà stream");
                            await Caller.SendAsync("ReceiveError",
                                MdExplorer.Features.Services.UiText.Say("Stream di Codex interrotto: ", "Codex stream interrupted: ") + (midEx.InnerException?.Message ?? midEx.Message), channelId);
                        }
                        catch (Exception cxEx)
                        {
                            _logger.LogError(cxEx, "[RegenerateAiResponse] Codex fallito prima dello streaming");
                            await Caller.SendAsync("ReceiveError",
                                MdExplorer.Features.Services.UiText.Say("Codex non è partito: ", "Codex did not start: ") + cxEx.Message, channelId);
                        }
                    }
                    else
                    {
                        // Other providers: use ChatWithToolsAsync (with tool calling)
                        var tools = FileOperationTools.GetToolDefinitions();
                        var connectionId = ConnectionId;
                        var workspaceRoot = GetProjectPath();
                        Func<string, dynamic, Task<object>> toolExecutorFunc =
                            async (toolName, arguments) => await Tools.ExecuteToolAsync(toolName, arguments, workspaceRoot, connectionId, currentDoc);

                        var conversationHistory = history.Messages.Cast<object>().ToList();

                        var response = await provider.ChatWithToolsAsync(
                            lastUserMessage,
                            tools.Cast<object>().ToList(),
                            toolExecutorFunc,
                            chatMode.ModelId,
                            currentDoc,
                            conversationHistory);

                        _logger.LogInformation($"[RegenerateAiResponse] Received response from {provider.GetName()}: {response?.Substring(0, Math.Min(response?.Length ?? 0, 100))}...");

                        history.Messages.Add(new bll.Models.AI.ConversationMessage
                        {
                            Role = "model",
                            Content = response
                        });

                        await Caller.SendAsync("ReceiveStreamChunk", response, channelId);
                    }
                }
                else
                {
                    // Use local model
                    if (!_aiChatService.IsModelLoaded())
                    {
                        await Caller.SendAsync("ReceiveMessage",
                            "system",
                            "⚠️ No AI model loaded. Please download and select a model from Settings.");
                        return;
                    }

                    // Use LocalLlamaProvider with tool calling support
                    var localDocContext = GetDocumentContext();
                    var localCurrentDoc = localDocContext.CurrentDocumentPath;
                    var tools = FileOperationTools.GetToolDefinitions();
                    var connectionId = ConnectionId;
                    var workspaceRoot = GetProjectPath();

                    Func<string, dynamic, Task<object>> toolExecutorFunc =
                        async (toolName, arguments) => await Tools.ExecuteToolAsync(toolName, arguments, workspaceRoot, connectionId, localCurrentDoc);

                    var conversationHistory = history.Messages.Cast<object>().ToList();

                    var response = await _localProvider.ChatWithToolsAsync(
                        lastUserMessage,
                        tools.Cast<object>().ToList(),
                        toolExecutorFunc,
                        null,
                        localCurrentDoc,
                        conversationHistory);

                    // Send thinking content if available
                    if (!string.IsNullOrEmpty(_localProvider.LastThinkingContent))
                    {
                        await Caller.SendAsync("ReceiveThinking", _localProvider.LastThinkingContent, channelId);
                    }

                    history.Messages.Add(new bll.Models.AI.ConversationMessage
                    {
                        Role = "model",
                        Content = response
                    });

                    await Caller.SendAsync("ReceiveStreamChunk", response, channelId);
                }

                await Caller.SendAsync("StreamComplete", channelId);
                _logger.LogInformation("[RegenerateAiResponse] Regeneration complete");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "[RegenerateAiResponse] Error regenerating AI response");
                await Caller.SendAsync("ReceiveError", ex.Message, channelId);
            }
        }
    }
}