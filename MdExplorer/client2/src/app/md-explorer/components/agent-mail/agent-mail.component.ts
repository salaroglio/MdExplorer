import { AgentWorkspaceService } from '../../services/agent-workspace.service';
import { LeaveAgentCopyDialogComponent } from '../leave-agent-copy-dialog/leave-agent-copy-dialog.component';
import { AgentStartGuardService } from '../../services/agent-start-guard.service';
import { Component, Inject, OnDestroy, OnInit } from '@angular/core';
import { DomSanitizer, SafeResourceUrl } from '@angular/platform-browser';
import {
  MatLegacyDialog as MatDialog,
  MatLegacyDialogRef as MatDialogRef,
  MAT_LEGACY_DIALOG_DATA as MAT_DIALOG_DATA,
} from '@angular/material/legacy-dialog';
import { MatLegacySnackBar as MatSnackBar } from '@angular/material/legacy-snack-bar';
import { TranslateService } from '@ngx-translate/core';
import { EMPTY, forkJoin, Observable, of, Subscription } from 'rxjs';
import { catchError, finalize, map, switchMap } from 'rxjs/operators';

import { RoundStructureDialogComponent } from '../round-structure-dialog/round-structure-dialog.component';
import { MailboxMessage, MailboxService, MailReply, AwaitedWork, ToStartAssignment, ReplyTarget, MailRound, RoundMessage, MemFact, StartableWorkflow, RoundStructure, StepSheet, StepSheetInput, StepSheetPerson, StepSheetNeighbour, WorkflowChangeRequest, takenMessage } from '../../services/mailbox.service';
import { AiChatService } from '../../../services/ai-chat.service';
import { WorkflowSettingsDialogComponent } from '../workflow-settings-dialog/workflow-settings-dialog.component';
import { WorkflowStartDialogComponent } from '../workflow-start-dialog/workflow-start-dialog.component';
import { AgentLaunchDialogComponent } from '../agent-launch-dialog/agent-launch-dialog.component';
import { AgentReviewService, MailArtifact, MergeRequest } from '../../services/agent-review.service';
import { FederationRequest, FederationService } from '../../services/federation.service';
import { MdServerMessagesService } from '../../../signalR/services/server-messages.service';
import { ThemeService } from '../../../services/theme.service';
import { MarkAssistantService } from '../../../mark-assistant/mark-assistant.service';
import { StructurePick } from '../structure-pick/structure-pick.component';

export interface AgentMailData {
  projectPath: string;
  /** La consegna da selezionare all'apertura (chi arriva dal diario del turno o dall'avviso di consegna). */
  selectReviewId?: string | null;
}

/** Una riga dell'elenco: un messaggio di un agente, un lavoro da approvare, o la richiesta di un collega. */
export interface MailItem {
  kind: 'message' | 'review' | 'federation' | 'change' | 'awaited' | 'tostart' | 'section' | 'round';
  id: string;
  when: string;
  from: string;
  preview: string;
  unread: boolean;
  message?: MailboxMessage;
  request?: MergeRequest;
  federation?: FederationRequest;
  /** Una modifica chiesta fra due passi di un workflow: da fare, o chiesta da te e decisa. */
  change?: WorkflowChangeRequest;
  /** Un incarico che aspetta te, responsabile dell'agente, per partire. */
  assignment?: ToStartAssignment;
  /**
   * La voce sta sotto un'altra: è la richiesta di approvazione dell'artefatto, messa sotto il messaggio che
   * l'agente ha scritto nello stesso turno di lavoro. Il legame è l'identificativo del turno, non l'ora.
   */
  child?: boolean;
  /** Per un messaggio: ha sotto di sé qualcosa da decidere. */
  hasPending?: boolean;
  /** Una riga di stato: un lavoro chiesto a un altro agente, per chi lo aspetta. Non si seleziona. */
  awaited?: AwaitedWork;
  /** Lo stato è cambiato dall'ultima lettura: la riga si accende per qualche secondo. */
  changed?: boolean;
  /** Un giro del workflow: una voce, con i suoi passi; i suoi messaggi si aprono dal dettaglio. */
  round?: MailRound;
  /** I messaggi del giro (per il dettaglio del giro). */
  roundMessages?: MailItem[];
  /** Il giro a cui appartiene la voce (un messaggio del giro, una riga di un suo passo). */
  parentRound?: string;
  /** L'intestazione di una sezione dell'elenco (Da fare, Giri in corso, Messaggi), con quante voci ha. */
  section?: { key: 'todo' | 'colleagues' | 'rounds' | 'messages'; count: number };
}

/** Si seleziona tutto tranne le intestazioni e le righe di stato. */
function selectable(i: MailItem): boolean {
  return i.kind !== 'section' && i.kind !== 'awaited';
}

/** Il documento aperto nel riquadro di destra, al posto del dettaglio. */
interface OpenDocument {
  path: string;
  url: SafeResourceUrl;
  /** Dalla consegna dell'agente (non ancora nel progetto) oppure dal progetto. */
  pending: boolean;
  /** La mappa del workflow con «sei qui»: non è un documento del progetto. */
  map?: boolean;
}

/**
 * La posta degli agenti, a tutto schermo: a sinistra l'elenco (messaggi, lavori da approvare, richieste
 * dei colleghi), a destra il dettaglio con gli artefatti che il messaggio cita. Un artefatto si apre qui
 * dentro: dalla consegna dell'agente finché non è approvato, dal progetto dopo.
 */
@Component({
  selector: 'app-agent-mail',
  templateUrl: './agent-mail.component.html',
  styleUrls: ['./agent-mail.component.scss'],
})
export class AgentMailComponent implements OnInit, OnDestroy {
  items: MailItem[] = [];
  selected: MailItem | null = null;
  loading = false;
  error: string | null = null;
  /** Si guarda l'archivio invece della posta. */
  showArchive = false;
  unread = 0;
  /** Quanti messaggi ci sono nell'elenco: ciò che «Archivia tutti» toglierebbe. */
  messageCount = 0;

  /** Gli artefatti del messaggio selezionato: i percorsi che cita, e dove stanno. */
  artifacts: MailArtifact[] = [];
  document: OpenDocument | null = null;

  replyDraft = '';
  sending = false;
  deciding = false;
  /** Il modulo del rifiuto di un incarico da avviare è aperto; il motivo è obbligatorio. */
  declining = false;
  declineReason = '';

  private subs = new Subscription();

  constructor(
    private startGuard: AgentStartGuardService,
    private workspace: AgentWorkspaceService,
    public dialogRef: MatDialogRef<AgentMailComponent>,
    @Inject(MAT_DIALOG_DATA) public data: AgentMailData,
    private mailbox: MailboxService,
    private review: AgentReviewService,
    private federation: FederationService,
    private serverMessages: MdServerMessagesService,
    private themeService: ThemeService,
    private sanitizer: DomSanitizer,
    private dialog: MatDialog,
    private snackBar: MatSnackBar,
    private translate: TranslateService,
    private aiChat: AiChatService,
    private mark: MarkAssistantService,
  ) {}

  ngOnInit(): void {
    this.reload();
    this.probeMemory();
    // Arriva posta, un agente consegna, un collega chiede: l'elenco si aggiorna da solo.
    this.subs.add(this.serverMessages.agentMessageReceived$.subscribe(() => this.reload()));
    this.subs.add(this.serverMessages.agentMergeRequested$.subscribe(() => this.reload()));
    this.subs.add(this.serverMessages.agentMergeClosed$.subscribe(() => this.reload()));
    this.subs.add(this.serverMessages.federationRequestReceived$.subscribe(() => this.reload()));
    this.subs.add(this.serverMessages.agentStartRequested$.subscribe(() => this.reload()));
  }

  ngOnDestroy(): void {
    if (this.awaitedTimer) clearInterval(this.awaitedTimer);
    this.subs.unsubscribe();
  }

  get projectName(): string {
    return (this.data?.projectPath || '').replace(/[\\/]+$/, '').split(/[\\/]/).pop() || '';
  }

  reload(): void {
    const projectPath = this.data?.projectPath || '';
    this.loadStartable();
    this.loading = true;
    this.error = null;
    forkJoin({
      // In posta resta tutto ciò che non è archiviato, letto o no: «letto» toglie solo il pallino.
      inbox: this.mailbox.inbox(projectPath, true, this.showArchive),
      // Le altre due fonti non devono spegnere la posta se non rispondono: lo si dice e si va avanti.
      reviews: this.review.pending(projectPath).pipe(catchError(() => of({ requests: [] as MergeRequest[] }))),
      rounds: this.mailbox.rounds(projectPath).pipe(catchError(() => of({ rounds: [] as MailRound[] }))),
      federation: this.federation.requests(projectPath).pipe(catchError(() => of({ requests: [] as FederationRequest[] }))),
      changes: this.mailbox.changes(projectPath).pipe(catchError(() => of([] as WorkflowChangeRequest[]))),
    }).subscribe({
      next: ({ inbox, reviews, federation, rounds, changes }) => {
        // In posta i giri non archiviati; nell'archivio quelli archiviati (P3).
        this.closedRounds = (rounds.rounds || []).filter(r => r.toArchive).length;
        this.rounds = (rounds.rounds || []).filter(r => !!r.archived === this.showArchive);
        this.unread = inbox.unread || 0;
        this.messageCount = (inbox.messages || []).length;
        // L'archivio contiene solo messaggi: ciò che è da decidere non si archivia.
        this.items = this.arrange(
          this.showArchive ? [] : (inbox.toStart || []).map(a => this.fromToStart(a)),
          (inbox.messages || []).map(m => this.fromMessage(m)),
          this.showArchive ? [] : (reviews.requests || []).map(r => this.fromReview(r)),
          this.showArchive ? [] : [
            ...(federation.requests || []).filter(f => f.status === 'pending').map(f => this.fromFederation(f)),
            ...(changes || []).map(c => this.fromChange(c))]);
        this.loading = false;

        // La selezione resta sulla stessa voce; se è sparita (letta, approvata), si passa alla prima.
        // Chi arriva da una consegna precisa la trova selezionata: una volta sola, poi la selezione è della persona.
        // La si cerca qui sotto come una selezione già fatta, ovunque stia nell'elenco (anche dentro un giro).
        if (this.data?.selectReviewId) {
          this.selected = { kind: 'review', id: this.data.selectReviewId } as MailItem;
          this.data.selectReviewId = null;
        }
        const kept = this.selected && (this.items.find(i => i.kind === this.selected.kind && i.id === this.selected.id)
          || ([] as MailItem[]).concat(...this.items.filter(i => i.roundMessages).map(i => i.roundMessages)).find(i => i.kind === this.selected.kind && i.id === this.selected.id));
        if (kept) { this.selected = kept; this.loadArtifacts(); }
        else if (this.items.some(selectable)) this.select(this.items.find(selectable));
        else { this.selected = null; this.artifacts = []; this.document = null; }
      },
      error: (err) => {
        this.error = err?.error?.error || err?.message || this.translate.instant('AGENT_MAIL.LOAD_ERROR');
        this.loading = false;
      },
    });
  }

  /**
   * L'ordine dell'elenco. Un turno di lavoro lascia due cose — il messaggio dell'agente e la richiesta di
   * approvazione del suo artefatto — e sono una cosa sola per chi legge: la richiesta va SOTTO il messaggio
   * dello stesso turno (stesso `runId`). Una richiesta senza messaggio in elenco (archiviato, o un turno che
   * non ha scritto) resta in prima fila: quello che è da decidere non deve mai sparire.
   */
  private arrange(toStart: MailItem[], messages: MailItem[], reviews: MailItem[], federation: MailItem[]): MailItem[] {
    const time = (i: MailItem) => Date.parse(i.when || '') || 0;
    const newestFirst = (a: MailItem, b: MailItem) => time(b) - time(a);

    // Più messaggi nello stesso turno: la richiesta va sotto l'ultimo, che è quello che chiude il lavoro.
    const parentOf = new Map<string, MailItem>();
    for (const m of [...messages].sort(newestFirst)) {
      const run = m.message?.runId;
      if (run && !parentOf.has(run)) parentOf.set(run, m);
    }

    const under = new Map<MailItem, MailItem[]>();
    const alone: MailItem[] = [];
    for (const r of reviews) {
      const parent = r.request?.runId ? parentOf.get(r.request.runId) : undefined;
      if (!parent) { alone.push(r); continue; }
      r.child = true;
      parent.hasPending = true;
      under.set(parent, [...(under.get(parent) || []), r]);
    }

    // Ogni voce in alto con ciò che le sta sotto (la richiesta del suo artefatto, le righe del giro che ha aperto).
    const seen = new Map<string, string>();
    const group = (top: MailItem): MailItem[] => {
      const rows: MailItem[] = [top, ...(under.get(top) || []).sort(newestFirst)];
      for (const w of top.message?.awaited || []) {
        const before = this.awaitedStates.get(w.messageId);
        seen.set(w.messageId, w.state);
        rows.push({
          kind: 'awaited', id: w.messageId, when: top.when, from: w.agent, preview: '', unread: false, child: true,
          awaited: w, changed: before !== undefined && before !== w.state,
        });
      }
      return rows;
    };

    // Le tre sezioni (La posta in ordine, P1): ciò che aspetta una tua decisione, i giri, i messaggi da leggere.
    const closed = ['approved', 'done', 'declined', 'failed'];
    const needsYou = (top: MailItem): boolean => {
      if (this.showArchive) return false;                               // nell'archivio non c'è niente da decidere
      if (top.kind !== 'message') return true;                          // da avviare, da approvare da sola, richiesta di un collega
      const m = top.message;
      return !!top.hasPending                                           // il suo artefatto è da approvare
        || (!!m?.failed && !m.read)                                     // lavoro non riuscito o senza file, non ancora aperto
        || ((m?.replies?.length || 0) > 0 && !m?.answered);             // pulsanti a cui non hai ancora risposto
    };
    // Un messaggio è di un giro se l'ha scritto uno dei turni del giro (P3): sta dentro il giro, non sparso.
    const roundsOf = (m?: MailboxMessage): MailRound[] => {
      const run = (m?.runId || '').replace(/-/g, '').toLowerCase();
      return run ? this.rounds.filter(r => r.runs.some(x => x.toLowerCase() === run)) : [];
    };

    const sections: { [k: string]: MailItem[][] } = { todo: [], colleagues: [], rounds: [], messages: [] };
    for (const top of [...toStart].sort(newestFirst)) sections.todo.push(group(top));
    const inRound = new Map<string, MailItem[]>();
    for (const top of [...messages, ...alone, ...federation].sort(newestFirst)) {
      // La consegna di un agente lanciato da un collega: aspetta anche te, ma sta a parte dal lavoro tuo.
      if (top.request?.launchedBy && top.request.status === 'pending') { sections.colleagues.push(group(top)); continue; }
      if (needsYou(top)) { sections.todo.push(group(top)); continue; }
      const its = roundsOf(top.message);
      if (its.length) {
        for (const r of its) inRound.set(r.id, [...(inRound.get(r.id) || []), { ...top, child: true, parentRound: r.id }]);
        continue;
      }
      // Un messaggio con righe di attesa che non è di un giro (lavori chiesti ad altri agenti, senza workflow).
      const awaited = top.message?.awaited || [];
      sections[awaited.length && awaited.some(w => !closed.includes(w.state)) ? 'rounds' : 'messages'].push(group(top));
    }

    // I giri: quelli in corso prima, poi i conclusi; ognuno con le righe dei suoi passi finché è in corso.
    const roundGroups: MailItem[][] = [];
    for (const r of [...this.rounds].sort((x, y) => Number(x.finished) - Number(y.finished) || (y.lastActivityAt || '').localeCompare(x.lastActivityAt || ''))) {
      const msgs = inRound.get(r.id) || [];
      const item: MailItem = {
        kind: 'round', id: r.id, when: r.lastActivityAt, from: [r.title, ...(r.values || []).slice(0, 1)].join(' · '),
        preview: this.translate.instant(this.roundStateKey(r), { done: r.stepsDone, total: r.stepsTotal, who: r.cancelledBy || '?' }),
        unread: msgs.some(m => m.unread), round: r, roundMessages: msgs,
      };
      const rows: MailItem[] = [item];
      if (!r.finished)
        for (const w of r.steps) {
          const before = this.awaitedStates.get(w.messageId);
          seen.set(w.messageId, w.state);
          rows.push({ kind: 'awaited', id: w.messageId, when: item.when, from: w.agent, preview: '', unread: false, child: true,
                      awaited: w, parentRound: r.id, changed: before !== undefined && before !== w.state });
        }
      roundGroups.push(rows);
    }
    sections.rounds = [...roundGroups, ...sections.rounds];

    // In cima l'ultima cosa arrivata, di qualunque tipo: conta la riga più recente del gruppo (la consegna sotto il suo messaggio).
    const latest = (rows: MailItem[]) => Math.max(...rows.map(time));
    sections.todo.sort((a, b) => latest(b) - latest(a));

    // «Archivia i letti» (P4): i messaggi letti della sezione Messaggi, quelli che non servono più.
    this.readToArchive = sections.messages.map(rows => rows[0]).filter(i => i.kind === 'message' && !i.unread).map(i => i.id);

    const ordered: MailItem[] = [];
    for (const key of ['todo', 'colleagues', 'rounds', 'messages'] as const) {
      if (!sections[key].length) continue;
      ordered.push({ kind: 'section', id: 'section-' + key, when: '', from: '', preview: '', unread: false,
                     section: { key, count: sections[key].length } });
      for (const rows of sections[key]) ordered.push(...rows);
    }
    this.awaitedStates = seen;
    this.watchAwaited(ordered);
    return ordered;
  }

  /** I giri del workflow del progetto, dall'ultima lettura. */
  rounds: MailRound[] = [];

  /** Il giro di un messaggio aperto dal dettaglio del giro: per tornarci. */
  roundOf(item: MailItem): MailItem | undefined {
    return item?.parentRound ? this.items.find(i => i.kind === 'round' && i.id === item.parentRound) : undefined;
  }

  /** Lo stato visto all'ultima lettura, per lavoro atteso: serve a far notare un cambio. */
  private awaitedStates = new Map<string, string>();
  private awaitedTimer: any = null;
  /** Fino a quando ci si aspetta una risposta dell'agente a cui si è appena scritto. */
  private expectingUntil = 0;

  /** Finché c'è un lavoro atteso non ancora concluso, l'elenco si rilegge da solo: lo stato cambia senza che nessuno scriva. */
  private watchAwaited(items: MailItem[]): void {
    // Dopo una risposta l'agente si sveglia e scriverà: l'elenco si rilegge da solo anche in quell'attesa,
    // altrimenti chi ha premuto il pulsante non vede succedere niente finché non aggiorna a mano.
    const open = Date.now() < this.expectingUntil
      || items.some(i => i.awaited && ['tostart', 'working', 'approval', 'reworking', 'rejected'].includes(i.awaited.state));
    if (open && !this.awaitedTimer) this.awaitedTimer = setInterval(() => { if (!this.loading) this.reload(); }, 15000);
    if (!open && this.awaitedTimer) { clearInterval(this.awaitedTimer); this.awaitedTimer = null; }
  }

  /** Chi chiede un incarico: un agente, o il giro del workflow (che scrive a nome di «user»). */
  requester(a: ToStartAssignment): string {
    return a.fromAgent === 'user' && a.step ? this.translate.instant('AGENT_MAIL.FROM_WORKFLOW') : a.fromAgent;
  }

  awaitedIcon(state: string): string {
    return ({ waiting: 'schedule', tostart: 'pending_actions', asked: 'person', declined: 'do_not_disturb_on', cancelled: 'cancel', working: 'hourglass_top', approval: 'rule', approved: 'check_circle', rejected: 'block', reworking: 'replay', done: 'check', failed: 'error', recheck: 'help_outline', recheckwaiting: 'hourglass_empty' } as any)[state] || 'help';
  }

  private fromMessage(m: MailboxMessage): MailItem {
    return { kind: 'message', id: m.id, when: m.createdAt, from: m.fromAgent, preview: m.bodyPreview || m.body, unread: !m.read, message: m };
  }

  private fromReview(r: MergeRequest): MailItem {
    const count = (r.files || []).length;
    return {
      kind: 'review', id: r.id, when: r.createdAt, from: r.agentName, unread: true, request: r,
      preview: r.status === 'rejected'
        ? this.translate.instant('AGENT_MAIL.REVIEW_STOPPED')
        : this.translate.instant(count === 1 ? 'AGENT_MAIL.REVIEW_PREVIEW_ONE' : 'AGENT_MAIL.REVIEW_PREVIEW', { count }),
    };
  }

  private fromToStart(a: ToStartAssignment): MailItem {
    return {
      kind: 'tostart', id: a.id, when: a.createdAt, from: a.toAgent, unread: true, assignment: a,
      preview: this.translate.instant('AGENT_MAIL.TOSTART_PREVIEW', { from: this.requester(a), step: a.step || a.toAgent }),
    };
  }

  /**
   * La schermata di lancio, con l'incarico dentro: chi ne risponde aggiunge le sue indicazioni, sceglie motore e
   * modello, e lo avvia. È la stessa che si usa per lanciare un agente a mano.
   */
  openStart(item: MailItem): void {
    const a = item?.assignment;
    if (!a) return;
    if (!a.agentFilePath) {
      this.snackBar.open(this.translate.instant('AGENT_MAIL.TOSTART_NO_CARD', { agent: a.toAgent }), 'OK', { duration: 6000 });
      return;
    }
    this.dialog.open(AgentLaunchDialogComponent, {
      width: '700px',
      maxWidth: '96vw',
      maxHeight: '92vh',   // oltre, scorre il corpo della finestra
      data: {
        projectPath: this.data?.projectPath || '',
        agentFilePath: a.agentFilePath,
        agentName: a.toAgent,
        incoming: { messageId: a.id, fromAgent: this.requester(a), body: a.body, step: a.step, round: a.workflowRound, entries: a.entries || [], autoStart: !!a.autoStart,
                    open: !!a.openTo?.length },
      },
    }).afterClosed().subscribe(res => {
      if (res?.started) this.expectingUntil = Date.now() + 10 * 60 * 1000;
      this.reload();
    });
  }

  /** «Passa a un collega»: a chi, e una riga per lui. */
  passing = false;
  /** La scheda del passo: gli ingressi che l'agente riceve (tutti tranne gli entry point). Tenuti per scheda: il template non rialloca. */
  private readonly sheetParts = new WeakMap<StepSheet, { receives: StepSheetInput[]; asks: StepSheetInput[] }>();
  private partsOf(sheet: StepSheet): { receives: StepSheetInput[]; asks: StepSheetInput[] } {
    let parts = this.sheetParts.get(sheet);
    if (!parts) {
      parts = { receives: sheet.inputs.filter(i => i.kind !== 'entry'), asks: sheet.inputs.filter(i => i.kind === 'entry') };
      this.sheetParts.set(sheet, parts);
    }
    return parts;
  }
  sheetReceives(sheet: StepSheet): StepSheetInput[] { return this.partsOf(sheet).receives; }
  sheetAsks(sheet: StepSheet): StepSheetInput[] { return this.partsOf(sheet).asks; }

  personText(p?: StepSheetPerson | null): string { return !p ? '' : p.name ? p.name : p.email; }

  /** Chi approva la consegna: «tu», le persone del ruolo, o il solo ruolo; con il ruolo fra parentesi. */
  approvalText(sheet: StepSheet): string {
    const a = sheet.approval;
    if (!a) return '';
    const people = a.people.map(p => p.me ? this.translate.instant('AGENT_MAIL.SHEET.YOU') : this.personText(p)).join(', ');
    if (!people) return a.role || this.translate.instant('AGENT_MAIL.SHEET.APPROVES_UNKNOWN');
    return a.role ? `${people} (${a.role})` : people;
  }

  passTo = '';
  passNote = '';

  /** Il passo va a un collega che risponde dello stesso agente: esce dalla mia posta e va sul suo computer. */
  passStart(item: MailItem): void {
    if (!item?.assignment || !this.passTo || this.deciding) return;
    this.deciding = true;
    this.mailbox.passAssignment(item.assignment.id, this.passTo, this.passNote.trim() || undefined)
      .pipe(finalize(() => { this.deciding = false; })).subscribe({
        next: () => {
          const to = this.passTo;
          this.passing = false; this.passTo = ''; this.passNote = '';
          this.snackBar.open(this.translate.instant('AGENT_MAIL.TOSTART_PASSED', { step: item.assignment.step || item.assignment.toAgent, to }), 'OK', { duration: 5000 });
          this.reload();
        },
        error: (err) => this.showError(err),
      });
  }

  /** Non lo avvio: il motivo lo legge chi l'ha chiesto. */
  declineStart(item: MailItem): void {
    const reason = this.declineReason.trim();
    if (!item?.assignment || !reason || this.deciding) return;
    this.deciding = true;
    this.mailbox.declineAssignment(item.assignment.id, reason).pipe(finalize(() => { this.deciding = false; })).subscribe({
      next: () => {
        this.declining = false;
        this.declineReason = '';
        this.snackBar.open(this.translate.instant('AGENT_MAIL.TOSTART_DECLINED', { agent: item.assignment.toAgent }), 'OK', { duration: 4000 });
        this.reload();
      },
      error: (err) => { this.showError(err); if (err?.error?.taken) { this.declining = false; this.reload(); } },
    });
  }

  /** «Alfonso, Francesco»: i nomi, o le email di chi non ha un nome nella tabella. */
  namesOf(people: { name?: string | null; email: string }[]): string {
    return (people || []).map(p => p.name || p.email).join(', ');
  }

  private fromFederation(f: FederationRequest): MailItem {
    return {
      kind: 'federation', id: f.id, when: f.createdAt, from: f.fromOwner || '?', unread: true, federation: f,
      preview: this.translate.instant('AGENT_MAIL.FEDERATION_PREVIEW', { agent: f.targetAgent }),
    };
  }

  private fromChange(c: WorkflowChangeRequest): MailItem {
    return {
      kind: 'change', id: c.id, when: c.decidedAt || c.at, from: c.mine && c.status === 'pending' ? c.byName : this.ownersOf(c), unread: true, change: c,
      preview: this.translate.instant(c.status === 'pending' ? (c.mine ? 'AGENT_MAIL.CHANGE.PREVIEW_TODO' : 'AGENT_MAIL.CHANGE.PREVIEW_WAITING')
        : c.status === 'done' ? 'AGENT_MAIL.CHANGE.PREVIEW_DONE' : 'AGENT_MAIL.CHANGE.PREVIEW_DECLINED', { step: c.otherLabel, what: c.what }),
    };
  }

  ownersOf(c: WorkflowChangeRequest): string {
    return (c.owners || []).map(o => o.name || o.email).join(', ') || '?';
  }

  // ---- «Chiedi una modifica» (Il passo in vista, F4) ----

  /** La richiesta che si sta scrivendo dalla scheda del passo: il vicino scelto, che cosa serve, perché. */
  asking: { other: string; what: string; why: string } | null = null;
  /** Il «no» che si sta scrivendo a una richiesta: il perché è obbligatorio. */
  refusing: string | null = null;

  /** I passi vicini a cui si può chiedere: quelli di un agente, prima («before») e dopo («after»). */
  private readonly sheetNeighbours = new WeakMap<StepSheet, { key: string; step: string; label: string; direction: 'before' | 'after' }[]>();
  neighbours(sheet: StepSheet): { key: string; step: string; label: string; direction: 'before' | 'after' }[] {
    const known = this.sheetNeighbours.get(sheet);
    if (known) return known;
    const all: { key: string; step: string; label: string; direction: 'before' | 'after' }[] = [];
    this.sheetNeighbours.set(sheet, all);
    const add = (n: StepSheetNeighbour, direction: 'before' | 'after') => {
      if (!n || n.person || all.some(x => x.step === n.step && x.direction === direction)) return;
      all.push({ key: direction + ':' + n.step, step: n.step, label: n.label, direction });
    };
    for (const f of sheet.from || []) add(f, 'before');
    for (const d of [...(sheet.deliveries || []), ...(sheet.values || [])]) for (const u of d.usedBy || []) add(u, 'after');
    return all;
  }

  beginAsk(sheet: StepSheet): void {
    const first = this.neighbours(sheet)[0];
    this.asking = { other: first ? first.key : '', what: '', why: '' };
  }

  sendAsk(assignment: ToStartAssignment, sheet: StepSheet): void {
    const target = this.neighbours(sheet).find(n => n.key === this.asking?.other);
    if (!target || !this.asking.what.trim() || this.deciding) return;
    this.deciding = true;
    this.mailbox.askChange({
      projectPath: this.data.projectPath, round: assignment.workflowRound, step: sheet.step, other: target.step,
      direction: target.direction, what: this.asking.what, why: this.asking.why || null,
    }).pipe(finalize(() => { this.deciding = false; })).subscribe({
      next: (c) => {
        this.asking = null;
        this.snackBar.open(this.translate.instant('AGENT_MAIL.CHANGE.SENT', { who: this.ownersOf(c) }), undefined, { duration: 5000 });
        this.reload();
      },
      error: (err) => this.showError(err),
    });
  }

  decideChange(c: WorkflowChangeRequest, done: boolean): void {
    if (this.deciding || (!done && !(this.refusing || '').trim())) return;
    this.deciding = true;
    this.mailbox.decideChange(this.data.projectPath, c.id, done, done ? null : this.refusing)
      .pipe(finalize(() => { this.deciding = false; })).subscribe({
        next: (r) => {
          this.refusing = null;
          if (r.message) this.snackBar.open(r.message, this.translate.instant('COMMON.CLOSE'), { duration: r.adopted === false ? 15000 : 8000 });
          this.reload();
        },
        error: (err) => this.showError(err),
      });
  }

  seenChange(c: WorkflowChangeRequest): void {
    this.mailbox.seenChange(this.data.projectPath, c.id).subscribe({ next: () => this.reload(), error: (err) => this.showError(err) });
  }

  /** «Falla con MarkAgent»: il contesto della richiesta va alla sua scheda, che viene in primo piano con la domanda già fatta. */
  changeWithMark(c: WorkflowChangeRequest): void {
    if (this.aiChat.isStreaming) {
      this.snackBar.open(this.translate.instant('AGENT_MAIL.CHANGE.MARK_BUSY'), undefined, { duration: 5000 });
      return;
    }
    this.mailbox.briefChange(this.data.projectPath, c.id, this.serverMessages.connectionId || '').subscribe({
      next: () => {
        if (!this.aiChat.showTab()) {
          this.snackBar.open(this.translate.instant('AGENT_MAIL.CHANGE.MARK_HIDDEN'), undefined, { duration: 6000 });
          return;
        }
        this.dialogRef.close();
        this.aiChat.sendMessage(this.translate.instant('AGENT_MAIL.CHANGE.MARK_PROMPT', { who: c.byName, step: c.otherLabel, what: c.what }));
      },
      error: (err) => this.showError(err),
    });
  }

  select(item: MailItem): void {
    this.selected = item;
    this.asking = null;
    this.refusing = null;
    this.declining = false;
    this.cancellingRound = false;
    this.mergingRound = false;
    this.passing = false;
    this.choosing = null;
    this.consolidating = null;
    this.declineReason = '';
    this.document = null;
    this.replyDraft = '';
    this.artifacts = [];
    this.elsewhere = {};
    this.elsewhereCount = 0;
    this.loadArtifacts();

    // Aprire un messaggio è leggerlo.
    if (item.kind === 'message' && item.unread) {
      this.mailbox.markRead(item.id).subscribe({
        next: () => { item.unread = false; if (item.message) item.message.read = true; this.unread = Math.max(0, this.unread - 1); },
        error: () => { /* resta non letto: lo si vede dal pallino */ },
      });
    }
  }

  /** I messaggi del giro nati su un altro computer, per step: si leggono dentro lo step, non sono «da leggere». */
  elsewhere: { [step: string]: RoundMessage[] } = {};
  elsewhereCount = 0;
  /** I giri chiusi che «Archivia i giri chiusi» toglie dalla posta di tutti. */
  closedRounds = 0;

  private loadElsewhere(item: MailItem): void {
    this.mailbox.roundMessages(this.data?.projectPath || '', item.round.id).subscribe({
      next: r => {
        if (this.selected?.kind !== 'round' || this.selected.id !== item.id) return;
        const found = (r.messages || []).filter(m => !m.here);
        // Stessi messaggi di prima: non si ridisegna, così quello aperto resta aperto.
        if (this.elsewhereCount === found.length) return;
        const byStep: { [step: string]: RoundMessage[] } = {};
        for (const m of found) (byStep[m.step] = byStep[m.step] || []).push(m);
        this.elsewhere = byStep;
        this.elsewhereCount = found.length;
      },
      error: err => this.showError(err),
    });
  }

  archiveClosedRounds(): void {
    this.mailbox.archiveClosedRounds(this.data?.projectPath || '').subscribe({
      next: r => {
        this.snackBar.open(this.translate.instant('AGENT_MAIL.ROUNDS_ARCHIVED', { count: r.rounds }), 'OK', { duration: 4000 });
        this.reload();
      },
      error: err => this.showError(err),
    });
  }

  /** I percorsi di documenti che il messaggio cita, e dove stanno adesso. */
  private loadArtifacts(): void {
    const item = this.selected;
    if (item?.kind === 'round') { this.loadElsewhere(item); return; }
    if (!item || item.kind !== 'message') return;
    const paths = Array.from(new Set(((item.message.body || '').match(/[A-Za-z0-9_.\-\/]+\.md\b/g) || []).filter(p => p.includes('/'))));
    if (!paths.length) { this.artifacts = []; return; }
    // Il giro del messaggio: quello scritto sul messaggio (un incarico, un passo di una persona) o, per l'esito che un
    // agente scrive, quello del suo turno, come nell'elenco. Senza, un documento del ramo del giro risulta «non trovato».
    const run = (item.message.runId || '').replace(/-/g, '').toLowerCase();
    const round = item.message.workflowRound || (run ? this.rounds.find(r => r.runs.some(x => x.toLowerCase() === run))?.id : undefined);
    this.review.artifacts(this.data.projectPath, item.from, paths, round).subscribe({
      next: res => { if (this.selected === item) this.artifacts = res.artifacts || []; },
      error: () => { if (this.selected === item) this.artifacts = []; },
    });
  }

  takingLaunch = false;

  /** «Ci metto mano» su un lancio finito senza file, o in errore: si entra nella sua copia, dove si ritocca la scheda e si riesegue. */
  takeLaunch(item: MailItem): void {
    const inside = item.message!.nothingDelivered ? 'MAILBOX.TAKE_LAUNCH_INSIDE' : 'MAILBOX.TAKE_LAUNCH_INSIDE_FAILED';
    this.takingLaunch = true;
    this.workspace.takeLaunch(item.message!.launchRun!).pipe(finalize(() => { this.takingLaunch = false; })).subscribe({
      next: taken => {
        if (!taken) return;   // un altro ingresso o un'uscita è già in corso
        this.dialog.closeAll();
        this.mark.say(this.translate.instant(inside, { agent: taken.agent }) + (taken.notice ? '\n\n⚠️ ' + taken.notice : ''), [
          { labelKey: 'AGENT_REVIEW.TAKE_UNDERSTOOD', icon: '👍', handler: () => this.mark.hide() },
        ]);
      },
      error: err => this.snackBar.open(err?.error?.error || this.translate.instant('AGENT_REVIEW.TAKE_FAILED'), 'OK', { duration: 12000 }),
    });
  }

  /** Apre un artefatto qui dentro: dalla consegna dell'agente finché è da approvare, dal progetto dopo. */
  openArtifact(a: MailArtifact): void {
    if (a.state === 'missing' || a.state === 'toPull') return;
    // Un documento del giro (D20): si legge nella copia del giro, entrandoci se la finestra è altrove.
    if (a.state === 'inRound' && a.roundId && !this.insideRound(a.roundId)) {
      this.workspace.enterRound(a.roundId).subscribe({
        next: inside => { if (inside) this.openDocument(a.path, null); },
        error: () => {},
      });
      return;
    }
    this.openDocument(a.path, a.state === 'pending' ? a.requestId : null);
  }

  /** Un file di un lavoro da approvare: sempre dalla consegna. */
  openDelivered(request: MergeRequest, path: string): void {
    this.openDocument(path, request.id);
  }

  private openDocument(path: string, requestId: string | null): void {
    const clean = path.split('/').map(encodeURIComponent).join('/');
    const query = `connectionId=${encodeURIComponent(this.serverMessages.connectionId || '')}&theme=${this.themeService.getResolvedTheme()}&time=${Date.now()}`;
    const url = requestId
      ? `/api/MdExplorerWorktree/render-request/${requestId}/${clean}?${query}`
      : `/api/mdexplorer/${clean}?${query}&source=detached`;
    this.document = { path, pending: !!requestId, url: this.sanitizer.bypassSecurityTrustResourceUrl(url) };
  }

  /** La mappa del workflow del giro, con il passo di questo incarico in evidenza («Il passo in vista», F2). */
  openWorkflowMap(a: ToStartAssignment): void {
    if (!a.workflowRound || !a.sheet) return;
    const query = new URLSearchParams({
      projectPath: this.data?.projectPath || '', round: a.workflowRound, step: a.sheet.step,
      ConnectionId: this.serverMessages.connectionId || '', theme: this.themeService.getResolvedTheme(), time: String(Date.now()),
    });
    this.document = {
      path: this.translate.instant('AGENT_MAIL.SHEET.MAP_TITLE', { step: a.sheet.label }), pending: false, map: true,
      url: this.sanitizer.bypassSecurityTrustResourceUrl(`/api/MdExplorerWorkflowMap/render?${query.toString()}`),
    };
  }

  /** Dalla mappa: i legami dei parametri si cambiano nelle impostazioni dei workflow; alla chiusura la mappa si ridisegna. */
  changeBindings(): void {
    const shown = this.selected?.assignment;
    this.dialog.open(WorkflowSettingsDialogComponent, {
      width: '900px', maxWidth: '96vw', maxHeight: '92vh',
      data: { projectPath: this.data?.projectPath || '' },
    }).afterClosed().subscribe(() => {
      // Vale subito (D8): il giro aperto prende i legami com'è adesso il workflow; che cosa è successo lo dice il servizio.
      const redraw = () => { if (shown && this.document?.map) this.openWorkflowMap(shown); };
      if (!shown?.workflowRound) { redraw(); return; }
      this.mailbox.adoptRound(this.data?.projectPath || '', shown.workflowRound).subscribe({
        next: (r) => {
          if (r.changed?.length || !r.adopted) this.snackBar.open(r.message, this.translate.instant('COMMON.CLOSE'), { duration: r.adopted ? 8000 : 15000 });
          redraw();
          if (r.changed?.length) this.reload();
        },
        error: (err) => { this.showError(err); redraw(); },
      });
    });
  }

  closeDocument(): void {
    this.document = null;
  }

  /** La richiesta da approvare che contiene un artefatto: per passare dal messaggio alla decisione. */
  goToReview(a: MailArtifact): void {
    const item = this.items.find(i => i.kind === 'review' && i.id === a.requestId);
    if (item) this.select(item);
  }

  canReply(): boolean {
    return this.selected?.kind === 'message' && this.replyDraft.trim().length > 0 && !this.sending && !this.replyLock();
  }

  /** Perché a questo messaggio non si può rispondere adesso (null = si può). L'ordine lo impone anche il servizio. */
  replyLock(): 'pending' | 'rejected' | null {
    const artifact = this.selected?.message?.artifact;
    return artifact === 'pending' || artifact === 'rejected' ? artifact : null;
  }

  /**
   * Il pulsante premuto che aspetta qualcosa da chi preme: la scelta di chi fa ogni passo (agenti o ruoli di un team) e,
   * per l'esito del passo di una persona, i valori che porta.
   */
  choosing: { reply: MailReply; targets: ReplyTarget[]; picks: { [step: string]: string }; values: { [name: string]: string }; valueNames: string[] } | null = null;

  /**
   * Un pulsante di risposta: invia il messaggio che la scheda dell'agente dichiara per quella risposta. Se fa partire un
   * passo di un agente con un team, prima si sceglie chi lo fa: da lì ne risponde quella persona.
   */
  replyWith(r: MailReply): void {
    const message = this.selected?.message;
    if (this.sending || this.replyLock() || !message) return;
    this.sending = true;
    this.mailbox.replyTargets(message.id, r.id).pipe(finalize(() => { this.sending = false; })).subscribe({
      next: (res) => {
        // Un pulsante del workflow non sveglia l'agente che l'ha proposto: fa partire i passi del giro, ciascuno avviato poi
        // da chi ne risponde. Il controllo «lavoro non salvato» lo fa chi li avvia.
        // Il «tocca a te» di una persona: il pulsante è il suo esito, chiude il passo e non sveglia nessun agente.
        const workflow = (res.targets || []).length > 0 || !!message.personStep;
        const toChoose = (res.targets || []).filter(t => t.needsChoice);
        const valueNames = message.personStep ? Object.keys(r.values || {}) : [];
        if (!toChoose.length && !valueNames.length) { this.send(r.message, true, undefined, workflow); return; }
        // Lo step di un agente parte da «Il primo disponibile» (17/12/2026): chi preme può scegliere una persona.
        const picks: { [step: string]: string } = {};
        for (const t of toChoose) if (!t.person) picks[t.step] = '@any';
        this.choosing = { reply: r, targets: toChoose, picks, values: {}, valueNames };
      },
      error: (err) => this.showError(err),
    });
  }

  canConfirmChoice(): boolean {
    return !!this.choosing && this.choosing.targets.every(t => !!this.choosing!.picks[t.step])
      && this.choosing.valueNames.every(n => !!(this.choosing!.values[n] || '').trim()) && !this.sending;
  }

  confirmChoice(): void {
    if (!this.canConfirmChoice()) return;
    const c = this.choosing!;
    this.send(c.reply.message, true, { ...c.picks }, true, c.valueNames.length ? { ...c.values } : undefined);
  }

  /** Il campo libero: l'agente lo riceve con il suo messaggio citato. */
  reply(): void {
    this.send(this.replyDraft.trim(), false);
  }

  private send(body: string, choice: boolean, assign?: { [step: string]: string }, workflow = false, values?: { [name: string]: string }): void {
    const message = this.selected?.message;
    if (!message || !body) return;
    this.sending = true;
    // Rispondere sveglia l'agente: prima si dice se nella cartella c'è lavoro che lui non vedrebbe. Chiudere il passo di una
    // persona: prima che cosa entra nel giro (D20), autorizzato da lei.
    (message.personStep && !message.recheck ? this.beforeCloseStep(message)
      : workflow ? of(true) : this.startGuard.beforeStart(this.data?.projectPath || '', message.fromAgent)).pipe(
      switchMap(go => go ? this.mailbox.reply(message.conversationId, body, choice, message.id, assign, values) : EMPTY),
      finalize(() => { this.sending = false; }),
    ).subscribe({
      next: (res) => {
        this.sending = false;
        this.replyDraft = '';
        this.choosing = null;
        this.expectingUntil = Date.now() + 10 * 60 * 1000;
        this.watchAwaited(this.items);
        // Un pulsante del workflow fa partire subito i passi: i loro «da avviare» sono già nella posta.
        if (res.workflow) this.reload();
        // Il pulsante di un giro non arriva all'agente: fa partire i passi del workflow. Dire «risposta inviata» sarebbe falso.
        this.snackBar.open(this.translate.instant(res.workflow ? 'MAILBOX.REPLY_WORKFLOW' : 'MAILBOX.REPLY_SENT', { agent: res.toAgent }), 'OK', { duration: 4000 });
      },
      error: (err) => { this.sending = false; this.showError(err); },
    });
  }

  /**
   * D20: prima di chiudere il passo di una persona, che cosa entra nel giro da dove lei scrive (la copia del giro, o la
   * cartella per un giro senza ramo suo): file non salvati e commit non pubblicati. Lei lo autorizza con il messaggio del
   * commit, MDE fa il commit e lo pubblica; poi il passo si chiude. Niente da salvare = si chiude subito.
   */
  private beforeCloseStep(message: MailboxMessage): Observable<boolean> {
    if (!message.workflowRound) return of(true);
    return this.workspace.roundPending(message.workflowRound).pipe(
      switchMap(pending => {
        if (!pending.uncommitted.length && !pending.unpublished.length) return of(true);
        return this.dialog.open(LeaveAgentCopyDialogComponent, {
          data: { agent: this.selected?.from || '', pending, mode: 'step' }, autoFocus: false,
        }).afterClosed().pipe(
          switchMap(text => text === null || text === undefined ? of(false)
            : this.workspace.roundSave(message.workflowRound!, typeof text === 'string' ? text : text.message).pipe(map(() => true))));
      }),
    );
  }

  /** D20: questa finestra lavora nella copia di questo giro. */
  insideRound(roundId: string | undefined): boolean {
    return !!roundId && this.workspace.insideRound$.value?.roundId === roundId;
  }

  /** D20: «Entra nel giro»: la finestra di MDE lavora nella copia del giro; la posta si chiude per lasciare vedere l'albero. */
  enterRound(roundId: string | undefined): void {
    if (!roundId || this.deciding) return;
    this.deciding = true;
    this.workspace.enterRound(roundId).pipe(finalize(() => { this.deciding = false; })).subscribe({
      next: r => { if (r) this.dialogRef.close(); },
      error: err => this.showError(err),
    });
  }

  /** D20: prima di chiudere il ramo del giro si esce dalla sua copia, se ci si è dentro. */
  /**
   * Prima di chiudere la copia del giro (annullare o fondere): se dentro c'è lavoro non salvato il servizio rifiuta, e lo si
   * dice PRIMA di uscire dalla copia; altrimenti la persona si ritrova fuori con il giro ancora aperto (08/12/2026).
   */
  private leaveRoundIfSaved(roundId: string): Observable<boolean> {
    const unsaved = this.insideRound(roundId)
      ? this.workspace.roundPending(roundId).pipe(map(p => p.uncommitted.reduce((all, r) => all.concat(r.files), [] as string[])))
      : of([] as string[]);
    return unsaved.pipe(switchMap(files => {
      if (!files.length) return this.outOfRound(roundId);
      this.deciding = false;
      this.snackBar.open(this.translate.instant('AGENT_MAIL.ROUND_CLOSE_UNSAVED', { files: files.join(', ') }), 'OK', { duration: 12000 });
      return EMPTY;
    }));
  }

  private outOfRound(roundId: string): Observable<boolean> {
    return this.insideRound(roundId) ? this.workspace.leaveRound() : of(true);
  }

  /** Archivia il messaggio aperto: esce dall'elenco, e la selezione passa al successivo. */
  archive(item: MailItem): void {
    if (item?.kind !== 'message') return;
    const index = this.items.indexOf(item);
    this.mailbox.archive(item.id).subscribe({
      next: () => {
        this.items = this.items.filter(i => i !== item);
        this.messageCount = Math.max(0, this.messageCount - 1);
        if (item.unread) this.unread = Math.max(0, this.unread - 1);
        const next = this.items.slice(Math.min(index, this.items.length - 1)).find(selectable) || [...this.items].reverse().find(selectable);
        if (next) this.select(next); else { this.selected = null; this.artifacts = []; this.document = null; }
      },
      error: (err) => this.showError(err),
    });
  }

  /** Riporta in posta un messaggio archiviato. */
  unarchive(item: MailItem): void {
    if (item?.kind !== 'message') return;
    this.mailbox.unarchive(item.id).subscribe({
      next: () => this.reload(),
      error: (err) => this.showError(err),
    });
  }

  /** I messaggi letti della sezione Messaggi: quelli che «Archivia i letti» toglie dall'elenco. */
  readToArchive: string[] = [];

  /** «Archivia i letti» (P4): un messaggio non letto non si archivia senza averlo aperto. */
  archiveRead(): void {
    if (!this.readToArchive.length) return;
    this.mailbox.archiveMany(this.readToArchive).subscribe({
      next: () => this.reload(),
      error: (err) => this.showError(err),
    });
  }

  /** I workflow del progetto che si possono avviare (01/12/2026: si avvia il workflow, non un agente). */
  startable: StartableWorkflow[] = [];
  /** I documenti dei workflow del progetto: quelli che si possono configurare, anche con errori. */
  workflowDocuments: string[] = [];

  private loadStartable(): void {
    this.mailbox.startableWorkflows(this.data?.projectPath || '').subscribe({
      next: r => { this.startable = r.workflows || []; },
      error: () => { this.startable = []; },
    });
    this.mailbox.workflowDocuments(this.data?.projectPath || '').subscribe({
      next: r => { this.workflowDocuments = r.documents || []; },
      error: () => { this.workflowDocuments = []; },
    });
  }

  /** Le impostazioni dei workflow: variabili iniziali e legami dei parametri degli agenti. */
  openWorkflowSettings(document?: string): void {
    this.dialog.open(WorkflowSettingsDialogComponent, {
      width: '900px',
      maxWidth: '96vw',
      maxHeight: '92vh',
      data: { projectPath: this.data?.projectPath || '', document },
    }).afterClosed().subscribe(() => this.reload());
  }

  /**
   * «Avvia un workflow»: la finestra con le sue variabili iniziali, la stessa che apre l'icona accanto al documento del
   * workflow nell'albero.
   */
  openStartWorkflow(document?: string): void {
    this.dialog.open(WorkflowStartDialogComponent, {
      width: '760px',
      maxWidth: '96vw',
      maxHeight: '92vh',
      data: { projectPath: this.data?.projectPath || '', document },
    }).afterClosed().subscribe(res => {
      if (res?.settings) { this.openWorkflowSettings(res.document); return; }
      if (res?.started) {
        this.snackBar.open(this.translate.instant('AGENT_MAIL.WORKFLOW_STARTED', { name: res.title }) + (res.where ? ' ' + res.where : ''), 'OK',
          { duration: res.notes?.length ? 15000 : 7000 });
        this.expectingUntil = Date.now() + 10 * 60 * 1000;
      }
      this.reload();
    });
  }

  /** «Annulla il giro» aperto, con il motivo scritto (facoltativo). */
  cancellingRound = false;
  cancelRoundNote = '';
  /** D18: l'elenco delle correzioni del ramo del giro, le scelte, e se si sta ancora leggendo. */
  cancelPickLoad: (() => Observable<RoundStructure>) | null = null;
  cancelPickDiff: ((path: string) => Observable<{ diff: string }>) | null = null;
  cancelPicks: StructurePick[] = [];
  cancelPicksLoading = false;

  /** «Annulla il giro» aperto: con un ramo suo, si legge che cosa si perderebbe. */
  askCancelRound(item: MailItem): void {
    this.cancellingRound = true;
    this.cancelRoundNote = '';
    this.cancelPicks = [];
    const r = item?.round;
    const own = !!r?.ownBranch;
    this.cancelPicksLoading = own;
    const projectPath = this.data?.projectPath || '';
    this.cancelPickLoad = own ? () => this.mailbox.roundStructure(projectPath, r!.id, r!.baseBranch, []) : null;
    this.cancelPickDiff = own ? (path: string) => this.mailbox.roundStructureDiff(projectPath, r!.id, r!.baseBranch, path) : null;
  }

  closeCancelRound(): void {
    this.cancellingRound = false; this.cancelRoundNote = '';
    this.cancelPickLoad = null; this.cancelPickDiff = null; this.cancelPicks = []; this.cancelPicksLoading = false;
  }

  /** I passi non riusciti o rifiutati che dicono perché: il motivo va in evidenza in cima al giro. */
  /** «Fai ripartire» un passo non riuscito: un tentativo nuovo, «da avviare» al suo responsabile. */
  retryStep(round: MailRound, step: string): void {
    if (this.deciding) return;
    this.deciding = true;
    this.mailbox.retryStep(this.data?.projectPath || '', round.id, step).subscribe({
      next: () => {
        this.deciding = false;
        this.snackBar.open(this.translate.instant('AGENT_MAIL.ROUND_RETRY_DONE'), 'OK', { duration: 5000 });
        this.reload();
      },
      error: err => { this.deciding = false; this.showError(err); },
    });
  }

  problemSteps(round: MailRound): MailRound['steps'] {
    return (round?.steps || []).filter(s => (!!s.note || !!s.canRestart) && ['failed', 'rejected', 'declined'].includes(s.state));
  }

  /** La chiave del testo dello stato di un giro: annullato, concluso, fermo, in corso. */
  roundStateKey(r: { cancelled?: boolean; finished: boolean; stopped?: boolean }): string {
    return r.cancelled ? 'AGENT_MAIL.ROUND_CANCELLED' : r.finished ? 'AGENT_MAIL.ROUND_FINISHED' : r.stopped ? 'AGENT_MAIL.ROUND_STOPPED' : 'AGENT_MAIL.ROUND_PROGRESS';
  }

  /** «Annulla il giro»: niente del giro riparte, gli incarichi escono dalla posta, i turni si fermano, e il giro va nell'archivio. */
  cancelRound(item: MailItem): void {
    if (!item?.round || this.deciding) return;
    this.deciding = true;
    // Dentro la copia del giro con lavoro non salvato il servizio rifiuta l'annullamento: lo si dice PRIMA di uscire dalla
    // copia, altrimenti la persona si ritrova fuori con il giro ancora aperto (08/12/2026, prova della demo).
    const id = item.round.id;
    this.leaveRoundIfSaved(id).pipe(
      switchMap(out => out ? this.mailbox.cancelRound(this.data?.projectPath || '', item.round!.id, this.cancelRoundNote, this.cancelPicks) : EMPTY),
    ).subscribe({
      next: () => {
        this.deciding = false;
        this.closeCancelRound();
        this.snackBar.open(this.translate.instant('AGENT_MAIL.ROUND_CANCELLED_DONE', { name: item.from }), 'OK', { duration: 4000 });
        this.selected = null;
        this.reload();
      },
      error: (err) => { this.deciding = false; this.showError(err); },
    });
  }

  /** «Porta la struttura del workflow» (D19), con la scelta di tenere il ramo del giro come ramo di progetto. */
  openStructure(item: MailItem): void {
    const r = item?.round;
    if (!r?.ownBranch) return;
    this.dialog.open(RoundStructureDialogComponent, {
      width: '760px',
      data: { projectPath: this.data?.projectPath || '', roundId: r.id, branch: r.branch, baseBranch: r.baseBranch, over: r.finished || r.stopped },
    }).afterClosed().subscribe(done => {
      if (!done) return;
      // Tenuto come ramo di progetto: la copia del giro è chiusa, e chi ci lavorava torna al progetto.
      if (this.insideRound(r.id) && done === 'kept') this.workspace.leaveRound().subscribe({ error: () => { /* già fuori */ } });
      this.snackBar.open(this.translate.instant('AGENT_MAIL.ROUND_STRUCTURE_DONE'), 'OK', { duration: 5000 });
      this.reload();
    });
  }

  /** «Fondi nel ramo di partenza»: in conflitto non cambia niente e dice i file. */
  /** «Fondi in …» chiede conferma: porta tutto il ramo del giro nel ramo di partenza e poi lo cancella. */
  mergingRound = false;

  mergeRound(item: MailItem): void {
    const r = item?.round;
    if (!r?.ownBranch || this.deciding) return;
    this.mergingRound = false;
    this.deciding = true;
    this.leaveRoundIfSaved(r.id).pipe(
      switchMap(out => out ? this.mailbox.mergeRound(this.data?.projectPath || '', r.id) : EMPTY),
    ).subscribe({
      next: res => {
        this.deciding = false;
        const text = this.translate.instant('AGENT_MAIL.ROUND_MERGED_DONE', { into: res.branch }) + (res.folder ? ' ' + res.folder : '');
        this.snackBar.open(text, 'OK', { duration: 8000 });
        this.reload();
      },
      error: err => { this.deciding = false; this.showError(err); },
    });
  }

  /** «Archivia il giro» (un giro concluso, con i suoi messaggi) o «Riporta in posta». */
  archiveRound(item: MailItem, archive: boolean): void {
    if (!item?.round) return;
    this.mailbox.archiveRound(this.data?.projectPath || '', item.round.id, archive).subscribe({
      next: () => {
        this.snackBar.open(this.translate.instant(archive ? 'AGENT_MAIL.ROUND_ARCHIVED' : 'AGENT_MAIL.ROUND_UNARCHIVED', { name: item.from }), 'OK', { duration: 4000 });
        this.selected = null;
        this.reload();
      },
      error: (err) => this.showError(err),
    });
  }

  /** «Prendo io» su un passo del giro che era di chi non risponde più dell'agente. */
  takeStep(item: MailItem, step: AwaitedWork): void {
    if (!item?.round || !step?.step) return;
    this.mailbox.takeStep(this.data?.projectPath || '', item.round.id, step.step).subscribe({
      next: () => {
        this.snackBar.open(this.translate.instant('AGENT_MAIL.STEP_TAKEN', { step: step.label }), 'OK', { duration: 4000 });
        this.reload();
      },
      error: (err) => this.showError(err),
    });
  }

  toggleArchive(): void {
    this.showArchive = !this.showArchive;
    this.selected = null;
    this.reload();
  }

  approveFederation(f: FederationRequest): void {
    this.deciding = true;
    this.federation.approve(f.id).subscribe({
      next: (res) => {
        this.deciding = false;
        this.snackBar.open(this.translate.instant('FEDERATION.APPROVED', { agent: res.targetAgent }), 'OK', { duration: 5000 });
        this.reload();
      },
      error: (err) => { this.deciding = false; this.showError(err); },
    });
  }

  rejectFederation(f: FederationRequest): void {
    this.deciding = true;
    this.federation.reject(f.id).subscribe({
      next: () => { this.deciding = false; this.reload(); },
      error: (err) => { this.deciding = false; this.showError(err); },
    });
  }

  // ---- «Consolida nella memoria» (dal menu del messaggio, solo con la memoria accesa) ----

  /** La memoria degli agenti è accesa in questo progetto (lo dice la lettura dei fatti: spenta = 409). */
  memoryOn = false;
  consolidating: { conversationId: string; agent: string; facts: (MemFact & { selected: boolean })[]; busy: boolean } | null = null;

  private probeMemory(): void {
    this.mailbox.memoryFacts(this.data?.projectPath || '').subscribe({
      next: () => this.memoryOn = true,
      error: () => this.memoryOn = false,
    });
  }

  /** I fatti in memoria dell'agente del messaggio, da scegliere: quelli scelti vanno nella sua scheda, il resto decade. */
  startConsolidate(item: MailItem): void {
    const m = item?.message;
    if (!m) return;
    if (this.consolidating?.conversationId === m.conversationId) { this.consolidating = null; return; }
    this.consolidating = { conversationId: m.conversationId, agent: m.fromAgent, facts: [], busy: true };
    this.mailbox.memoryFacts(this.data?.projectPath || '').subscribe({
      next: (res) => {
        if (!this.consolidating) return;
        this.consolidating.facts = (res.facts || [])
          .filter(f => !f.shared && (f.agent || '').toLowerCase() === m.fromAgent.toLowerCase())
          .map(f => ({ ...f, selected: false }));
        this.consolidating.busy = false;
      },
      error: (err) => { this.consolidating = null; this.showError(err); },
    });
  }

  confirmConsolidate(): void {
    const c = this.consolidating;
    if (!c || c.busy) return;
    c.busy = true;
    const promote = c.facts.filter(f => f.selected).map(f => ({ factUri: f.factUri, graph: f.graph, statement: f.statement }));
    this.mailbox.consolidate(c.conversationId, this.data?.projectPath || '', promote).subscribe({
      next: (res) => {
        this.consolidating = null;
        this.snackBar.open(res.memoryDisabled
          ? this.translate.instant('CONSOLIDATE.DISABLED')
          : this.translate.instant('CONSOLIDATE.DONE', { promoted: res.promoted || 0, decayed: res.decayed || 0, deleted: res.deleted || 0 }), 'OK', { duration: 8000 });
      },
      error: (err) => { if (this.consolidating) this.consolidating.busy = false; this.showError(err); },
    });
  }

  close(): void {
    this.dialogRef.close();
  }

  trackItem = (_: number, i: MailItem) => i.kind + ':' + (i.parentRound ? i.parentRound + '/' : '') + i.id;

  private showError(err: any): void {
    // Il primo disponibile: «già in carico a …» non è un guasto, l'ha preso un altro prima.
    this.snackBar.open(takenMessage(err, this.translate) || err?.error?.error || err?.message || this.translate.instant('AGENT_MAIL.ACTION_ERROR'), 'OK', { duration: 8000 });
  }
}
