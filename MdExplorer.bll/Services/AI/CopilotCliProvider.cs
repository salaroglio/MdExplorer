using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.DependencyInjection;
using MdExplorer.Abstractions.DB;
using MdExplorer.Abstractions.Entities.UserDB;
using MdExplorer.Abstractions.Models.AI;
using MdExplorer.Abstractions.Services;
using Ad.Tools.Dal.Extensions;
using MdExplorer.bll.Models.AI;
using MdExplorer.Features.Services.AI.CopilotAcp;

namespace MdExplorer.Features.Services.AI
{
    /// <summary>
    /// Provider per GitHub Copilot CLI (copilot -p).
    /// Uses the locally installed copilot CLI tool instead of HTTP APIs.
    /// No API key required - uses GitHub OAuth authentication.
    /// </summary>
    public class CopilotCliProvider : IAiProvider
    {
        private readonly ILogger<CopilotCliProvider> _logger;
        private readonly IServiceProvider _serviceProvider;
        private string _systemPrompt;

        private const string USAGE_SEPARATOR = "Total usage est:";
        private const int PROCESS_TIMEOUT_MS = 300000; // 5 minutes
        private const int AVAILABILITY_CHECK_TIMEOUT_MS = 5000;
        private const string SYSTEM_PROMPT_SETTING = "CopilotCli_SystemPrompt";
        // No default model constant: when the caller does not specify a model we omit
        // the --model flag entirely and let the CLI pick its own default. Hardcoding a
        // model id here breaks on CLI versions where that id does not exist (the CLI
        // exits 1 with "Model ... is not available").

        /// <summary>
        /// Working directory <b>ambientale</b> per i chiamanti legacy (chat interattiva, commit
        /// message, ecc.) che non portano identità: la impostano prima di una chiamata a
        /// <see cref="ChatAsync"/>. <b>NON usarla per i run degli agenti</b>: è stato condiviso
        /// sul singleton e non è sicura sotto concorrenza. Il path degli agenti passa la working
        /// dir (e l'ambiente col RunToken) per-chiamata via <see cref="RunHeadlessAsync"/> +
        /// <see cref="CopilotInvocation"/>, dove l'isolamento è garantito per costruzione.
        /// </summary>
        public string WorkingDirectory { get; set; }

        // Availability cache
        private bool? _cachedAvailability;
        private DateTime _availabilityCacheExpiry = DateTime.MinValue;
        private static readonly TimeSpan AvailabilityCacheDuration = TimeSpan.FromMinutes(5);

        public CopilotCliProvider(
            ILogger<CopilotCliProvider> logger,
            IServiceProvider serviceProvider)
        {
            _logger = logger;
            _serviceProvider = serviceProvider;
        }

        public string GetName() => "GitHub Copilot CLI";

        public ProviderType GetProviderType() => ProviderType.CopilotCli;

        /// <summary>
        /// Returns the cached availability if fresh, null if cache is cold/expired.
        /// Non-blocking: never spawns a subprocess. Callers on hot paths should use
        /// this and fire-and-forget <see cref="IsAvailable"/> in the background to
        /// warm the cache for next time.
        /// </summary>
        public bool? TryGetCachedAvailability()
        {
            if (_cachedAvailability.HasValue && DateTime.UtcNow < _availabilityCacheExpiry)
            {
                return _cachedAvailability.Value;
            }
            return null;
        }

        /// <summary>
        /// Deterministic installation check: PATH scan for copilot.exe/.cmd/.ps1.
        /// Single-digit ms, no process spawn, no timeout.
        /// <para>
        /// Old behaviour was a <c>copilot --version</c> probe with 5-second timeout. That
        /// conflated "installed" (file exists in PATH) with "starts within 5s" (runtime
        /// performance). Symptom: Copilot CLI 1.0.51 cold-starts in ~8.5s while it runs
        /// its own update check; MDE killed the process at 5s and concluded "not installed"
        /// on a perfectly installed system. Verified 2026-05-24.
        /// </para>
        /// <para>
        /// We don't probe the version. If the file is there, it's installed. If a real
        /// launch later fails (corrupt binary, permission denied, ...) that's a separate
        /// concern surfaced at use time with the real error, not as a silent "not available".
        /// </para>
        /// </summary>
        public bool IsAvailable()
        {
            if (_cachedAvailability.HasValue && DateTime.UtcNow < _availabilityCacheExpiry)
            {
                return _cachedAvailability.Value;
            }

            var resolvable = CopilotProcessLauncher.IsResolvable();
            _cachedAvailability = resolvable;
            _availabilityCacheExpiry = DateTime.UtcNow + AvailabilityCacheDuration;
            if (!resolvable)
            {
                _logger.LogInformation(
                    "[CopilotCliProvider.IsAvailable] copilot.exe/.cmd/.ps1 not found in PATH — Copilot CLI not installed");
            }
            return resolvable;
        }

        public ProviderCapabilities GetCapabilities()
        {
            return new ProviderCapabilities
            {
                SupportsStreaming = true,
                SupportsFunctionCalling = false,
                SupportsEmbeddings = false,
                SupportsVision = false,
                MaxInputTokens = 128000,
                MaxOutputTokens = 16000,
                AvailableModels = null
            };
        }

        public async Task<string> ChatAsync(string prompt, string modelId = null, CancellationToken ct = default)
        {
            _logger.LogInformation("[CopilotCliProvider.ChatAsync] Starting with prompt length: {Length}", prompt?.Length ?? 0);

            if (!IsAvailable())
            {
                throw new InvalidOperationException("Copilot CLI is not available. Make sure it is installed and authenticated.");
            }

            var output = await RunCopilotProcessAsync(prompt, modelId, streaming: false, ct: ct);

            return StripUsageMetrics(output);
        }

        /// <summary>
        /// Esegue un turno headless <b>stateless</b>: working directory e ambiente (canale del
        /// RunToken, R2) arrivano nell'<paramref name="invocation"/> e vengono usati SOLO da
        /// questa chiamata — nessuna scrittura su stato condiviso del provider. È il punto
        /// d'ingresso della "città degli agenti": due run concorrenti non possono contaminarsi
        /// l'identità perché non esiste un campo su cui competere. Fail-loud se l'invocation
        /// manca (senza contesto non c'è isolamento da garantire).
        /// </summary>
        public async Task<string> RunHeadlessAsync(string prompt, CopilotInvocation invocation, string modelId = null, CancellationToken ct = default)
        {
            if (invocation == null)
                throw new ArgumentNullException(nameof(invocation),
                    MdExplorer.Features.Services.UiText.Say("CopilotInvocation obbligatoria: un run headless deve portare il proprio contesto (working dir + ambiente), mai ereditarlo dallo stato condiviso.",
                        "CopilotInvocation is required: a headless run must carry its own context (working dir + environment), never inherit it from shared state."));

            _logger.LogInformation("[CopilotCliProvider.RunHeadlessAsync] Starting with prompt length: {Length}", prompt?.Length ?? 0);

            if (!IsAvailable())
                throw new InvalidOperationException("Copilot CLI is not available. Make sure it is installed and authenticated.");

            var output = await RunCopilotProcessAsync(prompt, modelId, streaming: false, ct: ct, invocation: invocation);
            return StripUsageMetrics(output);
        }

        /// <summary>
        /// Turno headless con l'esito <b>completo</b>: testo, codice d'uscita e stderr. A
        /// differenza di <see cref="RunHeadlessAsync"/> non solleva sull'uscita non-zero — la
        /// decisione spetta al chiamante. Esiste per il runner degli agenti: lì un'uscita
        /// non-zero con stderr vuoto passava per successo, e faceva partire la pubblicazione del
        /// deliverable, l'auto-merge e un verdetto federato di successo su un lavoro fallito.
        /// </summary>
        public async Task<CopilotRunResult> RunHeadlessDetailedAsync(string prompt, CopilotInvocation invocation, string modelId = null, CancellationToken ct = default,
            Action<MdExplorer.Features.Agents.AgentTurnEvent> onEvent = null)
        {
            if (invocation == null)
                throw new ArgumentNullException(nameof(invocation),
                    MdExplorer.Features.Services.UiText.Say("CopilotInvocation obbligatoria: un run headless deve portare il proprio contesto (working dir + ambiente), mai ereditarlo dallo stato condiviso.",
                        "CopilotInvocation is required: a headless run must carry its own context (working dir + environment), never inherit it from shared state."));

            if (!IsAvailable())
                throw new InvalidOperationException("Copilot CLI is not available. Make sure it is installed and authenticated.");

            return await RunAgentTurnProcessAsync(prompt, modelId, invocation, ct, onEvent);
        }

        /// <summary>
        /// Il turno di un agente con gli eventi del CLI (<c>--output-format json</c>): arrivano mentre lavora (chiamate dei
        /// modelli, strumenti, pezzi di risposta), così il silenzio si misura davvero. Fermo da
        /// <see cref="MdExplorer.Features.Agents.AgentTurnLimits.Idle"/> o oltre
        /// <see cref="MdExplorer.Features.Agents.AgentTurnLimits.Hard"/>: si ferma, con tutti i processi figli. Prima il
        /// turno aveva 5 minuti in tutto, anche vivo (R4 della valutazione del 07/11). Il testo è quello dei messaggi
        /// dell'assistente, nell'ordine.
        /// </summary>
        private async Task<CopilotRunResult> RunAgentTurnProcessAsync(string prompt, string model, CopilotInvocation invocation, CancellationToken ct,
            Action<MdExplorer.Features.Agents.AgentTurnEvent> onEvent = null)
        {
            var psi = CreateProcessStartInfo(prompt, model, streaming: false, outputFormatJson: true, invocation);
            using var process = new Process { StartInfo = psi };
            process.Start();
            if (ShouldUseStdin(prompt))
                await WritePromptToStdinAsync(process, prompt);

            var errorTask = process.StandardError.ReadToEndAsync();
            using var idle = new CancellationTokenSource(MdExplorer.Features.Agents.AgentTurnLimits.Idle);
            using var hard = new CancellationTokenSource(MdExplorer.Features.Agents.AgentTurnLimits.Hard);
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct, idle.Token, hard.Token);
            var messages = new List<string>();
            var sessionErrors = new List<string>();
            try
            {
                while (true)
                {
                    var line = await process.StandardOutput.ReadLineAsync(linked.Token);
                    if (line == null) break;
                    idle.CancelAfter(MdExplorer.Features.Agents.AgentTurnLimits.Idle);
                    var text = AssistantMessageOf(line);
                    if (!string.IsNullOrWhiteSpace(text)) messages.Add(text);
                    var failure = SessionErrorOf(line);
                    if (!string.IsNullOrWhiteSpace(failure)) sessionErrors.Add(failure);
                    if (onEvent != null && TurnEventOf(line, psi.WorkingDirectory) is { } happened)
                    {
                        // Chi guarda il turno non deve poterlo fermare.
                        try { onEvent(happened); } catch (Exception ex) { _logger.LogWarning(ex, "[CopilotCliProvider] chi ascolta gli eventi del turno ha lanciato un'eccezione"); }
                    }
                }
                await process.WaitForExitAsync(linked.Token);
            }
            catch (OperationCanceledException)
            {
                try { process.Kill(entireProcessTree: true); } catch { }
                if (ct.IsCancellationRequested) throw;
                throw new TimeoutException(MdExplorer.Features.Agents.AgentTurnLimits.Why("Copilot CLI", idle: idle.IsCancellationRequested && !hard.IsCancellationRequested));
            }
            var error = await errorTask;
            return new CopilotRunResult(string.Join("\n\n", messages), process.ExitCode, ErrorOf(error, sessionErrors));
        }

        /// <summary>
        /// Il messaggio di un evento <c>session.error</c> del CLI; null per ogni altra riga. Con <c>--output-format json</c>
        /// il CLI recente (misurato il 22/11/2026 con la 1.0.114) NON scrive più l'errore su stderr: lo manda qui, e stderr
        /// resta vuoto. Senza leggerlo, ogni turno fallito diventava «uscito con codice 1 senza messaggio d'errore».
        /// </summary>
        internal static string SessionErrorOf(string line)
        {
            var trimmed = line?.Trim();
            if (string.IsNullOrEmpty(trimmed) || trimmed[0] != '{') return null;
            try
            {
                using var doc = System.Text.Json.JsonDocument.Parse(trimmed);
                return doc.RootElement.TryGetProperty("type", out var type) && type.GetString() == "session.error"
                       && doc.RootElement.TryGetProperty("data", out var data) && data.ValueKind == System.Text.Json.JsonValueKind.Object
                       && data.TryGetProperty("message", out var message) && message.ValueKind == System.Text.Json.JsonValueKind.String
                    ? message.GetString()
                    : null;
            }
            catch (System.Text.Json.JsonException)
            {
                return null;   // una riga che non è un evento: rumore del CLI
            }
        }

        /// <summary>
        /// Un evento del CLI (<c>--output-format json</c>) nella forma comune ai tre motori; null per le righe che a chi guarda
        /// il turno non dicono niente (avvio, server MCP, conteggi). Misurato il 22/11/2026 con la 1.0.114:
        /// <c>assistant.message_delta</c> e <c>assistant.reasoning_delta</c> portano il testo a pezzi in <c>deltaContent</c>;
        /// <c>tool.execution_start</c> il nome e gli argomenti; <c>tool.execution_complete</c> l'esito in <c>success</c>.
        /// Un CLI che non manda la risposta a pezzi non dà eventi di risposta: il diario la riceve intera a fine turno.
        /// Gli strumenti (misurato il 30/11/2026 con la 1.0.117): inizio e fine hanno lo stesso <c>toolCallId</c>, e la fine
        /// aggiorna la voce dell'inizio invece di aggiungere un «↳ ok» a sé; la frase la fa <see cref="MdExplorer.Features.Agents.AgentToolPhrase"/>.
        /// </summary>
        /// <param name="workingDirectory">La cartella del turno: i percorsi dentro si mostrano relativi a lei.</param>
        internal static MdExplorer.Features.Agents.AgentTurnEvent? TurnEventOf(string line, string workingDirectory = null)
        {
            var trimmed = line?.Trim();
            if (string.IsNullOrEmpty(trimmed) || trimmed[0] != '{') return null;
            try
            {
                using var doc = System.Text.Json.JsonDocument.Parse(trimmed);
                if (!doc.RootElement.TryGetProperty("type", out var typeEl) || typeEl.ValueKind != System.Text.Json.JsonValueKind.String) return null;
                if (!doc.RootElement.TryGetProperty("data", out var data) || data.ValueKind != System.Text.Json.JsonValueKind.Object) return null;
                string Text(string name) => data.TryGetProperty(name, out var v) && v.ValueKind == System.Text.Json.JsonValueKind.String ? v.GetString() : null;
                MdExplorer.Features.Agents.AgentTurnEvent? Of(string kind, string text)
                    => string.IsNullOrEmpty(text) ? null : new MdExplorer.Features.Agents.AgentTurnEvent(kind, text);
                switch (typeEl.GetString())
                {
                    case "assistant.message_delta":
                        return Of(MdExplorer.Features.Agents.AgentTurnEvent.KindMessage, Text("deltaContent"));
                    case "assistant.reasoning_delta":
                        return Of(MdExplorer.Features.Agents.AgentTurnEvent.KindThinking, Text("deltaContent"));
                    case "session.error":
                        return Of(MdExplorer.Features.Agents.AgentTurnEvent.KindError, Text("message"));
                    case "tool.execution_start":
                    {
                        var said = MdExplorer.Features.Agents.AgentToolPhrase.Describe(Text("mcpToolName") ?? Text("toolName"),
                            data.TryGetProperty("arguments", out var toolArguments) ? toolArguments : (System.Text.Json.JsonElement?)null,
                            workingDirectory, Text("mcpServerName"));
                        return MdExplorer.Features.Agents.AgentTurnEvent.ToolStarted(Text("toolCallId"), said.Phrase, said.Group);
                    }
                    case "tool.execution_complete":
                    {
                        var failed = data.TryGetProperty("success", out var ok) && ok.ValueKind == System.Text.Json.JsonValueKind.False;
                        return MdExplorer.Features.Agents.AgentTurnEvent.ToolFinished(Text("toolCallId"), failed,
                            MdExplorer.Features.Agents.AgentToolPhrase.Outcome(failed, failed ? FailureText(data) : null));
                    }
                    default:
                        return null;
                }
            }
            catch (System.Text.Json.JsonException)
            {
                return null;   // una riga che non è un evento: rumore del CLI
            }
        }

        /// <summary>
        /// Che cosa dice uno strumento finito male: <c>error.message</c> (o <c>error</c> come testo), altrimenti il contenuto
        /// del risultato (<c>result.content</c>, che il CLI manda come oggetto o come JSON in una stringa).
        /// </summary>
        private static string FailureText(System.Text.Json.JsonElement data)
        {
            if (data.TryGetProperty("error", out var error))
            {
                if (error.ValueKind == System.Text.Json.JsonValueKind.String) return error.GetString();
                if (error.ValueKind == System.Text.Json.JsonValueKind.Object && error.TryGetProperty("message", out var m) && m.ValueKind == System.Text.Json.JsonValueKind.String)
                    return m.GetString();
            }
            if (!data.TryGetProperty("result", out var result)) return null;
            if (result.ValueKind == System.Text.Json.JsonValueKind.String)
            {
                var raw = result.GetString();
                try
                {
                    using var inner = System.Text.Json.JsonDocument.Parse(raw);
                    return inner.RootElement.ValueKind == System.Text.Json.JsonValueKind.Object && inner.RootElement.TryGetProperty("content", out var c)
                        && c.ValueKind == System.Text.Json.JsonValueKind.String ? c.GetString() : raw;
                }
                catch (System.Text.Json.JsonException) { return raw; }
            }
            return result.ValueKind == System.Text.Json.JsonValueKind.Object && result.TryGetProperty("content", out var content)
                && content.ValueKind == System.Text.Json.JsonValueKind.String ? content.GetString() : null;
        }

        /// <summary>
        /// L'errore di un'esecuzione: quello su stderr se c'è (i CLI di prima, e l'uscita non JSON), altrimenti gli eventi
        /// <c>session.error</c> letti da stdout (i CLI recenti con l'uscita JSON).
        /// </summary>
        internal static string ErrorOf(string stderr, IEnumerable<string> sessionErrors)
            => !string.IsNullOrWhiteSpace(stderr) ? stderr : string.Join("\n", sessionErrors ?? Enumerable.Empty<string>());

        /// <summary>
        /// Il CLI ha rifiutato il modello chiesto. Le due forme viste sul campo, tutte e due con uscita 1:
        /// <c>Error: Model "x" from --model flag is not available.</c> (su stderr, fino alla 1.0.107) e
        /// <c>Execution failed: Model "x" is not available.</c> (evento <c>session.error</c>, 1.0.114).
        /// </summary>
        public static bool IsModelUnavailable(string cliError)
            => !string.IsNullOrWhiteSpace(cliError)
               && cliError.Contains("model", StringComparison.OrdinalIgnoreCase)
               && cliError.Contains("not available", StringComparison.OrdinalIgnoreCase);

        /// <summary>Un nome da mettere in un'opzione del CLI: lettere, cifre, '-', '_' e '.', niente spazi né virgolette.</summary>
        internal static bool IsPermissionName(string name)
            => !string.IsNullOrEmpty(name) && name.All(c => char.IsLetterOrDigit(c) || c is '-' or '_' or '.');

        /// <summary>Il testo di un evento <c>assistant.message</c> del CLI; null per ogni altra riga.</summary>
        internal static string AssistantMessageOf(string line)
        {
            var trimmed = line?.Trim();
            if (string.IsNullOrEmpty(trimmed) || trimmed[0] != '{') return null;
            try
            {
                using var doc = System.Text.Json.JsonDocument.Parse(trimmed);
                return doc.RootElement.TryGetProperty("type", out var type) && type.GetString() == "assistant.message"
                       && doc.RootElement.TryGetProperty("data", out var data)
                       && data.TryGetProperty("content", out var content) && content.ValueKind == System.Text.Json.JsonValueKind.String
                    ? content.GetString()
                    : null;
            }
            catch (System.Text.Json.JsonException)
            {
                return null;   // una riga che non è un evento: rumore del CLI
            }
        }

        /// <summary>
        /// Come <see cref="StreamChatAsync(string, string, CancellationToken)"/>, ma dentro
        /// una <b>sessione del CLI</b>: passando lo stesso <paramref name="sessionId"/> a
        /// chiamate successive, il modello ricorda lo scambio precedente.
        /// </summary>
        public IAsyncEnumerable<string> StreamChatInSessionAsync(
            string prompt,
            string modelId,
            string sessionId,
            CancellationToken ct = default)
            => StreamChatAsync(prompt, modelId, ct, new CopilotInvocation(WorkingDirectory, null, sessionId));

        /// <summary>
        /// Implementazione di <see cref="IAiProvider"/>: nessuna sessione, ogni chiamata
        /// e' un discorso a se'. Delega all'overload che accetta il contesto per-chiamata.
        /// </summary>
        public IAsyncEnumerable<string> StreamChatAsync(
            string prompt,
            string modelId = null,
            CancellationToken ct = default)
            => StreamChatAsync(prompt, modelId, ct, invocation: null);

        public async IAsyncEnumerable<string> StreamChatAsync(
            string prompt,
            string modelId,
            [EnumeratorCancellation] CancellationToken ct,
            CopilotInvocation invocation)
        {
            _logger.LogInformation("[CopilotCliProvider.StreamChatAsync] Starting with prompt length: {Length}", prompt?.Length ?? 0);

            if (!IsAvailable())
            {
                throw new InvalidOperationException("Copilot CLI is not available. Make sure it is installed and authenticated.");
            }

            var psi = CreateProcessStartInfo(prompt, modelId, streaming: true, invocation: invocation);
            using var process = new Process { StartInfo = psi };

            process.Start();

            // If prompt is too long, write to stdin
            if (ShouldUseStdin(prompt))
            {
                await WritePromptToStdinAsync(process, prompt);
            }

            var buffer = new char[256];
            var usageFound = false;
            var pendingText = new StringBuilder();

            while (!ct.IsCancellationRequested)
            {
                int bytesRead;
                try
                {
                    bytesRead = await process.StandardOutput.ReadAsync(buffer, 0, buffer.Length);
                }
                catch (Exception)
                {
                    break;
                }

                if (bytesRead == 0) break;

                var chunk = new string(buffer, 0, bytesRead);

                // Check if usage metrics have started
                if (chunk.Contains(USAGE_SEPARATOR))
                {
                    // Output only the part before the usage separator
                    var idx = chunk.IndexOf(USAGE_SEPARATOR, StringComparison.Ordinal);
                    var beforeUsage = chunk.Substring(0, idx).TrimEnd();
                    if (!string.IsNullOrEmpty(beforeUsage))
                    {
                        yield return beforeUsage;
                    }
                    usageFound = true;
                    break;
                }

                if (!usageFound)
                {
                    yield return chunk;
                }
            }

            if (ct.IsCancellationRequested)
            {
                try { process.Kill(entireProcessTree: true); } catch { }
            }
            else
            {
                // Wait for process to finish
                try
                {
                    if (!process.HasExited)
                    {
                        process.WaitForExit(5000);
                    }
                    // Log stderr if there was no output (helps diagnose CopilotCli issues)
                    var stderr = await process.StandardError.ReadToEndAsync();
                    if (!string.IsNullOrWhiteSpace(stderr))
                    {
                        _logger.LogWarning("[CopilotCliProvider.StreamChatAsync] stderr: {StdErr}", stderr.Length > 500 ? stderr.Substring(0, 500) : stderr);
                    }
                    _logger.LogInformation("[CopilotCliProvider.StreamChatAsync] Process exit code: {ExitCode}", process.ExitCode);
                }
                catch { }
            }
        }

        public async Task<string> ChatWithToolsAsync(
            string prompt,
            List<object> tools,
            Func<string, dynamic, Task<object>> toolExecutor,
            string modelId = null,
            string currentDocumentPath = null,
            List<object> conversationHistory = null,
            CancellationToken ct = default)
        {
            _logger.LogInformation("[CopilotCliProvider.ChatWithToolsAsync] Starting with prompt length: {Length}", prompt?.Length ?? 0);

            // Load system prompt if needed
            if (string.IsNullOrEmpty(_systemPrompt))
            {
                _systemPrompt = await GetSystemPromptAsync();
            }

            // Build composite prompt with conversation history
            var compositePrompt = new StringBuilder();

            // System instructions
            if (!string.IsNullOrEmpty(_systemPrompt))
            {
                compositePrompt.AppendLine("System instructions:");
                compositePrompt.AppendLine(_systemPrompt);
                compositePrompt.AppendLine();
            }

            // Current document context
            if (!string.IsNullOrEmpty(currentDocumentPath))
            {
                compositePrompt.AppendLine($"Current document: {currentDocumentPath}");
                compositePrompt.AppendLine();
            }

            // Conversation history
            if (conversationHistory != null && conversationHistory.Count > 0)
            {
                compositePrompt.AppendLine("Previous conversation:");
                foreach (var msgObj in conversationHistory)
                {
                    if (msgObj is ConversationMessage msg)
                    {
                        var role = msg.Role == "model" ? "Assistant" : "User";
                        compositePrompt.AppendLine($"{role}: {msg.Content}");
                    }
                }
                compositePrompt.AppendLine();
            }

            // Current question
            compositePrompt.AppendLine("Current question:");
            compositePrompt.AppendLine(prompt);

            return await ChatAsync(compositePrompt.ToString(), modelId, ct);
        }

        public async Task SetSystemPromptAsync(string systemPrompt)
        {
            await Task.Run(() =>
            {
                using (var scope = _serviceProvider.CreateScope())
                {
                    var session = scope.ServiceProvider.GetRequiredService<IUserSettingsDB>();

                    try
                    {
                        var settingsDal = session.GetDal<Setting>();
                        session.BeginTransaction();

                        var setting = settingsDal.GetList().FirstOrDefault(s => s.Name == SYSTEM_PROMPT_SETTING);
                        if (setting == null)
                        {
                            setting = new Setting
                            {
                                Name = SYSTEM_PROMPT_SETTING,
                                Description = "System prompt for Copilot CLI"
                            };
                        }

                        setting.ValueString = systemPrompt;
                        settingsDal.Save(setting);
                        session.Commit();
                        _systemPrompt = systemPrompt;
                        _logger.LogInformation("Copilot CLI system prompt saved successfully");
                    }
                    catch (Exception ex)
                    {
                        session.Rollback();
                        _logger.LogError(ex, "Error saving Copilot CLI system prompt");
                        throw;
                    }
                }
            });
        }

        public async Task<string> GetSystemPromptAsync()
        {
            return await Task.Run(() =>
            {
                if (!string.IsNullOrEmpty(_systemPrompt))
                    return _systemPrompt;

                try
                {
                    using (var scope = _serviceProvider.CreateScope())
                    {
                        var session = scope.ServiceProvider.GetRequiredService<IUserSettingsDB>();
                        var settingsDal = session.GetDal<Setting>();
                        var setting = settingsDal.GetList().FirstOrDefault(s => s.Name == SYSTEM_PROMPT_SETTING);

                        if (setting != null && !string.IsNullOrEmpty(setting.ValueString))
                        {
                            _systemPrompt = setting.ValueString;
                            return _systemPrompt;
                        }
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error loading Copilot CLI system prompt");
                }

                return @"You are a helpful AI assistant specialized in markdown editing and document management.
You excel at creating well-structured markdown documents, generating summaries, and helping with technical documentation.
Always provide clear, concise, and well-formatted responses using proper markdown syntax when appropriate.";
            });
        }

        public Task<string> GetApiKeyAsync()
        {
            // Copilot CLI uses GitHub OAuth, no API key needed
            return Task.FromResult("not-required");
        }

        public Task SaveApiKeyAsync(string apiKey)
        {
            // No-op: Copilot CLI uses GitHub OAuth
            return Task.CompletedTask;
        }

        public Task<bool> TestApiKeyAsync(string apiKey)
        {
            return Task.FromResult(IsAvailable());
        }

        /// <summary>
        /// Gets the version of the installed Copilot CLI.
        /// </summary>
        public async Task<string> GetVersionAsync()
        {
            try
            {
                var psi = CopilotProcessLauncher.BuildStartInfo("--version");
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;

                using var process = Process.Start(psi);
                if (process == null) return null;

                var output = await process.StandardOutput.ReadToEndAsync();
                process.WaitForExit(AVAILABILITY_CHECK_TIMEOUT_MS);

                return output?.Trim();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting Copilot CLI version");
                return null;
            }
        }

        /// <summary>
        /// Like <see cref="ChatAsync"/> but returns the assistant's message text with
        /// byte-for-byte fidelity. The default text output mode renders markdown for the
        /// terminal (headings lose their <c>#</c>, fenced blocks lose their fences, and
        /// tool-activity traces pollute stdout), which destroys any answer that must be
        /// parsed afterwards. This method runs the CLI with <c>--output-format json</c>
        /// (JSONL) and extracts the raw <c>content</c> of the last <c>assistant.message</c>
        /// event instead.
        /// </summary>
        public async Task<string> ChatRawAsync(string prompt, string modelId = null, CancellationToken ct = default)
        {
            _logger.LogInformation("[CopilotCliProvider.ChatRawAsync] Starting with prompt length: {Length}", prompt?.Length ?? 0);

            if (!IsAvailable())
            {
                throw new InvalidOperationException("Copilot CLI is not available. Make sure it is installed and authenticated.");
            }

            var jsonl = await RunCopilotProcessAsync(prompt, modelId, streaming: false, ct: ct, outputFormatJson: true);

            string lastMessage = null;
            foreach (var line in jsonl.Split('\n'))
            {
                var trimmed = line.Trim();
                if (!trimmed.StartsWith("{")) continue;
                try
                {
                    using var doc = System.Text.Json.JsonDocument.Parse(trimmed);
                    if (doc.RootElement.TryGetProperty("type", out var type)
                        && type.GetString() == "assistant.message"
                        && doc.RootElement.TryGetProperty("data", out var data)
                        && data.TryGetProperty("content", out var content))
                    {
                        var text = content.GetString();
                        if (!string.IsNullOrWhiteSpace(text))
                        {
                            lastMessage = text;
                        }
                    }
                }
                catch (System.Text.Json.JsonException)
                {
                    // Not a JSON line (stray CLI noise) — skip it.
                }
            }

            if (lastMessage == null)
            {
                throw new InvalidOperationException(
                    "Copilot CLI produced no assistant.message event in JSON output — cannot extract the response.");
            }

            return lastMessage;
        }

        #region Private helpers

        /// <summary>
        /// Percorso legacy: ritorna il solo testo e solleva quando l'uscita è non-zero <b>e</b>
        /// stderr non è vuoto. Comportamento invariato per chat, commit message e affini.
        /// </summary>
        private async Task<string> RunCopilotProcessAsync(string prompt, string model, bool streaming, CancellationToken ct, bool outputFormatJson = false, CopilotInvocation invocation = null)
        {
            var run = await RunCopilotProcessCoreAsync(prompt, model, streaming, ct, outputFormatJson, invocation);

            if (run.ExitCode != 0 && !string.IsNullOrWhiteSpace(run.Error))
            {
                _logger.LogError("[CopilotCliProvider] Process exited with code {ExitCode}: {Error}", run.ExitCode, run.Error);
                throw new Exception($"Copilot CLI error (exit code {run.ExitCode}): {run.Error}");
            }

            return run.Text;
        }

        /// <summary>
        /// Esecuzione nuda: restituisce testo, codice d'uscita e stderr <b>senza decidere</b> se
        /// sia un errore. Nessuno stato sull'istanza — il risultato è per-chiamata, come
        /// <see cref="CopilotInvocation"/>: due run concorrenti non possono contaminarsi.
        /// </summary>
        private async Task<CopilotRunResult> RunCopilotProcessCoreAsync(string prompt, string model, bool streaming, CancellationToken ct, bool outputFormatJson = false, CopilotInvocation invocation = null)
        {
            var psi = CreateProcessStartInfo(prompt, model, streaming, outputFormatJson, invocation);
            using var process = new Process { StartInfo = psi };

            process.Start();

            // If prompt is too long, write to stdin
            if (ShouldUseStdin(prompt))
            {
                await WritePromptToStdinAsync(process, prompt);
            }

            var outputTask = process.StandardOutput.ReadToEndAsync();
            var errorTask = process.StandardError.ReadToEndAsync();

            using var registration = ct.Register(() =>
            {
                try { process.Kill(entireProcessTree: true); } catch { }
            });

            var completed = process.WaitForExit(PROCESS_TIMEOUT_MS);
            if (!completed)
            {
                try { process.Kill(entireProcessTree: true); } catch { }
                throw new TimeoutException("Copilot CLI process timed out after 5 minutes");
            }

            var output = await outputTask;
            var error = await errorTask;

            // Con l'uscita JSON l'errore può stare negli eventi su stdout invece che su stderr (vedi SessionErrorOf).
            if (outputFormatJson && string.IsNullOrWhiteSpace(error))
                error = ErrorOf(error, (output ?? string.Empty).Split('\n').Select(SessionErrorOf).Where(m => !string.IsNullOrWhiteSpace(m)));

            return new CopilotRunResult(output, process.ExitCode, error);
        }

        internal ProcessStartInfo CreateProcessStartInfo(string prompt, string model, bool streaming, bool outputFormatJson = false, CopilotInvocation invocation = null)
        {
            var useStdin = ShouldUseStdin(prompt);

            // Build the argument string first; CopilotProcessLauncher.BuildStartInfo will splice it
            // into the right wrapper (direct copilot.exe, cmd.exe /c copilot.cmd, or powershell -File copilot.ps1).
            var args = new StringBuilder();
            // Il prompt va SEMPRE su stdin, mai nella riga di comando (R5 della valutazione del 07/11): là era protetto solo
            // con `"`→`\"`, e un `\` finale o un `\"` nel testo chiudeva le virgolette, così il resto diventava opzioni del
            // CLI (`--allow-all-paths`, `--allow-all-tools`). In più su Windows la riga passa da cmd.exe o PowerShell, che
            // hanno regole loro. Su stdin non c'è niente da proteggere.
            //
            // NIENTE -p: senza quel flag il CLI legge il prompt da stdin ed esce a risposta finita. "-p -" NON vuol dire
            // "leggi da stdin": il CLI prende "-" come testo del prompt (CLI 1.0.82, 04/09/2026). Misurato l'08/11/2026 col
            // CLI 1.0.107: prompt corto da stdin con `--output-format json`, con `--screen-reader --stream off` e con
            // `--session-id` (la seconda chiamata ricorda la prima).
            args.Append("--no-color ");
            if (outputFormatJson)
            {
                // JSONL events on stdout; no --screen-reader (it renders markdown to
                // plain text) and no --stream off (irrelevant for the event stream).
                args.Append("--output-format json ");
            }
            else
            {
                args.Append("--screen-reader ");
            }
            if (invocation?.AllowedTools != null)
            {
                // Il turno di un agente: solo ciò che è permesso per nome; nessun server MCP che non sia di MdExplorer.
                args.Append("--disable-builtin-mcps");
                foreach (var allowed in invocation.AllowedTools)
                    if (IsPermissionName(allowed)) args.Append($" --allow-tool={allowed}");
                foreach (var server in invocation.DisabledMcpServers ?? Array.Empty<string>())
                    if (IsPermissionName(server)) args.Append($" --disable-mcp-server={server}");
            }
            else
                args.Append("--allow-all-tools");
            // ssh/scp & co. sempre vietati: i file delle radici remote passano da MDE Remote, che tiene la codifica.
            foreach (var rule in MdExplorer.Features.Services.AI.CopilotSdk.CopilotSdkPermissionPolicy.DeniedShellRules)
                args.Append($" --deny-tool={rule}");
            // Gli strumenti che il manifesto dell'agente non dichiara: il divieto esplicito prevale
            // su --allow-all-tools. Nomi fissi del nostro vocabolario (shell, write), mai testo libero.
            if (invocation?.DeniedTools != null)
            {
                foreach (var denied in invocation.DeniedTools)
                {
                    if (denied is "shell" or "write")
                        args.Append($" --deny-tool={denied}");
                }
            }
            if (!string.IsNullOrWhiteSpace(model))
            {
                args.Append($" --model {model}");
            }
            if (!streaming && !outputFormatJson)
            {
                args.Append(" --stream off");
            }
            if (!string.IsNullOrWhiteSpace(invocation?.SessionId))
            {
                // Stesso id = stessa conversazione: il CLI ricarica lo scambio precedente.
                // Verificato il 04/09/2026 su 1.0.82 — due invocazioni separate con lo stesso
                // --session-id e la seconda ricorda quel che le aveva detto la prima.
                args.Append($" --session-id {invocation.SessionId}");
            }

            var psi = CopilotProcessLauncher.BuildStartInfo(args.ToString());
            psi.RedirectStandardOutput = true;
            psi.RedirectStandardError = true;
            psi.UseShellExecute = false;
            psi.CreateNoWindow = true;
            psi.StandardOutputEncoding = Encoding.UTF8;
            psi.StandardErrorEncoding = Encoding.UTF8;
            if (useStdin)
            {
                psi.RedirectStandardInput = true;
                // Esplicita, altrimenti su Windows il prompt parte nel code page della
                // console e gli accenti arrivano al CLI come U+FFFD — vedi AiCliEncoding.
                psi.StandardInputEncoding = AiCliEncoding.PromptStdin;
            }

            // Working directory: quella per-chiamata (run degli agenti) vince; in sua assenza,
            // il fallback ambientale per i chiamanti legacy. L'ambiente (RunToken) invece NON
            // ha fallback ambientale — vedi sotto.
            var workingDirectory = invocation?.WorkingDirectory;
            if (string.IsNullOrEmpty(workingDirectory))
                workingDirectory = WorkingDirectory;
            if (!string.IsNullOrEmpty(workingDirectory) && System.IO.Directory.Exists(workingDirectory))
            {
                psi.WorkingDirectory = workingDirectory;
                _logger.LogInformation("[CopilotCliProvider] Working directory set to: {WorkingDir}", workingDirectory);
            }

            // Inietta il RunToken (e le sue claim d'identità) nell'ambiente del figlio. Env preso
            // ESCLUSIVAMENTE dall'invocation per-chiamata: MAI da stato condiviso del provider —
            // è questa l'invariante che rende impossibile lo scambio d'identità tra run concorrenti.
            // psi.Environment è pre-caricato dal padre (UseShellExecute=false): il figlio eredita
            // tutto e noi sovrascriviamo solo queste chiavi. Mai loggato.
            ApplyEnvironmentOverrides(psi.Environment, invocation);

            return psi;
        }

        /// <summary>
        /// Applica gli override d'ambiente di un <see cref="CopilotInvocation"/> al set di
        /// variabili del processo da spawnare. Puro e testabile: l'ambiente proviene SOLO
        /// dall'invocation (mai da stato condiviso), garanzia strutturale dell'isolamento
        /// d'identità tra run concorrenti. Null/vuoto = nessun override.
        /// </summary>
        internal static void ApplyEnvironmentOverrides(IDictionary<string, string> target, CopilotInvocation invocation)
        {
            var overrides = invocation?.EnvironmentOverrides;
            if (target == null || overrides == null) return;
            foreach (var kv in overrides)
            {
                if (string.IsNullOrEmpty(kv.Key)) continue;
                target[kv.Key] = kv.Value ?? string.Empty;
            }
        }

        /// <summary>Sempre, se c'è un prompt: vedi <see cref="CreateProcessStartInfo"/> (R5).</summary>
        private static bool ShouldUseStdin(string prompt) => prompt != null;

        private async Task WritePromptToStdinAsync(Process process, string prompt)
        {
            try
            {
                await process.StandardInput.WriteAsync(prompt);
                process.StandardInput.Close();
            }
            catch (System.IO.IOException ex)
            {
                // "The pipe is being closed": il CLI e' morto prima di leggere il prompt.
                // Da solo quel messaggio non dice nulla a chi lo legge, quindi si aggiunge
                // cio' che serve per capire — se il processo e' uscito e con quale codice.
                var exited = process.HasExited;
                var code = exited ? process.ExitCode.ToString() : "n/d";
                throw new InvalidOperationException(
                    MdExplorer.Features.Services.UiText.Say($"Copilot CLI ha chiuso l'ingresso prima di ricevere il prompt " +
                        $"({prompt?.Length ?? 0} caratteri; processo terminato: {exited}, exit code: {code}). " +
                        "Di solito significa che il CLI ha rifiutato gli argomenti e si e' fermato subito.",
                        $"Copilot CLI closed its input before receiving the prompt " +
                        $"({prompt?.Length ?? 0} characters; process exited: {exited}, exit code: {code}). " +
                        "It usually means the CLI rejected the arguments and stopped right away."), ex);
            }
        }

        private string StripUsageMetrics(string output)
        {
            if (string.IsNullOrEmpty(output)) return output;

            var idx = output.LastIndexOf(USAGE_SEPARATOR, StringComparison.Ordinal);
            return idx >= 0 ? output.Substring(0, idx).TrimEnd() : output.TrimEnd();
        }

        #endregion
    }
}
