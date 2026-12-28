import { AfterViewInit, ChangeDetectorRef, Component, ElementRef, EventEmitter, HostListener, Input, NgZone, OnDestroy, OnInit, Output, ViewChild } from '@angular/core';
import { MdFile } from '../../models/md-file';
import { MdFileService } from '../../services/md-file.service';
import { DomSanitizer } from '@angular/platform-browser';
import { BehaviorSubject, Observable, Subject, timer, combineLatest } from 'rxjs';
import { takeUntil, debounceTime, distinctUntilChanged, map, filter } from 'rxjs/operators';

import { MdServerMessagesService } from '../../../signalR/services/server-messages.service';
import { MatLegacyDialog as MatDialog } from '@angular/material/legacy-dialog';
import { WorkflowSettingsDialogComponent } from '../workflow-settings-dialog/workflow-settings-dialog.component';
import { WorkflowStartDialogComponent } from '../workflow-start-dialog/workflow-start-dialog.component';
import { IndexingStateService } from '../../services/indexing-state.service';
import { FileEventsService } from '../../services/file-events.service';
import { DocumentRefreshService } from '../../services/document-refresh.service';
import { P2PService, PeerStatus, P2PFileInfo } from '../../../services/p2p.service';
import { MatLegacySnackBar as MatSnackBar } from '@angular/material/legacy-snack-bar';
import { ProjectsService } from '../../services/projects.service';
import { ProjectSettingsService, DocumentLabel } from '../../../projects/services/project-settings.service';
import { MdNavigationService } from '../../services/md-navigation.service';
import { HttpClient } from '@angular/common/http';
import { TranslateService } from '@ngx-translate/core';
import { DiffRequest, DiffViewerService } from '../../services/diff-viewer.service';
import { ChatHistoryService } from '../../../services/chat-history.service';
import { RootReviewService } from '../../services/root-review.service';
import { AgentTakeOverGuideService } from '../../services/agent-take-over-guide.service';
import { ReviewContextService } from '../../services/review-context.service';
import { AgentWorkspaceService } from '../../services/agent-workspace.service';
import { WorkingChangesService } from '../../services/working-changes.service';
import { ThemeService } from '../../../services/theme.service';
import { DetachedWindowsService } from '../../services/detached-windows.service';
import { AiSelectionDialogComponent } from '../dialogs/ai-selection-dialog/ai-selection-dialog.component';

// Content state interface for managing loading, error, and success states
interface ContentState {
  status: 'idle' | 'loading' | 'loaded' | 'error' | 'indexing' | 'deleted';
  currentPath?: string;
  errorMessage?: string;
  deletedFileName?: string;
  isIndexing?: boolean;
  loadingStartTime?: Date;
  retryCount?: number;
}


@Component({
  selector: 'app-main-content',
  templateUrl: './main-content.component.html',
  styleUrls: ['./main-content.component.scss']
})
export class MainContentComponent implements OnInit, AfterViewInit, OnDestroy {
  @ViewChild('iframe', { static: false }) iframe: ElementRef<HTMLIFrameElement>;
  public classForContent: string = "hundredPercentContent";

  // Legacy properties for backward compatibility
  mdFile: MdFile;
  html: string;
  htmlSource: string = '../welcome.html';

  /** La fascia sopra il documento: etichette lette dai suoi metadati dal servizio; spegnibile dalle impostazioni di progetto. */
  documentLabels: DocumentLabel[] = [];
  private documentLabelsEnabled = true;
  /** Il documento aperto, se è quello di un workflow (<nome>.workflow.md): dalla fascia si aprono le sue impostazioni. */
  workflowDocument: string | null = null;
  private documentLabelsFor = '';

  // ---- la differenza di un file, mostrata QUI e non nella barra laterale ----

  /** Cosa si sta guardando. `null` = si torna al documento. */
  diffRequest: DiffRequest | null = null;
  /** La cronologia delle chat è aperta qui, al posto del documento (sprint 2026-11-24-Chat-Memorizzate, F6). */
  chatHistoryOpen = false;
  /** La revisione dei file delle radici cambiati da MarkAgent (Modifiche-Da-Approvare, D9). */
  rootReviewOpen = false;

  /** L'agente di cui si sta guardando il lavoro (null = il proprio). */
  reviewAgent: string | null = null;
  /** Il documento mostrato dalla copia di un agente, se ce n'è uno. */
  agentDocument: { agent: string; path: string } | null = null;
  private sourceBeforeAgent: any = '';
  /** Il documento reso con le parti cambiate (tab delle differenze, clic su un markdown), e che cosa c'era prima. */
  private changesDocument: DiffRequest | null = null;
  private changesSource = '';
  private sourceBeforeChanges: any = '';

  /** «Torna al mio lavoro»: si esce dal lavoro dell'agente. */
  backToMyWork(): void {
    const agent = this.agentWorkspace.inside;
    const projectPath = this.projectsService.currentProjects$.value?.path || '';
    this.agentWorkspace.leave().subscribe({
      next: published => {
        // Uscito davvero (null = annullato): se la consegna dell'agente aspetta ancora, Mark ricorda di autorizzarla.
        if (published !== null && agent) this.takeOverGuide.remindToApprove(projectPath, agent);
        if (published?.length) this.snackBar.open(
          this.translate.instant('MAIN_CONTENT.AGENT_STRIP_PUBLISHED', { repos: published.join(', ') }),
          this.translate.instant('COMMON.CLOSE'), { duration: 7000 });
      },
      error: err => this.snackBar.open(
        err?.error?.error || this.translate.instant('MAIN_CONTENT.AGENT_STRIP_LEAVE_FAILED'),
        this.translate.instant('COMMON.CLOSE'), { duration: 9000 }),
    });
  }

  /** La finestra lavora dentro la copia dell'agente (albero e documenti sono i suoi), non la sta solo guardando. */
  /** Entrata o uscita in corso: la striscia lo dice e il pulsante non si può ripremere. */
  get workspaceBusy(): { what: string; agent: string } | null {
    return this.agentWorkspace.busy$.value;
  }

  /** D20: il giro nella cui copia lavora la finestra. */
  get insideRound(): { roundId: string; title: string; branch: string } | null {
    return this.agentWorkspace.insideRound$.value;
  }

  /** D20: «Torna al progetto» dalla copia del giro; il lavoro non salvato resta nella copia. */
  leaveRound(): void {
    this.agentWorkspace.leaveRound().subscribe({
      error: err => this.snackBar.open(err?.error?.error || this.translate.instant('MAIN_CONTENT.ROUND_LEAVE_FAILED'),
        this.translate.instant('COMMON.CLOSE'), { duration: 9000 }),
    });
  }

  get insideAgentCopy(): boolean {
    return !!this.agentWorkspace.inside;
  }

  get insideBranch(): string {
    return this.agentWorkspace.insideBranch || '';
  }

  /** L'agente sta rilavorando in questa copia: la striscia lo dice, e non si esce né si rilancia. */
  get rerunningAgent(): string | null {
    return this.agentWorkspace.rerunning$.value;
  }

  /** «Riesegui l'agente»: l'agente rifà il suo incarico in questa copia, con la scheda di questa copia. */
  rerunAgentHere(): void {
    this.agentWorkspace.rerun().subscribe({
      error: err => this.snackBar.open(
        err?.error?.error || this.translate.instant('MAIN_CONTENT.AGENT_RERUN_FAILED'),
        this.translate.instant('COMMON.CLOSE'), { duration: 12000 }),
    });
  }
  diffText = '';
  diffLoading = false;
  diffError = '';

  /** Le righe del diff, per colorarle senza una libreria. */
  diffLines(): { text: string; kind: string }[] {
    return (this.diffText || '').split('\n').map(text => ({
      text,
      kind: text.startsWith('+++') || text.startsWith('---') ? 'meta'
          : text.startsWith('@@') ? 'hunk'
          : text.startsWith('+') ? 'add'
          : text.startsWith('-') ? 'del'
          : text.startsWith('diff ') || text.startsWith('index ') ? 'meta'
          : 'ctx',
    }));
  }

  /** Il diff di un documento (markdown o testo) va a capo: è prosa, non codice. */
  isProseDiff(): boolean {
    return /\.(md|markdown|txt)$/i.test(this.diffRequest?.path || '');
  }

  closeDiff(): void {
    this.diffViewer.close();
  }

  /**
   * Il documento markdown reso, con le parti cambiate nei riquadri «Prima / Dopo»: lo compone il servizio
   * (api/MdExplorerChanges/render), qui si punta la pagina. Il percorso parte dalla radice, submodule compreso,
   * così i collegamenti relativi del documento funzionano.
   */
  private showRenderedChanges(request: DiffRequest): void {
    this.diffRequest = null;
    this.diffText = '';
    this.diffError = '';
    if (!this.changesDocument) this.sourceBeforeChanges = this.htmlSource;
    this.changesDocument = request;
    const path = (request.repo ? request.repo.replace(/\/+$/, '') + '/' : '') + request.path;
    const query = new URLSearchParams({
      projectPath: request.projectPath || '',
      agent: request.agent || '',
      repo: request.repo || '',
      oldPath: request.oldPath || '',
      time: String(new Date().getTime() / 1000),
      connectionId: this.monitorMDService.connectionId || '',
      theme: this.themeService.getResolvedTheme(),
    });
    this.changesSource = `../api/MdExplorerChanges/render/${this.cleanRelativePath(path)}?${query.toString()}`;
    this.htmlSource = this.changesSource;
    this.ref.detectChanges();
  }

  /** Chiusa la vista delle differenze, torna ciò che c'era — se nel frattempo non si è aperto altro. */
  private leaveRenderedChanges(): void {
    if (!this.changesDocument) return;
    const stillThere = this.htmlSource === this.changesSource;
    this.changesDocument = null;
    this.changesSource = '';
    if (stillThere) {
      if (this.contentState$.value.currentPath) this.retry();
      else this.htmlSource = this.sourceBeforeChanges;
    }
    this.sourceBeforeChanges = '';
  }
  public _HideIFrame = false;

  // New state management properties
  private destroy$ = new Subject<void>();
  private contentState$ = new BehaviorSubject<ContentState>({
    status: 'idle',
    retryCount: 0
  });

  // Public observables for template binding
  public readonly isLoading$: Observable<boolean>;
  public readonly hasError$: Observable<boolean>;
  public readonly errorMessage$: Observable<string>;
  public readonly currentState$: Observable<ContentState>;

  // Performance tracking
  private loadingStartTime?: Date;
  private maxRetries = 3;
  private retryDelay = 1000; // Start with 1 second delay
  private iframeListenersAdded = false;
  
  // Layout tracking - RIMOSSO, usiamo solo CSS

  constructor(
    private service: MdFileService,
    private sanitizer: DomSanitizer,
    private monitorMDService: MdServerMessagesService,
    public dialog: MatDialog,
    private ref: ChangeDetectorRef,
    private indexingStateService: IndexingStateService,
    private fileEventsService: FileEventsService,
    private documentRefreshService: DocumentRefreshService,
    private p2pService: P2PService,
    private snackBar: MatSnackBar,
    private projectsService: ProjectsService,
    private http: HttpClient,
    private translate: TranslateService,
    private themeService: ThemeService,
    private diffViewer: DiffViewerService,
    private chatHistory: ChatHistoryService,
    private rootReview: RootReviewService,
    private workingChanges: WorkingChangesService,
    private navService: MdNavigationService,
    private reviewContext: ReviewContextService,
    private agentWorkspace: AgentWorkspaceService,
    private takeOverGuide: AgentTakeOverGuideService,
    private projectSettingsService: ProjectSettingsService,
    private detachedWindows: DetachedWindowsService
  ) {
    
    // Initialize observables from state
    this.currentState$ = this.contentState$.asObservable();
    this.isLoading$ = this.contentState$.pipe(
      map(state => {
        const isLoading = state.status === 'loading';
        return isLoading;
      }),
      distinctUntilChanged(),
      takeUntil(this.destroy$)
    );
    
    this.hasError$ = this.contentState$.pipe(
      map(state => {
        const hasError = state.status === 'error';
        return hasError;
      }),
      distinctUntilChanged(),
      takeUntil(this.destroy$)
    );
    
    this.errorMessage$ = this.contentState$.pipe(
      map(state => state.errorMessage || this.translate.instant('MAIN_CONTENT.LOAD_ERROR')),
      distinctUntilChanged(),
      takeUntil(this.destroy$)
    );

    // takeUntil(destroy$): this component is destroyed/recreated when leaving and
    // re-entering a project; the legacy addMarkdownFileListener accumulated one
    // handler per instantiation and the document got reloaded N times per event.
    this.monitorMDService.markdownFileChanged$.pipe(
      takeUntil(this.destroy$)
    ).subscribe(data => this.markdownFileIsChanged(data, this));

    // MarkAgent propone l'avvio di un workflow coi valori ricavati dalla chat: la finestra di avvio si apre già
    // compilata, e «Avvia» lo preme la persona. L'evento arriva a tutte le pagine: vale solo per il progetto aperto qui.
    this.monitorMDService.workflowStartProposed$.pipe(takeUntil(this.destroy$)).subscribe(p => {
      const same = (x: string) => (x || '').replace(/\\/g, '/').replace(/\/+$/, '').toLowerCase();
      const projectPath = this.projectsService.currentProjects$.value?.path;
      if (!projectPath || same(projectPath) !== same(p?.projectPath)) return;
      // Una proposta nuova prende il posto di quella ancora aperta.
      this.dialog.openDialogs.filter(d => d.componentInstance instanceof WorkflowStartDialogComponent).forEach(d => d.close());
      this.dialog.open(WorkflowStartDialogComponent, {
        width: '760px', maxWidth: '96vw', maxHeight: '92vh',
        data: { projectPath, document: p.document, values: p.values || {} },
      }).afterClosed().subscribe(res => {
        if (res?.settings)
          this.dialog.open(WorkflowSettingsDialogComponent, { width: '900px', maxWidth: '96vw', maxHeight: '92vh', data: { projectPath, document: p.document } });
      });
    });
  }

  /** Ricarica le etichette del documento a schermo; nessuna etichetta se la fascia è spenta o non c'è un documento. */
  private loadDocumentLabels(): void {
    const state = this.contentState$.value;
    const projectPath = this.projectsService.currentProjects$.value?.path;
    const path = state.status === 'loaded' ? state.currentPath : '';
    // Il pulsante delle impostazioni del workflow non dipende dalla fascia: vale anche con le etichette spente.
    const relative = (path || '').replace(/\\/g, '/').replace(/^\/+/, '');
    this.workflowDocument = projectPath && /\.workflow\.md$/i.test(relative) ? relative : null;
    if (!this.documentLabelsEnabled || !projectPath || !path) { this.documentLabels = []; this.documentLabelsFor = ''; return; }
    const asked = projectPath + '|' + path;
    this.documentLabelsFor = asked;
    this.projectSettingsService.getDocumentLabels(projectPath, path).subscribe({
      next: (res) => { if (this.documentLabelsFor === asked) this.documentLabels = res?.labels || []; },
      error: () => { if (this.documentLabelsFor === asked) this.documentLabels = []; }
    });
  }

  /** Variabili e legami del workflow aperto: la stessa finestra che si apre dall'albero, dalla posta e dal registro. */
  openWorkflowSettings(): void {
    const projectPath = this.projectsService.currentProjects$.value?.path;
    if (!projectPath || !this.workflowDocument) { return; }
    this.dialog.open(WorkflowSettingsDialogComponent, {
      width: '900px', maxWidth: '96vw', maxHeight: '92vh',
      data: { projectPath, document: this.workflowDocument },
    });
  }

  ngOnInit(): void {
    // La fascia delle etichette: l'impostazione del progetto, poi le etichette a ogni documento caricato o ricaricato.
    this.projectsService.currentProjects$.pipe(takeUntil(this.destroy$)).subscribe(project => {
      this.documentLabels = [];
      if (!project) return;
      this.projectSettingsService.getDocumentLabelsSetting().subscribe({
        next: (r) => { this.documentLabelsEnabled = r.enabled; this.loadDocumentLabels(); },
        error: () => { this.documentLabelsEnabled = true; this.loadDocumentLabels(); }
      });
    });
    this.projectSettingsService.documentLabelsChanged$.pipe(takeUntil(this.destroy$))
      .subscribe(enabled => { this.documentLabelsEnabled = enabled; this.loadDocumentLabels(); });
    this.contentState$.pipe(takeUntil(this.destroy$)).subscribe(() => this.loadDocumentLabels());

    // Initialize P2P message listener for iframe communication
    this.setupP2PMessageListener();

    // La differenza di un file si guarda QUI, dove si guarda il documento: nella barra laterale
    // stava in una colonna stretta e spingeva giu' il resto dell'elenco, facendo perdere il posto
    // proprio mentre si confrontava.
    this.chatHistory.open$.pipe(takeUntil(this.destroy$)).subscribe(open => {
      this.chatHistoryOpen = open;
      this.ref.detectChanges();
    });
    this.rootReview.open$.pipe(takeUntil(this.destroy$)).subscribe(open => {
      this.rootReviewOpen = open;
      this.ref.detectChanges();
    });

    this.diffViewer.opened$.pipe(takeUntil(this.destroy$)).subscribe(request => {
      if (request?.rendered) { this.showRenderedChanges(request); return; }
      if (!request) this.leaveRenderedChanges();
      this.diffRequest = request;
      this.diffText = '';
      this.diffError = '';
      if (!request) { this.ref.detectChanges(); return; }

      this.diffLoading = true;
      this.ref.detectChanges();
      this.workingChanges.diff(request.projectPath, request.agent, request.path, request.repo, request.oldPath).subscribe({
        next: r => { this.diffText = r.diff || ''; this.diffLoading = false; this.ref.detectChanges(); },
        error: err => {
          this.diffLoading = false;
          this.diffError = err?.error?.error || this.translate.instant('CHANGES.DIFF_FAILED');
          this.ref.detectChanges();
        },
      });
    });

    // Reload iframe when theme changes
    this.themeService.currentTheme$.pipe(
      takeUntil(this.destroy$),
      distinctUntilChanged()
    ).subscribe(() => {
      const currentState = this.contentState$.value;
      if (currentState.currentPath && currentState.status === 'loaded') {
        const dateTime = new Date().getTime() / 1000;
        const cleanPath = this.cleanRelativePath(currentState.currentPath);
        this.htmlSource = this.keepCurrentSlide(`../api/mdexplorer/${cleanPath}?time=${dateTime}&connectionId=${this.monitorMDService.connectionId}&source=angular&theme=${this.themeService.getResolvedTheme()}${this.pagesQuery()}`);
      }
    });

    // Il lavoro di un agente, in sola lettura: il documento aperto adesso, oppure un suo file — anche uno che
    // nel progetto non esiste ancora. Il documento viene dalla sua copia di lavoro, non dalla cartella del progetto.
    this.service.viewWorktree$.pipe(
      takeUntil(this.destroy$)
    ).subscribe(request => {
      const path = request?.path || this.contentState$.value.currentPath;
      if (!path || !request?.agent) { return; }
      this.diffViewer.close();
      // Ciò che c'era prima (un documento, o la pagina di benvenuto) torna quando si esce dal lavoro dell'agente.
      if (!this.agentDocument) this.sourceBeforeAgent = this.htmlSource;
      this.agentDocument = { agent: request.agent, path };
      const cleanPath = this.cleanRelativePath(path);
      const dateTime = new Date().getTime() / 1000;
      this.htmlSource = `../api/MdExplorerWorktree/render/${cleanPath}?agent=${encodeURIComponent(request.agent)}&time=${dateTime}&connectionId=${this.monitorMDService.connectionId}&theme=${this.themeService.getResolvedTheme()}${request.path ? '' : this.pagesQuery()}`;
      this.ref.detectChanges();
    });

    // Di chi è il lavoro che si sta guardando: la striscia in alto lo dice, e uscendo si torna al proprio documento.
    this.agentWorkspace.busy$.pipe(takeUntil(this.destroy$)).subscribe(() => this.ref.detectChanges());
    this.agentWorkspace.rerunning$.pipe(takeUntil(this.destroy$)).subscribe(() => this.ref.detectChanges());
    this.agentWorkspace.rerunEnded$.pipe(takeUntil(this.destroy$)).subscribe(end => this.snackBar.open(
      end.error
        ? this.translate.instant('MAIN_CONTENT.AGENT_RERUN_ERROR', { agent: end.agent, error: end.error })
        : !end.files ? this.translate.instant('MAIN_CONTENT.AGENT_RERUN_NOTHING', { agent: end.agent })
        : this.translate.instant('MAIN_CONTENT.AGENT_RERUN_DONE', { agent: end.agent, files: end.files }),
      this.translate.instant('COMMON.CLOSE'), { duration: end.error || !end.files ? 20000 : 9000 }));

    this.reviewContext.agent$.pipe(takeUntil(this.destroy$)).subscribe(agent => {
      this.reviewAgent = agent;
      if (!agent && this.agentDocument) {
        this.agentDocument = null;
        if (this.contentState$.value.currentPath) this.retry();
        else this.htmlSource = this.sourceBeforeAgent;
        this.sourceBeforeAgent = '';
      }
      this.ref.detectChanges();
    });

    // Enhanced subscription with loading state management
    this.service.selectedMdFileFromSideNav.pipe(
      takeUntil(this.destroy$),
      debounceTime(100) // Prevent rapid-fire selections
    ).subscribe(file => {
      if (file) {
        this.loadMarkdownFile(file);
      }
    });

    this.service.selectedMdFileFromToolbar.pipe(
      takeUntil(this.destroy$),
      debounceTime(100)
    ).subscribe(files => {
      const current = files?.[0];
      if (current) {
        this.loadMarkdownFile(current);
      }
    });

    // Integration with IndexingStateService for file indexing awareness
    this.indexingStateService.indexedFiles$.pipe(
      takeUntil(this.destroy$),
      filter(indexedFiles => {
        const currentPath = this.contentState$.value.currentPath;
        return !!currentPath && indexedFiles.has(currentPath);
      })
    ).subscribe(indexedFiles => {
      const currentPath = this.contentState$.value.currentPath;
      if (currentPath) {
        const indexingState = indexedFiles.get(currentPath);
        this.handleIndexingStateChange(currentPath, indexingState);
      }
    });

    // Listen to file indexed events
    this.fileEventsService.fileIndexed$.pipe(
      takeUntil(this.destroy$)
    ).subscribe(event => {
      const currentPath = this.contentState$.value.currentPath;
      if (event.fullPath === currentPath) {
        // Refresh the view if the current file was just indexed
        this.handleFileIndexingComplete(event);
      }
    });

    // Listen to file renamed events
    this.fileEventsService.fileRenamed$.pipe(
      takeUntil(this.destroy$)
    ).subscribe(event => {
      const currentPath = this.contentState$.value.currentPath;
      if (event.oldPath === currentPath) {
        this.handleFileRenamed(event.oldPath, event.newPath);
      }
    });

    // Listen to file deleted events
    this.fileEventsService.fileDeleted$.pipe(
      takeUntil(this.destroy$)
    ).subscribe(event => {
      this.handleFileDeleted(event.fullPath, event.name);
    });

    // After a git pull / branch switch, reload the open document if the operation
    // touched it. The watcher is OFF during git operations, so no
    // markdownfileischanged will ever arrive for these files: this is the only
    // channel that keeps the open document in sync with the pulled content.
    this.monitorMDService.gitPullRefreshed$.pipe(
      takeUntil(this.destroy$)
    ).subscribe(data => this.reloadOpenDocumentIfChanged(data?.changedFiles, 'git pull'));

    this.monitorMDService.gitBranchSwitched$.pipe(
      takeUntil(this.destroy$)
    ).subscribe(data => this.reloadOpenDocumentIfChanged(data?.changedFiles, 'branch switch'));

    // Submodule popolati all'apertura del progetto. Il fallimento va DETTO: prima finiva
    // appeso al messaggio di successo del clone e l'unico modo di accorgersene era aprire la
    // cartella del codice e trovarla vuota.
    this.monitorMDService.submoduleInit$.pipe(
      takeUntil(this.destroy$)
    ).subscribe(e => {
      if (e.phase === 'started') {
        this.snackBar.open(
          this.translate.instant('SUBMODULE.FETCHING', { list: (e.submodules || []).join(', ') }),
          undefined, { duration: 4000 });
      } else if (e.phase === 'completed') {
        this.snackBar.open(
          this.translate.instant('SUBMODULE.READY', { list: (e.submodules || []).join(', ') }),
          'OK', { duration: 5000 });
      } else {
        // Niente scadenza: un codice che manca cambia quello che leggi nella documentazione,
        // e va chiuso da te, non da un timer.
        this.snackBar.open(e.error || this.translate.instant('SUBMODULE.FAILED'), 'OK',
          { panelClass: ['error-snackbar'] });
      }
    });

    // Manual refresh requested from the toolbar (app-bar) refresh button.
    this.documentRefreshService.refresh$.pipe(
      takeUntil(this.destroy$)
    ).subscribe(() => this.refreshCurrentFile());
    
    // Subscribe to layout changes - RIMOSSO per usare solo CSS
    // this.layoutService.sidenavWidth$.pipe(
    //   takeUntil(this.destroy$)
    // ).subscribe(width => {
    //   this.sidenavWidth = width;
    //   this.adjustIframeWidth();
    // });
  }

  ngAfterViewInit(): void {
    // Set up iframe event listeners after view initialization
    // Use setTimeout to ensure iframe is in DOM after initial render
    setTimeout(() => {
      this.setupIframeEventListeners();
    }, 100);
    
    // Rimosso window resize listener - usiamo CSS flexbox invece
  }

  ngOnDestroy(): void {
    this.destroy$.next();
    this.destroy$.complete();
  }

  /**
   * Global keyboard shortcut handler - intercepts Ctrl+F to trigger iframe search
   */
  @HostListener('window:keydown', ['$event'])
  handleGlobalKeydown(event: KeyboardEvent): void {
    // IMPORTANTE: Exit immediato per tutti i tasti che non sono Ctrl+F
    // per evitare interferenze con l'editor React/CodeMirror
    if (!((event.ctrlKey || event.metaKey) && event.key === 'f')) {
      return;
    }

    // Solo Ctrl+F arriva qui
    event.preventDefault();
    event.stopPropagation();

    // Communicate with iframe to trigger search
    const iframeWindow = this.iframe?.nativeElement?.contentWindow;
    if (iframeWindow) {
      try {
        iframeWindow.postMessage({ action: 'toggleSearch' }, '*');
      } catch (error) {
        console.error('[MainContent] Error communicating with iframe:', error);
      }
    }
  }

  /**
   * Enhanced file loading with state management and error handling
   */
  private loadMarkdownFile(file: MdFile): void {
    // Reset deleted state when loading a new file
    this._HideIFrame = false;

    if (!file?.relativePath) {
      const fileInfo = file?.fullPath || file?.name || 'unknown';
      console.warn('⚠️ [MainContent] Invalid file provided for loading - missing relativePath. File info:', fileInfo);
      this.updateState({
        status: 'error',
        errorMessage: `Impossibile caricare il file: path relativo mancante. File: ${fileInfo}`,
        currentPath: undefined
      });
      return;
    }


    // Si apre un documento: la differenza che era qui non c'entra piu' e va via da sola. Due cose
    // non possono stare nello stesso riquadro, e lasciarla sarebbe peggio che chiuderla.
    this.diffViewer.close();
    this.chatHistory.close();

    // Update state to loading
    this.loadingStartTime = new Date();
    this.updateState({
      status: 'loading',
      currentPath: file.relativePath,
      loadingStartTime: this.loadingStartTime,
      errorMessage: undefined
    });

    // Il grafo del codice (sprint 2026-10-09, D17): una pagina del visualizzatore servita dal backend, non un documento.
    if (file.type === 'codegraph') {
      const params = new URLSearchParams();
      params.set('projectPath', file.codeGraphProjectPath || '');
      params.set('folder', file.codeGraphFolder || '');
      if (file.codeGraphSymbol) { params.set('symbol', file.codeGraphSymbol); }
      params.set('theme', this.themeService.getResolvedTheme());
      params.set('connectionId', this.monitorMDService.connectionId || '');
      params.set('time', String(new Date().getTime() / 1000));
      this.htmlSource = `../api/codegraph/view?${params.toString()}`;
      return;
    }

    // Call the original controller method but with enhanced URL building
    this.callMdExplorerController(file);
  }

  /**
   * reveal.js's events from the deck on screen (postMessageEvents, on by default in MdExplorer's
   * slide pages): a slide change is written on the current history entry, so that the title-bar
   * arrows bring the deck back on that slide. Only from this view's own iframe.
   */
  private rememberSlideOfDeck(event: MessageEvent): void {
    const frame = this.iframe?.nativeElement;
    if (!frame || event.source !== frame.contentWindow || typeof event.data !== 'string') return;
    let message: any;
    try { message = JSON.parse(event.data); } catch { return; }
    if (message?.namespace !== 'reveal' || !['slidechanged', 'ready'].includes(message.eventName)) return;
    const h = message.state?.indexh, v = message.state?.indexv;
    if (!Number.isInteger(h)) return;
    try {
      const path = decodeURIComponent(frame.contentWindow.location.pathname).replace(/^\/api\/mdexplorer\//i, '');
      this.navService.rememberSlide(path, '#/' + h + (v ? '/' + v : ''));
    } catch {
      // Not the same origin: not one of MdExplorer's pages.
    }
  }

  /** reveal.js's position in a URL: '#/3' or '#/3/1', nothing else. */
  private static isSlidePosition(hash: string | undefined): boolean {
    return !!hash && /^#\/\d+(\/\d+)?$/.test(hash);
  }

  /** The pages of the deck on screen, as the link that opened it asked (`2,6-9`); empty: the whole deck. */
  private currentSlidePages = '';

  /** Whether this relative path is the file the view shows now (separators and case aside). */
  private isCurrentFile(relativePath: string): boolean {
    const normalize = (p: string | undefined) => (p || '').replace(/\\/g, '/').replace(/^\/+/, '').toLowerCase();
    return !!this.contentState$.value.currentPath && normalize(this.contentState$.value.currentPath) === normalize(relativePath);
  }

  /** `&pages=…` for the deck's URL: a reload (a save, a theme change) shows the same pages. */
  private pagesQuery(): string {
    return this.currentSlidePages ? `&pages=${encodeURIComponent(this.currentSlidePages)}` : '';
  }

  /**
   * A slide deck (reveal.js, `hash: true`) keeps its current slide in the iframe's hash
   * (`#/2/1`). Reloading the same file — a save, a theme change — would restart it from the
   * first slide: the new URL carries the hash along. Another file starts from its beginning.
   */
  private keepCurrentSlide(url: string): string {
    try {
      const current = this.iframe?.nativeElement?.contentWindow?.location;
      if (!current?.hash?.startsWith('#/')) {
        return url;
      }
      // Resolved as the iframe resolves its src: against <base href>, not the route's address.
      const next = new URL(url, document.baseURI);
      const samePath = decodeURIComponent(next.pathname).toLowerCase() === decodeURIComponent(current.pathname).toLowerCase();
      // Other pages of the same deck: the slide numbers no longer mean the same, it starts over.
      const samePages = (next.searchParams.get('pages') || '') === (new URLSearchParams(current.search).get('pages') || '');
      return samePath && samePages ? url + current.hash : url;
    } catch {
      // Not the same origin (about:blank, an external page): nothing to keep.
      return url;
    }
  }

  /**
   * Remove leading slashes/backslashes from path to prevent double slash in URL
   */
  private cleanRelativePath(path: string): string {
    return path?.replace(/^[\/\\]+/, '') ?? '';
  }

  /**
   * Legacy method maintained for backward compatibility
   */
  private callMdExplorerController(node: MdFile): void {
    if (node?.relativePath) {
      const dateTime = new Date().getTime() / 1000;
      const cleanPath = this.cleanRelativePath(node.relativePath);
      this.currentSlidePages = node.slidePages || '';
      const url = `../api/mdexplorer/${cleanPath}?time=${dateTime}&connectionId=${this.monitorMDService.connectionId}&source=angular&theme=${this.themeService.getResolvedTheme()}${this.pagesQuery()}`;
      // A deck asked on a given slide opens there; otherwise a reload of the same deck keeps its slide.
      const newHtmlSource = MainContentComponent.isSlidePosition(node.slideHash) ? url + node.slideHash : this.keepCurrentSlide(url);

      // Only update if URL actually changed to prevent unnecessary reloads
      if (this.htmlSource !== newHtmlSource) {
        this.htmlSource = newHtmlSource;
        
        // Force change detection to ensure iframe updates
        this.ref.detectChanges();
        
        // Set up event listeners after URL change and iframe becomes visible
        setTimeout(() => {
          this.setupIframeEventListeners();
        }, 200);
      }
    }
  }

  /**
   * Reloads the currently open document when a git operation (pull / branch switch)
   * changed it. `changedFiles` are repo-relative paths with '/' separators.
   * Honors the user's autoload preference. A document deleted by the operation
   * surfaces through the iframe error path (visible, not silent).
   */
  private reloadOpenDocumentIfChanged(changedFiles: string[] | undefined, source: string): void {
    if (!changedFiles?.length) {
      return;
    }
    const currentPath = this.contentState$.value.currentPath;
    if (!currentPath) {
      return;
    }
    // Per-window preference (sessionStorage): one window can pause auto-reload
    // without affecting the other window(s) sharing the same backend.
    if (sessionStorage.getItem('mdexplorer_autoload_disabled') === 'true') {
      console.log(`[MainContent] ⏸️ Autoload disabled by user, not reloading open document after ${source}`);
      return;
    }

    const normalize = (p: string) => p.replace(/\\/g, '/').replace(/^\/+/, '').toLowerCase();
    const current = normalize(currentPath);
    if (changedFiles.some(p => normalize(p) === current)) {
      console.log(`[MainContent] 🔄 Open document was changed by ${source} — reloading`);
      this.loadMarkdownFile({ relativePath: currentPath, slidePages: this.currentSlidePages || undefined } as MdFile);
    }
  }

  private markdownFileIsChanged(data: any, objectThis: MainContentComponent): void {
    // Client-side guard: skip automatic refresh (from FileSystemWatcher) if user disabled autoload.
    // User-initiated events (editor save, paste, screenshot) have no source field and are always allowed.
    // Preference is per-window (sessionStorage) so pausing in one window does not affect the others.
    const isWatcherEvent = data?.source === 'watcher' || data?.Source === 'watcher';
    if (isWatcherEvent && sessionStorage.getItem('mdexplorer_autoload_disabled') === 'true') {
      console.log('[MainContent] ⏸️ Autoload disabled by user, ignoring watcher file change event');
      return;
    }

    try {
      // Extract relative path with multiple fallbacks
      const relativePath = data.relativePath || data.RelativePath || data.path || data.Path;
      if (!relativePath) {
        console.error('❌ [MainContent] No relative path found in data:', data);
        objectThis.updateState({
          status: 'error',
          errorMessage: 'Percorso file non trovato nell\'evento ricevuto'
        });
        return;
      }

      // The windows detached from the app follow their document too, whatever is on screen here.
      objectThis.detachedWindows.documentChanged(relativePath);

      // The server's event does not know which pages of a deck the link asked for: the file that
      // changed is the one on screen, so it comes back with its own pages (a deck opened with
      // ?pages=2- must not turn into the whole deck when a list item is moved, or a save).
      const sameFileOnScreen = objectThis.isCurrentFile(relativePath);
      const reloaded = sameFileOnScreen && objectThis.currentSlidePages
        ? { ...data, slidePages: objectThis.currentSlidePages }
        : data;

      // Update service state (legacy compatibility)
      objectThis.service.navigationArray = [];
      objectThis.service.setSelectedMdFileFromServer(reloaded);
      objectThis.service.setSelectedMdFileFromSideNav(reloaded);

      // Create file object and trigger loading
      const fileData: MdFile = {
        relativePath: relativePath.replace(/\\/g, '/'),
        // Add other properties from data if available
        ...reloaded
      };

      objectThis.loadMarkdownFile(fileData);
      
    } catch (error) {
      console.error('💥 [MainContent] Error processing file change:', error);
      objectThis.updateState({
        status: 'error',
        errorMessage: `Errore durante l'aggiornamento del file: ${error.message}`
      });
    }
  }

  /**
   * Set up iframe event listeners for load/error detection
   */
  private setupIframeEventListeners(): void {
    if (!this.iframe?.nativeElement) {
      console.warn('⚠️ [MainContent] Iframe element not available for event setup');
      return;
    }

    // Avoid adding listeners multiple times
    if (this.iframeListenersAdded) {
      return;
    }

    const iframeElement = this.iframe.nativeElement;

    // Create bound functions to allow removal later
    const loadHandler = () => {
      const loadTime = this.loadingStartTime ? new Date().getTime() - this.loadingStartTime.getTime() : 0;

      this.updateState({
        status: 'loaded',
        errorMessage: undefined,
        retryCount: 0,
        isIndexing: false
      });

      // The slide page says it is one (SlideDeckRenderer): the toolbar then offers the PDF export.
      let isSlideDeck = false;
      try {
        isSlideDeck = !!iframeElement.contentDocument?.querySelector('meta[name="mdexplorer-view"][content="slides"]');
      } catch {
        // Not the same origin: not one of MdExplorer's pages.
      }
      this.documentRefreshService.setSlideDeckShown(isSlideDeck);

      // Se il documento è stato aperto da un risultato della ricerca full-text,
      // inietta la ricerca in-documento (barra Ctrl+F dell'iframe) col termine.
      const pendingSearchTerm = this.service.consumePendingDocumentSearch();
      if (pendingSearchTerm) {
        setTimeout(() => {
          try {
            this.iframe?.nativeElement?.contentWindow?.postMessage(
              { action: 'searchInDocument', term: pendingSearchTerm }, '*');
          } catch (error) {
            console.error('[MainContent] Error sending searchInDocument to iframe:', error);
          }
        }, 150);
      }

      // Rimosso adjustIframeWidth - usiamo CSS flexbox invece
    };

    const errorHandler = (event: Event) => {
      console.error('❌ [MainContent] Iframe failed to load:', event);
      
      this.updateState({
        status: 'error',
        errorMessage: 'Impossibile caricare il documento. Verifica la connessione e riprova.',
        isIndexing: false
      });
    };

    // Add event listeners
    iframeElement.addEventListener('load', loadHandler);
    iframeElement.addEventListener('error', errorHandler);

    this.iframeListenersAdded = true;

    // Clean up on destroy
    this.destroy$.subscribe(() => {
      if (this.iframe?.nativeElement) {
        this.iframe.nativeElement.removeEventListener('load', loadHandler);
        this.iframe.nativeElement.removeEventListener('error', errorHandler);
      }
    });
  }

  /**
   * Update component state and trigger change detection
   */
  private updateState(partialState: Partial<ContentState>): void {
    const currentState = this.contentState$.value;
    const newState = { ...currentState, ...partialState };
    
    
    this.contentState$.next(newState);
    this.ref.detectChanges();
  }

  /**
   * Public method to retry loading current file
   */
  public retry(): void {
    const currentState = this.contentState$.value;
    
    if (currentState.retryCount >= this.maxRetries) {
      console.warn('⚠️ [MainContent] Maximum retry attempts reached');
      this.updateState({
        status: 'error',
        errorMessage: 'Numero massimo di tentativi raggiunto. Controlla la connessione.'
      });
      return;
    }

    
    // Exponential backoff for retries
    const delay = this.retryDelay * Math.pow(2, currentState.retryCount);
    
    timer(delay).subscribe(() => {
      this.updateState({
        status: 'loading',
        retryCount: (currentState.retryCount || 0) + 1,
        errorMessage: undefined
      });

      // Force iframe reload by modifying URL
      if (currentState.currentPath) {
        const dateTime = new Date().getTime() / 1000;
        const cleanPath = this.cleanRelativePath(currentState.currentPath);
        this.htmlSource = this.keepCurrentSlide(`../api/mdexplorer/${cleanPath}?time=${dateTime}&connectionId=${this.monitorMDService.connectionId}&source=angular&theme=${this.themeService.getResolvedTheme()}${this.pagesQuery()}&retry=${currentState.retryCount + 1}`);
      }
    });
  }

  /**
   * Handle indexing state changes for the current file
   */
  private handleIndexingStateChange(filePath: string, indexingState: any): void {
    
    if (indexingState?.indexingStatus === 'indexing') {
      // Show indexing state if file is currently being indexed
      this.updateState({
        status: 'indexing',
        isIndexing: true
      });
    } else if (indexingState?.indexingStatus === 'completed' && indexingState?.isIndexed) {
      // File indexing completed, refresh if currently showing loading
      const currentStatus = this.contentState$.value.status;
      if (currentStatus === 'indexing' || currentStatus === 'loading') {
        this.refreshCurrentFile();
      }
    }
  }

  /**
   * Handle file indexing completion event
   */
  private handleFileIndexingComplete(event: any): void {
    
    if (event.isIndexed) {
      // Mark file as indexed and refresh if needed
      const currentStatus = this.contentState$.value.status;
      if (currentStatus === 'indexing') {
        this.refreshCurrentFile();
      }
    }
  }

  /**
   * Handle file rename event for current file
   */
  private handleFileRenamed(oldPath: string, newPath: string): void {

    // Update current path in state
    this.updateState({
      currentPath: newPath
    });

    // Update the URL to point to the new path
    const dateTime = new Date().getTime() / 1000;
    const cleanPath = this.cleanRelativePath(newPath);
    this.htmlSource = `../api/mdexplorer/${cleanPath}?time=${dateTime}&connectionId=${this.monitorMDService.connectionId}&source=angular&theme=${this.themeService.getResolvedTheme()}${this.pagesQuery()}`;
  }

  /**
   * Handle file deleted event — show "file deleted" message if the deleted file is currently being viewed
   */
  private handleFileDeleted(fullPath: string, name: string): void {
    const currentPath = this.contentState$.value.currentPath;
    if (!currentPath) return;

    // Compare: currentPath is relative, fullPath is absolute — normalize both for comparison
    const normalizedCurrent = currentPath.replace(/\\/g, '/').replace(/^\/+/, '').toLowerCase();
    const normalizedDeleted = fullPath.replace(/\\/g, '/').toLowerCase();

    if (normalizedDeleted.endsWith(normalizedCurrent) || normalizedCurrent.endsWith(normalizedDeleted)) {
      this._HideIFrame = true;
      this.updateState({
        status: 'deleted',
        deletedFileName: name || fullPath.split(/[/\\]/).pop() || 'Unknown file'
      });
    }
  }

  /**
   * Refresh the current file by reloading the iframe
   */
  private refreshCurrentFile(): void {
    const currentPath = this.contentState$.value.currentPath;
    if (currentPath) {

      this.updateState({
        status: 'loading',
        isIndexing: false
      });

      // Force reload with new timestamp
      const dateTime = new Date().getTime() / 1000;
      const cleanPath = this.cleanRelativePath(currentPath);
      this.htmlSource = this.keepCurrentSlide(`../api/mdexplorer/${cleanPath}?time=${dateTime}&connectionId=${this.monitorMDService.connectionId}&source=angular&theme=${this.themeService.getResolvedTheme()}${this.pagesQuery()}&refreshed=true`);
    }
  }

  /**
   * Check if current file is being indexed
   */
  public isCurrentFileIndexing(): boolean {
    const currentPath = this.contentState$.value.currentPath;
    if (!currentPath) return false;

    const indexingState = this.indexingStateService.isFileIndexed(currentPath);
    return !indexingState; // If not indexed, it might be indexing
  }
  
  // RIMOSSI i metodi adjustIframeWidth e setupWindowResizeListener - usiamo solo CSS

  /**
   * Enhanced loading with indexing awareness
   */
  private loadMarkdownFileWithIndexingCheck(file: MdFile): void {
    const fullPath = file.relativePath;
    if (!fullPath) return;

    // Check indexing status before loading
    const isIndexed = this.indexingStateService.isFileIndexed(fullPath);
    const isWaiting = this.indexingStateService.isFileWaiting(fullPath, 'mdFile');

    console.log('Indexing status check:', {
      path: fullPath,
      isIndexed,
      isWaiting
    });

    if (isWaiting) {
      // File is waiting for indexing
      this.updateState({
        status: 'indexing',
        currentPath: fullPath,
        isIndexing: true,
        errorMessage: undefined
      });
    } else {
      // File is ready, proceed with normal loading
      this.loadMarkdownFile(file);
    }
  }

  /**
   * Debug method to manually test state transitions
   */
  public debugTestLoadingComplete(): void {
    this.updateState({
      status: 'loaded',
      errorMessage: undefined,
      retryCount: 0,
      isIndexing: false
    });
  }

  /**
   * Debug method to check current state
   */
  public debugCurrentState(): void {
    const currentState = this.contentState$.value;
  }

  /**
   * Setup listener for P2P messages from iframe
   */
  private setupP2PMessageListener(): void {
    console.log('[P2P Angular] Setting up P2P message listener');
    window.addEventListener('message', (event: MessageEvent) => {
      this.rememberSlideOfDeck(event);
      if (!event.data || !event.data.type) return;

      // Only log P2P messages
      if (event.data.type.startsWith('p2p-')) {
        console.log('[P2P Angular] Received message from iframe:', event.data.type, event.data);
      }

      switch (event.data.type) {
        case 'p2p-link-click':
          this.handleP2PLinkClick(event.data);
          break;
        case 'p2p-link-hover':
          this.handleP2PLinkHover(event.data);
          break;
        case 'md-navigate':
          this.handleMdNavigate(event.data);
          break;
        // «Stacca il diagramma», dalla barra di un diagramma PlantUML (diagram-detach.js): quel diagramma da solo,
        // in una finestra che segue le modifiche del documento.
        case 'mde-detach-diagram': {
          const path = this.contentState$.value.currentPath;
          if (path && Number.isInteger(event.data.index)) this.detachedWindows.open(path, event.data.index);
          else console.error('[MainContent] mde-detach-diagram without a document on screen or a diagram position:', event.data);
          break;
        }
        case 'mde-ai-selection':
          this.handleAiSelection(event.data);
          break;
        // «Vedi come testo», dalla barra del documento reso con le differenze.
        case 'mde-changes.showAsText':
          if (this.changesDocument) this.diffViewer.show({ ...this.changesDocument, rendered: false });
          break;
      }
    });
  }

  /**
   * Opens the "Usa AI" dialog for a text selection made inside the iframe.
   * The line range refers to the source .md file on disk (1-based), resolved
   * server-side via the data-mde-line-* attributes.
   */
  private handleAiSelection(data: { startLine: number; endLine: number; selectedText: string; documentPath: string; connectionId: string }): void {
    if (!data.documentPath || !data.startLine || !data.endLine) {
      console.error('[AiSelection] Incomplete selection payload from iframe:', data);
      this.snackBar.open(this.translate.instant('AI_SELECTION.INCOMPLETE_SELECTION'), 'OK', { duration: 4000 });
      return;
    }
    this.dialog.open(AiSelectionDialogComponent, {
      width: '860px',
      maxWidth: '95vw',
      data: {
        documentPath: data.documentPath,
        startLine: data.startLine,
        endLine: data.endLine,
        selectedText: data.selectedText || '',
        connectionId: data.connectionId || this.monitorMDService.connectionId
      }
    });
  }

  /**
   * Handle click on a P2P link from iframe
   */
  private handleP2PLinkClick(data: { href: string; filename: string; projectPath: string }): void {
    const projectPath = this.projectsService.currentProjects$.getValue()?.path || data.projectPath;

    if (!projectPath) {
      console.error('[P2P] No project path available');
      this.snackBar.open(this.translate.instant('MAIN_CONTENT.PROJECT_NOT_FOUND'), 'OK', { duration: 3000 });
      return;
    }

    // First, check if the file exists locally
    this.p2pService.checkFile(data.href, projectPath).subscribe({
      next: (result) => {
        if (result.exists) {
          // File exists locally, open it
          console.log('[P2P] File exists locally, opening:', result.fullPath);
          this.openLocalFile(result.fullPath);
        } else {
          // File doesn't exist, check P2P metadata and offer download
          this.handleP2PDownloadOffer(data.filename, projectPath);
        }
      },
      error: (err) => {
        console.error('[P2P] Error checking file:', err);
        this.snackBar.open(this.translate.instant('MAIN_CONTENT.VERIFY_FILE_ERROR'), 'OK', { duration: 3000 });
      }
    });
  }

  /**
   * Handle navigation request from iframe (YAML links in PlantUML diagrams).
   * Loads the document once via Angular, avoiding the double-load caused by window.location.href.
   */
  /**
   * A page asks to open a file (the Knowledge Graph, the links of the YAML diagrams). As a click
   * in the tree does, the file first enters the title-bar history, then it opens: before, it was
   * only loaded, and ← → skipped it (measured 17/09/2026). Through here a text file opens as
   * colored source, as from the tree.
   */
  private handleMdNavigate(data: { relativePath: string; name: string; fullPath?: string; slideHash?: string; pages?: string }): void {
    const relativePath = (data.relativePath || '').replace(/\\/g, '/').replace(/^\/+/, '');
    const mdFile: MdFile = {
      name: data.name,
      path: relativePath,
      relativePath: relativePath,
      // The history tells one entry from the next by fullPath: an empty one would make two
      // different files look like the same and drop the second.
      fullPath: data.fullPath || this.fullPathInProject(relativePath),
      fullDirectoryPath: '',
      level: 0,
      expandable: false,
      type: 'file',
      index: 0,
      isLoading: false,
      childrens: [],
      slideHash: data.slideHash,
      slidePages: data.pages || undefined
    };
    this.navService.setNewNavigation(mdFile);
    // Through the selected file, as the tree and the title-bar arrows do: this view loads it (its
    // subscription, once), and whoever follows the selected file follows it too — MarkAgent's chat
    // context, the tree. Loading it here directly left them on the previous file.
    this.service.setSelectedMdFileFromSideNav(mdFile);
  }

  /** The file's path in the open project, with the project's own separator. */
  private fullPathInProject(relativePath: string): string {
    const projectPath: string = (this.projectsService.currentProjects$.getValue() as any)?.path || '';
    if (!projectPath) {
      // No project known here: the relative path still tells files apart in the history.
      return relativePath;
    }
    const separator = projectPath.includes('\\') ? '\\' : '/';
    return projectPath.replace(/[\\/]+$/, '') + separator + relativePath.split('/').join(separator);
  }

  /**
   * Handle hover on a P2P link - send status back to iframe
   */
  private handleP2PLinkHover(data: { href: string; filename: string; projectPath: string; linkId: string }): void {
    const projectPath = this.projectsService.currentProjects$.getValue()?.path || data.projectPath;

    console.log('[P2P Angular] handleP2PLinkHover called:', { filename: data.filename, projectPath, linkId: data.linkId });

    if (!projectPath) {
      console.warn('[P2P Angular] No project path available, skipping');
      return;
    }

    // Get file info from metadata
    console.log('[P2P Angular] Calling getFileInfo API...');
    this.p2pService.getFileInfo(data.filename, projectPath).subscribe({
      next: (fileInfo) => {
        console.log('[P2P Angular] getFileInfo response:', fileInfo);
        if (fileInfo.found && fileInfo.infoHash) {
          // Get peer status for this torrent
          console.log('[P2P Angular] Calling getPeerStatus for:', fileInfo.infoHash);
          this.p2pService.getPeerStatus(fileInfo.infoHash).subscribe({
            next: (peerStatus) => {
              console.log('[P2P Angular] getPeerStatus response:', peerStatus);
              // Check if file exists locally
              this.p2pService.checkFile(data.href, projectPath).subscribe({
                next: (checkResult) => {
                  console.log('[P2P Angular] checkFile response:', checkResult);
                  // Determine the display state
                  const state = this.determineP2PState(checkResult.exists, peerStatus, fileInfo);

                  // Send status back to iframe
                  this.sendP2PStatusToIframe(data.linkId, {
                    state: state,
                    statusClass: state.replace('_', '-'),
                    numPeers: peerStatus.numPeers,
                    size: fileInfo.size || 0,
                    progress: peerStatus.progress || 0,
                    downloadSpeed: peerStatus.downloadSpeed || 0,
                    uploadSpeed: peerStatus.uploadSpeed || 0
                  });
                }
              });
            },
            error: () => {
              // Can't get peer status, assume unknown
              this.sendP2PStatusToIframe(data.linkId, {
                state: 'unknown',
                statusClass: 'unknown',
                numPeers: 0,
                size: fileInfo.size || 0
              });
            }
          });
        } else {
          // File not in metadata
          this.sendP2PStatusToIframe(data.linkId, {
            state: 'unknown',
            statusClass: 'unknown',
            numPeers: 0,
            size: 0
          });
        }
      },
      error: () => {
        // Error getting file info
        this.sendP2PStatusToIframe(data.linkId, {
          state: 'unknown',
          statusClass: 'unknown',
          numPeers: 0,
          size: 0
        });
      }
    });
  }

  /**
   * Determine the P2P state based on local existence and peer status
   */
  private determineP2PState(existsLocally: boolean, peerStatus: PeerStatus, fileInfo: P2PFileInfo): string {
    if (existsLocally) {
      if (peerStatus.found && peerStatus.status === 'seeding') {
        return 'seeding';
      }
      return 'local';
    } else {
      if (peerStatus.found) {
        if (peerStatus.status === 'downloading') {
          return 'downloading';
        }
        if (peerStatus.numPeers > 0) {
          return 'to_download';
        }
      }
      return 'no_peers';
    }
  }

  /**
   * Send P2P status back to iframe for tooltip update
   */
  private sendP2PStatusToIframe(linkId: string, status: any): void {
    console.log('[P2P Angular] Sending status to iframe:', { linkId, status });
    const iframeWindow = this.iframe?.nativeElement?.contentWindow;
    if (iframeWindow) {
      iframeWindow.postMessage({
        type: 'p2p-link-status',
        linkId: linkId,
        status: status
      }, '*');
      console.log('[P2P Angular] Status sent successfully');
    } else {
      console.warn('[P2P Angular] Could not send status - iframe not available');
    }
  }

  /**
   * Handle download offer for P2P file
   */
  private handleP2PDownloadOffer(filename: string, projectPath: string): void {
    // Get file info to show size and check peer availability
    this.p2pService.getFileInfo(filename, projectPath).subscribe({
      next: (fileInfo) => {
        if (!fileInfo.found || !fileInfo.magnetUri) {
          this.snackBar.open(this.translate.instant('MAIN_CONTENT.FILE_NOT_IN_P2P'), 'OK', { duration: 3000 });
          return;
        }

        // Check peer availability
        if (fileInfo.infoHash) {
          this.p2pService.getPeerStatus(fileInfo.infoHash).subscribe({
            next: (peerStatus) => {
              this.showDownloadConfirmation(filename, fileInfo, peerStatus, projectPath);
            },
            error: () => {
              // Show anyway without peer info
              this.showDownloadConfirmation(filename, fileInfo, null, projectPath);
            }
          });
        } else {
          this.showDownloadConfirmation(filename, fileInfo, null, projectPath);
        }
      },
      error: (err) => {
        console.error('[P2P] Error getting file info:', err);
        this.snackBar.open(this.translate.instant('MAIN_CONTENT.FILE_INFO_ERROR'), 'OK', { duration: 3000 });
      }
    });
  }

  /**
   * Show download confirmation dialog/snackbar
   */
  private showDownloadConfirmation(filename: string, fileInfo: P2PFileInfo, peerStatus: PeerStatus | null, projectPath: string): void {
    const sizeStr = this.p2pService.formatBytes(fileInfo.size || 0);
    const peersStr = peerStatus?.numPeers ? `${peerStatus.numPeers} peer disponibili` : 'Peer sconosciuti';

    const snackRef = this.snackBar.open(
      this.translate.instant('MAIN_CONTENT.DOWNLOAD_CONFIRM', { filename, size: sizeStr, peers: peersStr }),
      this.translate.instant('MAIN_CONTENT.DOWNLOAD_BTN'),
      { duration: 10000 }
    );

    snackRef.onAction().subscribe(() => {
      this.startP2PDownload(filename, fileInfo, projectPath);
    });
  }

  /**
   * Start P2P download
   */
  private startP2PDownload(filename: string, fileInfo: P2PFileInfo, projectPath: string): void {
    if (!fileInfo.magnetUri) {
      this.snackBar.open(this.translate.instant('MAIN_CONTENT.MAGNET_NOT_AVAILABLE'), 'OK', { duration: 3000 });
      return;
    }

    // Destination path inside .p2pshare/received/
    const destPath = `${projectPath}/.p2pshare/received`;

    this.snackBar.open(this.translate.instant('MAIN_CONTENT.STARTING_DOWNLOAD', { filename }), '', { duration: 2000 });

    this.p2pService.download(fileInfo.magnetUri, destPath).subscribe({
      next: (result) => {
        if (result.success) {
          this.snackBar.open(this.translate.instant('MAIN_CONTENT.DOWNLOAD_STARTED', { filename }), 'OK', { duration: 3000 });
          // TODO: Could show progress in P2P Manager or a dedicated component
        } else {
          this.snackBar.open(this.translate.instant('MAIN_CONTENT.ERROR_WITH', { error: result.error }), 'OK', { duration: 5000 });
        }
      },
      error: (err) => {
        console.error('[P2P] Download error:', err);
        this.snackBar.open(this.translate.instant('MAIN_CONTENT.DOWNLOAD_ERROR'), 'OK', { duration: 5000 });
      }
    });
  }

  /**
   * Open a local file (e.g., using shell open)
   */
  private openLocalFile(fullPath: string): void {
    // For now, just log - actual implementation would use Electron shell.openPath
    // or a backend endpoint to open the file
    console.log('[P2P] Opening local file:', fullPath);
    this.snackBar.open(this.translate.instant('MAIN_CONTENT.OPENING_FILE', { path: fullPath }), '', { duration: 2000 });

    // TODO: Implement actual file opening via backend or Electron IPC
    // For example: this.http.post('/api/System/OpenFile', { path: fullPath }).subscribe();
  }

}
