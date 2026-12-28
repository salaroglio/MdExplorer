import { Component, Inject, OnDestroy } from '@angular/core';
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
  /** Lanciato a mano (o pianificato), fuori da un workflow: i valori sono quelli del lancio. */
  manual: boolean;
  /** Il lancio è finito senza file: la consegna non c'è ancora. */
  nothingDelivered?: boolean;
  launchedAt: string | null;
  /** Lancio a mano: il prompt è quello ritoccato nella copia; false = quello lanciato. */
  promptFromCard: boolean;
}

export interface CopyRerunAnswer {
  note: string;
  acceptCardChanges: boolean;
  values: Record<string, string>;
}

/**
 * «Riesegui l'agente»: prima di partire si vede che cosa l'agente rifarà (il passo, il giro con i suoi valori) e,
 * se la scheda ritoccata chiede strumenti diversi da quelli di cui ci si è fidati, lo si conferma. Chiude con le
 * indicazioni per l'agente, o con null (non si rilancia).
 */
@Component({
  selector: 'app-rerun-agent-copy-dialog',
  templateUrl: './rerun-agent-copy-dialog.component.html',
  styleUrls: ['./rerun-agent-copy-dialog.component.scss'],
})
export class RerunAgentCopyDialogComponent implements OnDestroy {
  note = '';
  accept = false;
  values: Record<string, string> = {};

  constructor(
    public dialogRef: MatDialogRef<RerunAgentCopyDialogComponent, CopyRerunAnswer | null>,
    @Inject(MAT_DIALOG_DATA) public plan: CopyRerunPlan,
  ) {
    // Mark resta aperto dopo l'ingresso nella copia, e coprirebbe «Riesegui».
    document.body.classList.add('mark-behind');
  }

  ngOnDestroy(): void {
    document.body.classList.remove('mark-behind');
  }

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
