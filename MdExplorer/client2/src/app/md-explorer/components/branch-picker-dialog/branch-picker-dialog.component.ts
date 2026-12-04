import { Component, Inject, OnInit } from '@angular/core';
import { MAT_LEGACY_DIALOG_DATA as MAT_DIALOG_DATA, MatLegacyDialogRef as MatDialogRef } from '@angular/material/legacy-dialog';
import { MailboxService, WorkflowBranch } from '../../services/mailbox.service';

export interface BranchPickerDialogData {
  projectPath: string;
  /** Il ramo scelto finora: si apre evidenziato. */
  selected?: string;
}

/** Una riga dell'albero: il ramo e quanto è rientrato. */
interface BranchRow {
  branch: WorkflowBranch;
  depth: number;
  /** Il padre non è nell'albero: cancellato (o solo su un altro computer), oppure con l'origine non nota. Lo si dice accanto al nome. */
  orphanOf?: string;
  parentMissing?: boolean;
}

/**
 * Scegliere il ramo di partenza di un giro (sprint 2026-12-04-Ramo-Del-Workflow, F2, D2): l'albero dei rami di cui si sa
 * da dove nascono (dal registro di MDE o dedotto), sotto i rami con l'origine non nota, e la ricerca per nome. Un ramo
 * non pubblicato si vede ma non si sceglie: il lavoro del giro parte da origin.
 */
@Component({
  selector: 'app-branch-picker-dialog',
  templateUrl: './branch-picker-dialog.component.html',
  styleUrls: ['./branch-picker-dialog.component.scss'],
})
export class BranchPickerDialogComponent implements OnInit {
  loading = true;
  error: string | null = null;
  lineageProblem: string | null = null;
  search = '';
  selected: string | null = null;
  private branches: WorkflowBranch[] = [];
  tree: BranchRow[] = [];
  unknown: WorkflowBranch[] = [];

  constructor(
    @Inject(MAT_DIALOG_DATA) public data: BranchPickerDialogData,
    private dialogRef: MatDialogRef<BranchPickerDialogComponent, string>,
    private mailbox: MailboxService,
  ) {}

  ngOnInit(): void {
    this.selected = this.data.selected || null;
    this.mailbox.workflowBranches(this.data.projectPath).subscribe({
      next: r => {
        this.loading = false;
        this.branches = r.branches || [];
        this.lineageProblem = r.lineageProblem || null;
        this.selected = this.selected || r.current || null;
        this.rebuild();
      },
      error: err => { this.loading = false; this.error = err?.error?.error || err?.message || String(err); },
    });
  }

  /** L'albero e il gruppo «Origine non nota», filtrati per nome: di un ramo trovato si tengono anche gli antenati. */
  rebuild(): void {
    const q = this.search.trim().toLowerCase();
    const byName = new Map(this.branches.map(b => [b.name, b]));
    const known = this.branches.filter(b => b.certainty !== 'ambigua');
    const children = new Map<string | null, WorkflowBranch[]>();
    for (const b of known) {
      const parent = b.parent && byName.has(b.parent) && byName.get(b.parent)!.certainty !== 'ambigua' ? b.parent : null;
      if (!children.has(parent)) children.set(parent, []);
      children.get(parent)!.push(b);
    }
    const keep = new Set<string>();
    for (const b of known) {
      if (q && !b.name.toLowerCase().includes(q)) continue;
      for (let x: WorkflowBranch | undefined = b; x && !keep.has(x.name); x = x.parent ? byName.get(x.parent) : undefined) keep.add(x.name);
    }
    const rows: BranchRow[] = [];
    const walk = (parent: string | null, depth: number) => {
      const list = (children.get(parent) || []).slice().sort((a, b) => this.order(a) - this.order(b) || a.name.localeCompare(b.name));
      for (const b of list) {
        if (!keep.has(b.name)) continue;
        const orphan = depth === 0 && b.parent ? b.parent : undefined;
        rows.push({ branch: b, depth, orphanOf: orphan, parentMissing: !!orphan && !byName.has(orphan) });
        walk(b.name, depth + 1);
      }
    };
    walk(null, 0);
    this.tree = rows;
    this.unknown = this.branches
      .filter(b => b.certainty === 'ambigua' && (!q || b.name.toLowerCase().includes(q)))
      .sort((a, b) => a.name.localeCompare(b.name));
  }

  /** In cima la radice, poi il resto in ordine di nome. */
  private order(b: WorkflowBranch): number { return b.certainty === 'radice' ? 0 : 1; }

  choose(b: WorkflowBranch): void {
    if (!b.published) return;
    this.selected = b.name;
  }

  confirm(): void {
    if (this.selected) this.dialogRef.close(this.selected);
  }

  cancel(): void { this.dialogRef.close(); }

  trackByName(_: number, x: BranchRow | WorkflowBranch): string { return 'branch' in x ? x.branch.name : x.name; }
}
