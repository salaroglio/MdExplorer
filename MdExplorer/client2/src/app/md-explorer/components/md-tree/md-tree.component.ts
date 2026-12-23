import { FlatTreeControl } from '@angular/cdk/tree';
import { E2eDialogComponent, E2eDialogData } from '../e2e-dialog/e2e-dialog.component';
import { Component, OnInit, ViewChild, ChangeDetectorRef, ChangeDetectionStrategy, AfterViewInit, OnDestroy, ElementRef, HostListener } from '@angular/core';
import { MatLegacyDialog as MatDialog } from '@angular/material/legacy-dialog';
import { MatLegacyMenuTrigger as MatMenuTrigger } from '@angular/material/legacy-menu';
import { MatLegacySnackBar as MatSnackBar } from '@angular/material/legacy-snack-bar';
import { MatTreeFlatDataSource, MatTreeFlattener } from '@angular/material/tree';
import { Observable, BehaviorSubject, Subject, Subscription, fromEvent } from 'rxjs';
import { auditTime, distinctUntilChanged, filter, map, takeUntil } from 'rxjs/operators';
import { CompactSegment, IFileInfoNode } from '../../models/IFileInfoNode';
import { MdFile } from '../../models/md-file';
import { MdFileService, RenamedDocument } from '../../services/md-file.service';
import { MdNavigationService } from '../../services/md-navigation.service';
import { MdServerMessagesService } from '../../../signalR/services/server-messages.service';
import { NewDirectoryComponent } from '../dialogs/new-directory/new-directory.component';
import { DevEnvironmentDialogComponent, DevEnvironmentDialogData, DevEnvironmentDialogResult } from '../dialogs/dev-environment/dev-environment-dialog.component';
import { CodeGraphService } from '../../services/code-graph.service';
import { SeedDialogComponent, SeedDialogData } from '../dialogs/seed-analysis/seed-dialog.component';
import { CodeRootsDialogComponent, CodeRootsDialogData, CodeRootsDialogResult } from '../dialogs/code-roots/code-roots-dialog.component';
import { CodeRootsReminderDialogComponent, CodeRootsReminderData } from '../dialogs/code-roots/code-roots-reminder-dialog.component';
import { CodeRoot, CodeRootsService, RemoteFileOp, RemoteFoundEntry } from '../../services/code-roots.service';
import { CodeRootNameDialogComponent, CodeRootNameDialogData } from '../dialogs/code-roots/code-root-name-dialog.component';
import { CodeRootFindDialogComponent, CodeRootFindDialogData } from '../dialogs/code-roots/code-root-find-dialog.component';
import { RemoteFileEditorDialogComponent, RemoteFileEditorData } from '../dialogs/code-roots/remote-file-editor-dialog.component';
import { CodeRootEncodingsDialogComponent, CodeRootEncodingsData } from '../dialogs/code-roots/code-root-encodings-dialog.component';

/** La cartella che contiene un percorso con «/» (@alias/a/b → @alias/a; ssh://h/x/y → ssh://h/x). */
function parentOf(path: string): string { return path.substring(0, path.lastIndexOf('/')); }
import { NewMarkdownComponent } from '../dialogs/new-markdown/new-markdown.component';
import { Clipboard } from '@angular/cdk/clipboard';
import { DeleteMarkdownComponent } from '../dialogs/delete-markdown/delete-markdown.component';
import { Router } from '@angular/router';
import { fadeInOnEnterAnimation } from 'angular-animations';
import { CopyFromClipboardComponent } from '../dialogs/copy-from-clipboard/copy-from-clipboard.component';
import { MoveMdFileComponent } from '../dialogs/move-md-file/move-md-file.component';
import { RenameDocumentComponent } from '../dialogs/rename-document/rename-document.component';
import { AddNewFileToMDEComponent } from '../dialogs/add-new-file-to-mde/add-new-file-to-mde.component';
import { TocGenerationService } from '../../services/toc-generation.service';
import { TocProgressService } from '../../services/toc-progress.service';
import { ProjectsService } from '../../services/projects.service';
import { UrlHandlerService } from '../../../services/url-handler.service';
import { P2PService } from '../../../services/p2p.service';
import { ProjectSettingsService } from '../../../projects/services/project-settings.service';
import { ShowFileSystemComponent } from '../../../commons/components/show-file-system/show-file-system.component';
import { ShowFileMetadata } from '../../../commons/components/show-file-system/show-file-metadata';
import { InstallWizardDialogComponent, InstallWizardData } from '../dialogs/install-wizard/install-wizard.component';
import { WorkflowStartDialogComponent } from '../workflow-start-dialog/workflow-start-dialog.component';
import { WorkflowSettingsDialogComponent } from '../workflow-settings-dialog/workflow-settings-dialog.component';
import { AgentLaunchDialogComponent } from '../agent-launch-dialog/agent-launch-dialog.component';
import { AgentScheduleDialogComponent } from '../agent-schedule-dialog/agent-schedule-dialog.component';
import { AppStoreService } from '../../services/app-store.service';
import { BulkExportProgressService } from '../../services/bulk-export-progress.service';
import { FileEventsService } from '../../services/file-events.service';
import { HttpClient, HttpParams } from '@angular/common/http';
import { TranslateService } from '@ngx-translate/core';
import { MarkAssistantService } from '../../../mark-assistant/mark-assistant.service';

const TREE_DATA: IFileInfoNode[] = [];

@Component({
  selector: 'app-md-tree',
  templateUrl: './md-tree.component.html',
  styleUrls: ['./md-tree.component.scss'],
  changeDetection: ChangeDetectionStrategy.OnPush,
  animations: [
    fadeInOnEnterAnimation()
  ]
})
export class MdTreeComponent implements OnInit, AfterViewInit, OnDestroy {

  private hooked: boolean = false;
  private activeNode: any;
  public selectedNode: MdFile | null = null;
  mdFiles: Observable<MdFile[]>;

  // Completed in ngOnDestroy: EVERY subscription in this component must pipe
  // takeUntil(destroy$). This component is destroyed/recreated on each project
  // enter/exit; un-torn-down subscriptions kept dead instances alive and made
  // every file event get processed N times.
  private destroy$ = new Subject<void>();
  
  // BehaviorSubject per tracciare lo stato di indicizzazione
  private indexedFilesSubject = new BehaviorSubject<Set<string>>(new Set());
  indexedFiles$ = this.indexedFilesSubject.asObservable();
  
  // Debouncing per aggiornamenti batch
  private pendingUpdates = new Map<string, boolean>();
  private updateTimer: any = null;
  
  // Contatore delle directory indicizzate
  private indexedFoldersCount = 0;

  // State preservation for tree expansion during branch switch
  private expansionStateBeforeRefresh: Set<string> | null = null;

  // Compact folders - segment hover state
  hoveredSegment: CompactSegment | null = null;
  selectedCompactSegment: CompactSegment | null = null;

  // Sticky scroll (VS Code-style)
  stickyScrollEnabled = true;
  stickyAncestors: IFileInfoNode[] = [];
  private scrollSub: Subscription;

  // Drag & Drop state
  draggedNode: MdFile | null = null;
  dragOverNode: MdFile | null = null;
  dragOverSegment: CompactSegment | null = null;
  private dndMovingPaths: { oldPath: string; newPath: string }[] | null = null;
  /** I documenti trascinati insieme: quelli selezionati con Ctrl/Shift se si trascina uno di loro, altrimenti quello solo. */
  private draggedNodes: MdFile[] = [];
  /** Il pezzo di una riga compattata che si sta trascinando (si vede evidenziato). */
  draggedSegmentPath: string | null = null;
  /** La selezione multipla dei documenti (Ctrl/Shift+clic), per percorso completo. */
  multiSelection = new Map<string, MdFile>();
  /** Il documento da cui parte uno Shift+clic. */
  private selectionAnchor: string | null = null;
  /**
   * La cartella cliccata per ultima: si vede evidenziata e F2 la rinomina. Vale finché non si apre un altro
   * documento (da qui o da fuori: ricerca, link), per questo si ricorda quale era aperto quando è stata cliccata.
   */
  private focusedFolder: { node: MdFile; openWhenClicked: string | null } | null = null;

  // Skeleton loader state
  isLoading = true;

  // Event queue with debounce: accumulates events for 200ms, then processes as batch
  private eventQueue: Array<{ handler: () => void; label: string }> = [];
  private isProcessingQueue = false;
  private batchTimer: any = null;
  private readonly BATCH_DEBOUNCE_MS = 200;

  menuTopLeftPosition = { x: 0, y: 0 }
  @ViewChild(MatMenuTrigger, { static: true }) matMenuTrigger: MatMenuTrigger;


  private _transformer = (node: IFileInfoNode, level: number) => {
    return {
      expandable: (!!node.childrens && node.childrens.length > 0) || node.type == "folder" || node.type == "externalAppRoot" || node.type == "externalAppCategory"
        || node.type == "codeRootFolder" || (node.type == "codeRoot" && node.codeRootStatus === 'Linked'),
      name: node.name,
      level: level,
      path: node.path,
      relativePath: node.path,
      fullPath: node.fullPath,
      type: node.type,
      index: node.index,
      isLoading: node.isLoading,
      childrens: [],
      isIndexed: node.isIndexed,
      indexingStatus: node.indexingStatus,
      indexingProgress: node.indexingProgress,
      developmentTags: node.developmentTags,
      // True when the folder owns a generated TOC file (drives the TOC icon)
      hasToc: node.hasToc,
      // *.agent.md detection is purely name-based: no backend round-trip needed
      isAgentFile: (node.type === 'mdFile' || node.type === 'mdFileTimer')
        && !!node.name && node.name.toLowerCase().endsWith('.agent.md'),
      // Folder "reveal extra content" (eye) state
      hasExtraContent: node.hasExtraContent,
      extraLoaded: node.extraLoaded,
      isExtra: node.isExtra,
      isTextFile: node.isTextFile,
      // Compact folder properties
      isCompacted: node.isCompacted,
      compactedPath: node.compactedPath,
      compactedSegments: node.compactedSegments,
      // External app
      appId: node.appId,
      appExecutable: node.appExecutable,
      appArgs: node.appArgs,
      appIcon: node.appIcon,
      appDescription: node.appDescription,
      // Radice di codice esterna
      codeRootStatus: node.codeRootStatus,
      codeRootReason: node.codeRootReason,
      codeRootRemote: node.codeRootRemote
    };
  }
  // trackBy per fullPath: l'expansionModel del FlatTreeControl di default usa
  // l'IDENTITÀ dell'oggetto-nodo. Gli update incrementali (compact-folder break,
  // createMissingFolderHierarchy, re-fetch) sostituiscono le istanze dei nodi →
  // l'identità cambia → l'espansione "si stacca" dai nodi correnti (icone e figli
  // non si aprono più). Chiavando l'espansione per fullPath (stabile e unico),
  // lo stato di espansione sopravvive al cambio di istanza. Gemello del [trackBy]
  // sul <mat-tree> che riconcilia le righe DOM.
  treeControl = new FlatTreeControl<IFileInfoNode>(
    node => node.level, node => node.expandable,
    // Return tipizzato `any` di proposito: manteniamo K=IFileInfoNode (così i
    // generics di MatTreeFlatDataSource/Flattener restano invariati e il build
    // non va in cascata), ma a runtime l'expansionModel usa la stringa fullPath
    // come chiave — è esattamente ciò che serve per resistere al churn di istanze.
    { trackBy: (node: IFileInfoNode): any => node.fullPath });

  treeFlattener = new MatTreeFlattener(
    this._transformer, node => node.level, node => node.expandable, node => node.childrens);

  dataSource = new MatTreeFlatDataSource(this.treeControl, this.treeFlattener);

  hasChild = (_: number, node: IFileInfoNode) => node.expandable;

  isFolder = (_: number, node: IFileInfoNode) => node.type == "folder";
  isGenericFile = (_: number, node: IFileInfoNode) => node.type == "genericFile";
  isMdPublish = (_: number, node: IFileInfoNode) => node.type == "folder" && node.name == "mdPublish";
  isEmptyRoot = (_: number, node: IFileInfoNode) => node.type == "emptyroot";
  isExternalAppRoot = (_: number, node: IFileInfoNode) => node.type == "externalAppRoot";
  isExternalAppCategory = (_: number, node: IFileInfoNode) => node.type == "externalAppCategory";
  isExternalApp = (_: number, node: IFileInfoNode) => node.type == "externalApp";
  isExternalAppNotInstalled = (_: number, node: IFileInfoNode) => node.type == "externalAppNotInstalled";
  // Radici di codice esterne (R9): la radice @alias, le sue cartelle e i suoi file, in sola lettura
  isCodeRoot = (_: number, node: IFileInfoNode) => node.type == "codeRoot";
  isCodeRootFolder = (_: number, node: IFileInfoNode) => node.type == "codeRootFolder";
  isCodeRootFile = (_: number, node: IFileInfoNode) => node.type == "codeRootFile";

  isImageIcon(icon: string | undefined): boolean {
    if (!icon) return false;
    return icon.startsWith('data:image/') || icon.startsWith('http://') || icon.startsWith('https://');
  }

  ///////////////////////////////


  // P2P availability state
  isP2PAvailable = false;

  // RAG availability state
  isRagEnabled = false;

  constructor(private codeGraph: CodeGraphService, private router: Router,
    private mdFileService: MdFileService,
    private navService: MdNavigationService,
    public dialog: MatDialog,
    private snackBar: MatSnackBar,
    private clipboard: Clipboard,
    private changeDetectorRef: ChangeDetectorRef,
    private mdServerMessages: MdServerMessagesService,
    private tocService: TocGenerationService,
    private tocProgressService: TocProgressService,
    private projectsService: ProjectsService,
    private urlHandlerService: UrlHandlerService,
    private p2pService: P2PService,
    private projectSettingsService: ProjectSettingsService,
    private appStoreService: AppStoreService,
    private bulkExportProgressService: BulkExportProgressService,
    private fileEventsService: FileEventsService,
    private http: HttpClient,
    private translate: TranslateService,
    private markAssistant: MarkAssistantService,
    private codeRootsService: CodeRootsService,
    private elementRef: ElementRef<HTMLElement>,
  ) {
    this.dataSource.data = TREE_DATA;
    this.mdFileService.serverSelectedMdFile.pipe(takeUntil(this.destroy$)).subscribe(_ => {
      const myClonedArray = [];
      _.forEach(val => myClonedArray.push(Object.assign({}, val)));
      while (myClonedArray.length > 1) {
        var toExpand = myClonedArray.pop();
        var test = this.treeControl.dataNodes?.find(_ => _.path == toExpand.path);
        if (test) {
          this.treeControl.expand(test);
        }
      }
      if (myClonedArray.length > 0) {
        var toExpand = myClonedArray.pop();
        this.activeNode = this.treeControl.dataNodes?.find(_ => _.path == toExpand.path);

        if (this.activeNode != undefined && this.activeNode.type == "folder") {
          this.treeControl.expand(this.activeNode);
        }
      }
    });

    // File indicizzati: aggiorna lo stato del nodo. SOLO markForCheck — un
    // detectChanges() sincrono per ogni fileIndexed (la pipeline ne emette uno
    // PER FILE) è il pattern di render rientrante che corrompe il differ del
    // MatTree mentre loadAll sta sostituendo l'albero.
    this.mdServerMessages.fileIndexed$.pipe(takeUntil(this.destroy$)).subscribe(data => {
      const currentSet = this.indexedFilesSubject.value;
      const newSet = new Set(currentSet);
      newSet.add(data.path);
      this.indexedFilesSubject.next(newSet);

      // Trova e aggiorna direttamente il nodo nel dataSource
      this.updateNodeIndexStatus(data.path, true);

      this.changeDetectorRef.markForCheck();
    });

    // L'avanzamento «Costruzione della conoscenza» non sta più qui: è una riga del pannello dei lavori in sfondo
    // (BackgroundWorkService + BackgroundWorkPanelComponent, punto 2d del 14/10/2026), che ascolta parsingProjectStart,
    // knowledgeProgress e parsingProjectStop. La MatSnackBar di prima la chiudeva qualunque altro avviso.

    // Folder spinner sulla tree (independent dal progresso globale)
    this.mdServerMessages.folderIndexingStart$.pipe(takeUntil(this.destroy$)).subscribe(data => {
      const node = this.findNodeByPath(data.path);
      if (node) {
        node.indexingStatus = 'indexing';
        this.changeDetectorRef.markForCheck();
      }
    });

    this.mdServerMessages.folderIndexingComplete$.pipe(takeUntil(this.destroy$)).subscribe(data => {
      const node = this.findNodeByPath(data.path);
      if (node) {
        node.indexingStatus = 'completed';
        this.changeDetectorRef.markForCheck();
      }
      // Il progresso globale è una riga del pannello dei lavori in sfondo (BackgroundWorkService).
    });

    // Mark Actions — recursive "Riassumi documentazione" job emits a `toc-ready`
    // event per folder right after its <name>.md.directory is (re)generated. We
    // flip node.hasToc here so the document icon appears on the folder right
    // away, without waiting for the user to reopen the project. The Mark dialog
    // ignores this phase (MarkAssistantService.onFolderProgress).
    this.mdServerMessages.markFolderProgress$.pipe(takeUntil(this.destroy$)).subscribe(p => {
      if (p?.phase !== 'toc-ready' || !p.folderFullPath) return;
      const node = this.findNodeByPath(p.folderFullPath);
      if (node) {
        node.hasToc = true;
        this.changeDetectorRef.markForCheck();
      }
    });

    // Creazione di nuovi file markdown (queued + debounced)
    this.mdServerMessages.markdownFileCreated$.pipe(takeUntil(this.destroy$)).subscribe(data => {
      this.enqueueEvent(() => this.ifInShownTree(data, () => this.handleNewMarkdownFileCreated(data)), 'fileCreated');
    });

    // Cancellazione di file markdown (queued + debounced)
    this.mdServerMessages.markdownFileDeleted$.pipe(takeUntil(this.destroy$)).subscribe(data => {
      this.enqueueEvent(() => this.handleMarkdownFileDeleted(data), 'fileDeleted');
    });

    // Creazione cartella (queued + debounced)
    this.mdServerMessages.folderCreated$.pipe(takeUntil(this.destroy$)).subscribe(data => {
      this.enqueueEvent(() => this.ifInShownTree(data, () => this.handleFolderCreated(data)), 'folderCreated');
    });

    // Contenuto non-.md di una cartella cambiato sul disco (queued + debounced): occhio e file rivelati.
    this.mdServerMessages.folderContentChanged$.pipe(takeUntil(this.destroy$)).subscribe(data => {
      this.enqueueEvent(() => this.handleFolderContentChanged(data), 'folderContentChanged');
    });

    // Riga compattata spezzata: se era aperta, restano aperte testa e coda (le chiavi cambiano).
    this.mdFileService.compactChainBroken$.pipe(takeUntil(this.destroy$)).subscribe(({ rowKey, headKey, tailKey }) => {
      // trackBy del treeControl = fullPath: a runtime l'expansionModel contiene stringhe.
      const model = this.treeControl.expansionModel as unknown as { isSelected(k: string): boolean; select(...k: string[]): void };
      if (model.isSelected(rowKey)) model.select(headKey, tailKey);
    });

    // Cancellazione cartella (queued + debounced)
    this.mdServerMessages.folderDeleted$.pipe(takeUntil(this.destroy$)).subscribe(data => {
      this.enqueueEvent(() => this.handleFolderDeleted(data), 'folderDeleted');
    });

    // Rename cartella → rewrite ricorsivo dei path nel tree
    this.mdServerMessages.folderRenamed$.pipe(takeUntil(this.destroy$)).subscribe(data => {
      const oldFullPath = data.oldFullPath || data.OldFullPath;
      const newFullPath = data.fullPath || data.FullPath;
      console.log(`✏️ folderRenamed: ${oldFullPath} → ${newFullPath}`);
      const updated = this.mdFileService.renameFolderInDataStore(oldFullPath, newFullPath);
      if (!updated) {
        // Cartella non nel tree (mai espansa) — nulla da fare
        console.log('📂 [folderRenamed] Folder not in tree (unexpanded) — nothing to update');
      }
      this.changeDetectorRef.markForCheck();
    });

    // Storm FSW → processa il payload deduplicato incrementalmente.
    // NON scarta la coda eventi: gli eventi individuali pre-soglia NON fanno
    // parte del batch storm (il backend batcha solo i post-soglia), quindi
    // buttarli via significava perdere cambiamenti. Le mutazioni sono
    // idempotenti, l'eventuale sovrapposizione è innocua.
    this.mdServerMessages.fileSystemStorm$.pipe(takeUntil(this.destroy$)).subscribe(changes => {
      console.log(`⚡ FileSystem storm ended - ${changes?.length || 0} deduplicated changes`);
      this.flushEventQueue();
      const ours = (changes || []).filter(c => this.mdFileService.isInShownTree(c.fullPath || c.FullPath));
      if (ours.length > 0) {
        this.processStormChanges(ours);
      }
    });

    // Listener per forzare change detection (Rule #1 fix) - seguendo il pattern SignalR
    this.mdServerMessages.addRule1ForceUpdateListener((data, component) => {
      // Questo non verrà mai chiamato perché non c'è un vero evento SignalR
    }, this);

    // Git branch switch / pull - capture expansion state BEFORE refresh
    this.mdServerMessages.gitBranchSwitched$.pipe(takeUntil(this.destroy$)).subscribe(() => {
      console.log('🔄 Git branch switched detected - capturing expansion state');
      this.expansionStateBeforeRefresh = this.captureExpansionState();
      console.log('📦 Captured', this.expansionStateBeforeRefresh.size, 'expanded nodes');
    });

    this.mdServerMessages.gitPullRefreshed$.pipe(takeUntil(this.destroy$)).subscribe(() => {
      console.log('🔄 Git pull detected - capturing expansion state');
      this.expansionStateBeforeRefresh = this.captureExpansionState();
      console.log('📦 Captured', this.expansionStateBeforeRefresh.size, 'expanded nodes');
    });

    // Listener per cambio progetto - mostra skeleton loader
    this.projectsService.projectChanging$.pipe(takeUntil(this.destroy$)).subscribe(() => {
      console.log('🔄 Project changing - showing skeleton loader');
      this.isLoading = true;
      this.changeDetectorRef.markForCheck();
    });

    // Quello che l'albero non ha potuto mostrare (cartelle program ignorate o assenti): detto, non taciuto.
    this.mdFileService.treeNotices$.pipe(takeUntil(this.destroy$)).subscribe(notices => {
      this.snackBar.open(notices.join('\n'), 'OK', { duration: 15000, panelClass: 'snackbar-multiline' });
    });

    // Listener per "Reveal in Tree" dal pulsante mirino nel sidenav
    this.mdFileService.revealInTree$.pipe(takeUntil(this.destroy$)).subscribe(file => {
      this.revealAndScrollToNode(file);
    });

    // FSW overflow/errore: md-file.service fa già il reload completo; qui solo
    // il feedback visibile all'utente (mai recovery silenzioso).
    this.mdServerMessages.fileSystemWatcherError$.pipe(takeUntil(this.destroy$)).subscribe(data => {
      // limite dei watch del sistema pieno: alcune cartelle non si aggiornano da sole, e lo si dice (non si ripete:
      // il backend lo segnala una volta per watcher)
      const key = data?.reason === 'watch-limit' ? 'MD_TREE.WATCHER_LIMIT' : 'MD_TREE.WATCHER_OVERFLOW_RELOAD';
      this.snackBar.open(this.translate.instant(key), 'OK', { duration: data?.reason === 'watch-limit' ? 15000 : 5000 });
    });
    this.mdServerMessages.ignoreRulesChanged$.pipe(takeUntil(this.destroy$)).subscribe(data => {
      this.snackBar.open(this.translate.instant('MD_TREE.IGNORE_RULES_CHANGED', { file: data?.file }), '', { duration: 4000 });
    });
  }
 
  //="{ value: '', params: { delay: node.index * 100 } }"
  ngOnInit(): void {
    // Radici di codice esterne (sprint 2026-10-12, F5): all'apertura del progetto, se qualcuna qui non si può usare,
    // un avviso — una volta per sessione, con «non ricordarmelo più» salvato nel database dell'utente.
    this.projectsService.currentProjects$.pipe(
      map(p => p?.path),
      filter((path): path is string => !!path),
      distinctUntilChanged(),
      takeUntil(this.destroy$),
    ).subscribe(path => { this.loadCodeRootNodes(path); this.remindUnlinkedCodeRoots(path); this.loadWorkflowDocs(path); });

    // Subscribe to P2P availability
    this.p2pService.isAvailable$.pipe(takeUntil(this.destroy$)).subscribe(available => {
      this.isP2PAvailable = available;
    });

    // Subscribe to RAG enabled status
    this.projectsService.ragEnabled$.pipe(takeUntil(this.destroy$)).subscribe(enabled => {
      this.isRagEnabled = enabled;
      this.changeDetectorRef.markForCheck();
    });

    this.loadStickyScrollSetting();

    this.mdFiles = this.mdFileService.mdFiles;
    this.mdFileService.mdFiles.pipe(takeUntil(this.destroy$)).subscribe(data => {
      // Ignora emissioni vuote (BehaviorSubject emette [] inizialmente)
      if (data && data.length > 0) {
        // COALESCE: durante una raffica di update incrementali (es. un agente che
        // crea molti file) questa subscription emette N volte in un singolo stack
        // sincrono. Il vecchio codice faceva N volte `dataSource.data=[...]` +
        // `detectChanges()` rientrante: i render del CDK MatTree si calpestavano,
        // corrompendo il suo differ e lasciando righe DOM orfane NON più rimovibili
        // (nemmeno con dataSource.data=[]; solo il reload le sanava).
        // Ora bufferizziamo l'ultima emissione e applichiamo UN solo render per
        // microtask → il differ resta consistente. I DATI restano incrementali:
        // cambia solo la cadenza con cui vengono spinti nella view.
        this._pendingTreeData = data;
        this.scheduleTreeRender();
      }
    });
    this.mdFileService.loadAll(this.deferredOpenProject, this);
  }

  private initializeNodeProperties(nodes: any[]): void {
    nodes.forEach(node => {
      node.index = 0;
      if (node.level === 0) {
        node.index = Math.floor(Math.random() * 5);
      }
      // Inizializza la proprietà isIndexed per tutti i file markdown
      if (node.type === 'mdFile' || node.type === 'mdFileTimer') {
        node.isIndexed = node.isIndexed || false; // Mantieni il valore esistente o imposta false
      }
      // Ricorsione per i children
      if (node.childrens && node.childrens.length > 0) {
        this.initializeNodeProperties(node.childrens);
      }
    });
  }

  // ── Coalescing del rendering dell'albero ──
  // Buffer dell'ultima emissione + flag di scheduling. Più emissioni nello stesso
  // stack sincrono (raffica) collassano in un solo render nel microtask successivo,
  // evitando il rendering rientrante che corrompe il differ del MatTree.
  private _pendingTreeData: any[] | null = null;
  // L'ultimo albero del progetto: le radici esterne si ridisegnano senza aspettare un'emissione del dataStore
  private lastProjectTreeData: any[] = [];
  private _treeRenderScheduled = false;

  private scheduleTreeRender(): void {
    if (this._treeRenderScheduled) { return; }
    this._treeRenderScheduled = true;
    Promise.resolve().then(() => {
      this._treeRenderScheduled = false;
      const data = this._pendingTreeData;
      this._pendingTreeData = null;
      if (!data || (data.length === 0 && this.codeRootNodes.length === 0)) { return; }

      // Inizializza ricorsivamente tutte le proprietà
      this.initializeNodeProperties(data);
      this.lastProjectTreeData = data;
      // Una NUOVA array per il change detection con OnPush; le radici esterne in fondo, dopo il progetto
      this.dataSource.data = [...data, ...this.codeRootNodes];

      // Restore expansion state if we have saved state (from branch switch)
      if (this.expansionStateBeforeRefresh !== null) {
        this.restoreExpansionState(this.expansionStateBeforeRefresh);
        this.expansionStateBeforeRefresh = null; // Clear after use
      }

      // Nascondi skeleton loader quando i dati REALI arrivano
      this.isLoading = false;

      // OnPush: solo markForCheck. NIENTE detectChanges() sincrono: era la fonte
      // del rendering rientrante che corrompeva il differ del MatTree.
      this.changeDetectorRef.markForCheck();
      this.refreshStickyAncestors();
    });
  }

  deferredOpenProject(data, objectThis: MdTreeComponent): void {
    // Check if URL handler is opening a specific document - skip landing page in that case
    if (objectThis.urlHandlerService.skipLandingPage) {
      console.log('🚫 [deferredOpenProject] Skipping landing page - URL handler is opening a specific document');
      return;
    }

    objectThis.mdFileService.getLandingPage().subscribe(node => {
      if (node != null) {
        console.log('🏠 Landing page trovata:', node.name, 'Path:', node.fullPath);

        // Aspetta che l'albero sia completamente renderizzato
        setTimeout(() => {
          console.log('🌳 TreeControl dataNodes count:', objectThis.treeControl.dataNodes?.length);

          // Espandi manualmente l'albero fino al file
          objectThis.expandToLandingPage(node);

          // Usa setSelectedMdFileFromServer per attivare l'espansione dell'albero
          objectThis.mdFileService.setSelectedMdFileFromServer(node);
          objectThis.mdFileService.setSelectedMdFileFromSideNav(node);
          objectThis.navService.setNewNavigation(node);
          objectThis.activeNode = node;
          objectThis.selectedNode = node;
          objectThis.changeDetectorRef.markForCheck();
        }, 500);
      }
    });
  }

  onRightClick(event: MouseEvent, item) {
    // preventDefault avoids to show the visualization of the right-click menu of the browser
    event.preventDefault();
    if (item == null) {
      item = new MdFile("root", "root", 0, false);
      item.fullPath = "root";
    }
    // we record the mouse position in our object
    this.menuTopLeftPosition.x = event.clientX;
    this.menuTopLeftPosition.y = event.clientY;

    // Recompute the "extra content revealed?" state from the ACTUAL tree contents at open time.
    // The reveal/hide menu entries key off item.extraLoaded; deriving it here (instead of relying
    // on a mutated-and-propagated flag) makes the toggle deterministic — the eye_off appears iff
    // the folder currently shows revealed isExtra children.
    if (item?.name === 'root' && item.type !== 'folder') {
      // La radice: il suo occhio vive sul nodo «emptyroot» (il primo livello che l'albero non mostra).
      item.hasExtraContent = !!this.mdFileService.getRootNode()?.hasExtraContent;
      item.extraLoaded = this.folderHasRevealedExtras(item);
    } else if (item && item.type === 'folder') {
      // Il flag dell'occhio dal dataStore, non dalla riga: il CDK tree riusa la riga con i dati
      // vecchi, e un flag cambiato sul disco (folderContentChanged) non ci arriverebbe.
      const known = this.mdFileService.getFolderExtraContent(this.getFolderRevealPath(item));
      if (known !== undefined) item.hasExtraContent = known;
      item.extraLoaded = this.folderHasRevealedExtras(item);
    }

    // we open the menu
    // we pass to the menu the information about our object
    this.matMenuTrigger.menuData = { item: item }

    // we open the menu
    this.matMenuTrigger.openMenu();

  }

  // ==================== Compact Folder Segment Methods ====================

  onSegmentHover(segment: CompactSegment): void {
    this.hoveredSegment = segment;
  }

  onSegmentLeave(): void {
    this.hoveredSegment = null;
  }

  /**
   * Un pezzo di una riga compattata come cartella a sé (menu, trascinamento, F2). La riga ha il percorso del PRIMO
   * pezzo: qui si ricostruisce quello del pezzo voluto.
   */
  private segmentAsFolder(segment: CompactSegment, node: MdFile): MdFile {
    // Build a synthetic MdFile representing the clicked segment. Downstream
    // consumers (openTocDirectory → navigateToTocFile, createDirectoryOn, etc.)
    // rely on relativePath being populated; without it they hit the no-prefix
    // fallback and end up writing files at the project root.
    const segmentItem = new MdFile(segment.name, segment.fullPath, segment.level, true);
    segmentItem.fullPath = segment.fullPath;
    segmentItem.type = 'folder';

    if (node.isCompacted && node.compactedSegments && node.relativePath != null) {
      // The compact node's own relativePath is the FIRST segment of the chain
      // (compactSingleNode never reassigns it). Extend it forward by appending
      // the names of the segments between index 1 and the clicked segment.
      const idx = node.compactedSegments.findIndex(s => s.fullPath === segment.fullPath);
      const baseRel = node.relativePath.replace(/\\/g, '/');
      if (idx === 0) {
        segmentItem.relativePath = node.relativePath;
      } else if (idx > 0) {
        const extra = node.compactedSegments.slice(1, idx + 1).map(s => s.name).join('/');
        segmentItem.relativePath = `${baseRel}/${extra}`;
      }

      // Occhio "reveal contenuto extra" su OGNI segmento che ha contenuto nascosto: l'ultimo
      // prende il flag della riga (compactSingleNode ci copia quello del segmento profondo), gli
      // intermedi il proprio da compactedSegments. Il reveal di un intermedio spezza la catena
      // in quel punto (addFileToParent → breakCompactFolderAt): prima del 28/09/2026 l'occhio
      // c'era solo sull'ultimo, e `scripts/` sotto `login.e2e` restava irraggiungibile.
      // I tag del segmento: senza, il menu non sapeva che la cartella è già program (e «togli» la rimarcava)
      if (idx >= 0) {
        segmentItem.developmentTags = node.compactedSegments[idx].developmentTags ?? (idx === 0 ? node.developmentTags : undefined);
      }
      if (idx >= 0) {
        segmentItem.hasExtraContent = this.mdFileService.getFolderExtraContent(segment.fullPath)
          ?? (idx === node.compactedSegments.length - 1
            ? node.hasExtraContent
            : !!node.compactedSegments[idx].hasExtraContent);
        segmentItem.extraLoaded = this.folderHasRevealedExtras(segmentItem);
      }
    }
    return segmentItem;
  }

  onSegmentRightClick(event: MouseEvent, segment: CompactSegment, node: MdFile): void {
    event.preventDefault();
    event.stopPropagation();

    // Store the selected segment for use in create operations
    this.selectedCompactSegment = segment;

    const segmentItem = this.segmentAsFolder(segment, node);

    this.menuTopLeftPosition.x = event.clientX;
    this.menuTopLeftPosition.y = event.clientY;
    this.matMenuTrigger.menuData = { item: segmentItem };
    this.matMenuTrigger.openMenu();
  }

  // ==================== End Compact Folder Methods ====================

  public async getNode(node: MdFile) {
    // NOTA gating rimosso il 2026-05-23:
    // Prima qui c'era un early-return per `isFileWaiting(node)` (file non
    // ancora indicizzato) che apriva una snackbar "FILE_INDEXING" e bloccava
    // l'apertura. L'indicizzazione popola LinkInsideMarkdown ed embedding RAG,
    // ma il file in sé è leggibile da subito. Il blocco contraddiceva il
    // design async della pipeline (vedi IndexingPipelineService + Task.Yield).

    // External app: check for updates, then navigate to embedded view
    if (node.type === 'externalApp') {
      console.log('[md-tree] Opening external app:', node.appId, 'executable:', node.appExecutable);
      this.appStoreService.checkUpdate(node.appId).subscribe({
        next: (result) => {
          if (result.hasUpdate && result.catalogApp) {
            const dialogRef = this.dialog.open(InstallWizardDialogComponent, {
              width: '480px',
              data: {
                appId: node.appId,
                appName: node.name,
                appDescription: node.appDescription,
                appIcon: node.appIcon,
                mode: 'update',
                installedVersion: result.installedVersion,
                catalogApp: result.catalogApp
              } as InstallWizardData
            });
            dialogRef.afterClosed().subscribe(closeResult => {
              if (closeResult === 'updated') {
                // Force ExternalAppComponent to re-launch by emitting null first
                this.mdFileService.setSelectedMdFileFromSideNav(null);
                setTimeout(() => this.openExternalApp(node), 300);
              } else {
                this.openExternalApp(node);
              }
            });
          } else {
            this.openExternalApp(node);
          }
        },
        error: () => {
          // If check fails, open app anyway
          this.openExternalApp(node);
        }
      });
      return;
    }
    if (node.type === 'externalAppNotInstalled') {
      this.dialog.open(InstallWizardDialogComponent, {
        width: '480px',
        data: {
          appId: node.appId,
          appName: node.name,
          appDescription: node.appDescription,
          appIcon: node.appIcon,
          mode: 'install'
        } as InstallWizardData
      });
      return;
    }

    // PromptLab file: navigate to PromptLab view
    if (node.type === 'promptlab') {
      try {
        await this.router.navigate(['/main/navigation/promptlab']);
        this.mdFileService.setSelectedMdFileFromSideNav(node);
        this.navService.setNewNavigation(node);
        this.activeNode = node;
        this.selectedNode = node;
        this.changeDetectorRef.markForCheck();
      } catch (error) {
        console.error('PromptLab navigation failed:', error);
        this.snackBar.open(this.translate.instant('MD_TREE.NAV_ERROR_PROMPTLAB'), 'OK', { duration: 3000 });
      }
      return;
    }

    try {
      // ✅ ASPETTA che la navigazione sia completata
      await this.router.navigate(['/main/navigation/document']);

      // ✅ SOLO DOPO navigazione riuscita, aggiorna gli stati
      this.mdFileService.setSelectedMdFileFromSideNav(node);
      this.navService.setNewNavigation(node);
      this.activeNode = node;
      this.selectedNode = node;
      this.changeDetectorRef.markForCheck();

    } catch (error) {
      // ✅ Se navigazione fallisce, nessun state viene cambiato
      console.error('Navigation failed:', error);
      this.snackBar.open(this.translate.instant('MD_TREE.NAV_ERROR'), 'OK', { duration: 3000 });
    }
  }

  private async openExternalApp(node: MdFile): Promise<void> {
    await this.router.navigate(['/main/navigation/external-app']);
    this.mdFileService.setSelectedMdFileFromSideNav(node);
  }

  // ==================== Drag & Drop ====================

  onDragStart(event: DragEvent, node: MdFile): void {
    const projectPath = this.projectsService.currentProjects$.value?.path || '';
    const isProjectFolder = node.type === 'folder' && !!projectPath
      && node.fullPath.toLowerCase().startsWith(projectPath.toLowerCase())
      && node.fullPath.length > projectPath.length;
    if (node.type !== 'mdFile' && node.type !== 'mdFileTimer' && !isProjectFolder) {
      event.preventDefault();
      return;
    }
    // Di una riga compattata si trascina il pezzo afferrato, non la prima cartella della catena.
    if (node.isCompacted) {
      node = this.pointedFolder(node);
      this.draggedSegmentPath = node.fullPath;
      const label = (this.elementRef.nativeElement as HTMLElement)
        .querySelector(`.compact-segment[data-fullpath="${CSS.escape(node.fullPath)}"]`) as HTMLElement | null;
      if (label) event.dataTransfer.setDragImage(label, 8, 8);
      this.changeDetectorRef.markForCheck();
    }
    this.draggedNode = node;
    // Trascinando un documento selezionato si portano tutti i selezionati; uno non selezionato va da solo.
    this.draggedNodes = this.multiSelection.has(node.fullPath) && this.multiSelection.size > 1
      ? Array.from(this.multiSelection.values())
      : [node];
    event.dataTransfer.effectAllowed = 'move';
    event.dataTransfer.setData('text/plain', node.fullPath);
    event.stopPropagation();
  }

  onDragEnd(event: DragEvent): void {
    this.draggedSegmentPath = null;
    this.draggedNode = null;
    this.draggedNodes = [];
    this.dragOverNode = null;
    this.dragOverSegment = null;
  }

  /** Una cartella non si rilascia dentro se stessa né in una sua sottocartella. */
  private isInsideDragged(targetPath: string, dragged: MdFile[] = this.draggedNodes): boolean {
    const t = (targetPath || '').toLowerCase();
    return dragged.some(d => d.type === 'folder'
      && (t === d.fullPath.toLowerCase() || t.startsWith(d.fullPath.toLowerCase() + '/') || t.startsWith(d.fullPath.toLowerCase() + '\\')));
  }

  onDragOver(event: DragEvent, node: MdFile): void {
    if (node.type !== 'folder' || !this.draggedNode || this.isInsideDragged(node.fullPath)) {
      return;
    }
    event.preventDefault();
    event.dataTransfer.dropEffect = 'move';
    // Only highlight the whole node if no compact segment is being hovered
    if (!this.dragOverSegment) {
      this.dragOverNode = node;
    }
  }

  onDragLeave(event: DragEvent): void {
    this.dragOverNode = null;
  }

  // Drag over a specific compact segment
  onSegmentDragOver(event: DragEvent, segment: CompactSegment, node: MdFile): void {
    if (node.type !== 'folder' || !this.draggedNode || this.isInsideDragged(segment.fullPath)) {
      return;
    }
    event.preventDefault();
    event.stopPropagation();
    event.dataTransfer.dropEffect = 'move';
    this.dragOverSegment = segment;
    this.dragOverNode = null; // Don't highlight the whole row
  }

  onSegmentDragLeave(event: DragEvent): void {
    this.dragOverSegment = null;
  }

  // Drop on a specific compact segment
  onSegmentDrop(event: DragEvent, segment: CompactSegment, node: MdFile): void {
    event.preventDefault();
    event.stopPropagation();
    this.performDrop(segment.fullPath, segment.name);
  }

  onDrop(event: DragEvent, node: MdFile): void {
    event.preventDefault();
    event.stopPropagation();
    console.log('[DnD] onDrop', { nodeType: node.type, nodeName: node.name, hasDraggedNode: !!this.draggedNode, hasSegment: !!this.dragOverSegment });

    if (!this.draggedNode || node.type !== 'folder') {
      console.warn('[DnD] onDrop aborted: draggedNode=' + !!this.draggedNode + ', nodeType=' + node.type);
      this.draggedNode = null;
      this.dragOverNode = null;
      this.dragOverSegment = null;
      return;
    }

    // If a compact segment was hovered, use its path
    const targetPath = this.dragOverSegment ? this.dragOverSegment.fullPath : node.fullPath;
    const targetName = this.dragOverSegment ? this.dragOverSegment.name : node.name;
    this.performDrop(targetPath, targetName);
  }

  private performDrop(targetPath: string, targetName: string): void {
    if (!this.draggedNode) {
      this.dragOverNode = null;
      this.dragOverSegment = null;
      return;
    }
    const dragged = this.draggedNodes.length ? this.draggedNodes : [this.draggedNode];
    this.draggedNode = null;
    this.draggedNodes = [];
    this.dragOverNode = null;
    this.dragOverSegment = null;

    // Quelli già nella cartella restano dove sono.
    if (this.isInsideDragged(targetPath, dragged)) return;
    const files = dragged.filter(f => this.getParentDirPath(f.fullPath) !== targetPath);
    if (files.length === 0) {
      this.snackBar.open(this.translate.instant('MD_TREE.ALREADY_IN_FOLDER'), '', { duration: 2000 });
      return;
    }

    const separator = (files[0].fullPath.includes('\\') ? '\\' : '/');
    // Prima della chiamata: i gestori SignalR saltano gli eventi del watcher di questi file.
    this.dndMovingPaths = files.map(f => ({ oldPath: f.fullPath, newPath: targetPath + separator + f.name }));

    this.mdFileService.moveMdFiles(files, targetPath).subscribe({
      next: () => {
        const message = files.length === 1
          ? this.translate.instant('MD_TREE.MOVED_FILE', { fileName: files[0].name, targetName })
          : this.translate.instant('MD_TREE.MOVED_FILES', { count: files.length, targetName });
        this.snackBar.open(message, 'OK', { duration: 3000 });
        const folders = files.filter(f => f.type === 'folder');
        if (folders.length) this.reloadTreeAfterFolderMoves(
          folders.map(f => ({ oldPath: f.fullPath, newPath: targetPath + separator + f.name })), targetPath);
        else this.showMovedInTree(files, targetPath, separator);
        this.clearMultiSelection();
      },
      error: (err) => {
        console.error('[DnD] moveMdFiles error:', err);
        // Interrotto a metà: quelli spostati si mostrano al posto nuovo.
        const movedFrom: string[] = (err?.error?.moved || []).map((m: { from: string }) => m.from);
        const moved = files.filter(f => movedFrom.some(p => p.toLowerCase() === f.fullPath.toLowerCase()));
        if (moved.length) this.showMovedInTree(moved, targetPath, separator);
        else this.dndMovingPaths = null;
        this.snackBar.open(this.translate.instant('MD_TREE.MOVE_ERROR', { error: err?.error?.error || err?.error?.message || err.message }),
          'OK', { duration: 10000 });
      }
    });
  }

  /**
   * Dopo lo spostamento o la rinomina di cartelle l'albero si ricarica come dopo un pull: livelli, cartelle compattate e
   * figli li ricostruisce il servizio. Le cartelle aperte restano aperte, con i percorsi nuovi; se il documento aperto
   * stava in una di quelle cartelle, la pagina lo riapre dal posto nuovo.
   */
  private reloadTreeAfterFolderMoves(moves: { oldPath: string; newPath: string }[], alsoExpand: string | null): void {
    const sep = (p: string) => (p.includes('\\') ? '\\' : '/');
    const remap = (path: string): string => {
      for (const m of moves) {
        const o = m.oldPath.toLowerCase();
        const p = path.toLowerCase();
        if (p === o || p.startsWith(o + sep(m.oldPath))) return m.newPath + path.substring(m.oldPath.length);
      }
      return path;
    };
    const remapped = new Set<string>(Array.from(this.captureExpansionState()).map(remap));
    if (alsoExpand) remapped.add(alsoExpand);
    this.expansionStateBeforeRefresh = remapped;
    this.dndMovingPaths = null;

    const open = this.selectedNode;
    if (open && (open.type === 'mdFile' || open.type === 'mdFileTimer')) {
      const newFull = remap(open.fullPath);
      if (newFull !== open.fullPath) {
        const projectPath = this.projectsService.currentProjects$.value?.path || '';
        const rel = newFull.toLowerCase().startsWith(projectPath.toLowerCase()) ? newFull.substring(projectPath.length) : newFull;
        this.getNode({ ...open, fullPath: newFull, relativePath: rel, path: rel.replace(/\\/g, '/') } as MdFile);
      }
    }
    this.mdFileService.loadAll(null, null);
  }

  /** L'albero dopo uno spostamento, senza ricaricarlo: ogni documento esce dalla cartella vecchia ed entra nella nuova. */
  private showMovedInTree(files: MdFile[], targetPath: string, separator: string): void {
    const expandedPaths = this.captureExpansionState();
    const projectPath = this.projectsService.currentProjects$.value?.path || '';
    const indexed = new Set(this.indexedFilesSubject.value);
    for (const file of files) {
      const newFullPath = targetPath + separator + file.name;
      this.mdFileService.recursiveDeleteFileFromDataStore(file);
      let newRelativePath = newFullPath;
      if (projectPath && newFullPath.toLowerCase().startsWith(projectPath.toLowerCase())) {
        newRelativePath = newFullPath.substring(projectPath.length).replace(/^[\\/]/, '');
      }
      this.mdFileService.addFileToParent({
        ...file,
        fullPath: newFullPath,
        relativePath: newRelativePath,
        path: newRelativePath.replace(/\\/g, '/'),
        fullDirectoryPath: targetPath,
        isIndexed: true,
        indexingStatus: 'completed'
      } as MdFile, targetPath);
      indexed.delete(file.fullPath);
      indexed.add(newFullPath);
    }
    this.indexedFilesSubject.next(indexed);
    this.restoreExpansionState(expandedPaths);
    this.changeDetectorRef.markForCheck();
    // Gli eventi del watcher arrivano in ritardo: si ignorano ancora per un poco.
    setTimeout(() => { this.dndMovingPaths = null; }, 500);
  }

  // ==================== End Drag & Drop ====================

  // Manu management

  createMdOn(node: MdFile) {

    this.dialog.open(NewMarkdownComponent, {
      width: '400px',
      data: node,
      panelClass: 'new-markdown-dialog',
    });
  }

  setMdAsLandingPage(node: MdFile) {
    this.mdFileService.SetLandingPage(node).subscribe(_ => {
      this.snackBar.open(this.translate.instant('MD_TREE.IS_LANDING_PAGE', { name: node.name }), 'OK', { duration: 5000 });
      
      // Espandi manualmente l'albero fino al file
      setTimeout(() => {
        this.expandToLandingPage(node);
        
        // Seleziona e espandi automaticamente la nuova landing page
        this.mdFileService.setSelectedMdFileFromServer(node);
        this.mdFileService.setSelectedMdFileFromSideNav(node);
        this.navService.setNewNavigation(node);
        this.activeNode = node;
        this.selectedNode = node;
        this.changeDetectorRef.markForCheck();
        
        // Naviga al documento
        this.router.navigate(['/main/navigation/document']);
      }, 100);
    });
  }

  /** «Rinomina» dal menu o con F2: la finestra chiede il nome, poi l'albero e la pagina passano al nome nuovo. */
  renameDocument(node: MdFile): void {
    this.dialog.open(RenameDocumentComponent, { width: '420px', data: node, autoFocus: false })
      .afterClosed().subscribe((result: RenamedDocument | null) => {
        if (!result) return;
        this.showRenamedInTree(node, result);
        this.snackBar.open(this.translate.instant('MD_TREE.RENAMED_FILE', { oldName: result.oldName, newName: result.newName }),
          'OK', { duration: 3000 });
      });
  }

  /** F2 sul documento selezionato nell'albero, come in ogni esploratore di file; mai mentre si scrive altrove. */
  @HostListener('document:keydown.f2', ['$event'])
  onF2(event: KeyboardEvent): void {
    const target = event.target as HTMLElement | null;
    if (target && (target.isContentEditable || ['INPUT', 'TEXTAREA', 'SELECT'].includes(target.tagName))) return;
    if (this.dialog.openDialogs.length > 0) return;
    const folder = this.currentFocusedFolder();
    if (folder) {
      event.preventDefault();
      this.renameDirectoryOn(folder);
      return;
    }
    const node = this.selectedNode;
    if (!node || !this.isMovableDocument(node)) return;
    event.preventDefault();
    this.renameDocument(node);
  }

  /** Il documento rinominato prende il posto del vecchio nell'albero; se era quello aperto, la pagina lo riapre. */
  private showRenamedInTree(node: MdFile, result: RenamedDocument): void {
    const expandedPaths = this.captureExpansionState();
    const wasOpen = this.selectedNode?.fullPath === node.fullPath || this.activeNode?.fullPath === node.fullPath;
    const replaceName = (p: string) => (p || '').substring(0, (p || '').length - node.name.length) + result.newName;
    const renamed = {
      ...node,
      name: result.newName,
      fullPath: result.newPath,
      relativePath: replaceName(node.relativePath),
      path: replaceName(node.path),
    } as MdFile;
    this.dndMovingPaths = [{ oldPath: result.oldPath, newPath: result.newPath }];
    this.mdFileService.recursiveDeleteFileFromDataStore(node);
    this.mdFileService.addFileToParent(renamed, this.getParentDirPath(result.newPath));
    const indexed = new Set(this.indexedFilesSubject.value);
    indexed.delete(result.oldPath);
    indexed.add(result.newPath);
    this.indexedFilesSubject.next(indexed);
    this.restoreExpansionState(expandedPaths);
    this.changeDetectorRef.markForCheck();
    setTimeout(() => { this.dndMovingPaths = null; }, 500);
    if (wasOpen) this.getNode(renamed);
  }

  moveDocument(node: MdFile):void {
    this.dialog.open(MoveMdFileComponent, {
      width: '300px',
      data: node,
    });
  }

  createDirectoryOn(node: MdFile) {
    if (node == null) {
      node = new MdFile("root", "root", 0, false);
      node.fullPath = "root";
    }
    this.dialog.open(NewDirectoryComponent, {
      width: '300px',
      data: node,
    });
  }

  /** «Rinomina cartella»: la stessa finestra dei documenti; la cartella si rinomina davvero sul disco, con i link. */
  /**
   * La cartella a cui si riferisce un gesto sulla riga: per una riga compattata («arch / dettagli») il pezzo sotto il
   * mouse; fuori dai nomi (l'icona) l'ultimo, la cartella di cui la riga mostra il contenuto.
   */
  private pointedFolder(node: MdFile): MdFile {
    const segs = node.isCompacted ? node.compactedSegments : null;
    if (!segs?.length) return node;
    const segment = segs.find(s => s.fullPath === this.hoveredSegment?.fullPath) ?? segs[segs.length - 1];
    return this.segmentAsFolder(segment, node);
  }

  renameDirectoryOn(node: MdFile) {
    if (!node || node.type !== 'folder') return;
    this.dialog.open(RenameDocumentComponent, { width: '420px', data: node, autoFocus: false })
      .afterClosed().subscribe((result: RenamedDocument | null) => {
        if (!result) return;
        this.reloadTreeAfterFolderMoves([{ oldPath: result.oldPath, newPath: result.newPath }], null);
        this.snackBar.open(this.translate.instant('MD_TREE.RENAMED_FILE', { oldName: result.oldName, newName: result.newName }),
          'OK', { duration: 3000 });
      });
  }


  openFolderOn(node: MdFile) {
    console.log('[MdTreeComponent] openFolderOn() called');
    console.log('[MdTreeComponent] node:', node);
    console.log('[MdTreeComponent] node.fullPath:', node.fullPath);
    
    this.mdFileService.openFolderOnFileExplorer(node).subscribe(
      result => {
        console.log('[MdTreeComponent] openFolderOnFileExplorer success:', result);
        this.snackBar.open(this.translate.instant('MD_TREE.EXPLORER_OPENED'), '', { duration: 500 });
      },
      error => {
        console.error('[MdTreeComponent] openFolderOnFileExplorer error:', error);
        this.snackBar.open(this.translate.instant('MD_TREE.EXPLORER_ERROR', { error: error.message }), '', { duration: 3000 });
      }
    );
  }

  async openTocDirectory(node: MdFile) {
    // Deterministic TOC: always regenerate, then navigate to the .md.directory file.
    // The generation reads the file system + each doc's TL;DR + MD5 hash, and pushes the
    // folder's .mde-doc/*.kg.cypher scripts to Neo4j when the knowledge graph is on. No AI involved.
    this.generateTocWithAI(node, true);
  }

  /**
   * Summons the Mark assistant scoped to a folder. Mark opens its window with a
   * context menu of folder actions (currently just "Riassumi documentazione").
   * Resolves the folder path through the same compact-folder convention as
   * generateTocWithAI — for a compacted node the real folder is the LAST segment.
   */
  openMarkForFolder(node: MdFile) {
    if (node == null) return;
    const lastSeg = node.isCompacted && node.compactedSegments?.length
      ? node.compactedSegments[node.compactedSegments.length - 1]
      : null;
    const folderFullPath = lastSeg ? lastSeg.fullPath : node.fullPath;
    const folderName = lastSeg ? lastSeg.name : node.name;
    this.markAssistant.launchFolderActions({ folderFullPath, folderName });
  }

  /** I documenti registrati come workflow del progetto (agentCity.workflowDocs), in minuscolo con «/». */
  private workflowDocs = new Set<string>();

  private loadWorkflowDocs(projectPath: string): void {
    const params = new HttpParams().set('projectPath', projectPath);
    this.http.get<{ documents: string[] }>('/api/A2A/workflow/settings/list', { params }).subscribe({
      next: r => { this.workflowDocs = new Set((r.documents || []).map(d => this.asDocKey(d))); this.changeDetectorRef.markForCheck(); },
      error: () => { this.workflowDocs = new Set<string>(); },
    });
  }

  private asDocKey(path: string): string {
    return (path || '').replace(/\\/g, '/').replace(/^\/+/, '').toLowerCase();
  }

  /** Il percorso del documento dalla radice del progetto, con «/». */
  private projectRelative(node: MdFile): string {
    const root = (this.projectsService.currentProjects$.value?.path || '').replace(/\\/g, '/').replace(/\/+$/, '');
    const full = (node.fullPath || '').replace(/\\/g, '/');
    return full.toLowerCase().startsWith(root.toLowerCase() + '/') ? full.substring(root.length + 1) : (node.relativePath || '').replace(/\\/g, '/').replace(/^\/+/, '');
  }

  /**
   * Il documento di un workflow (sprint 2026-12-01-Il-Workflow-Al-Centro): si chiama <nome>.workflow.md, come un agente
   * si chiama <nome>.agent.md; vale anche un documento già registrato fra i workflow del progetto con un altro nome.
   */
  isWorkflowDoc(node: MdFile): boolean {
    if (!node || (node.type !== 'mdFile' && node.type !== 'mdFileTimer')) return false;
    return /\.workflow\.md$/i.test(node.name || '') || (this.workflowDocs.size > 0 && this.workflowDocs.has(this.asDocKey(this.projectRelative(node))));
  }

  /** L'icona accanto al documento del workflow: apre la finestra di avvio, con le sue variabili iniziali. */
  openWorkflowStart(node: MdFile, event: MouseEvent) {
    event.stopPropagation();
    const projectPath = this.projectsService.currentProjects$.value?.path || '';
    const document = this.projectRelative(node);
    this.dialog.open(WorkflowStartDialogComponent, {
      width: '760px', maxWidth: '96vw', maxHeight: '92vh',
      data: { projectPath, document },
    }).afterClosed().subscribe(res => {
      if (res?.settings) {
        this.dialog.open(WorkflowSettingsDialogComponent, { width: '900px', maxWidth: '96vw', maxHeight: '92vh', data: { projectPath, document } })
          .afterClosed().subscribe(() => this.loadWorkflowDocs(projectPath));
        return;
      }
      if (res?.started)
        this.snackBar.open(this.translate.instant('MD_TREE.WORKFLOW_STARTED', { name: res.title }) + (res.where ? ' ' + res.where : ''), 'OK',
          { duration: res.notes?.length ? 15000 : 8000 });
    });
  }

  /** A test written in markdown (sprint 2026-09-26-Test-E2E-Da-Markdown): recognised by its name. */
  isE2eFile(node: MdFile): boolean {
    return !!node && (node.type === 'mdFile' || node.type === 'mdFileTimer') && /\.e2e\.md$/i.test(node.name || '');
  }

  /** The fact_check icon next to a .e2e.md: opens its tests window, not the document. */
  openE2eFromIcon(node: MdFile, event: MouseEvent) {
    event.stopPropagation();
    this.openE2eTests(node);
  }

  /**
   * The e2e tests window of a .e2e.md or of a folder (all the tests below it): settings (the particular
   * wins over the general), checks, prerequisites, launch.
   */
  openE2eTests(node: MdFile) {
    if (node == null) return;
    const lastSeg = node.isCompacted && node.compactedSegments?.length
      ? node.compactedSegments[node.compactedSegments.length - 1]
      : null;
    const project = this.projectsService.currentProjects$.value;
    const projectPath = project?.path || '';
    // The project root (onRightClick builds the "root" item with fullPath "root", not a real path):
    // settings for every test of the project.
    const isRoot = node.name === 'root' && (!node.fullPath || node.fullPath === 'root');
    const path = isRoot ? projectPath : (lastSeg ? lastSeg.fullPath : node.fullPath);
    const name = isRoot ? (project?.name || projectPath) : (lastSeg ? lastSeg.name : node.name);
    this.dialog.open(E2eDialogComponent, {
      data: { path, name, projectPath } as E2eDialogData,
      width: '860px',
      maxWidth: '95vw',
      disableClose: true,
    });
  }

  /**
   * Opens the folder's existing TOC file (<dirname>.md.directory) directly,
   * without regenerating it. Wired to the document icon shown on folder nodes
   * whose node.hasToc === true.
   */
  openTocFile(node: MdFile, event: MouseEvent) {
    // Stop the click from bubbling to the folder row (which would toggle it).
    event.stopPropagation();
    this.navigateToTocFile(node);
  }

  /**
   * Opens the Agent Launch dialog for a *.agent.md file. Wired to the robot icon
   * shown on nodes whose node.isAgentFile === true.
   */
  openAgentLaunchDialog(node: MdFile, event: MouseEvent) {
    // Stop the click from bubbling to the row (which would open the document).
    event.stopPropagation();
    const projectPath = this.projectsService.currentProjects$.value?.path || '';
    this.dialog.open(AgentLaunchDialogComponent, {
      width: '700px',
      maxWidth: '96vw',
      maxHeight: '92vh',   // oltre, scorre il corpo della finestra
      data: {
        projectPath,
        agentFilePath: node.fullPath,
        agentName: node.name,
      },
    });
  }

  /** Per-user scheduling of a *.agent.md agent (context-menu entry). */
  openAgentScheduling(node: MdFile) {
    const projectPath = this.projectsService.currentProjects$.value?.path || '';
    this.dialog.open(AgentScheduleDialogComponent, {
      width: '760px',
      data: {
        projectPath,
        agentFilePath: node.fullPath,
        agentName: node.name,
      },
    });
  }

  /**
   * Left-click on a folder row. A GREEN (revealed-but-not-yet-drilled-in) folder — one that
   * appeared only because it was revealed (isExtra) and has no content loaded yet — reveals its
   * content on click, exactly like the eye. Any other folder, or a green one already drilled in,
   * just expands/collapses.
   */
  onFolderClick(node: MdFile) {
    this.clearMultiSelection();
    this.focusedFolder = node.type === 'folder'
      ? { node: this.pointedFolder(node), openWhenClicked: this.selectedNode?.fullPath ?? null }
      : null;
    if (node.isExtra && !this.folderHasRevealedExtras(node)) {
      // Expand SYNCHRONOUSLY now (idempotent) so the revealed files appear the instant they
      // load — not after the async HTTP round-trip. Using expand (not toggle) also makes repeated
      // clicks while the reveal is in flight harmless (no collapse), fixing the "click 2-3 times".
      this.treeControl.expand(node);
      this.revealFolderExtras(node);
      return;
    }
    this.treeControl.toggle(node);
  }

  /**
   * "Eye" reveal (context menu): pulls the folder's hidden content — non-.md files and
   * markdown-empty subfolders — into the tree, ONE level deep. Subfolders come back unexplored
   * (their own eye lets the user drill in). For compact folders the deepest segment is the real
   * target (its children are what the row shows). Expands the folder so the new nodes are visible.
   */
  revealFolderExtras(node: MdFile) {
    const parentFullPath = this.getFolderRevealPath(node);
    this.mdFileService.revealFolderExtras(parentFullPath).subscribe({
      // Espande il flat node REALE del tree, non `node` com'era prima: quando il reveal parte
      // dal menù di un segmento compattato, `node` è un MdFile sintetico il cui fullPath è
      // quello del segmento foglia, mentre l'expansionModel (trackBy fullPath) conosce la riga
      // compatta con il fullPath del PRIMO segmento → expand(node) non apriva la riga.
      next: () => {
        // La radice non si espande: i nodi rivelati sono già al primo livello.
        if (node.name === 'root' && node.type !== 'folder') return;
        this.treeControl.expand(this.findFlatFolder(parentFullPath) ?? node);
      },
      error: (err) => {
        console.error('[MdTreeComponent] revealFolderExtras failed:', err);
        this.snackBar.open(this.translate.instant('MD_TREE.REVEAL_ERROR'), 'OK', { duration: 3000 });
      }
    });
  }

  /** "Eye" hide (context menu): removes the previously revealed extra nodes again. */
  hideFolderExtras(node: MdFile) {
    this.mdFileService.hideFolderExtras(this.getFolderRevealPath(node));
  }

  /**
   * Absolute path of the folder whose extras the eye acts on. For compact folders that is the
   * LAST segment (the one whose children the row displays), matching findFolderInDataStore.
   */
  private getFolderRevealPath(node: MdFile): string {
    // La radice: il menu ha un nodo con fullPath «root», l'occhio vuole il percorso vero del progetto.
    if (node.name === 'root' && node.type !== 'folder') return this.mdFileService.getRootNode()?.fullPath ?? node.fullPath;
    return node.isCompacted && node.compactedSegments?.length
      ? node.compactedSegments[node.compactedSegments.length - 1].fullPath
      : node.fullPath;
  }

  /** True when the folder currently shows revealed extra content (isExtra children). */
  private folderHasRevealedExtras(node: MdFile): boolean {
    return this.mdFileService.hasRevealedExtras(this.getFolderRevealPath(node));
  }

  /**
   * Flat node of the rendered tree representing the folder at `path` — direct fullPath match
   * or, for compact rows, a match on any compacted segment. Needed because the expansion
   * model is keyed by the row's own fullPath (first segment for compact rows).
   */
  private findFlatFolder(path: string): IFileInfoNode | null {
    const target = path.toLowerCase();
    return this.treeControl.dataNodes?.find(n => n.type === 'folder' && (
      n.fullPath?.toLowerCase() === target ||
      (n.isCompacted && n.compactedSegments?.some(s => s.fullPath.toLowerCase() === target))
    )) ?? null;
  }
  
  exportFolderToWord(node: MdFile) {
    // Use fullPath (absolute) to avoid issues with compact folders
    // where node.name/relativePath miss intermediate segments
    const folderFullPath = node.fullPath;
    const displayName = node.isCompacted && node.compactedSegments
      ? node.compactedSegments.map(s => s.name).join('/')
      : node.name;

    this.bulkExportProgressService.showProgress(displayName);

    const connectionId = this.mdServerMessages.connectionId;
    this.http.post<any>(`../api/mdexport/bulk?ConnectionId=${connectionId}`, {
      folderFullPath: folderFullPath
    }).subscribe({
      next: (result) => {
        console.log('[MdTreeComponent] Bulk export started:', result);
        if (result.total === 0) {
          this.bulkExportProgressService.hideProgress();
          this.snackBar.open(this.translate.instant('MD_TREE.NO_MD_FILES'), 'OK', { duration: 3000 });
        }
      },
      error: (err) => {
        console.error('[MdTreeComponent] Error starting bulk export:', err);
        this.bulkExportProgressService.hideProgress();
        this.snackBar.open(this.translate.instant('MD_TREE.EXPORT_START_ERROR'), 'OK', { duration: 3000 });
      }
    });
  }

  private generateTocWithAI(node: MdFile, navigateAfter: boolean) {
    // For compact folders node.fullPath points to the FIRST segment of the chain
    // (compactSingleNode never reassigns it — see the TODO comment in md-file.service.ts).
    // The folder whose children the user is actually looking at is the LAST segment;
    // findFolderInDataStore follows the same convention.
    const lastSeg = node.isCompacted && node.compactedSegments?.length
      ? node.compactedSegments[node.compactedSegments.length - 1]
      : null;
    const folderFullPath = lastSeg ? lastSeg.fullPath : node.fullPath;
    const displayPath = node.isCompacted && node.compactedSegments
      ? node.compactedSegments.map(s => s.name).join('/')
      : (node.relativePath || node.name);
    console.log('[MdTreeComponent] generateTocWithAI - folderFullPath:', folderFullPath);

    // Mostra il progress dialog
    this.tocProgressService.showProgress(displayPath);

    this.tocService.generateToc(folderFullPath).subscribe({
      next: (result) => {
        console.log('[MdTreeComponent] TOC generation result:', result);
        
        // SEMPRE chiudi il progress dialog quando riceviamo una risposta
        this.tocProgressService.hideProgress();
        
        if (result.success) {
          this.snackBar.open(this.translate.instant('MD_TREE.TOC_GENERATED'), 'OK', { duration: 3000 });

          // The folder now owns a TOC file: surface the clickable document icon
          // right away, without waiting for a full tree reload.
          node.hasToc = true;
          this.changeDetectorRef.markForCheck();

          if (navigateAfter) {
            // Naviga al file TOC generato
            setTimeout(() => {
              this.navigateToTocFile(node);
            }, 500);
          }
        } else {
          this.snackBar.open(
            result.message || this.translate.instant('MD_TREE.TOC_GENERATED'),
            'OK', 
            { duration: 5000 }
          );
          
          if (navigateAfter && result.tocPath) {
            this.navigateToTocFile(node);
          }
        }
      },
      error: (err) => {
        console.error('[MdTreeComponent] Error generating TOC:', err);
        
        // SEMPRE chiudi il progress dialog in caso di errore
        this.tocProgressService.hideProgress();
        
        // Messaggio di errore dettagliato
        let errorMessage = this.translate.instant('MD_TREE.TOC_UPDATE_ERROR');
        if (err.error?.error) {
          errorMessage += ': ' + err.error.error;
        } else if (err.error?.message) {
          errorMessage += ': ' + err.error.message;
        } else if (err.message) {
          errorMessage += ': ' + err.message;
        }
        
        this.snackBar.open(errorMessage, 'OK', { duration: 10000 });
      }
    });
  }
  
  private async navigateToTocFile(node: MdFile) {
    // For compact folders node.name/relativePath/fullPath all freeze at the
    // FIRST segment of the chain (compactSingleNode never reassigns them).
    // The backend names the TOC file after the LAST segment (Path.GetFileName
    // of the absolute folder), so the frontend must match or it would point at
    // a stale <firstSegment>.md.directory.
    const lastSeg = node.isCompacted && node.compactedSegments?.length
      ? node.compactedSegments[node.compactedSegments.length - 1]
      : null;
    const directoryName = lastSeg ? lastSeg.name : node.name;
    const folderRelativePath = node.isCompacted && node.compactedSegments
      ? node.compactedSegments.map(s => s.name).join('/')
      : node.relativePath;
    const folderFullPath = lastSeg ? lastSeg.fullPath : node.fullPath;
    const relativePath = folderRelativePath
      ? `${folderRelativePath}/${directoryName}.md.directory`
      : `${directoryName}.md.directory`;

    // Crea un oggetto MdFile per il file .md.directory
    const tocFile: MdFile = {
      name: `${directoryName}.md.directory`,
      relativePath: relativePath,
      fullPath: folderFullPath ? `${folderFullPath}/${directoryName}.md.directory` : `${directoryName}.md.directory`,
      path: node.path,
      type: 'mdFile',
      index: 0,
      childrens: [],
      level: node.level,
      expandable: false,
      isLoading: false,
      fullDirectoryPath: node.fullPath || ''
    };
    
    console.log('[MdTreeComponent] tocFile created:', tocFile);
    
    try {
      // Naviga alla route del documento
      await this.router.navigate(['/main/navigation/document']);
      
      // Imposta il file selezionato
      this.mdFileService.setSelectedMdFileFromSideNav(tocFile);
      this.navService.setNewNavigation(tocFile);
      this.activeNode = tocFile;
      this.selectedNode = tocFile;
      this.changeDetectorRef.markForCheck();
      
      console.log('[MdTreeComponent] Navigation to TOC directory completed');
    } catch (error) {
      console.error('[MdTreeComponent] Error navigating to TOC directory:', error);
      this.snackBar.open(this.translate.instant('MD_TREE.TOC_DIR_ERROR'), 'OK', { duration: 3000 });
    }
  }

  AddExistingFileOnMDEProject(node: MdFile) {
    this.dialog.open(AddNewFileToMDEComponent, {
      width: '600px',
      data: node,
    });
  }

  getLinkFromNode(node: MdFile) {
    let finalPath = node.relativePath.replace(/\\/g, "/");
    this.clipboard.copy(finalPath);

  }

  /**
   * Copy the mdexplorer:// URL for this document to the clipboard.
   * Format: mdexplorer://opendocument/<project-name>/<relative-path>
   */
  copyMdExplorerLink(node: MdFile) {
    const currentProject = this.projectsService.currentProjects$.value;
    if (!currentProject) {
      this.snackBar.open(this.translate.instant('MD_TREE.NO_PROJECT_OPEN'), 'OK', { duration: 3000 });
      return;
    }

    // Build the relative path (use forward slashes)
    let relativePath = node.relativePath.replace(/\\/g, '/');
    // Remove leading slash if present
    if (relativePath.startsWith('/')) {
      relativePath = relativePath.substring(1);
    }

    // Build the mdexplorer:// URL
    // Format: mdexplorer://opendocument/<project-name>/<relative-path>
    // Encode each path segment separately (to preserve slashes but encode spaces/special chars)
    const encodedPath = relativePath.split('/').map(segment => encodeURIComponent(segment)).join('/');
    const mdExplorerUrl = `mdexplorer://opendocument/${encodeURIComponent(currentProject.name)}/${encodedPath}`;

    this.clipboard.copy(mdExplorerUrl);
    this.snackBar.open(this.translate.instant('MD_TREE.MDE_LINK_COPIED'), 'OK', { duration: 2000 });
  }

  /**
   * Share a file via P2P (WebTorrent)
   * Creates a torrent and provides a magnet link
   */
  shareViaP2P(node: MdFile): void {
    if (!this.isP2PAvailable) {
      this.snackBar.open(this.translate.instant('MD_TREE.P2P_NOT_AVAILABLE'), 'OK', { duration: 3000 });
      return;
    }

    const filePath = node.fullPath;
    this.snackBar.open(this.translate.instant('MD_TREE.CREATING_P2P_SHARE'), '', { duration: 0 });

    this.p2pService.shareFile(filePath, node.name).subscribe({
      next: (result) => {
        if (result.success && result.magnetUri) {
          // Copy magnet link to clipboard
          this.clipboard.copy(result.magnetUri);
          this.snackBar.open(this.translate.instant('MD_TREE.MAGNET_COPIED_SHARING'), 'OK', { duration: 5000 });
        } else {
          this.snackBar.open(this.translate.instant('MD_TREE.SHARE_ERROR', { error: result.error || 'Unknown error' }), 'OK', { duration: 5000 });
        }
      },
      error: (err) => {
        console.error('[MdTree] P2P share error:', err);
        this.snackBar.open(this.translate.instant('MD_TREE.SHARE_ERROR', { error: err.message }), 'OK', { duration: 5000 });
      }
    });
  }

  /**
   * Add an external file to the project and share it via P2P.
   * Opens a file picker, copies the selected file to .p2pshare/files/,
   * starts seeding it, and appends a P2P link to the current markdown document.
   * @param node The markdown file where the P2P link will be appended
   */
  addFileToShareViaP2P(node: MdFile): void {
    if (!this.isP2PAvailable) {
      this.snackBar.open(this.translate.instant('MD_TREE.P2P_NOT_AVAILABLE'), 'OK', { duration: 3000 });
      return;
    }

    const documentPath = node.fullPath;

    // Open file picker dialog
    const data = new ShowFileMetadata();
    data.title = 'Select file to share via P2P';
    data.typeOfSelection = 'FoldersAndFiles';
    data.buttonText = 'Add and Share';
    data.start = 'root'; // Start from root to allow selection from anywhere

    const dialogRef = this.dialog.open(ShowFileSystemComponent, {
      width: '900px',
      height: '700px',
      data: data
    });

    dialogRef.afterClosed().subscribe(result => {
      if (result?.data) {
        const sourcePath = result.data;

        // Show progress snackbar
        const snackbarRef = this.snackBar.open(this.translate.instant('MD_TREE.COPYING_SHARING'), '', { duration: 0 });

        this.p2pService.copyAndShareFile(sourcePath, documentPath).subscribe({
          next: (shareResult) => {
            snackbarRef.dismiss();

            // Show success message with option to copy magnet link
            const successSnackbarRef = this.snackBar.open(
              'File shared! Link added to document.',
              'Copy Magnet',
              { duration: 10000 }
            );

            successSnackbarRef.onAction().subscribe(() => {
              if (shareResult.magnetUri) {
                this.clipboard.copy(shareResult.magnetUri);
                this.snackBar.open(this.translate.instant('MD_TREE.MAGNET_COPIED'), 'OK', { duration: 2000 });
              }
            });

            // Refresh the document to show the new link
            // Trigger a reload of the current document
            this.mdFileService.setSelectedMdFileFromSideNav(node);
          },
          error: (err) => {
            snackbarRef.dismiss();
            console.error('[MdTree] P2P copy-and-share error:', err);
            const errorMessage = err.error?.error || err.message || 'Unknown error';
            this.snackBar.open(this.translate.instant('MD_TREE.SHARE_ERROR', { error: errorMessage }), 'OK', { duration: 5000 });
          }
        });
      }
    });
  }

  indexFileForRag(node: MdFile): void {
    const project = this.projectsService.currentProjects$.value;
    if (!project) return;

    // Notify title bar: indexing started
    this.mdServerMessages.ragIndexingProgress$.next({
      status: 'processing', processed: 0, total: 1,
      message: `Indexing ${node.name}...`
    });

    this.projectSettingsService.indexRagFile(node.fullPath, project.path).subscribe({
      next: (result) => {
        const msg = result.skipped
          ? (result.message || 'File already up to date')
          : (result.message || `Indexed ${result.chunksEmbedded} chunks`);
        this.snackBar.open(msg, 'OK', { duration: 3000 });
        // Notify title bar: done
        this.mdServerMessages.ragIndexingProgress$.next({
          status: 'completed', processed: 1, total: 1, message: msg
        });
      },
      error: (err) => {
        console.error('[MdTree] RAG index file error:', err);
        const errMsg = err.error?.error || err.message;
        this.snackBar.open(this.translate.instant('COMMON.ERROR') + ': ' + errMsg, 'OK', { duration: 5000 });
        this.mdServerMessages.ragIndexingProgress$.next({
          status: 'error', processed: 0, total: 1, message: 'Error: ' + errMsg
        });
      }
    });
  }

  indexDirectoryForRag(node: MdFile): void {
    const project = this.projectsService.currentProjects$.value;
    if (!project) return;

    this.snackBar.open(this.translate.instant('MD_TREE.DIR_RAG_STARTING'), '', { duration: 3000 });
    this.projectSettingsService.indexRagDirectory(node.fullPath, project.path).subscribe({
      next: (result) => {
        if (result.started) {
          this.snackBar.open(this.translate.instant('MD_TREE.DIR_RAG_STARTED'), 'OK', { duration: 3000 });
        }
      },
      error: (err) => {
        console.error('[MdTree] RAG index directory error:', err);
        if (err.status === 409) {
          this.snackBar.open(this.translate.instant('MD_TREE.RAG_ALREADY_IN_PROGRESS'), 'OK', { duration: 5000 });
        } else {
          this.snackBar.open(this.translate.instant('COMMON.ERROR') + ': ' + (err.error?.error || err.message), 'OK', { duration: 5000 });
        }
      }
    });
  }

  deleteFile(node: MdFile) {
    this.dialog.open(DeleteMarkdownComponent, {
      width: '300px',
      data: node,
    });

  }

  cloneTimerDocument(node: MdFile) {
    this.mdFileService.cloneTimerDocument(node).subscribe(data => {
      this.mdFileService.addNewFile(data);
      this.mdFileService.setSelectedMdFileFromSideNav(data[data.length - 1]);
    });
  }

  openDocumentSettings(node: MdFile) {
    this.mdFileService.setSelectedMdFileFromSideNav(node);
    this.router.navigate(['/main/navigation/documentsettings']);
  }

  pasteFromClipboard(node: MdFile) {
    this.dialog.open(CopyFromClipboardComponent, {
      width: '300px',      
      data: node,
    });
  }

  forceOpenFile(node: MdFile) {
    const message = 'File non ancora indicizzato. Alcune funzionalità potrebbero non funzionare. Continuare?';
    if (confirm(message)) {
      this.router.navigate(['/main/navigation/document']);
      this.mdFileService.setSelectedMdFileFromSideNav(node);
      this.navService.setNewNavigation(node);
      this.activeNode = node;
      this.selectedNode = node;
      this.changeDetectorRef.markForCheck();
    }
  }

  // Debug per tracciare aggiornamenti dell'Observable
  ngAfterViewInit() {
    this.indexedFiles$.subscribe(indexedFiles => {
      // Observable indexedFiles aggiornato, size: indexedFiles.size
      // Forza il re-rendering del template
      this.changeDetectorRef.detectChanges();
    });

    // Setup sticky scroll listener
    setTimeout(() => this.setupStickyScroll(), 200);
    // Aprire o chiudere una cartella sposta le righe senza far scorrere: anche qui le intestazioni vanno rifatte
    this.treeControl.expansionModel.changed.pipe(takeUntil(this.destroy$)).subscribe(() => this.refreshStickyAncestors());

    // Registra i listener per TOC Generation progress
    this.mdServerMessages.addTocGenerationProgressListener((data, objectThis) => {
      objectThis.tocProgressService.updateProgress(data);
    }, this);

    this.mdServerMessages.addTocGenerationCompleteListener((data, objectThis) => {
      objectThis.tocProgressService.hideProgress();
      objectThis.snackBar.open(objectThis.translate.instant('MD_TREE.TOC_GENERATED_SUCCESS'), 'OK', { duration: 3000 });
    }, this);

    // Registra i listener per Bulk Export progress
    this.mdServerMessages.addBulkExportProgressListener((data, objectThis) => {
      objectThis.bulkExportProgressService.updateProgress(data);
    }, this);

    this.mdServerMessages.addBulkExportCompleteListener((data, objectThis) => {
      objectThis.bulkExportProgressService.complete(data);
    }, this);
  }



  private updateNodeIndexStatus(path: string, isIndexed: boolean): void {
    // Aggiungi l'aggiornamento alla coda
    this.pendingUpdates.set(path, isIndexed);
    
    // Cancella il timer esistente
    if (this.updateTimer) {
      clearTimeout(this.updateTimer);
    }
    
    // Imposta un nuovo timer per processare gli aggiornamenti in batch
    this.updateTimer = setTimeout(() => {
      this.processPendingUpdates();
    }, 100); // Attendi 100ms per raggruppare più aggiornamenti
  }
  
  private processPendingUpdates(): void {
    // Processa tutti gli aggiornamenti pendenti in un singolo batch
    this.pendingUpdates.forEach((isIndexed, path) => {
      const node = this.findNodeByPath(path);
      if (node) {
        node.isIndexed = isIndexed;
        node.indexingStatus = isIndexed ? 'completed' : 'idle';
      }
    });
    
    // Pulisci gli aggiornamenti pendenti
    this.pendingUpdates.clear();
    
    // Aggiorna la vista una sola volta per tutti i cambiamenti
    this.changeDetectorRef.markForCheck();
  }

  private findNodeByPath(path: string): MdFile | null {
    // SOLO match per fullPath esatto (case-insensitive, compact-aware).
    // Il vecchio fallback "cerca per nome file" restituiva il primo omonimo
    // ovunque nell'albero: sotto raffiche di eventi (path nuovi non ancora nel
    // tree) faceva agganciare/cancellare il nodo SBAGLIATO. I rename veri
    // arrivano con oldFullPath esplicito — non serve indovinare per nome.
    return this.searchInNodes(this.dataSource.data as MdFile[], path);
  }

  private searchInNodes(nodes: MdFile[], targetPath: string): MdFile | null {
    const normalizedTarget = targetPath?.toLowerCase();
    for (const node of nodes) {
      // Match diretto (case-insensitive)
      if (node.fullPath?.toLowerCase() === normalizedTarget) {
        return node;
      }
      // Match su segmenti compattati (per nodi VS Code-style compact)
      if (node.isCompacted && node.compactedSegments) {
        const matchesSegment = node.compactedSegments.some(
          seg => seg.fullPath?.toLowerCase() === normalizedTarget
        );
        if (matchesSegment) return node;
      }
      if (node.childrens && node.childrens.length > 0) {
        const found = this.searchInNodes(node.childrens, targetPath);
        if (found) return found;
      }
    }
    return null;
  }
  
  /**
   * Dirname cross-separator: gestisce sia '\\' (Windows) sia '/' (Linux).
   * Sostituisce i vari `fullPath.substring(0, fullPath.lastIndexOf('\\'))`
   * sparsi che su Linux restituivano '' rompendo l'aggancio al parent.
   */
  private getParentDirPath(fullPath: string): string {
    const sep = Math.max(fullPath.lastIndexOf('\\'), fullPath.lastIndexOf('/'));
    return sep > 0 ? fullPath.substring(0, sep) : '';
  }

  // Metodi helper per il template
  isFileIndexed(node: MdFile): boolean {
    // Combina lo stato dal nodo e dal Set di tracking
    const nodeIndexed = node.isIndexed || false;
    const setIndexed = this.indexedFilesSubject.value.has(node.fullPath);
    const result = nodeIndexed || setIndexed;
    
    return result;
  }

  isFileWaiting(node: MdFile): boolean {
    const isMarkdownFile = node.type === 'mdFile' || node.type === 'mdFileTimer';
    const isIndexed = this.isFileIndexed(node);
    return isMarkdownFile && !isIndexed;
  }
  
  // TrackBy function per il rendering dell'albero.
  // DEVE restituire una chiave STABILE e UNICA per nodo: il fullPath identifica
  // univocamente ogni nodo dell'albero (verificato: i fullPath sono tutti distinti).
  // NON includere `index`: lo renderebbe dipendente dalla posizione, e tra
  // un'emissione di dataSource.data e la successiva Material non riconcilierebbe
  // le righe → lascerebbe nel DOM le righe vecchie e ne appenderebbe di nuove,
  // duplicando l'intera struttura (copia "morta" + copia "viva").
  trackByPath(index: number, node: MdFile): string {
    // La forma della compattazione fa parte dell'identità della riga: il CDK tree (v15) riusa
    // la riga con lo stesso trackBy SENZA aggiornarne i dati, e una catena spezzata al primo
    // segmento tiene lo stesso fullPath → restava disegnata come `a / b / c` (28/09/2026).
    // L'espansione resta chiavata sul solo fullPath (treeControl), quindi non si perde.
    const key = node.fullPath || `${node.path || ''}_${node.level || 0}`;
    return node.isCompacted ? `${key}|${node.compactedPath}` : key;
  }
  
  // Helper per verificare se un nodo è selezionato
  isNodeSelected(node: MdFile): boolean {
    // Con una selezione multipla si vede solo quella: è ciò che un trascinamento sposterebbe.
    if (this.multiSelection.size > 0) return this.multiSelection.has(node.fullPath);
    const folder = this.currentFocusedFolder();
    if (folder) return folder.fullPath === node.fullPath || !!node.compactedSegments?.some(s => s.fullPath === folder.fullPath);
    return this.selectedNode?.fullPath === node.fullPath;
  }

  /** Il pezzo di una riga compattata che è la cartella scelta o quella che si sta trascinando. */
  isSegmentPicked(segment: CompactSegment): boolean {
    if (this.draggedSegmentPath) return this.draggedSegmentPath === segment.fullPath;
    return this.currentFocusedFolder()?.fullPath === segment.fullPath;
  }

  /** La cartella cliccata, se dopo non si è aperto un altro documento. */
  private currentFocusedFolder(): MdFile | null {
    const f = this.focusedFolder;
    if (!f || (this.selectedNode?.fullPath ?? null) !== f.openWhenClicked) return null;
    return f.node;
  }

  /**
   * Il clic su un documento, come in ogni esploratore di file: Ctrl (Cmd su Mac) aggiunge o toglie dalla selezione,
   * Shift seleziona tutti i documenti visibili fra l'ultimo cliccato e questo; il clic semplice apre il documento e la
   * selezione torna a uno. I documenti selezionati si trascinano insieme in una cartella.
   */
  onDocumentClick(event: MouseEvent, node: MdFile): void {
    this.focusedFolder = null;
    if (event.ctrlKey || event.metaKey) {
      event.preventDefault();
      if (this.multiSelection.size === 0 && this.selectedNode && this.isMovableDocument(this.selectedNode))
        this.multiSelection.set(this.selectedNode.fullPath, this.selectedNode);
      if (this.multiSelection.has(node.fullPath)) this.multiSelection.delete(node.fullPath);
      else this.multiSelection.set(node.fullPath, node);
      this.selectionAnchor = node.fullPath;
      this.changeDetectorRef.markForCheck();
      return;
    }
    if (event.shiftKey) {
      event.preventDefault();
      window.getSelection()?.removeAllRanges();   // lo Shift+clic seleziona anche il testo della pagina
      const anchor = this.selectionAnchor ?? this.selectedNode?.fullPath ?? node.fullPath;
      this.selectRange(anchor, node.fullPath);
      this.changeDetectorRef.markForCheck();
      return;
    }
    this.clearMultiSelection();
    this.selectionAnchor = node.fullPath;
    this.getNode(node);
  }

  /** I documenti visibili, nell'ordine dell'albero, fra due percorsi (compresi). */
  private selectRange(fromPath: string, toPath: string): void {
    const rows = Array.from(this.elementRef.nativeElement.querySelectorAll('mat-tree-node.md-file[data-fullpath]') as NodeListOf<HTMLElement>)
      .map(el => el.getAttribute('data-fullpath') || '');
    let a = rows.indexOf(fromPath);
    let b = rows.indexOf(toPath);
    if (b < 0) return;
    if (a < 0) a = b;
    const [lo, hi] = a <= b ? [a, b] : [b, a];
    const byPath = new Map((this.treeControl.dataNodes || []).map(n => [n.fullPath, n as unknown as MdFile]));
    this.multiSelection.clear();
    for (const path of rows.slice(lo, hi + 1)) {
      const n = byPath.get(path);
      if (n && this.isMovableDocument(n)) this.multiSelection.set(path, n);
    }
  }

  private isMovableDocument(node: MdFile): boolean {
    return node.type === 'mdFile' || node.type === 'mdFileTimer';
  }

  clearMultiSelection(): void {
    if (this.multiSelection.size === 0) return;
    this.multiSelection.clear();
    this.changeDetectorRef.markForCheck();
  }

  @HostListener('document:keydown.escape')
  onEscape(): void {
    this.clearMultiSelection();
  }
  
  // Espandi manualmente l'albero fino alla landing page
  private expandToLandingPage(targetNode: MdFile): void {
    console.log('🎯 Tentativo espansione verso:', targetNode.fullPath);
    
    // Trova il percorso completo del file nel dataStore
    const pathHierarchy = this.mdFileService.searchMdFileIntoDataStore(this.dataSource.data as MdFile[], targetNode);
    console.log('📁 Gerarchia trovata:', pathHierarchy.map(n => n.name));
    
    if (pathHierarchy && pathHierarchy.length > 0) {
      // Espandi tutte le cartelle padre (escludi l'ultimo che è il file)
      for (let i = pathHierarchy.length - 1; i > 0; i--) {
        const folderToExpand = pathHierarchy[i];
        console.log('🔍 Cercando nodo per espansione:', folderToExpand.name, 'Path:', folderToExpand.path);
        
        // Trova il nodo corrispondente nel treeControl
        // Match SOLO per path: il vecchio criterio `node.name === ...` espandeva
        // la prima cartella omonima ovunque fosse nell'albero.
        const treeNode = this.treeControl.dataNodes.find(node =>
          node.path === folderToExpand.path ||
          node.fullPath === folderToExpand.fullPath ||
          node.relativePath === folderToExpand.relativePath
        );
        
        if (treeNode) {
          console.log('✅ Espandendo nodo:', treeNode.name);
          this.treeControl.expand(treeNode);
        } else {
          console.log('❌ Nodo non trovato nel treeControl per:', folderToExpand.name);
          console.log('📊 Nodi disponibili nel treeControl:', this.treeControl.dataNodes.map(n => ({ name: n.name, path: n.path, type: n.type })));
        }
      }
      
      // Forza un update del tree
      this.changeDetectorRef.detectChanges();
    } else {
      console.log('❌ Nessuna gerarchia trovata per:', targetNode.name);
    }
  }
  
  // ── Event Queue with debounce + batching ──

  /** Si controlla quando l'evento si applica, non quando arriva: nel frattempo la finestra può aver cambiato cartella. */
  private ifInShownTree(data: any, handler: () => void): void {
    const path = data?.fullPath || data?.FullPath;
    if (this.mdFileService.isInShownTree(path)) handler();
    else console.log('[md-tree] evento di un\'altra cartella, non applicato:', path);
  }

  private enqueueEvent(handler: () => void, label: string = ''): void {
    this.eventQueue.push({ handler, label });

    // Reset debounce timer: wait for more events before processing
    if (this.batchTimer) {
      clearTimeout(this.batchTimer);
    }
    this.batchTimer = setTimeout(() => {
      this.batchTimer = null;
      this.processEventBatch();
    }, this.BATCH_DEBOUNCE_MS);
  }

  private processEventBatch(): void {
    if (this.isProcessingQueue || this.eventQueue.length === 0) return;
    this.isProcessingQueue = true;

    try {
      // Take all pending events
      const batch = this.eventQueue.splice(0);

      // Process all events incrementally — no loadAll() fallback
      for (const item of batch) {
        try {
          item.handler();
        } catch (err) {
          console.error('Error processing queued event:', err);
        }
      }
      // Single change detection cycle for the whole batch
      this.changeDetectorRef.markForCheck();
    } finally {
      // Without the finally an exception here left isProcessingQueue=true
      // forever and the queue stopped being processed for the session.
      this.isProcessingQueue = false;
    }
  }

  private clearEventQueue(): void {
    this.eventQueue.length = 0;
    if (this.batchTimer) {
      clearTimeout(this.batchTimer);
      this.batchTimer = null;
    }
  }

  /**
   * Processes any queued events RIGHT NOW instead of discarding them.
   * Used when a fileSystemStorm batch arrives: the pre-threshold individual
   * events sitting in the queue are NOT part of the storm payload (the backend
   * batches only post-threshold ones), so dropping them lost changes.
   */
  private flushEventQueue(): void {
    if (this.batchTimer) {
      clearTimeout(this.batchTimer);
      this.batchTimer = null;
    }
    this.processEventBatch();
  }

  // ── Storm batch processing ──

  private processStormChanges(changes: any[]): void {
    let createdFilesCount = 0;
    let lastCreatedFile: any = null;
    for (const change of changes) {
      try {
        const action = change.action; // 'created', 'deleted', 'changed', 'renamed'
        const isDir = change.isDirectory;

        switch (action) {
          case 'created':
            if (isDir) {
              this.handleFolderCreated(change);
            } else {
              // suppressNavigation: durante una raffica non si naviga a ogni
              // file creato (N navigazioni + N snackbar), si aggiunge solo al tree.
              this.handleNewMarkdownFileCreated(change, true);
              createdFilesCount++;
              lastCreatedFile = change;
            }
            break;

          case 'deleted':
            if (isDir) {
              this.handleFolderDeleted(change);
            } else {
              this.handleMarkdownFileDeleted(change);
            }
            break;

          case 'changed':
            // Content change — no tree structure update needed.
            // The markdownfileischanged event handles editor reload if the file is open.
            break;

          case 'renamed':
            if (isDir) {
              const oldPath = change.oldFullPath || change.OldFullPath;
              const newPath = change.fullPath || change.FullPath;
              if (oldPath && newPath) {
                this.mdFileService.renameFolderInDataStore(oldPath, newPath);
              }
            } else {
              // File renamed = delete old + create new
              if (change.oldFullPath) {
                this.handleMarkdownFileDeleted({ fullPath: change.oldFullPath, name: '' });
              }
              this.handleNewMarkdownFileCreated(change, true);
            }
            break;
        }
      } catch (err) {
        console.error('Error processing storm change:', change, err);
      }
    }
    this.changeDetectorRef.markForCheck();

    if (createdFilesCount > 0) {
      // Il pulsante d'azione apre l'ultimo file inserito dalla raffica
      // (i change sono ordinati per timestamp dal backend).
      const snackRef = this.snackBar.open(
        this.translate.instant('MD_TREE.STORM_FILES_CREATED', { count: createdFilesCount }),
        this.translate.instant('MD_TREE.OPEN_LAST_CREATED', { name: lastCreatedFile.name }),
        {
          duration: 8000,
          horizontalPosition: 'right',
          verticalPosition: 'bottom',
          panelClass: ['success-snackbar']
        }
      );
      snackRef.onAction().pipe(takeUntil(this.destroy$)).subscribe(() => {
        this.openStormCreatedFile(lastCreatedFile);
      });
    }
  }

  /**
   * Apre un file creato durante una raffica (azione della snackbar riassuntiva):
   * espande il tree fino al file, lo seleziona e naviga al documento —
   * gli stessi STEP 7-10 di handleNewMarkdownFileCreated nel caso singolo.
   */
  private openStormCreatedFile(change: any): void {
    const mdFileForNavigation: MdFile = {
      name: change.name,
      path: change.path,
      relativePath: change.relativePath,
      fullPath: change.fullPath,
      fullDirectoryPath: this.getParentDirPath(change.fullPath),
      type: 'mdFile',
      level: change.level ?? 0,
      expandable: false,
      isLoading: false,
      childrens: [],
      index: 0,
      isIndexed: true,
      indexingStatus: 'completed'
    };

    this.mdFileService.setSelectedMdFileFromServer(mdFileForNavigation);
    this.activeNode = mdFileForNavigation;
    this.selectedNode = mdFileForNavigation;
    this.changeDetectorRef.markForCheck();
    this.mdFileService.setSelectedMdFileFromSideNav(mdFileForNavigation);
    this.navService.setNewNavigation(mdFileForNavigation);
    this.router.navigate(['/main/navigation/document']);
  }

  // ── SignalR event handlers ──

  // Gestisce la creazione di un nuovo file markdown.
  // suppressNavigation=true (batch storm): il file viene solo aggiunto al tree,
  // senza navigare al documento né mostrare la snackbar per-file.
  private handleNewMarkdownFileCreated(fileData: any, suppressNavigation: boolean = false): void {
    // Skip if this event is from our own DnD move (FSW buffered event leak)
    if (this.dndMovingPaths?.some(m => fileData.fullPath?.toLowerCase() === m.newPath?.toLowerCase())) {
      console.log('[DnD] Suppressing FSW-leaked markdownFileCreated for:', fileData.fullPath);
      return;
    }

    console.log('🆕 [handleNewMarkdownFileCreated] INIZIO - fileData ricevuto:', JSON.stringify(fileData, null, 2));

    // STEP 1: Controlla se il file esiste già (caso rinominazione)
    const existingFile = this.findNodeByPath(fileData.fullPath);
    console.log('🔍 [STEP 1] existingFile trovato:', existingFile);

    if (existingFile) {
      console.log('🔄 [Handler] File rinominato trovato, aggiornando:', existingFile.name, '→', fileData.name);

      // Aggiorna le proprietà di indicizzazione invece di aggiungere nuovo nodo
      existingFile.isIndexed = fileData.isIndexed ?? true;
      existingFile.indexingStatus = fileData.indexingStatus ?? 'completed';

      // Aggiungi anche al Set di tracking se indicizzato
      if (existingFile.isIndexed) {
        const currentSet = this.indexedFilesSubject.value;
        const newSet = new Set(currentSet);
        newSet.add(existingFile.fullPath);
        this.indexedFilesSubject.next(newSet);
      }

      this.changeDetectorRef.markForCheck();

      return;
    }

    // STEP 2: Converte i dati ricevuti in un oggetto MdFile
    const newMdFile = {
      name: fileData.name,
      fullPath: fileData.fullPath,
      path: fileData.path,
      relativePath: fileData.relativePath,
      type: fileData.type,
      level: fileData.level,
      expandable: fileData.expandable,
      isIndexed: fileData.isIndexed ?? true,
      indexingStatus: fileData.indexingStatus ?? 'completed',
      childrens: []
    };

    // STEP 3: Inserimento diretto nel parent folder (gestisce compact folders)
    const parentDirPath = this.getParentDirPath(fileData.fullPath);
    const added = this.mdFileService.addFileToParent(newMdFile as any, parentDirPath);
    console.log('📂 [STEP 3] addFileToParent result:', added, 'parentDirPath:', parentDirPath);

    if (!added) {
      // addFileToParent now handles compact folder breaks and missing folder hierarchy.
      // If it still fails, don't navigate to a file not in the tree (phantom state).
      console.warn('📂 [STEP 3b] addFileToParent failed even after compact-break + hierarchy-create. Skipping navigation.');
      return;
    }

    // STEP 5: Aggiungi il file al Set di tracking (già indicizzato)
    const currentSet = this.indexedFilesSubject.value;
    const newSet = new Set(currentSet);
    newSet.add(newMdFile.fullPath);
    this.indexedFilesSubject.next(newSet);

    // STEP 6: Forza change detection per aggiornare il tree
    this.changeDetectorRef.detectChanges();

    if (suppressNavigation) {
      return;
    }

    // STEP 7: Crea un MdFile valido per la navigazione
    const mdFileForNavigation: MdFile = {
      name: newMdFile.name,
      path: newMdFile.path,
      relativePath: newMdFile.relativePath,
      fullPath: newMdFile.fullPath,
      fullDirectoryPath: this.getParentDirPath(newMdFile.fullPath),
      type: 'mdFile',
      level: newMdFile.level,
      expandable: false,
      isLoading: false,
      childrens: [],
      index: 0,
      isIndexed: true,
      indexingStatus: 'completed'
    };

    // STEP 8: Espandi il tree fino al file (triggera il subscriber che espande i nodi)
    this.mdFileService.setSelectedMdFileFromServer(mdFileForNavigation);

    // STEP 9: Seleziona il file nel tree
    this.activeNode = mdFileForNavigation;
    this.selectedNode = mdFileForNavigation;
    this.changeDetectorRef.markForCheck();

    // STEP 10: Naviga al documento e imposta il file selezionato
    this.mdFileService.setSelectedMdFileFromSideNav(mdFileForNavigation);
    this.navService.setNewNavigation(mdFileForNavigation);
    this.router.navigate(['/main/navigation/document']);

    // STEP 11: Mostra notifica di successo (dopo la navigazione)
    this.snackBar.open(
      this.translate.instant('MD_TREE.NEW_FILE_CREATED', { name: newMdFile.name }),
      this.translate.instant('COMMON.CLOSE'),
      {
        duration: 3000,
        horizontalPosition: 'right',
        verticalPosition: 'bottom',
        panelClass: ['success-snackbar']
      }
    );
  }

  // Costruisce la gerarchia completa per un file
  private buildFileHierarchy(newFile: any): any[] {
    const hierarchy = [];

    // Se il file è nella root, ritorna solo il file
    if (newFile.level === 0) {
      return [newFile];
    }

    // Calcola il base path (project root) sottraendo il relativePath dal fullPath
    // Questo è più robusto che usare indexOf che potrebbe fallire con nomi duplicati
    const relativePath = newFile.relativePath || '';
    let basePath = newFile.fullPath.substring(0, newFile.fullPath.length - relativePath.length);

    // Rimuovi il backslash finale dal basePath per evitare doppi backslash
    if (basePath.endsWith('\\')) {
      basePath = basePath.substring(0, basePath.length - 1);
    }

    // Estrai le parti del path relativo
    const pathParts = relativePath.split('\\').filter(part => part.length > 0);
    let currentRelativePath = '';

    // Aggiungi le cartelle parent (escludi l'ultimo elemento che è il file)
    for (let i = 0; i < pathParts.length - 1; i++) {
      currentRelativePath += '\\' + pathParts[i];
      const folderNode = {
        name: pathParts[i],
        fullPath: basePath + currentRelativePath,
        path: currentRelativePath,
        relativePath: currentRelativePath,
        type: 'folder',
        level: i,
        expandable: true,
        childrens: []
      };
      hierarchy.push(folderNode);
    }

    // Aggiungi il file alla fine
    hierarchy.push(newFile);

    return hierarchy;
  }
  
  // Handler per la cancellazione di file markdown
  private handleMarkdownFileDeleted(fileData: any): void {
    // Skip if this event is from our own DnD move (FSW buffered event leak)
    if (this.dndMovingPaths?.some(m => fileData.fullPath?.toLowerCase() === m.oldPath?.toLowerCase())) {
      console.log('[DnD] Suppressing FSW-leaked markdownFileDeleted for:', fileData.fullPath);
      return;
    }

    console.log('🗑️ [Handler] File da rimuovere:', fileData.name, 'Path:', fileData.fullPath);
    
    // Trova il nodo da rimuovere
    const nodeToDelete = this.findNodeByPath(fileData.fullPath);
    
    if (!nodeToDelete) {
      console.log('⚠️ [Handler] Nodo non trovato nel tree:', fileData.fullPath);
      return;
    }
    
    console.log('🎯 [Handler] Nodo trovato, rimozione in corso:', nodeToDelete.name);
    
    // Rimuovi il file dal datastore usando il servizio
    this.mdFileService.recursiveDeleteFileFromDataStore(nodeToDelete);
    
    // Rimuovi dall'indice se presente
    const currentSet = this.indexedFilesSubject.value;
    if (currentSet.has(fileData.fullPath)) {
      const newSet = new Set(currentSet);
      newSet.delete(fileData.fullPath);
      this.indexedFilesSubject.next(newSet);
    }
    
    // Notify other components (e.g., main-content) that this file was deleted
    this.fileEventsService.emitFileDeleted({
      fullPath: fileData.fullPath,
      name: fileData.name || nodeToDelete.name
    });

    // Forza il refresh del componente
    this.changeDetectorRef.markForCheck();

    console.log('✅ [Handler] File rimosso dal tree:', fileData.name);
  }
  
  // Handler per la creazione di una nuova cartella
  private handleFolderCreated(folderData: any): void {
    const fullPath = folderData.fullPath || folderData.FullPath;
    const name = folderData.name || folderData.Name;
    const relativePath = folderData.relativePath || folderData.RelativePath || '';
    const level = folderData.level ?? folderData.Level ?? 0;

    console.log('📁 [handleFolderCreated] Cartella creata:', fullPath);

    // Duplicate check
    const existing = this.findNodeByPath(fullPath);
    if (existing) {
      console.log('⚠️ [handleFolderCreated] Nodo già esistente nel tree:', fullPath);
      return;
    }

    const newFolder: any = {
      name, fullPath, path: relativePath, relativePath,
      type: 'folder', level, expandable: true, childrens: [],
      isIndexed: true, indexingStatus: 'completed'
    };

    const parentPath = this.getParentDirPath(fullPath);
    const added = this.mdFileService.addFileToParent(newFolder, parentPath);

    if (!added) {
      // Parent non è nel tree (cartella mai espansa). Il nodo apparirà quando l'utente espande.
      console.log('📂 [handleFolderCreated] Parent non espanso, la cartella apparirà on-demand:', parentPath);
      return;
    }

    console.log('✅ [handleFolderCreated] Cartella aggiunta al tree:', name);
    this.changeDetectorRef.markForCheck();
  }

  /**
   * Il contenuto non-.md di una cartella è cambiato sul disco (file creati, cancellati, rinominati;
   * cartelle senza markdown). Il flag dell'occhio arriva già ricalcolato dal server; se l'occhio
   * è aperto, i file rivelati si aggiornano. Cartella non nel tree (mai espansa): niente da fare,
   * il flag arriverà giusto al caricamento.
   */
  private handleFolderContentChanged(data: any): void {
    const folder = data?.folderFullPath || data?.FolderFullPath;
    const hasExtra = !!(data?.hasExtraContent ?? data?.HasExtraContent);
    const hasRevealable = !!(data?.hasRevealableContent ?? data?.HasRevealableContent);
    if (!folder || !this.mdFileService.setFolderExtraContent(folder, hasExtra, hasRevealable)) return;
    if (this.mdFileService.hasRevealedExtras(folder)) {
      this.mdFileService.refreshFolderExtras(folder).subscribe({
        error: err => console.error('[MdTreeComponent] refreshFolderExtras failed:', err),
      });
    }
    this.changeDetectorRef.markForCheck();
  }

  // Handler per la cancellazione di una cartella
  private handleFolderDeleted(folderData: any): void {
    const fullPath = folderData.fullPath || folderData.FullPath;

    console.log('🗑️ [handleFolderDeleted] Cartella eliminata:', fullPath);

    const nodeToDelete = this.findNodeByPath(fullPath);

    if (!nodeToDelete) {
      console.log('⚠️ [handleFolderDeleted] Nodo non trovato nel tree:', fullPath);
      return;
    }

    this.mdFileService.recursiveDeleteFileFromDataStore(nodeToDelete);
    console.log('✅ [handleFolderDeleted] Cartella rimossa dal tree:', nodeToDelete.name);
    this.changeDetectorRef.markForCheck();
  }

  // Handler per forzare l'aggiornamento di file rinominati (Rule #1 fix)
  public handleRule1ForceUpdate(filePath: string): void {
    const foundNode = this.findNodeByPath(filePath);
    if (!foundNode) {
      return;
    }
    
    // Aggiorna le proprietà di indicizzazione del nodo
    foundNode.isIndexed = true;
    foundNode.indexingStatus = 'completed';
    
    // Aggiorna il Set di tracking con il nuovo fullPath
    const currentSet = new Set(this.indexedFilesSubject.value);
    currentSet.add(foundNode.fullPath);
    this.indexedFilesSubject.next(currentSet);
    
    // Forza change detection per aggiornare immediatamente il template
    this.changeDetectorRef.detectChanges();
  }

  /**
   * Capture current expansion state of the tree
   * Returns a Set of fullPath strings for all expanded nodes
   */
  private captureExpansionState(): Set<string> {
    const expandedPaths = new Set<string>();

    if (this.treeControl && this.treeControl.dataNodes) {
      this.treeControl.dataNodes.forEach(node => {
        if (this.treeControl.isExpanded(node)) {
          expandedPaths.add(node.fullPath);
        }
      });
    }

    return expandedPaths;
  }

  /**
   * Restore expansion state from a previous capture
   * Expands all nodes whose fullPath is in the provided Set
   */
  private restoreExpansionState(expandedPaths: Set<string>): void {
    // SYNCHRONOUS, inside the same render transaction as the dataSource.data
    // assignment: MatTreeFlatDataSource flattens synchronously, so dataNodes is
    // already up to date here. The old setTimeout(100) + detectChanges() raced
    // with subsequent renders (and with the user's own expansions) and the
    // synchronous detectChanges was the reentrant-render pattern that corrupts
    // the MatTree differ. markForCheck is enough: the caller schedules CD.
    if (this.treeControl && this.treeControl.dataNodes) {
      this.treeControl.dataNodes.forEach(node => {
        // If this node was expanded before AND still exists, re-expand it
        if (expandedPaths.has(node.fullPath)) {
          this.treeControl.expand(node);
        }
      });
      this.changeDetectorRef.markForCheck();
      console.log('✅ Expansion state restored');
    }
  }

  // ========== Skeleton Loader Helper Methods ==========

  /**
   * Restituisce l'indentazione per l'elemento skeleton (simula gerarchia ad albero)
   */
  getSkeletonIndent(index: number): number {
    // Pattern: 0, 1, 2, 2, 1, 2, 1, 0, 1, 2 (simula struttura ad albero)
    const indentPattern = [0, 1, 2, 2, 1, 2, 1, 0, 1, 2];
    return indentPattern[(index - 1) % indentPattern.length];
  }

  /**
   * Restituisce la larghezza per l'elemento skeleton (variazione per aspetto naturale)
   */
  getSkeletonWidth(index: number): number {
    // Larghezze variabili tra 40% e 80%
    const widthPattern = [65, 55, 45, 70, 60, 40, 75, 50, 80, 55];
    return widthPattern[(index - 1) % widthPattern.length];
  }

  /**
   * Reveal a file in the tree: expand parents, select it, scroll into view with highlight
   */
  private revealAndScrollToNode(targetFile: MdFile): void {
    if (!this.treeControl.dataNodes || this.treeControl.dataNodes.length === 0) {
      this.snackBar.open(this.translate.instant('MD_TREE.TREE_NOT_LOADED'), '', { duration: 2000 });
      return;
    }

    // Find the node in the flat tree (case-insensitive)
    let targetNode = this.treeControl.dataNodes.find(
      n => n.fullPath?.toLowerCase() === targetFile.fullPath?.toLowerCase()
    );

    if (!targetNode) {
      // Defense-in-depth: file might be in dataSource but not yet flattened into dataNodes.
      // Try expanding parents first, then retry.
      const searchResult = this.mdFileService.searchMdFileIntoDataStore(
        this.dataSource.data as MdFile[], targetFile
      );
      if (searchResult && searchResult.length > 0) {
        this.expandToLandingPage(targetFile);
        this.changeDetectorRef.detectChanges();
        // Retry after expansion
        targetNode = this.treeControl.dataNodes.find(
          n => n.fullPath?.toLowerCase() === targetFile.fullPath?.toLowerCase()
        );
      }
      if (!targetNode) {
        this.snackBar.open(this.translate.instant('MD_TREE.FILE_NOT_FOUND'), '', { duration: 3000 });
        return;
      }
    }

    // Expand all parent folders using the existing helper
    this.expandToLandingPage(targetFile);

    // Select the node
    this.activeNode = targetNode;
    this.selectedNode = targetNode as any;
    this.changeDetectorRef.detectChanges();

    // Scroll into view after DOM update
    setTimeout(() => {
      this.scrollNodeIntoView(targetNode);
    }, 100);
  }

  /**
   * Scroll a tree node into view and flash-highlight it
   */
  private scrollNodeIntoView(node: IFileInfoNode): void {
    // Escape the fullPath for use in CSS selector (handle backslashes and special chars)
    const escapedPath = CSS.escape(node.fullPath);
    const el = document.querySelector(`mat-tree-node[data-fullpath="${escapedPath}"]`);

    if (el) {
      el.scrollIntoView({ behavior: 'smooth', block: 'center' });
      el.classList.add('reveal-highlight');
      setTimeout(() => {
        el.classList.remove('reveal-highlight');
      }, 1500);
    }
  }

  private loadStickyScrollSetting(): void {
    this.projectSettingsService.getStickyScrollSetting().subscribe({
      next: r => { this.stickyScrollEnabled = r.enabled; },
      error: () => { this.stickyScrollEnabled = true; }
    });
  }

  private setupStickyScroll(): void {
    const wrapper = document.querySelector('.tree-scroll-wrapper') as HTMLElement;
    if (!wrapper) return;

    this.scrollSub?.unsubscribe();
    this.scrollSub = fromEvent(wrapper, 'scroll')
      .pipe(auditTime(16))
      .subscribe(() => this.updateStickyAncestors(wrapper));
  }

  private stickyRefreshTimer: any = null;

  /**
   * Le cartelle ripetute in cima si ricalcolano anche quando cambia l'ALBERO, non solo quando si scorre. Uscendo dalla
   * copia di un agente restavano quelle della copia, sopra le righe del progetto: sembravano cartelle doppie
   * (22/12/2026). Si aspetta il disegno delle righe nuove, perché il calcolo legge le righe sullo schermo.
   */
  private refreshStickyAncestors(): void {
    if (this.stickyRefreshTimer) return;
    this.stickyRefreshTimer = setTimeout(() => {
      this.stickyRefreshTimer = null;
      const wrapper = document.querySelector('.tree-scroll-wrapper') as HTMLElement;
      if (wrapper) this.updateStickyAncestors(wrapper);
    });
  }

  private updateStickyAncestors(wrapper: HTMLElement): void {
    if (!this.stickyScrollEnabled) {
      if (this.stickyAncestors.length > 0) {
        this.stickyAncestors = [];
        this.changeDetectorRef.markForCheck();
      }
      return;
    }

    const wrapperRect = wrapper.getBoundingClientRect();
    const effectiveTop = wrapperRect.top;

    const nodeEls = wrapper.querySelectorAll('mat-tree-node[data-fullpath]');
    let firstVisible: Element | null = null;
    for (const el of Array.from(nodeEls)) {
      if (el.getBoundingClientRect().bottom > effectiveTop) {
        firstVisible = el;
        break;
      }
    }

    if (!firstVisible) {
      if (this.stickyAncestors.length > 0) {
        this.stickyAncestors = [];
        this.changeDetectorRef.markForCheck();
      }
      return;
    }

    const fullPath = firstVisible.getAttribute('data-fullpath');
    const node = this.treeControl.dataNodes.find(n => n.fullPath === fullPath);

    if (!node || node.level === 0) {
      if (this.stickyAncestors.length > 0) {
        this.stickyAncestors = [];
        this.changeDetectorRef.markForCheck();
      }
      return;
    }

    // Walk backwards through the flat list to find ancestors at decreasing levels
    const nodeIdx = this.treeControl.dataNodes.indexOf(node);
    const ancestors: IFileInfoNode[] = [];
    let targetLevel = node.level - 1;
    for (let i = nodeIdx - 1; i >= 0 && targetLevel >= 0; i--) {
      const c = this.treeControl.dataNodes[i];
      if (c.level === targetLevel && c.type === 'folder') {
        ancestors.unshift(c);
        targetLevel--;
      }
    }

    // Only trigger markForCheck if ancestors actually changed
    const same = ancestors.length === this.stickyAncestors.length &&
      ancestors.every((a, i) => a === this.stickyAncestors[i]);
    if (!same) {
      this.stickyAncestors = ancestors;
      this.changeDetectorRef.markForCheck();
    }
  }

  ngOnDestroy(): void {
    // Tear down EVERY takeUntil(destroy$) subscription (SignalR Subjects, services).
    // Without this, dead component instances kept processing file events.
    this.destroy$.next();
    this.destroy$.complete();

    // Pulisci il timer se esiste
    if (this.updateTimer) {
      clearTimeout(this.updateTimer);
    }

    // Pulisci event queue e batch timer
    this.clearEventQueue();
    clearTimeout(this.stickyRefreshTimer);

    // Unsubscribe scroll listener
    this.scrollSub?.unsubscribe();
  }

  // ========== Development Tags Methods ==========

  /**
   * Verifica se un nodo ha un tag specifico
   */
  hasTag(node: MdFile, tag: string): boolean {
    return node.developmentTags?.includes(tag) ?? false;
  }

  /**
   * Verifica se una cartella è marcata come "program"
   */
  isProgramFolder(node: MdFile): boolean {
    return this.hasTag(node, 'program');
  }

  /**
   * Toggle di un tag specifico per una cartella
   */
  toggleTag(node: MdFile, tag: string) {
    console.log('toggleTag called', { node, tag, fullPath: node.fullPath, currentTags: node.developmentTags });
    const currentTags = node.developmentTags ?? [];
    const newTags = currentTags.includes(tag)
      ? currentTags.filter(t => t !== tag)
      : [...currentTags, tag];

    // Get project root from the tree data source
    const projectRoot = this.getProjectRoot();
    if (!projectRoot) {
      console.error('Could not determine project root');
      this.snackBar.open(this.translate.instant('MD_TREE.CANNOT_DETERMINE_ROOT'), 'OK', { duration: 3000 });
      return;
    }

    console.log('Calling setDevelopmentTags', { fullPath: node.fullPath, projectRoot, newTags });
    this.mdFileService.setDevelopmentTags(node, projectRoot, newTags).subscribe({
      next: (response) => {
        console.log('setDevelopmentTags success', response);
        node.developmentTags = newTags;
        // il nodo può essere quello sintetico di un segmento: i tag vanno sull'albero vero, e una cartella appena
        // marcata program esce dalla riga compattata
        this.mdFileService.applyDevelopmentTags(node.fullPath, newTags);
        const action = newTags.includes(tag) ? 'added' : 'removed';
        this.snackBar.open(this.translate.instant('MD_TREE.TAG_TOGGLED', { tag, action }), 'OK', { duration: 2000 });
        this.changeDetectorRef.markForCheck();
        // Grafo del codice (D16): marcare una cartella come ambiente di sviluppo apre la finestra che chiede il
        // linguaggio e, confermando, avvia l'analisi. Togliere il segno non apre niente.
        if (tag === 'program' && action === 'added') {
          this.openDevEnvironmentDialog(node, projectRoot, true);
        }
      },
      error: (error) => {
        console.error('setDevelopmentTags error', error);
        this.snackBar.open(this.translate.instant('COMMON.ERROR') + ': ' + error.message, 'OK', { duration: 3000 });
      }
    });
  }

  /**
   * La finestra «Ambiente di sviluppo» (grafo del codice, D16): scelta del linguaggio e avvio dell'analisi.
   * Si apre marcando la cartella e, dal menu, su una cartella già marcata.
   */
  openDevEnvironmentDialog(node: MdFile, projectRoot?: string | null, justMarked = false): void {
    const root = projectRoot ?? this.getProjectRoot();
    if (!root) {
      this.snackBar.open(this.translate.instant('MD_TREE.CANNOT_DETERMINE_ROOT'), 'OK', { duration: 3000 });
      return;
    }
    const data: DevEnvironmentDialogData = { folderPath: node.fullPath, folderName: node.name, projectRoot: root, justMarked };
    this.dialog.open(DevEnvironmentDialogComponent, { width: '560px', data, disableClose: false })
      .afterClosed().subscribe((result?: DevEnvironmentDialogResult) => {
        if (result?.open === 'graph') { this.openCodeGraph(node, root); }
        if (result?.open === 'report') { this.openCodeGraphReport(node, root); }
      });
  }

  /** La pagina «Grafo del codice» di una cartella program (D17): una voce di navigazione di tipo codegraph. */
  async openCodeGraph(node: MdFile, projectRoot?: string | null): Promise<void> {
    const root = projectRoot ?? this.getProjectRoot();
    if (!root) { return; }
    // La cartella relativa alla radice del progetto si ricava da fullPath: per una sottocartella caricata dopo
    // (grafo-del-codice/esempio) relativePath è il percorso ASSOLUTO, e la pagina chiedeva un grafo che non esiste
    // (misurato l'11/10/2026 sul demo). Per una cartella compatta vale l'ultimo segmento, come altrove nell'albero.
    const lastSeg = node.isCompacted && node.compactedSegments?.length
      ? node.compactedSegments[node.compactedSegments.length - 1]
      : null;
    const full = ((lastSeg ? lastSeg.fullPath : node.fullPath) || '').replace(/\\/g, '/');
    const rootNorm = root.replace(/\\/g, '/').replace(/\/+$/, '');
    const folder = full.startsWith(rootNorm + '/')
      ? full.substring(rootNorm.length + 1).replace(/\/+$/, '')
      : (node.relativePath || '').replace(/\\/g, '/').replace(/^\/+/, '');
    await this.openCodeGraphFolder(root, folder, node.name, node.path, node.level, node.fullPath || root);
  }

  /**
   * La pagina del grafo per una cartella del progetto o per una radice di codice esterna («@alias», F5): non serve un
   * nodo dell'albero, una radice esterna non ne ha.
   */
  async openCodeGraphFolder(root: string, folder: string, title: string, path?: string, level = 0, anchorFullPath?: string): Promise<void> {
    const page = new MdFile(this.translate.instant('MD_TREE.CODE_GRAPH') + ' · ' + title, path ?? root, level, false);
    page.type = 'codegraph';
    page.relativePath = folder;
    page.fullPath = (anchorFullPath || root) + '/.codegraph' + (folder.startsWith('@') ? '-' + folder.substring(1) : '');
    page.codeGraphProjectPath = root;
    page.codeGraphFolder = folder;
    await this.router.navigate(['/main/navigation/document']);
    this.mdFileService.setSelectedMdFileFromSideNav(page);
    this.navService.setNewNavigation(page);
  }

  private remindUnlinkedCodeRoots(projectRoot: string): void {
    if (!this.codeRootsService.shouldRemind(projectRoot)) { return; }
    this.codeRootsService.reminder(projectRoot).subscribe({
      next: roots => {
        // il progetto è cambiato nel frattempo: l'avviso riguarderebbe quello vecchio
        if (!roots.length || this.projectsService.currentProjects$.value?.path !== projectRoot) { return; }
        const data: CodeRootsReminderData = { projectRoot, roots };
        this.dialog.open(CodeRootsReminderDialogComponent, { width: '560px', data })
          .afterClosed().subscribe(result => { if (result === 'open') { this.openCodeRootsDialog(); } });
      },
      // un .development.yml che non si legge non deve bloccare l'apertura: lo si dice
      error: err => this.snackBar.open(this.translate.instant('CODE_ROOTS.REMINDER_FAILED', { error: err?.error?.error || err?.message || err }), 'OK', { duration: 8000 }),
    });
  }

  /** «Radici di codice esterne…» dal menu della radice del progetto (sprint 2026-10-12, F5). */
  openCodeRootsDialog(): void {
    const root = this.getProjectRoot();
    if (!root) {
      this.snackBar.open(this.translate.instant('MD_TREE.CANNOT_DETERMINE_ROOT'), 'OK', { duration: 3000 });
      return;
    }
    const data: CodeRootsDialogData = { projectRoot: root };
    this.dialog.open(CodeRootsDialogComponent, { width: '720px', data })
      .afterClosed().subscribe((result?: CodeRootsDialogResult) => {
        // collegata, scollegata, aggiunta: l'albero lo deve dire subito
        this.loadCodeRootNodes(root);
        if (result?.open === 'graph') { this.openCodeGraphFolder(root, result.folder, result.folder); }
        if (result?.open === 'report') { this.openCodeGraphReportAt(root); }
      });
  }

  /** Il report del grafo del codice: .md/codegraph/report.md, un documento markdown come gli altri. */
  async openCodeGraphReport(node: MdFile, projectRoot?: string | null): Promise<void> {
    const root = projectRoot ?? this.getProjectRoot();
    if (!root) { return; }
    await this.openCodeGraphReportAt(root, node.path, node.level);
  }

  private async openCodeGraphReportAt(root: string, path?: string, level = 0): Promise<void> {
    const rel = '.md/codegraph/report.md';
    const report = new MdFile('report.md', path ?? root, level, false);
    report.type = 'mdFile';
    report.relativePath = rel;
    report.fullPath = root + '/' + rel;
    await this.router.navigate(['/main/navigation/document']);
    this.mdFileService.setSelectedMdFileFromSideNav(report);
    this.navService.setNewNavigation(report);
  }

  // ── Radici di codice esterne nell'albero (sprint 2026-10-12, R9) ──
  // Nodi annidati tenuti QUI, fuori dal dataStore dei documenti: niente indicizzazione, niente FileSystemWatcher,
  // niente crea/rinomina/sposta. I figli si chiedono al backend a ogni apertura (non c'è un osservatore che li tenga
  // aggiornati); fullPath = percorso assoluto, unico e stabile per l'espansione, path = percorso logico @alias/….
  private codeRootNodes: MdFile[] = [];
  private codeRootNodesByFullPath = new Map<string, MdFile>();
  /** Le radici come le ha date il backend, per alias: dicono che cosa è marcato program (la radice o i suoi contesti). */
  private codeRootsByAlias = new Map<string, CodeRoot>();

  private loadCodeRootNodes(projectRoot: string): void {
    this.codeRootsService.list(projectRoot).subscribe({
      next: roots => {
        if (this.projectsService.currentProjects$.value?.path !== projectRoot) { return; }
        this.codeRootNodesByFullPath.clear();
        this.codeRootsByAlias = new Map(roots.map(r => [r.alias, r] as [string, CodeRoot]));
        this.codeRootNodes = roots.map(r => this.codeRootNode(r));
        this.renderCodeRootNodes();
        this.loadSeeds(projectRoot);
      },
      error: err => this.snackBar.open(this.translate.instant('CODE_ROOTS.REMINDER_FAILED', { error: err?.error?.error || err?.message || err }), 'OK', { duration: 8000 }),
    });
  }

  private codeRootNode(r: CodeRoot): MdFile {
    const linked = r.status === 'Linked';
    const node = new MdFile('@' + r.alias, '@' + r.alias, 0, linked);
    node.type = 'codeRoot';
    node.relativePath = '@' + r.alias;
    // collegata: la cartella vera, su disco o ssh://host/… (chiave dell'espansione); non collegata: l'alias
    node.fullPath = linked && (r.rootPath || r.remote) ? (r.rootPath || r.remote) : '@' + r.alias;
    node.codeRootRemote = !!r.remote;
    node.codeRootStatus = r.status;
    node.codeRootReason = r.reason;
    node.childrens = [];
    this.codeRootNodesByFullPath.set(node.fullPath, node);
    return node;
  }

  private renderCodeRootNodes(): void {
    this._pendingTreeData = this.lastProjectTreeData;
    this.scheduleTreeRender();
  }

  /** Clic su @alias o su una sua cartella: apre (chiedendo i figli al backend) o chiude. Non collegata → la finestra. */
  onCodeRootFolderClick(flat: MdFile): void {
    if (flat.type === 'codeRoot' && flat.codeRootStatus !== 'Linked') { this.openCodeRootsDialog(); return; }
    if (this.treeControl.isExpanded(flat)) { this.treeControl.collapse(flat); return; }
    this.loadCodeRootChildren(flat);
  }

  /** Chiede al backend i figli di @alias o di una sua cartella e la apre (anche per ricaricarla dopo una modifica). */
  /** @param then dopo che i figli sono arrivati e l'albero è stato ridisegnato (per ricaricare in ordine). */
  private loadCodeRootChildren(flat: MdFile, then?: () => void): void {
    const nested = this.codeRootNodesByFullPath.get(flat.fullPath);
    const root = this.getProjectRoot();
    if (!nested || !root) { then?.(); return; }
    this.codeRootsService.browse(root, flat.path).subscribe({
      next: all => {
        // l'occhio (FL): di base cartelle e .md, come nell'albero del progetto; gli altri file se la cartella, o una che
        // la contiene, è «rivelata»
        const isOther = (e: { isFolder: boolean, name: string }) => !e.isFolder && !/\.md$/i.test(e.name);
        const entries = this.isCodeRootRevealed(flat.fullPath) ? all : all.filter(e => !isOther(e));
        // una sottocartella già aperta tiene i figli che aveva: ricaricare questa cartella (nuovo file, rinomina, occhio)
        // non deve svuotare quelle aperte sotto di lei
        const before = new Map((nested.childrens ?? []).filter(c => c.type === 'codeRootFolder').map(c => [c.fullPath, c.childrens] as [string, MdFile[]]));
        nested.childrens = entries.map(e => {
          const child = new MdFile(e.name, e.path, flat.level + 1, e.isFolder);
          child.type = e.isFolder ? 'codeRootFolder' : 'codeRootFile';
          child.relativePath = e.path;
          child.fullPath = e.fullPath;
          child.isTextFile = e.isText;
          child.childrens = (e.isFolder && before.get(e.fullPath)) || [];
          child.codeRootRemote = flat.codeRootRemote;
          if (e.isFolder) { this.codeRootNodesByFullPath.set(e.fullPath, child); }
          // un file che non si è potuto leggere lo dice (tooltip sulla riga), non sparisce
          if (e.unreadable) { child.codeRootReason = e.unreadable; }
          return child;
        });
        this.treeControl.expand(flat);
        this.renderCodeRootNodes();
        then?.();
      },
      error: err => {
        this.snackBar.open(this.translate.instant('MD_TREE.CODE_ROOT_BROWSE_FAILED', { error: err?.error?.error || err?.message || err }), 'OK', { duration: 8000 });
        then?.();
      },
    });
  }

  // ------------------------------------------------------------------ radici esterne: modifiche dall'albero (sprint 2026-10-21, F3/D7 remote, FL locali)

  isEditableCodeRootContainer(item: MdFile): boolean {
    return item?.type === 'codeRootFolder' || (item?.type === 'codeRoot' && item.codeRootStatus === 'Linked');
  }

  isEditableCodeRootEntry(item: MdFile): boolean {
    return item?.type === 'codeRootFolder' || item?.type === 'codeRootFile';
  }

  /**
   * Le codifiche dei file della radice, per estensione (dal menu di @alias). Salvate, le cartelle aperte si ricaricano:
   * le pagine aperte dopo leggono con la regola nuova.
   */
  openCodeRootEncodings(item: MdFile): void {
    const projectRoot = this.getProjectRoot();
    if (!projectRoot) { return; }
    const data: CodeRootEncodingsData = { projectRoot, alias: item.name.replace(/^@/, '') };
    this.dialog.open(CodeRootEncodingsDialogComponent, { width: '620px', data })
      .afterClosed().subscribe(saved => {
        if (saved) { this.snackBar.open(this.translate.instant('CODE_ROOT_ENCODINGS.SAVED'), '', { duration: 4000 }); }
      });
  }

  // ---- l'occhio (FL): come nel progetto, di base cartelle e .md; «mostra altri file» per cartella ----

  /**
   * Le cartelle (fullPath) in cui l'utente ha chiesto di vedere tutti i file: vale per la cartella E per tutte quelle sotto
   * (l'occhio su @alias mostra tutta la radice). Per la sessione, come l'albero del progetto.
   */
  private readonly codeRootRevealed = new Set<string>();

  /** La cartella è rivelata, o lo è una cartella che la contiene (percorsi locali o ssh://, separatore «/» o «\»). */
  private isCodeRootRevealed(fullPath: string): boolean {
    for (const r of this.codeRootRevealed) {
      if (fullPath === r || fullPath.startsWith(r + '/') || fullPath.startsWith(r + '\\')) { return true; }
    }
    return false;
  }

  /** L'occhio c'è sempre su @alias e sulle sue cartelle, anche ancora chiuse: prima di aprirle non si sa che cosa c'è. */
  codeRootCanReveal(item: MdFile): boolean {
    return this.isEditableCodeRootContainer(item) && !this.isCodeRootRevealed(item.fullPath);
  }

  /** Si nasconde dove si è rivelato (una sottocartella di una cartella rivelata segue la sua). */
  codeRootCanHide(item: MdFile): boolean {
    return this.isEditableCodeRootContainer(item) && this.codeRootRevealed.has(item.fullPath);
  }

  toggleCodeRootExtras(item: MdFile): void {
    if (this.codeRootRevealed.has(item.fullPath)) {
      this.codeRootRevealed.delete(item.fullPath);
    } else {
      // una cartella rivelata dentro questa non serve più: la copre questa
      for (const r of [...this.codeRootRevealed]) {
        if (r.startsWith(item.fullPath + '/') || r.startsWith(item.fullPath + '\\')) { this.codeRootRevealed.delete(r); }
      }
      this.codeRootRevealed.add(item.fullPath);
    }
    this.reloadExpandedCodeRootFolders(item.fullPath);
  }

  /**
   * Ricarica la cartella e quelle aperte sotto di lei, così il filtro nuovo vale per tutto ciò che si vede. IN ORDINE,
   * dall'alto: in parallelo la risposta della cartella di sopra, arrivando per ultima, svuotava quelle sotto (visto il 21/10).
   */
  private reloadExpandedCodeRootFolders(fullPath: string): void {
    const under = (n: any) => n.fullPath === fullPath || n.fullPath?.startsWith(fullPath + '/') || n.fullPath?.startsWith(fullPath + '\\');
    const paths = (this.treeControl.dataNodes ?? [])
      .filter(n => (n.type === 'codeRoot' || n.type === 'codeRootFolder') && under(n) && (n.fullPath === fullPath || this.treeControl.isExpanded(n)))
      .map(n => n.fullPath)
      .sort((a, b) => a.length - b.length);
    const next = (i: number) => {
      if (i >= paths.length) { return; }
      // il nodo piatto si cerca ADESSO: il ridisegno dopo la cartella di sopra lo ha ricreato
      const node = this.treeControl.dataNodes?.find(n => n.fullPath === paths[i]) as unknown as MdFile;
      if (!node) { next(i + 1); return; }
      this.loadCodeRootChildren(node, () => next(i + 1));
    };
    next(0);
  }

  /**
   * «Cerca file» (20/11/2026): su @alias tutta la radice, su una cartella solo lì sotto. La ricerca la fa MDE Remote sul
   * server, anche nelle cartelle mai aperte; il file scelto si mostra nell'albero e si apre.
   */
  codeRootFind(item: MdFile): void {
    const projectRoot = this.getProjectRoot();
    if (!projectRoot || !this.isEditableCodeRootContainer(item)) { return; }
    const data: CodeRootFindDialogData = { projectRoot, path: item.path };
    this.dialog.open(CodeRootFindDialogComponent, { width: '620px', maxWidth: '95vw', data })
      .afterClosed().subscribe((found?: RemoteFoundEntry) => { if (found) { this.revealCodeRootFile(found); } });
  }

  /**
   * Porta in vista un file di una radice anche dentro cartelle mai aperte: apre una dopo l'altra le cartelle del percorso
   * (scaricando gli elenchi che mancano), accende l'occhio sulla SUA cartella se con l'occhio spento non si vedrebbe (non
   * è un .md), poi lo seleziona, lo evidenzia e, se è testo, lo apre.
   */
  private revealCodeRootFile(found: RemoteFoundEntry): void {
    const segments = found.path.split('/');
    // «@alias», «@alias/a», «@alias/a/b»: le cartelle da aprire, la radice per prima
    const folders = segments.slice(0, -1).map((_, i) => segments.slice(0, i + 1).join('/'));
    const hidden = !/\.md$/i.test(found.name);
    const folderNode = (path: string) => this.treeControl.dataNodes?.find(n => n.path === path && (n.type === 'codeRoot' || n.type === 'codeRootFolder')) as unknown as MdFile;
    const next = (i: number) => {
      if (i < folders.length) {
        // il nodo piatto si cerca ADESSO: il ridisegno dopo la cartella di sopra lo ha ricreato
        const node = folderNode(folders[i]);
        if (!node) { this.codeRootRevealFailed(found); return; }
        const isParent = i === folders.length - 1;
        const reveal = isParent && hidden && !this.isCodeRootRevealed(node.fullPath);
        if (reveal) { this.codeRootRevealed.add(node.fullPath); }
        // l'albero si ridisegna in un microtask (scheduleTreeRender): la cartella sotto si cerca DOPO, non subito
        if (reveal || !this.treeControl.isExpanded(node) || !(node.childrens?.length)) { this.loadCodeRootChildren(node, () => Promise.resolve().then(() => next(i + 1))); }
        else { next(i + 1); }
        return;
      }
      const file = this.treeControl.dataNodes?.find(n => n.path === found.path && n.type === 'codeRootFile') as unknown as MdFile;
      if (!file) { this.codeRootRevealFailed(found); return; }
      this.activeNode = file as any;
      this.selectedNode = file as any;
      if (file.isTextFile) { this.getNode(file); }
      this.changeDetectorRef.detectChanges();
      setTimeout(() => this.scrollNodeIntoView(file as any), 100);
    };
    next(0);
  }

  private codeRootRevealFailed(found: RemoteFoundEntry): void {
    this.snackBar.open(this.translate.instant('REMOTE_TREE.FIND_NOT_IN_TREE', { path: found.path }), 'OK', { duration: 6000 });
  }

  codeRootNewFile(item: MdFile): void {
    this.askCodeRootName('REMOTE_TREE.NEW_FILE', 'REMOTE_TREE.FILE_NAME', '', 'REMOTE_TREE.CREATE', name => {
      const path = item.path + '/' + name;
      this.codeRootFileOp('create', path, { text: '' }, item.fullPath, () => this.codeRootEdit({ path, name } as MdFile));
    });
  }

  codeRootNewFolder(item: MdFile): void {
    this.askCodeRootName('REMOTE_TREE.NEW_FOLDER', 'REMOTE_TREE.FOLDER_NAME', '', 'REMOTE_TREE.CREATE', name =>
      this.codeRootFileOp('mkdir', item.path + '/' + name, {}, item.fullPath));
  }

  codeRootRename(item: MdFile): void {
    this.askCodeRootName('REMOTE_TREE.RENAME', 'REMOTE_TREE.NEW_NAME', item.name, 'REMOTE_TREE.RENAME_OK', name => {
      if (name === item.name) { return; }
      this.codeRootFileOp('move', item.path, { to: parentOf(item.path) + '/' + name }, parentOf(item.fullPath));
    });
  }

  codeRootDelete(item: MdFile): void {
    const data: CodeRootNameDialogData = {
      title: this.translate.instant('REMOTE_TREE.DELETE'),
      message: this.translate.instant(item.type === 'codeRootFolder' ? 'REMOTE_TREE.DELETE_FOLDER_MESSAGE' : 'REMOTE_TREE.DELETE_FILE_MESSAGE', { path: item.path }),
      okText: this.translate.instant('REMOTE_TREE.DELETE_OK'),
      danger: true,
    };
    this.dialog.open(CodeRootNameDialogComponent, { width: '460px', data }).afterClosed().subscribe(ok => {
      if (ok === true) { this.codeRootFileOp('delete', item.path, { recursive: item.type === 'codeRootFolder' }, parentOf(item.fullPath)); }
    });
  }

  /** Modifica un file remoto nell'editor di MDE; salvato, se è quello mostrato si ricarica la pagina. */
  codeRootEdit(item: MdFile): void {
    const projectRoot = this.getProjectRoot();
    if (!projectRoot) { return; }
    const data: RemoteFileEditorData = { projectRoot, path: item.path };
    this.dialog.open(RemoteFileEditorDialogComponent, { width: '90vw', maxWidth: '1400px', data })
      .afterClosed().subscribe(saved => {
        // i nodi piatti dell'albero sono gli stessi oggetti che il template passa come MdFile
        const shown = this.treeControl.dataNodes?.find(n => n.path === item.path && n.type === 'codeRootFile') as unknown as MdFile;
        if (saved && shown && this.isNodeSelected(shown)) { this.getNode(shown); }
      });
  }

  private askCodeRootName(titleKey: string, labelKey: string, value: string, okKey: string, then: (name: string) => void): void {
    const data: CodeRootNameDialogData = {
      title: this.translate.instant(titleKey), label: this.translate.instant(labelKey), value, okText: this.translate.instant(okKey),
    };
    this.dialog.open(CodeRootNameDialogComponent, { width: '420px', data })
      .afterClosed().subscribe(name => { if (typeof name === 'string') { then(name); } });
  }

  /** Un'operazione sul server, poi la cartella toccata si ricarica; l'errore di MDE Remote arriva com'è. */
  private codeRootFileOp(op: RemoteFileOp, path: string, extra: any, refreshFullPath: string, after?: () => void): void {
    const projectRoot = this.getProjectRoot();
    if (!projectRoot) { return; }
    this.codeRootsService.file(projectRoot, op, path, extra).subscribe({
      next: () => {
        const folder = this.treeControl.dataNodes?.find(n => n.fullPath === refreshFullPath && (n.type === 'codeRoot' || n.type === 'codeRootFolder')) as unknown as MdFile;
        if (folder) { this.loadCodeRootChildren(folder); }
        if (after) { after(); }
      },
      error: err => this.snackBar.open(err?.error?.error || err?.message || String(err), 'OK', { duration: 8000 }),
    });
  }

  codeRootStatusLabel(node: MdFile): string {
    return this.translate.instant('CODE_ROOTS.STATUS_' + (node.codeRootStatus || '').toUpperCase());
  }

  // ------------------------------------------------------------------ radici esterne: contesti program (P2, 28/10/2026)

  /** La radice e la sottocartella di @alias o di una sua cartella; null per un file o una radice non usabile qui. */
  private codeRootFolderOf(item: MdFile): { root: CodeRoot, path: string } | null {
    if (item?.type !== 'codeRoot' && item?.type !== 'codeRootFolder') { return null; }
    const logical = (item.path || '').replace(/\\/g, '/');
    const m = /^@([^/]+)\/?(.*)$/.exec(logical);
    const root = m ? this.codeRootsByAlias.get(m[1]) : undefined;
    // una radice non collegata non si analizza (lo dice la finestra delle radici); una remota sì, dal 29/10/2026: i sorgenti li legge MDE Remote
    if (!root || root.status !== 'Linked') { return null; }
    return { root, path: m![2].replace(/\/+$/, '') };
  }

  /** La voce «Marca come ambiente di sviluppo» su @alias e sulle sue cartelle. */
  canMarkCodeRootFolder(item: MdFile): boolean { return this.codeRootFolderOf(item) !== null; }

  /** @alias marcata tutta, o la cartella è un suo contesto. */
  isCodeRootProgram(item: MdFile): boolean {
    const f = this.codeRootFolderOf(item);
    if (!f) { return false; }
    return f.path === '' ? (f.root.tags || []).includes('program') : (f.root.programs || []).some(p => p.path === f.path);
  }

  /** Marca o smarca; marcando si apre «Ambiente di sviluppo», come per le cartelle del progetto. Le regole le dice il backend. */
  toggleCodeRootProgram(item: MdFile): void {
    const root = this.getProjectRoot();
    if (!root || !this.codeRootFolderOf(item)) { return; }
    const marked = !this.isCodeRootProgram(item);
    this.codeRootsService.setProgram(root, item.path, marked).subscribe({
      next: state => {
        this.codeRootsByAlias.set(state.alias, state);
        this.changeDetectorRef.markForCheck();
        if (marked) { this.openCodeRootDevEnvironment(item, true); }
      },
      error: err => this.snackBar.open(err?.error?.error || err?.message || String(err), 'OK', { duration: 8000 }),
    });
  }

  /** «Ambiente di sviluppo» di @alias o di un suo contesto: la stessa finestra delle cartelle, con il percorso logico. */
  openCodeRootDevEnvironment(item: MdFile, justMarked = false): void {
    const root = this.getProjectRoot();
    if (!root) { return; }
    const data: DevEnvironmentDialogData = { folderPath: item.path, folderName: item.path, projectRoot: root, justMarked };
    this.dialog.open(DevEnvironmentDialogComponent, { width: '560px', data, disableClose: false })
      .afterClosed().subscribe((result?: DevEnvironmentDialogResult) => {
        if (result?.open === 'graph') { this.openCodeRootGraph(item); }
        // i linguaggi scelti cambiano la radice (anche quelli di un contesto): la si rilegge
        this.codeRootsService.list(root).subscribe({ next: roots => roots.forEach(r => this.codeRootsByAlias.set(r.alias, r)) });
      });
  }

  /** I file seme del progetto (F3d): hanno un segno nell'albero e «Togli dal grafo del codice» nel menu. */
  private seedPaths = new Set<string>();

  private loadSeeds(projectRoot: string): void {
    this.http.get<{ seed: string }[]>('../api/codegraph/seeds', { params: { projectPath: projectRoot } }).subscribe({
      next: list => {
        if (this.projectsService.currentProjects$.value?.path !== projectRoot) { return; }
        this.seedPaths = new Set(list.map(s => s.seed));
        this.changeDetectorRef.markForCheck();
      },
      error: () => { /* senza grafo del codice nessun seme: niente da segnare */ },
    });
  }

  isSeedFile(item: MdFile): boolean { return this.seedPaths.has((item?.path || '').replace(/\\/g, '/')); }

  /** «Analizza questo programma» (F3c): la finestra con l'anteprima della chiusura del file, poi l'analisi. */
  analyzeProgram(item: MdFile): void {
    const root = this.getProjectRoot();
    if (!root) { return; }
    const data: SeedDialogData = { projectRoot: root, seed: (item.path || '').replace(/\\/g, '/') };
    this.dialog.open(SeedDialogComponent, { width: '760px', maxHeight: '90vh', data, disableClose: false })
      .afterClosed().subscribe(() => this.loadSeeds(root));
  }

  /** «Togli dal grafo del codice» (F3d): via il seme e i file della sua chiusura che nessun altro contesto vuole. */
  removeProgram(item: MdFile): void {
    const root = this.getProjectRoot();
    if (!root) { return; }
    this.codeGraph.removeSeed(root, (item.path || '').replace(/\\/g, '/')).subscribe({
      next: r => {
        this.loadSeeds(root);
        this.snackBar.open(this.translate.instant('MD_TREE.PROGRAM_REMOVED', { count: r.removed?.length ?? 0 }), 'OK', { duration: 6000 });
      },
      error: err => this.snackBar.open(err?.error?.error || err?.message || String(err), 'OK', { duration: 8000 }),
    });
  }

  openCodeRootGraph(item: MdFile): void {
    const root = this.getProjectRoot();
    if (root) { this.openCodeGraphFolder(root, item.path, item.path); }
  }

  isCodeRootItem(item: MdFile): boolean {
    return item?.type === 'codeRoot' || item?.type === 'codeRootFolder' || item?.type === 'codeRootFile';
  }

  /**
   * Get the project root from the tree data source
   */
  private getProjectRoot(): string | null {
    // Il progetto aperto, come lo sa la toolbar. Fino al 12/10/2026 si cercava un nodo «root» nell'albero e, se non
    // c'era, si prendeva il PRIMO nodo: il percorso di una cartella qualsiasi (es. .claude/commands) diventava la
    // radice del progetto per «Ambiente di sviluppo» e per il grafo. Meglio nessuna radice (i chiamanti lo dicono).
    const current = this.projectsService.currentProjects$.value?.path;
    if (current) { return current; }
    const rootNode = this.dataSource.data?.find(node => node.name === 'root');
    return rootNode?.fullPath && rootNode.fullPath !== 'root' ? rootNode.fullPath : null;
  }

}
