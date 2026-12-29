import { Component, Inject, OnInit, OnDestroy } from '@angular/core';
import { MAT_LEGACY_DIALOG_DATA as MAT_DIALOG_DATA, MatLegacyDialogRef as MatDialogRef, MatLegacyDialog as MatDialog } from '@angular/material/legacy-dialog';
import { Subscription } from 'rxjs';
import { HarnessTarget, MarkAgentEngineId, McpToolGroup, ProjectSettingsService, ProjectTemplateRow, OkfCheckReport, OkfMigrationEnded, OkfMigrationPreview, OkfMigrationResult, OkfMigrationState, OkfOpenMigration } from '../services/project-settings.service';
import { GITService } from '../../git/services/gitservice.service';
import { ConfirmDialogComponent, ConfirmDialogData } from '../../commons/components/confirm-dialog/confirm-dialog.component';
import { CompatibilityModeService } from '../../services/compatibility-mode.service';
import { IdeConfigurationService } from '../services/ide-configuration.service';
import { MdServerMessagesService } from '../../signalR/services/server-messages.service';
import { ProjectsService } from '../../md-explorer/services/projects.service';
import { ExternalAppsService, MdeAppDefinition } from '../../md-explorer/services/external-apps.service';
import { MdeTreeNode, MdeAppsConfig } from '../../md-explorer/models/mde-apps-tree.models';
import { MdFileService } from '../../md-explorer/services/md-file.service';
import { CatalogPickerDialogComponent } from '../dialogs/catalog-picker/catalog-picker.component';
import { StoreCatalogApp } from '../../md-explorer/models/app-store.models';
import { TranslateService } from '@ngx-translate/core';
import { AgentCityStateService } from '../../md-explorer/services/agent-city-state.service';
import { DevelopmentConfigStateService } from '../../md-explorer/services/development-config-state.service';

@Component({
  selector: 'app-project-settings',
  templateUrl: './project-settings.component.html',
  styleUrls: ['./project-settings.component.scss']
})
export class ProjectSettingsComponent implements OnInit, OnDestroy {
  rule1Enabled: boolean = false;
  linkIndexingEnabled: boolean = true;
  plantUmlKeepOriginalColorsEnabled: boolean = false;
  // Motore di MarkAgent. `markAgentEngine` è quello IN VIGORE, `engineChoice` è quello che si
  // vede nel pannello avanzate: 'linked' = segue l'ambiente (la colonna a NULL nel DB).
  markAgentEngine: MarkAgentEngineId = 'none';
  engineChoice: MarkAgentEngineId | 'linked' = 'linked';
  savingEngine: boolean = false;
  /** Finché la risposta non arriva, un avviso di scollegamento sarebbe inventato. */
  engineSettingsLoaded: boolean = false;

  // Gruppi di funzionalità MCP: quali strumenti MdExplorer mette nel contesto della chat.
  // L'elenco e i pesi arrivano dal server MCP, qui non se ne tiene una copia.
  mcpGroups: McpToolGroup[] = [];
  /** false = nessuno ha ancora scelto, le caselle sono una proposta letta dalle integrazioni. */
  mcpGroupsChosen: boolean = false;
  mcpGroupsLoaded: boolean = false;
  savingMcpGroups: boolean = false;
  /** Il server MCP non c'è o non risponde: si dice, invece di mostrare zero gruppi. */
  mcpGroupsError: string | null = null;

  // Agent City / Federation (§12.4) — activation lives in .development.yml (shared via git).
  agentCityEnabled: boolean = false;
  /** Le schede degli agenti devono dichiarare tools: e runtime: (agentCards, per tutto il team). */
  agentCardsRequire: boolean = false;
  agentCardsError: string | null = null;
  agentCityOwnershipDoc: string = '';
  /** Il documento del workflow degli agenti (mde_type: workflow): quando c'è, MdExplorer lo applica. */
  /** I template da cui viene il progetto (righe «templates:» di .development.yml). */
  projectTemplates: ProjectTemplateRow[] = [];
  newMethodUrl = '';
  newMethodLanguage = 'it';
  newMethodExample = false;
  addingMethod = false;
  /** Perché il metodo non si è aggiunto, detto dal servizio. */
  methodError = '';
  /** Che cosa MDE ha scritto per il metodo appena aggiunto, e cosa resta da fare. */
  methodNotes: string[] = [];

  /** I documenti dei workflow (PW: un progetto ne può avere più d'uno). Una riga vuota è una riga appena aggiunta. */
  agentCityWorkflowDocs: string[] = [];
  /** Perché l'ultimo salvataggio della città non è andato, detto dal servizio (es. lo stesso workflow due volte). */
  agentCityError = '';
  /** Com'era la città all'ultima lettura: spuntarla da spenta la accende con tutto ciò che porta (C6). */
  agentCityWasEnabled = false;
  /** La città è accesa ma la sua documentazione non c'è: si offre di scaricarla. */
  agentCityGuideMissing = false;
  agentCityBusy = false;
  agentCityNotes: string[] = [];
  agentCityHasRoomSecret: boolean = false;
  agentUseWorktrees: boolean = false;
  /** Posti di lavoro del pool: quanti agenti possono lavorare insieme su questa macchina. */
  agentWorktreeSlots: number = 2;
  agentWorktreeDefaultSlots: number = 2;
  agentWorktreeMaxSlots: number = 8;
  /** Senza git non esistono worktree né merge: le due opzioni restano spente e non toccabili. */
  projectIsGit: boolean = false;

  // Relay della federazione (per progetto). La chiave non arriva mai dal server:
  // relayApiKey è solo il campo di INSERIMENTO, vuoto se non si sta cambiando nulla.
  relayUrl: string = '';
  relayUrlSource: string = 'None';
  relayHasApiKey: boolean = false;
  relayApiKeySource: string = 'None';
  relayApiKey: string = '';
  relayTesting: boolean = false;
  relayTestMessage: string = '';
  relayTestSuccess: boolean | null = null;
  indexAllTextFilesEnabled: boolean = false;
  textFileExtensions: string = '';
  textFileExtensionsDefault: string = '';
  reindexingText: boolean = false;
  githubModeEnabled: boolean = false;
  stickyScrollEnabled: boolean = true;
  /** La fascia con le etichette sopra il documento aperto: accesa se nessuno l'ha spenta. */
  documentLabelsEnabled = true;
  selectedIde: string = 'vscode';
  private lastSavedIde: string = 'vscode';

  // Harness agentico (.development.yml). `harnessDeclared` a false = progetto creato prima che
  // la scelta esistesse: quello mostrato è dedotto dalle cartelle sul disco, non ancora scritto.
  harness: HarnessTarget = 'none';
  harnessDeclared: boolean = true;
  private lastSavedHarness: HarnessTarget = 'none';
  /** Il modello predefinito del progetto (harness.model): quello salvato e quello nel campo. */
  harnessModel: string = '';
  private lastSavedHarnessModel: string = '';
  savingHarnessModel: boolean = false;
  savingHarness: boolean = false;
  vscodePath: string = '';
  intellijPath: string = '';
  projectId: string;
  projectName: string;
  projectPath: string;
  loading: boolean = false;
  saving: boolean = false;

  // Apps tab
  appsTree: MdeTreeNode[] = [];
  appDefinitions: MdeAppDefinition[] = [];
  appsLoading = true;
  appsSaving = false;
  editingCategoryId: string | null = null;
  editingCategoryName = '';
  appsSavedMessage = '';

  // Knowledge Graph (Neo4j) settings
  kgLoading: boolean = false;
  kgSaving: boolean = false;
  kgEnabled: boolean = false;
  kgUri: string = 'bolt://localhost:7687';
  kgDatabase: string = 'neo4j';
  kgUsername: string = 'neo4j';
  kgPassword: string = '';
  kgHasPassword: boolean = false;
  kgSyncOnTocGeneration: boolean = true;
  kgSyncOnKgFileSave: boolean = true;
  kgTesting: boolean = false;
  kgTestMessage: string = '';
  kgTestSuccess: boolean = false;
  kgSyncing: boolean = false;
  kgResetting: boolean = false;
  kgSyncMessage: string = '';
  kgSyncErrors: any[] = [];
  kgStateLoaded: boolean = false;
  kgStateTotals: any = null;
  kgPerNamespace: any[] = [];

  // Apache Jena Fuseki settings (specchio del blocco Neo4j)
  fsLoading: boolean = false;
  fsSaving: boolean = false;
  fsEnabled: boolean = false;
  fsUri: string = 'http://localhost:3030';
  fsDataset: string = '';           // default dal nome progetto sanitizzato, popolato dal GET
  fsDefaultDataset: string = '';    // suggerimento del server
  fsUsername: string = '';
  fsPassword: string = '';
  fsHasPassword: boolean = false;
  fsSyncOnTocGeneration: boolean = true;
  fsSyncOnKgFileSave: boolean = true;
  fsTesting: boolean = false;
  fsTestMessage: string = '';
  fsTestSuccess: boolean = false;

  // Atlassian (Jira/Confluence) settings
  // Shared (jiraBaseUrl/projectKeys/confluence) -> .development.yml.
  // Token -> UserDB encrypted. Email lives in UserDB (personal).
  atlLoading: boolean = false;
  atlSaving: boolean = false;
  atlEnabled: boolean = false;
  atlBaseUrl: string = '';
  atlProjectKeys: string = '';     // comma-separated in the UI, split on save
  // Confluence shares the Atlassian site & token. Base URL is derived as
  // {jiraBaseUrl}/wiki; the override is only for the rare different-site case.
  atlConfluenceBaseUrl: string = '';          // optional override (empty = derived)
  atlConfluenceBaseUrlEffective: string = '';  // read-only, what will actually be used
  atlConfluenceSpaceKeys: string = '';         // comma-separated in the UI
  atlEmail: string = '';
  atlToken: string = '';
  atlHasToken: boolean = false;
  atlTesting: boolean = false;
  atlTestMessage: string = '';
  atlTestSuccess: boolean = false;

  // Redmine: indirizzo, progetti e formato del testo -> .development.yml; chiave API -> UserDB cifrata.
  rmLoading: boolean = false;
  rmSaving: boolean = false;
  rmEnabled: boolean = false;
  rmBaseUrl: string = '';
  rmProjects: string = '';          // separati da virgola nella UI
  rmTextFormatting: string = '';    // '' | 'markdown' | 'textile'
  rmApiKey: string = '';
  rmHasKey: boolean = false;
  rmTesting: boolean = false;
  rmTestMessage: string = '';
  rmTestSuccess: boolean = false;
  rmSaveError: string = '';

  // RAG settings
  ragEnabled: boolean = false;
  ragModelInstalled: boolean = false;
  ragModelLoaded: boolean = false;
  ragChunksCount: number = 0;
  ragEmbeddedCount: number = 0;
  ragReindexing: boolean = false;
  ragMessage: string = '';
  ragProgress: number = 0;
  ragTotal: number = 0;
  ragProcessed: number = 0;
  private ragProgressSub: Subscription;

  // Full project reindex (incremental indexing escape hatch)
  projectReindexing: boolean = false;
  private projectReindexSub: Subscription;

  constructor(
    public dialogRef: MatDialogRef<ProjectSettingsComponent>,
    @Inject(MAT_DIALOG_DATA) public data: any,
    private projectSettingsService: ProjectSettingsService,
    private compatibilityService: CompatibilityModeService,
    private ideConfigService: IdeConfigurationService,
    private serverMessages: MdServerMessagesService,
    private projectsService: ProjectsService,
    private developmentConfig: DevelopmentConfigStateService,
    private externalAppsService: ExternalAppsService,
    private mdFileService: MdFileService,
    private dialog: MatDialog,
    private translate: TranslateService,
    private agentCityState: AgentCityStateService,
    private gitService: GITService
  ) {
    this.projectId = data.projectId;
    this.projectName = data.projectName;
    this.projectPath = data.projectPath;
  }

  /** Sprint «Schema di .development.yml», F4: l'avviso sui gruppi spenti del file, in testa alle impostazioni (vuoto = tutto bene). */
  configNotice = '';

  private loadDevelopmentConfigState(): void {
    if (!this.projectPath) return;
    this.developmentConfig.get(this.projectPath).subscribe({ next: s => this.configNotice = s?.notice ?? '', error: () => { } });
  }

  ngOnInit(): void {
    this.loadDevelopmentConfigState();
    this.loadSettings();
    this.loadAppsConfig();
    this.loadKgSettings();
    this.loadFusekiSettings();
    this.loadAtlassianSettings();
    this.loadRedmineSettings();
    this.loadAgentCity();
    this.loadTemplates();
    this.loadHarness();
    this.loadMcpToolGroups();

    this.ragProgressSub = this.serverMessages.ragIndexingProgress$.subscribe(data => {
      this.ragProcessed = data.processed;
      this.ragTotal = data.total;
      this.ragProgress = data.total > 0 ? (data.processed / data.total) * 100 : 0;
      this.ragMessage = data.message;

      if (data.status === 'completed' || data.status === 'error') {
        this.ragReindexing = false;
        this.refreshRagStatus();
      }
    });

    // Full project reindex: progress shows in the global indexing snackbar
    // (parsingProjectStart/knowledgeProgress); here we only track the button state.
    this.projectReindexSub = this.serverMessages.parsingProjectStop$.subscribe(() => {
      this.projectReindexing = false;
    });
  }

  ngOnDestroy(): void {
    this.ragProgressSub?.unsubscribe();
    this.projectReindexSub?.unsubscribe();
  }

  onProjectReindex(): void {
    this.projectReindexing = true;
    this.projectSettingsService.reindexProject(this.serverMessages.connectionId ?? '').subscribe({
      next: () => {
        console.log('[ProjectSettings] Full project reindex started');
      },
      error: (error) => {
        console.error('[ProjectSettings] Error starting project reindex:', error);
        this.projectReindexing = false;
      }
    });
  }

  loadSettings(): void {
    this.loading = true;
    let rule1Loaded = false;
    let linkIndexingLoaded = false;
    let compatibilityLoaded = false;
    let ideConfigLoaded = false;
    let ragLoaded = false;
    let stickyScrollLoaded = false;
    let plantUmlKeepOriginalColorsLoaded = false;
    let markAgentEngineLoaded = false;
    let textIndexingLoaded = false;

    const checkIfDone = () => {
      if (rule1Loaded && linkIndexingLoaded && compatibilityLoaded && ideConfigLoaded && ragLoaded && stickyScrollLoaded && plantUmlKeepOriginalColorsLoaded && markAgentEngineLoaded && textIndexingLoaded) {
        this.loading = false;
      }
    };

    // Load Rule 1 setting
    this.projectSettingsService.getRule1Setting().subscribe({
      next: (response) => {
        this.rule1Enabled = response.enabled;
        rule1Loaded = true;
        checkIfDone();
      },
      error: (error) => {
        console.error('Error loading Rule 1 setting:', error);
        rule1Loaded = true;
        checkIfDone();
      }
    });

    // Load Link Indexing setting
    this.projectSettingsService.getLinkIndexingSetting(this.projectPath).subscribe({
      next: (response) => {
        this.linkIndexingEnabled = response.enabled;
        linkIndexingLoaded = true;
        checkIfDone();
      },
      error: (error) => {
        console.error('Error loading Link Indexing setting:', error);
        linkIndexingLoaded = true;
        checkIfDone();
      }
    });

    // Load PlantUML Keep Original Colors setting
    this.projectSettingsService.getPlantUmlKeepOriginalColorsSetting(this.projectPath).subscribe({
      next: (response) => {
        this.plantUmlKeepOriginalColorsEnabled = response.enabled;
        plantUmlKeepOriginalColorsLoaded = true;
        checkIfDone();
      },
      error: (error) => {
        console.error('Error loading PlantUML Keep Original Colors setting:', error);
        plantUmlKeepOriginalColorsLoaded = true;
        checkIfDone();
      }
    });

    // Motore di MarkAgent: una chiamata sola, che dice anche se segue l'ambiente.
    this.projectSettingsService.getMarkAgentEngine(this.projectPath).subscribe({
      next: (response) => {
        this.applyEngineResponse(response.engine, response.linked);
        this.engineSettingsLoaded = true;
        markAgentEngineLoaded = true;
        checkIfDone();
      },
      error: (error) => {
        console.error('Error loading the MarkAgent engine:', error);
        // engineSettingsLoaded resta false: senza risposta non si disegna né un motore né un
        // avviso di scollegamento, che sarebbero inventati.
        markAgentEngineLoaded = true;
        checkIfDone();
      }
    });


    // Load Text Indexing (non-markdown text files) setting
    this.projectSettingsService.getTextIndexingSetting(this.projectPath).subscribe({
      next: (response) => {
        this.indexAllTextFilesEnabled = response.enabled;
        this.textFileExtensions = response.extensions || '';
        this.textFileExtensionsDefault = response.defaultExtensions || '';
        textIndexingLoaded = true;
        checkIfDone();
      },
      error: (error) => {
        console.error('Error loading Text Indexing setting:', error);
        textIndexingLoaded = true;
        checkIfDone();
      }
    });

    // Load compatibility mode for this specific project
    this.compatibilityService.getCurrentMode(this.projectPath).subscribe({
      next: (response) => {
        console.log('Compatibility mode loaded for project:', this.projectPath, response);
        this.githubModeEnabled = response.mode === 'github';
        compatibilityLoaded = true;
        checkIfDone();
      },
      error: (error) => {
        console.error('Error loading compatibility mode:', error);
        compatibilityLoaded = true;
        checkIfDone();
      }
    });

    // Load IDE configuration for this specific project
    this.ideConfigService.getIdeConfiguration(this.projectPath).subscribe({
      next: (response) => {
        console.log('IDE configuration loaded for project:', this.projectPath, response);
        // 'copilot' è il valore storico della voce, quando era un CLI fisso: la migrazione
        // M2026_09_21_003 lo converte, ma un DB non ancora migrato lo manderebbe ancora, e il
        // radio resterebbe senza nessuna voce selezionata.
        const ide = response.selectedIde || 'vscode';
        this.selectedIde = ide === 'copilot' ? 'agent-cli' : ide;
        this.lastSavedIde = this.selectedIde;
        this.vscodePath = response.vscodePath || '';
        this.intellijPath = response.intellijPath || '';
        ideConfigLoaded = true;
        checkIfDone();
      },
      error: (error) => {
        console.error('Error loading IDE configuration:', error);
        ideConfigLoaded = true;
        checkIfDone();
      }
    });

    // Load Sticky Scroll setting
    this.projectSettingsService.getDocumentLabelsSetting().subscribe({
      next: (response) => { this.documentLabelsEnabled = response.enabled; },
      error: () => { this.documentLabelsEnabled = true; }
    });

    this.projectSettingsService.getStickyScrollSetting().subscribe({
      next: (response) => {
        this.stickyScrollEnabled = response.enabled;
        stickyScrollLoaded = true;
        checkIfDone();
      },
      error: (error) => {
        console.error('Error loading Sticky Scroll setting:', error);
        stickyScrollLoaded = true;
        checkIfDone();
      }
    });

    // Load RAG status
    this.projectSettingsService.getRagStatus().subscribe({
      next: (response) => {
        this.ragEnabled = response.enabled;
        this.ragModelInstalled = response.modelInstalled;
        this.ragModelLoaded = response.modelLoaded;
        this.ragChunksCount = response.chunksCount || 0;
        this.ragEmbeddedCount = response.embeddedCount || 0;

        // Recover indexing state if reindex is in progress
        if (response.isIndexing && response.indexingProgress) {
          this.ragReindexing = true;
          this.ragProcessed = response.indexingProgress.processed || 0;
          this.ragTotal = response.indexingProgress.total || 0;
          this.ragProgress = this.ragTotal > 0 ? (this.ragProcessed / this.ragTotal) * 100 : 0;
          this.ragMessage = response.indexingProgress.message || this.translate.instant('PROJECT_SETTINGS.INDEXING');
        }

        ragLoaded = true;
        checkIfDone();
      },
      error: (error) => {
        console.error('Error loading RAG status:', error);
        ragLoaded = true;
        checkIfDone();
      }
    });
  }

  onRule1Change(): void {
    this.saving = true;
    this.projectSettingsService.setRule1Setting(this.rule1Enabled).subscribe({
      next: () => {
        console.log('Rule 1 setting saved successfully');
        this.saving = false;
      },
      error: (error) => {
        console.error('Error saving Rule 1 setting:', error);
        this.saving = false;
        // Revert the change on error
        this.rule1Enabled = !this.rule1Enabled;
      }
    });
  }

  onDocumentLabelsChange(): void {
    this.saving = true;
    this.projectSettingsService.setDocumentLabelsSetting(this.documentLabelsEnabled).subscribe({
      next: () => { this.saving = false; },
      error: (error) => {
        console.error('Error saving document labels setting:', error);
        this.saving = false;
        this.documentLabelsEnabled = !this.documentLabelsEnabled;
      }
    });
  }

  onStickyScrollChange(): void {
    this.saving = true;
    this.projectSettingsService.setStickyScrollSetting(this.stickyScrollEnabled).subscribe({
      next: () => {
        console.log('Sticky Scroll setting saved successfully');
        this.saving = false;
      },
      error: (error) => {
        console.error('Error saving Sticky Scroll setting:', error);
        this.saving = false;
        this.stickyScrollEnabled = !this.stickyScrollEnabled;
      }
    });
  }

  onLinkIndexingChange(): void {
    this.saving = true;
    this.projectSettingsService.setLinkIndexingSetting(this.linkIndexingEnabled, this.projectPath).subscribe({
      next: () => {
        console.log('Link Indexing setting saved successfully');
        this.saving = false;
      },
      error: (error) => {
        console.error('Error saving Link Indexing setting:', error);
        this.saving = false;
        this.linkIndexingEnabled = !this.linkIndexingEnabled;
      }
    });
  }

  onPlantUmlKeepOriginalColorsChange(): void {
    this.saving = true;
    this.projectSettingsService.setPlantUmlKeepOriginalColorsSetting(this.plantUmlKeepOriginalColorsEnabled, this.projectPath).subscribe({
      next: () => {
        document.body.classList.toggle('plantuml-keep-original', this.plantUmlKeepOriginalColorsEnabled);
        this.saving = false;
      },
      error: (error) => {
        console.error('Error saving PlantUML Keep Original Colors setting:', error);
        this.saving = false;
        this.plantUmlKeepOriginalColorsEnabled = !this.plantUmlKeepOriginalColorsEnabled;
      }
    });
  }

  /** Allinea i campi della UI alla risposta del server. */
  private applyEngineResponse(engine: MarkAgentEngineId, linked: boolean): void {
    this.markAgentEngine = engine;
    this.engineChoice = linked ? 'linked' : engine;
  }

  /**
   * Il motore in vigore è DAVVERO un altro rispetto all'ambiente del repository.
   * <br>Non basta che sia stato fissato a mano: fissare «Copilot CLI» su un progetto il cui
   * ambiente è già Copilot non è un disaccoppiamento, e dirlo sarebbe una bugia (la scelta resta
   * tua, ma oggi coincide col predefinito). Gli identificativi dell'ambiente e
   * del motore coincidono — 'copilot', 'opencode', 'claude', 'codex', 'none' — perché sono la stessa
   * scelta vista da due lati, quindi il confronto è diretto.
   */
  get engineDecoupled(): boolean {
    return this.engineSettingsLoaded
      && this.engineChoice !== 'linked'
      && this.markAgentEngine !== (this.harness as string);
  }


  /** Quanti token di strumenti entrano nel contesto con le caselle spuntate adesso. */
  get mcpTokensSelected(): number {
    return this.mcpGroups.filter(g => g.enabled).reduce((sum, g) => sum + g.approxTokens, 0);
  }

  /** Quanti ne entrerebbero con tutti i gruppi accesi: il termine di paragone. */
  get mcpTokensAll(): number {
    return this.mcpGroups.reduce((sum, g) => sum + g.approxTokens, 0);
  }

  loadMcpToolGroups(): void {
    if (!this.projectPath) return;
    this.projectSettingsService.getMcpToolGroups(this.projectPath).subscribe({
      next: (res) => {
        this.mcpGroups = res.groups;
        this.mcpGroupsChosen = res.chosen;
        this.mcpGroupsError = null;
        this.mcpGroupsLoaded = true;
      },
      error: (err) => {
        console.error('Error loading the MCP tool groups:', err);
        this.mcpGroups = [];
        this.mcpGroupsError = err?.error?.error ?? this.translate.instant('PROJECT_SETTINGS.MCP_GROUPS_UNAVAILABLE');
        this.mcpGroupsLoaded = true;
      }
    });
  }

  onMcpGroupChange(): void {
    this.savingMcpGroups = true;
    const enabled = this.mcpGroups.filter(g => g.enabled).map(g => g.id);
    this.projectSettingsService.setMcpToolGroups(enabled, this.projectPath).subscribe({
      next: () => {
        this.mcpGroupsChosen = true;
        this.savingMcpGroups = false;
      },
      error: (err) => {
        console.error('Error saving the MCP tool groups:', err);
        this.savingMcpGroups = false;
        this.loadMcpToolGroups();   // riallinea allo stato persistito
      }
    });
  }

  onEngineChange(): void {
    const wanted: MarkAgentEngineId | null = this.engineChoice === 'linked' ? null : this.engineChoice;
    this.savingEngine = true;
    this.projectSettingsService.setMarkAgentEngine(wanted, this.projectPath).subscribe({
      next: (res) => {
        this.applyEngineResponse(res.engine, res.linked);
        this.savingEngine = false;
      },
      error: (err) => {
        console.error('Error saving the MarkAgent engine:', err);
        this.savingEngine = false;
        this.loadMarkAgentEngine();   // riallinea allo stato persistito
      }
    });
  }

  get harnessModelChanged(): boolean {
    return (this.harnessModel || '').trim() !== (this.lastSavedHarnessModel || '').trim();
  }

  /** Scrive il modello predefinito in .development.yml: vale per il team, come il motore. */
  saveHarnessModel(): void {
    this.savingHarnessModel = true;
    this.projectSettingsService.setHarnessModel(this.harness, (this.harnessModel || '').trim(), this.projectPath).subscribe({
      next: (res) => {
        this.harnessModel = this.lastSavedHarnessModel = res?.model || '';
        this.savingHarnessModel = false;
      },
      error: (err) => {
        console.error('Error saving the project default model:', err);
        this.savingHarnessModel = false;
        this.loadHarness();
      }
    });
  }

  /** "Usa il predefinito": la scelta personale si toglie e vale il predefinito del progetto. */
  relinkEngine(): void {
    this.engineChoice = 'linked';
    this.onEngineChange();
  }

  loadMarkAgentEngine(): void {
    if (!this.projectPath) return;
    this.projectSettingsService.getMarkAgentEngine(this.projectPath).subscribe({
      next: (res) => {
        this.applyEngineResponse(res.engine, res.linked);
        this.engineSettingsLoaded = true;
      },
      error: (err) => console.error('Error loading the MarkAgent engine:', err)
    });
  }

  loadAgentCity(): void {
    if (!this.projectPath) return;
    this.projectSettingsService.getAgentCity(this.projectPath).subscribe({
      next: (res) => {
        this.agentCityEnabled = !!res?.enabled;
        this.agentCityWasEnabled = this.agentCityEnabled;
        this.agentCityGuideMissing = !!(res as any)?.guideMissing;
        this.agentCityOwnershipDoc = res?.ownershipDoc || '';
        this.agentCityWorkflowDocs = [...(res?.workflowDocs || [])];
        this.agentCityHasRoomSecret = !!res?.hasRoomSecret;
        this.projectIsGit = !!(res as any)?.isGitRepository;
      },
      error: (err) => console.error('Error loading Agent City settings:', err)
    });
    this.loadRelaySettings();
    this.loadAgentWorktrees();
    this.loadCodeGraphAutoScan();
    this.loadAgentCards();
    this.loadOkf();
  }

  /** OKF (Open Knowledge Format): attivo per il team (okf.enabled in .development.yml) e progetto nato OKF (okf.native). */
  okfEnabled = false;
  okfNative = false;
  okfMigrated = false;
  okfMigrationBusy = false;
  okfMigrationPreview: OkfMigrationPreview | null = null;
  okfMigrationResult: OkfMigrationResult | null = null;
  okfMigrationError: string | null = null;
  /** Le migrazioni da concludere e i rami da cui partire. */
  okfState: OkfMigrationState | null = null;
  okfStartBranch: string | null = null;
  /** Il ramo di partenza è stato scelto qui: la sezione resta anche se su quel ramo OKF è spento (la migrazione lo accende). */
  okfStartChosen = false;
  /** Il ramo di partenza scelto per una migrazione che non l'ha scritto. */
  okfChosenBase: string | null = null;
  okfEnding: 'merge' | 'abandon' | null = null;
  okfEnded: (OkfMigrationEnded & { how: 'merge' | 'abandon' }) | null = null;
  okfError: string | null = null;
  okfChecking = false;
  okfReport: OkfCheckReport | null = null;
  /** Quante righe la verifica elenca: i totali dicono quante ne restano fuori. */
  readonly okfListMax = 200;

  loadOkf(): void {
    if (!this.projectPath) return;
    this.projectSettingsService.getOkfSettings(this.projectPath).subscribe({
      next: (res) => { this.okfEnabled = !!res?.enabled; this.okfNative = !!res?.native; this.okfMigrated = !!res?.migrated; },
      error: (err) => console.error('Error loading OKF settings:', err)
    });
    this.loadOkfState();
  }

  /** La migrazione da concludere, una alla volta: prima quella del ramo in cui si è. */
  get okfOpen(): OkfOpenMigration | null { return this.okfState?.open?.[0] ?? null; }

  get okfOpenBase(): string | null { return this.okfOpen?.base ?? this.okfChosenBase; }

  private loadOkfState(): void {
    this.projectSettingsService.getOkfMigrationState(this.projectPath).subscribe({
      next: (state) => {
        this.okfState = state;
        this.okfStartBranch = state.current;
        const candidates = state.open[0]?.candidates ?? [];
        this.okfChosenBase = candidates.length === 1 ? candidates[0] : null;
      },
      error: (err) => { this.okfMigrationError = this.okfErrorText(err); }
    });
  }

  private okfErrorText(err: any): string {
    return err?.error?.error || err?.error?.message || err?.message || 'error';
  }

  /** Dopo un cambio di ramo: la barra in alto legge il ramo da currentBranch$, e i metadati OKF sono quelli del ramo nuovo. */
  private okfBranchChanged(): void {
    this.gitService.modernGetBranchStatus(this.projectPath).subscribe({
      next: (branch) => { if (this.projectsService.currentProjects$.value?.path === this.projectPath) this.gitService.currentBranch$.next(branch); },
      error: (err) => console.error('Error reading the branch:', err)
    });
    this.loadOkf();
  }

  /** Il ramo di partenza: il progetto ci si sposta subito, così l'anteprima mostra i suoi documenti. */
  onOkfStartBranch(branch: string): void {
    if (this.okfMigrationBusy || branch === this.okfState?.current) return;
    this.okfMigrationBusy = true;
    this.okfMigrationError = null;
    this.okfMigrationPreview = null;
    this.okfMigrationResult = null;
    this.okfEnded = null;
    this.okfReport = null;
    this.projectSettingsService.startOkfMigrationFrom(this.projectPath, branch).subscribe({
      next: () => { this.okfMigrationBusy = false; this.okfStartChosen = true; this.okfBranchChanged(); },
      error: (err) => {
        this.okfMigrationError = this.okfErrorText(err);
        this.okfStartBranch = this.okfState?.current ?? null;
        this.okfMigrationBusy = false;
      }
    });
  }

  abandonOkfMigration(): void {
    const open = this.okfOpen;
    if (!open || !this.okfOpenBase || this.okfMigrationBusy) return;
    const say = (key: string, params = {}) => this.translate.instant('PROJECT_SETTINGS.' + key, params);
    const data: ConfirmDialogData = {
      title: say('OKF_MIGRATION_ABANDON'),
      message: say('OKF_MIGRATION_ABANDON_CONFIRM', { branch: open.branch, base: this.okfOpenBase })
        + (open.otherCommits.length ? ' ' + say('OKF_MIGRATION_ABANDON_OTHER', { total: open.otherCommits.length }) : ''),
      confirmText: say('OKF_MIGRATION_ABANDON'),
    };
    this.dialog.open(ConfirmDialogComponent, { width: '480px', data }).afterClosed()
      .subscribe(confirmed => { if (confirmed) this.endOkfMigration('abandon'); });
  }

  endOkfMigration(how: 'merge' | 'abandon'): void {
    const open = this.okfOpen;
    if (!open || !this.okfOpenBase || this.okfMigrationBusy) return;
    this.okfMigrationBusy = true;
    this.okfEnding = how;
    this.okfEnded = null;
    this.okfMigrationError = null;
    this.okfMigrationPreview = null;
    this.okfMigrationResult = null;
    const finish = () => { this.okfMigrationBusy = false; this.okfEnding = null; this.okfReport = null; this.okfBranchChanged(); };
    this.projectSettingsService.endOkfMigration(this.projectPath, how,
      { branch: open.branch, base: this.okfOpenBase, tip: open.tip }).subscribe({
      next: (res) => { this.okfEnded = { ...res, how }; finish(); },
      error: (err) => {
        // 409: si è fermata senza cambiare niente; il corpo dice perché e con quali file.
        if (Array.isArray(err?.error?.details)) this.okfEnded = { ...err.error, how };
        else this.okfMigrationError = this.okfErrorText(err);
        finish();
      }
    });
  }

  onOkfChange(): void {
    this.saving = true;
    this.okfError = null;
    this.projectSettingsService.setOkfEnabled(this.projectPath, this.okfEnabled).subscribe({
      next: (res) => {
        this.okfEnabled = !!res?.enabled;
        this.okfNative = !!res?.native;
        if (!this.okfEnabled) this.okfReport = null;
        this.saving = false;
      },
      error: (err) => {
        this.okfError = err?.error?.message || err?.message || 'error';
        this.okfEnabled = !this.okfEnabled;
        this.saving = false;
      }
    });
  }

  /** La prova a secco della migrazione: che cosa cambierebbe. Non scrive nulla. */
  previewOkfMigration(): void {
    if (!this.projectPath || this.okfMigrationBusy) return;
    this.okfMigrationBusy = true;
    this.okfMigrationError = null;
    this.okfMigrationResult = null;
    this.projectSettingsService.previewOkfMigration(this.projectPath, this.okfListMax).subscribe({
      next: (res) => { this.okfMigrationPreview = res; this.okfMigrationBusy = false; },
      error: (err) => {
        this.okfMigrationError = err?.error?.error || err?.error?.message || err?.message || 'error';
        this.okfMigrationBusy = false;
      }
    });
  }

  /** La migrazione: i documenti cambiano su un ramo nuovo, in una sola registrazione. Si parte solo dopo l'anteprima. */
  applyOkfMigration(): void {
    if (!this.projectPath || this.okfMigrationBusy || !this.okfMigrationPreview) return;
    this.okfMigrationBusy = true;
    this.okfMigrationError = null;
    this.projectSettingsService.applyOkfMigration(this.projectPath).subscribe({
      next: (res) => {
        this.okfMigrationResult = res;
        this.okfMigrationPreview = null;
        this.okfMigrationBusy = false;
        this.okfReport = null;
        if (res?.migrated) this.okfBranchChanged();
      },
      error: (err) => {
        // 409: non è partita o non è finita; il corpo dice perché e con quali file.
        if (err?.error && typeof err.error === 'object' && 'migrated' in err.error) this.okfMigrationResult = err.error;
        else this.okfMigrationError = err?.error?.error || err?.error?.message || err?.message || 'error';
        this.okfMigrationBusy = false;
      }
    });
  }

  runOkfCheck(): void {
    this.okfChecking = true;
    this.okfError = null;
    this.projectSettingsService.checkOkf(this.projectPath, this.okfListMax).subscribe({
      next: (res) => { this.okfReport = res; this.okfChecking = false; },
      error: (err) => {
        this.okfError = err?.error?.error || err?.error?.message || err?.message || 'error';
        this.okfChecking = false;
      }
    });
  }

  loadAgentCards(): void {
    if (!this.projectPath) return;
    this.projectSettingsService.getAgentCards(this.projectPath).subscribe({
      next: (res) => this.agentCardsRequire = !!res?.requireToolsAndRuntime,
      error: (err) => console.error('Error loading agent card rules:', err)
    });
  }

  onAgentCardsChange(): void {
    this.saving = true;
    this.agentCardsError = null;
    this.projectSettingsService.setAgentCards(this.projectPath, this.agentCardsRequire).subscribe({
      next: (res) => {
        this.agentCardsRequire = !!res?.requireToolsAndRuntime;
        this.saving = false;
      },
      error: (err) => {
        this.agentCardsError = err?.error?.message || err?.message || 'error';
        this.agentCardsRequire = !this.agentCardsRequire;
        this.saving = false;
      }
    });
  }

  /** Che cosa il grafo del codice fa da solo: due scelte di questa macchina, per progetto (spente di partenza). */
  codeGraphAutoScan = false;
  codeGraphAutoLoad = false;
  codeGraphAutoScanSaving = false;

  loadCodeGraphAutoScan(): void {
    if (!this.projectPath) return;
    this.projectSettingsService.getCodeGraphAutoScanSetting(this.projectPath).subscribe({
      next: res => { this.codeGraphAutoScan = !!res?.enabled; this.codeGraphAutoLoad = !!res?.loadEnabled; },
      error: err => console.error('Error loading code graph automatic settings:', err),
    });
  }

  onCodeGraphAutoScanChange(): void {
    this.saveCodeGraphAutomatic({ enabled: this.codeGraphAutoScan });
  }

  onCodeGraphAutoLoadChange(): void {
    this.saveCodeGraphAutomatic({ loadEnabled: this.codeGraphAutoLoad });
  }

  private saveCodeGraphAutomatic(change: { enabled?: boolean; loadEnabled?: boolean }): void {
    this.codeGraphAutoScanSaving = true;
    this.projectSettingsService.setCodeGraphAutoScanSetting(change, this.projectPath).subscribe({
      next: res => { this.codeGraphAutoScan = !!res?.enabled; this.codeGraphAutoLoad = !!res?.loadEnabled; this.codeGraphAutoScanSaving = false; },
      // Non salvata: le caselle tornano a dire il vero.
      error: err => { console.error('Error saving code graph automatic settings:', err); this.codeGraphAutoScanSaving = false; this.loadCodeGraphAutoScan(); },
    });
  }

  /** Preferenza locale di isolamento: UserDB, non .development.yml. */
  loadAgentWorktrees(): void {
    if (!this.projectPath) return;
    this.projectSettingsService.getAgentWorktreesSetting(this.projectPath).subscribe({
      next: (res) => {
        this.agentUseWorktrees = !!res?.enabled;
        if (res?.slots) this.agentWorktreeSlots = res.slots;
        if (res?.defaultSlots) this.agentWorktreeDefaultSlots = res.defaultSlots;
        if (res?.maxSlots) this.agentWorktreeMaxSlots = res.maxSlots;
      },
      error: (err) => console.error('Error loading agent worktrees setting:', err)
    });
  }

  onAgentWorktreesChange(): void {
    this.saveAgentWorktrees();
  }

  /**
   * Quanti posti di lavoro. È anche il tetto degli agenti che girano insieme: sono la stessa
   * domanda, e per questo qui c'è un numero solo.
   */
  onAgentWorktreeSlotsChange(): void {
    const n = Number(this.agentWorktreeSlots);
    if (!Number.isInteger(n) || n < 1 || n > this.agentWorktreeMaxSlots) {
      // Un numero fuori scala non si manda al server: si rimette quello vero.
      this.loadAgentWorktrees();
      return;
    }
    this.saveAgentWorktrees();
  }

  /** Il nome del CLI, senza le cartelle: quelle appartengono all'ambiente, non al motore. */
  engineLabelKey(engine: MarkAgentEngineId): string {
    switch (engine) {
      case 'copilot': return 'PROJECT_SETTINGS.ENGINE_COPILOT';
      case 'opencode': return 'PROJECT_SETTINGS.ENGINE_OPENCODE';
      case 'claude': return 'PROJECT_SETTINGS.ENGINE_CLAUDE';
      case 'codex': return 'PROJECT_SETTINGS.ENGINE_CODEX';
      default: return 'PROJECT_SETTINGS.ENGINE_NONE';
    }
  }

  harnessLabelKey(target: HarnessTarget): string {
    switch (target) {
      case 'copilot': return 'PROJECT_SETTINGS.HARNESS_COPILOT';
      case 'opencode': return 'PROJECT_SETTINGS.HARNESS_OPENCODE';
      case 'claude': return 'PROJECT_SETTINGS.HARNESS_CLAUDE';
      case 'codex': return 'PROJECT_SETTINGS.HARNESS_CODEX';
      default: return 'PROJECT_SETTINGS.HARNESS_NONE';
    }
  }

  loadHarness(): void {
    if (!this.projectPath) return;
    this.projectSettingsService.getHarness(this.projectPath).subscribe({
      next: (res) => {
        this.harness = res?.target || 'none';
        this.harnessDeclared = !!res?.declared;
        this.lastSavedHarness = this.harness;
        this.harnessModel = this.lastSavedHarnessModel = res?.model || '';
      },
      error: (err) => {
        console.error('Error loading harness setting:', err);
      }
    });
  }

  /**
   * Cambiare harness installa subito i file dove il nuovo harness li vuole, ma NON rimuove
   * quelli del precedente: sono file che stanno in un repository, magari personalizzati o già
   * committati, e cancellarli per un cambio di impostazione sarebbe un danno che nessuno ha
   * chiesto. La UI lo dice, così la cartella rimasta non sembra un errore.
   */
  onHarnessChange(): void {
    if (this.harness === this.lastSavedHarness) return;

    // .development.yml è committato: cambiare ambiente non riguarda solo questa macchina.
    // Si chiede conferma PRIMA di scrivere, e un "no" rimette la scelta com'era.
    const wanted = this.harness;
    const data: ConfirmDialogData = {
      title: this.translate.instant('PROJECT_SETTINGS.HARNESS_SWITCH_CONFIRM_TITLE'),
      message: this.translate.instant('PROJECT_SETTINGS.HARNESS_SWITCH_CONFIRM_MESSAGE', {
        harness: this.translate.instant(this.harnessLabelKey(wanted))
      }),
      confirmText: this.translate.instant('COMMON.CONFIRM'),
    };
    this.dialog.open(ConfirmDialogComponent, { width: '480px', data })
      .afterClosed()
      .subscribe(confirmed => {
        if (!confirmed) {
          this.harness = this.lastSavedHarness;
          return;
        }
        this.saveHarness(wanted);
      });
  }

  private saveHarness(wanted: HarnessTarget): void {
    this.harness = wanted;
    this.savingHarness = true;
    this.projectSettingsService.setHarness(this.harness, this.projectPath).subscribe({
      next: (res) => {
        this.harness = res?.target || this.harness;
        this.harnessDeclared = true;
        this.lastSavedHarness = this.harness;
        // Cambiato il motore, il modello del progetto (che era del motore di prima) non c'è più.
        this.harnessModel = this.lastSavedHarnessModel = res?.model || '';
        this.savingHarness = false;
        // Se il motore segue l'ambiente, ora è un altro: si rilegge invece di indovinarlo.
        this.loadMarkAgentEngine();
      },
      error: (err) => {
        console.error('Error saving harness setting:', err);
        this.savingHarness = false;
        this.loadHarness();   // riallinea allo stato persistito
      }
    });
  }

  private saveAgentWorktrees(): void {
    this.saving = true;
    this.projectSettingsService
      .setAgentWorktreesSetting(this.agentUseWorktrees, this.projectPath, this.agentWorktreeSlots)
      .subscribe({
        next: () => { this.saving = false; },
        error: (err) => {
          console.error('Error saving agent worktrees setting:', err);
          this.saving = false;
          this.loadAgentWorktrees();   // riallinea allo stato persistito
        }
      });
  }

  loadRelaySettings(): void {
    if (!this.projectPath) return;
    this.projectSettingsService.getRelaySettings(this.projectPath).subscribe({
      next: (res) => {
        this.relayUrl = res?.relayUrl || '';
        this.relayUrlSource = res?.relayUrlSource || 'None';
        this.relayHasApiKey = !!res?.hasApiKey;
        this.relayApiKeySource = res?.apiKeySource || 'None';
        this.relayTestSuccess = res?.lastTestSuccess ?? null;
      },
      error: (err) => console.error('Error loading relay settings:', err)
    });
  }

  onRelaySettingsChange(): void {
    if (!this.projectPath) return;
    this.saving = true;
    this.projectSettingsService.setRelaySettings(this.projectPath, {
      relayUrl: this.relayUrl?.trim() || undefined,
      // Campo vuoto = "non sto cambiando la chiave": il server la lascia com'è.
      apiKey: this.relayApiKey?.trim() || undefined,
    }).subscribe({
      next: (res) => {
        this.saving = false;
        this.relayApiKey = '';            // mai tenere il segreto nel campo dopo il salvataggio
        this.relayUrl = res?.relayUrl || '';
        this.relayUrlSource = res?.relayUrlSource || 'None';
        this.relayHasApiKey = !!res?.hasApiKey;
        this.relayApiKeySource = res?.apiKeySource || 'None';
        this.relayTestMessage = '';
        this.relayTestSuccess = null;
      },
      error: (err) => {
        console.error('Error saving relay settings:', err);
        this.saving = false;
        this.relayTestSuccess = false;
        this.relayTestMessage = err?.error?.message || 'Salvataggio fallito.';
        this.loadRelaySettings();          // riallinea allo stato persistito
      }
    });
  }

  clearRelayApiKey(): void {
    if (!this.projectPath) return;
    this.saving = true;
    this.projectSettingsService.setRelaySettings(this.projectPath, {
      relayUrl: this.relayUrl?.trim() || undefined,
      clearApiKey: true,
    }).subscribe({
      next: (res) => {
        this.saving = false;
        this.relayApiKey = '';
        this.relayHasApiKey = !!res?.hasApiKey;
        this.relayApiKeySource = res?.apiKeySource || 'None';
        this.relayTestMessage = '';
        this.relayTestSuccess = null;
      },
      error: (err) => {
        console.error('Error clearing relay api key:', err);
        this.saving = false;
        this.loadRelaySettings();
      }
    });
  }

  testRelay(): void {
    if (!this.projectPath) return;
    this.relayTesting = true;
    this.relayTestMessage = '';
    this.projectSettingsService.testRelaySettings(this.projectPath).subscribe({
      next: (res) => {
        this.relayTesting = false;
        this.relayTestSuccess = !!res?.success;
        this.relayTestMessage = res?.message || '';
      },
      error: (err) => {
        this.relayTesting = false;
        this.relayTestSuccess = false;
        this.relayTestMessage = err?.error?.message || 'Verifica fallita.';
      }
    });
  }

  loadTemplates(): void {
    if (!this.projectPath) return;
    this.projectSettingsService.getTemplates(this.projectPath).subscribe({
      next: (res) => {
        this.projectTemplates = res?.templates || [];
        // La lingua del metodo segue quella del progetto: la sua base, o il primo template.
        const base = this.projectTemplates.find(t => t.kind === 'project') || this.projectTemplates[0];
        this.newMethodLanguage = base?.language || (this.translate.currentLang === 'en' ? 'en' : 'it');
      },
      error: (err) => {
        this.projectTemplates = [];
        this.methodError = err?.error?.error || err?.message || '';
      }
    });
  }

  addMethod(): void {
    const url = (this.newMethodUrl || '').trim();
    if (!url) return;
    this.addingMethod = true;
    this.methodError = '';
    this.methodNotes = [];
    this.projectSettingsService.addTemplate(this.projectPath, url, this.newMethodLanguage, this.newMethodExample).subscribe({
      next: (res) => {
        this.addingMethod = false;
        this.newMethodUrl = '';
        this.methodNotes = [
          this.translate.instant('PROJECT_SETTINGS.TEMPLATE_ADDED', { title: res?.title, version: res?.version }),
          ...(res?.notes || []),
        ];
        this.loadTemplates();
        // Il metodo può aver portato workflow e il documento delle responsabilità.
        this.loadAgentCity();
      },
      error: (err) => {
        this.addingMethod = false;
        this.methodError = err?.error?.error || err?.message || '';
      }
    });
  }

  /** Il nome del tipo di una riga: strato comune, metodo o progetto completo (la demo). */
  templateKindKey(t: ProjectTemplateRow): string {
    if (t.kind === 'project') return 'PROJECT_SETTINGS.TEMPLATE_KIND_PROJECT';
    if (t.kind === 'foundation') return 'PROJECT_SETTINGS.TEMPLATE_KIND_FOUNDATION';
    return 'PROJECT_SETTINGS.TEMPLATE_KIND_METHOD';
  }

  /** «Scarica la teoria»: la copia dalla zona del template, con un commit (M3 dei metodi componibili). */
  addTheory(t: ProjectTemplateRow): void {
    this.addingMethod = true;
    this.methodError = '';
    this.methodNotes = [];
    this.projectSettingsService.addTheory(this.projectPath, t.id).subscribe({
      next: res => {
        this.addingMethod = false;
        this.methodNotes = [this.translate.instant('PROJECT_SETTINGS.TEMPLATE_THEORY_ADDED', { title: res?.title, version: res?.version }), ...(res?.notes || [])];
        this.loadTemplates();
      },
      error: err => { this.addingMethod = false; this.methodError = err?.error?.error || err?.message || ''; },
    });
  }

  /** Stacca il progetto da un template, per sempre: si chiede prima, con quello che vuol dire. */
  detachTemplate(t: ProjectTemplateRow): void {
    const ref = this.dialog.open(ConfirmDialogComponent, {
      width: '480px',
      data: {
        title: this.translate.instant('PROJECT_SETTINGS.TEMPLATE_DETACH_TITLE', { id: t.id }),
        message: this.translate.instant('PROJECT_SETTINGS.TEMPLATE_DETACH_CONFIRM', { id: t.id }),
        confirmText: this.translate.instant('PROJECT_SETTINGS.TEMPLATE_DETACH'),
        cancelText: this.translate.instant('COMMON.CANCEL'),
      },
    });
    ref.afterClosed().subscribe(ok => {
      if (!ok) return;
      this.addingMethod = true;
      this.methodError = '';
      this.methodNotes = [];
      this.projectSettingsService.detachTemplate(this.projectPath, t.id).subscribe({
        next: res => { this.addingMethod = false; this.methodNotes = [res.message]; this.loadTemplates(); },
        error: err => { this.addingMethod = false; this.methodError = err?.error?.error || err?.message || ''; },
      });
    });
  }

  addWorkflowDoc(): void {
    this.agentCityWorkflowDocs = [...this.agentCityWorkflowDocs, ''];
  }

  removeWorkflowDoc(index: number): void {
    const wasWritten = !!(this.agentCityWorkflowDocs[index] || '').trim();
    this.agentCityWorkflowDocs = this.agentCityWorkflowDocs.filter((_, i) => i !== index);
    if (wasWritten) this.onAgentCityChange();
  }

  trackByIndex(index: number): number {
    return index;
  }

  /**
   * «Accendi la città» (C6): la parte degli agenti dei template del progetto, i file della città e le sue skill, con un
   * commit; con <paramref name="guide"/> e la città già accesa, solo la sua documentazione.
   */
  enableAgentCity(guide: boolean): void {
    this.agentCityBusy = true;
    this.agentCityError = '';
    this.agentCityNotes = [];
    this.projectSettingsService.enableAgentCity(this.projectPath, guide, this.translate.currentLang === 'en' ? 'en' : 'it').subscribe({
      next: res => {
        this.agentCityBusy = false;
        this.agentCityNotes = res?.notes || [];
        this.agentCityState.set(this.projectPath, true);
        this.loadAgentCity();
        this.loadMcpToolGroups();
        this.loadTemplates();
      },
      error: err => {
        this.agentCityBusy = false;
        this.agentCityError = err?.error?.error || err?.message || '';
        this.loadAgentCity();
      },
    });
  }

  onAgentCityChange(): void {
    // Da spenta ad accesa: la città arriva con tutto ciò che le serve, come alla creazione del progetto.
    if (this.agentCityEnabled && !this.agentCityWasEnabled) { this.enableAgentCity(false); return; }
    this.saving = true;
    this.projectSettingsService.setAgentCity(this.projectPath, {
      enabled: this.agentCityEnabled,
      ownershipDoc: this.agentCityOwnershipDoc?.trim() || undefined,
      // Elenco vuoto vuol dire «nessun workflow»: si manda sempre, perché il servizio distingue «non toccare» (assente)
      // da «nessuno». Le righe vuote (appena aggiunte, non ancora scritte) non sono workflow.
      workflowDocs: this.agentCityWorkflowDocs.map(d => (d || '').trim()).filter(d => d.length > 0),
      // Solo ciò che questa schermata decide. Il worktree è una preferenza di macchina con un endpoint suo:
      // mandarlo, anche a `false`, scriveva nel `.development.yml` una scelta che nessuno aveva fatto.
    }).subscribe({
      next: (res) => {
        this.saving = false;
        this.agentCityHasRoomSecret = !!res?.hasRoomSecret;
        this.agentCityWasEnabled = !!res?.enabled;
        this.agentCityOwnershipDoc = res?.ownershipDoc || '';
        this.agentCityError = '';
        // Una riga appena aggiunta e ancora vuota resta lì da scrivere: il salvataggio parte anche dal blur di un'altra.
        const pending = this.agentCityWorkflowDocs.filter(d => !(d || '').trim()).length;
        this.agentCityWorkflowDocs = [...(res?.workflowDocs || []), ...Array(pending).fill('')];
        // La toolbar mostra i comandi della città in base a questo flag: allineala
        // subito, altrimenti resterebbe ferma fino alla riapertura del progetto.
        // Il service ignora il salvataggio se riguarda un progetto non aperto.
        this.agentCityState.set(this.projectPath, !!res?.enabled);
        // Gli strumenti degli agenti seguono la città: la loro casella si rilegge.
        this.loadMcpToolGroups();
      },
      error: (err) => {
        console.error('Error saving Agent City settings:', err);
        this.saving = false;
        this.agentCityError = err?.error?.message || err?.error?.title || err?.message || '';
        // Un rifiuto del servizio (400: per esempio lo stesso workflow due volte): le righe restano come le ha scritte la
        // persona, da correggere; il file non è cambiato, quindi la spunta torna com'è nel file (09/11/2026: restava tolta
        // con la città ancora accesa, e la toolbar sembrava sbagliare).
        if (err?.status === 400) { this.agentCityEnabled = this.agentCityWasEnabled; return; }
        // Il salvataggio è fallito: riallinea la UI allo stato PERSISTITO rileggendolo
        // dal server. Niente inversione cieca del checkbox: questo handler è agganciato
        // anche al blur del campo ownership-doc, e lì il toggle non è stato toccato.
        this.loadAgentCity();
      }
    });
  }

  onTextIndexingChange(): void {
    this.saving = true;
    this.projectSettingsService.setTextIndexingSetting(
      this.indexAllTextFilesEnabled,
      this.textFileExtensions,
      this.projectPath
    ).subscribe({
      next: () => {
        this.saving = false;
      },
      error: (error) => {
        console.error('Error saving Text Indexing setting:', error);
        this.saving = false;
        this.indexAllTextFilesEnabled = !this.indexAllTextFilesEnabled;
      }
    });
  }

  onReindexTextFiles(): void {
    this.reindexingText = true;
    this.projectSettingsService.reindexTextFiles(this.serverMessages.connectionId ?? '').subscribe({
      next: () => {
        // Fire-and-forget on the backend; the index rebuilds in the background.
        setTimeout(() => { this.reindexingText = false; }, 1500);
      },
      error: (error) => {
        console.error('Error triggering text reindex:', error);
        this.reindexingText = false;
      }
    });
  }

  onGitHubModeChange(): void {
    console.log('onGitHubModeChange called, githubModeEnabled:', this.githubModeEnabled);
    this.saving = true;
    const mode = this.githubModeEnabled ? 'github' : 'mdexplorer';

    console.log('Setting compatibility mode to:', mode, 'for project:', this.projectPath);
    this.compatibilityService.setCompatibilityMode({
      mode,
      githubOptions: {
        embedImages: false,
        stripInteractive: true,
        preserveEmoji: true
      },
      projectPath: this.projectPath
    }).subscribe({
      next: (response) => {
        console.log('Compatibility mode saved successfully:', mode, response);
        this.saving = false;
      },
      error: (error) => {
        console.error('Error saving compatibility mode:', error);
        this.saving = false;
        // Revert the change on error
        this.githubModeEnabled = !this.githubModeEnabled;
      }
    });
  }

  onIdeChange(): void {
    console.log('onIdeChange called, selectedIde:', this.selectedIde);
    this.saving = true;

    this.ideConfigService.setIdeConfiguration({
      selectedIde: this.selectedIde,
      projectPath: this.projectPath
    }).subscribe({
      next: (response) => {
        console.log('IDE configuration saved successfully:', this.selectedIde, response);
        this.lastSavedIde = this.selectedIde;
        this.saving = false;
      },
      error: (error) => {
        console.error('Error saving IDE configuration:', error);
        this.saving = false;
        // Revert to the last successfully-saved value (works for any number of options)
        this.selectedIde = this.lastSavedIde;
      }
    });
  }

  onRagChange(): void {
    this.saving = true;
    const action$ = this.ragEnabled
      ? this.projectSettingsService.enableRag()
      : this.projectSettingsService.disableRag();

    action$.subscribe({
      next: () => {
        console.log('RAG setting saved:', this.ragEnabled);
        this.saving = false;
        this.projectsService.ragEnabled$.next(this.ragEnabled);
        this.refreshRagStatus();
      },
      error: (error) => {
        console.error('Error saving RAG setting:', error);
        this.saving = false;
        this.ragEnabled = !this.ragEnabled;
      }
    });
  }

  onRagReindex(): void {
    this.ragReindexing = true;
    this.ragProgress = 0;
    this.ragProcessed = 0;
    this.ragTotal = 0;
    this.ragMessage = this.translate.instant('PROJECT_SETTINGS.STARTING_INDEXING');
    this.projectSettingsService.reindexRag(this.projectPath).subscribe({
      next: (response: any) => {
        console.log('RAG reindex started:', response);
        // Progress updates will arrive via SignalR
      },
      error: (error) => {
        console.error('Error triggering RAG reindex:', error);
        this.ragReindexing = false;
        this.ragMessage = this.translate.instant('PROJECT_SETTINGS.ERROR_STARTING_INDEXING');
      }
    });
  }

  onRagClear(): void {
    if (!confirm(this.translate.instant('PROJECT_SETTINGS.DELETE_RAG_CONFIRM'))) {
      return;
    }
    this.saving = true;
    this.projectSettingsService.clearRagIndex(this.projectPath).subscribe({
      next: (response: any) => {
        console.log('RAG index cleared:', response);
        this.saving = false;
        this.ragMessage = this.translate.instant('PROJECT_SETTINGS.CLEARED_CHUNKS', { count: response.chunksDeleted });
        this.refreshRagStatus();
      },
      error: (error) => {
        console.error('Error clearing RAG index:', error);
        this.saving = false;
        this.ragMessage = this.translate.instant('PROJECT_SETTINGS.ERROR_CLEARING_INDEX');
      }
    });
  }

  private refreshRagStatus(): void {
    this.projectSettingsService.getRagStatus().subscribe({
      next: (response) => {
        this.ragEnabled = response.enabled;
        this.ragModelInstalled = response.modelInstalled;
        this.ragModelLoaded = response.modelLoaded;
        this.ragChunksCount = response.chunksCount || 0;
        this.ragEmbeddedCount = response.embeddedCount || 0;
      }
    });
  }

  // ── Apps tab ──────────────────────────────

  loadAppsConfig(): void {
    this.appsLoading = true;
    console.log('[ProjectSettings] loadAppsConfig — projectPath:', this.projectPath);
    this.externalAppsService.getConfig(this.projectPath).subscribe({
      next: (config) => {
        console.log('[ProjectSettings] apps config loaded:', config);
        this.appDefinitions = config.apps || [];
        this.appsTree = config.tree || [];
        this.appsLoading = false;
        console.log('[ProjectSettings] appsTree:', this.appsTree.length, 'appDefinitions:', this.appDefinitions.length);
      },
      error: (err) => {
        console.error('[ProjectSettings] Error loading apps config:', err);
        this.appDefinitions = [];
        this.appsTree = [];
        this.appsLoading = false;
      }
    });
  }

  getAppName(appId: string): string {
    const app = this.appDefinitions.find(a => a.id === appId);
    return app?.name || appId;
  }

  getAppIcon(appId: string): string {
    const app = this.appDefinitions.find(a => a.id === appId);
    return app?.icon || 'apps';
  }

  getCategories(): MdeTreeNode[] {
    return this.appsTree.filter(n => n.type === 'category');
  }

  openCatalogPicker(): void {
    const existingIds = this.appDefinitions.map(a => a.id);
    const ref = this.dialog.open(CatalogPickerDialogComponent, {
      width: '560px',
      data: { existingAppIds: existingIds }
    });

    ref.afterClosed().subscribe((selected: StoreCatalogApp | null) => {
      if (!selected) return;

      // Convert StoreCatalogApp to MdeAppDefinition
      const newApp: MdeAppDefinition = {
        id: selected.id,
        name: selected.name,
        description: selected.description || '',
        icon: selected.icon || 'apps',
        executable: '',
        args: selected.defaultArgs || [],
        singleton: true
      };

      this.appDefinitions.push(newApp);
      this.appsTree.push({ type: 'app', appId: selected.id });

      // Save full config (apps + tree) in one call
      this.saveAppsTree();
    });
  }

  addCategory(): void {
    const name = prompt(this.translate.instant('PROJECT_SETTINGS.CATEGORY_NAME_PROMPT'));
    if (!name || !name.trim()) return;

    const cat: MdeTreeNode = {
      type: 'category',
      id: 'cat-' + Date.now(),
      name: name.trim(),
      icon: 'folder',
      children: []
    };
    this.appsTree.push(cat);
    this.saveAppsTree();
  }

  deleteCategory(cat: MdeTreeNode): void {
    // Move children to root level
    if (cat.children && cat.children.length > 0) {
      for (const child of cat.children) {
        this.appsTree.push(child);
      }
    }
    this.appsTree = this.appsTree.filter(n => n !== cat);
    this.saveAppsTree();
  }

  startRenameCategory(cat: MdeTreeNode): void {
    this.editingCategoryId = cat.id!;
    this.editingCategoryName = cat.name || '';
  }

  confirmRenameCategory(cat: MdeTreeNode): void {
    if (this.editingCategoryName.trim()) {
      cat.name = this.editingCategoryName.trim();
      this.saveAppsTree();
    }
    this.editingCategoryId = null;
  }

  cancelRenameCategory(): void {
    this.editingCategoryId = null;
  }

  moveAppToCategory(appNode: MdeTreeNode, targetCat: MdeTreeNode): void {
    // Remove from root
    this.appsTree = this.appsTree.filter(n => n !== appNode);
    // Remove from any other category
    for (const cat of this.getCategories()) {
      if (cat.children) {
        cat.children = cat.children.filter(c => c.appId !== appNode.appId);
      }
    }
    // Add to target
    if (!targetCat.children) targetCat.children = [];
    targetCat.children.push({ type: 'app', appId: appNode.appId });
    this.saveAppsTree();
  }

  moveAppToRoot(cat: MdeTreeNode, childNode: MdeTreeNode): void {
    if (cat.children) {
      cat.children = cat.children.filter(c => c !== childNode);
    }
    this.appsTree.push({ type: 'app', appId: childNode.appId });
    this.saveAppsTree();
  }

  removeApp(appId: string): void {
    const appName = this.getAppName(appId);
    if (!confirm(this.translate.instant('PROJECT_SETTINGS.REMOVE_APP_CONFIRM', { name: appName }))) return;

    // Remove from tree (root + categories)
    this.appsTree = this.appsTree.filter(n => !(n.type === 'app' && n.appId === appId));
    for (const cat of this.getCategories()) {
      if (cat.children) {
        cat.children = cat.children.filter(c => c.appId !== appId);
      }
    }
    // Remove from definitions
    this.appDefinitions = this.appDefinitions.filter(a => a.id !== appId);

    // Save full config (apps + tree) in one call
    this.saveAppsTree();
  }

  saveAppsTree(): void {
    this.appsSaving = true;
    this.appsSavedMessage = '';
    const config: MdeAppsConfig = {
      version: '2',
      apps: this.appDefinitions,
      tree: this.appsTree
    };
    this.externalAppsService.saveConfig(config, this.projectPath).subscribe({
      next: () => {
        this.appsSaving = false;
        this.appsSavedMessage = this.translate.instant('PROJECT_SETTINGS.SAVED');
        this.refreshTree();
        setTimeout(() => this.appsSavedMessage = '', 3000);
      },
      error: (err) => {
        console.error('Error saving config:', err);
        this.appsSaving = false;
        this.appsSavedMessage = this.translate.instant('PROJECT_SETTINGS.ERROR_SAVING');
      }
    });
  }

  private refreshTree(): void {
    // Refresh md-tree solo se siamo dentro un progetto aperto (connectionId registrato)
    if (this.serverMessages.connectionId) {
      this.mdFileService.loadAll(null, null);
    }
  }

  close(): void {
    this.dialogRef.close();
  }

  // ============================================================
  //   Knowledge Graph (Neo4j) — tab logic
  // ============================================================
  loadKgSettings(): void {
    if (!this.projectId) return;
    this.kgLoading = true;
    this.projectSettingsService.getKgSettings(this.projectId).subscribe({
      next: (r) => {
        this.kgEnabled = !!r.enabled;
        this.kgUri = r.uri || 'bolt://localhost:7687';
        this.kgDatabase = r.database || 'neo4j';
        this.kgUsername = r.username || 'neo4j';
        this.kgHasPassword = !!r.hasPassword;
        this.kgPassword = '';
        this.kgSyncOnTocGeneration = r.syncOnTocGeneration !== false;
        this.kgSyncOnKgFileSave = r.syncOnKgFileSave !== false;
        if (r.lastTestSuccess === true) {
          this.kgTestMessage = this.translate.instant('PROJECT_SETTINGS.KG_TEST_OK_PREVIOUS');
          this.kgTestSuccess = true;
        } else if (r.lastTestSuccess === false) {
          this.kgTestMessage = this.translate.instant('PROJECT_SETTINGS.KG_TEST_FAIL_PREVIOUS');
          this.kgTestSuccess = false;
        }
        this.kgLoading = false;
        if (this.kgEnabled && this.kgHasPassword) {
          this.loadKgState();
        }
      },
      error: (err) => {
        console.error('Error loading KG settings:', err);
        this.kgLoading = false;
      }
    });
  }

  onKgEnabledChange(): void {
    // No immediate save — user must click Save to apply (so password and other fields go together).
    // If user just turned it off, persist immediately (no other state to gather).
    if (!this.kgEnabled) {
      this.onSaveKgSettings();
    }
  }

  onTestKgConnection(): void {
    this.kgTesting = true;
    this.kgTestMessage = '';
    this.projectSettingsService.testKgConnection({
      projectId: this.projectId,
      uri: this.kgUri,
      database: this.kgDatabase,
      username: this.kgUsername,
      password: this.kgPassword || (this.kgHasPassword ? '********' : '')
    }).subscribe({
      next: (r) => {
        this.kgTesting = false;
        this.kgTestSuccess = !!r.success;
        if (r.success) {
          this.kgTestMessage = this.translate.instant('PROJECT_SETTINGS.KG_TEST_OK', { ms: r.latencyMs });
        } else {
          this.kgTestMessage = this.translate.instant('PROJECT_SETTINGS.KG_TEST_FAIL', { error: r.error || 'unknown' });
        }
      },
      error: (err) => {
        this.kgTesting = false;
        this.kgTestSuccess = false;
        this.kgTestMessage = this.translate.instant('PROJECT_SETTINGS.KG_TEST_FAIL', { error: err?.message || 'http error' });
      }
    });
  }

  onSaveKgSettings(): void {
    this.kgSaving = true;
    this.projectSettingsService.saveKgSettings(this.projectId, {
      enabled: this.kgEnabled,
      uri: this.kgUri,
      database: this.kgDatabase,
      username: this.kgUsername,
      password: this.kgPassword || '',
      syncOnTocGeneration: this.kgSyncOnTocGeneration,
      syncOnKgFileSave: this.kgSyncOnKgFileSave
    }).subscribe({
      next: () => {
        this.kgSaving = false;
        if (this.kgPassword) {
          this.kgHasPassword = true;
          this.kgPassword = '';
        }
        if (this.kgEnabled && this.kgHasPassword) {
          this.loadKgState();
        }
      },
      error: (err) => {
        this.kgSaving = false;
        console.error('Error saving KG settings:', err);
      }
    });
  }

  loadKgState(): void {
    this.projectSettingsService.getKgState(this.projectId).subscribe({
      next: (r) => {
        this.kgStateTotals = r.totals;
        this.kgPerNamespace = r.perNamespace || [];
        this.kgStateLoaded = true;
      },
      error: (err) => {
        console.error('Error loading KG state:', err);
        this.kgStateLoaded = false;
      }
    });
  }

  onSyncKgProject(): void {
    this.kgSyncing = true;
    this.kgSyncMessage = '';
    this.kgSyncErrors = [];
    this.projectSettingsService.syncKgProject(this.projectId).subscribe({
      next: (r) => {
        this.kgSyncing = false;
        const results = r.results || [];
        const ok = results.filter((x: any) => !x.error && !x.skipped).length;
        const skipped = results.filter((x: any) => x.skipped).length;
        const failed = results.filter((x: any) => x.error).length;
        this.kgSyncMessage = this.translate.instant('PROJECT_SETTINGS.KG_SYNC_DONE', {
          ok, skipped, failed, total: results.length
        });
        this.kgSyncErrors = results.filter((x: any) => x.error);
        this.loadKgState();
      },
      error: (err) => {
        this.kgSyncing = false;
        this.kgSyncMessage = this.translate.instant('PROJECT_SETTINGS.KG_SYNC_FAILED', {
          error: err?.error?.error || err?.message || 'http error'
        });
      }
    });
  }

  onResetKg(): void {
    if (!confirm(this.translate.instant('PROJECT_SETTINGS.KG_RESET_CONFIRM'))) return;
    this.kgResetting = true;
    this.kgSyncMessage = '';
    this.projectSettingsService.resetKg(this.projectId).subscribe({
      next: () => {
        this.kgResetting = false;
        this.kgSyncMessage = this.translate.instant('PROJECT_SETTINGS.KG_RESET_DONE');
        this.kgSyncErrors = [];
        this.loadKgState();
      },
      error: (err) => {
        this.kgResetting = false;
        this.kgSyncMessage = this.translate.instant('PROJECT_SETTINGS.KG_RESET_FAILED', {
          error: err?.error?.error || err?.message || 'http error'
        });
      }
    });
  }

  // ============================================================
  //   Apache Jena Fuseki — tab logic (specchio del blocco KG/Neo4j)
  // ============================================================
  loadFusekiSettings(): void {
    if (!this.projectId) return;
    this.fsLoading = true;
    this.projectSettingsService.getFusekiSettings(this.projectId).subscribe({
      next: (r) => {
        this.fsEnabled = !!r.enabled;
        this.fsUri = r.uri || 'http://localhost:3030';
        this.fsDataset = r.dataset || '';
        this.fsDefaultDataset = r.defaultDataset || '';
        this.fsUsername = r.username || '';
        this.fsHasPassword = !!r.hasPassword;
        this.fsPassword = '';
        this.fsSyncOnTocGeneration = r.syncOnTocGeneration !== false;
        this.fsSyncOnKgFileSave = r.syncOnKgFileSave !== false;
        if (r.lastTestSuccess === true) {
          this.fsTestMessage = this.translate.instant('PROJECT_SETTINGS.FUSEKI_TEST_OK_PREVIOUS');
          this.fsTestSuccess = true;
        } else if (r.lastTestSuccess === false) {
          this.fsTestMessage = this.translate.instant('PROJECT_SETTINGS.FUSEKI_TEST_FAIL_PREVIOUS');
          this.fsTestSuccess = false;
        }
        this.fsLoading = false;
      },
      error: (err) => {
        console.error('Error loading Fuseki settings:', err);
        this.fsLoading = false;
      }
    });
  }

  onFusekiEnabledChange(): void {
    if (!this.fsEnabled) {
      this.onSaveFusekiSettings();
    }
  }

  onTestFusekiConnection(autoCreate: boolean = false): void {
    this.fsTesting = true;
    this.fsTestMessage = '';
    this.projectSettingsService.testFusekiConnection({
      projectId: this.projectId,
      uri: this.fsUri,
      dataset: this.fsDataset,
      username: this.fsUsername,
      password: this.fsPassword || (this.fsHasPassword ? '********' : ''),
      autoCreateDataset: autoCreate
    }).subscribe({
      next: (r) => {
        this.fsTesting = false;
        this.fsTestSuccess = !!r.success;
        if (r.success) {
          if (r.datasetCreated) {
            this.fsTestMessage = this.translate.instant('PROJECT_SETTINGS.FUSEKI_TEST_OK_DATASET_CREATED', {
              dataset: r.dataset, ms: r.latencyMs
            });
          } else {
            this.fsTestMessage = this.translate.instant('PROJECT_SETTINGS.FUSEKI_TEST_OK', {
              dataset: r.dataset, ms: r.latencyMs
            });
          }
        } else if (r.serverReachable && !r.datasetExists) {
          this.fsTestMessage = this.translate.instant('PROJECT_SETTINGS.FUSEKI_TEST_DATASET_MISSING', {
            dataset: r.dataset
          });
        } else {
          this.fsTestMessage = this.translate.instant('PROJECT_SETTINGS.FUSEKI_TEST_FAIL', {
            error: r.error || 'unknown'
          });
        }
      },
      error: (err) => {
        this.fsTesting = false;
        this.fsTestSuccess = false;
        this.fsTestMessage = this.translate.instant('PROJECT_SETTINGS.FUSEKI_TEST_FAIL', {
          error: err?.message || 'http error'
        });
      }
    });
  }

  onCreateFusekiDataset(): void {
    // Test + auto-create in un colpo solo
    this.onTestFusekiConnection(true);
  }

  onSaveFusekiSettings(): void {
    this.fsSaving = true;
    this.projectSettingsService.saveFusekiSettings(this.projectId, {
      enabled: this.fsEnabled,
      uri: this.fsUri,
      dataset: this.fsDataset,
      username: this.fsUsername,
      password: this.fsPassword || '',
      syncOnTocGeneration: this.fsSyncOnTocGeneration,
      syncOnKgFileSave: this.fsSyncOnKgFileSave
    }).subscribe({
      next: (r) => {
        this.fsSaving = false;
        if (r.dataset) {
          this.fsDataset = r.dataset; // server può aver sanitizzato
        }
        if (this.fsPassword) {
          this.fsHasPassword = true;
          this.fsPassword = '';
        }
      },
      error: (err) => {
        this.fsSaving = false;
        console.error('Error saving Fuseki settings:', err);
      }
    });
  }

  // ============================================================
  //   Atlassian (Jira/Confluence) — tab logic
  // ============================================================
  loadAtlassianSettings(): void {
    if (!this.projectId) return;
    this.atlLoading = true;
    this.projectSettingsService.getAtlassianSettings(this.projectId).subscribe({
      next: (r) => {
        this.atlEnabled = !!r.enabled;
        this.atlBaseUrl = r.jiraBaseUrl || '';
        this.atlProjectKeys = (r.jiraProjectKeys || []).join(', ');
        this.atlConfluenceBaseUrl = r.confluenceBaseUrl || '';
        this.atlConfluenceBaseUrlEffective = r.confluenceBaseUrlEffective || '';
        this.atlConfluenceSpaceKeys = (r.confluenceSpaceKeys || []).join(', ');
        this.atlEmail = r.email || '';
        this.atlHasToken = !!r.hasToken;
        this.atlToken = '';
        if (r.lastTestSuccess === true) {
          this.atlTestMessage = this.translate.instant('PROJECT_SETTINGS.ATLASSIAN_TEST_OK_PREVIOUS');
          this.atlTestSuccess = true;
        } else if (r.lastTestSuccess === false) {
          this.atlTestMessage = this.translate.instant('PROJECT_SETTINGS.ATLASSIAN_TEST_FAIL_PREVIOUS');
          this.atlTestSuccess = false;
        }
        this.atlLoading = false;
      },
      error: (err) => {
        console.error('Error loading Atlassian settings:', err);
        this.atlLoading = false;
      }
    });
  }

  onAtlassianEnabledChange(): void {
    // Persist immediately when turning off; otherwise wait for explicit Save
    // so the token and shared config travel together.
    if (!this.atlEnabled) {
      this.onSaveAtlassianSettings();
    }
  }

  private parseProjectKeys(): string[] {
    return (this.atlProjectKeys || '')
      .split(',')
      .map(k => k.trim())
      .filter(k => k.length > 0);
  }

  private parseConfluenceSpaceKeys(): string[] {
    return (this.atlConfluenceSpaceKeys || '')
      .split(',')
      .map(k => k.trim())
      .filter(k => k.length > 0);
  }

  onTestAtlassianConnection(): void {
    this.atlTesting = true;
    this.atlTestMessage = '';
    this.projectSettingsService.testAtlassianConnection({
      projectId: this.projectId,
      jiraBaseUrl: this.atlBaseUrl,
      email: this.atlEmail,
      apiToken: this.atlToken || (this.atlHasToken ? '********' : '')
    }).subscribe({
      next: (r) => {
        this.atlTesting = false;
        this.atlTestSuccess = !!r.success;
        if (r.success) {
          this.atlTestMessage = this.translate.instant('PROJECT_SETTINGS.ATLASSIAN_TEST_OK', {
            name: r.displayName || '', ms: r.latencyMs
          });
        } else {
          this.atlTestMessage = this.translate.instant('PROJECT_SETTINGS.ATLASSIAN_TEST_FAIL', {
            error: r.error || 'unknown'
          });
        }
      },
      error: (err) => {
        this.atlTesting = false;
        this.atlTestSuccess = false;
        this.atlTestMessage = this.translate.instant('PROJECT_SETTINGS.ATLASSIAN_TEST_FAIL', {
          error: err?.error?.error || err?.message || 'http error'
        });
      }
    });
  }

  onSaveAtlassianSettings(): void {
    this.atlSaving = true;
    this.projectSettingsService.saveAtlassianSettings(this.projectId, {
      enabled: this.atlEnabled,
      jiraBaseUrl: this.atlBaseUrl,
      jiraProjectKeys: this.parseProjectKeys(),
      confluenceBaseUrl: this.atlConfluenceBaseUrl,
      confluenceSpaceKeys: this.parseConfluenceSpaceKeys(),
      email: this.atlEmail,
      apiToken: this.atlToken || ''
    }).subscribe({
      next: () => {
        this.atlSaving = false;
        if (this.atlToken) {
          this.atlHasToken = true;
          this.atlToken = '';
        }
        // Refresh the derived/effective Confluence base URL after save.
        this.loadAtlassianSettings();
      },
      error: (err) => {
        this.atlSaving = false;
        console.error('Error saving Atlassian settings:', err);
      }
    });
  }

  // ============================================================
  //   Redmine — tab logic
  // ============================================================
  loadRedmineSettings(): void {
    if (!this.projectId) return;
    this.rmLoading = true;
    this.projectSettingsService.getRedmineSettings(this.projectId).subscribe({
      next: (r) => {
        this.rmEnabled = !!r.enabled;
        this.rmBaseUrl = r.baseUrl || '';
        this.rmProjects = (r.projects || []).join(', ');
        this.rmTextFormatting = r.textFormatting || '';
        this.rmHasKey = !!r.hasKey;
        this.rmApiKey = '';
        if (r.lastTestSuccess === true) {
          this.rmTestMessage = this.translate.instant('PROJECT_SETTINGS.REDMINE_TEST_OK_PREVIOUS');
          this.rmTestSuccess = true;
        } else if (r.lastTestSuccess === false) {
          this.rmTestMessage = this.translate.instant('PROJECT_SETTINGS.REDMINE_TEST_FAIL_PREVIOUS');
          this.rmTestSuccess = false;
        }
        this.rmLoading = false;
      },
      error: (err) => {
        this.rmLoading = false;
        this.rmSaveError = err?.error?.error || err?.message || 'http error';
      }
    });
  }

  onRedmineEnabledChange(): void {
    // Spegnere si salva subito; accendere aspetta «Salva», così chiave e configurazione viaggiano insieme.
    if (!this.rmEnabled) {
      this.onSaveRedmineSettings();
    }
  }

  onTestRedmineConnection(): void {
    this.rmTesting = true;
    this.rmTestMessage = '';
    this.projectSettingsService.testRedmineConnection({
      projectId: this.projectId,
      baseUrl: this.rmBaseUrl,
      apiKey: this.rmApiKey || (this.rmHasKey ? '********' : '')
    }).subscribe({
      next: (r) => {
        this.rmTesting = false;
        this.rmTestSuccess = !!r.success;
        this.rmTestMessage = r.success
          ? this.translate.instant('PROJECT_SETTINGS.REDMINE_TEST_OK', { name: r.user?.name || r.user?.login || '', ms: r.latencyMs })
          : this.translate.instant('PROJECT_SETTINGS.REDMINE_TEST_FAIL', { error: r.error || 'unknown' });
      },
      error: (err) => {
        this.rmTesting = false;
        this.rmTestSuccess = false;
        this.rmTestMessage = this.translate.instant('PROJECT_SETTINGS.REDMINE_TEST_FAIL', {
          error: err?.error?.error || err?.message || 'http error'
        });
      }
    });
  }

  onSaveRedmineSettings(): void {
    this.rmSaving = true;
    this.rmSaveError = '';
    this.projectSettingsService.saveRedmineSettings(this.projectId, {
      enabled: this.rmEnabled,
      baseUrl: this.rmBaseUrl,
      projects: (this.rmProjects || '').split(',').map(p => p.trim()).filter(p => p.length > 0),
      textFormatting: this.rmTextFormatting,
      apiKey: this.rmApiKey || ''
    }).subscribe({
      next: () => {
        this.rmSaving = false;
        if (this.rmApiKey) {
          this.rmHasKey = true;
          this.rmApiKey = '';
        }
      },
      error: (err) => {
        this.rmSaving = false;
        this.rmSaveError = err?.error?.error || err?.message || 'http error';
      }
    });
  }
}
