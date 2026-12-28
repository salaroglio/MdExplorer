import { Injectable, Injector, SecurityContext } from '@angular/core';
import { DomSanitizer } from '@angular/platform-browser';
import { marked } from 'marked';
import { NavigationEnd, Router } from '@angular/router';
import { BehaviorSubject, Observable, Subscription, combineLatest, firstValueFrom, map, Subject } from 'rxjs';
import { filter, skip, take } from 'rxjs/operators';
import { TranslateService } from '@ngx-translate/core';
import { ProjectsService } from '../md-explorer/services/projects.service';
import {
  MarkAction,
  MarkContext,
  MarkFolderContext,
  MarkInputContext,
  MarkInputHandler,
  MarkLesson,
  MarkState,
  MarkStep,
  SpotlightRect,
} from './mark-types';
import { buildLessonRegistry, MICRO_TIPS, MICRO_TIPS_DONE, WELCOME_TOUR } from './lessons';
import { buildFolderActions } from './lessons/folder-actions';
import { INPUT_HANDLER_TYPES } from './handlers';
import { AiChatService } from '../services/ai-chat.service';
import { MdServerMessagesService } from '../signalR/services/server-messages.service';
import { SetupGuideService } from '../components/setup-guide/setup-guide.service';
import { PastedImage, MarkActionsService } from './mark-actions.service';

const COMPLETED_KEY_PREFIX = 'mark.lesson.';
const DEFAULT_STEP_DURATION_MS = 1700;
const NEXT_TIP_INDEX_KEY = 'mark.nextTipIndex';
/**
 * Independent flag for the welcome-tour autostart guard. Kept SEPARATE
 * from the markLessonCompleted flags because the welcome-tour now lives
 * in the micro-tip rotation (so it must remain re-surfaceable), but it
 * still must auto-play exactly once on the very-first MDE launch.
 */
const WELCOME_AUTO_SHOWN_KEY = 'mark.welcomeAutoShown';

/** Un documento di cui Mark guarda le immagini, o una sola immagine incollata. */
interface TidyJob { documentPath: string; pasted?: PastedImage; }

/**
 * MarkAssistantService — Mark's brain.
 *
 * Responsibilities:
 *   • State machine (hidden / playing / minimized).
 *   • Lesson playback (typewriter + spotlight + step pacing).
 *   • Context-awareness — hides Mark when the route leaves the lesson's context.
 *   • User input dispatch — runs registered handlers when the user writes back.
 *   • Auto-trigger of the welcome tour on the very first MDE launch.
 */
@Injectable({ providedIn: 'root' })
export class MarkAssistantService {
  // ── Public observable state (subscribed by the component) ────────────────
  private readonly _state = new BehaviorSubject<MarkState>('hidden');
  readonly state$: Observable<MarkState> = this._state.asObservable();
  get currentState(): MarkState { return this._state.getValue(); }

  private readonly _text = new BehaviorSubject<string>('');
  readonly text$: Observable<string> = this._text.asObservable();

  /**
   * Il testo di Mark reso in HTML. Vive qui e non nel componente perché le finestre
   * che lo mostrano sono DUE: quella agganciata e quella staccata in un BrowserWindow
   * a sé. Con due conversioni separate le due finestre finirebbero per divergere —
   * ed è già successo: la finestra staccata mostrava markdown grezzo mentre l'altra
   * lo rendeva.
   */
  readonly renderedText$: Observable<string> = this._text.pipe(map(t => this.renderMarkdown(t)));

  private readonly _staticMode = new BehaviorSubject<boolean>(false);
  readonly staticMode$: Observable<boolean> = this._staticMode.asObservable();

  private readonly _spotlight = new BehaviorSubject<SpotlightRect | null>(null);
  readonly spotlight$: Observable<SpotlightRect | null> = this._spotlight.asObservable();

  private readonly _dim = new BehaviorSubject<boolean>(false);
  readonly dim$: Observable<boolean> = this._dim.asObservable();

  private readonly _continueArrow = new BehaviorSubject<boolean>(false);
  readonly continueArrow$: Observable<boolean> = this._continueArrow.asObservable();

  /** True while waiting for an input handler's response (typewriter still going). */
  private readonly _isResponding = new BehaviorSubject<boolean>(false);
  readonly isResponding$: Observable<boolean> = this._isResponding.asObservable();

  /**
   * Cronaca di cosa Mark sta facendo mentre non ha ancora una risposta.
   * Vive in un fumetto separato, FUORI dalla box: dentro ci va solo la risposta
   * ufficiale. Tenerli separati evita che il processo si confonda col risultato —
   * finché stavano nello stesso posto, l'ultima riga di cronaca poteva essere
   * scambiata per una risposta.
   */
  private readonly _thinking = new BehaviorSubject<string[]>([]);
  readonly thinking$: Observable<string[]> = this._thinking.asObservable();

  /**
   * Action buttons for the current step (when set, the lesson loop is paused
   * waiting for the user to click one). The component renders these below
   * the dialog text.
   */
  private readonly _actions = new BehaviorSubject<MarkAction[] | null>(null);
  /** Chiede al componente di mettere il cursore nella casella (conversazione sul grafo: si comincia scrivendo). */
  private readonly _focusInput = new Subject<void>();
  readonly focusInput$: Observable<void> = this._focusInput.asObservable();
  readonly actions$: Observable<MarkAction[] | null> = this._actions.asObservable();

  /**
   * True when Mark is detached into a separate Electron BrowserWindow.
   * While undocked, the in-app overlay hides itself and the service
   * forwards every state emit to the floating window via Electron IPC.
   */
  private readonly _isUndocked = new BehaviorSubject<boolean>(false);
  readonly isUndocked$: Observable<boolean> = this._isUndocked.asObservable();
  get isUndocked(): boolean { return this._isUndocked.getValue(); }

  // ── Internal ─────────────────────────────────────────────────────────────
  private abortFlag = false;
  private autoStartChecked = false;
  private currentLesson: MarkLesson | null = null;
  private inputHandlers: MarkInputHandler[] = [];
  /** Selector of the element the spotlight is currently anchored to. */
  private currentSpotlightSelector: string | null = null;
  /** RAF batching guard for spotlight recompute on scroll/resize. */
  private rafScheduled = false;
  /** Active subscriptions while undocked — disposed on redock. */
  private undockSubs: Subscription[] = [];
  /** Cleanup callbacks for Electron IPC listeners. */
  private undockCleanups: Array<() => void> = [];
  /** Resolver for the in-flight "wait for the user to click an action" promise. */
  private actionResolve: ((picked: MarkAction | null) => void) | null = null;

  /** Lesson registry built once at construction (includes dynamic ones like idle-menu). */
  private readonly lessonRegistry: { [id: string]: MarkLesson };

  /** Subscription to the SignalR folder-summarizer progress stream (active during a job). */
  private folderProgressSub: Subscription | null = null;
  private tidyProgressSub: Subscription | null = null;
  /** I commenti di Mark su un documento convertito, scritti uno dopo l'altro anche se arrivano ravvicinati. */
  private tidyQueue: Promise<void> = Promise.resolve();

  /** Subscription to the SignalR diagram-explanation stream (active while explaining a box). */
  private diagramSub: Subscription | null = null;

  /**
   * Volatile per-session cache of the explanations already produced, keyed by
   * document + box. Nothing is written to disk: close the document and it is gone,
   * which also means there is no staleness to invalidate. Re-selecting a box
   * re-shows the answer instead of paying for it twice.
   */
  private readonly diagramAnswers = new Map<string, string>();

  /** Box currently being explained — chunks arriving for any other box are ignored. */
  private diagramBoxInFlight: string | null = null;

  /**
   * True once the model has started answering. Until then the dialog shows the
   * running commentary ("leggo il documento…", "chiedo a…"); after the first word
   * of the real answer the commentary must never overwrite it again.
   */
  private diagramAnswerStarted = false;

  /** Timer che dissolve il fumetto dopo la risposta. */
  private thinkingTimer: any = null;

  /**
   * Conversazione su un box aperta: documento e nome del box. Finché c'è, quello
   * che l'utente scrive nella casella è una domanda di seguito su QUEL box, non
   * un input per gli handler delle lezioni.
   */
  private diagramConversation: { documentPath: string; boxName: string } | null = null;

  get hasDiagramConversation(): boolean { return this.diagramConversation !== null; }

  /**
   * Chi inoltra le domande di seguito. Lo registra MarkDiagramService alla sua
   * costruzione, invece di essere questo servizio a cercarselo.
   *
   * La dipendenza è invertita apposta: MarkDiagramService ha già bisogno di
   * MarkAssistantService, e se anche l'inverso fosse vero i due file si
   * importerebbero a vicenda. Un ciclo di import fa sì che uno dei due, durante
   * la valutazione dei decoratori, veda l'altro come `undefined` — e Angular si
   * ritroverebbe un tipo indefinito nei metadati del costruttore. Con la
   * registrazione il ciclo non esiste proprio.
   */
  private diagramFollowUpSender: ((question: string) => void) | null = null;

  registerDiagramFollowUpSender(send: (question: string) => void): void {
    this.diagramFollowUpSender = send;
  }

  /** Registrate dallo stesso servizio, per la stessa ragione: niente ciclo di import. */
  private diagramApplyEdit: (() => void) | null = null;
  private diagramDiscardEdit: (() => void) | null = null;

  registerDiagramEditActions(apply: () => void, discard: () => void): void {
    this.diagramApplyEdit = apply;
    this.diagramDiscardEdit = discard;
  }

  /** «Nuova conversazione» on the document's diagram session: registered by MarkDiagramService, same reason. */
  private diagramNewConversation: (() => void) | null = null;

  registerDiagramNewConversation(reset: () => void): void {
    this.diagramNewConversation = reset;
  }

  /**
   * A box of a document is explained in the document's own session on the server (sprint
   * 2026-09-29-Motore-LLM-Unico, D8), which the user can start again; a point of a slide in the tab's.
   */
  private diagramKind: 'box' | 'point' = 'box';

  constructor(
    private translate: TranslateService,
    private projectsService: ProjectsService,
    private router: Router,
    private injector: Injector,
    private serverMessages: MdServerMessagesService,
    private markActions: MarkActionsService,
    private sanitizer: DomSanitizer,
  ) {
    this.lessonRegistry = buildLessonRegistry({
      launch: (id: string) => this.launch(id),
      launchNextMicroTip: () => this.launchNextMicroTip(),
      setHarnessForPath: (path: string, harness: string) => this.projectsService.setHarnessForPath(path, harness),
      createFromTemplateAndOpen: async (path: string, templateUrl: string, language: string) => {
        await this.projectsService.createFromTemplate({ path, templateUrl, language });
        this.projectsService.setNewFolderProject(path);
      },
      currentLanguage: () => this.translate.currentLang || this.translate.defaultLang || 'en',
    });
    this.registerInputHandlers();
    this.subscribeRouteChanges();
    this.subscribeViewportChanges();
    this.checkAutoStart();
  }

  // ── Electron undock / redock ─────────────────────────────────────────────

  /** True if the Electron preload exposes the undock API (running inside Electron shell). */
  get canUndock(): boolean {
    return !!(window as any)?.electronAPI?.mark;
  }

  /**
   * Detach Mark into a separate Electron BrowserWindow. State stays here
   * (the lesson keeps running in this renderer); we just push every
   * observable change to the floating window via IPC, and route user
   * input back through submitUserInput().
   */
  async undock(): Promise<void> {
    if (!this.canUndock) return;
    if (this.isUndocked) return;
    const api = (window as any).electronAPI.mark;

    // Open the floating window with an initial state snapshot
    await api.undock(this.snapshotState());
    this._isUndocked.next(true);

    // Forward every subsequent state change to the mark-window. We watch all
    // observables that drive a visible piece of the dialog UI (text, static
    // mode, responding flag, action buttons, continue arrow, state) so the
    // floating window stays in lock-step with what would be on screen if Mark
    // were still docked. Without actions$/continueArrow$/state$ in this list
    // an undock during an active "Prosegui" step would strand the user — the
    // dialog text would be there but the button to advance wouldn't.
    const sub = combineLatest([
      this.text$,
      this.staticMode$,
      this.isResponding$,
      this.actions$,
      this.continueArrow$,
      this.state$,
      // Senza questo, la cronaca del pensiero resterebbe ferma alla prima riga
      // nella finestra staccata: e' li' che l'attesa sembra un guasto.
      this.thinking$,
    ]).subscribe(() => {
      api.pushState(this.snapshotState());
    });
    this.undockSubs.push(sub);

    // Route user input typed in the mark-window back into the dispatch chain
    this.undockCleanups.push(api.onUserInput((text: string) => {
      this.submitUserInput(text);
    }));

    // Action button clicks in the mark-window come back here so the lesson
    // loop's waitForAction() resolves and the handler runs.
    if (typeof api.onActionSubmit === 'function') {
      this.undockCleanups.push(api.onActionSubmit((index: number) => {
        this.submitAction(index);
      }));
    }

    // If the mark-window is closed externally (Alt+F4, OS gesture, redock btn).
    // Idempotent — multiple firings are silently ignored.
    this.undockCleanups.push(api.onClose(() => {
      if (!this._isUndocked.getValue()) return;
      this.cleanupUndockSubs();
      this._isUndocked.next(false);
    }));
  }

  /** Re-attach Mark to the main MDE window. */
  redock(): void {
    if (!this.canUndock) return;
    if (!this._isUndocked.getValue()) return;
    const api = (window as any).electronAPI.mark;
    api.redock();   // the 'onClose' listener above will flip _isUndocked back
  }

  /** Tear down all undock-time subscriptions and IPC listeners. */
  private cleanupUndockSubs(): void {
    this.undockSubs.forEach(s => s.unsubscribe());
    this.undockSubs = [];
    this.undockCleanups.forEach(fn => { try { fn(); } catch { /* noop */ } });
    this.undockCleanups = [];
  }

  /** Serialize the visible state for the standalone mark-window.
   *
   * Action labels are pre-translated here because the mark-window is a static
   * HTML page without ngx-translate — it just renders whatever strings the
   * snapshot carries. The handler stays on this side; the window only
   * reports back the picked index.
   */
  private snapshotState(): {
    text: string;
    staticMode: boolean;
    isResponding: boolean;
    state: MarkState;
    continueArrow: boolean;
    actions: { label: string; icon?: string }[] | null;
    transmittingLabel: string;
    inputPlaceholder: string;
    html: string;
    thinking: string[];
  } {
    const rawActions = this._actions.getValue();
    const actions = rawActions
      ? rawActions.map(a => ({
          label: this.translate.instant(a.labelKey),
          icon: a.icon,
        }))
      : null;
    return {
      text: this._text.getValue(),
      staticMode: this._staticMode.getValue(),
      isResponding: this._isResponding.getValue(),
      state: this._state.getValue(),
      continueArrow: this._continueArrow.getValue(),
      actions,
      transmittingLabel: this.translate.instant('MARK.TRANSMITTING'),
      inputPlaceholder: this.translate.instant('MARK.INPUT.PLACEHOLDER'),
      // La finestra staccata riceve l'HTML gia' pronto e gia' sanificato: non deve
      // avere una propria copia di marked, e non puo' divergere da quella agganciata.
      html: this.renderMarkdown(this._text.getValue()),
      thinking: this._thinking.getValue(),
    };
  }

  // ── Spotlight reactive anchoring ─────────────────────────────────────────

  /**
   * Re-read the current target's bounding rect when the viewport changes
   * (resize or scroll, including scrolls happening on inner containers
   * thanks to the capture-phase scroll listener). Coordinates flow back
   * through the spotlight$ observable, so the highlight box follows the
   * card even when the layout shifts.
   */
  private subscribeViewportChanges(): void {
    window.addEventListener('resize', this.scheduleSpotlightRecompute, { passive: true });
    // capture phase catches scrolls on any nested scrollable container
    window.addEventListener('scroll', this.scheduleSpotlightRecompute, { passive: true, capture: true });
  }

  private scheduleSpotlightRecompute = (): void => {
    if (this.rafScheduled) return;
    if (!this.currentSpotlightSelector) return;
    this.rafScheduled = true;
    requestAnimationFrame(() => {
      this.rafScheduled = false;
      this.recomputeSpotlight();
    });
  };

  private recomputeSpotlight(): void {
    if (!this.currentSpotlightSelector) return;
    const target = document.querySelector(this.currentSpotlightSelector) as HTMLElement | null;
    if (!target) {
      this._spotlight.next(null);
      return;
    }
    const r = target.getBoundingClientRect();
    this._spotlight.next({
      top: r.top, left: r.left, width: r.width, height: r.height, right: r.right,
    });
  }

  // ── Handler registry ─────────────────────────────────────────────────────

  /**
   * Resolves all handler classes from the registry via DI, then sorts them
   * by priority (descending). Higher-priority handlers are consulted first.
   */
  private registerInputHandlers(): void {
    const handlers = INPUT_HANDLER_TYPES.map(t => this.injector.get(t));
    handlers.sort((a, b) => b.priority - a.priority);
    this.inputHandlers = handlers;
  }

  // ── Context-awareness ────────────────────────────────────────────────────

  /**
   * When the user navigates away from the active lesson's context, Mark
   * disappears entirely (clears even the minimized badge). The "?" in the
   * title-bar always brings him back on demand.
   */
  private subscribeRouteChanges(): void {
    this.router.events.pipe(
      filter(e => e instanceof NavigationEnd)
    ).subscribe((e: NavigationEnd) => {
      if (this.currentState === 'hidden') return;
      const ctx = this.currentLesson?.context ?? 'always';
      if (!this.isContextActive(ctx, e.urlAfterRedirects)) {
        this.hide();
      }
    });
  }

  private isContextActive(ctx: MarkContext, url: string): boolean {
    if (ctx === 'always') return true;
    if (ctx === 'projects-page') {
      return url === '/projects' || url.startsWith('/projects/');
    }
    if (ctx === 'main') return url.startsWith('/main');
    return false;
  }

  // ── Auto-start on first MDE launch ────────────────────────────────────────

  /**
   * Auto-start the welcome tour the very first time the user lands on
   * the projects page with zero projects. Uses the dedicated
   * WELCOME_AUTO_SHOWN_KEY flag (NOT the per-lesson completion key)
   * because welcome-tour is re-runnable from the micro-tip rotation.
   */
  private checkAutoStart(): void {
    // mdProjects is a BehaviorSubject seeded with [] at service construction.
    // skip(1) ignores that init emit and waits for the first real fetch result
    // (triggered by ProjectsComponent.ngOnInit -> fetchProjects()).
    this.projectsService.mdProjects.pipe(
      skip(1),
      filter(p => p !== null && p !== undefined),
      take(1)
    ).subscribe(async projects => {
      if (this.autoStartChecked) return;
      this.autoStartChecked = true;
      const hasNoProjects = !projects || projects.length === 0;
      if (!hasNoProjects) return;
      // Prima «Che cosa installare», poi il tour (19/11/2026): senza un motore Mark non risponde, e due presentazioni
      // insieme sono troppe. La pagina si apre da sola una volta sola (segno nel DB del servizio); il tour aspetta che la si chiuda.
      await this.injector.get(SetupGuideService).showIfFirstRun();
      if (localStorage.getItem(WELCOME_AUTO_SHOWN_KEY) === 'true') return;
      // Wait a moment for the projects page to be fully rendered so [data-test] anchors exist
      setTimeout(() => {
        if (document.querySelector('[data-test="new-folder-button"]')) {
          // Mark the welcome as auto-shown BEFORE launching so it doesn't
          // re-trigger on a second mdProjects emit, and bump nextTipIndex
          // past the welcome itself so the very-first "Prosegui" surfaces
          // the next pill, not a replay of the tour the user just saw.
          localStorage.setItem(WELCOME_AUTO_SHOWN_KEY, 'true');
          if (this.readNextTipIndex() === 0) {
            this.writeNextTipIndex(1);
          }
          this.launch(WELCOME_TOUR.id);
        }
      }, 1000);
    });
  }

  isLessonCompleted(id: string): boolean {
    return localStorage.getItem(COMPLETED_KEY_PREFIX + id) === 'true';
  }

  private markLessonCompleted(id: string): void {
    localStorage.setItem(COMPLETED_KEY_PREFIX + id, 'true');
  }

  // ── Public API ───────────────────────────────────────────────────────────

  /**
   * Start (or restart) a lesson. Aborts any running lesson.
   * Safe to call from anywhere (title-bar button, internal auto-trigger, etc.).
   */
  async launch(lessonId: string): Promise<void> {
    const lesson = this.lessonRegistry[lessonId];
    if (!lesson) {
      console.warn('[Mark] Unknown lesson id:', lessonId);
      return;
    }

    // Mark passa a un altro compito: la conversazione sul box e' chiusa. Senza
    // questo, cio' che l'utente scrive durante una lezione verrebbe inoltrato
    // come domanda su un diagramma che non sta piu' guardando.
    this.diagramConversation = null;
    this.diagramSub?.unsubscribe();
    this.diagramSub = null;
    this.clearThinkingTimer();
    this._thinking.next([]);

    // Abort any in-flight run
    this.abortFlag = true;
    await this.sleep(80);
    this.abortFlag = false;

    this.currentLesson = lesson;

    // Reset visual state
    this.currentSpotlightSelector = null;
    this._spotlight.next(null);
    this._text.next('');
    this._staticMode.next(false);
    this._continueArrow.next(false);
    this._isResponding.next(false);
    this._actions.next(null);
    this.actionResolve = null;

    // 1. Dim — opt-out for "watch-along" lessons (e.g. demo-clone-tour) so
    // the spotlight cutout doesn't obscure the dialog Mark is auto-filling.
    const useDim = lesson.dim !== false;
    this._state.next('playing');
    this._dim.next(useDim);
    await this.sleep(500);
    if (this.abortFlag) return;

    // 2. Slide-in (CSS transition is triggered by state change)
    await this.sleep(700);
    if (this.abortFlag) return;

    // 3. Static prefix
    if (lesson.withStatic !== false) {
      const staticTxt = await this.translateKey('MARK.TOUR.WELCOME.STATIC');
      this._staticMode.next(true);
      this._text.next(staticTxt);
      await this.sleep(500);
      if (this.abortFlag) return;
      this._staticMode.next(false);
    }

    // 4. Iterate steps
    for (const declared of lesson.steps) {
      if (this.abortFlag) return;

      // A step may be decided only now (see MarkStep.resolve): it overrides its own text and
      // buttons, or drops out of this run.
      let step: MarkStep = declared;
      if (declared.resolve) {
        const resolved = declared.resolve();
        if (resolved === null) continue;
        step = { ...declared, ...resolved };
      }

      // Place spotlight (anchored — recomputeSpotlight() will keep it in sync
      // with the target as the user scrolls or resizes the window).
      // For lessons opted out of dim (watch-along tours) we suppress the
      // spotlight entirely — its huge box-shadow IS the darkening, and on
      // a Material dialog with single-input targets it would also produce
      // tiny off-centre highlights.
      this.currentSpotlightSelector = useDim ? (step.targetSelector ?? null) : null;
      if (useDim && step.targetSelector) {
        if (!document.querySelector(step.targetSelector)) {
          console.warn('[Mark] Spotlight target not found:', step.targetSelector);
        }
        this.recomputeSpotlight();
      } else {
        this._spotlight.next(null);
      }

      // Typewriter the step text
      const text = await this.translateKey(step.textKey, step.textParams);
      await this.typewriter(text);
      if (this.abortFlag) return;

      // 3 cases for advancing past a step:
      //   (a) step.actions defined  → pause, render the buttons, wait for click
      //   (b) step.autoExecute      → run side-effect, then time-based advance
      //   (c) plain narrative step  → synthesize a "Continue" button
      //                                so the user paces the reading himself
      if (step.actions && step.actions.length > 0) {
        this._actions.next(step.actions);
        await this.waitForAction();
        this._actions.next(null);
        if (this.abortFlag) return;
        // Note: action handlers often call launch(otherLessonId) which sets
        // abortFlag → next iteration's check exits the loop. Skip trailing sleep.
        continue;
      }

      if (step.autoExecute) {
        try {
          await step.autoExecute();
        } catch (err) {
          console.warn('[Mark] autoExecute failed for step', step.textKey, err);
        }
        if (this.abortFlag) return;
        await this.sleep(step.durationMs ?? DEFAULT_STEP_DURATION_MS);
        continue;
      }

      // Narrative step (no actions, no autoExecute) — wait for user click on
      // a synthesized "Prosegui" button. No time-based advance: the user
      // reads at his own pace.
      this._actions.next([{ labelKey: 'MARK.PROSEGUI', icon: '▶', handler: () => { /* noop */ } }]);
      await this.waitForAction();
      this._actions.next(null);
      if (this.abortFlag) return;
    }

    // 5. Done — apply onCompleteNext transition.
    // Welcome and micro-tips chain into 'next-tip' (so Prosegui keeps
    // surfacing new pills); demo / done / menu fall back to 'minimize'.
    this.currentSpotlightSelector = null;
    this._spotlight.next(null);
    this._dim.next(false);
    this._text.next('');
    this._continueArrow.next(false);
    this._actions.next(null);
    if (lesson.markAsCompleted !== false) {
      this.markLessonCompleted(lesson.id);
    }
    if (lesson.onComplete) lesson.onComplete();

    const next = lesson.onCompleteNext ?? 'minimize';
    switch (next) {
      case 'next-tip':
        // Fire-and-forget — launchNextMicroTip() will pick the right tip
        // (or the "all done" closing lesson) and run it.
        this.launchNextMicroTip();
        break;
      case 'hide':
        this._state.next('hidden');
        break;
      case 'minimize':
      default:
        this._state.next('minimized');
        break;
    }
  }

  /**
   * Open Mark in idle/menu mode — shows the menu lesson where the user picks
   * what to do next (demo project clone, micro-tip "next", etc.).
   * Wired to the `?` button in the title-bar.
   */
  async openMenu(): Promise<void> {
    return this.launch('idle-menu');
  }

  // ── Folder context actions ───────────────────────────────────────────────

  /**
   * Summons Mark scoped to a folder (invoked from md-tree's context menu).
   * Builds the folder-actions lesson on demand — it can't be a static
   * registry entry because it carries the per-invocation folder context.
   */
  async launchFolderActions(ctx: MarkFolderContext): Promise<void> {
    const lesson = buildFolderActions(ctx, {
      runSummarize: () => this.startFolderSummarize(ctx),
    });
    this.lessonRegistry[lesson.id] = lesson;
    await this.launch(lesson.id);
  }

  /**
   * Starts the recursive "Riassumi documentazione" job and turns Mark's window
   * into a live progress display. Takes manual control of the dialog (aborts
   * the folder-actions lesson loop, same trick as submitUserInput) so the
   * lesson's natural completion can't minimize Mark mid-job.
   */
  private async startFolderSummarize(ctx: MarkFolderContext): Promise<void> {
    // Abort the folder-actions lesson loop BEFORE its first await so it bails
    // out at its abortFlag check instead of running to completion + minimize.
    this.abortFlag = true;
    await this.sleep(60);
    this.abortFlag = false;

    this.currentLesson = null;
    this.currentSpotlightSelector = null;
    this._spotlight.next(null);
    this._dim.next(false);
    this._staticMode.next(false);
    this._actions.next(null);
    this._continueArrow.next(false);
    this._isResponding.next(false);
    this.resolveAction(null);
    this._state.next('playing');

    const connectionId = this.serverMessages.connectionId;
    if (!connectionId) {
      await this.endFolderSummarize(this.translate.instant('MARK.FOLDER.PROGRESS.ERROR'));
      return;
    }

    // Subscribe to the progress stream BEFORE firing the POST so no event is missed.
    this.folderProgressSub?.unsubscribe();
    this.folderProgressSub = this.serverMessages.markFolderProgress$.subscribe(p => {
      this.onFolderProgress(p);
    });

    this._text.next(this.translate.instant('MARK.FOLDER.PROGRESS.STARTING'));

    this.markActions.summarizeFolder(ctx.folderFullPath, connectionId).subscribe({
      error: (err) => {
        console.warn('[Mark] summarize-folder request failed', err);
        const key = err?.status === 409
          ? 'MARK.FOLDER.PROGRESS.ALREADY_RUNNING'
          : 'MARK.FOLDER.PROGRESS.ERROR';
        this.endFolderSummarize(this.translate.instant(key));
      },
    });
  }

  /** Renders one progress event into Mark's dialog; terminal phases end the job. */
  private onFolderProgress(p: any): void {
    if (!p) return;
    // `toc-ready` is a side-channel only the md-tree consumes (to flip the
    // folder's hasToc icon live). Don't let it overwrite the dialog text —
    // the "generating-toc..." line should stay until the next real phase.
    if (p.phase === 'toc-ready') return;
    if (p.phase === 'done' || p.phase === 'error' || p.phase === 'cancelled') {
      this.endFolderSummarize(this.formatFolderProgress(p));
      return;
    }
    this._continueArrow.next(false);
    this._text.next(this.formatFolderProgress(p));
  }

  /** Tears down the progress subscription and typewriters the closing message. */
  private async endFolderSummarize(finalMessage: string): Promise<void> {
    this.folderProgressSub?.unsubscribe();
    this.folderProgressSub = null;
    await this.typewriter(finalMessage);
  }

  /** Builds the user-facing progress string for a structured progress event. */
  private formatFolderProgress(p: any): string {
    const t = (k: string, params?: any) => this.translate.instant(k, params);
    switch (p.phase) {
      case 'started':
        return t('MARK.FOLDER.PROGRESS.STARTING');
      case 'summarizing-doc':
        return t('MARK.FOLDER.PROGRESS.SUMMARIZING',
          { i: p.docIndex, n: p.docTotal, doc: p.docName });
      case 'skipped-doc':
        return t('MARK.FOLDER.PROGRESS.SKIPPED',
          { i: p.docIndex, n: p.docTotal, doc: p.docName });
      case 'generating-toc':
        return t('MARK.FOLDER.PROGRESS.GENERATING_TOC', { folder: p.folderName });
      case 'synthesizing-folder':
        return t('MARK.FOLDER.PROGRESS.SYNTHESIZING', { folder: p.folderName });
      case 'done':
        return t('MARK.FOLDER.PROGRESS.DONE',
          { summarized: p.summarized, skipped: p.skipped, tocs: p.tocs, synthesized: p.synthesized });
      case 'cancelled':
        return t('MARK.FOLDER.PROGRESS.CANCELLED');
      case 'error':
        // The project's engine cannot answer: the server says why (sprint 2026-09-29-Motore-LLM-Unico, D6).
        if (p.message === 'no-engine' && p.detail) return p.detail;
        return t('MARK.FOLDER.PROGRESS.ERROR');
      default:
        return this._text.getValue();
    }
  }

  // ──────────────────────────────────────────────────────────────────────
  //  Un documento appena convertito: Mark sistema le immagini e lo commenta
  // ──────────────────────────────────────────────────────────────────────

  /**
   * Dopo la conversione di un Word il servizio guarda le immagini una a una (schema → PlantUML, altrimenti
   * una descrizione ripiegata) e scrive subito nel documento; Mark compare e commenta ogni cosa che cambia,
   * senza chiedere conferma (sprint 2026-11-17-Mark-Sistema-Il-Documento-Convertito).
   *
   * Mark resta nascosto finché il servizio non dice che c'è qualcosa da fare: senza immagini o senza un
   * motore configurato non compare affatto.
   */
  beginDocumentTidy(documentPath: string, then: string[] = []): void {
    // Gli allegati convertiti insieme al documento: uno dopo l'altro, quando questo è finito.
    this.enqueueTidy([documentPath, ...then].filter(d => !!d).map(d => ({ documentPath: d })));
  }

  /** Un'immagine incollata: come dopo un Word, ma si guarda solo lei (28/12/2026). */
  beginPastedImageTidy(documentPath: string, pasted: PastedImage): void {
    this.enqueueTidy([{ documentPath, pasted }]);
  }

  // Il servizio fa un lavoro alla volta per finestra: chi arriva mentre Mark lavora aspetta il suo turno. Se la
  // connessione è cambiata, la fine di quel lavoro non arriverà più: non la si aspetta.
  private enqueueTidy(jobs: TidyJob[]): void {
    this.tidyNext.push(...jobs);
    if (this.tidyConnection && this.tidyConnection === this.serverMessages.connectionId) { return; }
    this.startNextTidy();
  }

  private startNextTidy(): void {
    const connectionId = this.serverMessages.connectionId;
    const job = connectionId ? this.tidyNext.shift() : undefined;
    this.tidyConnection = job ? connectionId : null;
    if (!connectionId || !job) { this.tidyNext = []; return; }

    // In ascolto PRIMA della richiesta, così nessun evento si perde.
    this.tidyProgressSub?.unsubscribe();
    this.tidyQueue = Promise.resolve();
    this.tidyProgressSub = this.serverMessages.documentTidyProgress$.subscribe(p => this.onDocumentTidyProgress(p));

    this.markActions.tidyDocument(job.documentPath, connectionId, job.pasted).subscribe({
      error: (err) => {
        console.warn('[Mark] tidy-document request failed', err);
        this.takeOverDialog();
        this.tidyQueue = this.sleep(80).then(() => this.typewriter(
          this.translate.instant('MARK.TIDY.ERROR', { error: err?.error?.error || err?.message || '' })));
        this.endDocumentTidy();
      },
    });
  }

  /** Quante righe di pensiero restano nel fumetto mentre Mark sistema un'immagine. */
  private static readonly TIDY_THINKING_LINES = 8;

  private onDocumentTidyProgress(p: any): void {
    if (!p) { return; }
    switch (p.phase) {
      case 'nothing':
      case 'no-engine':
        // Niente da guardare, o nessun motore per farlo: Mark non compare.
        this.endDocumentTidy(p.phase === 'no-engine');
        return;
      case 'started':
        this.takeOverDialog();
        // takeOverDialog ferma per 60 ms chi sta scrivendo: il primo testo parte dopo.
        this.tidyQueue = this.sleep(80).then(() => this.typewriter(p.text));
        return;
      case 'looking':
        this.clearThinkingTimer();
        this._thinking.next([]);
        this.tidyQueue = this.tidyQueue.then(() => { this._isResponding.next(true); });
        return;
      case 'thinking':
        // Le tappe di MdExplorer e il ragionamento del modello sull'immagine in corso: le ultime righe,
        // nel fumetto del pensiero. Si vede subito, anche mentre il commento di prima si sta ancora scrivendo.
        if (p.text) {
          this._thinking.next([...this._thinking.getValue(), p.text].slice(-MarkAssistantService.TIDY_THINKING_LINES));
        }
        return;
      case 'comment':
        this._thinking.next([]);
        this.tidyQueue = this.tidyQueue.then(() => {
          this._isResponding.next(false);
          return this.typewriter(p.text);
        });
        return;
      case 'done':
      case 'error':
      case 'cancelled': {
        const text = p.phase === 'done' ? p.text
          : p.phase === 'error' ? this.translate.instant('MARK.TIDY.ERROR', { error: p.message })
          : this.translate.instant('MARK.TIDY.CANCELLED');
        this._thinking.next([]);
        this.tidyQueue = this.tidyQueue.then(() => {
          this._isResponding.next(false);
          // Un'immagine incollata: il commento ha già detto tutto.
          return text ? this.typewriter(text) : undefined;
        });
        this.endDocumentTidy(p.phase === 'cancelled');
        return;
      }
    }
  }

  private tidyNext: TidyJob[] = [];
  /** La connessione del lavoro in corso, pausa di lettura compresa; null = Mark è libero. */
  private tidyConnection: string | null = null;

  /**
   * Finito un documento (o trovato senza immagini), tocca al prossimo della fila. `stop` la svuota: senza
   * motore o dopo un annullamento non ha senso riprovare con gli allegati.
   */
  private endDocumentTidy(stop = false): void {
    this.tidyProgressSub?.unsubscribe();
    this.tidyProgressSub = null;
    if (stop) { this.tidyNext = []; }
    if (!this.tidyNext.length) { this.tidyConnection = null; return; }
    // Dopo che l'ultimo commento è stato scritto, e un attimo per leggerlo.
    this.tidyQueue = this.tidyQueue.then(() => this.sleep(2500)).then(() => this.startNextTidy());
  }

  // ──────────────────────────────────────────────────────────────────────
  //  "Ask to MarkAgent" on a PlantUML diagram box
  // ──────────────────────────────────────────────────────────────────────

  /**
   * Takes over Mark's dialog to explain one diagram box.
   *
   * Mark's window is a view on the present, not a chat log: every new box (and
   * every follow-up question) REPLACES what was on screen. The user's attention
   * is the scarce resource here — the long document already wasted it once.
   *
   * An already-explained box is re-shown from the volatile cache without asking
   * the model again.
   */
  beginDiagramExplanation(context: { documentPath: string; box: { name: string } }, kind: 'box' | 'point' = 'box'): boolean {
    const key = this.diagramKey(context.documentPath, context.box.name);
    const cached = this.diagramAnswers.get(key);
    this.diagramKind = kind;
    this.diagramConversation = { documentPath: context.documentPath, boxName: context.box.name };

    this.takeOverDialog();

    if (cached) {
      // Re-shown instantly: the point of the cache is that a box you already
      // asked about never costs a second wait.
      this.clearThinkingTimer();
      this._thinking.next([]);
      this.diagramBoxInFlight = null;
      this._text.next(cached);
      this._continueArrow.next(true);
      return true;
    }

    this.diagramConversation = { documentPath: context.documentPath, boxName: context.box.name };
    this.diagramBoxInFlight = context.box.name;
    this.diagramAnswerStarted = false;
    this.clearThinkingTimer();
    this._thinking.next([]);
    this._text.next(
      kind === 'point'
        ? this.translate.instant('MARK.DIAGRAM.THINKING_POINT', { point: context.box.name })
        : this.translate.instant('MARK.DIAGRAM.THINKING', { box: context.box.name })
    );

    this.diagramSub?.unsubscribe();
    this.diagramSub = null;
    // A point of a slide is explained by the client on the AI chat (MarkDiagramService.runPoint),
    // which hands the events over with emitDiagramEvent; a box of a document by the server.
    if (kind === 'box') {
      this.diagramSub = this.serverMessages.markDiagramExplain$.subscribe(evt => {
        this.onDiagramEvent(context.documentPath, evt);
      });
    }
    return false;
  }

  /**
   * Una conversazione sul grafo del codice (vista guidata, passo 1 del 14/10/2026): il pop-up si apre con una riga
   * di presentazione, le domande pronte come pulsanti e il cursore nella casella. Quello che l'utente scrive va
   * all'inoltratore registrato da MarkDiagramService, come le domande di seguito su un box.
   */
  beginGraphConversation(projectPath: string, label: string, intro: string, suggestions: MarkAction[]): void {
    this.diagramKind = 'point';
    this.diagramConversation = { documentPath: projectPath, boxName: label };
    this.takeOverDialog();
    this.clearThinkingTimer();
    this._thinking.next([]);
    this.diagramBoxInFlight = null;
    this.diagramAnswerStarted = false;
    this.diagramSub?.unsubscribe();
    this.diagramSub = null;
    this._text.next(intro);
    this._actions.next(suggestions);
    this._continueArrow.next(false);
    this._focusInput.next();
  }

  /**
   * Mark dice una cosa e offre dei pulsanti: il punto d'ingresso generico, per chi deve spiegare un passaggio
   * dell'applicazione (per esempio «Ci metto mano» nella revisione del lavoro di un agente). Non apre una
   * conversazione: ciò che l'utente scrive non va a nessun seguito sui diagrammi.
   */
  say(text: string, actions: MarkAction[]): void {
    this.diagramConversation = null;
    this.takeOverDialog();
    this.clearThinkingTimer();
    this._thinking.next([]);
    this.diagramBoxInFlight = null;
    this.diagramAnswerStarted = false;
    this.diagramSub?.unsubscribe();
    this.diagramSub = null;
    this._text.next(text);
    this._actions.next(actions);
    this._continueArrow.next(false);
  }

  /** An event of a point's explanation, in the shape of the server's (markDiagramExplain). */
  emitDiagramEvent(evt: any): void {
    if (!this.diagramConversation) return;
    this.onDiagramEvent(this.diagramConversation.documentPath, evt);
  }

  /**
   * Prepara la box per una domanda di seguito. La risposta precedente resta a
   * schermo finché non arriva la prima parola della nuova: così non si guarda il
   * vuoto mentre il modello pensa, e il fumetto intanto racconta.
   */
  beginDiagramFollowUp(fromServer = true): void {
    if (!this.diagramConversation) return;

    this.takeOverDialog();
    this.clearThinkingTimer();
    this._thinking.next([]);
    this.diagramAnswerStarted = false;
    this.diagramBoxInFlight = this.diagramConversation.boxName;

    this.diagramSub?.unsubscribe();
    this.diagramSub = null;
    if (!fromServer) return;
    const documentPath = this.diagramConversation.documentPath;
    this.diagramSub = this.serverMessages.markDiagramExplain$.subscribe(evt => {
      this.onDiagramEvent(documentPath, evt);
    });
  }

  /** Shows a failure in Mark's dialog — the user asked, they deserve to know why not. */
  showDiagramError(boxName: string, message: string): void {
    // Il fumetto NON viene svuotato: l'ultima riga rimasta dice a che punto si
    // e' fermato, ed e' l'informazione piu' utile quando qualcosa va storto.
    this.clearThinkingTimer();
    this.takeOverDialog();
    this.diagramBoxInFlight = null;
    this.diagramAnswerStarted = false;
    this.diagramSub?.unsubscribe();
    this.diagramSub = null;
    this._text.next(message);
    this._continueArrow.next(true);
  }

  /** Accumulates the streamed answer. The model's own pace is the typewriter. */
  private onDiagramEvent(documentPath: string, evt: any): void {
    if (!evt) return;
    // A late chunk from the box the user has already moved on from must not
    // overwrite the answer now on screen.
    if (evt.box && this.diagramBoxInFlight && evt.box !== this.diagramBoxInFlight) return;

    switch (evt.phase) {
      case 'start':
        this.diagramAnswerStarted = false;
        this._continueArrow.next(false);
        break;

      case 'status':
        // Il pensiero si accumula nel fumetto: la box resta alla risposta.
        if (!this.diagramAnswerStarted && evt.message) {
          this._thinking.next([...this._thinking.getValue(), evt.message]);
        }
        break;

      case 'chunk':
        // Il primo pezzo di risposta spazza via la cronaca.
        if (!this.diagramAnswerStarted) {
          this.diagramAnswerStarted = true;
          this._text.next('');
        }
        this._text.next((this._text.getValue() || '') + (evt.text || ''));
        break;

      case 'proposal': {
        // MarkAgent propone una modifica al documento. Non si applica nulla: si
        // mostra cosa cambierebbe e si aspetta. La scrittura e' l'unica azione
        // di MarkAgent che lascia tracce, ed e' l'unica che passa da un pulsante.
        this.diagramAnswerStarted = true;   // il fumetto non deve piu' scrivere qui
        this._text.next(this.formatProposal(evt));
        this._continueArrow.next(false);
        this.clearThinkingTimer();
        this._thinking.next([]);
        this._actions.next([
          {
            labelKey: 'MARK.DIAGRAM.APPLY',
            icon: '\u2713',
            // The server confirms on the same stream the proposal came from ('done' with the message): listen
            // again, as for a follow-up question — before 29/09/2026 the confirmation was never read and
            // «New conversation» did not come back after an applied change.
            handler: () => { this._actions.next(null); this.beginDiagramFollowUp(); this.diagramApplyEdit?.(); },
          },
          {
            labelKey: 'MARK.DIAGRAM.DISCARD',
            icon: '\u2715',
            handler: () => {
              this._actions.next(null);
              this.diagramDiscardEdit?.();
              this._text.next(this.translate.instant('MARK.DIAGRAM.DISCARDED'));
              this._continueArrow.next(true);
              if (this.diagramKind === 'box') this.offerNewDiagramConversation();
            },
          },
        ]);
        this.diagramBoxInFlight = null;
        this.diagramSub?.unsubscribe();
        this.diagramSub = null;
        break;
      }

      case 'done': {
        // Se non è mai partita una risposta, quello che c'è a schermo è la cronaca
        // dell'attesa: spacciarla per risposta sarebbe peggio che ammettere il vuoto.
        const streamed = this.diagramAnswerStarted ? (this._text.getValue() || '') : '';
        const answer = ((evt.text || streamed).trim()
          || 'Il modello non ha risposto nulla su questo box.') + this.searchFooter(evt);
        this._text.next(answer);
        this._continueArrow.next(true);
        // La cache conserva la SINTESI INIZIALE, il punto fermo a cui si torna
        // riselezionando il box. Una digressione non deve prenderne il posto.
        if (evt.box && !evt.followUp) {
          this.diagramAnswers.set(this.diagramKey(documentPath, evt.box), answer);
        }
        this.diagramBoxInFlight = null;
        this.diagramAnswerStarted = false;
        this.diagramSub?.unsubscribe();
        this.diagramSub = null;
        // Il pensiero ha esaurito il suo compito: si dissolve da solo, così non
        // resta a ingombrare accanto alla risposta.
        this.fadeThinkingAway();
        if (this.diagramKind === 'box') this.offerNewDiagramConversation();
        break;
      }

      case 'error':
        this.showDiagramError(evt.box, evt.message || 'Non sono riuscito a spiegarlo.');
        break;
    }
  }

  /**
   * After an answer on a box of a document: the conversation of that document goes on (other boxes, questions,
   * changes) until the user starts it again.
   */
  private offerNewDiagramConversation(): void {
    if (!this.diagramNewConversation) return;
    this._actions.next([{
      labelKey: 'MARK.DIAGRAM.NEW_CONVERSATION',
      icon: '\u21BA',
      handler: () => {
        this._actions.next(null);
        this.diagramNewConversation?.();
        this._text.next(this.translate.instant('MARK.DIAGRAM.NEW_CONVERSATION_DONE'));
        this._continueArrow.next(true);
      },
    }]);
  }

  /**
   * A point of a slide is explained from a search in the project: the answer says with which
   * words and in which documents, so no search stays hidden (the status lines fade away).
   * Absent for a box of a document, which reads only its document.
   */
  private searchFooter(evt: any): string {
    if (!Array.isArray(evt.keywords)) return '';
    if (evt.keywords.length === 0) return `\n\n---\n*${this.translate.instant('MARK.DIAGRAM.SEARCH_NONE')}*`;
    const words = evt.keywords.map((k: string) => `«${k}»`).join(', ');
    const sources: string[] = Array.isArray(evt.sources) ? evt.sources : [];
    const found = sources.length
      ? this.translate.instant('MARK.DIAGRAM.SEARCH_SOURCES', { list: sources.map(s => '`' + s + '`').join(', ') })
      : this.translate.instant('MARK.DIAGRAM.SEARCH_NO_DOCUMENTS');
    return `\n\n---\n*${this.translate.instant('MARK.DIAGRAM.SEARCH_DONE', { words, found })}*`;
  }

  /** Svuota il fumetto dopo qualche secondo dalla risposta. */
  private fadeThinkingAway(): void {
    this.clearThinkingTimer();
    this.thinkingTimer = setTimeout(() => {
      this._thinking.next([]);
      this.thinkingTimer = null;
    }, 4000);
  }

  private clearThinkingTimer(): void {
    if (this.thinkingTimer) {
      clearTimeout(this.thinkingTimer);
      this.thinkingTimer = null;
    }
  }

  /**
   * Rende la proposta in markdown. Mostra QUANTO cambia prima di COSA: chi deve
   * dare un ok vuole prima sapere l'ampiezza dell'intervento.
   */
  private formatProposal(evt: any): string {
    const righe: string[] = [];
    const pezzi: string[] = [];
    if (evt.changesDiagram) pezzi.push('il diagramma');
    if (evt.textEdits > 0) pezzi.push(evt.textEdits === 1 ? '1 punto del testo' : `${evt.textEdits} punti del testo`);

    righe.push(`**Proposta di modifica** — cambierebbe ${pezzi.join(' e ') || 'nulla'}.`);
    righe.push('');
    if (evt.summary) righe.push(evt.summary);

    if (evt.otherDocuments?.length) {
      righe.push('');
      const elenco = evt.otherDocuments.map((d: string) => `- ${d}`).join('\n');
      righe.push(`⚠️ Anche questi documenti nominano la stessa entità, e **non li tocco**:\n${elenco}`);
    }
    return righe.join('\n');
  }

  /**
   * Markdown → HTML, poi sanificato con il sanitizer di Angular.
   *
   * La sanificazione qui non è ridondante: nella finestra agganciata ci penserebbe
   * `[innerHTML]`, ma questo stesso HTML viene spedito per IPC alla finestra
   * staccata, che lo assegna a `innerHTML` a mano e non ha nessuna rete sotto.
   * Sanificando una volta sola, alla sorgente, entrambe le finestre ricevono
   * qualcosa di già sicuro.
   */
  renderMarkdown(text: string | null): string {
    if (!text) return '';
    let html: string;
    try {
      html = marked.parse(text, { async: false, gfm: true, breaks: true }) as string;
    } catch {
      // Meglio un testo spoglio che una box vuota.
      html = text.replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/\n/g, '<br>');
    }
    return this.sanitizer.sanitize(SecurityContext.HTML, html) ?? '';
  }

  private diagramKey(documentPath: string, boxName: string): string {
    return `${documentPath}::${boxName}`;
  }

  /**
   * Clears whatever lesson or answer owned the dialog and makes Mark visible.
   * Same manual takeover startFolderSummarize does, so a lesson running to its
   * natural end cannot minimize Mark while an explanation is on screen.
   */
  private takeOverDialog(): void {
    this.abortFlag = true;
    setTimeout(() => { this.abortFlag = false; }, 60);

    this.currentLesson = null;
    this.currentSpotlightSelector = null;
    this._spotlight.next(null);
    this._dim.next(false);
    this._staticMode.next(false);
    this._actions.next(null);
    this._continueArrow.next(false);
    this._isResponding.next(false);
    this.resolveAction(null);
    this._state.next('playing');
  }

  /**
   * Plays the "next" applicable micro-tip in the queue.
   *
   * The pointer (mark.nextTipIndex) is incremented on each call and wraps
   * when the queue is exhausted (playing the "all done" closing lesson
   * and resetting to 0). Tips whose `context` doesn't match the current
   * route are SKIPPED — e.g. if the user is on /main, welcome and search
   * (both 'projects-page') are silently jumped, and only drag / undock
   * play; once those are exhausted the closing lesson is shown.
   *
   * This means the user gets a context-relevant stream of suggestions
   * without ever seeing a tip that talks about a UI element that's not
   * on screen.
   */
  async launchNextMicroTip(): Promise<void> {
    let idx = this.readNextTipIndex();
    const url = this.router.url;

    // Skip tips whose context doesn't match the current route
    while (idx < MICRO_TIPS.length) {
      const tip = MICRO_TIPS[idx];
      const ctx = tip.context ?? 'always';
      if (this.isContextActive(ctx, url)) break;
      idx++;
    }

    if (idx >= MICRO_TIPS.length) {
      // No more applicable tips → "all done" message + reset cursor
      this.writeNextTipIndex(0);
      return this.launch(MICRO_TIPS_DONE.id);
    }

    const tip = MICRO_TIPS[idx];
    this.writeNextTipIndex(idx + 1);
    return this.launch(tip.id);
  }

  private readNextTipIndex(): number {
    const raw = localStorage.getItem(NEXT_TIP_INDEX_KEY);
    const n = raw ? parseInt(raw, 10) : 0;
    return isNaN(n) || n < 0 ? 0 : n;
  }

  private writeNextTipIndex(n: number): void {
    localStorage.setItem(NEXT_TIP_INDEX_KEY, String(n));
  }

  /**
   * Skip the current run. Mark gets minimized and the lesson is recorded as
   * "seen" only if the lesson opted into completion tracking. Skipping the
   * idle-menu, the demo-clone-tour or a micro-tip should not lock those
   * out — only the welcome-tour gets that treatment.
   */
  skip(): void {
    this.abortFlag = true;
    this.currentSpotlightSelector = null;
    this._spotlight.next(null);
    this._dim.next(false);
    this._state.next('minimized');
    this._text.next('');
    this._continueArrow.next(false);
    this._isResponding.next(false);
    this._actions.next(null);
    this.resolveAction(null);
    if (this.currentLesson && this.currentLesson.markAsCompleted !== false) {
      this.markLessonCompleted(this.currentLesson.id);
    }
  }

  /**
   * Called by the component when the user clicks one of the action buttons.
   * The lesson loop awaits inside waitForAction() — resolving here lets it
   * proceed (or the action handler can transition to a different lesson).
   */
  async submitAction(index: number): Promise<void> {
    const actions = this._actions.getValue();
    if (!actions || index < 0 || index >= actions.length) return;
    const picked = actions[index];
    this._actions.next(null);
    this.resolveAction(picked);
    try {
      await picked.handler();
    } catch (err) {
      console.warn('[Mark] action handler failed:', err);
    }
  }

  private waitForAction(): Promise<MarkAction | null> {
    return new Promise<MarkAction | null>(resolve => {
      this.actionResolve = resolve;
    });
  }

  private resolveAction(value: MarkAction | null): void {
    if (this.actionResolve) {
      const r = this.actionResolve;
      this.actionResolve = null;
      r(value);
    }
  }

  /** Hide Mark completely (also wired to context-mismatch route changes). */
  hide(): void {
    this.diagramConversation = null;
    this.abortFlag = true;
    this.currentSpotlightSelector = null;
    this._state.next('hidden');
    this._dim.next(false);
    this._spotlight.next(null);
    this._text.next('');
    this._continueArrow.next(false);
    this._isResponding.next(false);
    this._actions.next(null);
    this.resolveAction(null);
    this.currentLesson = null;
  }

  /**
   * Process user-typed input. Walks the registered handler chain — first
   * handler whose canHandle() returns true wins. Result is typewritered
   * back as Mark's reply.
   */
  async submitUserInput(text: string): Promise<void> {
    const trimmed = (text ?? '').trim();
    if (!trimmed) return;
    if (this._isResponding.getValue()) return; // ignore re-entry while responding

    // Se c'è una conversazione aperta su un box, quello che l'utente scrive è una
    // domanda di seguito su QUEL box. Non passa dalla catena degli handler: quel
    // contratto restituisce UNA risposta completa (`firstValueFrom`), mentre qui
    // la risposta arriva in streaming da SignalR — infilarcela dentro vorrebbe
    // dire aspettare il primo pezzo e buttare via il resto.
    if (this.hasDiagramConversation && this.diagramFollowUpSender) {
      this.diagramFollowUpSender(trimmed);
      return;
    }

    // Con un progetto aperto la casella è un secondo punto da cui parlare con MarkAgent (15/12/2026): stessa
    // conversazione della tab, non una chat sua.
    if (this.projectsService.currentProjects$.value?.path) {
      await this.askMarkAgent(trimmed);
      return;
    }

    const ctx: MarkInputContext = {
      routeUrl: this.router.url,
      activeLessonId: this.currentLesson?.id ?? null,
    };

    const handler = this.inputHandlers.find(h => h.canHandle(trimmed, ctx));
    if (!handler) return;

    // Abort any running lesson playback so the answer takes the stage
    this.abortFlag = true;
    await this.sleep(60);
    this.abortFlag = false;

    this._isResponding.next(true);
    this.currentSpotlightSelector = null;
    this._spotlight.next(null);
    this._continueArrow.next(false);
    this._staticMode.next(false);
    this._actions.next(null);
    this.resolveAction(null);

    // Make sure Mark is visible (if minimized → expand; if hidden → playing)
    if (this.currentState !== 'playing') {
      this._state.next('playing');
      this._dim.next(false);
      await this.sleep(300);
    }

    try {
      const reply = await firstValueFrom(handler.handle(trimmed, ctx));
      await this.typewriter(reply);
    } catch (err) {
      console.warn('[Mark] Input handler error:', err);
    } finally {
      this._isResponding.next(false);
    }
  }

  // ── helpers ──────────────────────────────────────────────────────────────

  /**
   * La domanda va a MarkAgent sul canale principale (`sendMessage`), quello della tab: i canali a parte non scrivono
   * nella conversazione e la tab non li mostrerebbe. La risposta si legge qui mentre arriva, e resta nella tab.
   * Un turno alla volta: se MarkAgent sta già rispondendo, lo si dice e non si manda niente.
   */
  /**
   * Di che cosa si sta parlando, detto da chi ha una finestra aperta (per esempio le impostazioni di un workflow): si
   * antepone alla domanda che va a MarkAgent, che altrimenti non saprebbe a che cosa si riferisce. null = niente.
   */
  chatContext: string | null = null;

  /** Mark è a schermo, aperto o ridotto a icona. */
  get isAwake(): boolean { return this.currentState !== 'hidden'; }

  private async askMarkAgent(question: string): Promise<void> {
    // Preso al momento: il servizio della chat non serve finché nessuno scrive a Mark.
    const chat = this.injector.get(AiChatService);

    // La lezione in corso (per esempio il menu del «?») lascia il posto alla risposta. Va fermata mentre il segnale di
    // stop è ancora alzato: prima lo si abbassava e POI si sbloccava l'attesa del pulsante, così la lezione ripartiva,
    // arrivava in fondo e riduceva Mark a icona, e con lui spariva la casella per continuare a scrivere.
    this.takeOverDialog();
    await this.sleep(80);

    if (chat.isStreaming) {
      this._text.next(this.translate.instant('MARK.CHAT.BUSY'));
      return;
    }

    const before = chat.currentMessages.length;
    this._isResponding.next(true);
    this._text.next(this.translate.instant('MARK.CHAT.ASKING'));
    this.clearThinkingTimer();
    // Nel fumetto resta l'ultima frase scritta dall'utente: fa da promemoria accanto alla risposta. Sotto, mentre
    // MarkAgent lavora, le sue attività.
    const asked = '«' + (question.length > 160 ? question.slice(0, 159) + '…' : question) + '»';
    this._thinking.next([asked]);
    chat.sendMessage(this.chatContext ? this.chatContext + ' ' + question : question);
    if (!chat.isStreaming) {
      // Non è partita: il motivo (troppo lunga, chat non collegata) la chat lo scrive in un messaggio suo, se lo sa.
      const said = chat.currentMessages.slice(before).filter(m => m.role === 'system').pop();
      this._text.next(said?.content || this.translate.instant('MARK.CHAT.NOT_CONNECTED'));
      this._isResponding.next(false);
      return;
    }

    // Che cosa sta facendo MarkAgent (carica una skill, legge un file…): nel fumetto del pensiero, così
    // l'attesa prima della risposta non sembra un silenzio.
    // Sotto le attività, l'ultimo pezzo del ragionamento dell'LLM, quando il motore lo manda: è lo stesso che la tab
    // MarkAgent mostra nel riquadro del pensiero.
    const acts: string[] = [];
    let reasoning = '';
    const showThinking = () => {
      const tail = reasoning ? [MarkAssistantService.ReasoningTail(reasoning)] : [];
      this._thinking.next([asked, ...acts.slice(-(MarkAssistantService.TIDY_THINKING_LINES - 1 - tail.length)), ...tail]);
    };
    const activity = chat.toolActivity$.subscribe(a => {
      if (a) { acts.push(a); showThinking(); }
    });
    await new Promise<void>(done => {
      const sub = combineLatest([chat.messages$, chat.isStreaming$]).subscribe(([messages, streaming]) => {
        const answer = messages.slice(before).filter(m => m.role === 'assistant').pop();
        if (answer?.content) this._text.next(answer.content);
        if (streaming && answer?.thinkingContent && answer.thinkingContent !== reasoning) {
          reasoning = answer.thinkingContent;
          showThinking();
        }
        if (streaming) return;
        // Finito senza testo: un errore o un avviso sta in un messaggio di sistema della chat.
        if (!answer?.content) {
          const said = messages.slice(before).filter(m => m.role !== 'user' && !!m.content).pop();
          this._text.next(said?.content || this.translate.instant('MARK.CHAT.NO_ANSWER'));
        }
        // Dopo il next sincrono `sub` non c'è ancora: si chiude al giro dopo.
        setTimeout(() => sub.unsubscribe());
        done();
      });
    });
    activity.unsubscribe();
    this._thinking.next([asked]);
    this._isResponding.next(false);
  }

  /** L'ultima frase del ragionamento, per il fumetto: una riga sola, al più 200 caratteri. */
  private static ReasoningTail(text: string): string {
    const flat = text.replace(/\s+/g, ' ').trim();
    const sentences = flat.split(/(?<=[.!?…])\s+/).filter(x => x.length > 0);
    let tail = sentences.length ? sentences[sentences.length - 1] : flat;
    if (tail.length < 40 && sentences.length > 1) tail = sentences[sentences.length - 2] + ' ' + tail;
    return '💭 ' + (tail.length > 200 ? '…' + tail.slice(-199) : tail);
  }

  private async typewriter(text: string, charDelay = 32): Promise<void> {
    this._text.next('');
    this._continueArrow.next(false);
    let buf = '';
    for (const ch of text) {
      if (this.abortFlag) return;
      buf += ch;
      this._text.next(buf);
      await this.sleep(ch === ' ' ? charDelay / 2 : charDelay);
    }
    this._continueArrow.next(true);
  }

  private translateKey(key: string, params?: { [k: string]: any }): Promise<string> {
    return firstValueFrom(this.translate.get(key, params));
  }

  private sleep(ms: number): Promise<void> {
    return new Promise(r => setTimeout(r, ms));
  }
}
