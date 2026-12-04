import { Component, Inject } from '@angular/core';
import {
  MatLegacyDialogRef as MatDialogRef,
  MAT_LEGACY_DIALOG_DATA as MAT_DIALOG_DATA,
} from '@angular/material/legacy-dialog';

/** Che cosa si rilancerebbe nella copia di un agente (api/AgentWorkspace/rerun-plan). */
export interface CopyRerunPlan {
  whyNot: string | null;
  running: boolean;
  agent: string;
  cardPath: string | null;
  workflow: string | null;
  step: string | null;
  values: { name: string; value: string }[];
  cardChanged: boolean;
  toolsTrusted: string[];
  toolsNow: string[];
  /** L'incarico che l'agente riceverà: per un passo di un giro, ricomposto dal prompt della scheda della copia. */
  assignment: string | null;
  /** I parametri che il prompt della copia ha in più del giro: li dà chi rilancia. */
  newValues: { id: string; label: string }[];
}

export interface CopyRerunAnswer {
  note: string;
  acceptCardChanges: boolean;
  values: Record<string, string>;
}

/**
 * «Rilancia l'agente qui»: prima di partire si vede che cosa l'agente rifarà (il passo, il giro con i suoi valori) e,
 * se la scheda ritoccata chiede strumenti diversi da quelli di cui ci si è fidati, lo si conferma. Chiude con le
 * indicazioni per l'agente, o con null (non si rilancia).
 */
@Component({
  selector: 'app-rerun-agent-copy-dialog',
  templateUrl: './rerun-agent-copy-dialog.component.html',
  styleUrls: ['./rerun-agent-copy-dialog.component.scss'],
})
export class RerunAgentCopyDialogComponent {
  note = '';
  accept = false;
  values: Record<string, string> = {};

  constructor(
    public dialogRef: MatDialogRef<RerunAgentCopyDialogComponent, CopyRerunAnswer | null>,
    @Inject(MAT_DIALOG_DATA) public plan: CopyRerunPlan,
  ) {}

  /** Un valore con più documenti arriva uno per riga: si mostrano in elenco. */
  lines(value: string): string[] {
    return (value || '').split('\n').map(v => v.trim()).filter(v => !!v);
  }

  get canStart(): boolean {
    return !this.plan.whyNot && !this.plan.running && (!this.plan.cardChanged || this.accept)
      && (this.plan.newValues || []).every(v => !!(this.values[v.id] || '').trim());
  }

  start(): void {
    if (this.canStart) this.dialogRef.close({ note: this.note.trim(), acceptCardChanges: this.accept, values: this.values });
  }

  cancel(): void {
    this.dialogRef.close(null);
  }
}
