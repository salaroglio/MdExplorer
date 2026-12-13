import { Injectable, Injector } from '@angular/core';
import { HttpClient, HttpParams } from '@angular/common/http';
import { MdProject } from '../models/md-project';
import { Participant, GitAuthor, CurrentGitUser } from '../models/participant';
import { BehaviorSubject, EMPTY, Observable, Subject } from 'rxjs';
import { catchError, finalize, tap } from 'rxjs/operators';
import { Router } from '@angular/router';
import { TranslateService } from '@ngx-translate/core';
import { MatLegacySnackBar as MatSnackBar } from '@angular/material/legacy-snack-bar';
import { ProjectOpeningGate } from '../../shared/project-opening-gate';
import { ProjectCreateConfigOptions } from '../../projects/dialogs/project-create-config/project-create-config.model';
import { CompatibilityMode } from '../../models/compatibility-mode.model';
import { versionInfo } from '../../../environments/version';
import { OpenPerf } from '../../shared/open-perf';

interface ProjectOpenedResponse {
  success: boolean;
  roomId?: string;
  oderId?: string;
  projectUsersCount?: number;
  error?: string;
}

/** Che cosa serve per creare un progetto da un template. */
export interface TemplateCreation {
  path: string;
  templateUrl: string;
  language: string;
  example?: boolean;
  /** Il repository vuoto del gruppo; assente = un origin locale accanto alla cartella. */
  originUrl?: string;
  /** I metodi da unire dopo il primo template, nell'ordine (P2). */
  methods?: string[];
  /** Gli indirizzi, fra il primo template e i metodi, di cui si vuole anche la teoria (MC5). */
  theory?: string[];
  /** La città degli agenti di MDE, e la sua documentazione (C5 della città come funzione). */
  agentCity?: boolean;
  agentCityGuide?: boolean;
  /** Il motore, quando non c'è una base che lo dichiara (P5: un progetto che parte da un metodo). */
  harness?: string;
}

/** Il progetto creato da un template. */
export interface TemplateCreated {
  path: string;
  id: string;
  title: string;
  version: string;
  origin: string;
  /** Che cosa MDE ha scritto nei file comuni, e ciò che resta da fare (per esempio workflow fermi). */
  notes?: string[];
}

@Injectable({
  providedIn: 'root'
})
export class ProjectsService {

  private _mdProjects: BehaviorSubject<MdProject[]>;
  currentProjects$: BehaviorSubject<MdProject> = new BehaviorSubject<MdProject>(null);

  // RAG enabled status for current project
  ragEnabled$ = new BehaviorSubject<boolean>(false);

  // Copilot CLI auto-select state for the freshly opened project.
  // Emits the tuple from SetFolderProject response: { autoSelect, available, defaultModel }.
  // Consumers (ai-chat.component) decide whether to silently connect to Copilot CLI
  // or to disable the chat with a "not installed" banner.
  copilotCliAutoConfig$ = new BehaviorSubject<{ autoSelect: boolean; available: boolean; defaultModel: string | null } | null>(null);

  // Stessa cosa per Claude Code. Sono due flussi separati ma il backend garantisce che
  // ne arrivi acceso al massimo UNO: la precedenza (quando entrambi i flag sono attivi
  // vince Claude Code) è decisa là, in un punto solo, non contesa qui fra due
  // sottoscrizioni che scriverebbero a turno sullo stesso stato della chat.
  claudeCodeAutoConfig$ = new BehaviorSubject<{ autoSelect: boolean; available: boolean; defaultModel: string | null } | null>(null);

  /**
   * Terza gemella, per opencode. `available` qui è la sola presenza del CLI nel PATH: il
   * server vero nasce al primo messaggio della chat, e accenderlo solo per rispondere
   * «c'è» sarebbe un processo a vuoto.
   */
  openCodeAutoConfig$ = new BehaviorSubject<{ autoSelect: boolean; available: boolean; defaultModel: string | null } | null>(null);

  /**
   * Quarta gemella, per Codex (sprint 2026-11-28-Motore-Codex). Come opencode: `available` è la presenza del CLI
   * nel PATH, il `codex app-server` nasce al primo messaggio; `defaultModel` null = il predefinito dell'account.
   */
  codexAutoConfig$ = new BehaviorSubject<{ autoSelect: boolean; available: boolean; defaultModel: string | null } | null>(null);

  // Emette PRIMA che il progetto cambi (per mostrare skeleton loader)
  private projectChangingSubject = new Subject<void>();
  projectChanging$ = this.projectChangingSubject.asObservable();

  // Track current project's chat room info for cleanup
  private currentRoomId: string | null = null;
  private currentOderId: string | null = null;

  // Retry handle for the Copilot CLI availability re-check (see emitCopilotCliAutoConfig).
  private copilotCliRetryTimer: any = null;

  // Idem per Claude Code (vedi emitClaudeCodeAutoConfig).
  private claudeCodeRetryTimer: any = null;

  get mdProjects() {
    return this._mdProjects.asObservable();
  }

  constructor(
    private http: HttpClient,
    private injector: Injector,
    private openingGate: ProjectOpeningGate
  ) {
    this.dataStore = { mdProjects: [] };
    this._mdProjects = new BehaviorSubject<MdProject[]>([]);
  }

  private dataStore: {

    mdProjects: MdProject[]
  }

  fetchProjects() {
    const url = '../api/MdProjects/GetProjects';
    this.http.get<MdProject[]>(url)
      .subscribe(data => {
        this.dataStore.mdProjects = data;
        this._mdProjects.next(Object.assign({}, this.dataStore).mdProjects);
      }, error => {
        console.log(error);
      });
  }

  async SetSideNavWidth(mdProject: MdProject) {
    const url = '../api/MdProjects/SetSideNavWidth';
    await this.http.post<any>(url, mdProject).toPromise();
  }

  /**
   * L'ambiente agentico con cui aprire UN percorso preciso, alla prossima apertura fatta da
   * setNewFolderProject. Lo imposta il tour di Mark dopo il probe del computer, prima di clonare
   * il progetto demo: la finestra di clone apre il progetto con setNewFolderProject e non sa
   * niente di ambienti.
   * Legato al percorso e consumato una volta sola: se il clone del demo fallisce, la scelta non
   * finisce sul prossimo progetto che l'utente apre.
   * Sprint: docs-internal/Sprints/2026-10-02-Demo-Ambiente-Agentico-Rilevato.md.
   */
  private pendingHarness: { path: string; harness: string } | null = null;

  setHarnessForPath(path: string, harness: string): void {
    this.pendingHarness = { path: ProjectsService.comparablePath(path), harness: harness };
  }

  /**
   * Crea un progetto nuovo da un template (docs-internal/Sprints/2026-10-17-Template-Di-Progetto.md, P1) e non lo apre:
   * lo apre chi chiama, con setNewFolderProject. `originUrl` vuoto = un origin locale accanto alla cartella.
   * Un problema arriva come errore con il messaggio del servizio.
   */
  async createFromTemplate(request: TemplateCreation): Promise<TemplateCreated> {
    try {
      return await this.http.post<TemplateCreated>('../api/MdProjects/CreateFromTemplate',
        { ...request, mdeVersion: versionInfo.version }).toPromise();
    } catch (err: any) {
      throw new Error(err?.error?.error || err?.message || String(err));
    }
  }

  private static comparablePath(path: string): string {
    return (path || '').replace(/\\/g, '/').replace(/\/+$/, '').toLowerCase();
  }

  /** L'ambiente in attesa per questo percorso, tolto dall'attesa in ogni caso. */
  private takeHarnessFor(path: string): string | null {
    const pending = this.pendingHarness;
    this.pendingHarness = null;
    return pending && pending.path === ProjectsService.comparablePath(path) ? pending.harness : null;
  }

  setNewFolderProject(path: string):void {
    OpenPerf.mark('setNewFolderProject: projectChanging (subscriber sincroni)');
    this.projectChangingSubject.next(); // Notifica cambio progetto in corso
    OpenPerf.mark('setNewFolderProject: notifyProjectClosed');

    // Close previous project if any
    this.notifyProjectClosed();

    // Come nella creazione di un progetto: quando la richiesta porta un ambiente, il servizio lo
    // scrive nel .development.yml e installa skill, istruzioni e server MCP per quello.
    const request: { path: string; harness?: string } = { path: path };
    const harness = this.takeHarnessFor(path);
    if (harness) {
      request.harness = harness;
    }

    OpenPerf.mark('POST SetFolderProject chiesta ad Angular');
    this.postSetFolderProject(request).subscribe(async response => {
      OpenPerf.mark('POST SetFolderProject: risposta');
      OpenPerf.request('MdProjects/SetFolderProject');
      this.currentProjects$.next(response);

      // Update window title for Electron taskbar preview
      this.updateWindowTitle(response.name);

      // Register project open for chat presence tracking
      this.notifyProjectOpened(path);

      // Refresh RAG enabled status
      this.refreshRagStatus();

      // Apply PlantUML dark-mode preference for this project
      this.applyPlantUmlKeepOriginalClass(path);

      // Emit Copilot CLI auto-select hint for ai-chat to consume
      this.emitCopilotCliAutoConfig(response);
      this.emitClaudeCodeAutoConfig(response);
      this.emitOpenCodeAutoConfig(response);
      this.emitCodexAutoConfig(response);

      // Update compatibility mode from response
      if (response.compatibilityMode) {
        const mode = response.compatibilityMode === 'github' ? CompatibilityMode.GitHub :
                     response.compatibilityMode === 'commonmark' ? CompatibilityMode.CommonMark :
                     CompatibilityMode.MdExplorer;
        console.log('Setting compatibility mode from project open response:', mode);

        // Get CompatibilityModeService using dynamic import to avoid circular dependency
        const { CompatibilityModeService } = await import('../../services/compatibility-mode.service');
        const compatibilityService = this.injector.get(CompatibilityModeService);
        compatibilityService.updateMode(mode);
      }
    });

  }

  /**
   * La richiesta che apre il progetto, con il cancello chiuso finché non risponde: la pagina del progetto si apre
   * al click e le sue richieste /api aspettano nell'interceptor (vedi ProjectOpeningGate). Il cancello si riapre
   * PRIMA che il chiamante riceva la risposta, e in ogni caso alla fine, anche su errore.
   */
  private postSetFolderProject(request: { path: string; [key: string]: any }): Observable<any> {
    this.openingGate.close();
    return this.http.post<any>('../api/MdProjects/SetFolderProject', request, ProjectOpeningGate.openingRequest()).pipe(
      tap(() => this.openingGate.open()),
      catchError(err => {
        this.openingGate.open();
        this.projectOpenFailed(request.path, err);
        return EMPTY;
      }),
      finalize(() => this.openingGate.open())
    );
  }

  /** La pagina del progetto è già aperta (vuota): si torna alla lista e si dice perché. */
  private projectOpenFailed(path: string, err: any): void {
    const reason = err?.error?.error || err?.error?.message || err?.message || String(err);
    console.error('[Projects] SetFolderProject fallita per', path, err);
    const translate = this.injector.get(TranslateService);
    this.injector.get(MatSnackBar).open(
      translate.instant('PROJECTS.OPEN_FAILED', { path, reason }), 'OK', { duration: 12000 });
    // Come l'uscita dal progetto (sidenav.openProject): senza, la lista rivedrebbe il progetto di prima in
    // currentProjects$ e rinavigherebbe subito alla sua pagina.
    this.currentProjects$.next(null);
    this.injector.get(Router).navigate(['/projects']);
  }

  createProjectWithConfig(config: ProjectCreateConfigOptions): void {
    this.projectChangingSubject.next(); // Notifica cambio progetto in corso

    // Close previous project if any
    this.notifyProjectClosed();

    const request = {
      path: config.projectPath,
      initializeGit: config.initializeGit,
      // Solo alla creazione, e non da template: il template porta i suoi documenti nella forma che ha.
      okf: !config.template && !!config.okf,
      // La scelta dell'harness viaggia SOLO alla creazione. Alla riapertura non si manda:
      // decide il progetto, che se la porta scritta in .development.yml.
      harness: config.harness
    };

    this.postSetFolderProject(request).subscribe(async response => {
      this.currentProjects$.next(response);

      // Update window title for Electron taskbar preview
      this.updateWindowTitle(response.name);

      // Register project open for chat presence tracking
      this.notifyProjectOpened(config.projectPath);

      // Refresh RAG enabled status
      this.refreshRagStatus();

      // Apply PlantUML dark-mode preference for this project
      this.applyPlantUmlKeepOriginalClass(config.projectPath);

      // Emit Copilot CLI auto-select hint for ai-chat to consume
      this.emitCopilotCliAutoConfig(response);
      this.emitClaudeCodeAutoConfig(response);
      this.emitOpenCodeAutoConfig(response);
      this.emitCodexAutoConfig(response);

      // Update compatibility mode from response
      if (response.compatibilityMode) {
        const mode = response.compatibilityMode === 'github' ? CompatibilityMode.GitHub :
                     response.compatibilityMode === 'commonmark' ? CompatibilityMode.CommonMark :
                     CompatibilityMode.MdExplorer;
        console.log('Setting compatibility mode from project create response:', mode);

        // Get CompatibilityModeService using dynamic import to avoid circular dependency
        const { CompatibilityModeService } = await import('../../services/compatibility-mode.service');
        const compatibilityService = this.injector.get(CompatibilityModeService);
        compatibilityService.updateMode(mode);
      }
    }, error => {
      console.error('Error creating project with config:', error);
    });
  }

  //setNewFolderProject(path: string, callback: (data: any, objectThis: any) => any, objectThis: any) {
  //  const url = '../api/MdProjects/SetFolderProject';
  //  this.http.post<any>(url, { path: path }).subscribe(data => {
  //    callback(data, objectThis);
  //  });
  //}

  deleteProject(project: any, callback: (data: any, objectThis: any) => any, objectThis: any) {
    const url = '../api/MdProjects/DeleteProject';
    this.http.post<any>(url, project).subscribe(data => {
      callback(data, objectThis);
    });
  }

  updateProject(payload: { id: string; name: string; description?: string }): Observable<MdProject> {
    const url = '../api/MdProjects/UpdateProject';
    return this.http.post<MdProject>(url, payload);
  }

  setProjectIcon(id: string, pngBase64: string): Observable<{ hasCustomIcon: boolean; iconUpdatedAt: string | null }> {
    const url = '../api/MdProjects/SetProjectIcon';
    return this.http.post<{ hasCustomIcon: boolean; iconUpdatedAt: string | null }>(url, { id, pngBase64 });
  }

  removeProjectIcon(id: string): Observable<{ hasCustomIcon: boolean; iconUpdatedAt: string | null }> {
    const url = '../api/MdProjects/RemoveProjectIcon';
    return this.http.post<{ hasCustomIcon: boolean; iconUpdatedAt: string | null }>(url, { id });
  }

  /**
   * Builds the URL for the project icon PNG. The updatedAt timestamp is appended
   * as a query string to bust the browser cache after the user re-saves the icon.
   */
  getProjectIconUrl(id: string, updatedAt?: string | null): string {
    const v = updatedAt ? encodeURIComponent(updatedAt) : Date.now().toString();
    return `../api/MdProjects/ProjectIcon?id=${encodeURIComponent(id)}&v=${v}`;
  }

  getParticipants(projectPath: string): Observable<Participant[]> {
    const params = new HttpParams().set('path', projectPath);
    return this.http.get<Participant[]>('../api/MdProjects/GetParticipants', { params });
  }

  saveParticipants(projectPath: string, participants: Participant[]): Observable<Participant[]> {
    const params = new HttpParams().set('path', projectPath);
    return this.http.put<Participant[]>('../api/MdProjects/Participants', participants, { params });
  }

  getGitAuthors(projectPath: string): Observable<GitAuthor[]> {
    const params = new HttpParams().set('path', projectPath);
    return this.http.get<GitAuthor[]>('../api/MdProjects/GitAuthors', { params });
  }

  getCurrentGitUser(projectPath: string | null): Observable<CurrentGitUser> {
    let params = new HttpParams();
    if (projectPath) {
      params = params.set('path', projectPath);
    }
    return this.http.get<CurrentGitUser>('../api/MdProjects/CurrentGitUser', { params });
  }

  /**
   * Closes the current project and deallocates backend resources (FileSystemWatcher, database contexts).
   * Should be called when navigating back to the projects list.
   */
  closeCurrentProject(): Observable<any> {
    // Notify chat system that project is being closed
    this.notifyProjectClosed();
    // Reset window title
    this.updateWindowTitle(null);
    // Reset PlantUML dark-mode override (scoped to the closing project)
    document.body.classList.remove('plantuml-keep-original');
    return this.http.post<any>('../api/MdProjects/CloseProject', {});
  }

  /**
   * Re-registers the current project with the backend after a SignalR reconnection.
   * This is necessary because when the SignalR connection is lost, the backend
   * cleans up FileSystemWatcher and DatabaseContext for the old ConnectionId.
   * After reconnection with a new ConnectionId, we need to re-register.
   */
  reregisterCurrentProject(): void {
    const currentProject = this.currentProjects$.getValue();
    if (currentProject && currentProject.path) {
      console.log('[ProjectsService] Re-registering project after SignalR reconnection:', currentProject.path);

      this.http.post<any>('../api/MdProjects/SetFolderProject', { path: currentProject.path }).subscribe(
        response => {
          console.log('[ProjectsService] Project re-registered successfully');
          // Update the project in case any settings changed
          this.currentProjects$.next(response);
          // Update window title
          this.updateWindowTitle(response.name);
          // Re-apply PlantUML dark-mode preference
          this.applyPlantUmlKeepOriginalClass(currentProject.path);
        },
        error => {
          console.error('[ProjectsService] Failed to re-register project:', error);
        }
      );
    } else {
      console.log('[ProjectsService] No current project to re-register');
    }
  }

  /**
   * Emits Copilot CLI auto-select configuration from the SetFolderProject response
   * so that ai-chat can decide whether to silently connect or disable the chat.
   *
   * When the backend's availability cache is cold, SetFolderProject returns
   * available=false provisionally and warms the probe in background (~1s).
   * To recover from that race we schedule a short re-check against the
   * dedicated availability endpoint and re-emit the updated value if Copilot
   * turns out to be installed.
   */
  private emitCopilotCliAutoConfig(response: any): void {
    // Cancel any pending re-check from a previous project switch.
    if (this.copilotCliRetryTimer) {
      clearTimeout(this.copilotCliRetryTimer);
      this.copilotCliRetryTimer = null;
    }

    if (response == null) return;
    if (typeof response.copilotCliAutoSelect !== 'boolean') {
      this.copilotCliAutoConfig$.next(null);
      return;
    }

    const autoSelect = response.copilotCliAutoSelect === true;
    const available = response.copilotCliAvailable === true;
    const defaultModel = response.copilotCliDefaultModel ?? null;

    this.copilotCliAutoConfig$.next({ autoSelect, available, defaultModel });

    // If auto-select is on but the backend reported unavailable, it might just
    // be that the probe cache was cold. Re-check once after the background
    // warm-up has had time to finish.
    if (autoSelect && !available) {
      this.copilotCliRetryTimer = setTimeout(() => {
        this.copilotCliRetryTimer = null;
        this.http.get<{ configured: boolean }>('../api/CopilotCli/configured').subscribe({
          next: r => {
            if (r?.configured === true) {
              this.copilotCliAutoConfig$.next({ autoSelect: true, available: true, defaultModel });
            }
          },
          error: () => { /* silent — leave provisional unavailable state */ }
        });
      }, 2000);
    }
  }

  /**
   * Gemella di emitCopilotCliAutoConfig per Claude Code.
   *
   * La ri-verifica qui è meno probabile che serva — la disponibilità di Claude Code è una
   * scansione del PATH, non un processo da avviare, quindi non ha una cache fredda da
   * scaldare — ma resta per simmetria e non costa nulla quando la prima risposta è già
   * "disponibile".
   */
  /**
   * Gemella delle due precedenti per opencode, senza la ri-verifica: la disponibilità è una
   * scansione del PATH fatta dal backend, non una cache che si scalda.
   */
  private emitOpenCodeAutoConfig(response: any): void {
    if (response == null) return;
    if (typeof response.openCodeAutoSelect !== 'boolean') {
      this.openCodeAutoConfig$.next(null);
      return;
    }
    this.openCodeAutoConfig$.next({
      autoSelect: response.openCodeAutoSelect === true,
      available: response.openCodeAvailable === true,
      // null = mai scelto: lo decide il server. Non si inventa un nome qui.
      defaultModel: response.openCodeDefaultModel ?? null
    });
  }

  /** Gemella di emitOpenCodeAutoConfig per Codex: la disponibilità è una scansione del PATH del backend. */
  private emitCodexAutoConfig(response: any): void {
    if (response == null) return;
    if (typeof response.codexAutoSelect !== 'boolean') {
      this.codexAutoConfig$.next(null);
      return;
    }
    this.codexAutoConfig$.next({
      autoSelect: response.codexAutoSelect === true,
      available: response.codexAvailable === true,
      // null = mai scelto: vale il predefinito che Codex dichiara per l'account.
      defaultModel: response.codexDefaultModel ?? null
    });
  }

  private emitClaudeCodeAutoConfig(response: any): void {
    if (this.claudeCodeRetryTimer) {
      clearTimeout(this.claudeCodeRetryTimer);
      this.claudeCodeRetryTimer = null;
    }

    if (response == null) return;
    if (typeof response.claudeCodeAutoSelect !== 'boolean') {
      this.claudeCodeAutoConfig$.next(null);
      return;
    }

    const autoSelect = response.claudeCodeAutoSelect === true;
    const available = response.claudeCodeAvailable === true;
    const defaultModel = response.claudeCodeDefaultModel ?? null;

    this.claudeCodeAutoConfig$.next({ autoSelect, available, defaultModel });

    if (autoSelect && !available) {
      this.claudeCodeRetryTimer = setTimeout(() => {
        this.claudeCodeRetryTimer = null;
        this.http.get<{ configured: boolean }>('../api/ClaudeCode/configured').subscribe({
          next: r => {
            if (r?.configured === true) {
              this.claudeCodeAutoConfig$.next({ autoSelect: true, available: true, defaultModel });
            }
          },
          error: () => { /* silenzio — resta lo stato provvisorio "non disponibile" */ }
        });
      }, 2000);
    }
  }

  /**
   * Fetches RAG enabled status for the current project and updates ragEnabled$.
   */
  private refreshRagStatus(): void {
    this.http.get<any>('../api/Rag/status').subscribe(
      response => {
        this.ragEnabled$.next(response.enabled ?? false);
      },
      error => {
        console.warn('[ProjectsService] Failed to fetch RAG status:', error);
        this.ragEnabled$.next(false);
      }
    );
  }

  /**
   * Fetches the PlantUmlKeepOriginalColorsInDarkMode project setting and toggles
   * the body class used by dark-theme.css to suppress the dark-mode invert filter.
   */
  private applyPlantUmlKeepOriginalClass(projectPath: string): void {
    this.http.get<{enabled: boolean}>(
      '../api/ProjectSettings/GetPlantUmlKeepOriginalColorsSetting',
      { params: { projectPath } }
    ).subscribe(
      response => {
        document.body.classList.toggle('plantuml-keep-original', !!response?.enabled);
      },
      error => {
        console.warn('[ProjectsService] Failed to fetch PlantUML keep-original setting:', error);
        document.body.classList.remove('plantuml-keep-original');
      }
    );
  }

  /**
   * Notify the chat system that a project has been opened.
   * This registers the user in the project users count.
   */
  private notifyProjectOpened(projectPath: string): void {
    this.http.post<ProjectOpenedResponse>('../api/GitChat/project-opened', {
      repositoryPath: projectPath
    }).subscribe(
      response => {
        if (response.success) {
          this.currentRoomId = response.roomId || null;
          this.currentOderId = response.oderId || null;
          console.log('[ProjectsService] Project opened registered, roomId:', response.roomId,
            'oderId:', response.oderId, 'users:', response.projectUsersCount);
        } else {
          // Not a git repo or no remote - this is fine, just don't track
          console.log('[ProjectsService] Project opened but not tracking (no git remote):', response.error);
          this.currentRoomId = null;
          this.currentOderId = null;
        }
      },
      error => {
        console.warn('[ProjectsService] Failed to register project open:', error);
        this.currentRoomId = null;
        this.currentOderId = null;
      }
    );
  }

  /**
   * Notify the chat system that a project has been closed.
   * This unregisters the user from the project users count.
   */
  private notifyProjectClosed(): void {
    if (this.currentRoomId && this.currentOderId) {
      this.http.post<any>('../api/GitChat/project-closed', {
        roomId: this.currentRoomId,
        oderId: this.currentOderId
      }).subscribe(
        response => {
          console.log('[ProjectsService] Project closed registered');
        },
        error => {
          console.warn('[ProjectsService] Failed to register project close:', error);
        }
      );

      this.currentRoomId = null;
      this.currentOderId = null;
    }
  }

  /**
   * Updates the Electron window title to show the project name in taskbar preview.
   * Only works when running in Electron.
   */
  private updateWindowTitle(projectName: string | null): void {
    if ((window as any).electronAPI?.setWindowTitle) {
      const title = projectName ? `${projectName} - MdExplorer` : 'MdExplorer';
      (window as any).electronAPI.setWindowTitle(title);
    }
  }

}
