import { Injectable, NgZone } from '@angular/core';
import { MatLegacyDialog as MatDialog } from '@angular/material/legacy-dialog';
import { MatLegacySnackBar as MatSnackBar } from '@angular/material/legacy-snack-bar';
import { TranslateService } from '@ngx-translate/core';
import { BehaviorSubject } from 'rxjs';
import { MdServerMessagesService } from '../signalR/services/server-messages.service';
import { MailboxService } from '../md-explorer/services/mailbox.service';
import { AgentMailComponent } from '../md-explorer/components/agent-mail/agent-mail.component';

/**
 * La metà "la città parla all'umano" della Fase 4a. Ascolta l'evento SignalR
 * `agentMessageReceived` (un cittadino ha scritto a `user`): mostra un toast con
 * azione "Apri" e mantiene il conteggio dei non-letti (`unread$`) che il toolbar
 * lega al badge della campanella. È il gemello di AiNotificationService per la mailbox.
 */
/** Due percorsi di progetto sono lo stesso: barre e maiuscole non contano. */
const samePath = (a: string, b: string) => {
  const norm = (p: string) => (p || '').replace(/\\/g, '/').replace(/\/+$/, '').toLowerCase();
  return norm(a) === norm(b);
};

@Injectable({ providedIn: 'root' })
export class AgentMailboxNotificationService {

  /** Non-letti correnti: il toolbar ci lega il badge della campanella. */
  public unread$ = new BehaviorSubject<number>(0);

  /** Progetto corrente su cui contare i non-letti (impostato dal toolbar). */
  private currentProjectPath = '';

  /** Il tag delle notifiche di sistema della posta; dopo, l'id della consegna da aprire (o niente). */
  private static readonly Tag = 'mde-mail:';
  /** Una consegna e la risposta dello stesso turno arrivano insieme: una notifica sola. */
  private static readonly QuietMs = 5000;
  private lastSystemNotification = 0;

  constructor(
    private snackBar: MatSnackBar,
    private dialog: MatDialog,
    private translate: TranslateService,
    private mailbox: MailboxService,
    private serverMessages: MdServerMessagesService,
    private zone: NgZone,
  ) {
    // Clic sulla notifica di sistema (Electron): si apre la posta, sulla consegna se la notifica era di una consegna.
    (window as any).electronAPI?.onNotificationClicked?.((tag: string) => {
      if (!tag?.startsWith(AgentMailboxNotificationService.Tag)) return;
      const reviewId = tag.slice(AgentMailboxNotificationService.Tag.length) || null;
      this.zone.run(() => this.open(0, reviewId));
    });
    this.serverMessages.agentMessageReceived$.subscribe(evt => this.onMessage(evt));
    // Richiesta federata (§12.6): toast prioritario + apertura sul tab del gate.
    this.serverMessages.federationRequestReceived$.subscribe(evt => this.onFederationRequest(evt));
    // Fase 7e — un agente ha toccato il codice (submodule): awareness, solo info (nessun diff).
    this.serverMessages.submoduleTouchedByAgent$.subscribe(evt => this.onSubmoduleTouched(evt));
    // Delega interna: consapevolezza, non permesso — il gate custodisce la fiducia fra umani
    // diversi, e verso sé stessi non ha niente da custodire.
    this.serverMessages.agentDelegationRouted$.subscribe(evt => this.onDelegationRouted(evt));
    // Un incarico aspetta che tu lo avvii (workflow, start: ask-owner): finché non lo fai, il lavoro di qualcuno è fermo.
    this.serverMessages.agentStartRequested$.subscribe(evt => this.onStartRequested(evt));
    this.serverMessages.agentMergeRequested$.subscribe(evt => this.onMergeRequested(evt));
    this.serverMessages.agentJobProgress$.subscribe(evt => { 
      if (evt.phase === 'completed' && evt.nothingDelivered) this.onEndedBadly(evt, 'MAILBOX.NOTHING_DELIVERED_TOAST');
      if (evt.phase === 'failed' || evt.phase === 'error') this.onEndedBadly(evt, 'APP.AGENT_FAILED');
    });
    this.serverMessages.agentMergeClosed$.subscribe(() => this.refresh());
  }

  /** Quando ogni agente ha finito l'ultimo turno, con una consegna o senza: vedi onMessage. */
  private ended = new Map<string, number>();

  /**
   * Un agente ha consegnato il suo lavoro da un posto isolato: c'è qualcosa da rivedere e da unire. Il numero sul
   * pulsante si aggiorna e un avviso porta dritti alla consegna — anche a città spenta, dove nessun altro lo direbbe.
   */
  private onMergeRequested(evt: { projectPath: string; agentName: string; files: number; requestId?: string; launchedBy?: string }): void {
    this.refresh();
    this.ended.set(evt.agentName, Date.now());
    const text = this.translate.instant(evt.launchedBy ? 'MAILBOX.DELIVERY_TOAST_COLLEAGUE' : 'MAILBOX.DELIVERY_TOAST',
      { agent: evt.agentName || '?', files: evt.files ?? 0, who: evt.launchedBy });
    this.notifySystem(text, evt.projectPath, evt.requestId);
    const toast = this.snackBar.open(
      text,
      this.translate.instant('MAILBOX.DELIVERY_TOAST_REVIEW'),
      { duration: 15000, horizontalPosition: 'right', verticalPosition: 'bottom', panelClass: ['kg-stale-snack'] });
    toast.onAction().subscribe(() => this.open(0, evt.requestId));
  }

  /** Un agente ha finito senza file o in errore: chi aspetta la consegna deve saperlo, e trovare subito il perché. */
  private onEndedBadly(evt: { agentName: string; fromAgent?: string; projectPath?: string; error?: string }, key: string): void {
    this.refresh();
    const agent = evt.fromAgent || evt.agentName || '?';
    this.ended.set(agent, Date.now());
    const text = this.translate.instant(key, { agent, error: evt.error || this.translate.instant('APP.UNKNOWN_ERROR') });
    this.lastSystemNotification = 0;   // l'avviso «ti ha scritto» è di pochi secondi fa: questo dice di più
    this.notifySystem(text, evt.projectPath);
    this.snackBar.open(text, this.translate.instant('MAILBOX.TOAST_OPEN'),
      { duration: 20000, horizontalPosition: 'right', verticalPosition: 'bottom', panelClass: ['kg-stale-snack'] })
      .onAction().subscribe(() => this.open());
  }

  private onStartRequested(evt: { fromAgent: string; toAgent: string; step?: string; projectPath: string }): void {
    this.refresh();
    const text = this.translate.instant('MAILBOX.START_TOAST', { from: evt.fromAgent || '?', agent: evt.toAgent || '?', step: evt.step || evt.toAgent || '?' });
    const toast = this.snackBar.open(text, this.translate.instant('MAILBOX.TOAST_OPEN'),
      { duration: 15000, horizontalPosition: 'right', verticalPosition: 'bottom', panelClass: ['kg-stale-snack'] });
    toast.onAction().subscribe(() => this.open());
    this.notifySystem(text, evt.projectPath);
  }

  /**
   * MdExplorer ridotto o dietro altre finestre: notifica del sistema e icona che lampeggia nella barra delle applicazioni,
   * perché l'avviso dentro l'app non lo vede nessuno (18/12/2026). In primo piano basta l'avviso interno.
   * In Electron la notifica nativa (il clic apre la posta, sulla consegna se c'è); nel browser quella del browser.
   */
  private async notifySystem(text: string, projectPath?: string, reviewId?: string): Promise<void> {
    // La posta mostra il progetto aperto: la notifica di un altro progetto porterebbe a una posta dove non c'è.
    if (projectPath && this.currentProjectPath && !samePath(projectPath, this.currentProjectPath)) return;
    const now = Date.now();
    if (now - this.lastSystemNotification < AgentMailboxNotificationService.QuietMs) return;
    // Prima dell'attesa: i due eventi dello stesso turno arrivano insieme e passerebbero entrambi il controllo.
    this.lastSystemNotification = now;
    try {
      const api = (window as any).electronAPI;
      const focused = api?.isWindowFocused ? await api.isWindowFocused() : (!document.hidden && document.hasFocus());
      if (focused) return;
      const title = this.translate.instant('MAILBOX.SYSTEM_NOTIFICATION_TITLE');
      if (api?.showNotification) {
        api.showNotification(title, text, { silent: false, tag: AgentMailboxNotificationService.Tag + (reviewId || '') });
        api.flashTaskbarIcon?.();
        return;
      }
      if (typeof Notification === 'undefined') return;
      const show = () => new Notification(title, { body: text });
      if (Notification.permission === 'granted') show();
      else if (Notification.permission !== 'denied') Notification.requestPermission().then(p => { if (p === 'granted') show(); });
    } catch { /* la notifica di sistema è in più: badge e avviso nell'app ci sono comunque */ }
  }

  /** Il toolbar comunica il progetto attivo; ricarichiamo il conteggio non-letti. */
  public setProject(projectPath: string): void {
    this.currentProjectPath = projectPath || '';
    this.refresh();
  }

  /** Ricarica il badge non-letti dal Service (fonte autoritativa). */
  public refresh(): void {
    this.mailbox.unreadCount(this.currentProjectPath).subscribe({
      // Il badge conta ciò che aspetta una decisione, non i messaggi da leggere (La posta in ordine, P2).
      next: (res) => this.unread$.next(res.todo ?? res.unread ?? 0),
      error: () => { /* best-effort: il badge non deve rompere la UI */ },
    });
  }

  /**
   * Apre la posta degli agenti: una pagina a tutto schermo, sopra il progetto, con messaggi, lavori da
   * approvare e richieste dei colleghi in un elenco solo. Le conversazioni (tab 1) restano nella finestra
   * di prima, che la pagina sa aprire.
   */
  /** Apre la posta degli agenti a tutto schermo (la finestra di prima non c'è più: «La posta in ordine», F4). */
  /** `reviewId`: la consegna da mostrare subito (dal diario del turno, o dall'avviso di consegna). */
  public open(_initialTab: number = 0, reviewId?: string | null): void {
    const page = this.dialog.open(AgentMailComponent, {
      width: '100vw',
      height: '100vh',
      maxWidth: '100vw',
      maxHeight: '100vh',
      panelClass: 'agent-mail-page',
      position: { top: '0', left: '0' },
      autoFocus: false,
      data: { projectPath: this.currentProjectPath, selectReviewId: reviewId || null },
    });
    page.afterClosed().subscribe(() => this.refresh());
  }

  private onFederationRequest(evt: { fromOwner: string; scope: string }): void {
    const text = this.translate.instant('FEDERATION.TOAST', { owner: evt.fromOwner || '?', scope: evt.scope || '?' });
    this.notifySystem(text);
    const toast = this.snackBar.open(
      text,
      this.translate.instant('FEDERATION.TOAST_REVIEW'),
      { duration: 12000, horizontalPosition: 'right', verticalPosition: 'bottom', panelClass: ['kg-stale-snack'] });
    toast.onAction().subscribe(() => this.open(2));   // apre sul tab "Richieste federate"
  }

  private onSubmoduleTouched(evt: { agent: string; submodule: string }): void {
    // Awareness only (§6bis): l'agente ha prodotto codice nel submodule; il push è dell'umano.
    this.snackBar.open(
      this.translate.instant('SUBMODULE_GATE.TOAST', { agent: evt.agent || '?', submodule: evt.submodule || '?' }),
      this.translate.instant('COMMON.OK'),
      { duration: 12000, horizontalPosition: 'right', verticalPosition: 'bottom', panelClass: ['kg-stale-snack'] });
  }

  private onDelegationRouted(evt: { fromAgent: string; toAgent: string; scope: string }): void {
    // Informativo e non bloccante, ma con l'azione per aprire il viewer: se la stessa delega
    // ricorre spesso, e' la mappa di ownership che sta chiedendo di essere rivista.
    const toast = this.snackBar.open(
      this.translate.instant('MAILBOX.DELEGATION_TOAST', {
        from: evt.fromAgent || '?', to: evt.toAgent || '?', scope: evt.scope || '?',
      }),
      this.translate.instant('MAILBOX.TOAST_OPEN'),
      { duration: 9000, horizontalPosition: 'right', verticalPosition: 'bottom' });
    toast.onAction().subscribe(() => this.open(1));   // tab "Conversazioni"
  }

  private onMessage(evt: { fromAgent: string; projectPath: string }): void {
    // Aggiorna il badge dalla fonte autoritativa (conta anche eventuali arretrati).
    this.refresh();
    // Il messaggio può arrivare un attimo dopo la fine del turno: l'avviso generico coprirebbe quello che dice che cosa fare.
    if (Date.now() - (this.ended.get(evt.fromAgent) || 0) < 15000) return;

    const text = this.translate.instant('MAILBOX.TOAST', { agent: evt.fromAgent });
    this.notifySystem(text, evt.projectPath);
    const toast = this.snackBar.open(
      text,
      this.translate.instant('MAILBOX.TOAST_OPEN'),
      { duration: 8000, horizontalPosition: 'right', verticalPosition: 'bottom' });
    toast.onAction().subscribe(() => this.open());
  }
}
