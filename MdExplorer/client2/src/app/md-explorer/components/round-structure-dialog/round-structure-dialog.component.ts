import { Component, Inject, OnInit } from '@angular/core';
import { MAT_LEGACY_DIALOG_DATA as MAT_DIALOG_DATA, MatLegacyDialog as MatDialog, MatLegacyDialogRef as MatDialogRef } from '@angular/material/legacy-dialog';
import { firstValueFrom } from 'rxjs';
import { MailboxService, RoundStructureFile } from '../../services/mailbox.service';
import { BranchPickerDialogComponent } from '../branch-picker-dialog/branch-picker-dialog.component';

export interface RoundStructureDialogData {
  projectPath: string;
  roundId: string;
  /** Il ramo del giro. */
  branch: string;
  /** Il ramo di partenza: quello proposto in cui portare la struttura. */
  baseBranch: string;
  /** Il giro è concluso o fermo: solo allora si può tenere il suo ramo come ramo di progetto. */
  over: boolean;
}

/** Una riga: il file e la spunta. Per un file cambiato anche nel ramo scelto la spunta vuol dire «vince la versione del giro». */
interface Row {
  file: RoundStructureFile;
  checked: boolean;
  diff?: string | null;
  diffOpen?: boolean;
}

/**
 * «Porta la struttura del workflow» (sprint 2026-12-04-Ramo-Del-Workflow, F5, D19): dal ramo del giro si portano nel ramo
 * scelto (di default quello di partenza) solo i file che definiscono il workflow, scelti uno per uno; gli output restano
 * nel ramo del giro, che si può tenere come ramo di progetto.
 */
@Component({
  selector: 'app-round-structure-dialog',
  templateUrl: './round-structure-dialog.component.html',
  styleUrls: ['./round-structure-dialog.component.scss'],
})
export class RoundStructureDialogComponent implements OnInit {
  readonly kinds = ['agent', 'skill', 'ownership', 'workflow', 'config', 'instructions', 'other'];
  loading = true;
  busy = false;
  error: string | null = null;
  target: string;
  rows: Row[] = [];
  extraPath = '';
  private extra: string[] = [];
  keep = false;
  keepName = '';

  constructor(
    @Inject(MAT_DIALOG_DATA) public data: RoundStructureDialogData,
    private dialogRef: MatDialogRef<RoundStructureDialogComponent, boolean | 'kept'>,
    private dialog: MatDialog,
    private mailbox: MailboxService,
  ) {}

  ngOnInit(): void {
    this.target = this.data.baseBranch;
    this.keep = this.data.over;
    this.load();
  }

  private load(): void {
    this.loading = true;
    this.error = null;
    this.mailbox.roundStructure(this.data.projectPath, this.data.roundId, this.target, this.extra).subscribe({
      next: s => {
        this.loading = false;
        const before = new Map(this.rows.map(r => [r.file.path, r]));
        this.rows = (s.files || []).map(f => ({
          file: f,
          checked: before.get(f.path)?.checked ?? f.checked,
        }));
      },
      error: err => { this.loading = false; this.error = this.messageOf(err); },
    });
  }

  rowsOf(kind: string): Row[] { return this.rows.filter(r => r.file.kind === kind); }

  async changeTarget(): Promise<void> {
    const chosen = await firstValueFrom(this.dialog.open(BranchPickerDialogComponent, {
      width: '640px', data: { projectPath: this.data.projectPath, selected: this.target },
    }).afterClosed());
    if (!chosen || chosen === this.target) return;
    this.target = chosen;
    this.rows = [];
    this.load();
  }

  addExtra(): void {
    const path = this.extraPath.trim().replace(/\\/g, '/').replace(/^\/+/, '');
    if (!path || this.extra.includes(path)) return;
    this.extra = [...this.extra, path];
    this.extraPath = '';
    this.load();
  }

  toggleDiff(row: Row): void {
    row.diffOpen = !row.diffOpen;
    if (!row.diffOpen || row.diff !== undefined) return;
    row.diff = null;
    this.mailbox.roundStructureDiff(this.data.projectPath, this.data.roundId, this.target, row.file.path).subscribe({
      next: r => row.diff = r.diff || '',
      error: err => { row.diff = ''; this.error = this.messageOf(err); },
    });
  }

  /** I file che si porteranno: quelli spuntati. */
  private chosen(): Row[] {
    return this.rows.filter(r => r.checked);
  }

  canGo(): boolean {
    if (this.busy || this.loading) return false;
    if (this.keep && !this.keepName.trim()) return false;
    return this.chosen().length > 0 || this.keep;
  }

  go(): void {
    if (!this.canGo()) return;
    this.busy = true;
    this.error = null;
    const files = this.chosen().map(r => ({ path: r.file.path, overwrite: r.file.changedInTarget }));
    this.mailbox.carryRoundStructure(this.data.projectPath, this.data.roundId, this.target, files, this.keep ? this.keepName.trim() : null).subscribe({
      next: () => { this.busy = false; this.dialogRef.close(this.keep ? 'kept' : true); },
      error: err => {
        this.busy = false;
        this.error = this.messageOf(err);
        // I file portati restano portati: si ricarica l'elenco, che non li mostra più.
        if (err?.error?.carried) this.load();
      },
    });
  }

  private messageOf(err: any): string { return err?.error?.error || err?.message || String(err); }
}
