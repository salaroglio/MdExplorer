import { Component, Inject, OnDestroy, OnInit, TemplateRef } from '@angular/core';
import { Subject } from 'rxjs';
import { debounceTime, takeUntil } from 'rxjs/operators';
import { MAT_LEGACY_DIALOG_DATA as MAT_DIALOG_DATA, MatLegacyDialog as MatDialog, MatLegacyDialogRef as MatDialogRef } from '@angular/material/legacy-dialog';
import { TranslateService } from '@ngx-translate/core';
import { MatLegacySnackBar as MatSnackBar } from '@angular/material/legacy-snack-bar';
import { AiChatService } from '../../../services/ai-chat.service';
import { MarkAssistantService } from '../../../mark-assistant/mark-assistant.service';
import { MdServerMessagesService } from '../../../signalR/services/server-messages.service';
import { MailboxService, WorkflowRounds, WorkflowRoundTool, WorkflowSettingsParameter, WorkflowSettingsStep, WorkflowSettingsVariable, WorkflowSettingsView, WorkflowVariableUse } from '../../services/mailbox.service';

export interface WorkflowSettingsDialogData {
  projectPath: string;
  /** Il documento da aprire per primo; senza, il primo del progetto. */
  document?: string;
}

/** Un parametro com'è nella finestra: il legame salvato e quello che si sta scegliendo. */
interface ParameterRow {
  step: WorkflowSettingsStep;
  parameter: WorkflowSettingsParameter;
  kind: string;
  value: string;
  label: string;
  saving: boolean;
}

/**
 * Le impostazioni di un workflow (sprint 2026-12-01-Il-Workflow-Al-Centro, D6): le sue variabili iniziali e, passo per
 * passo, da dove riceve il valore ogni parametro dell'agente — una variabile del giro, il documento di un passo prima, un
 * testo fisso, o un valore che dà il responsabile quando avvia il passo. Ogni scelta si salva nel *.workflow.json; sotto,
 * ciò che il controllo dice.
 */
@Component({
  selector: 'app-workflow-settings-dialog',
  templateUrl: './workflow-settings-dialog.component.html',
  styleUrls: ['./workflow-settings-dialog.component.scss'],
})
export class WorkflowSettingsDialogComponent implements OnInit, OnDestroy {
  documents: string[] = [];
  document = '';
  view: WorkflowSettingsView | null = null;
  /** Le righe dei parametri, per passo: calcolate una volta a ogni lettura (mai in un getter del template). */
  rows: { [stepId: string]: ParameterRow[] } = {};
  loading = false;
  error: string | null = null;

  newName = '';
  newDescription = '';
  savingVariable = false;
  /** La variabile che si sta per togliere e che è ancora usata: la maschera mostra dove, prima di toglierla. */
  removing: string | null = null;
  /** La variabile che si sta rinominando, e il nome nuovo. */
  renaming: string | null = null;
  renameTo = '';

  constructor(
    @Inject(MAT_DIALOG_DATA) public data: WorkflowSettingsDialogData,
    private dialogRef: MatDialogRef<WorkflowSettingsDialogComponent>,
    private mailbox: MailboxService,
    private translate: TranslateService,
    private aiChat: AiChatService,
    private serverMessages: MdServerMessagesService,
    private snackBar: MatSnackBar,
    private dialog: MatDialog,
    private mark: MarkAssistantService,
  ) {}

  private destroy$ = new Subject<void>();
  /** Gli step che l'utente ha aperto o chiuso a mano: gli altri sono aperti solo se qualcosa non torna. */
  private stepOpen: { [stepId: string]: boolean } = {};

  ngOnDestroy(): void { this.mark.chatContext = null; this.newRef?.close(); this.destroy$.next(); this.destroy$.complete(); }

  /** Uno step è aperto se l'utente l'ha aperto, oppure da solo quando un parametro non riceve niente o la scheda non si legge. */
  isOpen(s: WorkflowSettingsStep): boolean {
    return s.id in this.stepOpen ? this.stepOpen[s.id] : (!!s.problem || this.missing(s) > 0);
  }

  toggled(s: WorkflowSettingsStep, open: boolean): void { this.stepOpen[s.id] = open; }

  /** Quanti parametri dello step non ricevono niente. */
  missing(s: WorkflowSettingsStep): number {
    return (s.parameters || []).filter(p => p.kind === 'none').length;
  }

  /** L'utente sta scrivendo o scegliendo qualcosa che una rilettura gli toglierebbe da sotto le mani. */
  private get editing(): boolean {
    return this.loading || this.savingVariable || !!this.removing || !!this.renaming || !!this.newName.trim() || !!this.newDescription.trim()
      || Object.values(this.rows).some(list => list.some(r => r.saving || this.changed(r)));
  }

  trackByName(_: number, x: { name: string }): string { return x.name; }
  trackByIndex(i: number): number { return i; }

  /** Il nome del ramo dei giri come lo compone il workflow: `workflow/gara/<iniziativa>-<data>`. */
  branchPreview = '';
  /** I pezzi che si possono ancora aggiungere: la data e le variabili iniziali di testo non già usate. */
  branchAddable: string[] = [];

  private showBranch(v: WorkflowSettingsView): void {
    const pieces = v.branchPieces || [];
    const date = this.translate.instant('WORKFLOW_SETTINGS.BRANCH_DATE');
    const last = (pieces.length ? pieces : ['@date']).map(p => '<' + (p === '@date' ? date : p) + '>').join('-');
    this.branchPreview = (v.branchBase || 'workflow/') + last;
    this.branchAddable = ['@date', ...(v.branchChoices || [])].filter(p => !pieces.includes(p));
  }

  addPiece(piece: string): void {
    if (!piece || !this.view) return;
    this.saveBranch([...(this.view.branchPieces || []), piece]);
  }

  removePiece(index: number): void {
    if (!this.view) return;
    this.saveBranch((this.view.branchPieces || []).filter((_, i) => i !== index));
  }

  private saveBranch(pieces: string[]): void {
    if (this.savingVariable) return;
    this.savingVariable = true;
    this.error = null;
    this.mailbox.setWorkflowBranch(this.data.projectPath, this.document, pieces).subscribe({
      next: v => { this.savingVariable = false; this.show(v); },
      error: err => this.fail(err),
    });
  }

  ngOnInit(): void {
    // Il workflow o una scheda cambiano su disco (per esempio dopo un turno di MarkAgent): la maschera si rilegge da sola,
    // ma non mentre l'utente ha una modifica in corso.
    this.serverMessages.markdownFileChanged$.pipe(debounceTime(800), takeUntil(this.destroy$)).subscribe(() => {
      if (this.document && !this.editing) this.reload();
    });
    this.mailbox.roundTool().subscribe({ next: t => this.roundTool = t, error: err => this.roundsFailed(err) });
    this.mailbox.workflowDocuments(this.data.projectPath).subscribe({
      next: r => {
        this.documents = r.documents || [];
        this.document = this.data.document && this.documents.includes(this.data.document) ? this.data.document : (this.documents[0] || '');
        if (this.document) this.load();
      },
      error: err => this.fail(err),
    });
  }

  load(): void {
    this.loading = true;
    this.error = null;
    this.mailbox.workflowSettings(this.data.projectPath, this.document).subscribe({
      next: v => this.show(v),
      error: err => this.fail(err),
    });
  }

  /** Rilegge senza la barra di caricamento: la maschera non lampeggia a ogni file cambiato. */
  private reload(): void {
    const asked = this.document;
    this.mailbox.workflowSettings(this.data.projectPath, asked).subscribe({
      next: v => { if (asked === this.document && !this.editing) this.show(v); },
      error: () => { /* una rilettura di cortesia: l'errore lo dice la prossima azione dell'utente */ },
    });
  }

  // ── La prova dei giri possibili ──────────────────────────────────────────────

  roundTool: WorkflowRoundTool | null = null;
  rounds: WorkflowRounds | null = null;
  roundsBusy = false;
  roundsError: string | null = null;

  tryRounds(): void {
    if (!this.view) return;
    const asked = this.view;
    this.startRounds();
    this.mailbox.checkWorkflow(this.data.projectPath, asked.jsonPath).subscribe({
      // Il workflow è cambiato nel frattempo: quell'esito non è più il suo.
      next: r => { this.roundsBusy = false; if (this.view === asked) this.rounds = r.rounds; },
      error: err => this.roundsFailed(err),
    });
  }

  downloadRoundTool(): void {
    this.startRounds();
    this.mailbox.downloadRoundTool().subscribe({ next: t => { this.roundTool = t; this.tryRounds(); }, error: err => this.roundsFailed(err) });
  }

  removeRoundTool(): void {
    this.startRounds();
    this.mailbox.removeRoundTool().subscribe({ next: t => { this.roundTool = t; this.roundsBusy = false; }, error: err => this.roundsFailed(err) });
  }

  private startRounds(): void { this.roundsBusy = true; this.roundsError = null; this.rounds = null; }

  private roundsFailed(err: any): void {
    this.roundsBusy = false;
    this.roundsError = err?.error?.error || err?.message || String(err);
  }

  private show(v: WorkflowSettingsView): void {
    this.loading = false;
    this.rounds = null;   // l'esito di prima parlava del workflow di prima
    this.view = v;
    const rows: { [stepId: string]: ParameterRow[] } = {};
    for (const step of v.steps)
      rows[step.id] = step.parameters.map(parameter => ({
        step, parameter, kind: parameter.kind, value: parameter.value || '', label: parameter.label || '', saving: false,
      }));
    this.rows = rows;
    this.buttonSteps = v.steps.filter(s => (s.buttons || []).length > 0);
    this.agentSteps = v.steps.filter(s => !!s.agent);
    this.showBranch(v);
    // Ciò che si scrive a Mark mentre la maschera è aperta riguarda questo workflow: MarkAgent lo deve sapere.
    this.mark.chatContext = this.translate.instant('WORKFLOW_SETTINGS.MARK_CONTEXT', { path: v.jsonPath || this.document });
  }

  private fail(err: any): void {
    this.loading = false;
    this.savingVariable = false;
    this.error = err?.error?.error || err?.message || String(err);
  }

  /** Il legame scelto è diverso da quello salvato. */
  changed(r: ParameterRow): boolean {
    return r.kind !== r.parameter.kind || (r.value || '') !== (r.parameter.value || '') || (r.label || '') !== (r.parameter.label || '');
  }

  /** Cambiando modo, il valore di prima non vale più (una variabile non è un testo). */
  kindChanged(r: ParameterRow): void {
    r.value = r.kind === r.parameter.kind ? (r.parameter.value || '') : '';
    if (r.kind === 'variable' && this.view?.variables.length) r.value = this.view.variables[0].name;
    if (r.kind === 'from' && r.step.outputs.length) r.value = r.step.outputs[0];
  }

  /** Un parametro ha il nome di una variabile del workflow: si può collegare «per nome». */
  canLinkByName(r: ParameterRow): boolean {
    return (this.view?.version || 0) >= 4 && !!this.view?.variables.some(v => v.name === r.parameter.id);
  }

  save(r: ParameterRow): void {
    if (r.saving) return;
    r.saving = true;
    this.error = null;
    this.mailbox.setWorkflowInput(this.data.projectPath, this.document, r.step.id, r.parameter.id, r.kind, r.value, r.label).subscribe({
      next: v => this.show(v),
      error: err => { r.saving = false; this.fail(err); },
    });
  }

  // ── La finestrella «Nuova variabile» ──────────────────────────────────────────────────────────

  /** Da dove viene il valore: `launch` (iniziale), `button` (un pulsante), `step` (lo calcola un agente). */
  newOrigin: 'launch' | 'button' | 'step' = 'launch';
  newStep = '';
  newButton = '';
  newType = 'text';
  newError: string | null = null;
  /** Gli step che hanno almeno un pulsante, e quelli di un agente: calcolati a ogni lettura. */
  buttonSteps: WorkflowSettingsStep[] = [];
  agentSteps: WorkflowSettingsStep[] = [];
  newButtons: string[] = [];
  /** La variabile appena creata la cui origine sta nella scheda di un agente: la scheda da aggiornare. */
  createdCard: string | null = null;
  createdName = '';
  private newRef: MatDialogRef<any> | null = null;

  /** `initial`, `button`, `step` o `unknown`: il colore di bordino e tag. */
  kind(from: string | null | undefined): string {
    if (!from) return 'unknown';
    return from === 'launch' ? 'initial' : (from.includes('.') ? 'button' : 'step');
  }

  /** L'origine scelta sta nella scheda di un agente: dopo la creazione la scheda va aggiornata. */
  get newNeedsCard(): boolean {
    if (this.newOrigin === 'step') return true;
    return this.newOrigin === 'button' && !!this.view?.steps.find(s => s.id === this.newStep)?.agent;
  }

  get canCreate(): boolean {
    if (!this.newName.trim() || !this.newDescription.trim()) return false;
    if (this.newOrigin === 'launch') return true;
    return !!this.newStep && (this.newOrigin === 'step' || !!this.newButton);
  }

  openNew(template: TemplateRef<any>): void {
    this.newName = ''; this.newDescription = ''; this.newOrigin = 'launch'; this.newType = 'text'; this.newError = null;
    this.originChanged();
    this.newRef = this.dialog.open(template, { width: '520px', maxWidth: '95vw' });
    this.newRef.afterClosed().subscribe(() => { this.newRef = null; this.newName = ''; this.newDescription = ''; });
    // Mark, se è a schermo, viene avanti: la variabile si può anche descrivere a parole.
    if (this.mark.isAwake) this.mark.say(this.translate.instant('WORKFLOW_SETTINGS.MARK_NEW_VARIABLE'), []);
  }

  originChanged(): void {
    const steps = this.newOrigin === 'button' ? this.buttonSteps : (this.newOrigin === 'step' ? this.agentSteps : []);
    this.newStep = steps[0]?.id || '';
    this.stepChanged();
  }

  stepChanged(): void {
    this.newButtons = this.newOrigin === 'button' ? (this.view?.steps.find(s => s.id === this.newStep)?.buttons || []) : [];
    this.newButton = this.newButtons[0] || '';
  }

  create(): void {
    if (this.savingVariable || !this.canCreate) return;
    const name = this.newName.trim();
    const from = this.newOrigin === 'launch' ? 'launch' : (this.newOrigin === 'button' ? this.newStep + '.' + this.newButton : this.newStep);
    this.savingVariable = true;
    this.newError = null;
    this.mailbox.createWorkflowVariable(this.data.projectPath, this.document, name, this.newDescription.trim(), from, this.newType).subscribe({
      next: r => {
        this.savingVariable = false;
        this.createdCard = r.card || null;
        this.createdName = name;
        this.newRef?.close();
        this.show(r.view);
      },
      // L'errore si legge nella finestrella, dove si corregge.
      error: err => { this.savingVariable = false; this.newError = err?.error?.error || err?.message || String(err); },
    });
  }

  /** Il tipo di dato di una variabile, qualunque sia la sua origine: testo, un documento, una cartella, più documenti. */
  setType(x: { name: string }, type: string): void {
    if (this.savingVariable || !type) return;
    this.savingVariable = true;
    this.error = null;
    this.mailbox.setWorkflowVariableType(this.data.projectPath, this.document, x.name, type).subscribe({
      next: v => { this.savingVariable = false; this.show(v); },
      error: err => this.fail(err),
    });
  }

  /** Le variabili che non dichiarano il tipo di dato nel workflow. */
  get untypedCount(): number {
    // Solo quelle per cui gli agenti sono d'accordo: le altre le sceglie la persona.
    return this.view?.variables.filter(x => !x.typeDeclared && !x.typeConflict).length || 0;
  }

  /** «Scrivi i tipi ricavati»: il tipo che MDE ricava dai parametri degli agenti, scritto nel workflow per ogni variabile che non lo ha. */
  writeDerivedTypes(): void {
    if (this.savingVariable) return;
    this.savingVariable = true;
    this.error = null;
    this.mailbox.writeDerivedWorkflowTypes(this.data.projectPath, this.document).subscribe({
      next: r => { this.savingVariable = false; this.show(r.settings); },
      error: err => this.fail(err),
    });
  }

  /** Il valore proposto di una variabile iniziale (vuoto = nessuno): si salva quando si esce dal campo. */
  setDefault(x: { name: string; default?: string | null }, value: string): void {
    if (this.savingVariable || (value || '').trim() === (x.default || '').trim()) return;
    this.savingVariable = true;
    this.error = null;
    this.mailbox.setWorkflowDefaults(this.data.projectPath, this.document, { [x.name]: value || '' }).subscribe({
      next: v => { this.savingVariable = false; this.show(v); },
      error: err => this.fail(err),
    });
  }

  /** Togliere: se la variabile è usata, prima si mostra dove; si toglie alla conferma. */
  askRemove(x: WorkflowSettingsVariable): void {
    if (this.savingVariable) return;
    this.renaming = null;
    if (x.uses?.length) { this.removing = x.name; return; }
    this.removeVariable(x.name);
  }

  askRename(x: WorkflowSettingsVariable): void {
    if (this.savingVariable) return;
    this.removing = null;
    this.renaming = x.name;
    this.renameTo = x.name;
  }

  cancelEdit(): void { this.removing = null; this.renaming = null; }

  rename(x: WorkflowSettingsVariable): void {
    const to = this.renameTo.trim();
    if (this.savingVariable || !to || to === x.name) return;
    this.savingVariable = true;
    this.error = null;
    this.mailbox.renameWorkflowVariable(this.data.projectPath, this.document, x.name, to).subscribe({
      next: v => { this.savingVariable = false; this.renaming = null; this.show(v); },
      error: err => this.fail(err),
    });
  }

  /**
   * «Sistema con MarkAgent»: il contesto esatto (controllo, schede, rinomina) lo prepara il backend; la scheda di MarkAgent
   * viene in primo piano con la domanda già fatta. Le schede le cambia lui, dopo il via dell'utente.
   */
  withMark(rename?: WorkflowSettingsVariable): void {
    const to = rename ? this.renameTo.trim() : '';
    if (this.savingVariable || (rename && (!to || to === rename.name))) return;
    if (this.aiChat.isStreaming) {
      this.snackBar.open(this.translate.instant('AGENT_MAIL.CHANGE.MARK_BUSY'), undefined, { duration: 5000 });
      return;
    }
    this.savingVariable = true;
    this.error = null;
    const title = this.view?.title || this.document;
    this.mailbox.briefWorkflowSettings(this.data.projectPath, this.document, this.serverMessages.connectionId || '', rename?.name, to).subscribe({
      next: () => {
        this.savingVariable = false;
        if (!this.aiChat.showTab()) {
          this.snackBar.open(this.translate.instant('AGENT_MAIL.CHANGE.MARK_HIDDEN'), undefined, { duration: 6000 });
          return;
        }
        this.dialogRef.close({ changed: true });
        this.aiChat.sendMessage(rename
          ? this.translate.instant('WORKFLOW_SETTINGS.MARK_PROMPT_RENAME', { title, from: rename.name, to })
          : this.translate.instant('WORKFLOW_SETTINGS.MARK_PROMPT', { title }));
      },
      error: err => this.fail(err),
    });
  }

  /** Una riga dell'elenco «dove è usata», in parole. */
  useText(u: WorkflowVariableUse): string {
    return this.translate.instant('WORKFLOW_SETTINGS.USE_' + u.kind, { step: u.stepLabel || u.step, agent: u.agent || '', detail: u.detail || '' });
  }

  /** Le schede degli agenti toccate dagli usi di una variabile, senza ripetizioni. */
  cardsOf(x: WorkflowSettingsVariable, kind?: string): string {
    return Array.from(new Set((x.uses || []).filter(u => !kind || u.kind === kind).map(u => u.card).filter(c => !!c))).join(', ');
  }

  /** Il nome lo porta la risposta di un agente, scritta nella sua scheda: da qui non si rinomina. */
  nameInCard(x: WorkflowSettingsVariable): boolean { return (x.uses || []).some(u => u.kind === 'reply'); }

  removeVariable(name: string): void {
    if (this.savingVariable) return;
    this.removing = null;
    this.savingVariable = true;
    this.error = null;
    this.mailbox.setWorkflowVariable(this.data.projectPath, this.document, name, '', true).subscribe({
      next: v => { this.savingVariable = false; this.show(v); },
      error: err => this.fail(err),
    });
  }

  /** Da dove viene una variabile, in parole. */
  origin(from: string | null | undefined): string {
    if (!from) return this.translate.instant('WORKFLOW_SETTINGS.ORIGIN_UNKNOWN');
    if (from === 'launch') return this.translate.instant('WORKFLOW_SETTINGS.ORIGIN_LAUNCH');
    return from.includes('.')
      ? this.translate.instant('WORKFLOW_SETTINGS.ORIGIN_BUTTON', { from })
      : this.translate.instant('WORKFLOW_SETTINGS.ORIGIN_STEP', { from });
  }

  trackById(_: number, x: { id: string }): string { return x.id; }
  trackByRow(_: number, r: ParameterRow): string { return r.step.id + '/' + r.parameter.id; }

  close(): void { this.dialogRef.close({ changed: true }); }
}
