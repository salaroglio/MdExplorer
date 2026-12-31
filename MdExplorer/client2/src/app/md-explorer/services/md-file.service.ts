import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, Injector } from '@angular/core';
import { BehaviorSubject, Observable, Subject } from 'rxjs';
import { tap, catchError, map } from 'rxjs/operators';
import { MdFile } from '../models/md-file';
import { CompactSegment } from '../models/IFileInfoNode';
import { IDocumentSettings } from './Types/IDocumentSettings';
import { MdServerMessagesService } from '../../signalR/services/server-messages.service';
import { FavoriteFolder, SpecialFolder, Drive } from '../../commons/components/show-file-system/file-explorer.models';
import { AppStoreService } from './app-store.service';
import { OpenPerf } from '../../shared/open-perf';
import { MatLegacySnackBar as MatSnackBar } from '@angular/material/legacy-snack-bar';
import { TranslateService } from '@ngx-translate/core';

/** La risposta di una rinomina: nomi e percorsi completi, prima e dopo. */
export interface RenamedDocument {
  oldName: string;
  newName: string;
  oldPath: string;
  newPath: string;
  oldLevel: number;
  newLevel: number;
  relativePath: string;
}

/** Una copia di un agente; roundId/step/state ci sono se lavora per un passo di un giro. */
export interface AgentWorktree { agent: string; path: string; roundId?: string; step?: string; stepLabel?: string; state?: string; }
/** Un giro che ha copie su questo computer; hasCopy = c'è la copia del giro e ci si può entrare. */
export interface WorktreeRound { id: string; title: string; values: string[]; branch?: string; hasCopy: boolean; }
export interface AgentWorktreeList { worktrees: AgentWorktree[]; rounds: WorktreeRound[]; }

@Injectable({
  providedIn: 'root'
})
export class MdFileService {

  private _whatDisplayForToolbar: BehaviorSubject<string>;
  public _mdFiles: BehaviorSubject<MdFile[]>;
  public _mdDynFolderDocument: BehaviorSubject<MdFile[]>;
  public _serverSelectedMdFile: BehaviorSubject<MdFile[]>;
  private _navigationArray: MdFile[] = [];// deve morire
  private _selectedMdFileFromToolbar: BehaviorSubject<MdFile[]>;
  private _selectedMdFileFromSideNav: BehaviorSubject<MdFile>;
  private _selectedDirectoryFromNewDirectory: BehaviorSubject<MdFile>;
  private _revealInTree = new Subject<MdFile>();
  // Fase 7h: richiesta di review read-only del documento corrente dal worktree di un agente.
  private _viewWorktree = new Subject<{ agent: string; path?: string }>();

  private dataStore: {
    mdFiles: MdFile[]
    mdFoldersDocument: MdFile[]
    mdDynFolderDocument: MdFile[]
    serverSelectedMdFile: MdFile[]
  }
  constructor(private http: HttpClient,
    private mdServerMessages: MdServerMessagesService,
    private injector: Injector,
    private appStoreService: AppStoreService) {

    var defaultSelectedMdFile = [];
    this.dataStore = {
      mdFiles: [],
      mdFoldersDocument: [],
      mdDynFolderDocument: [],
      serverSelectedMdFile: defaultSelectedMdFile
    };

    this._mdFiles = new BehaviorSubject<MdFile[]>([]);
    this._mdDynFolderDocument = new BehaviorSubject<MdFile[]>([]);
    this._serverSelectedMdFile = new BehaviorSubject<MdFile[]>([]);
    this._selectedMdFileFromToolbar = new BehaviorSubject<MdFile[]>([]);
    this._selectedMdFileFromSideNav = new BehaviorSubject<MdFile>(null);
    this._selectedDirectoryFromNewDirectory = new BehaviorSubject<MdFile>(null);
    this._whatDisplayForToolbar = new BehaviorSubject<string>('block');

    // Subscribe to Git branch switch events to refresh tree
    this.mdServerMessages.gitBranchSwitched$.subscribe((data) => {
      console.log('🌳 Git branch switched - refreshing tree. Files indexed:', data.fileCount);
      // Use loadAll() to properly update dataStore and notify subscribers
      this.loadAll(null, null);
    });

    // Le regole d'ignoranza sono cambiate (.gitignore, .mdFoldersIgnore, .mdignore): l'albero si rifà.
    this.mdServerMessages.ignoreRulesChanged$.subscribe(() => this.loadAll(null, null));

    // Subscribe to Git pull events to refresh tree
    this.mdServerMessages.gitPullRefreshed$.subscribe((data) => {
      console.log('🌳 Git pull completed - refreshing tree. Files changed:', data.fileCount);
      this.loadAll(null, null);
    });

    // FSW buffer overflow / error: the backend LOST filesystem events, so the
    // incremental tree state can't be trusted anymore. Explicit recovery: full
    // reload. (md-tree shows the user-visible warning.)
    this.mdServerMessages.fileSystemWatcherError$.subscribe((data) => {
      console.error('🌳 FileSystemWatcher error (' + data.reason + ') - events lost, full tree reload');
      this.loadAll(null, null);
    });

    // Subscribe to project changing events - clear data to show skeleton loader
    // Use setTimeout to avoid circular dependency issues
    setTimeout(() => {
      const { ProjectsService } = require('./projects.service');
      const projectsService = this.injector.get(ProjectsService);
      projectsService.projectChanging$.subscribe(() => {
        console.log('🔄 Project changing - clearing tree data for skeleton');
        this.dataStore.mdFiles = [];
        this._mdFiles.next([]);
      });
    }, 0);
  }

  get whatDisplayForToolbar(): Observable<string> {
    return this._whatDisplayForToolbar.asObservable();
  }

  setWhatDisplayForToolbar(value: string) {
    this._whatDisplayForToolbar.next(value);
  }

  get mdFiles(): Observable<MdFile[]> {
    return this._mdFiles.asObservable();
  }

  get mdDynFolderDocument(): Observable<MdFile[]> {
    return this._mdDynFolderDocument.asObservable();
  }

  get serverSelectedMdFile(): Observable<MdFile[]> {
    return this._serverSelectedMdFile.asObservable();
  }

  get selectedMdFileFromToolbar(): Observable<MdFile[]> {
    return this._selectedMdFileFromToolbar.asObservable();
  }

  get selectedMdFileFromSideNav(): Observable<MdFile> {
    return this._selectedMdFileFromSideNav.asObservable();
  }

  /**
   * Get the current value of selected file (for synchronous access)
   */
  get currentSelectedMdFile(): MdFile | null {
    return this._selectedMdFileFromSideNav.value;
  }

  get revealInTree$(): Observable<MdFile> {
    return this._revealInTree.asObservable();
  }

  requestRevealInTree(file: MdFile): void {
    this._revealInTree.next(file);
  }

  // ---- Worktree review read-only (Fase 7h) ----

  /** Emette l'agente di cui mostrare il worktree (il main-content ripunta l'iframe read-only). */
  get viewWorktree$(): Observable<{ agent: string; path?: string }> {
    return this._viewWorktree.asObservable();
  }

  /**
   * Mostra un documento dalla copia di lavoro di un agente, in sola lettura. Senza `path` è il documento
   * aperto adesso; con `path` è un file dell'agente, anche uno che nel progetto non esiste ancora.
   */
  viewWorktree(agentName: string, path?: string): void {
    this._viewWorktree.next({ agent: agentName, path });
  }

  /** Elenco dei worktree degli agenti del progetto aperto (agente → path). */
  getAgentWorktrees(connectionId: string): Observable<AgentWorktreeList> {
    return this.http
      .get<AgentWorktreeList>(`../api/MdExplorerWorktree/list?connectionId=${connectionId}`)
      .pipe(map(r => ({ worktrees: r?.worktrees ?? [], rounds: r?.rounds ?? [] })));
  }

  get selectedDirectoryFromNewDirectory(): Observable<MdFile> {
    return this._selectedDirectoryFromNewDirectory.asObservable();
  }


  // breadcrumb
  get navigationArray(): MdFile[] {
    return this._navigationArray;
  }

  set navigationArray(mdFile: MdFile[]) {
    this._navigationArray = mdFile;
  }

  moveMdFile(mdFile: MdFile, pathDestination: string) {
    const url = '../api/mdfiles/MoveMdFile';
    return this.http.post<any>(url, {
      sourceRelativePath: mdFile.relativePath,
      sourceFileName: mdFile.name,
      destinationPath: pathDestination
    });
  }

  /**
   * L'esito di uno spostamento o di una rinomina in un avviso solo (il secondo coprirebbe il primo): il messaggio, l'elenco
   * dei workflow aggiornato, i file di assets che il sistema non ha lasciato spostare.
   */
  noticeMoved(message: string | null, res: any): void {
    const t = this.injector.get(TranslateService);
    const docs: string[] = res?.workflowDocs ?? [];
    const blocked: string[] = res?.assetsNotMoved ?? [];
    const notes = [
      docs.length ? t.instant('DELETE_MARKDOWN.WORKFLOW_MOVED', { docs: docs.join(', ') }) : null,
      blocked.length ? t.instant('MD_TREE.ASSETS_NOT_MOVED', { files: blocked.join(', ') }) : null,
    ].filter(x => !!x);
    const text = [message, ...notes].filter(x => !!x).join(' — ');
    if (text) this.injector.get(MatSnackBar).open(text, 'OK', { duration: blocked.length ? 15000 : notes.length ? 8000 : 3000 });
  }

  /**
   * Rinomina un documento: il servizio lo tratta come uno spostamento nella stessa cartella, quindi i link verso di lui
   * si ricalcolano. `newName` con o senza `.md`.
   */
  renameMdFile(mdFile: MdFile, newName: string) {
    return this.http.post<RenamedDocument>('../api/mdfiles/RenameMdFile', {
      sourcePath: mdFile.relativePath,
      newName,
      level: mdFile.level ?? 0,
    });
  }

  /**
   * Più documenti scelti nell'albero (Ctrl/Shift) portati insieme in una cartella: il servizio controlla tutto
   * l'elenco prima e, con un nome già presente o ripetuto, non sposta niente.
   */
  moveMdFiles(mdFiles: MdFile[], pathDestination: string) {
    return this.http.post<{ message: string; moved: { from: string; to: string }[]; skipped: string[] }>('../api/mdfiles/MoveMdFiles', {
      sourceRelativePaths: mdFiles.map(f => f.relativePath),
      destinationPath: pathDestination,
    });
  }

  openInheritingTemplateWord(InheringTemplate: string) {
    const url = '../api/mdFiles/openinheritingtemplateWord';
    return this.http.post<any>(url, { templateName: InheringTemplate });
  }

  opencustomwordtemplate(mdFile: MdFile) {
    const url = '../api/mdFiles/opencustomwordtemplate';
    return this.http.post<any>(url, mdFile);
  }

  setDocumentSettings(documentDescriptor: IDocumentSettings , mdFile:MdFile) {
    const url = '../api/mdFiles/setdocumentsettings';
    return this.http.post<any>(url, { documentDescriptor, mdFile });
  }

  getDocumentSettings(mdFile: MdFile): Observable<IDocumentSettings> {
    const url = '../api/mdFiles/getdocumentsettings';
    var params = new HttpParams().set('fullPath', mdFile.fullPath)
    return this.http.get<IDocumentSettings>(url, { params });
  }


  // This function adds a new file,
  // looking for the right position in the
  // folder hierarchy.
  // It assumes that all structures are complete,
  // and the only thing to add is the file itself.
  addNewFile(data: MdFile[]) {
    // searching directories    
    const currentItem = data[0];
    
    // Assicuriamoci che le proprietà di indicizzazione siano preservate
    if (currentItem.type === 'mdFile' || currentItem.type === 'mdFileTimer') {
      // Preserva le proprietà esistenti o imposta i default
      currentItem.isIndexed = currentItem.isIndexed ?? true; // Default true per nuovi file
      currentItem.indexingStatus = currentItem.indexingStatus ?? 'completed';
    }
    
    const currentFolder = this.dataStore.mdFiles.find(item => item.fullPath == currentItem.fullPath);

    if (currentFolder) {
      this.recursiveSearchFolder(data, 0, currentFolder);
    } else {
      // The file is in the root
      const dummyItem = this.dataStore.mdFiles.pop();
      this.dataStore.mdFiles.push(currentItem, dummyItem); // Simplified push operation
      this._mdFiles.next([...this.dataStore.mdFiles]);
    }
  }


  // This function adds new directories
  // if one or more on the file path are missing.
  // At the end of the process, it will call the classic addNewFile method.
  addNewDirectoryExtended(folders: MdFile[]) {

    let currentfolder = [];
    folders.forEach((folder, index) => {
      const dataFound: MdFile[] = [];
      this.recursiveSearch(this.dataStore.mdFiles, folder, dataFound);
      currentfolder.push(folder);
      if (dataFound.length === 0) {
        this.addNewDirectory(currentfolder);
      }

    });


  }

  /**
   * Adds a new file to the datastore, creating any missing parent directories.
   * This is the correct method to use when a file is created via FileSystemWatcher
   * and its parent directories may not exist in the tree yet.
   *
   * @param hierarchy Array of nodes: [folder1, folder2, ..., file]
   *                  where folders are ordered from root to deepest, and file is last
   * @returns Subject<void> that emits when the operation is complete and tree is updated
   */
  addNewFileWithDirectories(hierarchy: MdFile[]): Subject<void> {
    console.log('🔧 [addNewFileWithDirectories] INIZIO - hierarchy:', JSON.stringify(hierarchy, null, 2));
    const completed = new Subject<void>();

    if (!hierarchy || hierarchy.length === 0) {
      console.log('⚠️ [addNewFileWithDirectories] hierarchy vuoto, esco');
      setTimeout(() => {
        completed.next();
        completed.complete();
      }, 0);
      return completed;
    }

    // Separate directories from the file (file is the last element with type != 'folder')
    const directories: MdFile[] = [];
    let file: MdFile | null = null;

    for (const node of hierarchy) {
      if (node.type === 'folder') {
        directories.push(node);
      } else {
        file = node;
      }
    }
    console.log('📁 [addNewFileWithDirectories] directories trovate:', directories.length, 'file:', file?.name);

    // Create missing directories in order (from root to deepest)
    // Build the path incrementally as addNewDirectory expects
    const pathSoFar: MdFile[] = [];

    for (const dir of directories) {
      // Check if this directory already exists in the datastore
      const dataFound: MdFile[] = [];
      this.recursiveSearch(this.dataStore.mdFiles, dir, dataFound);
      console.log('🔍 [addNewFileWithDirectories] Cerco dir:', dir.name, 'fullPath:', dir.fullPath, '- trovata:', dataFound.length > 0);

      pathSoFar.push(dir);

      if (dataFound.length === 0) {
        // Directory doesn't exist, create it
        // addNewDirectory expects the full path array from root
        console.log('➕ [addNewFileWithDirectories] Creo directory:', dir.name);
        this.addNewDirectory([...pathSoFar]);
      }
    }

    // Now add the file - at this point all parent directories exist
    if (file) {
      // Ensure indexing properties are set
      file.isIndexed = file.isIndexed ?? true;
      file.indexingStatus = file.indexingStatus ?? 'completed';

      // Use the full hierarchy for addNewFile so it can navigate to the correct parent
      console.log('📄 [addNewFileWithDirectories] Aggiungo file:', file.name);
      this.addNewFile(hierarchy);
    }

    // Emit completion after Angular has a chance to process the changes
    // Use setTimeout to ensure change detection has run
    setTimeout(() => {
      completed.next();
      completed.complete();
    }, 50);

    return completed;
  }

  /**
   * Mette nell'albero una cartella appena creata. `data` è il percorso dalla radice del progetto alla cartella nuova,
   * che è l'ULTIMO elemento (così lo danno CreateNewDirectory e i chiamanti di questo servizio).
   *
   * Si passa da addFileToParent, che conosce le righe compattate («docs / progetti»): la compattazione riscrive il
   * dataStore (il nodo `docs` prende i figli di `progetti`, che non esiste più come nodo), quindi cercare il percorso
   * per fullPath, come si faceva prima del 30/11/2026, non trovava `progetti`, ci metteva un doppione e la cartella
   * nuova non compariva mai. addFileToParent spezza la catena se serve ed è idempotente.
   */
  addNewDirectory(data: MdFile[]) {
    if (!data?.length) return;
    const newFolder = data[data.length - 1];
    newFolder.type = 'folder';
    newFolder.expandable = true;
    newFolder.childrens = newFolder.childrens ?? [];

    const parentFullPath = data.length > 1 ? data[data.length - 2].fullPath : this.treeRootPath();
    if (!this.addFileToParent(newFolder, parentFullPath)) {
      // Non succede finché il server manda percorsi del progetto aperto: se succede, si vede nel log invece di sparire.
      console.error(`[addNewDirectory] cartella '${newFolder.fullPath}' non inserita: '${parentFullPath}' non è nell'albero`);
    }
  }

  /** La cartella del progetto aperto, senza separatore finale; null se nessun progetto è aperto. */
  private projectRootPath(): string | null {
    const { ProjectsService } = require('./projects.service');
    const path: string = this.injector.get(ProjectsService).currentProjects$.getValue()?.path;
    return path ? path.replace(/[\/\\]$/, '') : null;
  }

  recursiveSearchFolder(data: MdFile[], i: number, parentFolder: MdFile) {
    
    const currentItem = data[i + 1];
    if (!currentItem) return; // Guard clause
    
    // Assicuriamoci che le proprietà di indicizzazione siano preservate
    if (currentItem.type === 'mdFile' || currentItem.type === 'mdFileTimer') {
      currentItem.isIndexed = currentItem.isIndexed ?? true;
      currentItem.indexingStatus = currentItem.indexingStatus ?? 'completed';
    }
    
    const currentFolder = parentFolder.childrens.find(folder => folder.fullPath == currentItem.fullPath);

    if (currentFolder) {
      this.recursiveSearchFolder(data, i + 1, currentFolder);
    } else {
      parentFolder.childrens.push(currentItem); // Directly use currentItem
      this._mdFiles.next([...this.dataStore.mdFiles]);
    }
  }

  getShallowStructure(): Observable<MdFile[]> {
    return this.http.get<MdFile[]>('../api/mdfiles/GetShallowStructure');
  }

  /**
   * Loads the DIRECT children (files of any extension + direct subfolders) of a folder that the
   * default shallow structure hides. Non-recursive: subfolders come back unexplored, each with
   * its own hasExtraContent so they can be revealed incrementally. Backs the folder "eye" action.
   */
  loadFolderExtraContent(folderRelativePath: string): Observable<MdFile[]> {
    return this.http.get<MdFile[]>('../api/mdfiles/GetFolderExtraContent',
      { params: { path: folderRelativePath } });
  }

  // Epoch counter for loadAll: every call invalidates the previous one. Without
  // it, two overlapping reloads (e.g. git pull + branch switch in quick
  // succession) raced and whichever HTTP response landed LAST won — possibly
  // the older one, leaving a stale tree. The last REQUEST must win.
  private _loadAllEpoch = 0;

  /** Quello che l'albero non ha potuto mostrare (cartelle program ignorate o assenti), detto dal server al caricamento. */
  public readonly treeNotices$ = new Subject<string[]>();

  /** Una riga compattata è stata spezzata: le chiavi di espansione (fullPath) prima e dopo. */
  public readonly compactChainBroken$ = new Subject<{ rowKey: string; headKey: string; tailKey: string }>();

  loadAll(callback: (data: any, objectThis: any) => any, objectThis: any) {
    const epoch = ++this._loadAllEpoch;
    console.warn(`🔄 [loadAll] epoch ${epoch} started at:`, new Date().toISOString());
    // Pre-fetch catalog + installed apps for update checks
    this.appStoreService.prefetchCatalogAndInstalled();
    OpenPerf.mark('GetShallowStructure chiesta (albero dei file)');
    return this.http.get<MdFile[]>('../api/mdfiles/GetShallowStructure')
      .subscribe(data => {
        OpenPerf.mark('GetShallowStructure: risposta');
        OpenPerf.request('mdfiles/GetShallowStructure');
        if (epoch !== this._loadAllEpoch) {
          // A newer loadAll was issued while this response was in flight:
          // applying it would overwrite fresher data. Discard, with a trace.
          console.warn(`🔄 [loadAll] epoch ${epoch} response DISCARDED (current epoch: ${this._loadAllEpoch})`);
          return;
        }
        // Assicuriamo che tutte le proprietà siano definite fin dall'inizio
        this.initializeIndexingProperties(data);
        // Compatta le cartelle annidate (VS Code-style)
        this.compactFolders(data);
        this.dataStore.mdFiles = data;
        this._mdFiles.next([...this.dataStore.mdFiles]);
        const notices = this.getRootNode()?.treeNotices;
        if (notices?.length) this.treeNotices$.next(notices);
        if (callback != null) {
          callback(data, objectThis);
        }
      },
        error => {
          console.error(`❌ [loadAll] epoch ${epoch} failed to fetch mdfile list:`, error);
        });
  }

  private initializeIndexingProperties(nodes: any[]): void {
    nodes.forEach(node => {
      // Assicura che le proprietà esistano fin dall'inizio
      if (node.type === 'mdFile' || node.type === 'mdFileTimer') {
        node.isIndexed = node.isIndexed ?? false;
        node.indexingStatus = node.indexingStatus ?? 'idle';
      }
      if (node.childrens && node.childrens.length > 0) {
        this.initializeIndexingProperties(node.childrens);
      }
    });
  }

  /**
   * Compatta catene di cartelle con un solo figlio cartella (VS Code-style)
   * Es: src/main/java/com viene mostrato come "src / main / java / com" su una riga
   */
  private compactFolders(nodes: MdFile[]): void {
    nodes.forEach(node => this.compactSingleNode(node));
  }

  /** Una cartella marcata «program» (ambiente di sviluppo) sta sempre su una riga sua: mai dentro una catena compattata. */
  private static isProgram(node: { developmentTags?: string[] } | null | undefined): boolean {
    return !!node?.developmentTags?.includes('program');
  }

  private compactSingleNode(node: MdFile): void {
    if (node.type !== 'folder' || !node.childrens?.length) {
      return;
    }
    // Una cartella program non comincia una catena (la sua riga, l'icona e le voci del grafo restano sue)
    if (MdFileService.isProgram(node)) {
      node.childrens.forEach(child => this.compactSingleNode(child as MdFile));
      return;
    }

    // Raccogli i segmenti della catena
    // Ogni segmento porta il SUO flag hasExtraContent: la riga compattata nasconde i figli dei
    // segmenti intermedi (es. `scripts/` sotto `login.e2e` in `login.e2e / esecuzioni / <data>`),
    // e senza il flag il loro occhio non poteva comparire (bug segnalato il 28/09/2026).
    const segments: CompactSegment[] = [
      { name: node.name, fullPath: node.fullPath, level: node.level, hasExtraContent: node.hasExtraContent, hasToc: node.hasToc, developmentTags: node.developmentTags }
    ];
    let current = node;
    let lastCompactedLevel = node.level;

    // Segui la catena finché c'è esattamente 1 figlio che è una cartella (e non è una cartella program)
    while (current.childrens?.length === 1 && current.childrens[0].type === 'folder' && !MdFileService.isProgram(current.childrens[0])) {
      current = current.childrens[0] as MdFile;
      lastCompactedLevel++;
      segments.push({ name: current.name, fullPath: current.fullPath, level: lastCompactedLevel, hasExtraContent: current.hasExtraContent, hasToc: current.hasToc, developmentTags: current.developmentTags });
    }

    // Se abbiamo compresso almeno 2 livelli
    if (segments.length > 1) {
      node.isCompacted = true;
      node.compactedPath = segments.map(s => s.name).join(' / ');
      node.compactedSegments = segments;
      // I figli diventano quelli dell'ultimo nodo compresso
      node.childrens = current.childrens as MdFile[];
      // La riga compattata rappresenta il segmento FINALE della catena: l'icona
      // TOC e openTocFile() operano sull'ultimo segmento, quindi hasToc deve
      // riflettere quello, non il primo segmento (dove resta congelato).
      node.hasToc = current.hasToc;
      // Idem per l'occhio "reveal contenuto extra": la riga compattata mostra i figli
      // dell'ultimo segmento, e revealFolderExtras() punta a quel segmento. Riflettiamo
      // quindi l'ultimo segmento. I segmenti INTERMEDI hanno il loro flag in compactedSegments:
      // il menù del segmento mostra il loro occhio, e il reveal spezza la catena lì
      // (addFileToParent → breakCompactFolderAt).
      node.hasExtraContent = current.hasExtraContent;
      // Il fullPath del nodo diventa quello dell'ultimo segmento per le operazioni di default
      // Ma manteniamo il path originale per la visualizzazione
    }

    // Processa ricorsivamente i figli (che ora sono i figli dell'ultimo nodo compresso se compattato)
    if (node.childrens?.length) {
      node.childrens.forEach(child => this.compactSingleNode(child as MdFile));
    }
  }

  /**
   * Aggiunge un file direttamente nella cartella parent specificata.
   * Gestisce correttamente le compact folders (VS Code-style).
   * @param file Il nuovo file da aggiungere
   * @param parentFullPath Il fullPath della cartella parent
   * @returns true se il file è stato aggiunto, false se la cartella parent non è stata trovata
   */
  addFileToParent(file: MdFile, parentFullPath: string): boolean {
    // IDEMPOTENZA: se il nodo esiste già (evento duplicato, replay post-storm,
    // race tra handler) si aggiorna in place — MAI un secondo insert. I doppioni
    // nel tree erano una delle cause della corruzione su raffiche di eventi.
    const existing = this.findNodeInDataStore(this.dataStore.mdFiles, file.fullPath);
    if (existing) {
      if (file.type === 'mdFile' || file.type === 'mdFileTimer') {
        existing.isIndexed = file.isIndexed ?? existing.isIndexed;
        existing.indexingStatus = file.indexingStatus ?? existing.indexingStatus;
      }
      console.log(`[addFileToParent] '${file.fullPath}' già nel tree — update in place, nessun insert duplicato`);
      this._mdFiles.next([...this.dataStore.mdFiles]);
      return true;
    }

    // Il parent è un segmento NON finale di una riga compattata (es. `login.e2e` in
    // `login.e2e / esecuzioni / <data>`): la catena si spezza lì PRIMA di cercare. La riga
    // compattata ha il fullPath del primo segmento, quindi findFolderInDataStore la trovava
    // "direttamente" e il file finiva tra i figli dell'ultimo segmento (visto il 28/09/2026
    // con l'occhio su `login.e2e`: `scripts/` compariva sotto `<data>` accanto a report.md).
    const brokenAtParent = this.findCompactIntermediateNode(this.dataStore.mdFiles, parentFullPath)
      ? this.breakCompactFolderAt(this.dataStore.mdFiles, parentFullPath)
      : null;

    // Cerca la cartella parent nel dataStore (incluse compact folders)
    const parentFolder = brokenAtParent ?? this.findFolderInDataStore(this.dataStore.mdFiles, parentFullPath);

    if (parentFolder) {
      // Assicura proprietà di indicizzazione
      if (file.type === 'mdFile' || file.type === 'mdFileTimer') {
        file.isIndexed = file.isIndexed ?? true;
        file.indexingStatus = file.indexingStatus ?? 'completed';
      }
      parentFolder.childrens.push(file);
      this._mdFiles.next([...this.dataStore.mdFiles]);
      return true;
    }

    // Controlla se il file va nella root (parentFullPath coincide con la root del progetto)
    // In questo caso parentFullPath non corrisponde a nessuna cartella perché È la root
    if (this.dataStore.mdFiles.length > 0) {
      // Verifica: se nessuna cartella di primo livello ha un fullPath che inizia con parentFullPath,
      // allora parentFullPath non è una cartella nel tree. Ma se il file ha level === 0,
      // è un file root.
      if (file.level === 0) {
        if (file.type === 'mdFile' || file.type === 'mdFileTimer') {
          file.isIndexed = file.isIndexed ?? true;
          file.indexingStatus = file.indexingStatus ?? 'completed';
        }
        const dummyItem = this.dataStore.mdFiles.pop();
        this.dataStore.mdFiles.push(file, dummyItem);
        this._mdFiles.next([...this.dataStore.mdFiles]);
        return true;
      }
    }

    // Step 3: Try breaking a compact folder chain at the parent path
    const brokenNode = this.breakCompactFolderAt(this.dataStore.mdFiles, parentFullPath);
    if (brokenNode) {
      if (file.type === 'mdFile' || file.type === 'mdFileTimer') {
        file.isIndexed = file.isIndexed ?? true;
        file.indexingStatus = file.indexingStatus ?? 'completed';
      }
      brokenNode.childrens.push(file);
      this._mdFiles.next([...this.dataStore.mdFiles]);
      return true;
    }

    // Step 4: Create missing folder hierarchy and insert there
    const createdParent = this.createMissingFolderHierarchy(parentFullPath);
    if (createdParent) {
      if (file.type === 'mdFile' || file.type === 'mdFileTimer') {
        file.isIndexed = file.isIndexed ?? true;
        file.indexingStatus = file.indexingStatus ?? 'completed';
      }
      createdParent.childrens.push(file);
      this._mdFiles.next([...this.dataStore.mdFiles]);
      return true;
    }

    return false;
  }

  /**
   * Rivela il contenuto "extra" di una cartella (vedi loadFolderExtraContent) dentro l'albero.
   * Ogni nodo iniettato viene marcato isExtra così hideFolderExtras potrà rimuovere ESATTAMENTE
   * quelli, lasciando intatti i figli .md reali della cartella. Marca il parent extraLoaded=true.
   * Idempotente tramite addFileToParent (i .md già presenti non vengono duplicati né marcati extra).
   * @param parentFullPath fullPath ASSOLUTO della cartella (per le compact folder: l'ultimo segmento).
   */
  revealFolderExtras(parentFullPath: string): Observable<MdFile[]> {
    return this.loadFolderExtraContent(parentFullPath).pipe(
      tap(children => {
        const kids = children || [];
        kids.forEach(child => {
          child.isExtra = true;
          if (this.isRootPath(parentFullPath)) this.addRootExtra(child);
          else this.addFileToParent(child, parentFullPath);
        });
        this._mdFiles.next([...this.dataStore.mdFiles]);
      })
    );
  }

  /**
   * Il nodo «emptyroot»: la radice del progetto. Porta il flag dell'occhio del primo livello e gli avvisi
   * dell'albero (treeNotices). La radice non è una cartella del dataStore: i suoi figli sono la lista stessa.
   */
  getRootNode(): MdFile | undefined {
    return this.dataStore.mdFiles?.find(n => n.type === 'emptyroot');
  }

  /**
   * La cartella mostrata ORA dall'albero, senza separatore finale. Dentro la copia di un agente o di un giro è la
   * copia, non il progetto aperto: per questo la dice la risposta del server e non `currentProjects$`.
   */
  private treeRootPath(): string | null {
    const root = this.getRootNode()?.fullPath;
    return root ? root.replace(/[\/\\]$/, '') : this.projectRootPath();
  }

  /**
   * Il percorso appartiene all'albero mostrato ora? Entrando in una copia o uscendone, un evento del disco partito
   * dall'altra cartella può arrivare dopo il cambio: applicarlo farebbe comparire le sue cartelle una seconda volta,
   * sotto `.worktrees/`. Le copie stanno dentro il progetto, quindi vanno escluse per nome.
   */
  isInShownTree(fullPath: string): boolean {
    const root = this.treeRootPath();
    if (!root || !fullPath) return false;
    const norm = (p: string) => p.toLowerCase().replace(/\//g, '\\');
    const prefix = norm(root) + '\\';
    const path = norm(fullPath);
    return path.startsWith(prefix) && path.substring(prefix.length).split('\\')[0] !== '.worktrees';
  }

  private isRootPath(folderFullPath: string): boolean {
    const root = this.getRootNode();
    return !!root?.fullPath && !!folderFullPath && root.fullPath.toLowerCase() === folderFullPath.toLowerCase();
  }

  /** Un nodo rivelato della radice: al primo livello, prima di «emptyroot»; se c'è già, resta quello. */
  private addRootExtra(child: MdFile): void {
    if (this.findNodeInDataStore(this.dataStore.mdFiles, child.fullPath)) return;
    const at = this.dataStore.mdFiles.findIndex(n => n.type === 'emptyroot');
    this.dataStore.mdFiles.splice(at < 0 ? this.dataStore.mdFiles.length : at, 0, child);
  }

  /**
   * Nasconde di nuovo il contenuto extra rivelato: rimuove i soli figli diretti marcati isExtra
   * (portandosi via l'eventuale sottoalbero rivelato sotto di essi).
   * I figli .md reali non sono mai isExtra → restano.
   */
  /**
   * Aggiorna il contenuto extra GIÀ rivelato di una cartella dopo un cambiamento sul disco
   * (evento folderContentChanged): aggiunge i file nuovi e toglie i nodi extra che non ci sono
   * più. I figli .md reali non sono mai isExtra → restano. Prima del 28/09/2026 un occhio aperto
   * non vedeva i file scritti dopo (screenshot e script di un lancio e2e).
   */
  refreshFolderExtras(parentFullPath: string): Observable<MdFile[]> {
    return this.loadFolderExtraContent(parentFullPath).pipe(
      tap(children => {
        const kids = children || [];
        const present = new Set(kids.map(c => (c.fullPath || '').toLowerCase()));
        const keep = (c: MdFile) => !c.isExtra || present.has((c.fullPath || '').toLowerCase());
        if (this.isRootPath(parentFullPath)) {
          this.dataStore.mdFiles = this.dataStore.mdFiles.filter(keep);
        } else {
          const parent = this.findFolderInDataStore(this.dataStore.mdFiles, parentFullPath);
          if (parent?.childrens) {
            parent.childrens = parent.childrens.filter(c => keep(c as MdFile)) as MdFile[];
          }
        }
        kids.forEach(child => {
          child.isExtra = true;
          if (this.isRootPath(parentFullPath)) this.addRootExtra(child);
          else this.addFileToParent(child, parentFullPath);
        });
        this._mdFiles.next([...this.dataStore.mdFiles]);
      })
    );
  }

  /**
   * Imposta il flag "ha contenuto per l'occhio" della cartella, anche quando è un segmento di una
   * riga compattata (intermedio: il flag del segmento; ultimo: anche quello della riga).
   * Restituisce false se la cartella non è nel tree (mai caricata): nulla da aggiornare.
   */
  setFolderExtraContent(folderFullPath: string, hasExtraContent: boolean, hasRevealableContent: boolean): boolean {
    if (this.isRootPath(folderFullPath)) {
      this.getRootNode()!.hasExtraContent = hasExtraContent;
      return true;
    }
    const holder = this.findExtraFlagHolder(this.dataStore.mdFiles, folderFullPath);
    if (!holder) return false;
    // Una cartella rivelata (verde) non mostra niente di suo: per lei conta tutto, markdown compresi
    // (la regola del server per le cartelle rivelate). Per le cartelle del tree, solo ciò che è nascosto.
    if (!holder.segment && holder.node.isExtra) hasExtraContent = hasRevealableContent;
    if (holder.segment) holder.segment.hasExtraContent = hasExtraContent;
    if (holder.isRowFlag) holder.node.hasExtraContent = hasExtraContent;
    return true;
  }

  /** Il flag "ha contenuto per l'occhio" della cartella come lo conosce il tree ORA; undefined se non c'è. */
  getFolderExtraContent(folderFullPath: string): boolean | undefined {
    if (this.isRootPath(folderFullPath)) return !!this.getRootNode()!.hasExtraContent;
    const holder = this.findExtraFlagHolder(this.dataStore.mdFiles, folderFullPath);
    if (!holder) return undefined;
    return holder.segment ? !!holder.segment.hasExtraContent : !!holder.node.hasExtraContent;
  }

  private findExtraFlagHolder(nodes: MdFile[], folderFullPath: string):
      { node: MdFile; segment?: CompactSegment; isRowFlag: boolean } | null {
    if (!nodes || !folderFullPath) return null;
    const target = folderFullPath.toLowerCase();
    for (const node of nodes) {
      if (node.type !== 'folder') continue;
      if (node.isCompacted && node.compactedSegments?.length) {
        const i = node.compactedSegments.findIndex(s => s.fullPath.toLowerCase() === target);
        if (i >= 0) {
          return { node, segment: node.compactedSegments[i], isRowFlag: i === node.compactedSegments.length - 1 };
        }
      } else if (node.fullPath?.toLowerCase() === target) {
        return { node, isRowFlag: true };
      }
      const found = this.findExtraFlagHolder(node.childrens as MdFile[], folderFullPath);
      if (found) return found;
    }
    return null;
  }

  hideFolderExtras(parentFullPath: string): void {
    if (this.isRootPath(parentFullPath)) {
      this.dataStore.mdFiles = this.dataStore.mdFiles.filter(c => !c.isExtra);
      this._mdFiles.next([...this.dataStore.mdFiles]);
      return;
    }
    const parent = this.findFolderInDataStore(this.dataStore.mdFiles, parentFullPath);
    if (!parent || !parent.childrens) {
      return;
    }
    parent.childrens = parent.childrens.filter(c => !(c as MdFile).isExtra) as MdFile[];
    this._mdFiles.next([...this.dataStore.mdFiles]);
  }

  /**
   * True quando la cartella ha attualmente dei figli "extra" rivelati (marcati isExtra).
   * Stato DERIVATO dal contenuto reale dell'albero: il menù contestuale lo usa per decidere
   * fra "mostra" e "nascondi" senza dipendere da un flag mutato/propagato (che si disallineava).
   */
  hasRevealedExtras(folderFullPath: string): boolean {
    if (this.isRootPath(folderFullPath)) return this.dataStore.mdFiles.some(c => c.isExtra);
    const parent = this.findFolderInDataStore(this.dataStore.mdFiles, folderFullPath);
    return !!parent?.childrens?.some(c => (c as MdFile).isExtra);
  }

  /**
   * Cerca ricorsivamente un nodo (di QUALSIASI tipo) per fullPath, case-insensitive.
   * Usato per i check di idempotenza prima degli insert.
   */
  private findNodeInDataStore(nodes: MdFile[], targetFullPath: string): MdFile | null {
    if (!nodes || !targetFullPath) return null;
    const target = targetFullPath.toLowerCase();
    for (const node of nodes) {
      if (node.fullPath && node.fullPath.toLowerCase() === target) {
        return node;
      }
      // Qualunque segmento di una riga compattata esiste già nel tree (anche gli intermedi:
      // senza, il reveal di un segmento reinseriva la cartella intermedia come doppione).
      if (node.isCompacted && node.compactedSegments?.some(s => s.fullPath.toLowerCase() === target)) {
        return node;
      }
      if (node.childrens && node.childrens.length > 0) {
        const found = this.findNodeInDataStore(node.childrens as MdFile[], targetFullPath);
        if (found) return found;
      }
    }
    return null;
  }

  /**
   * Cerca ricorsivamente una cartella nel dataStore, gestendo le compact folders.
   * Per le compact folders, controlla se l'ultimo segmento compattato corrisponde
   * al targetFullPath — in quel caso node.childrens è il posto giusto.
   */
  private findFolderInDataStore(nodes: MdFile[], targetFullPath: string): MdFile | null {
    if (!nodes) return null;

    for (const node of nodes) {
      if (node.type !== 'folder') continue;

      // Match diretto sul fullPath del nodo
      if (node.fullPath && node.fullPath.toLowerCase() === targetFullPath.toLowerCase()) {
        return node;
      }

      // Se il nodo è compattato, controlla i segmenti compattati
      if (node.isCompacted && node.compactedSegments) {
        const lastSegment = node.compactedSegments[node.compactedSegments.length - 1];
        if (lastSegment && lastSegment.fullPath.toLowerCase() === targetFullPath.toLowerCase()) {
          // L'ultimo segmento compattato corrisponde: node.childrens punta ai figli
          // della cartella più profonda nella catena compattata
          return node;
        }
        // Controlla anche i segmenti intermedi (non l'ultimo)
        // Se il target corrisponde a un segmento intermedio, la cartella è stata assorbita
        // e non esiste come nodo separato nel tree
        for (let i = 0; i < node.compactedSegments.length - 1; i++) {
          if (node.compactedSegments[i].fullPath.toLowerCase() === targetFullPath.toLowerCase()) {
            // Il target è un segmento intermedio della compattazione
            // Non possiamo inserire qui direttamente, ritorna null per usare il fallback
            return null;
          }
        }
      }

      // Ricerca ricorsiva nei figli
      if (node.childrens && node.childrens.length > 0) {
        const found = this.findFolderInDataStore(node.childrens as MdFile[], targetFullPath);
        if (found) return found;
      }
    }

    return null;
  }

  /**
   * Trova un nodo compattato che contiene targetFullPath come segmento intermedio.
   * Restituisce il nodo compattato e l'indice del segmento, oppure null.
   */
  private findCompactIntermediateNode(
    nodes: MdFile[],
    targetFullPath: string
  ): { compactNode: MdFile; segmentIndex: number } | null {
    if (!nodes) return null;
    const target = targetFullPath.toLowerCase();

    for (const node of nodes) {
      if (node.type !== 'folder') continue;

      if (node.isCompacted && node.compactedSegments) {
        // Check intermediate segments (all except the last one)
        for (let i = 0; i < node.compactedSegments.length - 1; i++) {
          if (node.compactedSegments[i].fullPath.toLowerCase() === target) {
            return { compactNode: node, segmentIndex: i };
          }
        }
      }

      // Recurse into children
      if (node.childrens && node.childrens.length > 0) {
        const found = this.findCompactIntermediateNode(node.childrens as MdFile[], targetFullPath);
        if (found) return found;
      }
    }

    return null;
  }

  /**
   * Spezza una compact folder chain al segmento che corrisponde a splitPath.
   * Esempio: `a / b / c` spezzato a `b` → nodo diventa `a / b` (head), figlio diventa `c` (tail).
   * Restituisce il nodo head (il cui childrens è il punto di inserimento).
   */
  private breakCompactFolderAt(nodes: MdFile[], splitPath: string): MdFile | null {
    const result = this.findCompactIntermediateNode(nodes, splitPath);
    if (!result) return null;

    const { compactNode, segmentIndex } = result;
    // Chiave di espansione della riga PRIMA della spaccatura (il treeControl espande per fullPath).
    const rowKey = compactNode.fullPath;
    const segments = compactNode.compactedSegments!;

    // Tail segments: from segmentIndex+1 to end
    const tailSegments = segments.slice(segmentIndex + 1);

    // Create tail node with original children
    const tailFirstSeg = tailSegments[0];
    const tailNode = new MdFile(tailFirstSeg.name, tailFirstSeg.fullPath, tailFirstSeg.level, true);
    tailNode.type = 'folder';
    tailNode.fullPath = tailFirstSeg.fullPath;
    tailNode.relativePath = tailFirstSeg.fullPath; // will be relative, but consistent with tree
    tailNode.childrens = compactNode.childrens as MdFile[];
    tailNode.isLoading = false;
    tailNode.index = 0;

    // La coda mostra i figli dell'ultimo segmento: il suo occhio è quello dell'ultimo segmento.
    tailNode.hasExtraContent = segments[segments.length - 1].hasExtraContent ?? compactNode.hasExtraContent;
    tailNode.hasToc = segments[segments.length - 1].hasToc ?? compactNode.hasToc;
    // La riga della coda è il suo primo segmento: i tag sono i suoi (come per ogni riga compattata)
    tailNode.developmentTags = tailFirstSeg.developmentTags;

    if (tailSegments.length > 1) {
      tailNode.isCompacted = true;
      tailNode.compactedSegments = tailSegments;
      const lastTailSeg = tailSegments[tailSegments.length - 1];
      tailNode.compactedPath = tailSegments.map(s => s.name).join(' / ');
      tailNode.fullPath = lastTailSeg.fullPath;
    } else {
      tailNode.isCompacted = false;
      tailNode.compactedSegments = undefined;
      tailNode.compactedPath = undefined;
    }

    // Update head (the original node) — segments 0..segmentIndex
    const headSegments = segments.slice(0, segmentIndex + 1);
    const lastHeadSeg = headSegments[headSegments.length - 1];

    if (headSegments.length > 1) {
      compactNode.isCompacted = true;
      compactNode.compactedSegments = headSegments;
      compactNode.compactedPath = headSegments.map(s => s.name).join(' / ');
    } else {
      compactNode.isCompacted = false;
      compactNode.compactedSegments = undefined;
      compactNode.compactedPath = undefined;
      compactNode.name = headSegments[0].name;
    }
    compactNode.fullPath = lastHeadSeg.fullPath;
    // La testa ora mostra i figli del segmento dove si è spezzata: occhio e TOC sono i suoi.
    compactNode.hasExtraContent = lastHeadSeg.hasExtraContent;
    compactNode.hasToc = !!lastHeadSeg.hasToc;

    // Head's children become just the tail node (new files will be pushed alongside)
    compactNode.childrens = [tailNode];

    // Testa e coda hanno fullPath nuovi: se la riga era aperta, il tree deve aprire anche loro,
    // altrimenti la riga si chiude e i suoi file spariscono (visto il 28/09/2026 quando un lancio
    // e2e creava una nuova cartella di esecuzione sotto `login.e2e / esecuzioni / <data>`).
    this.compactChainBroken$.next({ rowKey, headKey: compactNode.fullPath, tailKey: tailNode.fullPath });

    return compactNode;
  }

  /**
   * Crea la gerarchia di cartelle mancanti tra la root del progetto e parentDirPath.
   * Restituisce il nodo della cartella più profonda creata (il punto di inserimento), oppure null.
   */
  private createMissingFolderHierarchy(parentDirPath: string): MdFile | null {
    // La radice è quella dell'albero mostrato: dentro una copia non è la cartella del progetto
    const projectRoot = this.treeRootPath();
    if (!projectRoot) return null;

    // Normalize paths for comparison
    const normParent = parentDirPath.toLowerCase().replace(/\//g, '\\');
    const normRoot = projectRoot.toLowerCase().replace(/\//g, '\\');

    if (normParent !== normRoot && !normParent.startsWith(normRoot + '\\')) return null;

    // Walk UP from parentDirPath toward projectRoot, collecting missing folder paths
    const missingPaths: string[] = [];
    let currentPath = parentDirPath;

    while (currentPath.toLowerCase().replace(/\//g, '\\') !== normRoot) {
      // Check if this path exists in the tree
      const existingNode = this.findFolderInDataStore(this.dataStore.mdFiles, currentPath);
      if (existingNode) break;

      // Check if this path is an intermediate compact segment
      const compactResult = this.findCompactIntermediateNode(this.dataStore.mdFiles, currentPath);
      if (compactResult) {
        // Break the compact chain and use the result as the anchor
        this.breakCompactFolderAt(this.dataStore.mdFiles, currentPath);
        // After breaking, the folder should now be findable
        const brokenNode = this.findFolderInDataStore(this.dataStore.mdFiles, currentPath);
        if (brokenNode) break;
      }

      missingPaths.push(currentPath);
      // Move up one level
      const sep = Math.max(currentPath.lastIndexOf('\\'), currentPath.lastIndexOf('/'));
      if (sep <= 0) break;
      currentPath = currentPath.substring(0, sep);
    }

    if (missingPaths.length === 0) return null;

    // Find the anchor parent (the existing node we stopped at)
    let anchorParent: MdFile | null = null;
    if (currentPath.toLowerCase().replace(/\//g, '\\') === normRoot) {
      // Insert at root level — anchorParent stays null
    } else {
      anchorParent = this.findFolderInDataStore(this.dataStore.mdFiles, currentPath);
    }

    // Walk DOWN creating missing folders (missingPaths is deepest-first, reverse it)
    missingPaths.reverse();
    let lastCreated: MdFile | null = null;

    for (const folderPath of missingPaths) {
      // IDEMPOTENZA: ricontrolla prima di OGNI insert — un evento concorrente
      // (es. folderCreated arrivato tra il walk-up e questo punto) può aver già
      // creato la cartella. Inserire senza ricontrollo produceva nodi duplicati.
      const alreadyThere = this.findFolderInDataStore(this.dataStore.mdFiles, folderPath);
      if (alreadyThere) {
        anchorParent = alreadyThere;
        lastCreated = alreadyThere;
        continue;
      }

      const folderName = folderPath.substring(Math.max(folderPath.lastIndexOf('\\'), folderPath.lastIndexOf('/')) + 1);
      // Calculate level relative to project root
      const relativeParts = folderPath.substring(projectRoot.length + 1).split(/[\\\/]/);
      const level = relativeParts.length - 1;

      const newFolder = new MdFile(folderName, folderPath, level, true);
      newFolder.type = 'folder';
      newFolder.fullPath = folderPath;
      newFolder.relativePath = folderPath.substring(projectRoot.length + 1);
      newFolder.childrens = [];
      newFolder.isLoading = false;
      newFolder.index = 0;
      newFolder.isIndexed = true;
      newFolder.indexingStatus = 'completed';

      if (anchorParent) {
        anchorParent.childrens.push(newFolder);
      } else {
        // Insert at root level (before the dummy/emptyroot item)
        const dummyItem = this.dataStore.mdFiles[this.dataStore.mdFiles.length - 1];
        if (dummyItem && (dummyItem.type === 'emptyroot' || dummyItem.type === 'dummy')) {
          this.dataStore.mdFiles.splice(this.dataStore.mdFiles.length - 1, 0, newFolder);
        } else {
          this.dataStore.mdFiles.push(newFolder);
        }
      }

      anchorParent = newFolder;
      lastCreated = newFolder;
    }

    if (lastCreated) {
      this._mdFiles.next([...this.dataStore.mdFiles]);
    }

    return lastCreated;
  }

  /**
   * Rinomina una cartella nel dataStore, aggiornando ricorsivamente i path
   * della cartella e di tutti i suoi discendenti.
   * Returns true se il nodo è stato trovato e aggiornato.
   */
  renameFolderInDataStore(oldFullPath: string, newFullPath: string): boolean {
    const node = this.findFolderInDataStore(this.dataStore.mdFiles, oldFullPath);
    if (!node) return false;

    const newName = newFullPath.substring(Math.max(
      newFullPath.lastIndexOf('\\'), newFullPath.lastIndexOf('/')
    ) + 1);

    // Aggiorna il nodo stesso
    node.name = newName;
    this.rewritePaths(node, oldFullPath, newFullPath);

    // Aggiorna compact segments se presenti
    if (node.isCompacted && node.compactedSegments) {
      for (const seg of node.compactedSegments) {
        if (seg.fullPath.toLowerCase().startsWith(oldFullPath.toLowerCase())) {
          seg.fullPath = newFullPath + seg.fullPath.substring(oldFullPath.length);
        }
      }
    }

    // Aggiorna ricorsivamente tutti i discendenti
    this.rewriteChildrenPaths(node.childrens, oldFullPath, newFullPath);

    this._mdFiles.next([...this.dataStore.mdFiles]);
    return true;
  }

  private rewritePaths(node: any, oldPrefix: string, newPrefix: string): void {
    if (node.fullPath && node.fullPath.toLowerCase().startsWith(oldPrefix.toLowerCase())) {
      node.fullPath = newPrefix + node.fullPath.substring(oldPrefix.length);
    }
    if (node.path && node.path.toLowerCase().startsWith(oldPrefix.toLowerCase())) {
      node.path = newPrefix + node.path.substring(oldPrefix.length);
    }
    if (node.relativePath && node.relativePath.toLowerCase().startsWith(oldPrefix.toLowerCase())) {
      node.relativePath = newPrefix + node.relativePath.substring(oldPrefix.length);
    }
  }

  private rewriteChildrenPaths(children: any[], oldPrefix: string, newPrefix: string): void {
    if (!children) return;
    for (const child of children) {
      this.rewritePaths(child, oldPrefix, newPrefix);
      // Aggiorna il name solo se è una cartella il cui path è cambiato direttamente
      // (i file figli non cambiano nome, solo il path)
      if (child.isCompacted && child.compactedSegments) {
        for (const seg of child.compactedSegments) {
          if (seg.fullPath.toLowerCase().startsWith(oldPrefix.toLowerCase())) {
            seg.fullPath = newPrefix + seg.fullPath.substring(oldPrefix.length);
          }
        }
      }
      if (child.childrens) {
        this.rewriteChildrenPaths(child.childrens, oldPrefix, newPrefix);
      }
    }
  }

  updateFileIndexStatus(path: string, isIndexed: boolean): void {
    // Ricostruisce completamente l'array invece di modificare gli oggetti esistenti
    const updateNodeInArray = (nodes: any[]): any[] => {
      return nodes.map(node => {
        if (node.fullPath === path) {
          // Crea un nuovo oggetto invece di modificare quello esistente
          return {
            ...node,
            isIndexed: isIndexed,
            indexingStatus: isIndexed ? 'completed' : 'idle'
          };
        }
        
        if (node.childrens && node.childrens.length > 0) {
          return {
            ...node,
            childrens: updateNodeInArray(node.childrens)
          };
        }
        
        return node;
      });
    };

    // Ricostruisce completamente l'array
    this.dataStore.mdFiles = updateNodeInArray(this.dataStore.mdFiles);
    
    // Emette il nuovo array
    this._mdFiles.next([...this.dataStore.mdFiles]);
  }

  // Forza aggiornamento stato indicizzazione per file rinominati Rule #1
  forceFileAsIndexed(filePath: string): void {
    this.updateFileIndexStatus(filePath, true);
    
    setTimeout(() => {
      this.mdServerMessages.triggerRule1ForceUpdate(filePath);
    }, 100);
  }


  loadDynFolders(path: string, level: number) {
    const url = '../api/mdfiles/GetDynFoldersDocument';
    var params = new HttpParams().set('path', path).set('level', String(level));

    return this.http.get<MdFile[]>(url, { params })
      .subscribe(data => {
        if (this.dataStore.mdDynFolderDocument.length > 0) {          
          //var test = this.dataStore.mdDynFolderDocument.find(_ => _.path == path);
          //test.children = data;
        } else {
          this.dataStore.mdDynFolderDocument = data;
        }
        this._mdDynFolderDocument.next(Object.assign({}, this.dataStore).mdDynFolderDocument);
      },
        error => {
          console.log("failed to fetch mdfile list");
        });
  }

  loadDocumentFolder(path: string, level: number, typeOfSelection:string): Observable<MdFile[]> {
    let url = '../api/mdfiles/GetDynFoldersDocument';
        
    if (typeOfSelection==="FoldersAndFiles") {
      url = '../api/mdfiles/GetDynFoldersAndFilesDocument';
    }
    console.log(url);
    var params = new HttpParams().set('path', path).set('level', String(level));
    return this.http.get<MdFile[]>(url, { params });
  }



  loadPublishNodes(path: string, level: number): Observable<MdFile[]> {
    const url = '../api/mdPublishNodes';
    var params = new HttpParams().set('path', path).set('level', String(level));
    return this.http.get<MdFile[]>(url, { params });
  }


  GetHtml(path: string) { //, currentFile: MdFile
    const url = '../api/mdexplorer/' + path;
    return this.http.get(url, { responseType: 'text' })//, currentFile      
  }

  getLandingPage() {
    const url = '../api/mdfiles/GetLandingPage';
    return this.http.get<MdFile>(url);
  }

  SetLandingPage(file: MdFile) {
    const url = '../api/mdfiles/SetLandingPage';
    return this.http.post<MdFile>(url, file);
  }

  /**
   * I tag di una cartella sono cambiati (dopo SetDevelopmentTags): si scrivono sul nodo vero dell'albero o sul suo
   * segmento, e una cartella appena marcata «program» che sta dentro una riga compattata esce dalla catena — la catena
   * si spezza prima e dopo di lei — così la sua riga mostra l'icona e le voci del grafo del codice.
   */
  applyDevelopmentTags(folderFullPath: string, tags: string[]): void {
    const target = (folderFullPath || '').toLowerCase();
    let chain = this.findCompactChain(this.dataStore.mdFiles, target);
    if (chain) { chain.compactNode.compactedSegments![chain.index].developmentTags = tags; }
    if (tags.includes('program') && chain && chain.compactNode.compactedSegments!.length > 1) {
      // prima: spezza subito sopra (la cartella diventa la testa della coda)
      if (chain.index > 0) {
        this.breakCompactFolderAt(this.dataStore.mdFiles, chain.compactNode.compactedSegments![chain.index - 1].fullPath);
        chain = this.findCompactChain(this.dataStore.mdFiles, target);
      }
      // poi: spezza subito sotto, se dopo di lei la catena continua
      if (chain && chain.index === 0 && chain.compactNode.compactedSegments!.length > 1) {
        this.breakCompactFolderAt(this.dataStore.mdFiles, chain.compactNode.compactedSegments![0].fullPath);
      }
    }
    const node = this.findFolderByFullPath(this.dataStore.mdFiles, target);
    if (node) {
      node.developmentTags = tags;
      // Una cartella rivelata (verde) marcata program diventa dell'albero: chiudere l'occhio di sopra non la toglie
      // più, come al prossimo caricamento (ProgramFolders del server).
      if (tags.includes('program')) node.isExtra = false;
    }
    this._mdFiles.next([...this.dataStore.mdFiles]);
  }

  /** La riga compattata che contiene la cartella (anche come primo o ultimo segmento) e la sua posizione nella catena. */
  private findCompactChain(nodes: MdFile[], target: string): { compactNode: MdFile; index: number } | null {
    for (const node of nodes ?? []) {
      if (node.type !== 'folder') { continue; }
      const index = node.isCompacted ? (node.compactedSegments ?? []).findIndex(s => s.fullPath.toLowerCase() === target) : -1;
      if (index >= 0) { return { compactNode: node, index }; }
      const inChildren = this.findCompactChain(node.childrens as MdFile[], target);
      if (inChildren) { return inChildren; }
    }
    return null;
  }

  /** La riga (non compattata, o compattata che comincia da lì) della cartella. */
  private findFolderByFullPath(nodes: MdFile[], target: string): MdFile | null {
    for (const node of nodes ?? []) {
      if (node.type !== 'folder') { continue; }
      if (!node.isCompacted && (node.fullPath || '').toLowerCase() === target) { return node; }
      if (node.isCompacted && node.compactedSegments?.[0]?.fullPath.toLowerCase() === target) { return node; }
      const inChildren = this.findFolderByFullPath(node.childrens as MdFile[], target);
      if (inChildren) { return inChildren; }
    }
    return null;
  }

  setDevelopmentTags(folder: MdFile, projectRoot: string, tags: string[]) {
    const url = '../api/mdfiles/SetDevelopmentTags';
    return this.http.post(url, {
      folderPath: folder.fullPath,
      projectRoot: projectRoot,
      tags: tags
    });
  }

  openFolderOnFileExplorer(file: MdFile) {
    console.log('[MdFileService] openFolderOnFileExplorer() called');
    console.log('[MdFileService] file:', file);
    console.log('[MdFileService] file.fullPath:', file.fullPath);
    
    const url = '../api/mdfiles/OpenFolderOnFileExplorer';
    console.log('[MdFileService] POST to:', url);
    
    return this.http.post<MdFile>(url, file).pipe(
      tap(response => {
        console.log('[MdFileService] Response received:', response);
      }),
      catchError(error => {
        console.error('[MdFileService] Error in openFolderOnFileExplorer:', error);
        throw error;
      })
    );
  }

  deleteFile(file: MdFile) {
    const url = '../api/mdfiles/DeleteFile';
    return this.http.post<MdFile>(url, file);
      

      //this._mdFiles.next(Object.assign({}, this.dataStore).mdFiles);
    
  }

  //Minimum information to set
  // 1. fullPath:ex: "C:\Users\Carlo\Documents\2-personale\sviluppo\MdExplorer\UnitTestMdExplorer\RockSolidEdition\using-chatGPT\eargaer.md"
  // 2. level: not important

  recursiveDeleteFileFromDataStore(fileToFind: MdFile) {
    
    const dataFound: MdFile[] = [];
    this.recursiveSearch(this.dataStore.mdFiles, fileToFind, dataFound);

    if (dataFound.length === 1) {
      const dataIndex = this.dataStore.mdFiles.indexOf(dataFound[0]);
      if (dataIndex > -1) {
        this.dataStore.mdFiles.splice(dataIndex, 1);
      }
    } if (dataFound.length > 1) {
      //let cursor = this.dataStore.mdFiles;
      let currentFolder: MdFile[] = this.dataStore.mdFiles;
      for (var i = dataFound.length -1 ; i >0 ; i--) {
        currentFolder = currentFolder[currentFolder.indexOf(dataFound[i])].childrens;
      }
      currentFolder.splice(currentFolder.indexOf(dataFound[0]), 1);
    }
    this._mdFiles.next([...this.dataStore.mdFiles]);

  }

  recursiveSearchForShowData(fileToFind):MdFile[] {
    let dataFound: MdFile[] = [];
    this.recursiveSearch(this.dataStore.mdFiles, fileToFind, dataFound);
    return dataFound;
  }


  CreateNewDirectoryEx(path: string, directoryName: string, directoryLevel: number) {
    const url = '../api/mdfiles/CreateNewDirectoryEx';
    var newData = {
      directoryPath: path,
      directoryName: directoryName,
      directoryLevel: directoryLevel,
    }
    return this.http.post<MdFile>(url, newData);
  }


  CreateNewDirectory(path: string, directoryName: string, directoryLevel: number) {
    const url = '../api/mdfiles/CreateNewDirectory';
    var newData = {
      directoryPath: path,
      directoryName: directoryName,
      directoryLevel: directoryLevel,
    }
    return this.http.post<MdFile[]>(url, newData);
  }

  pasteFromClipboard(node: any) {
    const url = '../api/mdfiles/pasteFromClipboard';
    console.log('[MdFileService] pasteFromClipboard called with:', node);
    console.log('[MdFileService] Making POST request to:', url);
    return this.http.post<any>(url, node);
  }

  /**
   * Save an annotated screenshot with marker descriptions.
   * @param formData FormData containing OriginalImage, AnnotatedImage, DocumentPath, ImageName, DescriptionsJson, ConnectionId
   */
  saveAnnotatedScreenshot(formData: FormData) {
    const url = '../api/mdfiles/SaveAnnotatedScreenshot';
    console.log('[MdFileService] saveAnnotatedScreenshot called');
    return this.http.post<{
      success: boolean;
      originalImagePath?: string;
      annotatedImagePath?: string;
      insertedMarkdown?: string;
      errorMessage?: string;
    }>(url, formData);
  }

  addExistingFileToMDEProject(node: MdFile, path: String, options?: { asBulletList?: boolean; isFirst?: boolean }) {
    const url = '../api/mdfiles/addExistingFileToMDEProject';
    // copiedFullPath: la copia dentro il progetto, da passare alla conversione in markdown.
    return this.http.post<{ message: string; copiedFullPath: string }>(url, {
      mdFile: node,
      fullPath: path,
      asBulletList: options?.asBulletList ?? false,
      isFirst: options?.isFirst ?? true
    });
  }

  getTextFromClipboard() {
    const url = '../api/mdfiles/getTextFromClipboard';
    return this.http.get<any>(url)    
  }

  


  cloneTimerDocument(node: MdFile) {
    const url = '../api/mdfiles/CloneTimerMd';
    return this.http.post<MdFile[]>(url, node);
  }

  CreateNewMd(path: string, title: string, directoryLevel: number, documentTypeId: number, documentType: string) {
    const url = '../api/mdfiles/CreateNewMd';
    var newData = {
      directoryPath: path,
      title: title,
      directoryLevel: directoryLevel,
      documentTypeId: documentTypeId,
      documentType: documentType
    }
    return this.http.post<MdFile[]>(url, newData);
  }


  //fileFoundMd: boolean = false;


  /**
   * Funzione di sostituzione di un nodo, con un altro
   * @param oldFile
   * @param newFile
   */
  changeDataStoreMdFiles(oldFile: MdFile, newFile: MdFile) {
    var returnFound = this.searchMdFileIntoDataStore(this.dataStore.mdFiles, oldFile);
    var leaf = returnFound[0];
    
    if (!leaf) {
      console.error('❌ [Service] File non trovato nel datastore:', oldFile.name);
      return;
    }
    
    // Aggiorna le proprietà del file
    leaf.name = newFile.name;
    leaf.fullPath = newFile.fullPath;
    leaf.path = newFile.path;
    leaf.relativePath = newFile.relativePath;
    
    // Per file rinominati via Rule #1, forza come indicizzato
    leaf.isIndexed = true;
    leaf.indexingStatus = 'completed';
    
    // Forza nuova referenza per triggerare OnPush change detection
    this._mdFiles.next([...this.dataStore.mdFiles]);
    this._serverSelectedMdFile.next([...returnFound]);
    
    // Notifica il tree component per aggiornare il Set di tracking
    this.mdServerMessages.triggerRule1ForceUpdate(leaf.fullPath);
  }

  // Termine da cercare dentro il documento appena l'iframe lo carica.
  // Settato dalla search-box (click su un risultato "Content"), consumato
  // da main-content nel load handler dell'iframe (one-shot).
  private pendingDocumentSearchTerm: string | null = null;

  setPendingDocumentSearch(term: string): void {
    this.pendingDocumentSearchTerm = term;
  }

  consumePendingDocumentSearch(): string | null {
    const term = this.pendingDocumentSearchTerm;
    this.pendingDocumentSearchTerm = null;
    return term;
  }

  setSelectedMdFileFromSideNav(selectedFile: MdFile) {
    console.log('[MdFileService] setSelectedMdFileFromSideNav called with:', selectedFile);
    console.log('[MdFileService] _selectedMdFileFromSideNav value before:', this._selectedMdFileFromSideNav.value);
    console.log('[MdFileService] _selectedMdFileFromSideNav has observers:', this._selectedMdFileFromSideNav.observers?.length || 0);
    this._selectedMdFileFromSideNav.next(selectedFile);
    console.log('[MdFileService] _selectedMdFileFromSideNav value after:', this._selectedMdFileFromSideNav.value);
  }

  setSelectedDirectoryFromNewDirectory(selectedDirectory: MdFile) {
    this._selectedDirectoryFromNewDirectory.next(selectedDirectory);
  }
   
  setSelectedMdFileFromToolbar(selectedFile: MdFile) {
    let returnFound = this.searchMdFileIntoDataStore(this.dataStore.mdFiles, selectedFile);
    this._selectedMdFileFromToolbar.next(returnFound);
  }

  setSelectedMdFileFromServer(selectedFile: MdFile) {    
    var returnFound = this.searchMdFileIntoDataStore(this.dataStore.mdFiles, selectedFile);
    this._serverSelectedMdFile.next(returnFound);
  }

  setSelectionMdFile(selectedFile: MdFile[]) {
    this._serverSelectedMdFile.next(selectedFile);
  }


  getMdFileFromDataStore(selectedFile: MdFile): MdFile {
    var returnFound = this.searchMdFileIntoDataStore(this.dataStore.mdFiles, selectedFile);
    return returnFound[0];
  }

  searchMdFileIntoDataStore(arrayMd: MdFile[], FileToFind: MdFile): MdFile[] {
    //this.fileFoundMd = false;
    var arrayFound: MdFile[] = [];
    this.recursiveSearch(arrayMd, FileToFind, arrayFound);
    return arrayFound;
  }


  recursiveSearch(arrayMd: MdFile[], fileToFind: MdFile, arrayFound: MdFile[]): boolean {
    if (arrayMd.length === 0) {
      return false;
    }    
    const thatFile = arrayMd.find(item => item.fullPath.toLowerCase() === fileToFind.fullPath.toLowerCase());

    if (!thatFile) {
      return arrayMd.some(item => {
        const found = this.recursiveSearch(item.childrens, fileToFind, arrayFound);
        if (found) {
          arrayFound.push(item);
        }
        return found;
      });
    } else {
      arrayFound.push(thatFile);
      return true;
    }
  }

  // New methods for file explorer functionality
  getSpecialFolders(): Observable<SpecialFolder[]> {
    const url = '../api/mdfiles/GetSpecialFolders';
    return this.http.get<SpecialFolder[]>(url);
  }

  /** Le cartelle preferite. Ogni chiamata risponde con l'elenco intero aggiornato. */
  getFavoriteFolders(): Observable<FavoriteFolder[]> {
    return this.http.get<FavoriteFolder[]>('../api/favorite-folders');
  }

  addFavoriteFolder(path: string): Observable<FavoriteFolder[]> {
    return this.http.post<FavoriteFolder[]>('../api/favorite-folders/add', { path });
  }

  removeFavoriteFolder(path: string): Observable<FavoriteFolder[]> {
    return this.http.post<FavoriteFolder[]>('../api/favorite-folders/remove', { path });
  }

  getDrives(): Observable<Drive[]> {
    const url = '../api/mdfiles/GetDrives';
    return this.http.get<Drive[]>(url);
  }

  getNetworkShares(): Observable<any[]> {
    const url = '../api/mdfiles/GetNetworkShares';
    return this.http.get<any[]>(url);
  }


}

export interface INewFileCreated {
  newName: string;
  newPath: string;
  newLevel: number;
  expandable: boolean;
  relativePath: boolean;
}
