import { Component, EventEmitter, Input, OnChanges, Output } from '@angular/core';
import { Observable } from 'rxjs';
import { RoundStructure, RoundStructureFile } from '../../services/mailbox.service';

/** Una riga: il file e la spunta. Per un file cambiato anche nel ramo di destinazione la spunta vuol dire «vince questa versione». */
interface Row {
  file: RoundStructureFile;
  checked: boolean;
  diff?: string | null;
  diffOpen?: boolean;
}

/** Una scelta: il file e, se è cambiato anche nel ramo di destinazione, che vince questa versione. */
export interface StructurePick { path: string; overwrite: boolean; }

/**
 * D18 (sprint 2026-12-04-Ramo-Del-Workflow, F4e): prima di chiudere una consegna senza autorizzarla, o di annullare un giro con
 * il suo ramo, l'elenco dei file che definiscono il workflow cambiati lì: quelli spuntati entrano prima nel ramo di destinazione,
 * gli altri si perdono e un avviso lo dice. Chi lo usa dà come leggere l'elenco e le differenze; riceve le scelte.
 */
@Component({
  selector: 'app-structure-pick',
  templateUrl: './structure-pick.component.html',
  styleUrls: ['./structure-pick.component.scss'],
})
export class StructurePickComponent implements OnChanges {
  /** Legge l'elenco: chi usa il componente sa da quale ramo (giro o consegna). */
  @Input() load!: () => Observable<RoundStructure>;
  /** Legge le differenze di un file. */
  @Input() diffOf!: (path: string) => Observable<{ diff: string }>;
  @Input() disabled = false;
  /** Le scelte di adesso: i file spuntati. */
  @Output() picksChange = new EventEmitter<StructurePick[]>();
  /** Finché l'elenco si legge non si deve confermare: le correzioni non sarebbero ancora visibili. */
  @Output() loadingChange = new EventEmitter<boolean>();

  readonly kinds = ['agent', 'skill', 'ownership', 'workflow', 'config', 'instructions', 'other'];
  loading = false;
  error: string | null = null;
  target = '';
  rows: Row[] = [];

  ngOnChanges(): void {
    if (!this.load) return;
    this.loading = true;
    this.loadingChange.emit(true);
    this.error = null;
    this.load().subscribe({
      next: s => {
        this.loading = false;
        this.target = s.target;
        this.rows = (s.files || []).map(f => ({ file: f, checked: f.checked }));
        this.loadingChange.emit(false);
        this.emit();
      },
      error: err => {
        this.loading = false;
        this.error = err?.error?.error || err?.message || String(err);
        this.loadingChange.emit(false);
        this.emit();
      },
    });
  }

  rowsOf(kind: string): Row[] { return this.rows.filter(r => r.file.kind === kind); }

  lost(): number { return this.rows.filter(r => !r.checked).length; }

  emit(): void {
    this.picksChange.emit(this.rows.filter(r => r.checked).map(r => ({ path: r.file.path, overwrite: r.file.changedInTarget })));
  }

  toggleDiff(row: Row): void {
    row.diffOpen = !row.diffOpen;
    if (!row.diffOpen || row.diff !== undefined) return;
    row.diff = null;
    this.diffOf(row.file.path).subscribe({
      next: r => row.diff = r.diff || '',
      error: err => { row.diff = ''; this.error = err?.error?.error || err?.message || String(err); },
    });
  }
}
