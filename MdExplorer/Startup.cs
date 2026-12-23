using MdExplorer.Hubs;
using MdExplorer.Service.Models;
using Microsoft.AspNetCore.DataProtection;
using Ad.Tools.Dal;
using Ad.Tools.Dal.Concrete;
using MDExplorer.DataAccess.Mapping;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using MdExplorer.Features;
using MdExplorer.Service;
using MdExplorer.Abstractions.DB;
using MdExplorer.DataAccess.Engine;
using MdExplorer.Features.Utilities;
using System.Linq;
using MdExplorer.Abstractions.Interfaces;
using MdExplorer.Abstractions.Models;
using Ad.Tools.FluentMigrator.Interfaces;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using MdExplorer.Services.Git;
using System.Text;
using MdExplorer.Features.Services;
using MdExplorer.Features.Services.AI;
using MdExplorer.Service.Services;
using MdExplorer.Abstractions.Services;
using System.Reflection;

namespace MdExplorer
{
    public class Startup
    {
        public static string[] Args;



        public IConfiguration _Configuration { get; }

        public Startup(IConfiguration configuration)
        {
            _Configuration = configuration;
        }

        // This method gets called by the runtime. Use this method to add services to the container.
        public void ConfigureServices(IServiceCollection services)
        {
            services.AddServiceFeatures();
            services.Configure<MdExplorerAppSettings>(_Configuration.GetSection(MdExplorerAppSettings.MdExplorer));
            string pathFromParameter = Args.Count() > 0 ? Path.GetDirectoryName(Args[0]) : null;
            ProjectsManager.SetProjectInitialization(services, pathFromParameter);

            services.AddMDExplorerCommands();

            // Add FoldersIgnoreService
            services.AddSingleton<FoldersIgnoreService>();

            // Project-level metadata stored in .development.yml (shared across users)
            services.AddSingleton<Services.IProjectMetadataService, Services.ProjectMetadataService>();
            services.AddSingleton<Services.IProjectOwnershipService, Services.ProjectOwnershipService>();
            // La stessa tabella per la libreria (il diagramma del workflow disegna i ruoli).
            services.AddSingleton<MdExplorer.Features.Agents.IOwnershipSource>(sp => sp.GetRequiredService<Services.IProjectOwnershipService>());

            // Git authors discovery for MdE Team participants
            services.AddSingleton<Services.Git.IGitAuthorsService, Services.Git.GitAuthorsService>();

            // Add ServerCache for command factories
            services.AddSingleton<IServerCache, ServerCache>();

            // Add DatabaseManager for multi-client support
            services.AddSingleton<Services.DatabaseManager.IDatabaseManager, Services.DatabaseManager.DatabaseManager>();

            // Add FileSystemWatcherManager for multi-client support
            services.AddSingleton<Services.FileSystemWatcherManager.IFileSystemWatcherManager, Services.FileSystemWatcherManager.FileSystemWatcherManager>();

            // Pipeline asincrona di indicizzazione (vedi docs-internal/md-tree-evolution2/passo-async-indexing.md)
            services.AddSingleton<Services.IndexingPipeline.IIndexingPipelineService, Services.IndexingPipeline.IndexingPipelineService>();

            // Pipeline SEPARATA per i file di testo non-markdown (additiva, spegnibile per progetto).
            // Gira dopo la pipeline markdown per non rubarle I/O; scrive solo su TextFile + FTS text side-car.
            services.AddSingleton<Services.IndexingPipeline.ITextIndexingService, Services.IndexingPipeline.TextIndexingService>();

            // Mark folder-summarizer job (azione ibrida algoritmo + LLM evocata da Mark)
            services.AddSingleton<Services.MarkActions.IMarkFolderJobService, Services.MarkActions.MarkFolderJobService>();
            services.AddSingleton<Services.MarkActions.IDocumentTidyJobService, Services.MarkActions.DocumentTidyJobService>();
            services.AddSingleton<Services.LlmSessions.OneShotReadOnlySession>();
            services.AddSingleton<Services.MarkDiagram.MarkDiagramSessions>();
            services.AddSingleton<Services.MarkDiagram.MarkAgentBriefings>();
            services.AddSingleton<Services.AI.PreparedPrompts>();
            services.AddSingleton<Services.MarkDiagram.IMarkDiagramExplainService, Services.MarkDiagram.MarkDiagramExplainService>();
            services.AddScoped<Services.MarkDiagram.MarkPointPromptService>();

            // Esecuzione headless degli agenti *.agent.md (lancio manuale, schedule, hook)
            // Dove lavora un agente: sul computer di chi risponde del suo output (AgentOwnerRule).
            services.AddSingleton<Services.AgentRun.IAgentWakeGuard, Services.AgentRun.AgentWakeGuard>();
            services.AddSingleton<Services.AgentRun.IAgentLaunchCheck, Services.AgentRun.AgentLaunchCheck>();
            services.AddSingleton<Services.AgentRun.IAgentOwnershipDesk, Services.AgentRun.AgentOwnershipDesk>();
            services.AddSingleton<Services.AgentRun.IAgentMessageForwarder, Services.AgentRun.AgentMessageForwarder>();
            services.AddSingleton<Services.AgentRun.IAgentRunJobService, Services.AgentRun.AgentRunJobService>();
            // Hook a eventi delle schedule agenti (commit via FSW su .git/logs/HEAD,
            // apertura progetto). I trigger cron appartengono SOLO al satellite scheduler.
            services.AddSingleton<Services.AgentRun.IAgentScheduleEventService, Services.AgentRun.AgentScheduleEventService>();
            services.AddSingleton<MdExplorer.Abstractions.Services.IProjectOpenedEventHandler>(
                sp => (Services.AgentRun.AgentScheduleEventService)sp.GetRequiredService<Services.AgentRun.IAgentScheduleEventService>());

            // Registry dei cittadini della città degli agenti (§6 Agent-Harness-A2A):
            // le "Pagine Gialle" del progetto. Singleton + fan-out project-open per
            // (ri)scansionare i .agent.md e riconciliare AgentIdentity.
            services.AddSingleton<Services.AgentRegistry.IAgentRegistryService, Services.AgentRegistry.AgentRegistryService>();
            services.AddSingleton<MdExplorer.Abstractions.Services.IProjectOpenedEventHandler>(
                sp => (Services.AgentRegistry.AgentRegistryService)sp.GetRequiredService<Services.AgentRegistry.IAgentRegistryService>());

            // Mailbox + dispatcher della città degli agenti (§8): unico punto di accodamento
            // (guardrail hop/dedup) e consegna at-least-once dei messaggi (hosted service).
            services.AddSingleton<Services.AgentRun.IAgentMailbox, Services.AgentRun.AgentMailbox>();
            services.AddSingleton<Services.AgentRun.IAgentDeliveryReporter, Services.AgentRun.AgentDeliveryReporter>();
            services.AddSingleton<Services.AgentRun.IAgentApprovalNotifier, Services.AgentRun.AgentApprovalNotifier>();
            // Lo schedulatore del workflow (S3): con un workflow attivo fa partire i passi, scrive il registro dei giri.
            services.AddSingleton<Services.AgentRun.IRoundStore, Services.AgentRun.RoundStore>();
            services.AddSingleton<Services.AgentRun.IBranchLineage, Services.AgentRun.BranchLineageService>();
            services.AddSingleton<Services.AgentRun.IBranchFamilyService, Services.AgentRun.BranchFamilyService>();
            services.AddSingleton<Services.AgentRun.IWorkflowBell, Services.AgentRun.WorkflowBell>();
            services.AddSingleton<Services.AgentRun.IAgentDeliveryShare, Services.AgentRun.AgentDeliveryShare>();
            services.AddSingleton<Services.AgentRun.IWorkflowRolesSectionService, Services.AgentRun.WorkflowRolesSectionService>();
            services.AddSingleton<Services.AgentRun.WorkflowPoller>();
            services.AddSingleton<Services.AgentRun.IWorkflowPoller>(sp => sp.GetRequiredService<Services.AgentRun.WorkflowPoller>());
            services.AddHostedService(sp => sp.GetRequiredService<Services.AgentRun.WorkflowPoller>());
            services.AddSingleton<Services.AgentRun.IAgentWorkflowExecutor, Services.AgentRun.AgentWorkflowExecutor>();
            services.AddScoped<Services.Templates.IProjectTemplateCreator, Services.Templates.ProjectTemplateCreator>();
            services.AddScoped<Services.Templates.ITemplateChecker, Services.Templates.TemplateChecker>();
            services.AddScoped<Services.Templates.ITemplateShowcase, Services.Templates.TemplateShowcase>();
            services.AddScoped<Services.Templates.IProjectTemplateUpdates, Services.Templates.ProjectTemplateCreator>();
            services.AddScoped<Services.Templates.IProjectTemplateTheory, Services.Templates.ProjectTemplateCreator>();
            services.AddScoped<Services.Templates.IProjectAgentCity, Services.Templates.ProjectTemplateCreator>();
            // Cancello del run LLM (§12.5): tetto istanze Copilot concorrenti → coda differita
            // (deferred:resources) invece di saturare la macchina. Capacità per-installazione.
            // Il tetto dei run insieme non e' piu' un numero suo: sono i posti di lavoro del
            // progetto. Una manopola sola per una domanda sola.
            services.AddSingleton<Services.AgentRun.IAgentRunGate, Services.AgentRun.CopilotResourceGate>();
            // Politica di disponibilità (§12.5): manutenzione (git) / pausa utente (UserDB) →
            // deferred:maintenance / deferred:user, valutata prima del tetto risorse.
            services.AddSingleton<Services.AgentRun.IAgentAvailabilityPolicy, Services.AgentRun.AgentAvailabilityPolicy>();
            // Isolamento d'esecuzione per-agente (Fase 7c): worktree git persistente per agente,
            // opt-in via agentCity.useAgentWorktrees. Il reaper pota i worktree orfani.
            // Sessione d'intervento manuale sul worktree: apre/chiude, mette in coda l'agente
            // e — su annullamento — rimette il lavoro in coda invece di perderlo.
            // Popola i submodule all'APERTURA del progetto, non solo su clone e pull: chi apre
            // una cartella clonata da fuori MdExplorer non li vedeva popolare mai.
            services.AddSingleton<Services.Git.IProjectSubmoduleInitializer, Services.Git.ProjectSubmoduleInitializer>();
            services.AddSingleton<MdExplorer.Abstractions.Services.IProjectOpenedEventHandler>(
                sp => (Services.Git.ProjectSubmoduleInitializer)sp.GetRequiredService<Services.Git.IProjectSubmoduleInitializer>());

            // git di sistema: worktree, submodule e diff testuali, che LibGit2Sharp non copre.
            services.AddSingleton<Services.Git.INativeGitRunner, Services.Git.NativeGitRunner>();
            // Sprint «File di sistema di MDE», S2: commit (e push sicuro) dei file di MDE appena li scrive.
            services.AddSingleton<Services.DevelopmentConfigNotices>();
            services.AddSingleton<Services.Git.MdeAutoCommit>();
            services.AddHostedService(sp => sp.GetRequiredService<Services.Git.MdeAutoCommit>());

            // Rimette i submodule sul loro ramo dopo un aggiornamento. Condiviso fra il pull/clone
            // e l'apertura del progetto: chi apre una cartella clonata da fuori li trovava
            // popolati ma con HEAD staccato, quindi inservibili per committare.
            services.AddSingleton<Services.Git.ISubmoduleBranchAttacher, Services.Git.SubmoduleBranchAttacher>();
            // Il flusso di lavoro git per repository: i controlli (cosa si puo' fare qui e perche' no),
            // l'esito dell'ultima interrogazione dei remoti, l'allineamento dei submodule che non
            // torna mai indietro da solo, e le azioni per riga.
            services.AddSingleton<Services.Git.IRepoWorkflowGuard, Services.Git.RepoWorkflowGuard>();
            services.AddSingleton<Services.Git.IRepoRemoteState, Services.Git.RepoRemoteState>();
            services.AddScoped<Services.Git.ISubmoduleAligner, Services.Git.SubmoduleAligner>();
            services.AddScoped<Services.Git.IRepoSyncService, Services.Git.RepoSyncService>();
            // La vista delle differenze del tab: interroga git, non il FileSystemWatcher.
            services.AddSingleton<Services.AgentRun.IWorkingChangesService, Services.AgentRun.WorkingChangesService>();
            // Scoped e non singleton: dipende da IModernGitService, che e' scoped (le credenziali
            // si risolvono per richiesta).
            services.AddScoped<Services.Git.ISafePushService, Services.Git.SafePushService>();
            services.AddSingleton<Services.AgentRun.IAgentWorktreeHoldService, Services.AgentRun.AgentWorktreeHoldService>();
            services.AddSingleton<Services.AgentRun.IAgentWorktreeManager, Services.AgentRun.AgentWorktreeManager>();
            // Isolamento worktree: scelta della MACCHINA (UserDB), non della squadra (git).
            services.AddSingleton<Services.AgentRun.IAgentWorktreePreference, Services.AgentRun.AgentWorktreePreference>();
            // Salute di Java (12/10/2026): all'avvio, in sfondo, dopo che il server è in ascolto; avvisi nella pagina dei progetti.
            services.AddSingleton<Services.Java.StartupNotices>();
            // «Invia diagnostica» (sprint 2026-11-06): i log dell'ultimo giorno, oscurati.
            // Processore e memoria dei processi di MDE, e i blocchi che la finestra segnala: nel registro e nel pacchetto.
            services.AddSingleton<Services.Diagnostics.ResourceMonitor>();
            services.AddHostedService(sp => sp.GetRequiredService<Services.Diagnostics.ResourceMonitor>());
            services.AddSingleton(sp => new Services.Diagnostics.DiagnosticsPackageService(
                Program.LogDirectory, Services.Diagnostics.DiagnosticsPackageService.DefaultElectronUserData(),
                Services.Diagnostics.DiagnosticsPackageService.CurrentContext,
                sp.GetRequiredService<Services.Diagnostics.ResourceMonitor>().SnapshotJson));
            services.AddSingleton<Services.Java.JavaHealthService>();
            // «Installa adesso» di «Che cosa installare» (winget, solo Windows): singleton, le installazioni in corso vivono qui.
            services.AddSingleton<MdExplorer.Features.Services.SetupGuide.WingetInstaller>();
            services.AddHostedService(sp => sp.GetRequiredService<Services.Java.JavaHealthService>());
            services.AddHostedService<Services.AgentRun.AgentWorktreeReaper>();
            // Gate del push umano per il codice (Fase 7e): un agente tocca il submodule → awareness
            // + dispatch differito finché l'umano non committa (release token = sha del submodule).
            services.AddSingleton<Services.AgentRun.ISubmoduleGateService, Services.AgentRun.SubmoduleGateService>();
            // Cancello meccanico del merge dei deliverable-doc (Fase 7g): default auto-approva;
            // un client CI o un agente-revisore rimpiazza questo seam senza toccare il dispatcher.
            services.AddSingleton<Services.AgentRun.IDeliverableMergeGate, Services.AgentRun.AutoApproveMergeGate>();
            // Il "si" del gate non fonde piu': apre una richiesta che decide l'umano.
            services.AddSingleton<Services.AgentRun.IAgentMergeRequestService, Services.AgentRun.AgentMergeRequestService>();
            // Singleton risolvibile: il rilancio nella copia (AgentWorkspaceController) usa lo stesso dispatcher.
            services.AddSingleton<Services.AgentRun.AgentMessageDispatcher>();
            services.AddHostedService(sp => sp.GetRequiredService<Services.AgentRun.AgentMessageDispatcher>());
            // Avviso di lavoro non processato (17/10/2026): richieste a un altro computer senza esito da 24 ore.
            services.AddSingleton<Services.AgentRun.OverdueWorkWatcher>();
            services.AddSingleton<Services.AgentRun.IOverdueWorkWatcher>(sp => sp.GetRequiredService<Services.AgentRun.OverdueWorkWatcher>());
            services.AddHostedService(sp => sp.GetRequiredService<Services.AgentRun.OverdueWorkWatcher>());

            // Memoria semantica degli agenti (Fase 5b, §11): assert/query su Fuseki, grafo
            // per-agente forzato server-side. Braccio verso Fuseki (il controller fa l'enforcement).
            services.AddSingleton<Services.AgentMemory.IAgentMemoryService, Services.AgentMemory.AgentMemoryService>();
            services.AddSingleton<Services.AgentMemory.IFusekiConnectionResolver, Services.AgentMemory.FusekiConnectionResolver>();
            // Consolidamento (Fase 7f): gesto umano che promuove i fatti durevoli nel .agent.md e
            // decade il resto (promozione + decadimento in un solo atto per-conversazione).
            services.AddSingleton<Services.AgentMemory.IMemoryConsolidationService, Services.AgentMemory.MemoryConsolidationService>();
            // L'unico Fuseki del servizio (D19): jar nel pacchetto, avviato alla prima richiesta
            // (grafo del codice o memoria degli agenti), fermato con il servizio.
            services.AddSingleton(new Features.Services.Fuseki.ManagedFusekiOptions
            {
                DataDirectory = System.IO.Path.Combine(Utilities.CrossPlatformPath.GetMdExplorerDataDirectory(), "fuseki-data"),
            });
            services.AddSingleton<Features.Services.Fuseki.IFusekiProcessManager, Features.Services.Fuseki.FusekiProcessManager>();

            // Federazione (Fase 6b): assemblaggio annuncio cifrato + presidio lato Service.
            // Il FederationRelayService è DORMIENTE finché nessun progetto abilita la città;
            // il collegamento reale al relay è un seam rimandato (nessuna connessione oggi).
            // Indirizzo relay + API key PER PROGETTO (UserDB, chiave cifrata): la chiave non sta in
            // git — a differenza del room secret — perché apre il relay intero, non una sola stanza.
            // Data Protection con chiavi persistite nella cartella dati di MDE: DEVE sopravvivere
            // ai riavvii, altrimenti le API key salvate diventerebbero indecifrabili. Nome
            // applicazione fissato per non dipendere dal nome dell'eseguibile.
            services.AddDataProtection()
                .SetApplicationName("MdExplorer")
                .PersistKeysToFileSystem(new System.IO.DirectoryInfo(
                    System.IO.Path.Combine(Utilities.CrossPlatformPath.GetAppDataPath(), "dataprotection-keys")));
            services.AddSingleton<Services.Federation.IRelayKeyProtector, Services.Federation.RelayKeyProtector>();
            services.AddSingleton<Services.Federation.IProjectRelaySettingsService, Services.Federation.ProjectRelaySettingsService>();
            services.AddSingleton<Services.Federation.IFederationPresenceService, Services.Federation.FederationPresenceService>();
            services.AddSingleton<Services.Federation.IHeadlessProjectActivator, Services.Federation.HeadlessProjectActivator>();
            // Seam identità-padrone (test impersonazione): unico punto che risolve email→ownerId,
            // con override impersonato per-progetto (solo in modalità test). Default = git email reale.
            services.AddSingleton<Services.Federation.IEffectiveOwnerIdentity, Services.Federation.EffectiveOwnerIdentity>();
            services.AddSingleton<Services.Federation.IFederatedRequestReceiver, Services.Federation.FederatedRequestReceiver>();
            services.AddSingleton<Services.Federation.IFederatedResultReceiver, Services.Federation.FederatedResultReceiver>();
            services.AddSingleton<Services.Federation.FederationRelayService>();
            services.AddSingleton<Services.Federation.IFederationState>(sp => sp.GetRequiredService<Services.Federation.FederationRelayService>());
            services.AddSingleton<Services.Federation.IFederationSender>(sp => sp.GetRequiredService<Services.Federation.FederationRelayService>());
            services.AddHostedService(sp => sp.GetRequiredService<Services.Federation.FederationRelayService>());

            // RunToken store (R2, §10): identità del mittente per i messaggi in uscita.
            // Il token è generato al risveglio e passato nell'ambiente del processo agente.
            services.AddSingleton<MdExplorer.Features.Agents.IRunTokenStore, MdExplorer.Features.Agents.RunTokenStore>();

            // Seam provider-agnostico del run LLM headless (§7) + risveglio da messaggio (R1+R2):
            // il runner reale lancia Copilot; il waker conia il RunToken, compone il prompt di
            // risveglio (messaggio come DATO fra delimitatori) e revoca il token a fine run.
            // Sprint 2026-09-29-Motore-LLM-Unico, F5: the engine of an agent's turn is the card's or the dialog's,
            // otherwise the project's; one runner per engine, chosen by EngineTurnRunner.
            services.AddSingleton<Services.AgentRun.CopilotTurnRunner>();
            services.AddSingleton<Services.AgentRun.ClaudeCodeTurnRunner>();
            services.AddSingleton<Services.AgentRun.OpenCodeTurnRunner>();
            services.AddSingleton<Services.AgentRun.CodexTurnRunner>();
            services.AddSingleton<MdExplorer.Features.Agents.IAgentTurnRunner, Services.AgentRun.EngineTurnRunner>();
            // Who is working right now: every turn passes through EngineTurnRunner, which records it here, and
            // the broadcaster tells the open windows (the toolbar's «agents at work» indicator).
            services.AddSingleton<MdExplorer.Features.Agents.IAgentActivityBoard, MdExplorer.Features.Agents.AgentActivityBoard>();
            services.AddHostedService<Services.AgentRun.AgentActivityBroadcaster>();
            // Il diario dei turni: che cosa scrive, pensa e usa un agente mentre lavora, e dopo. Sta fra i dati dell'utente
            // (non nel progetto: non va in git) e lo legge il pannello che si apre dall'indicatore «agenti al lavoro».
            services.AddSingleton<MdExplorer.Features.Agents.IAgentTurnDiary>(_ => new MdExplorer.Features.Agents.AgentTurnDiary(
                Path.Combine(MdExplorer.Utilities.CrossPlatformPath.GetMdExplorerDataDirectory(), "agent-turns")));
            services.AddHostedService<Services.AgentRun.AgentTurnDiaryBroadcaster>();
            // Le chat di MarkAgent, intere: un file JSONL per chat fra i dati dell'utente (non nel progetto: non va in git).
            // Nel DB utente resta solo la riga della cronologia (ChatThread). Sprint 2026-11-24-Chat-Memorizzate.
            services.AddSingleton<MdExplorer.Features.Services.AI.ChatHistory.IChatFileStore>(_ => new MdExplorer.Features.Services.AI.ChatHistory.ChatFileStore(
                Path.Combine(MdExplorer.Utilities.CrossPlatformPath.GetMdExplorerDataDirectory(), "chats")));
            services.AddSingleton<Services.ChatHistory.ChatHistoryRecorder>();
            // I file delle radici cambiati da MarkAgent, con il loro originale per la revisione (sprint 2026-11-27-Modifiche-Da-Approvare).
            services.AddSingleton(_ => new MdExplorer.Features.Services.RootChanges.RootChangeStore(
                Path.Combine(MdExplorer.Utilities.CrossPlatformPath.GetMdExplorerDataDirectory(), "root-changes")));
            services.AddSingleton<Services.RootChanges.RootChangeGate>();
            services.AddScoped<Services.RootChanges.RootChangeReview>();
            // «Impara da questa attività»: il prompt per il motore del tab e la lettura della risposta (skill che migliorano).
            services.AddSingleton<Services.SkillLearning.SkillLearningService>();
            // Ponte verso il nostro stesso server MCP: i tool della citta' arrivano da li',
            // filtrati dal catalogo (manifesto tools: x trust). Una sola definizione, quella
            // che serve anche Copilot.
            services.AddSingleton<MdExplorer.Features.Agents.ILlmAgentWaker, MdExplorer.Features.Agents.LlmAgentWaker>();

            // Shell execution for fenced code blocks (bash/sh/powershell/pwsh/cmd)
            services.AddSingleton<Services.Execution.ShellRegistry>();
            services.AddTransient<Services.Execution.ShellRunner>();
            services.AddSingleton<Services.Execution.IProcessSandbox>(_ => Services.Execution.ProcessSandbox.ForThisSystem());
            // Long-running "services" started from code blocks (detached, no timeout)
            services.AddSingleton<Services.Execution.ServiceRegistry>();
            services.AddSingleton<Services.Execution.ServiceMarkerStore>();
            services.AddTransient<Services.Execution.ServiceRunner>();
            // Rediscovers services spawned by a previous run (crash/forced-kill/web restart)
            services.AddSingleton<Services.Execution.ServiceDiscovery>();

            // Add modern Git services with native credential management
            services.AddModernGitServices(_Configuration);
            
            // Configure LLamaSharp to use llama.cpp native libraries
            // Backends are downloaded on-demand to ~/MdExplorer-Models/llama-backends/
            // Fallback to LlamaCppOverride/ in app dir for dev/legacy scenarios
            var llamaCppVersion = _Configuration.GetValue<string>("LlamaCpp:Version") ?? "b10221";
            var llamaBackendPath = Features.Services.LlamaBackendService.ResolveBackendPath(llamaCppVersion);
            if (llamaBackendPath != null)
            {
                // Il nome della libreria dipende dal sistema (llama.dll, libllama.so, libllama.dylib)
                var llamaDllPath = Path.Combine(llamaBackendPath, Features.Services.LlamaBackendService.NativeLibraryFile("llama"));
                var mtmdDllPath = Path.Combine(llamaBackendPath, Features.Services.LlamaBackendService.NativeLibraryFile("mtmd"));
                if (File.Exists(llamaDllPath))
                {
                    var currentPath = Environment.GetEnvironmentVariable("PATH") ?? "";
                    Environment.SetEnvironmentVariable("PATH", llamaBackendPath + Path.PathSeparator + currentPath);

                    LLama.Native.NativeLibraryConfig.All
                        .WithLibrary(llamaDllPath, mtmdDllPath)
                        .WithAutoFallback(false)
                        .SkipCheck();
                }
            }

            // Add AI services
            services.AddHttpClient();
            services.AddSingleton<Features.Services.IModelDownloadService, Features.Services.ModelDownloadService>();
            // Dettatura: singleton perche' tiene in memoria il modello Whisper fra una frase e l'altra
            // (e lo scarica da solo dopo qualche minuto di inattivita').
            services.AddSingleton<Features.Services.Speech.ISpeechToTextService, Features.Services.Speech.SpeechToTextService>();
            services.AddSingleton<Features.Services.IAiConfigurationService, Features.Services.AiConfigurationService>();
            services.AddSingleton<Features.Services.IGpuDetectionService, Features.Services.GpuDetectionService>();
            services.AddSingleton<Features.Services.ILlamaBackendService, Features.Services.LlamaBackendService>();
            // Documenti (pdf, Word) in markdown: il motore OCR e' il llama-server dello stesso llama.cpp
            // della chat, come processo a parte; le conversioni girano in sottofondo una alla volta.
            services.AddSingleton<Features.Services.Ocr.IOcrEngine, Features.Services.Ocr.OcrEngine>();
            services.AddSingleton<Features.Services.Ocr.IPdfOcrService, Features.Services.Ocr.PdfOcrService>();
            services.AddSingleton<MdExplorer.Service.Services.Ocr.IDocumentConversionJobs, MdExplorer.Service.Services.Ocr.DocumentConversionJobs>();
            services.AddHostedService<MdExplorer.Service.Services.Ocr.OcrOrphanCleanup>();
            // Test e2e (F3): prerequisiti sul computer e download fuori dal pacchetto (Playwright MCP, Chromium).
            services.AddSingleton(new Features.E2e.E2eEnvironment());
            services.AddSingleton<Services.E2e.E2eLaunchService>();
            services.AddSingleton<Features.Services.IAiChatService, Features.Services.AiChatService>();
            services.AddSingleton<Features.Services.IGeminiApiService, Features.Services.GeminiApiService>();
            services.AddSingleton<Features.Services.AI.LocalLlamaProvider>();
            services.AddScoped<Services.IGitCommitAiService, Services.GitCommitAiService>();

            // Add Chat Interaction Logger for debugging tool calling
            services.AddSingleton(_ => new Features.Services.ChatInteractionLogger(Program.LogDirectory));

            // Add multi-provider AI system
            // Registra tutti i provider disponibili (possono essere iniettati come IEnumerable<IAiProvider>)
            services.AddSingleton<IAiProvider, OpenAiProvider>();
            services.AddSingleton<IAiProvider, GeminiProvider>();
            services.AddSingleton<IAiProvider, CopilotCliProvider>();
            services.AddSingleton<IAiProvider, ClaudeCodeProvider>();
            services.AddSingleton<IAiProvider, OpenCodeProvider>();
            services.AddSingleton<IAiProvider, CodexProvider>();

            // Agenti algoritmici (città degli agenti, §6 Agent-Harness-A2A): cittadini
            // C# deterministici, stessa cittadinanza degli agenti .agent.md. Ogni
            // IAlgorithmicAgent registrato qui viene arruolato automaticamente dal
            // registry (iniettato come IEnumerable<IAlgorithmicAgent>, come i provider AI).
            // Candidati futuri: reindicizzazione, sync KG/Fuseki, pipeline COBOL/PL1.
            services.AddSingleton<IAlgorithmicAgent, Services.AgentRegistry.PingAlgorithmicAgent>();

            // Sessioni Copilot di lunga durata (un processo persistente per connessione SignalR).
            // Il trasporto lo decide l'impostazione 'CopilotChatTransport': l'SDK .NET di norma,
            // l'ACP scritto a mano come strada di riserva — vedi CopilotChatTransportSetting.
            services.AddSingleton<MdExplorer.Features.Services.AI.CopilotChat.ICopilotChatTransportSource,
                                  MdExplorer.Features.Services.AI.CopilotChat.CopilotChatTransportSetting>();
            services.AddSingleton<MdExplorer.Features.Services.AI.CopilotChat.CopilotChatSessionPool>();

            // Sessioni Claude Code di lunga durata (un processo `claude -p` per connessione
            // SignalR, protocollo nativo stream-json). Pool separato da quello di Copilot:
            // stessa politica, CLI e protocollo diversi.
            services.AddSingleton<MdExplorer.Features.Services.AI.ClaudeCode.ClaudeCodeSessionPool>();

            // Il server di opencode: uno per istanza di MdExplorer, acceso alla prima richiesta e
            // spento con l'applicazione (da qui l'AddHostedService, che e' cio' che garantisce lo
            // spegnimento: un server lasciato acceso dopo l'uscita e' gia' successo con l'MCP).
            services.AddSingleton<MdExplorer.Features.Services.AI.OpenCode.OpenCodeServer>();
            services.AddHostedService(sp => sp.GetRequiredService<MdExplorer.Features.Services.AI.OpenCode.OpenCodeServer>());
            services.AddSingleton<MdExplorer.Features.Services.AI.OpenCode.OpenCodeSessionPool>();

            // Sessioni Codex: un `codex app-server` su stdio per sessione (D2 dello sprint 2026-11-28-Motore-Codex),
            // stessa politica del pool di Claude Code.
            services.AddSingleton<MdExplorer.Features.Services.AI.Codex.CodexSessionPool>();

            // Source map md→HTML per la feature "Usa AI" su selezione
            services.AddSingleton<MdExplorer.Features.Services.SourceMapping.MarkdownSourceMapService>();

            // Model discovery per ogni provider
            services.AddSingleton<IModelDiscoveryProvider, OpenAiModelDiscovery>();
            services.AddSingleton<IModelDiscoveryProvider, GeminiModelDiscovery>();
            services.AddSingleton<MdExplorer.Features.Services.AI.CopilotSdkModelSource>();
            services.AddSingleton<IModelDiscoveryProvider, CopilotCliModelDiscovery>();
            services.AddSingleton<MdExplorer.Features.Services.AI.ClaudeCode.ClaudeCodeModelSource>();
            services.AddSingleton<IModelDiscoveryProvider, ClaudeCodeModelDiscovery>();
            services.AddSingleton<MdExplorer.Features.Services.AI.OpenCode.OpenCodeModelSource>();
            services.AddSingleton<IModelDiscoveryProvider, OpenCodeModelDiscovery>();
            services.AddSingleton<MdExplorer.Features.Services.AI.Codex.CodexModelSource>();
            services.AddSingleton<IModelDiscoveryProvider, CodexModelDiscovery>();

            // Probe degli ambienti agentici del computer (Copilot CLI, Claude Code, opencode): lo usa
            // Mark per aprire il progetto demo già configurato. L'ordine qui è l'ordine in cui gli
            // esiti arrivano al client.
            services.AddSingleton<MdExplorer.Features.Services.AI.AgenticEnvironments.IAgenticEnvironmentCheck,
                MdExplorer.Features.Services.AI.AgenticEnvironments.CopilotEnvironmentCheck>();
            services.AddSingleton<MdExplorer.Features.Services.AI.AgenticEnvironments.IAgenticEnvironmentCheck,
                MdExplorer.Features.Services.AI.AgenticEnvironments.ClaudeCodeEnvironmentCheck>();
            services.AddSingleton<MdExplorer.Features.Services.AI.AgenticEnvironments.IAgenticEnvironmentCheck,
                MdExplorer.Features.Services.AI.AgenticEnvironments.OpenCodeEnvironmentCheck>();
            services.AddSingleton<MdExplorer.Features.Services.AI.AgenticEnvironments.IAgenticEnvironmentCheck,
                MdExplorer.Features.Services.AI.AgenticEnvironments.CodexEnvironmentCheck>();
            services.AddSingleton<MdExplorer.Features.Services.AI.AgenticEnvironments.IAgenticEnvironmentProbe>(sp =>
                new MdExplorer.Features.Services.AI.AgenticEnvironments.AgenticEnvironmentProbe(
                    sp.GetServices<MdExplorer.Features.Services.AI.AgenticEnvironments.IAgenticEnvironmentCheck>(),
                    sp.GetRequiredService<Microsoft.Extensions.Logging.ILogger<MdExplorer.Features.Services.AI.AgenticEnvironments.AgenticEnvironmentProbe>>()));

            // Add AI Tool Calling services
            // PathValidator is now created dynamically by ToolExecutor with the current workspace root
            services.AddScoped<Abstractions.Services.IAiFileOperationNotifier, Services.AiFileOperationNotifier>();
            services.AddScoped<MdExplorer.bll.Services.AI.ToolExecutor>();

            // Add RAG services (base implementations - Premium module overrides IEmbeddingService)
            services.AddSingleton<Features.Services.IEmbeddingConfigService, Features.Services.EmbeddingConfigService>();
            services.AddSingleton<Abstractions.Services.IEmbeddingService, Features.Services.EmbeddingService>();
            services.AddSingleton<Abstractions.Services.IMarkdownChunkingService, Features.Services.AI.MarkdownChunkingService>();
            services.AddScoped<Abstractions.Services.IVectorSearchService, Features.Services.AI.VectorSearchService>();
            services.AddScoped<Abstractions.Services.IRagIndexingService, Services.RagIndexingService>();

            // Register both TocGenerationService and TocGenerationHubService
            services.AddScoped<Features.Services.TocGenerationService>();
            services.AddScoped<Features.Services.ITocGenerationService, Services.TocGenerationHubService>();

            // Knowledge Graph (Neo4j) ingest pipeline
            // Protettore dei segreti (token Atlassian, password Neo4j/Fuseki) SCELTO PER OS:
            // - Windows: DPAPI, invariato. Cambiarlo renderebbe illeggibili i segreti gia' salvati.
            // - Linux/macOS/Docker: DPAPI non esiste e lancerebbe PlatformNotSupportedException su
            //   ogni Protect/Unprotect (Jira/Confluence via MCP inutilizzabili headless) -> Data
            //   Protection, cross-platform, con le chiavi persistite piu' sopra in questo metodo.
            if (OperatingSystem.IsWindows())
            {
                services.AddSingleton<Features.Services.KnowledgeGraph.IPasswordProtector, Features.Services.KnowledgeGraph.DpapiPasswordProtector>();
            }
            else
            {
                services.AddSingleton<Features.Services.KnowledgeGraph.IPasswordProtector, Services.Security.DataProtectionPasswordProtector>();
            }
            services.AddSingleton<Features.Services.KnowledgeGraph.INeo4jConnectionPool, Features.Services.KnowledgeGraph.Neo4jConnectionPool>();
            services.AddSingleton<Features.Services.KnowledgeGraph.IKgIngestService, Features.Services.KnowledgeGraph.KgIngestService>();
            services.AddScoped<Features.Services.KnowledgeGraph.IFolderKgConfigResolver, Features.Services.KnowledgeGraph.FolderKgConfigResolver>();
            services.AddScoped<Features.Services.KnowledgeGraph.IFolderKgConfigWriter, Services.FolderKgConfigWriter>();
            services.AddScoped<Features.Services.KnowledgeGraph.IKgSyncOrchestrator, Features.Services.KnowledgeGraph.KgSyncOrchestrator>();

            // Apache Jena Fuseki integration (parallelo a Neo4j, su un triplestore RDF)
            services.AddSingleton<Features.Services.KnowledgeGraph.IFusekiClient, Features.Services.KnowledgeGraph.FusekiClient>();

            // Atlassian (Jira/Confluence) integration — read-only triage MVP.
            services.AddSingleton<Features.Services.Atlassian.IJiraClient, Features.Services.Atlassian.JiraClient>();
            // Redmine (sprint 2026-10-27-Redmine): senza stato, come i client Atlassian.
            services.AddSingleton<Features.Services.Redmine.IRedmineClient, Features.Services.Redmine.RedmineClient>();
            services.AddSingleton<Features.Services.Atlassian.IConfluenceClient, Features.Services.Atlassian.ConfluenceClient>();
            services.AddSingleton<Services.IAtlassianConfigService, Services.AtlassianConfigService>();

            // Register Team Chat services
            services.AddHttpClient("MdChat");
            // Telecomando Telegram (F2): MDE ascolta il bot personale direttamente su Telegram; il long polling dura
            // 25 s, quindi il client ne aspetta di più. Il gestore (Telegram:ManagerUrl) serve solo all'abbinamento.
            services.AddHttpClient(Services.Telegram.TelegramBotApi.HttpClientName, c => c.Timeout = System.TimeSpan.FromSeconds(60));
            services.AddSingleton<Services.Telegram.TelegramSettingsStore>();
            services.AddSingleton<Services.Telegram.TelegramBotApi>();
            services.AddSingleton<Services.Telegram.TelegramRemoteService>();
            services.AddHostedService(sp => sp.GetRequiredService<Services.Telegram.TelegramRemoteService>());
            services.AddSingleton<Services.Telegram.TelegramPairingService>();
            // Bot di progetto (F4): avvisi nel canale del progetto dopo i push e i pull con conflitti di MDE.
            services.AddSingleton<Services.Telegram.ProjectBotService>();
            services.AddSingleton<Services.Git.IGitPublishEvents, Services.Telegram.ProjectGitNotifier>();
            // VpsChatStreamingService handles WebSocket connections for real-time cross-PC chat
            services.AddSingleton<Services.TeamChat.IChatRoomKeys, Services.TeamChat.ChatRoomKeys>();
            services.AddSingleton<Services.TeamChat.VpsChatStreamingService>();
            services.AddSingleton<Services.TeamChat.ITeamChatService, Services.TeamChat.TeamChatService>();

            services.Configure<FormOptions>(options =>
            {
                options.MultipartBodyLengthLimit = 500L * 1024 * 1024; // 500 MB
            });

            // 13/11/2026, dal cliente: una risposta lunga di MarkAgent tagliata da «connessione persa». Il servizio chiudeva la
            // connessione dopo 30 s senza segnali dal client (e con lei la sessione dell'agente); un client in secondo piano o un
            // servizio sotto carico li ritarda. Segnale ogni 15 s, pazienza 2 minuti, da entrambe le parti (SignalrTimeouts nel client).
            services.AddSignalR(o =>
            {
                o.KeepAliveInterval = TimeSpan.FromSeconds(15);
                o.ClientTimeoutInterval = TimeSpan.FromMinutes(2);
                // 11/12/2026, da una diagnostica: un messaggio oltre i 32 KB di fabbrica chiudeva la connessione della chat
                // («Connection closed with an error»). Stesso tetto nel client (signalr-limits.ts), che lo dice prima di mandare.
                o.MaximumReceiveMessageSize = Hubs.SignalrLimits.MaximumMessageBytes;
            });

            // Try to load P2P Premium module if available
            Assembly? p2pAssembly = null;
            try
            {
                var p2pDllPath = Path.Combine(AppContext.BaseDirectory, "MdExplorer.P2P.Premium.dll");
                if (File.Exists(p2pDllPath))
                {
                    p2pAssembly = Assembly.LoadFrom(p2pDllPath);
                    var extensionsType = p2pAssembly.GetType("MdExplorer.P2P.Premium.DependencyInjection.ServiceCollectionExtensions");
                    var addMethod = extensionsType?.GetMethod("AddP2PServices");
                    addMethod?.Invoke(null, new object[] { services });
                    Console.WriteLine("[Startup] P2P Premium module loaded successfully");
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[Startup] Warning: Could not load P2P Premium module: {ex.Message}");
            }

            // Try to load AI Premium module if available (overrides base AI stubs with LLamaSharp implementations)
            Assembly? aiPremiumAssembly = null;
            try
            {
                var aiPremiumDllPath = Path.Combine(AppContext.BaseDirectory, "MdExplorer.AI.Premium.dll");
                if (File.Exists(aiPremiumDllPath))
                {
                    aiPremiumAssembly = Assembly.LoadFrom(aiPremiumDllPath);
                    var extensionsType = aiPremiumAssembly.GetType("MdExplorer.AI.Premium.DependencyInjection.ServiceCollectionExtensions");
                    var addMethod = extensionsType?.GetMethod("AddAiPremiumServices");
                    addMethod?.Invoke(null, new object[] { services, null });
                    Console.WriteLine("[Startup] AI Premium module loaded successfully");
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[Startup] Warning: Could not load AI Premium module: {ex.Message}");
            }

            var mvcBuilder = services.AddControllers(config =>
            {
                //config.Filters.Add<TransactionActionFilter>();
            }).AddJsonOptions(options =>
            {
                options.JsonSerializerOptions.MaxDepth = 64;
                // Don't ignore properties with default values (like empty lists)
                options.JsonSerializerOptions.DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.Never;
            });

            // Add P2P Premium controllers if assembly was loaded
            if (p2pAssembly != null)
            {
                mvcBuilder.AddApplicationPart(p2pAssembly);
                Console.WriteLine("[Startup] P2P Premium controllers registered");
            }

            // Add AI Premium controllers if assembly was loaded
            if (aiPremiumAssembly != null)
            {
                mvcBuilder.AddApplicationPart(aiPremiumAssembly);
                Console.WriteLine("[Startup] AI Premium controllers registered");
            }

        }


        // This method gets called by the runtime. Use this method to configure the HTTP request pipeline.
        public void Configure(IApplicationBuilder app,
            IWebHostEnvironment env,
            IHostApplicationLifetime lifetime,
            ILogger<Startup> logger)
        {
            // Ogni git che va in rete lascia una riga nel log: dice chi ha fatto aprire il login del credential manager.
            MdExplorer.Services.Git.GitNetworkLog.SetLogger(logger);

            if (env.IsDevelopment())
            {
                app.UseDeveloperExceptionPage();
            }

            // Sonde dei tempi (indagine «apertura del progetto lenta», 03/11/2026): in sviluppo o con MDE_PERF_TRACE=1.
            if (MdExplorer.Utilities.PerfTrace.IsRequested(env.IsDevelopment()))
            {
                MdExplorer.Utilities.PerfTrace.Enable(logger);
                var inFlight = 0;
                app.Use(async (context, next) =>
                {
                    var path = context.Request.Path.Value ?? string.Empty;
                    if (!path.StartsWith("/api/", StringComparison.OrdinalIgnoreCase))
                    {
                        await next();
                        return;
                    }
                    var others = System.Threading.Interlocked.Increment(ref inFlight) - 1;
                    var watch = System.Diagnostics.Stopwatch.StartNew();
                    try { await next(); }
                    finally
                    {
                        System.Threading.Interlocked.Decrement(ref inFlight);
                        var ms = watch.ElapsedMilliseconds;
                        // Tutte le richieste dell'apertura; le altre solo se lente, per non annegare il log.
                        if (ms >= 300 || path.Contains("MdProjects", StringComparison.OrdinalIgnoreCase))
                            MdExplorer.Utilities.PerfTrace.Write(
                                $"HTTP {context.Request.Method} {path}: {ms} ms (arrivata alle {DateTime.Now.AddMilliseconds(-ms):HH:mm:ss.fff}, altre in corso: {others})");
                    }
                });
            }

            // Add custom middleware to log only API requests (skip static files)
            app.UseMiddleware<MdExplorer.Middleware.SlowRequestLogMiddleware>();

            app.Use(async (context, next) =>
            {
                var path = context.Request.Path.ToString().ToLower();
                
                // Log specifico per OpenFolderOnFileExplorer
                if (path.Contains("openfolder"))
                {
                    logger.LogInformation($"[MIDDLEWARE] OpenFolder request: {context.Request.Method} {context.Request.Path}");
                    if (context.Request.Method == "POST")
                    {
                        context.Request.EnableBuffering();
                        var body = await new System.IO.StreamReader(context.Request.Body).ReadToEndAsync();
                        context.Request.Body.Position = 0;
                        logger.LogInformation($"[MIDDLEWARE] OpenFolder body: {body}");
                    }
                }
                
                // Skip logging for static files
                bool isStaticFile = path.EndsWith(".js") || path.EndsWith(".css") || 
                                   path.EndsWith(".html") || path.EndsWith(".htm") ||
                                   path.EndsWith(".jpg") || path.EndsWith(".jpeg") || 
                                   path.EndsWith(".png") || path.EndsWith(".gif") ||
                                   path.EndsWith(".svg") || path.EndsWith(".ico") ||
                                   path.EndsWith(".woff") || path.EndsWith(".woff2") ||
                                   path.EndsWith(".ttf") || path.EndsWith(".eot") ||
                                   path.EndsWith(".map") || path.Contains("/jquery") ||
                                   path.Contains("/bootstrap") || path.Contains("/fontawesome");
                
                // Commentato per ridurre il rumore nei log durante debug
                // if (!isStaticFile)
                // {
                //     logger.LogInformation("HTTP {Method} {Path} from {RemoteIP}", 
                //         context.Request.Method, 
                //         context.Request.Path, 
                //         context.Connection.RemoteIpAddress);
                // }
                
                if (context.Request.Path.StartsWithSegments("/api/ModernGitToolbar"))
                {
                    logger.LogInformation("ModernGitToolbar request - Headers: {Headers}", 
                        string.Join(", ", context.Request.Headers.Select(h => $"{h.Key}={h.Value}")));
                    
                    if (context.Request.Method == "POST" && context.Request.ContentLength > 0)
                    {
                        context.Request.EnableBuffering();
                        using var reader = new System.IO.StreamReader(context.Request.Body, encoding: System.Text.Encoding.UTF8, leaveOpen: true);
                        var body = await reader.ReadToEndAsync();
                        context.Request.Body.Position = 0;
                        logger.LogInformation("ModernGitToolbar POST Body: {Body}", body);
                    }
                }
                
                await next.Invoke();
                
                // Commentato per ridurre il rumore nei log durante debug
                // if (!isStaticFile)
                // {
                //     logger.LogInformation("HTTP {Method} {Path} responded with {StatusCode}", 
                //         context.Request.Method, 
                //         context.Request.Path, 
                //         context.Response.StatusCode);
                // }
            });

            // app.UseHttpsRedirection(); // Commented out to prevent warning when HTTPS is not configured for Kestrel

            // Guardia degli endpoint A2A (R12): Host/Origin loopback contro CSRF / DNS-rebinding.
            app.UseMiddleware<MdExplorer.Middleware.A2AGuardMiddleware>();

            app.UseRouting();
            
            // no-cache: the browser keeps the files but asks before using them (ETag → 304). Without
            // it a browser ran the OLD copy of a script changed by an update (measured 24/09/2026,
            // sprint Slide-SVG-Interattivi): pages that load several scripts could mix versions.
            // Un file chiesto con la sua versione (?v=…, gli script e gli stili della pagina del documento: vedi
            // StaticAssetVersion) non cambia più sotto quell'indirizzo: il browser lo tiene e non lo richiede. È lo stesso
            // scopo — niente versioni mescolate — senza una richiesta per file a ogni documento aperto.
            MdExplorer.Utilities.StaticAssetVersion.Use(env.WebRootPath);
            app.UseStaticFiles(new StaticFileOptions
            {
                OnPrepareResponse = context =>
                {
                    context.Context.Response.Headers["Cache-Control"] =
                        context.Context.Request.Query.ContainsKey(MdExplorer.Utilities.StaticAssetVersion.QueryName)
                            ? MdExplorer.Utilities.StaticAssetVersion.ImmutableCacheControl
                            : "no-cache";
                    // La pagina dell'applicazione può campionare le proprie funzioni quando si blocca (UiStallMonitorService):
                    // Chromium lo concede solo al documento che arriva con questa intestazione (02/12/2026).
                    if (MdExplorer.Services.Diagnostics.UiProfilingPolicy.AppliesTo(context.Context.Request.Path))
                        context.Context.Response.Headers[MdExplorer.Services.Diagnostics.UiProfilingPolicy.Header] = MdExplorer.Services.Diagnostics.UiProfilingPolicy.Value;
                },
            });
            app.UseAuthorization();

            app.UseEndpoints(endpoints =>
            {
                endpoints.MapControllers();

                endpoints.Map(

                    pattern: "/client2/{name:alpha}/{**anything}",
                    async context =>
                    {
                        context.Response.Redirect("/client2/index.html");
                    }
                    );
                endpoints.MapHub<MonitorMDHub>("/signalr/monitormd");
                endpoints.MapHub<AiChatHub>("/signalr/aichat");
                endpoints.MapHub<TeamChatHub>("/signalr/teamchat");

                // Map P2P hub if available (loaded dynamically)
                try
                {
                    var p2pDllPath = Path.Combine(AppContext.BaseDirectory, "MdExplorer.P2P.Premium.dll");
                    if (File.Exists(p2pDllPath))
                    {
                        var p2pAssembly = Assembly.LoadFrom(p2pDllPath);
                        var hubType = p2pAssembly.GetType("MdExplorer.P2P.Premium.Hubs.P2PTransferHub");
                        if (hubType != null)
                        {
                            // Use reflection to map the hub
                            var mapHubMethod = typeof(HubEndpointRouteBuilderExtensions)
                                .GetMethods()
                                .First(m => m.Name == "MapHub" && m.GetParameters().Length == 2);
                            var genericMapHub = mapHubMethod.MakeGenericMethod(hubType);
                            genericMapHub.Invoke(null, new object[] { endpoints, "/signalr/p2p" });
                            Console.WriteLine("[Startup] P2P SignalR hub mapped to /signalr/p2p");
                        }
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"[Startup] Warning: Could not map P2P hub: {ex.Message}");
                }
            });

            // Gli errori della città nella lingua dell'interfaccia, anche quelli del bll (UiText, 17/10/2026).
            // Letta subito, fuori da ogni transazione: un errore nasce anche dentro una transazione del DB utente, e
            // aprire lì una seconda sessione per leggere la lingua la rompe (NHibernate.TransactionException).
            var uiLanguage = app.ApplicationServices.GetRequiredService<MdExplorer.Features.Services.IUiLanguage>();
            MdExplorer.Features.Services.UiText.Use(uiLanguage);
            lifetime.ApplicationStarted.Register(() => _ = uiLanguage.Current);

            //#if !DEBUG
            lifetime.ApplicationStarted.Register(
          () =>
          {
              DiscoverAddresses(app.ServerFeatures, logger);
          });
            //#endif

            // Re-adopt long-running services this machine spawned in a previous run that
            // survived a crash / forced kill / web restart, so they reappear in Settings →
            // Services and can be stopped. Off the startup thread (WMI / /proc scan).
            lifetime.ApplicationStarted.Register(() =>
            {
                System.Threading.Tasks.Task.Run(() =>
                {
                    try
                    {
                        var discovery = (Services.Execution.ServiceDiscovery)app.ApplicationServices
                            .GetService(typeof(Services.Execution.ServiceDiscovery));
                        discovery?.DiscoverAndReattach();
                    }
                    catch (Exception ex)
                    {
                        logger.LogWarning(ex, "[Startup] Service rediscovery failed");
                    }
                });
            });

            // Best-effort graceful cleanup of long-running services on shutdown (dev: Ctrl+C / dotnet run stop).
            // In the packaged app Electron hard-kills the backend, so the robust guarantee is the
            // Electron tree-kill of the backend pid (index.js will-quit); this hook covers graceful exits.
            lifetime.ApplicationStopping.Register(() =>
            {
                try
                {
                    var runner = (Services.Execution.ServiceRunner)app.ApplicationServices
                        .GetService(typeof(Services.Execution.ServiceRunner));
                    runner?.StopAll();
                }
                catch (Exception ex)
                {
                    logger.LogWarning(ex, "[Startup] Failed to stop services on shutdown");
                }
            });
        }

        void DiscoverAddresses(IFeatureCollection features, ILogger<Startup> logger)
        {
            var addressFeature = features.Get<IServerAddressesFeature>();
            // Do something with the addresses
            foreach (var addresses in addressFeature.Addresses)
            {
                int port;
                try { port = new Uri(addresses).Port; }
                catch (UriFormatException ex)
                {
                    logger.LogWarning(ex, "[Startup] Address '{Address}' is not a URI; skipped", addresses);
                    continue;
                }

                // Port 0 means no real port: that is what a test host reports, because it never
                // binds a socket. Announcing it would tell whoever looks for MdExplorer to connect
                // to nothing, and opening a browser on it opens a page that cannot answer.
                // Seen live: 'dotnet test' with MdExplorer running overwrote the real port.txt
                // with 0 - breaking MCP discovery - and opened a browser tab per test.
                if (port == 0)
                {
                    logger.LogInformation(
                        "[Startup] Address '{Address}' has no real port: no browser, no discovery file.", addresses);
                    continue;
                }

                OpenUrl($"{addresses}/client2/index.html", logger);

                // Save port for MCP server discovery
                try
                {
                    var portDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MdExplorer");
                    Directory.CreateDirectory(portDir);
                    var portFile = Path.Combine(portDir, "port.txt");
                    System.IO.File.WriteAllText(portFile, port.ToString());
                    logger.LogInformation("[Startup] MCP port file written: {PortFile} = {Port}", portFile, port);
                }
                catch (Exception ex)
                {
                    logger.LogWarning(ex, "[Startup] Could not write MCP port file");
                }
            }
        }

        private void OpenUrl(string url, ILogger<Startup> logger)
        {
            // Check if running from Electron - don't open browser if so
            var isElectron = Directory.GetCurrentDirectory().Contains(".mount_") || 
                            Directory.GetCurrentDirectory().Contains("app_service") ||
                            Environment.GetEnvironmentVariable("ELECTRON_RUN_AS_NODE") != null;
            
            if (isElectron)
            {
                logger.LogInformation($"Running from Electron, skipping browser launch. URL: {url}");
                return;
            }
            
            // hack because of this: https://github.com/dotnet/corefx/issues/10361
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
#if DEBUG
                url = url.Replace("&", "^&");
                var processToStart = new ProcessStartInfo("cmd", $"/c start {url}") { CreateNoWindow = true };
                var processStarted = Process.Start(processToStart);
//#else
//                var currentApplicationPath = AppContext.BaseDirectory;
//                logger.LogInformation($"basedirectory: {currentApplicationPath}");
//                var command = $"{currentApplicationPath}Binaries\\ElectronMdExplorer\\ElectronMdExplorer \".\" \"{url}\"";
//                var processToStart = new ProcessStartInfo("cmd", $"/c start {command}") { CreateNoWindow = true };
#endif



            }
            else if (RuntimeInformation.IsOSPlatform(OSPlatform.Linux))
            {
                Process.Start("xdg-open", url);
            }
            else if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
            {
                Process.Start("open", url);
            }
        }

        private void ProcessStarted_Exited(object sender, EventArgs e)
        {

        }

    }

}
