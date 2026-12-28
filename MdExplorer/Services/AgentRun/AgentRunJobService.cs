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
using MdExplorer.Abstractions.Models.AI;
using MdExplorer.Abstractions.Services;
using MdExplorer.Features.Agents;
using MdExplorer.Features.Execution;
using MdExplorer.Features.Services.AI;
using MdExplorer.Hubs;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace MdExplorer.Services.AgentRun
{
    /// <summary>
    /// Singleton executor for <c>*.agent.md</c> agents. Fire-and-forget, one run per agent
    /// file; progress is streamed via the <c>agentJobProgress</c> event on MonitorMDHub
    /// (same plumbing the Mark folder job uses).
    /// </summary>
    public class AgentRunJobService : IAgentRunJobService
    {
        private const string ProgressEvent = "agentJobProgress";
        private const int OutputTailChars = 2000;

        private readonly ILogger<AgentRunJobService> _logger;
        private readonly IHubContext<MonitorMDHub> _hubContext;
        private readonly IAgentTurnRunner _turnRunner;
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly AgentRegistry.IAgentRegistryService _agentRegistry;
        private readonly MdExplorer.Features.Agents.IRunTokenStore _tokens;
        private readonly IAgentWorktreeManager _worktree;
        private readonly IAgentWorktreePreference _worktreePreference;
        private readonly IAgentMergeRequestService _mergeRequests;
        private readonly IAgentDeliveryReporter _deliveryReporter;
        private readonly IAgentWakeGuard _wakeGuard;
        private readonly IAgentWorkflowExecutor _workflow;

        private readonly ConcurrentDictionary<string, CancellationTokenSource> _running = new();

        public AgentRunJobService(
            ILogger<AgentRunJobService> logger,
            IHubContext<MonitorMDHub> hubContext,
            IAgentTurnRunner turnRunner,
            IServiceScopeFactory scopeFactory,
            AgentRegistry.IAgentRegistryService agentRegistry,
            MdExplorer.Features.Agents.IRunTokenStore tokens,
            IAgentWorktreeManager worktree,
            IAgentWorktreePreference worktreePreference,
            IAgentMergeRequestService mergeRequests,
            IAgentDeliveryReporter deliveryReporter,
            IAgentWakeGuard wakeGuard,
            IAgentWorkflowExecutor workflow)
        {
            _wakeGuard = wakeGuard;
            _workflow = workflow;
            _worktree = worktree;
            _worktreePreference = worktreePreference;
            _mergeRequests = mergeRequests;
            _deliveryReporter = deliveryReporter;
            _logger = logger;
            _hubContext = hubContext;
            _turnRunner = turnRunner;
            _scopeFactory = scopeFactory;
            _agentRegistry = agentRegistry;
            _tokens = tokens;
        }

        /// <summary>
        /// Costruisce la rubrica dei colleghi (§6): i cittadini <b>trusted</b> del
        /// progetto, escluso l'agente stesso. Fail-soft con warning: la rubrica è
        /// contesto opzionale, un intoppo del registry non deve impedire il run.
        /// </summary>
        private IReadOnlyList<AgentRosterEntry> BuildRoster(string projectPath, string currentAgentFilePath)
        {
            try
            {
                var catalog = _agentRegistry.GetCatalog(projectPath);
                return catalog
                    .Where(e => _wakeGuard.CanBeWrittenTo(projectPath, e))
                    .Where(e => !PathEquals(e.AgentFilePath, currentAgentFilePath))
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
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "[AgentRun] Rubrica non disponibile per {Project}: proseguo senza.", projectPath);
                return null;
            }
        }

        /// <summary>
        /// Il nome con cui firmare i commit del run (§10). Preferisce il nome a2a del
        /// cittadino (identità stabile dalla card); se l'agente non è cittadino, ripiega sul
        /// nome derivato dal file. Fail-soft: un intoppo del registry non deve impedire il run,
        /// si degrada al nome-da-file.
        /// </summary>
        /// <summary>
        /// Il default dell'isolamento per questo progetto. Fail-soft verso il <b>progetto</b>: se
        /// la preferenza non è leggibile, meglio un agente che lavora dove hai sempre visto
        /// lavorare che un run rifiutato per una lettura andata storta.
        /// </summary>
        private bool SafeIsolationDefault(string projectPath)
        {
            try { return _worktreePreference.IsEnabled(projectPath); }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "[AgentRun] preferenza di isolamento non leggibile per '{Path}': lavoro nel progetto.", projectPath);
                return false;
            }
        }

        /// <summary>
        /// Consegna il lavoro di un run isolato: commit firmato dall'agente, branch pubblicato,
        /// richiesta di merge. Senza questo il lavoro resterebbe in un posto che il primo agente
        /// successivo ripulisce con <c>reset --hard</c>.
        /// <para>Fail-soft: un intoppo qui non trasforma un turno riuscito in un fallimento — ma
        /// si vede nel log, non si finge che sia andata.</para>
        /// </summary>
        /// <summary>
        /// L'agente ha finito senza file: chi l'ha lanciato aspetta una consegna che non arriva. Il suo ultimo messaggio va tra le
        /// cose da fare finché non viene aperto; se non ha scritto niente, lo dice MDE (23/12/2026).
        /// </summary>
        private void TellNothingDelivered(AgentRunRequestModel request, string agentName, string lastWords)
        {
            try
            {
                var run = request.RunId.ToString("N");
                if (MarkNothingDelivered(_scopeFactory, run, run)) return;
                _deliveryReporter.ReportNothingDelivered(request.ProjectPath, agentName, run, lastWords);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "[AgentRun] '{Agent}': finito senza consegnare file, ma la posta non lo dice", agentName);
            }
        }

        /// <summary>
        /// L'ultimo messaggio di quel turno alla persona diventa «finito senza consegnare file», legato al lancio. False = il
        /// turno non ha scritto niente.
        /// </summary>
        internal static bool MarkNothingDelivered(IServiceScopeFactory scopes, string run, string launchRun)
        {
            using var scope = scopes.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<IUserSettingsDB>();
            db.Clear();
            db.BeginTransaction();
            try
            {
                var dal = db.GetDal<MdExplorer.Abstractions.Entities.UserDB.AgentMessage>();
                var last = dal.GetList().Where(m => m.RunId == run && m.ToAgent == ConversationHopGuard.UserRecipient)
                    .OrderByDescending(m => m.CreatedAt).ToList().FirstOrDefault();
                if (last != null)
                {
                    last.TriggerSource = MdExplorer.Features.Agents.AgentTexts.NothingDeliveredSource;
                    last.RunId = launchRun;
                    dal.Save(last);
                }
                db.Commit();
                return last != null;
            }
            catch { db.Rollback(); throw; }
        }

        private async Task<(MdExplorer.Abstractions.Entities.UserDB.AgentMergeRequest Request, bool Nothing)> PublishIsolatedWorkAsync(AgentRunRequestModel request, string agentName, CancellationToken ct)
        {
            try
            {
                var attempt = await _worktree.TryCommitAndPushBranchAsync(
                    request.ProjectPath, agentName, $"lavoro di {agentName}", ct);
                if (attempt?.Error != null)
                {
                    // Il lavoro c'è e non è stato pubblicato: lo deve sapere l'umano, non solo il log.
                    _deliveryReporter.ReportNotPublished(request.ProjectPath, agentName, attempt, runId: request.RunId.ToString("N"));
                    return (null, false);
                }
                var pushed = attempt?.Pushed;
                if (pushed == null)
                {
                    // Nessun commit = l'agente non ha toccato niente: è un esito, non un errore.
                    _logger.LogInformation("[AgentRun] '{Agent}': niente da consegnare dal posto di lavoro.", agentName);
                    return (null, true);
                }

                var changed = await _worktree.ChangedFilesAsync(request.ProjectPath, agentName, ct);
                var opened = _mergeRequests.Open(request.ProjectPath, agentName,
                    pushed.Branch, pushed.LocalBranch, pushed.HeadSha, changed, request.RunId.ToString("N"), baseBranch: pushed.Base);

                // La UI si accende: c'è qualcosa da decidere.
                await _hubContext.Clients.All.SendAsync("agentMergeRequested", new
                {
                    projectPath = request.ProjectPath,
                    agentName,
                    branch = pushed.Branch,
                    files = changed.Count,
                    requestId = opened?.Id,
                    runId = request.RunId.ToString("N"),
                }, ct);

                _logger.LogInformation("[AgentRun] '{Agent}': lavoro consegnato su '{Branch}', {N} file.",
                    agentName, pushed.Branch, changed.Count);
                return (opened, false);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex,
                    "[AgentRun] consegna del lavoro isolato di '{Agent}' fallita: il lavoro è sul suo ramo, ma nessuno te l'ha chiesto di approvare.",
                    agentName);
                return (null, false);
            }
        }

        /// <summary>Il nome a2a dell'agente di quel file (quello con cui firma e con cui il workflow lo nomina).</summary>
        public string CitizenName(string projectPath, string agentFilePath) => ResolveGitSignatureName(projectPath, agentFilePath);

        private string ResolveGitSignatureName(string projectPath, string agentFilePath)
        {
            try
            {
                var entry = _agentRegistry.GetCatalog(projectPath)
                    .FirstOrDefault(e => e.IsCitizen && PathEquals(e.AgentFilePath, agentFilePath));
                if (entry != null && !string.IsNullOrWhiteSpace(entry.Name))
                    return entry.Name;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "[AgentRun] Nome a2a non risolvibile per {File}: firmo col nome-da-file.", agentFilePath);
            }
            return AgentGitIdentity.NameFromAgentFile(agentFilePath);
        }

        private static bool PathEquals(string a, string b)
        {
            if (string.IsNullOrEmpty(a) || string.IsNullOrEmpty(b))
                return false;
            try
            {
                return string.Equals(
                    Path.GetFullPath(a).TrimEnd('/', '\\'),
                    Path.GetFullPath(b).TrimEnd('/', '\\'),
                    StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                return string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
            }
        }

        // NOTE: deliberately NOT async — the registry check must run synchronously so the
        // controller can catch the "already running" exception before the request returns.
        public Task RunAsync(AgentRunRequestModel request, CancellationToken ct = default)
        {
            if (request == null) throw new ArgumentNullException(nameof(request));
            if (string.IsNullOrWhiteSpace(request.ProjectPath) || !Directory.Exists(request.ProjectPath))
                throw new ArgumentException($"Project path does not exist: '{request.ProjectPath}'");
            if (string.IsNullOrWhiteSpace(request.AgentFilePath) || !File.Exists(request.AgentFilePath))
                throw new ArgumentException($"Agent file does not exist: '{request.AgentFilePath}'");
            if (string.IsNullOrWhiteSpace(request.PreparedPrompt))
                throw new ArgumentException("Prepared prompt is empty");

            // Un cittadino della città lavora solo sul computer di chi ne risponde, comunque parta: a mano,
            // da uno schedule, da un hook. Un agente senza blocco a2a non è della città: resta lo strumento
            // di chi lo lancia.
            var citizen = _agentRegistry.GetCatalog(request.ProjectPath)
                .FirstOrDefault(e => e.IsCitizen && PathEquals(e.AgentFilePath, request.AgentFilePath));
            var owner = citizen == null ? null : _wakeGuard.Check(request.ProjectPath, citizen.Name);
            if (owner != null && !owner.CanWorkHere)
                throw new InvalidOperationException(owner.Explain(MdExplorer.Features.Services.UiText.Current));

            var key = RunKey(request.AgentFilePath);
            var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            if (!_running.TryAdd(key, cts))
            {
                cts.Dispose();
                throw new InvalidOperationException(
                    $"Agent '{Path.GetFileName(request.AgentFilePath)}' is already running.");
            }

            return RunInternalAsync(request, cts);
        }

        public void Cancel(string agentFilePath)
        {
            if (!string.IsNullOrWhiteSpace(agentFilePath)
                && _running.TryGetValue(RunKey(agentFilePath), out var cts))
            {
                try { cts.Cancel(); }
                catch (ObjectDisposedException) { /* job already finished */ }
            }
        }

        public bool IsRunning(string agentFilePath)
        {
            return !string.IsNullOrWhiteSpace(agentFilePath)
                && _running.ContainsKey(RunKey(agentFilePath));
        }

        private async Task RunInternalAsync(AgentRunRequestModel request, CancellationTokenSource cts)
        {
            var agentName = Path.GetFileName(request.AgentFilePath);
            var logId = InsertLogRow(request);
            try
            {
                _logger.LogInformation(
                    "[AgentRun] STARTED agent='{Agent}' trigger='{Trigger}' runId={RunId}",
                    agentName, request.TriggerSource, request.RunId);

                await SendAsync(request, new
                {
                    runId = request.RunId,
                    scheduleId = request.ScheduleId,
                    agentName,
                    agentFilePath = request.AgentFilePath,
                    triggerSource = request.TriggerSource,
                    phase = "started"
                });

                var unresolved = AgentPromptComposer.FindUnresolvedPlaceholders(request.PreparedPrompt);
                if (unresolved.Count > 0)
                {
                    throw new InvalidOperationException(
                        $"Prompt still contains unresolved placeholders: {string.Join(", ", unresolved)}");
                }

                var agentContent = await File.ReadAllTextAsync(request.AgentFilePath, cts.Token);
                // R8: una scheda scritta male non parte (prima partiva più aperta di come era scritta).
                var cardError = MdExplorer.Features.Agents.AgentCardRules.LaunchError(
                    new MdExplorer.Features.Yaml.YamlAgentCardParser().GetDescriptor(agentContent), agentName, RequiresToolsAndRuntime(request.ProjectPath));
                if (cardError != null)
                    throw new InvalidOperationException(cardError);
                // Rubrica (§6): i colleghi fidati del progetto, escluso sé stesso. Contesto
                // opzionale — il satellite Scheduler NON la inietta (non ha il registry).
                var roster = BuildRoster(request.ProjectPath, request.AgentFilePath);

                // Firma git per-agente (§10) anche per i run schedulati/manuali: l'agente che
                // scrive nel workspace committa con la propria identità, non con quella dell'umano.
                var gitName = ResolveGitSignatureName(request.ProjectPath, request.AgentFilePath);

                var preparedPrompt = request.PreparedPrompt;
                var composedPrompt = AgentPromptComposer.ComposeRunPrompt(agentContent, preparedPrompt, roster);

                // Attraverso il seam provider-agnostico (IAgentTurnRunner): il runner reale
                // (CopilotTurnRunner) verifica la disponibilità e lancia Copilot; una fake lo
                // sostituisce nei test. I run schedulati/manuali non passano un RunToken.
                // Un agente lanciato a mano è un cittadino come gli altri: senza RunToken non
                // potrebbe chiamare un collega, chiedere un intervento su un ambito altrui né
                // leggere la rubrica — tutti i tool della città si autenticano con questo. Prima
                // mancava, e un agente lanciato dalla UI si trovava «RunToken assente o non
                // valido» su ogni tentativo di parlare con qualcuno.
                // gitName arriva dal registry ed E' gia' il nome a2a del cittadino (ripiega sul
                // nome-da-file solo se il catalogo non lo conosce): e' la stessa identita' con
                // cui firma i commit, quindi il token non puo' dire una cosa e la firma un'altra.
                var a2aName = gitName;
                var runToken = _tokens.Mint(new MdExplorer.Features.Agents.RunTokenClaims
                {
                    RunId = request.RunId,
                    AgentName = a2aName,
                    ProjectPath = request.ProjectPath,
                    ConversationId = null,
                });

                // DOVE lavora: la spunta del dialogo decide il singolo lancio, l'impostazione del
                // progetto fa il default. Senza isolamento l'agente scrive sul TUO ramo, nella tua
                // working tree, e il suo lavoro diventa indistinguibile dal tuo.
                var isolate = request.UseWorktree ?? SafeIsolationDefault(request.ProjectPath);
                var workDir = request.ProjectPath;
                if (isolate)
                {
                    // Il lavoro entra nel ramo nuovo scelto nella finestra, o in quello corrente del progetto (F0, 04/12/2026).
                    var target = !string.IsNullOrWhiteSpace(request.BaseBranch) ? request.BaseBranch.Trim()
                        : await _worktree.CurrentBranchAsync(request.ProjectPath, cts.Token)
                          ?? throw new InvalidOperationException(MdExplorer.Features.Services.UiText.Say(
                              "Il progetto non è su un ramo (HEAD staccato): non so in quale ramo portare il lavoro dell'agente. Passa a un ramo e rilancia.",
                              "The project is not on a branch (detached HEAD): I do not know which branch to bring the agent's work into. Switch to a branch and relaunch."));
                    var prep = await _worktree.PrepareForRunAsync(
                        request.ProjectPath, a2aName, request.RunId.ToString("N"), baseBranch: target, ct: cts.Token);
                    if (!prep.Success)
                    {
                        // Non ripiego sul progetto: chi ha chiesto l'isolamento non deve
                        // ritrovarsi l'agente dentro il proprio ramo perché un git è andato storto.
                        _tokens.Revoke(runToken);
                        throw new InvalidOperationException(
                            $"Posto di lavoro non preparabile per '{a2aName}': {prep.Error}");
                    }
                    workDir = prep.WorktreePath;
                    RememberLaunch(request, a2aName, workDir);
                    // Nella copia un percorso assoluto del progetto porta fuori: il motore lo blocca, ed è un altro ramo. Vale anche
                    // per i valori assoluti salvati da prima in bozze e pianificazioni.
                    var relative = AgentPromptPaths.RelativeToProject(request.PreparedPrompt, request.ProjectPath);
                    if (relative != request.PreparedPrompt)
                    {
                        _logger.LogInformation("[AgentRun] '{Agent}': percorsi assoluti del progetto resi relativi alla copia dell'agente.", agentName);
                        composedPrompt = AgentPromptComposer.ComposeRunPrompt(agentContent, relative, roster);
                    }
                }

                var env = new Dictionary<string, string>
                {
                    [MdExplorer.Features.Agents.LlmAgentWaker.EnvRunToken] = runToken,
                    [MdExplorer.Features.Agents.LlmAgentWaker.EnvAgentName] = a2aName ?? string.Empty,
                    [MdExplorer.Features.Agents.LlmAgentWaker.EnvProjectPath] = request.ProjectPath ?? string.Empty,
                };
                foreach (var kv in await _worktree.AgentGitIdentityAsync(request.ProjectPath, gitName, cts.Token))
                    env[kv.Key] = kv.Value;

                // Il motore (sprint 2026-09-29-Motore-LLM-Unico, D3/D12): la scelta della finestra di lancio,
                // altrimenti il runtime: della scheda, altrimenti — lo decide l'esecutore — quello del progetto.
                var (provider, model) = RequestedEngine(request, agentContent);

                AgentTurnResult turn;
                try
                {
                    turn = await _turnRunner.RunTurnAsync(new AgentTurnRequest
                    {
                        RequestedProvider = provider,
                        RequestedModel = model,
                        ComposedPrompt = composedPrompt,
                        AgentName = a2aName,
                        ProjectPath = request.ProjectPath,
                        RunId = request.RunId.ToString("N"),
                        // Solo il cwd cambia: le claim del token e l'ambiente restano sul
                        // progetto vero, altrimenti l'agente parlerebbe a nome di un worktree.
                        WorkingDirectory = workDir,
                        Environment = env,
                        // Il manifesto `tools:` della scheda vale anche per chi è lanciato a mano: prima passava
                        // solo dal dispatcher, e un agente con `tools: [read, search]` eseguiva comandi di shell
                        // se lo lanciavi dalla UI.
                        DeclaredTools = DeclaredToolsOf(agentContent),
                    }, cts.Token);
                }
                finally
                {
                    // Il token vale un run: finito il turno non deve restare spendibile.
                    _tokens.Revoke(runToken);
                    if (isolate) _worktree.ReleaseSlot(workDir);
                }

                // Isolato: il lavoro non può restare in un posto che verrà riciclato. Si committa,
                // si pubblica e si chiede il permesso — lo stesso trattamento di un agente svegliato
                // da un messaggio, perché è la stessa cosa: lavoro di una macchina che aspetta un sì.
                MdExplorer.Abstractions.Entities.UserDB.AgentMergeRequest delivered = null;
                var nothingDelivered = false;
                if (isolate && turn.IsSuccess)
                {
                    (delivered, nothingDelivered) = await PublishIsolatedWorkAsync(request, a2aName, cts.Token);
                    if (nothingDelivered) TellNothingDelivered(request, a2aName, turn.Text);
                }
                try
                {
                    _workflow.OnRunEnded(request.ProjectPath, a2aName, request.RunId.ToString("N"), null, delivered, turn.IsSuccess,
                        turn.IsSuccess ? null : turn.Diagnostic ?? $"turno concluso come {turn.Outcome}");
                }
                catch (Exception ex) { _logger.LogError(ex, "[AgentRun] '{Agent}': registro del giro non aggiornato", a2aName); }

                // Un turno può concludersi male SENZA sollevare (tetto di iterazioni, uscita
                // non-zero): registrarlo come "success" mentirebbe allo storico dell'agente.
                if (turn.Outcome == AgentTurnOutcome.Cancelled)
                {
                    // Fermato a mano dal diario del turno: è un annullamento, come quello chiesto da chi l'ha lanciato.
                    _logger.LogInformation("[AgentRun] CANCELLED agent='{Agent}' runId={RunId}: {Why}", agentName, request.RunId, turn.Diagnostic);
                    CompleteLogRow(logId, request, "cancelled", Tail(turn.Text), null, turn.Engine);
                    await SendAsync(request, new
                    {
                        runId = request.RunId,
                        scheduleId = request.ScheduleId,
                        agentName,
                        agentFilePath = request.AgentFilePath,
                        triggerSource = request.TriggerSource,
                        phase = "cancelled"
                    });
                    return;
                }
                if (!turn.IsSuccess)
                {
                    var why = turn.Diagnostic ?? $"turno concluso come {turn.Outcome}";
                    _logger.LogWarning(
                        "[AgentRun] FAILED agent='{Agent}' runId={RunId} outcome={Outcome}: {Why}",
                        agentName, request.RunId, turn.Outcome, why);
                    CompleteLogRow(logId, request, "error", Tail(turn.Text), why, turn.Engine);
                    _deliveryReporter.ReportRunFailed(request.ProjectPath, a2aName, request.RunId.ToString("N"), why);
                    await SendAsync(request, new
                    {
                        projectPath = request.ProjectPath,
                        fromAgent = a2aName,
                        runId = request.RunId,
                        scheduleId = request.ScheduleId,
                        agentName,
                        agentFilePath = request.AgentFilePath,
                        triggerSource = request.TriggerSource,
                        phase = "error",
                        error = why
                    });
                    return;
                }

                var output = turn.Text;

                _logger.LogInformation(
                    "[AgentRun] COMPLETED agent='{Agent}' runId={RunId} outputChars={Chars}",
                    agentName, request.RunId, output?.Length ?? 0);

                CompleteLogRow(logId, request, "success", Tail(output), null, turn.Engine);
                await SendAsync(request, new
                {
                    runId = request.RunId,
                    scheduleId = request.ScheduleId,
                    agentName,
                    agentFilePath = request.AgentFilePath,
                    triggerSource = request.TriggerSource,
                    phase = "completed",
                    outputTail = Tail(output),
                    // Ha anche consegnato un lavoro da rivedere: l'avviso della consegna dice già tutto, quello di fine turno lo coprirebbe.
                    deliveredRequestId = delivered?.Id,
                    projectPath = request.ProjectPath,
                    fromAgent = a2aName,
                    nothingDelivered
                });
            }
            catch (OperationCanceledException)
            {
                _logger.LogInformation("[AgentRun] CANCELLED agent='{Agent}' runId={RunId}", agentName, request.RunId);
                CompleteLogRow(logId, request, "cancelled", null, null);
                await SendAsync(request, new
                {
                    runId = request.RunId,
                    scheduleId = request.ScheduleId,
                    agentName,
                    agentFilePath = request.AgentFilePath,
                    triggerSource = request.TriggerSource,
                    phase = "cancelled"
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "[AgentRun] FAILED agent='{Agent}' runId={RunId}", agentName, request.RunId);
                CompleteLogRow(logId, request, ex is TimeoutException ? "timeout" : "error", null, ex.Message);
                var name = ResolveGitSignatureName(request.ProjectPath, request.AgentFilePath);
                _deliveryReporter.ReportRunFailed(request.ProjectPath, name, request.RunId.ToString("N"), ex.Message);
                await SendAsync(request, new
                {
                    projectPath = request.ProjectPath,
                    fromAgent = name,
                    runId = request.RunId,
                    scheduleId = request.ScheduleId,
                    agentName,
                    agentFilePath = request.AgentFilePath,
                    triggerSource = request.TriggerSource,
                    phase = "failed",
                    error = ex.Message
                });
            }
            finally
            {
                _running.TryRemove(RunKey(request.AgentFilePath), out _);
                cts.Dispose();
            }
        }

        /// <summary>
        /// Inserts the "running" row for this run and returns its generated Id.
        /// The Id is NOT set to RunId: the mapping uses GuidComb, and a pre-assigned Id
        /// makes NHibernate treat the entity as detached → UPDATE on a missing row →
        /// StaleObjectStateException. IUserSettingsDB is a shared NHibernate session —
        /// even in background work it must be resolved from a short-lived scope and used
        /// inside an explicit transaction (see MarkFolderJobService pattern).
        /// Log failures are non-fatal: the run itself matters more than its bookkeeping.
        /// </summary>
        /// <summary>
        /// Con che cosa parte l'agente nella sua copia: serve a «Riesegui l'agente». Se non si salva il lancio va avanti lo stesso,
        /// e la riesecuzione dirà che questo lancio non è stato ricordato.
        /// </summary>
        private void RememberLaunch(AgentRunRequestModel request, string agentName, string copyPath)
        {
            try
            {
                var cardInCopy = Path.Combine(copyPath, Path.GetRelativePath(request.ProjectPath, request.AgentFilePath));
                var values = (request.ParameterValues ?? new Dictionary<string, string>())
                    .ToDictionary(kv => kv.Key, kv => AgentPromptPaths.RelativeToProject(kv.Value, request.ProjectPath));
                using var scope = _scopeFactory.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<IUserSettingsDB>();
                db.BeginTransaction();
                try
                {
                    db.GetDal<MdExplorer.Abstractions.Entities.UserDB.AgentLaunch>().Save(new MdExplorer.Abstractions.Entities.UserDB.AgentLaunch
                    {
                        RunId = request.RunId.ToString("N"),
                        ProjectPath = request.ProjectPath,
                        AgentName = agentName,
                        AgentFilePath = request.AgentFilePath,
                        Prompt = AgentPromptPaths.RelativeToProject(request.PromptTemplate ?? request.PreparedPrompt, request.ProjectPath),
                        ParameterValuesJson = System.Text.Json.JsonSerializer.Serialize(values),
                        CopyPrompt = File.Exists(cardInCopy) ? AgentPromptComposer.ExtractPromptTemplate(File.ReadAllText(cardInCopy)) : null,
                        Engine = string.IsNullOrWhiteSpace(request.Engine) ? null : request.Engine.Trim(),
                        Model = string.IsNullOrWhiteSpace(request.Model) ? null : request.Model.Trim(),
                        StartedAt = DateTime.UtcNow,
                    });
                    db.Commit();
                }
                catch { db.Rollback(); throw; }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "[AgentRun] '{Agent}': lancio non ricordato, non si potrà rieseguire nella sua copia", agentName);
            }
        }

        private Guid? InsertLogRow(AgentRunRequestModel request)
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var db = scope.ServiceProvider.GetService<IUserSettingsDB>();
                if (db == null) return null;
                db.BeginTransaction();
                var row = new AgentExecutionLog
                {
                    ScheduleId = request.ScheduleId,
                    ProjectPath = request.ProjectPath,
                    AgentFilePath = request.AgentFilePath,
                    TriggerSource = request.TriggerSource,
                    ExecutedBy = "service",
                    StartedAt = DateTime.UtcNow,
                    Status = "running"
                };
                db.GetDal<AgentExecutionLog>().Save(row);
                db.Commit();
                return row.Id;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "[AgentRun] Could not insert execution log row (non-fatal)");
                return null;
            }
        }

        /// <summary>
        /// The engine asked for the run: the launch dialog's choice (D12: the user's choice wins), otherwise the card's
        /// <c>runtime:</c>. Empty = the project's, resolved by the turn runner.
        /// </summary>
        /// <summary>
        /// Il manifesto <c>tools:</c> che il motore deve far rispettare. Un cittadino (blocco <c>a2a:</c>) senza
        /// <c>tools:</c> è in sola lettura, come per i risvegli da messaggio; un agente senza manifesto e non
        /// cittadino (<c>null</c>) gira come prima: il limite vale per chi ha una dichiarazione da far rispettare.
        /// </summary>
        /// <summary>L'impostazione del progetto <c>agentCards.requireToolsAndRuntime</c> (R8): spenta se non c'è.</summary>
        private bool RequiresToolsAndRuntime(string projectPath)
        {
            using var scope = _scopeFactory.CreateScope();
            return scope.ServiceProvider.GetService<MdExplorer.Services.IProjectMetadataService>()?.GetAgentCards(projectPath)?.RequireToolsAndRuntime == true;
        }

        public static IReadOnlyList<string> DeclaredToolsOf(string agentContent)
        {
            var parsed = new MdExplorer.Features.Yaml.YamlAgentCardParser().GetDescriptor(agentContent);
            if (parsed.Tools != null) return parsed.Tools.ToList();
            return parsed.IsCitizen ? new List<string>() : null;
        }

        public static (string Provider, string Model) RequestedEngine(AgentRunRequestModel request, string agentContent)
        {
            if (!string.IsNullOrWhiteSpace(request.Engine))
                return (request.Engine.Trim(), string.IsNullOrWhiteSpace(request.Model) ? null : request.Model.Trim());
            var runtime = new MdExplorer.Features.Yaml.YamlAgentCardParser().GetDescriptor(agentContent).Runtime;
            return (runtime?.Provider, runtime?.Model);
        }

        private void CompleteLogRow(Guid? logId, AgentRunRequestModel request, string status, string outputSummary, string error, string engine = null)
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var db = scope.ServiceProvider.GetService<IUserSettingsDB>();
                if (db == null) return;

                db.BeginTransaction();
                var logDal = db.GetDal<AgentExecutionLog>();
                var row = logId.HasValue ? logDal.GetList().FirstOrDefault(l => l.Id == logId.Value) : null;
                if (row != null)
                {
                    row.FinishedAt = DateTime.UtcNow;
                    row.Status = status;
                    row.OutputSummary = outputSummary;
                    row.Error = error;
                    row.Engine = engine;
                    logDal.Save(row);
                }

                if (request.ScheduleId.HasValue)
                {
                    var scheduleDal = db.GetDal<AgentSchedule>();
                    var schedule = scheduleDal.GetList().FirstOrDefault(s => s.Id == request.ScheduleId.Value);
                    if (schedule != null)
                    {
                        schedule.LastRunAt = DateTime.UtcNow;
                        schedule.LastRunStatus = status;
                        schedule.LastRunError = error;
                        schedule.UpdatedAt = DateTime.UtcNow;
                        scheduleDal.Save(schedule);
                    }
                }
                db.Commit();
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "[AgentRun] Could not update execution log row (non-fatal)");
            }
        }

        private static string RunKey(string agentFilePath)
        {
            return Path.GetFullPath(agentFilePath).ToLowerInvariant();
        }

        private static string Tail(string text)
        {
            if (string.IsNullOrEmpty(text)) return text;
            return text.Length <= OutputTailChars ? text : text.Substring(text.Length - OutputTailChars);
        }

        private async Task SendAsync(AgentRunRequestModel request, object payload)
        {
            try
            {
                // Always broadcast: scheduled/hook runs have no originating connection, and
                // for manual runs every open window should see the outcome toast. Clients
                // that care about a specific run filter by runId.
                await _hubContext.Clients.All.SendAsync(ProgressEvent, payload);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "[AgentRun] SignalR send failed");
            }
        }
    }
}
