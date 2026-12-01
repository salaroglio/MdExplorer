import { Component, Inject, OnInit } from '@angular/core';
import { MAT_LEGACY_DIALOG_DATA as MAT_DIALOG_DATA, MatLegacyDialogRef as MatDialogRef } from '@angular/material/legacy-dialog';
import { TranslateService } from '@ngx-translate/core';
import { MailboxService, WorkflowSettingsParameter, WorkflowSettingsStep, WorkflowSettingsView } from '../../services/mailbox.service';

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
export class WorkflowSettingsDialogComponent implements OnInit {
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

  constructor(
    @Inject(MAT_DIALOG_DATA) public data: WorkflowSettingsDialogData,
    private dialogRef: MatDialogRef<WorkflowSettingsDialogComponent>,
    private mailbox: MailboxService,
    private translate: TranslateService,
  ) {}

  ngOnInit(): void {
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

  private show(v: WorkflowSettingsView): void {
    this.loading = false;
    this.view = v;
    const rows: { [stepId: string]: ParameterRow[] } = {};
    for (const step of v.steps)
      rows[step.id] = step.parameters.map(parameter => ({
        step, parameter, kind: parameter.kind, value: parameter.value || '', label: parameter.label || '', saving: false,
      }));
    this.rows = rows;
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

  addVariable(): void {
    if (this.savingVariable || !this.newName.trim() || !this.newDescription.trim()) return;
    this.savingVariable = true;
    this.error = null;
    this.mailbox.setWorkflowVariable(this.data.projectPath, this.document, this.newName.trim(), this.newDescription.trim(), false).subscribe({
      next: v => { this.savingVariable = false; this.newName = ''; this.newDescription = ''; this.show(v); },
      error: err => this.fail(err),
    });
  }

  /** Che cosa si scrive in una variabile iniziale: testo, un documento, una cartella, più documenti ('' = ricavato). */
  setType(x: { name: string; description?: string | null }, type: string): void {
    if (this.savingVariable) return;
    this.savingVariable = true;
    this.error = null;
    this.mailbox.setWorkflowVariable(this.data.projectPath, this.document, x.name, x.description || x.name, false, type).subscribe({
      next: v => { this.savingVariable = false; this.show(v); },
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

  removeVariable(name: string): void {
    if (this.savingVariable) return;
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
