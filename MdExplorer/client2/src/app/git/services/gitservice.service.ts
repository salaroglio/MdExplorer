import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { GenericSetupRemoteRequest, GenericSetupRemoteResponse, KnownAccountsResponse } from '../models/remote-setup.models';
import { Injectable, OnDestroy } from '@angular/core';
import { BehaviorSubject, Observable, from, of, throwError } from 'rxjs';
import { askUntilAnswered, connectionLost, wait } from '../../services/long-job.service';
import { map, catchError } from 'rxjs/operators';
import { IBranch, BranchInfo, CheckoutResult } from '../models/branch';
import { DataToPull } from '../models/DataToPull'
import { CloneInfo } from '../models/cloneRequest';
import { GitlabSetting } from '../models/gitlab-setting';
import { ITag } from '../models/Tag';
import { ResposneClone } from './responses/ResponseClone';
import {
  ModernGitRequest,
  ModernGitResponse,
  ModernPullResponse,
  ModernCommitResponse,
  ModernBranchStatusResponse,
  ModernResponsePull,
  GitCommitInfo,
  GitHistoryRequest,
  GitHistoryResponse,
  RemoteStatus,
  ChangedFilesResponse,
  GitChangedFile,
  DiscardFileResponse
} from '../models/modern-git-models';


/** La connessione è caduta durante il commit: `notDone` = non è mai arrivato al servizio, `unknown` = non si può sapere. */
export class CommitInterruptedError extends Error {
  constructor(public readonly outcome: 'notDone' | 'unknown') { super(outcome); }
}

/** Com'è il repository prima di creare un ramo (sprint 2026-11-25-Nuovo-Ramo-E-Lavoro-All-Agente, A2). */
export interface NewBranchPreview {
  currentBranch: string | null;
  headShort: string | null;
  unpublishedCommits: number;
  carriedFiles: string[];
  hasOrigin: boolean;
  hasSubmodules: boolean;
  /** Why a branch cannot be created now (a merge left half done…); null if it can. */
  blocker: string | null;
  suggestedPrefix: string;
}

export interface NewBranchResult {
  created: boolean;
  branch: string | null;
  published: boolean;
  publishProblem: string | null;
  error: string | null;
  notes: string[];
  carriedFiles: string[];
  /** Con il messaggio di commit (la casella di «Prima di avviare»): il lavoro aperto è registrato nel ramo nuovo. */
  committed?: boolean;
  commitProblem?: string | null;
}

@Injectable({
  providedIn: 'root'
})
export class GITService implements OnDestroy {
  private _Settings: BehaviorSubject<GitlabSetting[]>;
  private gitPollingInterval: any = null;
  private readonly ACTIVE_POLLING_INTERVAL = 60000; // 60 secondi quando attivo
  private readonly INACTIVE_POLLING_INTERVAL = 300000; // 5 minuti quando inattivo
  private currentProjectPath: string = null;
  /**
   * Il polling non tocca la rete finché git non ha una credenziale. Su Windows ogni tentativo senza
   * credenziale apre un login di Git Credential Manager nel browser: se l'utente l'ha chiuso, il
   * polling ne riaprirebbe uno ogni minuto. Si riparte solo da un'azione dell'utente
   * (checkConnection della toolbar: apertura progetto, «riprova», dopo push/pull/collega).
   */
  private remotePollingPaused = false;

  /** Chiamato da un'azione dell'utente: il polling può tornare a chiedere al remoto. */
  resumeRemotePolling(): void {
    this.remotePollingPaused = false;
  }
  
  public currentBranch$: BehaviorSubject<IBranch> = new BehaviorSubject<IBranch>(
    {
      id: "", name: "",
      somethingIsChangedInTheBranch: true,
      howManyFilesAreChanged: 0,            
      fullPath: "",
      howManyCommitAreToPush:0,
    });

  public commmitsToPull$: BehaviorSubject<DataToPull> = new BehaviorSubject<DataToPull>({
    howManyFilesAreToPull: 0,
    howManyCommitAreToPush:0,
    somethingIsToPull: false,
    somethingIsToPush:false,
    connectionIsActive: false,
    whatFilesWillBeChanged: []
  });

  constructor(
    private http: HttpClient
  ) {
    this.initializeSmartPolling();
  }

  /**
   * Set the current project path for modern Git operations
   */
  setProjectPath(path: string): void {
    this.currentProjectPath = path;
    // Trigger immediate poll with new path
    if (path) {
      this.performPoll();
    }
  }

  /**
   * Inizializza il polling intelligente che si adatta alla visibilità della finestra
   */
  private initializeSmartPolling(): void {
    // Polling iniziale immediato
    this.performPoll();
    
    // Avvia polling con intervallo attivo
    this.startPolling(this.ACTIVE_POLLING_INTERVAL);
    
    // Listener per cambio visibilità finestra
    document.addEventListener('visibilitychange', () => {
      this.handleVisibilityChange();
    });
    
    // Listener per focus/blur finestra (backup per browser che non supportano visibilitychange)
    window.addEventListener('focus', () => {
      this.handleWindowFocus();
    });
    
    window.addEventListener('blur', () => {
      this.handleWindowBlur();
    });
    
  }

  /**
   * Perform polling based on current configuration
   * IMPORTANT: Checks remote status first to authenticate, then fetches Git data using cached credentials
   */
  private performPoll(): void {
    if (this.currentProjectPath && this.remotePollingPaused) {
      // Solo i numeri locali: niente processi git verso il remoto, quindi niente login.
      this.modernGetBranchStatus(this.currentProjectPath).subscribe(
        branch => this.currentBranch$.next(branch),
        error => console.error('Error in modern branch status:', error));
      return;
    }
    if (this.currentProjectPath) {
      // Step 1: Check remote status first (authenticates and caches credentials)
      this.checkRemoteStatus(this.currentProjectPath).subscribe(
        remoteStatus => {
          // Credenziale mancante o rifiutata: ogni nuovo tentativo aprirebbe un login. La rete
          // irraggiungibile (VPN spenta) invece NON ferma il polling: deve riprendersi da solo.
          const networkDown = (remoteStatus.authenticationFailureReason || '').startsWith('Cannot connect');
          if (remoteStatus.hasRemote && (remoteStatus.authenticationMissing || (remoteStatus.authenticationFailed && !networkDown))) {
            this.remotePollingPaused = true;
          }
          // Only proceed with Git operations if authentication is successful
          if (remoteStatus.hasRemote && remoteStatus.canAuthenticate) {
            // Step 2: Now fetch Git data (will use cached credentials, no additional auth)
            this.modernGetBranchStatus(this.currentProjectPath).subscribe(
              branch => {
                this.currentBranch$.next(branch);
              },
              error => {
                console.error('Error in modern branch status:', error);
                // Set default empty state on error
                this.currentBranch$.next({
                  id: "", name: "unknown",
                  somethingIsChangedInTheBranch: false,
                  howManyFilesAreChanged: 0,
                  fullPath: this.currentProjectPath,
                  howManyCommitAreToPush: 0
                });
              }
            );

            this.modernGetDataToPull(this.currentProjectPath).subscribe(
              pullData => {
                this.commmitsToPull$.next(pullData);
              },
              error => {
                console.error('Error in modern data to pull:', error);
              }
            );
          } else if (!remoteStatus.hasRemote && remoteStatus.isGitRepository) {
            // No remote configured - still get branch status but skip pull/push data
            this.modernGetBranchStatus(this.currentProjectPath).subscribe(
              branch => {
                this.currentBranch$.next(branch);
              },
              error => {
                console.error('Error in modern branch status:', error);
              }
            );
          } else if (remoteStatus.isGitRepository) {
            // Remote present but not authenticated (auth missing/failed): branch list and
            // history are LOCAL operations, so keep the branch status populated and only
            // skip the remote-dependent pull/push data.
            this.modernGetBranchStatus(this.currentProjectPath).subscribe(
              branch => {
                this.currentBranch$.next(branch);
              },
              error => {
                console.error('Error in modern branch status:', error);
              }
            );
          } else if (!remoteStatus.isGitRepository) {
            // Not a Git repository - emit empty state to clear UI
            console.log('📁 Not a Git repository - clearing Git state');
            this.currentBranch$.next({
              id: "",
              name: "",
              somethingIsChangedInTheBranch: false,
              howManyFilesAreChanged: 0,
              fullPath: this.currentProjectPath,
              howManyCommitAreToPush: 0
            });

            this.commmitsToPull$.next({
              somethingIsToPull: false,
              somethingIsToPush: false,
              howManyFilesAreToPull: 0,
              howManyCommitAreToPush: 0,
              connectionIsActive: false,
              whatFilesWillBeChanged: []
            });
          }
        },
        error => {
          console.error('Error checking remote status in poll:', error);
          // On error, also clear Git state
          this.currentBranch$.next({
            id: "",
            name: "",
            somethingIsChangedInTheBranch: false,
            howManyFilesAreChanged: 0,
            fullPath: this.currentProjectPath,
            howManyCommitAreToPush: 0
          });

          this.commmitsToPull$.next({
            somethingIsToPull: false,
            somethingIsToPush: false,
            howManyFilesAreToPull: 0,
            howManyCommitAreToPush: 0,
            connectionIsActive: false,
            whatFilesWillBeChanged: []
          });
        }
      );
    }
  }

  /**
   * Gestisce il cambio di visibilità della finestra
   */
  private handleVisibilityChange(): void {
    if (document.visibilityState === 'visible') {
      this.handleWindowFocus();
    } else {
      this.handleWindowBlur();
    }
  }

  /**
   * Quando la finestra diventa attiva: polling più frequente
   */
  private handleWindowFocus(): void {
    this.startPolling(this.ACTIVE_POLLING_INTERVAL);
    // Add short delay to avoid race condition with dialog updates (e.g., branch switch)
    setTimeout(() => {
      this.performPoll();
    }, 500);
  }

  /**
   * Quando la finestra diventa inattiva: polling meno frequente
   */
  private handleWindowBlur(): void {
    this.startPolling(this.INACTIVE_POLLING_INTERVAL);
  }

  /**
   * Avvia polling con intervallo specificato
   */
  private startPolling(interval: number): void {
    // Ferma polling esistente
    if (this.gitPollingInterval) {
      clearInterval(this.gitPollingInterval);
    }
    
    // Avvia nuovo polling
    this.gitPollingInterval = setInterval(() => {
      this.performPoll();
    }, interval);
  }

  /**
   * Ferma completamente il polling (per cleanup)
   */
  public stopPolling(): void {
    if (this.gitPollingInterval) {
      clearInterval(this.gitPollingInterval);
      this.gitPollingInterval = null;
    }
  }

  clone(request: CloneInfo): Observable<ResposneClone> {
    const url = '../api/gitfeatures/cloneRepository';
    return this.http.post<ResposneClone>(url, request);
  }


  getBranchList():Observable<IBranch[]> {
    const url = '../api/gitservice/branches';
    return this.http.get<IBranch[]>(url);
  }

  checkoutSelectedBranch(selected: IBranch) {
    const url = '../api/gitservice/branches/feat/checkoutBranch';
    return this.http.post<IBranch>(url, selected);
  }

  getTagList() {
    const url = '../api/gitservice/tags';
    return this.http.get<ITag[]>(url);
  }

  storeGitlabSettings(user: string, password: string, gitlabLink: string) {
    const url = '../api/gitservice/gitlabsettings';
    let setting = new GitlabSetting();    
    return this.http.post<GitlabSetting>(url, setting);
  }

  getGitlabSettings(): Observable<GitlabSetting[]> {
    const url = '../api/gitservice/gitlabsettings';
    return this.http.get<GitlabSetting[]>(url);
  }


  // ===== MODERN GIT METHODS WITH NATIVE AUTHENTICATION =====

  /**
   * Pull using modern Git service with native authentication
   */
  modernPull(projectPath: string): Observable<ModernResponsePull> {
    const request: ModernGitRequest = { ProjectPath: projectPath };
    const url = '../api/ModernGitToolbar/pull';
    
    return this.http.post<ModernPullResponse>(url, request).pipe(
      map(response => this.adaptModernResponseToLegacy(response))
    );
  }

  /**
   * All'apertura di un progetto: MDE confronta nome ed email di git del repository (e dei submodule) con l'account
   * di accesso e li aggiorna se sono diversi. `notices` sono gli avvisi da mostrare, già nella lingua dell'interfaccia.
   */
  accountIdentity(projectPath: string): Observable<{ projectPath: string; notices: string[] }> {
    const url = `../api/ModernGitToolbar/account-identity?projectPath=${encodeURIComponent(projectPath)}`;
    return this.http.post<{ projectPath: string; notices: string[] }>(url, null);
  }

  /**
   * Commit using modern Git service with native authentication
   */
  modernCommit(projectPath: string, commitMessage?: string): Observable<ModernResponsePull> {
    const request: ModernGitRequest = { 
      ProjectPath: projectPath, 
      CommitMessage: commitMessage,
      RequestId: `${Date.now()}-${Math.random().toString(36).slice(2)}`
    };
    const url = '../api/ModernGitToolbar/commit';
    const askedAt = Date.now();
    
    return this.http.post<ModernCommitResponse>(url, request).pipe(
      // connessione caduta: non si rimanda, si chiede al servizio com'è andata (23/12/2026)
      catchError(err => connectionLost(err) ? from(this.commitOutcome(request.RequestId, askedAt)) : throwError(() => err)),
      map(response => ({ ...this.adaptModernResponseToLegacy(response), recovered: !!(response as any).recovered }))
    );
  }

  /** L'esito di un commit la cui risposta è andata persa; se non c'è, un {@link CommitInterruptedError} che dice perché. */
  private async commitOutcome(requestId: string, askedAt: number): Promise<ModernCommitResponse> {
    for (;;) {
      let outcome: { state: 'unknown' | 'running' | 'done'; status: number; result: any; serviceStartedAt: string };
      try {
        outcome = await askUntilAnswered(() => this.http.get<any>('../api/ModernGitToolbar/commit/outcome', { params: { requestId } }));
      } catch (err) {
        if (connectionLost(err)) { throw new CommitInterruptedError('unknown'); }
        throw err;
      }
      if (outcome.state === 'running') { await wait(1500); continue; }
      if (outcome.state === 'done') {
        if (outcome.status < 400) { return { ...outcome.result, recovered: !!outcome.result?.commitHash }; }
        throw new HttpErrorResponse({ status: outcome.status, error: outcome.result });
      }
      // mai arrivato, a meno che il servizio non si sia riavviato dopo il clic: allora non lo sa nemmeno lui
      throw new CommitInterruptedError(new Date(outcome.serviceStartedAt).getTime() > askedAt ? 'unknown' : 'notDone');
    }
  }

  /**
   * Commit and push using modern Git service with native authentication
   */
  modernCommitAndPush(projectPath: string, commitMessage?: string): Observable<ModernResponsePull> {
    const request: ModernGitRequest = { 
      ProjectPath: projectPath, 
      CommitMessage: commitMessage 
    };
    const url = '../api/ModernGitToolbar/commit-and-push';
    
    console.log('[DEBUG] Sending commit request:', JSON.stringify(request, null, 2));
    
    return this.http.post<ModernCommitResponse>(url, request).pipe(
      map(response => this.adaptModernResponseToLegacy(response))
    );
  }

  /**
   * Push using modern Git service with native authentication
   */
  modernPush(projectPath: string): Observable<ModernResponsePull> {
    const request: ModernGitRequest = { ProjectPath: projectPath };
    const url = '../api/ModernGitToolbar/push-v2';

    return this.http.post<ModernGitResponse>(url, request).pipe(
      map(response => this.adaptModernResponseToLegacy(response))
    );
  }

  /**
   * Clone repository using modern Git service with native authentication
   */
  modernClone(request: {
    url: string;
    localPath: string;
    branchName?: string;
    useSavedToken?: boolean;
    username?: string;
    password?: string;
  }): Observable<{ success: boolean; error?: string }> {
    const url = '../api/ModernGit/clone';
    // Convert to PascalCase for C# backend
    const requestBody = {
      Url: request.url,
      LocalPath: request.localPath,
      BranchName: request.branchName || null,
      UseSavedToken: request.useSavedToken !== false, // default to true
      Username: request.username || null,
      Password: request.password || null
    };
    console.log('[GITService.modernClone] Sending to backend:', requestBody);
    return this.http.post<{ success: boolean; error?: string }>(url, requestBody).pipe(
      catchError(error => {
        console.error('[modernClone] Full error:', error);
        // Try to extract validation errors if present
        let errorMessage = 'Clone failed';
        if (error.error) {
          if (typeof error.error === 'string') {
            errorMessage = error.error;
          } else if (error.error.errors) {
            // Validation errors from ModelState
            const validationErrors = [];
            for (const field in error.error.errors) {
              validationErrors.push(`${field}: ${error.error.errors[field].join(', ')}`);
            }
            errorMessage = validationErrors.join('; ');
          } else if (error.error.message) {
            errorMessage = error.error.message;
          } else if (error.error.error) {
            errorMessage = error.error.error;
          }
        }
        return of({ success: false, error: errorMessage });
      })
    );
  }


  /**
   * Get branch status using modern Git service
   */
  modernGetBranchStatus(projectPath: string): Observable<IBranch> {
    const url = `../api/ModernGitToolbar/branch-status?projectPath=${encodeURIComponent(projectPath)}`;
    
    return this.http.get<ModernBranchStatusResponse>(url).pipe(
      map(response => ({
        id: '',
        name: response.name,
        somethingIsChangedInTheBranch: response.somethingIsChangedInTheBranch,
        howManyFilesAreChanged: response.howManyFilesAreChanged,
        howManyCommitAreToPush: response.howManyCommitAreToPush,
        fullPath: response.fullPath
      }))
    );
  }

  /**
   * Get data to pull/push using modern Git service
   */
  modernGetDataToPull(projectPath: string): Observable<DataToPull> {
    const url = `../api/ModernGitToolbar/get-data-to-pull?projectPath=${encodeURIComponent(projectPath)}`;
    
    return this.http.get<DataToPull>(url).pipe(
      catchError(error => {
        console.error('Error in modernGetDataToPull:', error);
        // Return empty data on error
        return of({
          somethingIsToPull: false,
          somethingIsToPush: false,
          howManyFilesAreToPull: 0,
          howManyCommitAreToPush: 0,
          connectionIsActive: false,
          whatFilesWillBeChanged: []
        });
      })
    );
  }

  /**
   * Get commit history for a repository
   */
  getCommitHistory(projectPath: string, maxCommits?: number): Observable<GitCommitInfo[]> {
    const request: GitHistoryRequest = {
      repositoryPath: projectPath,
      maxCommits: maxCommits || 50
    };
    const url = '../api/ModernGit/history';

    return this.http.post<GitHistoryResponse>(url, request).pipe(
      map(response => {
        if (response.success && response.commits) {
          // Convert date strings to Date objects if needed
          return response.commits.map(commit => ({
            ...commit,
            date: typeof commit.date === 'string' ? new Date(commit.date) : commit.date,
            shortHash: commit.hash ? commit.hash.substring(0, 7) : '',
            isMerge: commit.parents && commit.parents.length > 1
          }));
        }
        return [];
      }),
      catchError(error => {
        console.error('Error getting commit history:', error);
        return of([]);
      })
    );
  }

  /**
   * Check if repository has remote configured
   */
  checkRemoteStatus(projectPath: string): Observable<RemoteStatus> {
    const url = `../api/ModernGit/remote-status?repositoryPath=${encodeURIComponent(projectPath)}`;

    return this.http.get<RemoteStatus>(url).pipe(
      catchError(error => {
        console.error('Error checking remote status:', error);
        return of({
          hasRemote: false,
          isGitRepository: false,
          errorMessage: error.message || 'Failed to check remote status',
          canAuthenticate: false
        });
      })
    );
  }

  /**
   * Get the remote URL for a repository (typically origin)
   * Used by Share Project feature to generate shareable URLs
   */
  getRemoteUrl(projectPath: string): Observable<{ hasRemote: boolean; remoteUrl?: string; error?: string }> {
    const url = `../api/ModernGit/remote-url?repositoryPath=${encodeURIComponent(projectPath)}`;

    return this.http.get<{ hasRemote: boolean; remoteUrl?: string; error?: string }>(url).pipe(
      catchError(error => {
        console.error('Error getting remote URL:', error);
        return of({
          hasRemote: false,
          error: error.message || 'Failed to get remote URL'
        });
      })
    );
  }

  /**
   * Validate if a remote Git URL is reachable
   * Used before cloning to verify URL is accessible
   */
  validateRemoteUrl(gitUrl: string): Observable<{ isReachable: boolean; referenceCount?: number; error?: string; isAuthenticationError?: boolean }> {
    const url = `../api/ModernGit/validate-remote-url?url=${encodeURIComponent(gitUrl)}`;

    return this.http.get<{ isReachable: boolean; referenceCount?: number; error?: string; isAuthenticationError?: boolean }>(url).pipe(
      catchError(error => {
        console.error('Error validating remote URL:', error);
        return of({
          isReachable: false,
          error: error.message || 'Failed to validate remote URL'
        });
      })
    );
  }

  /**
   * Initialize a new Git repository
   */
  initRepository(request: any): Observable<any> {
    const url = '../api/ModernGit/init';
    return this.http.post<any>(url, request).pipe(
      catchError(error => {
        console.error('Error initializing Git repository:', error);
        throw error;
      })
    );
  }

  /**
   * Remove a remote from the repository
   */
  removeRemote(projectPath: string, remoteName: string = 'origin'): Observable<any> {
    const url = `../api/ModernGit/remove-remote?repositoryPath=${encodeURIComponent(projectPath)}&remoteName=${encodeURIComponent(remoteName)}`;

    return this.http.delete<any>(url).pipe(
      catchError(error => {
        console.error('Error removing remote:', error);
        return of({
          success: false,
          error: error.error?.error || error.message || 'Failed to remove remote'
        });
      })
    );
  }


  // #region Generic Remote Setup Methods

  /**
   * Parse a remote URL and detect provider
   */
  parseRemoteUrl(url: string): Observable<any> {
    const apiUrl = '../api/ModernGit/parse-remote-url';

    return this.http.post<any>(apiUrl, { url: url }).pipe(
      catchError(error => {
        console.error('Error parsing remote URL:', error);
        return of({
          isValid: false,
          error: error.error?.error || error.message || 'Failed to parse URL'
        });
      })
    );
  }


  /**
   * Gli account che il credential manager di git conosce già per l'host dell'URL (solo GitHub
   * sa elencarli). Un errore di rete = elenco vuoto con il motivo, mai un'eccezione nella maschera.
   */
  knownAccounts(remoteUrl: string): Observable<KnownAccountsResponse> {
    const url = `../api/ModernGit/known-accounts?url=${encodeURIComponent(remoteUrl)}`;
    return this.http.get<KnownAccountsResponse>(url).pipe(
      catchError(error => {
        console.error('Error listing known git accounts:', error);
        return of({ supported: false, accounts: [], reason: error.message || 'Failed to list accounts' } as KnownAccountsResponse);
      })
    );
  }

  /**
   * «Collega a un repository remoto»: solo URL, account per l'host e primo push. `success`
   * è vero solo se il remote è scritto E, se richiesto, il push è passato; `error` è lo
   * stderr di git così com'è.
   */
  setupRemoteGeneric(request: GenericSetupRemoteRequest): Observable<GenericSetupRemoteResponse> {
    const url = '../api/ModernGit/setup-remote-generic';
    return this.http.post<GenericSetupRemoteResponse>(url, request).pipe(
      catchError(error => {
        console.error('Error setting up remote:', error);
        const body = error.error || {};
        return of({
          success: false,
          message: body.message,
          error: body.error || error.message || 'Failed to setup remote',
          remoteUrl: request.remoteUrl,
          pushAttempted: !!body.pushAttempted,
          pushSucceeded: !!body.pushSucceeded,
          durationMs: body.durationMs || 0
        } as GenericSetupRemoteResponse);
      })
    );
  }

  /** L'esito del trasloco delle credenziali dal DB di MdExplorer al credential manager di git. */
  getCredentialMoveReport(): Observable<{ moved: number; failed: number; nothingLeft: boolean; entries: Array<{ source: string; repositoryPath?: string; url?: string; username?: string; moved: boolean; reason?: string }> }> {
    return this.http.get<any>('../api/ModernGit/credential-move').pipe(
      catchError(() => of({ moved: 0, failed: 0, nothingLeft: true, entries: [] }))
    );
  }

  // #endregion







  /**
   * Get list of all branches (local and remote)
   */
  getBranches(projectPath: string, includeRemote: boolean = true): Observable<BranchInfo[]> {
    const url = `../api/ModernGit/branches?repositoryPath=${encodeURIComponent(projectPath)}&includeRemote=${includeRemote}`;

    return this.http.get<BranchInfo[]>(url).pipe(
      catchError(error => {
        console.error('Error getting branches:', error);
        return of([]);
      })
    );
  }

  /**
   * Checkout/switch to a different branch
   * Sends connectionId to backend for client-specific SignalR notifications
   */
  /** «Nuovo ramo»: da dove si parte, i commit non pubblicati e i file che vengono nel ramo nuovo, e se adesso non si può. */
  newBranchPreview(repositoryPath: string): Observable<NewBranchPreview> {
    return this.http.get<NewBranchPreview>('../api/ModernGit/new-branch/preview', { params: { repositoryPath } });
  }

  /** «Nuovo ramo»: git switch -c dal punto in cui si è (il lavoro aperto viene con te), poi pubblicato. 409 = non creato, con il motivo. */
  createNewBranch(repositoryPath: string, name: string, connectionId?: string, commitMessage?: string): Observable<NewBranchResult> {
    return this.http.post<NewBranchResult>('../api/ModernGit/new-branch',
      { repositoryPath, name, connectionId: connectionId || null, commitMessage: commitMessage || null });
  }

  /** «Pubblica» un ramo nuovo il cui push non era riuscito. */
  publishNewBranch(repositoryPath: string, name: string): Observable<NewBranchResult> {
    return this.http.post<NewBranchResult>('../api/ModernGit/new-branch/publish', { repositoryPath, name });
  }

  checkoutBranch(projectPath: string, branchName: string, connectionId?: string): Observable<CheckoutResult> {
    const url = '../api/ModernGit/checkout';
    const request = {
      repositoryPath: projectPath,
      branchName: branchName,
      connectionId: connectionId || null // Include SignalR connectionId if provided
    };

    if (connectionId) {
      console.log('🔄 Checkout branch request with connectionId:', connectionId);
    }

    return this.http.post<CheckoutResult>(url, request).pipe(
      catchError(error => {
        console.error('Error checking out branch:', error);
        return of({
          success: false,
          error: error.error?.error || error.message || 'Failed to checkout branch'
        });
      })
    );
  }

  /**
   * Add a git submodule to the project.
   * Authentication is handled entirely by git's own credential chain (Git Credential Manager);
   * MdExplorer never handles credentials for this operation.
   * Sends connectionId so the backend can push the tree refresh via SignalR.
   */
  addSubmodule(projectPath: string, url: string, destinationPath: string,
               branchName?: string, connectionId?: string)
      : Observable<{ success: boolean; message?: string; error?: string; fileCount?: number }> {
    const endpoint = '../api/ModernGit/add-submodule';
    const request = {
      repositoryPath: projectPath,
      url: url,
      destinationPath: destinationPath,
      branchName: branchName || null,
      connectionId: connectionId || null
    };

    return this.http.post<{ success: boolean; message?: string; error?: string; fileCount?: number }>(endpoint, request).pipe(
      catchError(error => {
        console.error('Error adding submodule:', error);
        // ASP.NET ValidationProblemDetails has { title, errors: { field: [messages] } }
        const validationErrors = error.error?.errors
          ? Object.values(error.error.errors as Record<string, string[]>).reduce((acc, msgs) => acc.concat(msgs), [] as string[]).join(' ')
          : null;
        return of({
          success: false,
          error: error.error?.error || error.error?.message || validationErrors || error.error?.title || error.message || 'Failed to add submodule'
        });
      })
    );
  }

  /**
   * Get repository status (for checking uncommitted changes)
   */
  getRepositoryStatus(projectPath: string): Observable<any> {
    const url = `../api/ModernGit/status?repositoryPath=${encodeURIComponent(projectPath)}`;

    return this.http.get<any>(url).pipe(
      catchError(error => {
        console.error('Error getting repository status:', error);
        return of({ hasChanges: false, files: [] });
      })
    );
  }

  /**
   * Get list of all changed files in the repository
   */
  getChangedFiles(projectPath: string): Observable<ChangedFilesResponse> {
    const url = `../api/ModernGitToolbar/changed-files?projectPath=${encodeURIComponent(projectPath)}`;

    return this.http.get<ChangedFilesResponse>(url).pipe(
      catchError(error => {
        console.error('Error getting changed files:', error);
        return of({ files: [], totalCount: 0 });
      })
    );
  }

  /**
   * Discard changes to a file (restore from HEAD) or unstage a new file
   */
  discardFile(projectPath: string, filePath: string, isNew: boolean): Observable<DiscardFileResponse> {
    const url = '../api/ModernGitToolbar/discard-file';
    const request = {
      projectPath: projectPath,
      filePath: filePath,
      isNew: isNew
    };

    return this.http.post<DiscardFileResponse>(url, request).pipe(
      catchError(error => {
        console.error('Error discarding file:', error);
        return of({
          success: false,
          errorMessage: error.error?.errorMessage || error.message || 'Failed to discard file',
          filePath: filePath
        });
      })
    );
  }

  /**
   * Delete an untracked/new file from disk
   */
  deleteFile(projectPath: string, filePath: string): Observable<DiscardFileResponse> {
    const url = '../api/ModernGitToolbar/delete-file';
    const request = {
      projectPath: projectPath,
      filePath: filePath,
      isNew: true
    };

    return this.http.post<DiscardFileResponse>(url, request).pipe(
      catchError(error => {
        console.error('Error deleting file:', error);
        return of({
          success: false,
          errorMessage: error.error?.errorMessage || error.message || 'Failed to delete file',
          filePath: filePath
        });
      })
    );
  }

  /**
   * Adapts modern Git response to legacy format for backward compatibility
   */
  private adaptModernResponseToLegacy(response: ModernGitResponse): ModernResponsePull {
    return {
      isConnectionMissing: false, // Modern service handles connection issues differently
      isAuthenticationMissing: false, // Modern service uses native authentication
      thereAreConflicts: response.thereAreConflicts,
      errorMessage: response.errorMessage,
      whatFilesWillBeChanged: response.changedFiles || []
    };
  }




  /**
   * Cleanup quando il service viene distrutto
   */
  ngOnDestroy(): void {
    this.stopPolling();
    
    // Rimuovi event listeners per evitare memory leak
    document.removeEventListener('visibilitychange', this.handleVisibilityChange);
    window.removeEventListener('focus', this.handleWindowFocus);
    window.removeEventListener('blur', this.handleWindowBlur);
    
  }

}
