import { AgentWorkspaceService } from '../../services/agent-workspace.service';
import { Component, Inject, OnInit } from '@angular/core';
import {
  MAT_LEGACY_DIALOG_DATA as MAT_DIALOG_DATA, MatLegacyDialog as MatDialog, MatLegacyDialogRef as MatDialogRef,
} from '@angular/material/legacy-dialog';
import { TranslateService } from '@ngx-translate/core';
import { firstValueFrom } from 'rxjs';
import { MailboxService, StartableWorkflow } from '../../services/mailbox.service';
import { ShowFileSystemComponent } from '../../../commons/components/show-file-system/show-file-system.component';
import { ShowFileMetadata } from '../../../commons/components/show-file-system/show-file-metadata';
import { BranchPickerDialogComponent } from '../branch-picker-dialog/branch-picker-dialog.component';

export interface WorkflowStartDialogData {
  projectPath: string;
  /** Il documento del workflow da proporre per primo (dall'albero: quello su cui si è fatto clic). */
  document?: string;
  /** I valori che MarkAgent ha ricavato dalla chat, per variabile iniziale: la finestra si apre con questi. */
  values?: { [name: string]: string };
}

/**
 * Avviare un workflow (sprint 2026-12-01-Il-Workflow-Al-Centro, D1): si avvia il workflow, non un agente. La finestra
 * chiede le sue variabili iniziali, ognuna col campo del suo tipo: un testo, un documento, una cartella, o più documenti
 * in ordine. Si apre dalla posta degli agenti e dall'icona accanto al documento del workflow, nell'albero.
 */
@Component({
  selector: 'app-workflow-start-dialog',
  templateUrl: './workflow-start-dialog.component.html',
  styleUrls: ['./workflow-start-dialog.component.scss'],
})
export class WorkflowStartDialogComponent implements OnInit {
  workflows: StartableWorkflow[] = [];
  workflow: StartableWorkflow | null = null;
  /** I valori di testo, file e cartella, per variabile. */
  values: { [name: string]: string } = {};
  /** I documenti scelti per le variabili «più documenti», in ordine. */
  lists: { [name: string]: string[] } = {};
  loading = true;
  busy = false;
  error: string | null = null;
  /** Il documento chiesto non è tra i workflow che si possono avviare (ha errori, o non è registrato). */
  notStartable = false;
  /** «Crea un ramo per il workflow» (ramo del workflow, D1): selezionata di default. */
  ownBranch = true;
  /** Il ramo di partenza (D2): il corrente, o quello scelto con «Cambia». */
  baseBranch: string | null = null;
  /** Il ramo corrente della cartella. */
  currentBranch: string | null = null;
  /** Le modifiche non salvate della cartella (D13). */
  changes: string[] = [];
  /** D13: spostarle nel ramo del giro (o salvarle nel ramo corrente). Già spuntata: di solito si prepara e poi si avvia. */
  carryChanges = true;
  /** D20: «Entra nel giro» dopo l'avvio. Già spuntata. */
  enterRound = true;
  /** Il nome del ramo scritto a mano; null = quello proposto dai pezzi del workflow (16/12/2026). */
  branchEdited: string | null = null;

  constructor(
    @Inject(MAT_DIALOG_DATA) public data: WorkflowStartDialogData,
    private dialogRef: MatDialogRef<WorkflowStartDialogComponent>,
    private dialog: MatDialog,
    private mailbox: MailboxService,
    private translate: TranslateService,
    private workspace: AgentWorkspaceService,
  ) {}

  ngOnInit(): void {
    this.load(null);
  }

  /**
   * I workflow del ramo di partenza (F4a): il corrente dalla cartella, un altro dal suo commit. Cambiando ramo si tiene il
   * workflow scelto, se nel ramo c'è, e i valori già scritti delle variabili che hanno lo stesso nome.
   */
  private load(branch: string | null): void {
    this.loading = true;
    this.error = null;
    const keep = this.workflow ? this.same(this.workflow.document) : (this.data.document ? this.same(this.data.document) : null);
    const values = { ...this.values };
    const lists = { ...this.lists };
    this.mailbox.startableWorkflows(this.data.projectPath, branch).subscribe({
      next: r => {
        this.loading = false;
        this.workflows = r.workflows || [];
        this.currentBranch = r.currentBranch || null;
        if (!branch) this.baseBranch = this.currentBranch;
        this.changes = r.changes || [];
        const found = keep ? this.workflows.find(w => this.same(w.document) === keep) : null;
        this.notStartable = !!keep && !found;
        this.pick(found || (keep ? null : this.workflows[0]) || null);
        if (branch) {
          for (const v of this.workflow?.variables || []) {
            if (v.type === 'files' && lists[v.name]?.length) this.lists[v.name] = lists[v.name];
            else if (values[v.name]) this.values[v.name] = values[v.name];
          }
        }
      },
      error: err => {
        this.loading = false;
        this.workflows = [];
        this.workflow = null;
        this.changes = [];
        this.error = err?.error?.error || err?.message || String(err);
      },
    });
  }

  /** Si parte dal ramo corrente: è l'unico che sta nella cartella. */
  fromCurrent(): boolean {
    return !!this.baseBranch && this.baseBranch === this.currentBranch;
  }

  /** L'elenco delle modifiche non salvate e la loro casella: solo partendo dal ramo corrente, se ce ne sono. */
  showChanges(): boolean {
    return this.fromCurrent() && this.changes.length > 0;
  }

  private same(path: string): string {
    return (path || '').replace(/\\/g, '/').replace(/^\/+/, '').toLowerCase();
  }

  pick(w: StartableWorkflow | null): void {
    this.workflow = w;
    this.values = {};
    this.assign = {};
    for (const c of this.workflow?.choices || []) this.assign[c.step] = '@any';
    this.lists = {};
    // La finestra si apre già compilata con i valori proposti del workflow.
    for (const v of w?.variables || []) {
      const proposed = (v.default || '').trim();
      if (v.type === 'files') this.lists[v.name] = proposed ? proposed.split('\n').map(x => x.trim()).filter(x => x.length > 0) : [];
      else if (proposed) this.values[v.name] = proposed;
    }
    // I valori di MarkAgent vincono su quelli proposti dal workflow: valgono per il documento con cui la finestra è stata aperta.
    this.fromMark = [];
    if (w && this.data.values && this.data.document && this.same(w.document) === this.same(this.data.document)) {
      for (const v of w.variables) {
        const given = (this.data.values[v.name] || '').trim();
        if (!given) continue;
        if (v.type === 'files') this.lists[v.name] = given.split('\n').map(x => x.trim()).filter(x => x.length > 0);
        else this.values[v.name] = given;
        this.fromMark.push(v.name);
      }
    }
    this.remember = false;
    this.branchEdited = null;
  }

  /** Un pezzo di nome di ramo: minuscole, cifre e trattini, senza accenti (come il servizio). */
  private slug(text: string): string {
    const s = (text || '').normalize('NFD').replace(/[\u0300-\u036f]/g, '').toLowerCase().replace(/[^a-z0-9]+/g, '-').replace(/^-+|-+$/g, '');
    return s.length <= 60 ? s : s.substring(0, 60).replace(/^-+|-+$/g, '');
  }

  /** I pezzi dell'ultima parte del nome: quelli del workflow, o la data. */
  private pieces(): string[] {
    const p = this.workflow?.branchPieces || [];
    return p.length ? p : ['@date'];
  }

  private today(): string {
    const d = new Date();
    return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;
  }

  /** Il nome del ramo del giro: quello scritto a mano, o `workflow/<workflow>/` + i pezzi uniti da «-». */
  roundBranchName(): string {
    if (this.branchEdited !== null) return this.branchEdited;
    const parts = this.pieces().map(p => p === '@date' ? this.today() : this.slug(this.values[p]));
    return (this.workflow?.branchBase || 'workflow/') + (parts.some(x => !x) ? '' : parts.join('-'));
  }

  /** Come è composto il nome: «workflow/gara/ + {iniziativa} + data». */
  branchRecipe(): string {
    const date = this.translate.instant('WORKFLOW_START.BRANCH_DATE');
    return [this.workflow?.branchBase || 'workflow/', ...this.pieces().map(p => p === '@date' ? date : '{' + p + '}')].join(' + ');
  }

  /** Un nome di ramo completo: non vuoto e non finisce con «/» (manca l'ultimo pezzo). */
  private branchNameReady(): boolean {
    const name = this.roundBranchName().trim();
    return name.length > 0 && !name.endsWith('/');
  }

  /** Le variabili compilate da MarkAgent: da controllare prima di avviare. */
  fromMark: string[] = [];

  /** «Ricorda questi valori nel workflow»: diventano quelli proposti ai prossimi avvii, per tutti. */
  remember = false;

  /** Qualche variabile ha già il suo valore proposto. */
  hasProposed(): boolean {
    return !!this.workflow?.variables.some(v => !!v.default);
  }

  /** Un percorso scelto col selettore, scritto dalla radice del progetto con «/». */
  private relative(path: string): string {
    const root = this.data.projectPath.replace(/\\/g, '/').replace(/\/+$/, '');
    const full = (path || '').replace(/\\/g, '/');
    return full.toLowerCase().startsWith(root.toLowerCase() + '/') ? full.substring(root.length + 1) : full;
  }

  private async choose(folder: boolean): Promise<string | null> {
    const meta = new ShowFileMetadata();
    meta.start = 'root';
    meta.title = this.translate.instant(folder ? 'AGENT_LAUNCH.PICK_FOLDER' : 'AGENT_LAUNCH.PICK_FILE');
    meta.typeOfSelection = folder ? 'Folders' : 'FoldersAndFiles';
    meta.buttonText = this.translate.instant('COMMON.SELECT');
    const result = await firstValueFrom(this.dialog.open(ShowFileSystemComponent, { width: '900px', height: '700px', data: meta }).afterClosed());
    return result?.data ? this.relative(result.data) : null;
  }

  async choosePath(name: string, folder: boolean): Promise<void> {
    const path = await this.choose(folder);
    if (path) this.values[name] = path;
  }

  /**
   * Aggiunge documenti in fondo alla lista (ognuno una volta sola): il selettore, in selezione multipla, ne rende
   * quanti se ne spuntano, nell'ordine in cui si sono scelti.
   */
  async addDocuments(name: string): Promise<void> {
    const meta = new ShowFileMetadata();
    meta.start = 'root';
    meta.title = this.translate.instant('WORKFLOW_START.PICK_DOCUMENTS');
    meta.typeOfSelection = 'FoldersAndFiles';
    meta.allowMultipleSelection = true;
    meta.buttonText = this.translate.instant('COMMON.SELECT');
    const result = await firstValueFrom(this.dialog.open(ShowFileSystemComponent, { width: '900px', height: '700px', data: meta }).afterClosed());
    const chosen: string[] = Array.isArray(result?.data) ? result.data : result?.data ? [result.data] : [];
    const list = [...this.lists[name]];
    for (const path of chosen.map(x => this.relative(x))) if (!list.includes(path)) list.push(path);
    this.lists[name] = list;
  }

  move(name: string, index: number, by: number): void {
    const list = [...this.lists[name]];
    const to = index + by;
    if (to < 0 || to >= list.length) return;
    [list[index], list[to]] = [list[to], list[index]];
    this.lists[name] = list;
  }

  remove(name: string, index: number): void {
    this.lists[name] = this.lists[name].filter((_, i) => i !== index);
  }

  /** Il valore di una variabile come va nel giro: più documenti = un percorso per riga, in ordine. */
  private valueOf(v: { name: string; type?: string }): string {
    return v.type === 'files' ? (this.lists[v.name] || []).join('\n') : (this.values[v.name] || '').trim();
  }

  /** «Cambia»: l'elenco dei rami con la loro parentela e la ricerca. */
  async changeBranch(): Promise<void> {
    const chosen = await firstValueFrom(this.dialog.open(BranchPickerDialogComponent, {
      width: '640px', data: { projectPath: this.data.projectPath, selected: this.baseBranch },
    }).afterClosed());
    if (!chosen || chosen === this.baseBranch) return;
    this.baseBranch = chosen;
    this.load(chosen);
  }

  /** Le variabili iniziali servono tutte, un ramo da cui partire, e il ruolo che avvia il workflow (se lo dice). */
  canStart(): boolean {
    return !!this.workflow && this.workflow.canLaunch !== false && !this.busy && !this.loading && !!this.baseBranch && this.workflow.variables.every(v => this.valueOf(v).length > 0)
      && (!this.ownBranch || this.branchNameReady());
  }

  /** A chi va ogni step che parte con l'avvio e ha più responsabili: «@any» = il primo disponibile. */
  assign: { [step: string]: string } = {};

  trackByStep = (_: number, c: { step: string }) => c.step;

  start(): void {
    const w = this.workflow;
    if (!w || !this.canStart()) return;
    this.busy = true;
    this.error = null;
    const values: { [name: string]: string } = {};
    for (const v of w.variables) values[v.name] = this.valueOf(v);
    // Il nome del ramo va al servizio solo se scritto a mano: quello proposto lo calcola il servizio, che aggiunge -2 se c'è già.
    this.mailbox.startWorkflow(this.data.projectPath, w.document, values, this.remember && this.fromCurrent(), this.ownBranch, this.baseBranch,
      this.showChanges() && this.carryChanges, this.ownBranch && this.branchEdited !== null ? this.branchEdited.trim() : null,
      this.assign).subscribe({
      next: r => {
        // Dove lavora il giro, da aggiungere all'avviso di chi ha aperto la finestra; e che cosa non è andato.
        const where = [this.translate.instant(r.ownBranch ? 'WORKFLOW_START.STARTED_OWN' : 'WORKFLOW_START.STARTED_SAME', { branch: r.branch }), ...(r.notes || [])].join(' ');
        const done = { started: true, round: r.round, title: w.title, branch: r.branch, ownBranch: r.ownBranch, where, notes: r.notes || [] };
        if (!r.ownBranch || !this.enterRound) { this.dialogRef.close(done); return; }
        // D20: dentro la copia del giro; il suo avviso dice dove si lavora adesso. Se non si entra, il giro è partito lo stesso.
        // Un avviso solo (chi apre la finestra mostra il suo): l'avvio, e dove si lavora adesso.
        this.workspace.enterRound(r.round, false).subscribe({
          next: inside => this.dialogRef.close(inside ? {
            ...done, entered: true, notes: [...done.notes, 'entered'],
            where: where + ' ' + this.translate.instant('MAIN_CONTENT.ROUND_ENTERED', { title: inside.title, branch: inside.branch }),
          } : done),
          error: err => this.dialogRef.close({ ...done, where: where + ' ' + this.translate.instant('WORKFLOW_START.ENTER_FAILED', { problem: err?.error?.error || err?.message || String(err) }), notes: [...done.notes, 'enter'] }),
        });
      },
      error: err => { this.busy = false; this.error = err?.error?.error || err?.message || String(err); },
    });
  }

  /** «Apri le impostazioni»: chi ha chiamato la finestra le apre, sul documento chiesto. */
  openSettings(): void {
    this.dialogRef.close({ settings: true, document: this.data.document });
  }

  trackByName(_: number, v: { name: string }): string { return v.name; }
  trackByIndex(i: number): number { return i; }

  cancel(): void { this.dialogRef.close(); }
}
