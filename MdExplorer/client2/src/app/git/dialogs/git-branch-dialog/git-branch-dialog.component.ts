import { Component, OnInit, Inject } from '@angular/core';
import { MatLegacyDialogRef as MatDialogRef, MAT_LEGACY_DIALOG_DATA as MAT_DIALOG_DATA, MatLegacyDialog as MatDialog } from '@angular/material/legacy-dialog';
import { MatLegacySnackBar as MatSnackBar } from '@angular/material/legacy-snack-bar';
import { GITService } from '../../services/gitservice.service';
import { IBranch, BranchInfo, CheckoutResult } from '../../models/branch';
import { MdServerMessagesService } from '../../../signalR/services/server-messages.service';
import { TranslateService } from '@ngx-translate/core';
import { Observable } from 'rxjs';
import { GitDialogRepo } from '../../components/git-repo-picker/git-repo-picker.component';
import { AgentWorkspaceService } from '../../../md-explorer/services/agent-workspace.service';

export interface GitBranchDialogData {
  projectPath: string;
  projectName?: string;
  /** Il progetto e i suoi submodule: ognuno ha i suoi rami. Assente = solo il progetto. */
  repos?: GitDialogRepo[];
  /** Rilegge i repository: dopo un cambio di ramo del progetto anche i submodule si sono spostati. */
  reloadRepos?: () => Observable<GitDialogRepo[]>;
}

/**
 * Un ramo una volta sola, anche se è sia sul computer sia su origin (prima «main» e «origin/main» erano due righe in due
 * schede diverse). Il nome è quello senza «origin/», che è anche il nome con cui si cambia ramo.
 */
export interface BranchRow {
  name: string;
  current: boolean;
  /** C'è sul computer. */
  local: boolean;
  /** C'è su origin (o su un altro remote): il nome del remote. */
  remote?: string;
  ahead: number;
  behind: number;
  date?: Date;
  message?: string;
  /** I rami interni di MDE (il registro dei giri): si vedono, ma non ci si va. */
  internal: boolean;
  /** Già aperto in un'altra cartella (git non lo apre in due): la cartella. */
  openIn?: string;
  /** Il giro di cui openIn è la copia: ci si entra come con «Entra nel giro». */
  roundId?: string;
}

/** I rami divisi per che cosa sono: i propri, quelli dei giri, le consegne degli agenti, quelli interni di MDE. */
export interface BranchSection {
  key: 'work' | 'rounds' | 'agents' | 'internal';
  icon: string;
  rows: BranchRow[];
  open: boolean;
}

import { NewBranchDialogComponent } from '../new-branch-dialog/new-branch-dialog.component';
@Component({
  selector: 'app-git-branch-dialog',
  templateUrl: './git-branch-dialog.component.html',
  styleUrls: ['./git-branch-dialog.component.scss']
})
export class GitBranchDialogComponent implements OnInit {
  currentBranch: IBranch | null = null;
  /** Tutti i rami, uno per nome. */
  rows: BranchRow[] = [];
  sections: BranchSection[] = [];
  /** Le sezioni chiuse dalla persona (le altre aperte); quella dei rami interni parte chiusa. */
  private closed = new Set<string>(['internal']);
  searchTerm: string = '';
  isLoading = true;
  isSwitching = false;
  error: string | null = null;

  /** I repository fra cui scegliere, e quello di cui si stanno guardando i rami. */
  repos: GitDialogRepo[] = [];
  activeRepo: GitDialogRepo | null = null;
  /** Vero se un ramo è stato cambiato: chi ha aperto il dialogo deve rileggere lo stato. */
  private switched = false;
  /** Perché l'ultimo cambio di ramo è stato rifiutato: dice cosa fare prima. */
  switchRefusal: string | null = null;

  constructor(
    public dialogRef: MatDialogRef<GitBranchDialogComponent>,
    @Inject(MAT_DIALOG_DATA) public data: GitBranchDialogData,
    private gitService: GITService,
    private snackBar: MatSnackBar,
    private dialog: MatDialog,
    private serverMessages: MdServerMessagesService,
    private translate: TranslateService,
    private agentWorkspace: AgentWorkspaceService
  ) {}

  ngOnInit(): void {
    this.repos = this.data.repos || [];
    this.activeRepo = this.repos.find(r => r.isRoot) || this.repos[0] || null;
    this.loadBranchInfo();
    this.loadBranches();
  }

  /** Il percorso su cui si agisce: il repository scelto, o il progetto se non c'è scelta. */
  get activePath(): string {
    return this.activeRepo?.path || this.data.projectPath;
  }

  /** Si stanno guardando i rami del progetto, non di un submodule. */
  get onRoot(): boolean {
    return !this.activeRepo || this.activeRepo.isRoot;
  }

  selectRepo(repo: GitDialogRepo): void {
    this.activeRepo = repo;
    this.searchTerm = '';
    this.currentBranch = null;
    this.loadBranchInfo();
    this.loadBranches();
  }

  loadBranchInfo(): void {
    const path = this.activePath;
    this.gitService.modernGetBranchStatus(path).subscribe({
      next: (branch) => {
        if (path !== this.activePath) return;   // nel frattempo si è scelto un altro repository
        this.currentBranch = branch;
        // Il ramo mostrato nella toolbar è quello del PROGETTO: lo stato di un submodule non
        // deve finirci dentro, altrimenti la toolbar mostrerebbe il ramo del submodule.
        if (this.onRoot) this.gitService.currentBranch$.next(branch);
      },
      error: (err) => {
        this.error = this.translate.instant('GIT_BRANCH.LOAD_INFO_ERROR');
        console.error('Error loading branch info:', err);
      }
    });
  }

  loadBranches(): void {
    this.isLoading = true;
    this.error = null;

    this.gitService.getBranches(this.activePath, true).subscribe({
      next: (branches) => {
        this.rows = GitBranchDialogComponent.merge(branches || []);
        this.filterBranches();
        this.isLoading = false;
      },
      error: (err) => {
        this.isLoading = false;
        this.error = this.translate.instant('GIT_BRANCH.LOAD_LIST_ERROR');
        console.error('Error loading branches:', err);
      }
    });
  }

  /** Un ramo per nome: quello sul computer e quello su origin sono la stessa riga. */
  static merge(branches: BranchInfo[]): BranchRow[] {
    const byName = new Map<string, BranchRow>();
    const row = (name: string) => {
      if (!byName.has(name)) {
        byName.set(name, { name, current: false, local: false, ahead: 0, behind: 0,
          internal: name === 'mde' || name.startsWith('mde/') });
      }
      return byName.get(name)!;
    };
    for (const b of branches) {
      if (b.isRemote) {
        const slash = b.name.indexOf('/');
        if (slash < 0) continue;
        const short = b.name.substring(slash + 1);
        if (short === 'HEAD') continue;
        const r = row(short);
        r.remote = b.name.substring(0, slash);
        if (!r.local) GitBranchDialogComponent.lastCommit(r, b);
      } else {
        const r = row(b.name);
        r.local = true;
        r.current = !!b.isCurrent;
        r.ahead = b.commitsAhead || 0;
        r.behind = b.commitsBehind || 0;
        r.openIn = b.openIn || undefined;
        r.roundId = b.roundId || undefined;
        GitBranchDialogComponent.lastCommit(r, b);
      }
    }
    return [...byName.values()];
  }

  private static lastCommit(r: BranchRow, b: BranchInfo): void {
    const d = b.lastCommitDate ? new Date(b.lastCommitDate) : undefined;
    r.date = d && !isNaN(d.getTime()) && d.getFullYear() > 1 ? d : undefined;
    r.message = b.lastCommitMessage || undefined;
  }

  private static sectionOf(r: BranchRow): BranchSection['key'] {
    if (r.internal) return 'internal';
    if (r.name.startsWith('agent/')) return 'agents';
    if (r.name.startsWith('workflow/')) return 'rounds';
    return 'work';
  }

  /** Le sezioni con i rami che rispondono alla ricerca: in cima il ramo corrente, poi i più recenti. */
  filterBranches(): void {
    const q = this.searchTerm.trim().toLowerCase();
    const icons = { work: 'call_split', rounds: 'route', agents: 'smart_toy', internal: 'settings' };
    const keys: BranchSection['key'][] = ['work', 'rounds', 'agents', 'internal'];
    this.sections = keys.map(key => ({
      key,
      icon: icons[key],
      open: !!q || !this.closed.has(key),
      rows: this.rows
        .filter(r => GitBranchDialogComponent.sectionOf(r) === key && (!q || r.name.toLowerCase().includes(q)))
        .sort((a, b) => (+b.current - +a.current) || ((b.date?.getTime() || 0) - (a.date?.getTime() || 0)) || a.name.localeCompare(b.name)),
    })).filter(s => s.rows.length > 0);
  }

  get shownCount(): number {
    return this.sections.reduce((n, s) => n + s.rows.length, 0);
  }

  toggle(section: BranchSection): void {
    section.open = !section.open;
    if (section.open) this.closed.delete(section.key); else this.closed.add(section.key);
  }

  trackByName(_: number, r: BranchRow): string { return r.name; }

  async switchToBranch(branch: BranchRow): Promise<void> {
    if (branch.internal) return;
    if (branch.current) {
      this.snackBar.open(this.translate.instant('GIT_BRANCH.ALREADY_ON_BRANCH'), 'OK', { duration: 2000 });
      return;
    }

    if (this.isSwitching) {
      return; // Prevent multiple simultaneous switches
    }

    // Il ramo di un giro sta nella copia del giro: ci si entra come con «Entra nel giro», e la cartella del progetto resta sul
    // suo ramo. Un ramo aperto in un'altra copia non si apre qui: git non lo apre in due cartelle.
    if (branch.roundId && this.onRoot) {
      this.isSwitching = true;
      this.agentWorkspace.enterRound(branch.roundId).subscribe({
        next: () => { this.isSwitching = false; this.dialogRef.close(true); },
        error: (err) => { this.isSwitching = false; this.switchRefusal = err?.error?.error || err?.error || err?.message || String(err); }
      });
      return;
    }
    if (branch.openIn) {
      this.switchRefusal = this.translate.instant('GIT_BRANCH.OPEN_IN_COPY', { branch: branch.name, path: branch.openIn });
      return;
    }

    // Il lavoro aperto: lo si elenca e si chiede conferma qui dentro (prima era un confirm() del browser con un testo
    // che parlava di «perdere le modifiche», e un force che non arrivava mai al servizio). Se non si sa com'è la cartella,
    // non si cambia ramo alla cieca: lo si dice.
    this.gitService.newBranchPreview(this.activePath).subscribe({
      next: (preview) => {
        if (preview.carriedFiles.length > 0) {
          this.pendingSwitch = { branch, files: preview.carriedFiles };
        } else {
          this.performCheckout(branch);
        }
      },
      error: (err) => {
        this.switchRefusal = this.translate.instant('GIT_BRANCH.STATUS_UNKNOWN') + ' ' + (err?.error?.error || err?.message || err);
      }
    });
  }

  /** Il cambio di ramo in attesa di conferma, con i file non registrati che vengono con te. */
  pendingSwitch: { branch: BranchRow; files: string[] } | null = null;

  confirmSwitch(): void {
    const pending = this.pendingSwitch;
    this.pendingSwitch = null;
    if (pending) this.performCheckout(pending.branch);
  }

  cancelSwitch(): void {
    this.pendingSwitch = null;
  }

  /** «Nuovo ramo» anche da qui: nasce nel repository che si sta guardando. */
  openNewBranch(): void {
    this.dialog.open(NewBranchDialogComponent, {
      width: '620px',
      data: { projectName: this.data.projectName, repos: this.activeRepo ? [this.activeRepo] : this.repos },
    }).afterClosed().subscribe(created => {
      if (!created) return;
      this.switched = true;
      this.loadBranchInfo();
      this.loadBranches();
    });
  }

  private performCheckout(branch: BranchRow): void {
    this.isSwitching = true;
    this.error = null;
    this.switchRefusal = null;

    // Il nome senza «origin/»: se il ramo è solo su origin, il servizio crea quello sul computer che lo segue.
    const branchName = branch.name;

    const path = this.activePath;
    const onRoot = this.onRoot;
    this.gitService.checkoutBranch(path, branchName, this.serverMessages.connectionId).subscribe({
      next: (result: CheckoutResult) => {
        this.isSwitching = false;

        if (result.success) {
          const actualBranchName = result.branchName || branchName;
          this.switched = true;
          if (this.activeRepo) { this.activeRepo.branch = actualBranchName; this.activeRepo.detached = false; }

          // Con un avviso da leggere il messaggio resta finché non lo si chiude: dice quale
          // submodule NON è stato portato alla versione del ramo nuovo, e perché.
          const warnings = result.warnings || [];
          this.snackBar.open(
            [this.translate.instant('GIT_BRANCH.SWITCHED_TO', { branch: actualBranchName }), ...warnings].join(' '),
            'OK',
            { duration: warnings.length ? undefined : 3000, panelClass: ['success-snackbar'] }
          );

          // Il ramo della toolbar è quello del progetto: si aggiorna solo se è lui ad aver cambiato ramo.
          if (result.branchName && onRoot) {
            this.gitService.currentBranch$.next({
              id: '',
              name: result.branchName,
              somethingIsChangedInTheBranch: false,
              howManyFilesAreChanged: 0,
              howManyCommitAreToPush: 0,
              fullPath: this.data.projectPath
            });
          }

          // Refresh branch list
          this.loadBranchInfo();
          this.loadBranches();
          this.reloadRepos();
        } else {
          // Un rifiuto dice cosa fare prima (per esempio: un submodule ha lavoro non salvato):
          // resta scritto nel dialogo, senza sparire dopo qualche secondo. Non è un errore di
          // caricamento, quindi l'elenco dei rami resta dov'è.
          this.switchRefusal = result.error || this.translate.instant('GIT_BRANCH.SWITCH_ERROR');
        }
      },
      error: (err) => {
        this.isSwitching = false;
        this.error = this.translate.instant('GIT_BRANCH.NETWORK_ERROR');
        console.error('Checkout error:', err);
        this.snackBar.open(
          this.error,
          'OK',
          { duration: 5000, panelClass: ['error-snackbar'] }
        );
      }
    });
  }

  /**
   * Dopo un cambio di ramo il selettore diceva ancora il ramo di prima — e, cambiando ramo al
   * progetto, anche quello dei submodule, che nel frattempo si erano spostati.
   */
  private reloadRepos(): void {
    if (!this.data.reloadRepos) return;
    const activePath = this.activePath;
    this.data.reloadRepos().subscribe({
      next: repos => {
        if (!repos.length) return;
        this.repos = repos;
        this.activeRepo = repos.find(r => r.path === activePath) || repos.find(r => r.isRoot) || repos[0];
      },
      error: err => console.error('Error reloading repositories:', err),
    });
  }

  onClose(): void {
    this.dialogRef.close(this.switched);
  }
}
