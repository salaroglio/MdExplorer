import { TranslateService } from '@ngx-translate/core';
import { ChatRecordEvent, ChatThreadContent } from './chat-history.service';
import { Injectable, Inject, forwardRef } from '@angular/core';
import { applySignalrTimeouts } from '../signalR/signalr-timeouts';
import { SIGNALR_MAXIMUM_MESSAGE_BYTES, signalrMessageBytes } from '../signalR/signalr-limits';
import { HttpClient } from '@angular/common/http';
import { HubConnection, HubConnectionBuilder, LogLevel } from '@microsoft/signalr';
import { Observable, Subject, BehaviorSubject, of, throwError } from 'rxjs';
import { filter, map, tap, shareReplay, finalize } from 'rxjs/operators';
import { MdServerMessagesService } from '../signalR/services/server-messages.service';

export interface ModelInfo {
  id: string;
  name: string;
  description: string;
  url: string;
  fileName: string;
  fileSize: number;
  isInstalled: boolean;
  localPath?: string;
  contextLength: number;
  parameters: string;
  /** A cosa serve: `chat`, `embedding`, `speech`, `ocr`. Solo i `chat` si caricano nella chat. */
  category?: string;
  /** Quanto si scarica in tutto, compresi i file che accompagnano il modello. */
  totalSize?: number;
}

export interface GpuInfo {
  isNvidiaGpu: boolean;
  isRtxCard: boolean;
  name: string;
  deviceId: string;
  memoryBytes: number;
  driverVersion: string;
  cudaVersion: number;
  isCudaAvailable: boolean;
  status: string;
  formattedMemory?: string;
}

export interface DownloadProgress {
  modelId: string;
  bytesDownloaded: number;
  totalBytes: number;
  percentComplete: number;
  status: string;
}

export interface ChatMessage {
  id: string;
  role: 'user' | 'assistant' | 'system';
  content: string;
  timestamp: Date;
  isStreaming?: boolean;
  thinkingContent?: string;
  providerType?: string;
  /**
   * I file delle radici di codice che MarkAgent ha cambiato in questo turno, da rivedere (sprint
   * 2026-11-27-Modifiche-Da-Approvare-Sulle-Radici, D9): il riquadro «Rivedi» sotto la risposta.
   */
  rootChanges?: RootChangeCard[];
}

/** Un file del riquadro a fine turno. */
export interface RootChangeCard {
  logicalPath: string;
  status: 'modified' | 'created' | 'deleted';
  added: number;
  removed: number;
}

@Injectable({
  providedIn: 'root'
})
export class AiChatService {
  private hubConnection: HubConnection;
  private baseUrl = '/api/AiModels';

  // Il modello che ha RISPOSTO all'ultimo turno della chat principale, come lo riporta Copilot.
  // Puo' essere diverso da quello scelto: un modello che l'installazione non ha non da' errore,
  // il CLI lo sostituisce in silenzio. E' l'unico nome onesto da mostrare.
  private _answeredModel$ = new BehaviorSubject<{ requestedModel: string | null; answeredModel: string } | null>(null);
  public answeredModel$ = this._answeredModel$.asObservable();

  // Ultimo connectionId noto di MonitorMDHub: e' cosi' che il backend risale al progetto.
  // Va conservato perche' i due hub si connettono in ordine imprevedibile, e chi arriva
  // secondo deve poter (ri)mandare il valore senza dipendere da un timer.
  private _projectConnId: string | null = null;
  
  private _messages$ = new BehaviorSubject<ChatMessage[]>([]);
  public messages$ = this._messages$.asObservable();

  // Last scroll position of the chat message list. Persisted here (in the
  // singleton service) rather than in AiChatComponent because mat-tab-group
  // uses preserveContent=false: switching away from the Mark Agent tab detaches
  // the tab body portal and destroys the component, so any component-local
  // scroll state would be lost. savedAtBottom lets the freshly recreated
  // component decide between "restore the exact position" and "snap to bottom".
  public savedScrollTop = 0;
  public savedAtBottom = true;
  
  private _downloadProgress$ = new Subject<DownloadProgress>();
  public downloadProgress$ = this._downloadProgress$.asObservable();
  /** Un modello ha finito di scaricarsi (il suo id): chi dipende dai modelli installati rilegge lo stato. */
  private _downloadComplete$ = new Subject<string>();
  public downloadComplete$ = this._downloadComplete$.asObservable();
  
  private _currentModel$ = new BehaviorSubject<string | null>(null);
  public currentModel$ = this._currentModel$.asObservable();
  
  private _isModelLoaded$ = new BehaviorSubject<boolean>(false);
  public isModelLoaded$ = this._isModelLoaded$.asObservable();

  private _isConfiguringProvider$ = new BehaviorSubject<boolean>(false);
  public isConfiguringProvider$ = this._isConfiguringProvider$.asObservable();
  
  private _streamingMessage$ = new Subject<string>();
  public streamingMessage$ = this._streamingMessage$.asObservable();

  // True while a prompt is streaming a response on the default channel — drives the Stop button.
  private _isStreaming$ = new BehaviorSubject<boolean>(false);
  public isStreaming$ = this._isStreaming$.asObservable();

  /**
   * Consuntivo dell'ultimo turno di Claude Code (evento SignalR `ReceiveClaudeUsage`).
   * Resta null per ogni altro provider: nessun altro lo manda.
   */
  private _claudeUsage$ = new BehaviorSubject<any | null>(null);
  public claudeUsage$ = this._claudeUsage$.asObservable();

  /**
   * Consumi di Copilot (evento SignalR `ReceiveCopilotUsage`): quota del periodo, parte presa da
   * questa conversazione, riempimento del contesto. Null finché il backend non li manda.
   */
  private _copilotUsage$ = new BehaviorSubject<any | null>(null);
  public copilotUsage$ = this._copilotUsage$.asObservable();

  /**
   * Consuntivo dell'ultimo turno di Codex (evento SignalR `ReceiveCodexUsage`): token del turno e della
   * conversazione, finestra di contesto, quota del piano. Null per ogni altro motore.
   */
  private _codexUsage$ = new BehaviorSubject<any | null>(null);
  public codexUsage$ = this._codexUsage$.asObservable();

  /** Ultima attività sui tool osservata nel turno in corso (riga di stato, non risposta). */
  private _toolActivity$ = new BehaviorSubject<string | null>(null);
  public toolActivity$ = this._toolActivity$.asObservable();

  private _gpuInfo$ = new BehaviorSubject<GpuInfo | null>(null);
  public gpuInfo$ = this._gpuInfo$.asObservable();
  
  private _gpuEnabled$ = new BehaviorSubject<boolean>(false);
  public gpuEnabled$ = this._gpuEnabled$.asObservable();
  
  private currentStreamingMessageId: string | null = null;
  private currentStreamingProviderType: string | null = null;

  // Channel-aware event stream for PromptLab and multi-channel consumers
  private _channelEvent$ = new Subject<{ type: string; data: any; channelId: string }>();

  // Gemini API state
  private _useGemini$ = new BehaviorSubject<boolean>(false);
  public useGemini$ = this._useGemini$.asObservable();

  private _geminiModel$ = new BehaviorSubject<string>('gemini-1.5-flash');
  public geminiModel$ = this._geminiModel$.asObservable();

  // Current document context for AI
  private _currentDocument$ = new BehaviorSubject<string | null>(null);
  public currentDocument$ = this._currentDocument$.asObservable();

  // Captures a SetChatMode attempted before the SignalR hub was connected.
  // Replayed in startConnection() BEFORE getModelStatus() so the backend
  // answers with the correct provider instead of "None".
  private _pendingChatMode: { provider: string; modelId: string | null } | null = null;

  // Last chat mode successfully applied. Unlike _pendingChatMode (cleared on flush),
  // this persists so onreconnected() can re-register the provider on the NEW connectionId
  // that automatic reconnect assigns — otherwise the reconnected hub has no provider and
  // every prompt fails with "Copilot not available".
  private _lastChatMode: { provider: string; modelId: string | null } | null = null;

  // The chat of the MarkAgent tab in the history (sprint 2026-11-24-Chat-Memorizzate, F4): the hub sends its id when it
  // opens it; after a reconnection (new connectionId) the client hooks it back so the turns go on in the same chat.
  private _chatThreadId: string | null = null;

  /** The id of the chat being saved in the history, or null before the first turn of a new chat. */
  get chatThreadId(): string | null {
    return this._chatThreadId;
  }

  private readonly _connectionLost$ = new Subject<void>();
  /** The hub connection dropped (reconnecting or closed): runs on the old connection are lost. */
  readonly connectionLost$ = this._connectionLost$.asObservable();

  /** The engine the MarkAgent tab chose for this connection, as sent to the hub; null if none yet. */
  get chatMode(): { provider: string; modelId: string | null } | null {
    return this._lastChatMode;
  }

  constructor(
    private http: HttpClient,
    @Inject(forwardRef(() => MdServerMessagesService)) private serverMessages: MdServerMessagesService,
    private translate: TranslateService
  ) {
    this.initializeSignalR();
  }

  private initializeSignalR(): void {
    this.hubConnection = applySignalrTimeouts(new HubConnectionBuilder()
      .withUrl('/signalr/aichat')
      .configureLogging(LogLevel.Information)
      .withAutomaticReconnect()
      .build());

    // Setup event handlers
    this.hubConnection.on('DownloadProgress', (progress: DownloadProgress) => {
      this._downloadProgress$.next(progress);
    });

    this.hubConnection.on('DownloadComplete', (modelId: string) => {
      console.log(`Model ${modelId} download complete`);
      this._downloadComplete$.next(modelId);
      this.getAvailableModels().subscribe(); // Refresh model list
    });

    this.hubConnection.on('DownloadError', (modelId: string, error: string) => {
      console.error(`Model ${modelId} download error:`, error);
    });

    this.hubConnection.on('ModelLoaded', (modelName: string) => {
      console.log('[AiChatService] Received ModelLoaded event:', modelName);
      this._currentModel$.next(modelName);
      this._isModelLoaded$.next(true);
    });
    
    this.hubConnection.on('ModelLoading', (modelName: string) => {
      console.log('[AiChatService] Received ModelLoading event:', modelName);
    });

    this.hubConnection.on('ModelLoadError', (error: string) => {
      console.error('[AiChatService] Received ModelLoadError event:', error);
      this._isModelLoaded$.next(false);
    });

    this.hubConnection.on('ReceiveChatThread', (threadId: string) => {
      this._chatThreadId = threadId;
    });

    this.hubConnection.on('ReceiveMessage', (role: string, content: string) => {
      this.addMessage(role as 'system' | 'assistant', content);
    });

    this.hubConnection.on('ReceiveAnsweredModel',
      (info: { requestedModel: string | null; answeredModel: string }, channelId?: string) => {
        // Solo la chat principale ha una testata da correggere: i canali privati (mark-search,
        // promptlab, ai-selection) usano lo stesso hub ma non mostrano il modello.
        if ((channelId || 'default') !== 'default' || !info?.answeredModel) return;
        this._answeredModel$.next(info);
        this._currentModel$.next(`CopilotCli: ${info.answeredModel}`);
        if (info.requestedModel && info.requestedModel.toLowerCase() !== info.answeredModel.toLowerCase()) {
          console.warn('[AiChatService] Chiesto', info.requestedModel, 'ma ha risposto', info.answeredModel);
        }
      });

    this.hubConnection.on('ReceiveStreamMeta', (meta: { providerType: string }) => {
      this.currentStreamingProviderType = meta.providerType;
    });

    this.hubConnection.on('ReceiveStreamChunk', (chunk: string, channelId?: string) => {
      const ch = channelId || 'default';
      this._channelEvent$.next({ type: 'chunk', data: chunk, channelId: ch });
      if (ch === 'default') {
        this._streamingMessage$.next(chunk);
        this.appendToStreamingMessage(chunk);
      }
    });

    this.hubConnection.on('ReceiveThinking', (chunk: string, channelId?: string) => {
      const ch = channelId || 'default';
      this._channelEvent$.next({ type: 'thinking', data: chunk, channelId: ch });
      if (ch === 'default') {
        this.appendToThinkingContent(chunk);
      }
    });

    // Consuntivo di fine turno: solo Claude Code lo manda. Il canale privato (mark-search,
    // promptlab, ai-selection) non ha dove mostrarlo, quindi si tiene solo quello della chat.
    this.hubConnection.on('ReceiveClaudeUsage', (usage: any, channelId?: string) => {
      if ((channelId || 'default') === 'default') {
        this._claudeUsage$.next(usage ?? null);
      }
    });

    // Consumi di Copilot: prima della risposta (quota) e dopo (sessione e contesto). Come sopra,
    // conta solo la chat: gli altri canali non hanno dove mostrarli.
    this.hubConnection.on('ReceiveCopilotUsage', (usage: any, channelId?: string) => {
      if ((channelId || 'default') === 'default') {
        this._copilotUsage$.next(usage ?? null);
      }
    });

    // Consuntivo di Codex: token e quota. Come sopra, conta solo la chat.
    this.hubConnection.on('ReceiveCodexUsage', (usage: any, channelId?: string) => {
      if ((channelId || 'default') === 'default') {
        this._codexUsage$.next(usage ?? null);
      }
    });

    // Attività sui tool: "sta leggendo X", "sta eseguendo Y". È una riga di stato, non la
    // risposta, e per questo NON entra nel messaggio in costruzione.
    this.hubConnection.on('ReceiveToolActivity', (activity: string, channelId?: string) => {
      const ch = channelId || 'default';
      this._channelEvent$.next({ type: 'tool', data: activity, channelId: ch });
      if (ch === 'default') {
        this._toolActivity$.next(activity);
      }
    });

    // Test e2e (sprint 2026-09-26-Test-E2E-Da-Markdown): i passi strutturati di un lancio
    // (plan, refused, prerequisites, test-start, test-end, done, cancelled) arrivano sul suo canale.
    this.hubConnection.on('ReceiveE2eEvent', (event: any, channelId?: string) => {
      this._channelEvent$.next({ type: 'e2e', data: event, channelId: channelId || 'e2e' });
    });

    this.hubConnection.on('StreamComplete', (channelId?: string) => {
      const ch = channelId || 'default';
      this._channelEvent$.next({ type: 'complete', data: null, channelId: ch });
      if (ch === 'default') {
        const finished = this.currentStreamingMessageId;
        this.finalizeStreamingMessage();
        this._turnCompleted$.next(finished);
        this._isStreaming$.next(false);
        // Il turno è finito: l'ultima attività sui tool non è più "sta facendo", è passato.
        this._toolActivity$.next(null);
      }
    });

    this.hubConnection.on('ReceiveError', (error: string, channelId?: string) => {
      const ch = channelId || 'default';
      this._channelEvent$.next({ type: 'error', data: error, channelId: ch });
      if (ch === 'default') {
        console.error('Chat error:', error);
        this.addMessage('system', `Error: ${error}`);
        this._isStreaming$.next(false);
        this._toolActivity$.next(null);
      }
    });

    // Automatic reconnect assigns a NEW connectionId, and the backend wiped all state
    // (chat mode, project mapping, ACP session) for the old one in OnDisconnectedAsync.
    // Re-register everything the hub needs, or every subsequent prompt would fail with
    // "provider not available".
    // A reconnection gets a new connectionId: whatever ran on the old one (an e2e launch) will never
    // report again on this client. The e2e dialog listens to this to stop waiting (second review, 27/09/2026).
    this.hubConnection.onreconnecting(() => this._connectionLost$.next());
    this.hubConnection.onclose(() => this._connectionLost$.next());

    this.hubConnection.onreconnected(() => {
      console.log('[AiChatService] Reconnected — replaying project connection and chat mode');
      // The project first: the hub checks that the chat being resumed belongs to it.
      this.sendProjectConnectionId().then(() => this.resumeChatThread());
      if (this._lastChatMode) {
        this.hubConnection.invoke('SetChatMode', this._lastChatMode.provider, this._lastChatMode.modelId)
          .then(() => console.log('[AiChatService] Chat mode replayed after reconnect:', this._lastChatMode))
          .catch(err => console.error('[AiChatService] Error replaying chat mode after reconnect:', err));
      }
    });

    // Follow the project connectionId from now on (see watchProjectConnectionId).
    this.watchProjectConnectionId();

    // Start connection
    this.startConnection();
  }

  private async startConnection(): Promise<void> {
    try {
      await this.hubConnection.start();
      console.log('SignalR connection established');

      // Send the MonitorMDHub connectionId so AiChatHub can resolve the project path
      this.sendProjectConnectionId();

      // Flush any SetChatMode queued while the hub was still connecting.
      // Must run BEFORE getModelStatus() — otherwise the backend answers with
      // ProviderType=null and the client overrides the locally-set state back to
      // isModelLoaded=false, currentModel="None".
      if (this._pendingChatMode) {
        const pending = this._pendingChatMode;
        this._pendingChatMode = null;
        try {
          await this.hubConnection.invoke('SetChatMode', pending.provider, pending.modelId);
          console.log('[AiChatService] Flushed pending SetChatMode on connect:', pending.provider, pending.modelId);
        } catch (err) {
          console.error('[AiChatService] Error flushing pending SetChatMode:', err);
        }
      }

      await this.getModelStatus();
    } catch (err) {
      console.error('Error establishing SignalR connection:', err);
      setTimeout(() => this.startConnection(), 5000);
    }
  }

  /**
   * Follows the MonitorMDHub connectionId instead of taking a snapshot of it.
   *
   * `connectionId$` is a ReplaySubject(1) that emits when the monitor connects AND on
   * every reconnection, so this covers both ways the link used to break: the chat
   * connecting before the monitor (a single 2s retry lost that race and then gave up
   * for good), and the monitor reconnecting with a NEW id while the chat kept pointing
   * at the dead one. Without this id the backend cannot tell which project the chat is
   * in, and every prompt dies before any CLI is even started.
   */
  private watchProjectConnectionId(): void {
    this.serverMessages?.connectionId$?.subscribe(connId => {
      if (!connId) return;
      this._projectConnId = connId;
      this.sendProjectConnectionId();
    });
  }

  /**
   * Sends the MonitorMDHub connectionId to AiChatHub so it can
   * look up the project path via WatcherManager.
   *
   * A no-op while the chat hub is not connected: the value is kept and sent again on
   * connect and on reconnect, because the backend forgets it for the old connectionId.
   */
  private sendProjectConnectionId(): Promise<void> {
    const projectConnId = this._projectConnId;
    if (!projectConnId) {
      console.log('[AiChatService] Project connectionId not known yet \u2014 will send as soon as it is');
      return Promise.resolve();
    }
    if (this.hubConnection.state !== 'Connected') {
      console.log('[AiChatService] Chat hub not connected yet \u2014 project connectionId will be sent on connect');
      return Promise.resolve();
    }
    return this.hubConnection.invoke('SetProjectConnectionId', projectConnId)
      .then(() => console.log('[AiChatService] Sent project connectionId:', projectConnId))
      .catch(err => console.error('[AiChatService] Error sending project connectionId:', err));
  }

  /**
   * After a reconnection: the chat shown in the tab goes on in the same history. When the hub cannot resume it (deleted,
   * another project, file gone) the reason is shown, and the next turn opens a new chat.
   */
  private resumeChatThread(): Promise<void> {
    const threadId = this._chatThreadId;
    if (!threadId || this.hubConnection.state !== 'Connected') return Promise.resolve();
    return this.hubConnection.invoke<{ resumed: boolean; reason?: string; notice?: string }>('ResumeChatThread', threadId)
      .then(outcome => {
        if (outcome?.resumed) {
          console.log('[AiChatService] Chat resumed in the history after reconnect:', threadId);
          // The engine could not go on from its conversation (another engine, Copilot ACP…): said, not hidden.
          if (outcome.notice) this.addMessage('system', outcome.notice);
          return;
        }
        console.warn('[AiChatService] Chat not resumed after reconnect:', outcome?.reason);
        this._chatThreadId = null;
        if (outcome?.reason) this.addMessage('system', outcome.reason);
      })
      .catch(err => console.error('[AiChatService] Error resuming the chat after reconnect:', err));
  }

  // Model Management
  getAvailableModels(): Observable<ModelInfo[]> {
    return this.http.get<ModelInfo[]>(`${this.baseUrl}/available`);
  }

  getInstalledModels(): Observable<ModelInfo[]> {
    return this.http.get<ModelInfo[]>(`${this.baseUrl}/installed`);
  }

  downloadModel(modelId: string): Observable<any> {
    return this.http.post(`${this.baseUrl}/download/${modelId}`, {});
  }

  deleteModel(modelId: string): Observable<any> {
    return this.http.delete(`${this.baseUrl}/${modelId}`);
  }

  loadModel(modelId: string): Observable<any> {
    console.log('[AiChatService] loadModel() called with modelId:', modelId);
    console.log('[AiChatService] HubConnection state:', this.hubConnection.state);
    
    if (this.hubConnection.state === 'Connected') {
      console.log('[AiChatService] Using SignalR to load model');
      return new Observable(observer => {
        this.hubConnection.invoke('LoadModel', modelId)
          .then((response) => {
            console.log('[AiChatService] SignalR LoadModel success, response:', response);
            observer.next(response);
            observer.complete();
          })
          .catch(err => {
            console.error('[AiChatService] SignalR LoadModel error:', err);
            observer.error(err);
          });
      });
    }
    
    console.log('[AiChatService] Using HTTP POST to load model');
    return this.http.post(`${this.baseUrl}/load/${modelId}`, {});
  }

  async getModelStatus(): Promise<void> {
    if (this.hubConnection.state === 'Connected') {
      try {
        const status = await this.hubConnection.invoke('GetModelStatus');
        this._isModelLoaded$.next(status.isModelLoaded);
        this._currentModel$.next(status.currentModel);
      } catch (err) {
        console.error('Error getting model status:', err);
      }
    }
  }

  /** The conversation as it is now (the same list the MarkAgent tab shows). */
  get currentMessages(): ChatMessage[] {
    return this._messages$.value;
  }

  /** A prompt of the default channel is streaming: a new sendMessage() would be ignored. */
  get isStreaming(): boolean {
    return this._isStreaming$.value;
  }

  /**
   * Brings the MarkAgent tab to the front. Set by whoever declares the tabs (the sidenav): only it knows
   * where the tab is and whether it exists (it needs a git repository). Returns false when it cannot.
   */
  showTabHandler: (() => boolean) | null = null;

  showTab(): boolean {
    return this.showTabHandler ? this.showTabHandler() : false;
  }

  // Chat functionality
  sendMessage(message: string): void {
    if (!message.trim()) return;
    // Defense in depth: never start a second default-channel turn while one is streaming.
    // The component already guards on isStreaming, but a programmatic caller must not be
    // able to reassign currentStreamingMessageId and race a live prompt (would kill any
    // running sub-agent). Interrupt via cancelPrompt() (Stop) instead.
    if (this._isStreaming$.value) {
      console.warn('[AiChatService] sendMessage ignored: a prompt is already streaming. Use Stop to interrupt.');
      return;
    }
    // Over what the channel accepts the service would close the connection: said in the chat, nothing is sent.
    const tooLong = this.tooLong(message);
    if (tooLong !== null) {
      this.addMessage('system', tooLong);
      return;
    }

    // Add user message
    this.addMessage('user', message);

    // Create placeholder for assistant response
    const assistantMessageId = this.generateMessageId();
    this.currentStreamingMessageId = assistantMessageId;
    this.addMessage('assistant', '', assistantMessageId, true);

    // Set providerType on the placeholder if known
    if (this.currentStreamingProviderType) {
      const messages = this._messages$.value;
      const lastMsg = messages[messages.length - 1];
      lastMsg.providerType = this.currentStreamingProviderType;
    }

    // Send to server
    if (this.hubConnection.state === 'Connected') {
      this._isStreaming$.next(true);
      this.hubConnection.invoke('SendMessage', message, 'default')
        .catch(err => {
          console.error('Error sending message:', err);
          this.addMessage('system', `Failed to send message: ${err}`);
          this._isStreaming$.next(false);
        });
    }
  }

  /**
   * Ask the backend to abort the prompt currently streaming on the default channel
   * (user pressed Stop). The backend ends the turn cleanly and sends StreamComplete,
   * which clears the streaming state; we optimistically clear it here too.
   */
  cancelPrompt(): void {
    if (this.hubConnection.state !== 'Connected') {
      this._isStreaming$.next(false);   // niente connessione: non c'è nulla che stia generando
      return;
    }

    // NIENTE OTTIMISMO. Prima si spegneva subito l'indicatore: il pulsante SEMBRAVA aver
    // fermato la generazione mentre il backend continuava — ed era il motivo per cui lo Stop
    // "a volte non funzionava". Lo stato si spegne quando arriva StreamComplete dal server,
    // che è l'unico a sapere davvero quando il turno è finito.
    this.hubConnection.invoke<boolean>('CancelPrompt')
      .then(cancelled => {
        if (!cancelled) {
          // Il server non aveva nulla in volo: allora l'indicatore era già disallineato, e
          // spegnerlo qui è corretto (non stiamo nascondendo un turno vivo).
          console.warn('CancelPrompt: nessun turno in volo lato server');
          this._isStreaming$.next(false);
        }
      })
      .catch(err => {
        console.error('Error cancelling prompt:', err);
        this._isStreaming$.next(false);
      });
  }

  /**
   * Send a message on a specific channel (used by PromptLab cards).
   * Each channel maintains independent conversation history on the backend.
   */
  /**
   * A message the channel would refuse (the service closes the connection over SIGNALR_MAXIMUM_MESSAGE_BYTES) is not
   * sent: said on the channel, with the size. Returns true when it was too long.
   */
  private tooLongForTheChannel(message: string, channelId: string): boolean {
    const problem = this.tooLong(message);
    if (problem === null) return false;
    this._channelEvent$.next({ type: 'error', data: problem, channelId });
    return true;
  }

  /** The text for the user when the message is over what the channel accepts; null when it fits. */
  private tooLong(message: string): string | null {
    // il messaggio viaggia come JSON: le virgolette, le barre e gli a capo raddoppiano, i caratteri non ASCII no
    const bytes = signalrMessageBytes(JSON.stringify(message));
    // margine per l'involucro (nome del metodo, canale, eventuali percorsi dei file di contesto)
    if (bytes + 16 * 1024 <= SIGNALR_MAXIMUM_MESSAGE_BYTES) return null;
    const kb = (n: number) => Math.round(n / 1024);
    return this.translate.instant('AI_CHAT.MESSAGE_TOO_LONG', { kb: kb(bytes), maxKb: kb(SIGNALR_MAXIMUM_MESSAGE_BYTES - 16 * 1024) });
  }

  sendMessageToChannel(message: string, channelId: string): void {
    if (!message.trim()) return;
    if (this.tooLongForTheChannel(message, channelId)) return;

    console.log(`[AiChatService] sendMessageToChannel hub state: ${this.hubConnection.state}, channelId: ${channelId}`);

    if (this.hubConnection.state === 'Connected') {
      this.hubConnection.invoke('SendMessage', message, channelId)
        .then(() => console.log(`[AiChatService] SendMessage invoked successfully for channel: ${channelId}`))
        .catch(err => {
          console.error(`[AiChatService] Error sending message to channel ${channelId}:`, err);
          this._channelEvent$.next({ type: 'error', data: `Failed to send message: ${err}`, channelId });
        });
    } else {
      console.error(`[AiChatService] Hub NOT connected! State: ${this.hubConnection.state}. Message dropped.`);
      // Said on the channel too: its listener waits for 'complete' or 'error', and a message
      // dropped in silence would leave it waiting for ever.
      this._channelEvent$.next({ type: 'error', data: 'La chat AI non è connessa: il messaggio non è partito. Riprova tra poco.', channelId });
    }
  }

  /**
   * Like sendMessageToChannel but the server reads the given project files fresh from
   * disk and injects their content as context (SendMessageWithContext). The client only
   * ships the paths — no large content round-trip over SignalR. Empty paths → plain send.
   */
  sendMessageWithContextToChannel(message: string, channelId: string, contextFiles: string[]): void {
    if (!message.trim()) return;

    if (!contextFiles || contextFiles.length === 0) {
      this.sendMessageToChannel(message, channelId);
      return;
    }

    if (this.tooLongForTheChannel(message, channelId)) return;

    if (this.hubConnection.state === 'Connected') {
      this.hubConnection.invoke('SendMessageWithContext', message, channelId, contextFiles)
        .catch(err => {
          console.error(`[AiChatService] Error sending message+context to channel ${channelId}:`, err);
          this._channelEvent$.next({ type: 'error', data: `Failed to send message: ${err}`, channelId });
        });
    } else {
      console.error(`[AiChatService] Hub NOT connected! State: ${this.hubConnection.state}. Message dropped.`);
      // Said on the channel too: its listener waits for 'complete' or 'error', and a message
      // dropped in silence would leave it waiting for ever.
      this._channelEvent$.next({ type: 'error', data: 'La chat AI non è connessa: il messaggio non è partito. Riprova tra poco.', channelId });
    }
  }

  /**
   * Clear conversation history for a specific channel on the backend.
   */
  clearChannelHistory(channelId: string): void {
    if (this.hubConnection.state === 'Connected') {
      this.hubConnection.invoke('ClearHistory', channelId).catch(err => {
        console.error(`[AiChatService] Error clearing history for channel ${channelId}:`, err);
      });
    }
  }

  /**
   * One turn on a channel of the AI chat, as a promise: resolves with the whole answer, rejects
   * with the chat's error. The channel shares the CLI session of the MarkAgent tab (AiChatHub keeps
   * one session per connection), so the question is asked with the tab's memory — used by
   * "Chiedi a MarkAgent" on the slides and by the AI commit message.
   * Give each request its own channel: the events of a superseded one cannot land on the next.
   */
  askOnChannel(channelId: string, prompt: string, onChunk: ((chunk: string) => void) | null = null): Promise<string> {
    return this.answerOnChannel(channelId, onChunk, () => this.sendMessageToChannel(prompt, channelId));
  }

  /**
   * Like askOnChannel, for a prompt the service prepared and kept (PreparedPrompts): only its id travels, so the
   * size of the prompt does not matter to the channel — used by «Impara da questa attività».
   */
  askPreparedOnChannel(channelId: string, promptId: string, onChunk: ((chunk: string) => void) | null = null): Promise<string> {
    return this.answerOnChannel(channelId, onChunk, () => {
      if (this.hubConnection.state !== 'Connected') {
        this._channelEvent$.next({ type: 'error', data: 'La chat AI non è connessa: il messaggio non è partito. Riprova tra poco.', channelId });
        return;
      }
      this.hubConnection.invoke('SendPreparedMessage', promptId, channelId).catch(err => {
        console.error(`[AiChatService] Error sending prepared message to channel ${channelId}:`, err);
        this._channelEvent$.next({ type: 'error', data: `Failed to send message: ${err}`, channelId });
      });
    });
  }

  private answerOnChannel(channelId: string, onChunk: ((chunk: string) => void) | null, send: () => void): Promise<string> {
    return new Promise<string>((resolve, reject) => {
      let text = '';
      const sub = this.getChannelStream$(channelId).subscribe(evt => {
        switch (evt.type) {
          case 'chunk':
            text += evt.data ?? '';
            onChunk?.(evt.data ?? '');
            break;
          case 'complete':
            sub.unsubscribe();
            resolve(text);
            break;
          case 'error':
            sub.unsubscribe();
            reject(new Error(String(evt.data)));
            break;
        }
      });
      send();
    });
  }

  /**
   * Runs the e2e tests of a .e2e.md or of a folder with the MarkAgent engine (AiChatHub.RunE2eTests).
   * Everything comes back on channelId: 'e2e' events for the steps, 'chunk' and 'tool' for the agent,
   * 'complete' at the end. Give each launch its own channel.
   */
  runE2eTests(targetPath: string, channelId: string): Promise<void> {
    if (!this.hubConnection) {
      return Promise.reject(new Error('La connessione con MarkAgent non è pronta.'));
    }
    return this.hubConnection.invoke('RunE2eTests', targetPath, channelId);
  }

  /** A message added to the MarkAgent chat by MdExplorer itself (the summary of an e2e launch). */
  postToChat(role: 'assistant' | 'system', content: string): void {
    this.addMessage(role, content);
  }

  /**
   * Get an Observable stream of events filtered for a specific channelId.
   * Each event has { type: 'chunk' | 'thinking' | 'tool' | 'e2e' | 'complete' | 'error', data: any }.
   * 'tool' arriva solo da Claude Code ed è una riga di stato, non testo della risposta.
   * Used by PromptLab cards to subscribe to their own channel.
   */
  getChannelStream$(channelId: string): Observable<{ type: string; data: any }> {
    return this._channelEvent$.asObservable().pipe(
      filter(event => event.channelId === channelId),
      map(({ type, data }) => ({ type, data }))
    );
  }

  /** Un turno della chat del tab è finito: l'id del messaggio della risposta (null se non c'era). */
  private _turnCompleted$ = new Subject<string | null>();
  public turnCompleted$ = this._turnCompleted$.asObservable();

  /** Aggancia alla risposta il riquadro dei file cambiati sulle radici, da rivedere. */
  attachRootChanges(messageId: string | null, files: RootChangeCard[]): void {
    const messages = this._messages$.value;
    const index = messageId ? messages.findIndex(m => m.id === messageId) : -1;
    const target = index >= 0 ? index : messages.map(m => m.role).lastIndexOf('assistant');
    if (target < 0) return;
    messages[target] = { ...messages[target], rootChanges: files };
    this._messages$.next([...messages]);
  }

  private addMessage(role: 'user' | 'assistant' | 'system', content: string, id?: string, isStreaming?: boolean): void {
    const messages = this._messages$.value;
    const newMessage: ChatMessage = {
      id: id || this.generateMessageId(),
      role,
      content,
      timestamp: new Date(),
      isStreaming
    };
    this._messages$.next([...messages, newMessage]);
  }

  private appendToStreamingMessage(chunk: string): void {
    if (!this.currentStreamingMessageId) return;
    
    const messages = this._messages$.value;
    const messageIndex = messages.findIndex(m => m.id === this.currentStreamingMessageId);
    
    if (messageIndex !== -1) {
      messages[messageIndex].content += chunk;
      this._messages$.next([...messages]);
    }
  }

  private appendToThinkingContent(chunk: string): void {
    if (!this.currentStreamingMessageId) return;

    const messages = this._messages$.value;
    const idx = messages.findIndex(m => m.id === this.currentStreamingMessageId);

    if (idx !== -1) {
      messages[idx].thinkingContent = (messages[idx].thinkingContent || '') + chunk;
      messages[idx].providerType = this.currentStreamingProviderType;
      this._messages$.next([...messages]);
    }
  }

  private finalizeStreamingMessage(): void {
    if (!this.currentStreamingMessageId) return;

    const messages = this._messages$.value;
    const messageIndex = messages.findIndex(m => m.id === this.currentStreamingMessageId);

    if (messageIndex !== -1) {
      messages[messageIndex].isStreaming = false;
      this._messages$.next([...messages]);
    }

    this.currentStreamingMessageId = null;
    this.currentStreamingProviderType = null;
  }

  /**
   * «Riprendi» from the chat history (F6): the saved chat goes back into the tab — questions, answers, reasoning, system
   * messages; the tools stay in the history — and the hub hooks it to this connection, so the next turns go on in the
   * same chat and, when the engine can, in the same engine conversation. When the hub refuses, the tab is not touched
   * and the reason comes back.
   */
  async resumeFromHistory(content: ChatThreadContent): Promise<{ resumed: boolean; reason?: string; notice?: string }> {
    if (this.hubConnection.state !== 'Connected') {
      return { resumed: false, reason: this.translate.instant('CHAT_HISTORY.NOT_CONNECTED') };
    }
    const outcome = await this.hubConnection.invoke<{ resumed: boolean; reason?: string; notice?: string }>('ResumeChatThread', content.id);
    if (!outcome?.resumed) return { resumed: false, reason: outcome?.reason };

    this._chatThreadId = content.id;
    this.currentStreamingMessageId = null;
    this.currentStreamingProviderType = null;
    this._messages$.next(AiChatService.messagesFromHistory(content.events));
    if (outcome.notice) this.addMessage('system', outcome.notice);
    return { resumed: true, notice: outcome.notice };
  }

  /** The tab's own conversation (channel «default») rebuilt from the saved events: one assistant message per turn. */
  static messagesFromHistory(events: ChatRecordEvent[]): ChatMessage[] {
    const messages: ChatMessage[] = [];
    let answer: ChatMessage | null = null;
    let answerTurn = -1;
    for (const e of events) {
      if ((e.channel || 'default') !== 'default') continue;
      const at = new Date(e.at);
      if (e.kind === 'user_prompt') {
        messages.push({ id: `h-${e.seq}`, role: 'user', content: e.content || '', timestamp: at });
        answer = null;
        continue;
      }
      if (e.kind === 'text' || e.kind === 'thinking') {
        if (!answer || answerTurn !== e.turn) {
          answer = { id: `h-${e.seq}`, role: 'assistant', content: '', timestamp: at, providerType: e.engine };
          answerTurn = e.turn;
          messages.push(answer);
        }
        if (e.kind === 'text') answer.content += e.content || '';
        else answer.thinkingContent = (answer.thinkingContent || '') + (e.content || '');
        continue;
      }
      if (e.kind === 'error') {
        messages.push({ id: `h-${e.seq}`, role: 'system', content: `Error: ${e.content || ''}`, timestamp: at });
        continue;
      }
      if (e.kind === 'meta' && e.json?.event === 'ReceiveMessage' && e.content) {
        messages.push({ id: `h-${e.seq}`, role: 'system', content: e.content, timestamp: at });
      }
    }
    return messages;
  }

  clearMessages(): void {
    this._messages$.next([]);
    // A new chat: the next turn opens a new one in the history (the previous one stays there).
    this._chatThreadId = null;
    // Clear backend conversation history too
    if (this.hubConnection.state === 'Connected') {
      this.hubConnection.invoke('ClearHistory', null).catch(err => {
        console.error('[AiChatService] Error clearing history:', err);
      });
    }
  }
  
  getSystemPrompt(): Observable<any> {
    return this.http.get(`${this.baseUrl}/system-prompt`);
  }

  setSystemPrompt(systemPrompt: string): Observable<any> {
    return this.http.post(`${this.baseUrl}/system-prompt`, { systemPrompt });
  }

  getApplicationPrompt(): Observable<any> {
    return this.http.get(`${this.baseUrl}/application-prompt`);
  }

  setApplicationPrompt(applicationPrompt: string): Observable<any> {
    return this.http.post(`${this.baseUrl}/application-prompt`, { applicationPrompt });
  }
  
  getGpuInfo(): Observable<any> {
    return this.http.get(`${this.baseUrl}/gpu-info`);
  }

  // llama.cpp Backend Management
  getBackendStatus(): Observable<any> {
    return this.http.get(`${this.baseUrl}/backend-status`);
  }

  getAvailableBackends(): Observable<any> {
    return this.http.get(`${this.baseUrl}/backends`);
  }

  downloadBackend(variant: string): Observable<any> {
    return this.http.post(`${this.baseUrl}/backends/download/${variant}`, {});
  }

  deleteBackend(): Observable<any> {
    return this.http.delete(`${this.baseUrl}/backends`);
  }

  private generateMessageId(): string {
    return `msg-${Date.now()}-${Math.random().toString(36).substr(2, 9)}`;
  }
  
  // Gemini API methods
  checkGeminiConfiguration(): Observable<any> {
    return this.http.get('/api/gemini/configured');
  }

  getGeminiModels(): Observable<any[]> {
    return this.http.get<any[]>('/api/gemini/models');
  }

  testGeminiApiKey(apiKey: string): Observable<any> {
    return this.http.post('/api/gemini/test-api-key', { apiKey });
  }

  saveGeminiApiKey(apiKey: string): Observable<any> {
    return this.http.post('/api/gemini/api-key', { apiKey });
  }

  getGeminiSystemPrompt(): Observable<any> {
    return this.http.get('/api/gemini/system-prompt');
  }

  setGeminiSystemPrompt(systemPrompt: string): Observable<any> {
    return this.http.post('/api/gemini/system-prompt', { systemPrompt });
  }

  // Multi-Provider AI methods
  getAvailableProviders(): Observable<any> {
    return this.http.get('/api/aiproviders/list');
  }

  getAllModelsFromAllProviders(): Observable<any> {
    return this.http.get('/api/aiproviders/models');
  }

  getModelsByProvider(providerType: string): Observable<any> {
    return this.http.get(`/api/aiproviders/models/${providerType}`);
  }

  // OpenAI API methods
  checkOpenAiConfiguration(): Observable<any> {
    return this.http.get('/api/openai/configured');
  }

  getOpenAiModels(): Observable<any[]> {
    // Uses the multi-provider endpoint
    return this.getModelsByProvider('OpenAI').pipe(
      map((response: any) => response.models || [])
    );
  }

  testOpenAiApiKey(apiKey: string): Observable<any> {
    return this.http.post('/api/openai/test-api-key', { apiKey });
  }

  saveOpenAiApiKey(apiKey: string): Observable<any> {
    return this.http.post('/api/openai/api-key', { apiKey });
  }

  getOpenAiSystemPrompt(): Observable<any> {
    return this.http.get('/api/openai/system-prompt');
  }

  setOpenAiSystemPrompt(systemPrompt: string): Observable<any> {
    return this.http.post('/api/openai/system-prompt', { systemPrompt });
  }
  
  setUseGemini(useGemini: boolean, modelId: string | null): void {
    this._useGemini$.next(useGemini);
    if (modelId) {
      this._geminiModel$.next(modelId);
    }

    // Notify via SignalR
    if (this.hubConnection.state === 'Connected') {
      this.hubConnection.invoke('SetChatMode', useGemini ? 'gemini' : 'local', modelId);
    }
  }

  /**
   * Set the AI provider to use (generic method for all providers).
   * @param provider 'local', 'gemini', or 'openai'
   * @param modelId Model ID to use with the provider
   */
  setProvider(provider: string, modelId: string | null): void {
    console.log('[AiChatService] setProvider called with:', provider, modelId);
    this._lastChatMode = { provider, modelId };

    // Update internal state based on provider
    if (provider === 'gemini') {
      this._useGemini$.next(true);
      if (modelId) {
        this._geminiModel$.next(modelId);
      }
    } else {
      this._useGemini$.next(false);
    }

    // Notify backend via SignalR
    if (this.hubConnection.state === 'Connected') {
      this.hubConnection.invoke('SetChatMode', provider, modelId)
        .then(() => {
          console.log('[AiChatService] SetChatMode sent to backend:', provider, modelId);
        })
        .catch(err => {
          console.error('[AiChatService] Error calling SetChatMode:', err);
        });
    } else {
      // Hub not connected yet (boot-time race): queue so startConnection() replays it
      // before getModelStatus() — otherwise the backend reports no provider and wipes
      // the locally-updated state back to not-loaded.
      this._pendingChatMode = { provider, modelId };
      console.log('[AiChatService] Hub not connected — queued SetChatMode:', provider, modelId);
    }
  }

  /**
   * Async version of setProvider — awaits the hub invoke before returning.
   * Sets `isConfiguringProvider$` to true while the hub invoke is in flight
   * so the UI can show a spinner until the backend has registered the provider.
   */
  async setProviderAsync(provider: string, modelId: string | null): Promise<void> {
    console.log('[AiChatService] setProviderAsync called with:', provider, modelId);
    this._lastChatMode = { provider, modelId };

    if (provider === 'gemini') {
      this._useGemini$.next(true);
      if (modelId) {
        this._geminiModel$.next(modelId);
      }
    } else {
      this._useGemini$.next(false);
    }

    if (this.hubConnection.state !== 'Connected') {
      return;
    }

    this._isConfiguringProvider$.next(true);
    try {
      await this.hubConnection.invoke('SetChatMode', provider, modelId);
      console.log('[AiChatService] SetChatMode completed for:', provider, modelId);
    } finally {
      this._isConfiguringProvider$.next(false);
    }
  }
  
  notifyGeminiConnected(modelId: string): void {
    console.log('[AiChatService] notifyGeminiConnected called with modelId:', modelId);
    console.log('[AiChatService] Current isModelLoaded value before update:', this._isModelLoaded$.getValue());
    
    // When Gemini is connected, we treat it as a "loaded" model
    this._isModelLoaded$.next(true);
    this._currentModel$.next(`Gemini: ${modelId}`);
    
    console.log('[AiChatService] Gemini connected:', modelId);
    console.log('[AiChatService] isModelLoaded value after update:', this._isModelLoaded$.getValue());
    console.log('[AiChatService] currentModel value after update:', this._currentModel$.getValue());
  }
  
  notifyGeminiDisconnected(): void {
    // When Gemini is disconnected, check if we have a local model loaded
    // For now, we'll set to false assuming no local model
    this._isModelLoaded$.next(false);
    this._currentModel$.next(null);
    console.log('[AiChatService] Gemini disconnected');
  }

  /**
   * Notify that OpenAI has been connected.
   * Updates the model loaded status for the UI.
   */
  notifyOpenAiConnected(modelId: string): void {
    console.log('[AiChatService] notifyOpenAiConnected called with modelId:', modelId);
    console.log('[AiChatService] Current isModelLoaded value before update:', this._isModelLoaded$.getValue());

    // When OpenAI is connected, we treat it as a "loaded" model
    this._isModelLoaded$.next(true);
    this._currentModel$.next(`OpenAI: ${modelId}`);

    console.log('[AiChatService] OpenAI connected:', modelId);
    console.log('[AiChatService] isModelLoaded value after update:', this._isModelLoaded$.getValue());
    console.log('[AiChatService] currentModel value after update:', this._currentModel$.getValue());
  }

  /**
   * Notify that OpenAI has been disconnected.
   */
  notifyOpenAiDisconnected(): void {
    // When OpenAI is disconnected, check if we have a local model loaded
    // For now, we'll set to false assuming no local model
    this._isModelLoaded$.next(false);
    this._currentModel$.next(null);
    console.log('[AiChatService] OpenAI disconnected');
  }

  // Copilot CLI methods
  checkCopilotCliConfiguration(): Observable<any> {
    return this.http.get('/api/copilotcli/configured');
  }

  getCopilotCliModels(): Observable<any[]> {
    return this.getModelsByProvider('CopilotCli').pipe(
      map((response: any) => response.models || [])
    );
  }

  checkClaudeCodeConfiguration(): Observable<any> {
    return this.http.get('/api/claudecode/configured');
  }

  /**
   * Modelli di Claude Code. Passa dall'endpoint generico per tipo di provider: la lista è
   * dichiarata lato server (il CLI non espone un comando per elencarla) e sono alias
   * — `sonnet`, `opus`, `haiku` — che puntano sempre all'ultima versione della famiglia.
   */
  getClaudeCodeModels(): Observable<any[]> {
    return this.getModelsByProvider('ClaudeCode').pipe(
      map((response: any) => response.models || [])
    );
  }

  getCopilotCliSystemPrompt(): Observable<any> {
    return this.http.get('/api/copilotcli/system-prompt');
  }

  setCopilotCliSystemPrompt(systemPrompt: string): Observable<any> {
    return this.http.post('/api/copilotcli/system-prompt', { systemPrompt });
  }

  /** Cached models from DB — populated by getCachedModels() */
  private _cachedModels: { value: string; label: string }[] | null = null;
  private _refreshInFlight: Observable<any> | null = null;

  get cachedModels() { return this._cachedModels; }

  /**
   * Load models from the DB cache (instant, no Copilot CLI call).
   */
  getCachedModels(): Observable<{ value: string; label: string }[]> {
    if (this._cachedModels?.length) {
      return of(this._cachedModels);
    }
    return this.http.get<any>('/api/aimodels/cached').pipe(
      map(response => {
        const models = (response?.models || []).map((m: any) => ({
          value: m.id || m.modelId,
          label: m.name || m.id || m.modelId
        }));
        this._cachedModels = models;
        return models;
      })
    );
  }

  /**
   * I modelli Copilot salvati (tabella AvailableModel, solo provider CopilotCli): istantaneo,
   * nessuna chiamata al CLI. Niente cache in memoria: la tabella e' gia' il posto veloce, e una
   * copia qui dovrebbe essere invalidata a ogni aggiornamento. Un errore arriva come errore, non
   * come lista vuota: "nessun modello" e "non riesco a leggere i modelli" sono cose diverse.
   */
  getCopilotChatModels(): Observable<{ id: string; name: string }[]> {
    return this.http.get<any>('/api/aimodels/cached', { params: { provider: 'CopilotCli' } }).pipe(
      map(response => (response?.models || []).map((m: any) => ({ id: m.id, name: m.name || m.id })))
    );
  }

  /**
   * Refresh models via Copilot CLI discovery (slow, ~5s).
   * Deduplicates concurrent calls. Updates DB cache on the backend.
   */
  /**
   * Perché Copilot non ha dato i suoi modelli, con le parole del servizio. Una lista vuota da sola
   * sembra «Copilot non c'è»: chi ascolta qui lo dice all'utente.
   */
  readonly copilotProblem$ = new Subject<string>();

  refreshCopilotCliModels(): Observable<any> {
    if (this._refreshInFlight) {
      return this._refreshInFlight;
    }
    this._refreshInFlight = this.http.post('/api/copilotcli/refresh-models', {}).pipe(
      tap((response: any) => {
        // Il servizio dice perché la CLI non si è lasciata leggere (per esempio: nessun accesso fatto).
        if (response?.problem) this.copilotProblem$.next(response.problem);
        const modelList = response?.models || [];
        if (modelList.length) {
          this._cachedModels = modelList.map((m: any) => ({
            value: m.id || m.Id || m,
            label: m.name || m.Name || m.id || m.Id || m
          }));
        }
      }),
      finalize(() => { this._refreshInFlight = null; }),
      shareReplay(1)
    );
    return this._refreshInFlight;
  }

  /**
   * I modelli di Claude Code salvati (AvailableModel, provider ClaudeCode), con la descrizione che il
   * CLI dà a ciascuno. Istantaneo. Come per Copilot, un errore arriva come errore e non come lista vuota.
   */
  getClaudeCodeChatModels(): Observable<{ id: string; name: string; description: string | null }[]> {
    return this.http.get<any>('/api/aimodels/cached', { params: { provider: 'ClaudeCode' } }).pipe(
      map(response => (response?.models || []).map((m: any) => ({
        id: m.id, name: m.name || m.id, description: m.description || null
      })))
    );
  }

  private _claudeRefreshInFlight: Observable<any> | null = null;

  /** Chiede al CLI i modelli di questo account (initialize, nessun token) e li salva. Chiamate concorrenti condivise. */
  refreshClaudeCodeModels(): Observable<any> {
    if (this._claudeRefreshInFlight) {
      return this._claudeRefreshInFlight;
    }
    this._claudeRefreshInFlight = this.http.post('/api/claudecode/refresh-models', {}).pipe(
      finalize(() => { this._claudeRefreshInFlight = null; }),
      shareReplay(1)
    );
    return this._claudeRefreshInFlight;
  }

  /**
   * I modelli di opencode salvati (AvailableModel, provider OpenCode). Istantaneo: se la tabella
   * è vuota tocca al refresh, che accende il server.
   */
  getOpenCodeChatModels(): Observable<{ id: string; name: string; description: string | null }[]> {
    return this.http.get<any>('/api/aimodels/cached', { params: { provider: 'OpenCode' } }).pipe(
      map(response => (response?.models || []).map((m: any) => ({
        id: m.id, name: m.name || m.id, description: m.description || null
      })))
    );
  }

  private _openCodeRefreshInFlight: Observable<any> | null = null;

  /** Chiede al server i modelli dei provider collegati e li salva. Chiamate concorrenti condivise. */
  refreshOpenCodeModels(): Observable<any> {
    if (this._openCodeRefreshInFlight) {
      return this._openCodeRefreshInFlight;
    }
    this._openCodeRefreshInFlight = this.http.post('/api/opencode/refresh-models', {}).pipe(
      finalize(() => { this._openCodeRefreshInFlight = null; }),
      shareReplay(1)
    );
    return this._openCodeRefreshInFlight;
  }

  /** I modelli di Codex salvati (AvailableModel, provider Codex). Istantaneo: se la tabella è vuota tocca al refresh. */
  getCodexChatModels(): Observable<{ id: string; name: string; description: string | null }[]> {
    return this.http.get<any>('/api/aimodels/cached', { params: { provider: 'Codex' } }).pipe(
      map(response => (response?.models || []).map((m: any) => ({
        id: m.id, name: m.name || m.id, description: m.description || null
      })))
    );
  }

  private _codexRefreshInFlight: Observable<any> | null = null;

  /** Chiede a Codex i modelli dell'account e li salva (`defaultModel` = il predefinito dichiarato). Chiamate concorrenti condivise. */
  refreshCodexModels(): Observable<any> {
    if (this._codexRefreshInFlight) {
      return this._codexRefreshInFlight;
    }
    this._codexRefreshInFlight = this.http.post('/api/codex/refresh-models', {}).pipe(
      finalize(() => { this._codexRefreshInFlight = null; }),
      shareReplay(1)
    );
    return this._codexRefreshInFlight;
  }

  /**
   * I modelli salvati di un motore per id (`claude`, `copilot`, `opencode`, `codex`), per le finestre che scelgono il
   * motore (lancio degli agenti, ambiente di sviluppo). Un motore sconosciuto è un errore, mai un altro motore al suo
   * posto (D10 dello sprint 2026-11-28-Motore-Codex: prima l'ultimo ramo cadeva su opencode).
   */
  getChatModelsFor(engine: string): Observable<{ id: string; name: string; description?: string | null }[]> {
    switch (engine) {
      case 'claude': return this.getClaudeCodeChatModels();
      case 'copilot': return this.getCopilotChatModels();
      case 'opencode': return this.getOpenCodeChatModels();
      case 'codex': return this.getCodexChatModels();
      default: return throwError(() => new Error(`Motore sconosciuto: ${engine}`));
    }
  }

  /** Chiede al motore i suoi modelli e li salva: gemello di {@link getChatModelsFor}. */
  refreshModelsFor(engine: string): Observable<unknown> {
    switch (engine) {
      case 'claude': return this.refreshClaudeCodeModels();
      case 'copilot': return this.refreshCopilotCliModels();
      case 'opencode': return this.refreshOpenCodeModels();
      case 'codex': return this.refreshCodexModels();
      default: return throwError(() => new Error(`Motore sconosciuto: ${engine}`));
    }
  }

  notifyCodexConnected(modelId: string | null): void {
    this._isModelLoaded$.next(true);
    // null = il predefinito dell'account: dirlo, invece di stampare "null".
    this._currentModel$.next(`Codex: ${modelId || 'predefinito'}`);
  }

  notifyCodexDisconnected(): void {
    this._isModelLoaded$.next(false);
    this._currentModel$.next(null);
    this._codexUsage$.next(null);
  }

  notifyCopilotCliConnected(modelId: string | null): void {
    console.log('[AiChatService] notifyCopilotCliConnected called with modelId:', modelId);
    this._isModelLoaded$.next(true);
    // null = il modello lo sceglie il CLI: dirlo, invece di stampare "null".
    this._currentModel$.next(`CopilotCli: ${modelId || 'auto'}`);
    console.log('[AiChatService] CopilotCli connected:', modelId);
  }

  notifyCopilotCliDisconnected(): void {
    this._isModelLoaded$.next(false);
    this._currentModel$.next(null);
    console.log('[AiChatService] CopilotCli disconnected');
  }

  notifyClaudeCodeConnected(modelId: string): void {
    console.log('[AiChatService] notifyClaudeCodeConnected con modelId:', modelId);
    this._isModelLoaded$.next(true);
    this._currentModel$.next(`ClaudeCode: ${modelId}`);
  }

  notifyOpenCodeConnected(modelId: string | null): void {
    console.log('[AiChatService] notifyOpenCodeConnected con modelId:', modelId);
    this._isModelLoaded$.next(true);
    // null = lo sceglie il server: dirlo, invece di stampare "null".
    this._currentModel$.next(`opencode: ${modelId || 'default del server'}`);
  }

  notifyOpenCodeDisconnected(): void {
    this._isModelLoaded$.next(false);
    this._currentModel$.next(null);
    console.log('[AiChatService] opencode disconnesso');
  }

  notifyClaudeCodeDisconnected(): void {
    this._isModelLoaded$.next(false);
    this._currentModel$.next(null);
    // Il consuntivo si riferisce a una sessione che non c'è più: lasciarlo a video
    // farebbe credere che quei numeri riguardino ancora la chat aperta.
    this._claudeUsage$.next(null);
    console.log('[AiChatService] ClaudeCode disconnesso');
  }


  /**
   * Set the current document context for AI.
   * This allows context-aware operations like "add a section" without specifying the file.
   * @param filePath Relative path to the current document (from workspace root)
   */
  setCurrentDocument(filePath: string | null): void {
    console.log('[AiChatService] setCurrentDocument called with:', filePath);

    // Update local state
    this._currentDocument$.next(filePath);

    // Notify backend via SignalR
    if (this.hubConnection.state === 'Connected' && filePath) {
      this.hubConnection.invoke('SetCurrentDocument', filePath)
        .then(() => {
          console.log('[AiChatService] SetCurrentDocument sent to backend:', filePath);
        })
        .catch(err => {
          console.error('[AiChatService] Error calling SetCurrentDocument:', err);
        });
    }
  }

  /**
   * Edit a user message and regenerate the conversation from that point.
   * All messages after the edited message will be removed.
   * @param messageIndex Index of the message in the conversation history (0-based)
   * @param newContent New content for the message
   */
  /**
   * «Modifica e rigenera» un messaggio dell'utente. Lo stato lo tiene il servizio, come in sendMessage: la conversazione
   * si tronca dopo quel messaggio, il segnaposto della risposta è quello in streaming (i pezzi arrivano lì), e lo Stop
   * funziona. L'indice per il servizio conta solo i messaggi della storia (utente e risposte), non quelli di sistema.
   * Prima (14/11/2026, dal cliente) la chiamata mandava 2 argomenti a un metodo che ne ha 3: SignalR la rifiutava e la
   * chat restava ferma su un segnaposto vuoto.
   */
  editAndRegenerateMessage(messageId: string, newContent: string): void {
    if (this._isStreaming$.value) {
      this.addMessage('system', this.translate.instant('AI_CHAT.EDIT_WHILE_STREAMING'));
      return;
    }
    if (this.hubConnection.state !== 'Connected') {
      this.addMessage('system', this.translate.instant('AI_CHAT.EDIT_NOT_CONNECTED'));
      return;
    }
    const all = this._messages$.value;
    const index = all.findIndex(m => m.id === messageId);
    if (index === -1 || all[index].role !== 'user') {
      this.addMessage('system', this.translate.instant('AI_CHAT.EDIT_NOT_FOUND'));
      return;
    }
    const historyIndex = all.slice(0, index).filter(m => m.role !== 'system').length;

    const kept = all.slice(0, index + 1);
    kept[index] = { ...kept[index], content: newContent };
    const assistantMessageId = this.generateMessageId();
    this.currentStreamingMessageId = assistantMessageId;
    kept.push({ id: assistantMessageId, role: 'assistant', content: '', timestamp: new Date(), isStreaming: true,
                providerType: this.currentStreamingProviderType ?? undefined });
    this._messages$.next(kept);

    this._isStreaming$.next(true);
    this.hubConnection.invoke('EditAndRegenerateFromMessage', historyIndex, newContent, 'default')
      .catch(err => {
        console.error('[AiChatService] EditAndRegenerateFromMessage failed:', err);
        this.finalizeStreamingMessage();
        this.addMessage('system', this.translate.instant('AI_CHAT.EDIT_FAILED', { error: String(err) }));
        this._isStreaming$.next(false);
      });
  }

  ngOnDestroy(): void {
    if (this.hubConnection) {
      this.hubConnection.stop();
    }
  }
}