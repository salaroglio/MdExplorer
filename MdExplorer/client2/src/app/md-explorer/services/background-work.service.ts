import { Injectable } from '@angular/core';
import { BehaviorSubject, Observable, combineLatest } from 'rxjs';
import { distinctUntilChanged, map } from 'rxjs/operators';
import { MdServerMessagesService } from '../../signalR/services/server-messages.service';
import { ProjectsService } from './projects.service';
import { IndexingProgressService, IndexingProgressState } from './indexing-progress.service';
import { CodeGraphService, DescriptionRun, OutdatedScripts, ScanFinished, ScanProgress } from './code-graph.service';
import { ProjectOpeningGate } from '../../shared/project-opening-gate';

/** Una riga del pannello dei lavori in sfondo. */
export interface BackgroundRow {
  id: string;
  kind: 'opening' | 'indexing' | 'scan' | 'description';
  folder?: string;
  /** Una riga 'scan' che è la ricarica del grafo dagli script (tutto il progetto), con gli script caricati alla fine. */
  reload?: boolean;
  /** Una riga 'scan' che è la sola compattazione del database, con i MB prima e dopo alla fine. */
  compact?: boolean;
  beforeMb?: number;
  afterMb?: number;
  loaded?: number;
  /** running = lavoro vivo; interrupted = MdExplorer chiuso a metà; stopped = fermata dall'utente; failed; done = appena finita. */
  state: 'running' | 'interrupted' | 'stopped' | 'failed' | 'done';
  /** 0-100, null = durata sconosciuta (barra indeterminata). */
  percent: number | null;
  index?: number;
  total?: number;
  currentFile?: string;
  engine?: string;
  /** Tempo che manca, stimato dalla velocità di QUESTA sessione; null finché non c'è almeno un file fatto. */
  etaMs?: number | null;
  updatedAt?: string;
  filesDescribed?: number;
  error?: string;
  /** Apertura del progetto: le richieste della pagina trattenute finché il servizio non ha finito (controller/azione). */
  heldRequests?: string[];
  /** Apertura del progetto conclusa: quanto ha impiegato il servizio. */
  durationMs?: number;
  /** Scansione: la fase (ScanProgress.phase) e il linguaggio che sta leggendo. */
  phase?: string;
  /** Quando è cominciato lo step in corso: per uno step senza numeri il pannello mostra da quanto dura. */
  phaseStartedAt?: string;
  language?: string;
  /** La frase del passo scritta dal pacchetto: al posto del testo di MdExplorer. */
  label?: string;
  /**
   * Scansione finita, ma con file estratti da una versione precedente dell'estrattore e lasciati come sono (16/11/2026):
   * quanti, e per linguaggio da quale versione a quale. La riga resta finché l'utente non sceglie «Aggiorna» o la chiude.
   */
  outdated?: { files: number; changes: { language: string; from: string; to: string; files: number }[] };
}

/**
 * Il pannello «Costruzione della conoscenza» con un lavoro per riga (punto 2d del 14/10/2026): indicizzazione dei
 * documenti, scansione del codice, descrizione del codice. Prima era una MatSnackBar per la sola indicizzazione, ma
 * Material ne tiene UNA alla volta: qualunque altro avviso la chiudeva, e una descrizione dura ore.
 *
 * Le righe del codice vengono dal backend: GET /api/codegraph/background all'apertura del progetto e a ogni
 * riconnessione (anche dopo un riavvio: le descrizioni interrotte sono lì, con «Riprendi» e «Lascia stare»), poi gli
 * eventi SignalR codeDescriptionStatus / codeScanStatus mandati a tutte le finestre.
 */
@Injectable({ providedIn: 'root' })
export class BackgroundWorkService {

  private readonly indexingVisible$ = new BehaviorSubject<boolean>(false);
  private readonly codeRows$ = new BehaviorSubject<BackgroundRow[]>([]);
  /** L'apertura del progetto in corso o appena finita (06/11/2026): la pagina si apre al click, i dati aspettano. */
  private readonly openingRow$ = new BehaviorSubject<BackgroundRow | null>(null);
  private openingDoneTimer: any;
  private projectPath: string | null = null;
  private doneTimers = new Map<string, any>();
  /** Gli esiti già mostrati (cartella e ora di fine): una riga chiusa dall'utente non torna a ogni riconnessione. */
  private shownOutcomes = new Set<string>();

  /** Le righe da mostrare: prima l'indicizzazione, poi scansioni e descrizioni. */
  public readonly rows$: Observable<BackgroundRow[]>;

  constructor(
    private serverMessages: MdServerMessagesService,
    private projects: ProjectsService,
    private indexing: IndexingProgressService,
    private codeGraph: CodeGraphService,
    private openingGate: ProjectOpeningGate,
  ) {
    this.rows$ = combineLatest([this.indexing.state$, this.indexingVisible$, this.codeRows$, this.openingRow$]).pipe(
      map(([state, visible, code, opening]) => [
        ...(opening ? [opening] : []),
        ...(visible ? [this.indexingRow(state)] : []),
        ...code,
      ]),
    );

    // Le richieste che l'interceptor trattiene mentre il servizio apre il progetto: si vedono qui, e alla fine
    // la riga dice quanto ci è voluto e quante sono partite, poi sparisce.
    this.openingGate.state$.subscribe(s => {
      if (s.opening) {
        clearTimeout(this.openingDoneTimer);
        this.openingRow$.next({ id: 'opening', kind: 'opening', state: 'running', percent: null, heldRequests: [...new Set(s.held)], index: s.held.length });
      } else if (this.openingRow$.value?.state === 'running') {
        this.openingRow$.next({ id: 'opening', kind: 'opening', state: 'done', percent: 100, index: s.held.length, durationMs: s.lastDurationMs ?? undefined });
        this.openingDoneTimer = setTimeout(() => this.openingRow$.next(null), 5000);
      }
    });

    this.serverMessages.parsingProjectStart$.subscribe(() => { this.indexing.reset(); this.indexingVisible$.next(true); });
    this.serverMessages.knowledgeProgress$.subscribe(d => this.indexing.setProgress(d?.processed ?? 0, d?.total ?? 0, d?.percent ?? 0));
    this.serverMessages.parsingProjectStop$.subscribe(() => {
      this.indexing.setComplete();
      setTimeout(() => this.indexingVisible$.next(false), 1500);
    });

    this.projects.currentProjects$.pipe(map(p => p?.path ?? null), distinctUntilChanged()).subscribe(path => {
      this.projectPath = path;
      this.codeRows$.next([]);
      this.reload();
    });
    // dopo una riconnessione gli eventi persi si recuperano rileggendo lo stato
    this.serverMessages.connectionId$.subscribe(() => this.reload());

    this.serverMessages.codeDescriptionStatus$.subscribe(e => {
      if (!this.mine(e?.projectPath) || !e?.run) { return; }
      const run: DescriptionRun = e.run;
      const state = run.status === 'done' ? 'done' : run.status === 'cancelled' ? 'stopped' : run.status === 'failed' ? 'failed' : 'running';
      this.upsert(this.descriptionRow(run, state));
      if (state === 'done') { this.removeLater('description:' + run.programFolder, 6000); }
    });
    this.serverMessages.codeScanStatus$.subscribe(e => {
      if (!this.mine(e?.projectPath)) { return; }
      const id = e.compact ? 'compact' : e.reload ? 'reload:' + (e.folder ?? '') : 'scan:' + e.folder;
      if (e.compact && e.phase === 'failed') {
        this.upsert({ id, kind: 'scan', compact: true, state: 'failed', percent: null, error: e.error });
      } else if (e.compact && e.phase === 'done') {
        this.upsert({ id, kind: 'scan', compact: true, state: 'done', percent: 100, beforeMb: e.beforeMb ?? 0, afterMb: e.afterMb ?? 0 });
        this.removeLater(id, 6000);
      } else if (e.reload && e.phase === 'failed') {
        this.upsert({ id, kind: 'scan', reload: true, folder: e.folder, state: 'failed', percent: null, error: e.error });
      } else if (e.reload && e.phase === 'done') {
        this.upsert({ id, kind: 'scan', reload: true, folder: e.folder, state: 'done', percent: 100, loaded: e.loaded ?? 0 });
        this.removeLater(id, 6000);
      } else if (e.phase === 'started') {
        this.upsert(this.scanRow(e.progress ?? { folder: e.folder, startedAt: '' }));
      } else if (e.phase === 'progress') {
        // un avanzamento arrivato dopo la fine (i messaggi non hanno ordine garantito) non riapre la riga
        const row = this.codeRows$.value.find(r => r.id === id);
        if (row?.state === 'running' && e.progress) { this.upsert(this.scanRow(e.progress)); }
      } else {
        this.showFinished(e);
      }
    });
  }

  /** L'esito di una scansione, arrivato con l'evento o riletto dopo una riconnessione. */
  private showFinished(e: ScanFinished): void {
    const id = 'scan:' + e.folder;
    this.shownOutcomes.add(e.folder + '|' + e.finishedAt);
    if (e.phase === 'failed') {
      this.upsert({ id, kind: 'scan', folder: e.folder, state: 'failed', percent: null, error: e.error });
    } else if (e.outdated > 0) {
      // finita, ma il grafo di alcuni file è quello dell'estrattore di prima: la riga resta e lo dice
      this.upsert({ id, kind: 'scan', folder: e.folder, state: 'done', percent: 100, total: e.files, index: e.reparsed, outdated: { files: e.outdated, changes: [] } });
      this.loadOutdated(e.folder);
    } else {
      this.upsert({ id, kind: 'scan', folder: e.folder, state: 'done', percent: 100, total: e.files, index: e.reparsed });
      this.removeLater(id, 4000);
    }
  }

  /** «Aggiorna»: rifà i file estratti da una versione precedente; l'avanzamento torna in questa stessa riga. */
  upgrade(row: BackgroundRow): Observable<any> {
    return this.codeGraph.upgradeOutdated(this.projectPath, row.folder);
  }

  /** Gli script di una versione precedente, per cartella: una riga ciascuna, se non ce n'è già una viva. */
  private loadOutdated(folder: string): void {
    const path = this.projectPath;
    if (!path) { return; }
    this.codeGraph.outdated(path, folder).subscribe({
      next: o => {
        if (this.projectPath !== path) { return; }
        for (const [key, outdated] of this.outdatedByFolder(o)) {
          const id = 'scan:' + key;
          const row = this.codeRows$.value.find(r => r.id === id);
          if (row?.state === 'running') { continue; }   // la sta già rifacendo
          this.upsert({ id, kind: 'scan', folder: key, state: 'done', percent: 100, total: row?.total, index: row?.index, outdated });
        }
      },
      // il conto c'è già nella riga (dall'evento): senza il dettaglio resta quello, e l'errore va in console
      error: err => console.warn('[BackgroundWork] elenco degli script da aggiornare non letto', err),
    });
  }

  private outdatedByFolder(o: OutdatedScripts): Map<string, NonNullable<BackgroundRow['outdated']>> {
    const byFolder = new Map<string, NonNullable<BackgroundRow['outdated']>>();
    for (const s of o?.scripts ?? []) {
      let entry = byFolder.get(s.folder);
      if (!entry) { entry = { files: 0, changes: [] }; byFolder.set(s.folder, entry); }
      entry.files++;
      const from = `${s.extractor ?? ''} ${s.version ?? ''}`.trim();
      const to = `${s.currentExtractor ?? ''} ${s.currentVersion ?? ''}`.trim();
      const change = entry.changes.find(c => c.language === s.language && c.from === from && c.to === to);
      if (change) { change.files++; } else { entry.changes.push({ language: s.language, from, to, files: 1 }); }
    }
    return byFolder;
  }

  /** «Riprendi» da una riga interrotta, fermata o fallita. */
  resume(row: BackgroundRow): Observable<any> {
    return this.codeGraph.resumeDescribe(this.projectPath, row.folder, this.serverMessages.connectionId);
  }

  /** «Lascia stare»: la traccia si toglie e la riga sparisce. */
  dismiss(row: BackgroundRow): Observable<any> {
    return this.codeGraph.dismissDescribe(this.projectPath, row.folder).pipe(map(r => { this.remove(row.id); return r; }));
  }

  /** «Ferma» una descrizione in corso, da qualunque finestra. */
  stop(row: BackgroundRow): Observable<any> {
    return this.codeGraph.stopDescribe(this.projectPath, row.folder);
  }

  /** Chiude una riga che non ha più niente da fare (scansione fallita, letta). */
  close(row: BackgroundRow): void { this.remove(row.id); }

  private reload(): void {
    const path = this.projectPath;
    if (!path) { return; }
    this.codeGraph.background(path).subscribe({
      next: b => {
        if (this.projectPath !== path) { return; }
        const rows: BackgroundRow[] = [
          ...(b.scans ?? []).map(s => this.scanRow(s)),
          ...(b.descriptions ?? []).map(d => this.descriptionRow(d.run, d.state)),
        ];
        const wasRunning = new Set(this.codeRows$.value.filter(r => r.kind === 'scan' && r.state === 'running').map(r => r.id));
        const stillFailed = this.codeRows$.value.filter(r => r.kind === 'scan' && r.state === 'failed' && !rows.some(x => x.id === r.id));
        this.codeRows$.next([...rows, ...stillFailed]);
        // le scansioni finite mentre la finestra era scollegata: quelle che stava seguendo, e quelle fallite
        for (const f of b.finished ?? []) {
          if (rows.some(r => r.id === 'scan:' + f.folder) || this.shownOutcomes.has(f.folder + '|' + f.finishedAt)) { continue; }
          if (f.phase === 'failed' || wasRunning.has('scan:' + f.folder)) { this.showFinished(f); }
        }
        // e ciò che è rimasto di una versione precedente dell'estrattore (dopo un aggiornamento di MdExplorer)
        this.loadOutdated('');
      },
      // il pannello non deve bloccare niente: l'errore si vede come riga
      error: err => this.upsert({ id: 'error', kind: 'description', state: 'failed', percent: null, error: err?.error?.error || err?.message || String(err) }),
    });
  }

  /** Una scansione in corso: la fase, il linguaggio, a che file è e quanto manca alla fine della fase. */
  private scanRow(p: ScanProgress): BackgroundRow {
    const total = p.total || 0;
    const done = p.done || 0;
    let etaMs: number | null = null;
    if (total > 0 && done > 0 && p.phaseStartedAt) {
      const elapsed = Date.now() - new Date(p.phaseStartedAt).getTime();
      etaMs = Math.max(0, elapsed / done * (total - done));
    }
    return {
      id: p.compact ? 'compact' : p.reload ? 'reload:' + (p.folder ?? '') : 'scan:' + p.folder, kind: 'scan', folder: p.folder, reload: !!p.reload, compact: !!p.compact, state: 'running',
      percent: total > 0 ? Math.round(done * 100 / total) : null,
      index: done, total, etaMs, phase: p.phase ?? 'scanning', phaseStartedAt: p.phaseStartedAt, language: p.language, label: p.label,
    };
  }

  private descriptionRow(run: DescriptionRun, state: BackgroundRow['state']): BackgroundRow {
    const total = run.fileTotal || 0;
    // le domande FINITE: dal basso finiscono fuori ordine, e la prima non finita (fileIndex) restava ferma su una lenta
    const index = run.questionsDone ?? run.fileIndex ?? 0;
    return {
      id: 'description:' + run.programFolder, kind: 'description', folder: run.programFolder, state,
      percent: total > 0 ? Math.round(index * 100 / total) : null,
      index, total, currentFile: run.currentFile, engine: run.engine, updatedAt: run.updatedAt, filesDescribed: run.filesDescribed, error: run.error,
      etaMs: state === 'running' ? this.eta(run) : null,
    };
  }

  private eta(run: DescriptionRun): number | null {
    if (!run.sessionStartedAt) { return null; }
    const doneNow = run.questionsDone ?? run.fileIndex ?? 0;
    const done = doneNow - (run.sessionStartIndex || 0);
    if (done <= 0) { return null; }
    const elapsed = Date.now() - new Date(run.sessionStartedAt).getTime();
    return Math.max(0, elapsed / done * ((run.fileTotal || 0) - doneNow));
  }

  private indexingRow(state: IndexingProgressState): BackgroundRow {
    return { id: 'indexing', kind: 'indexing', state: state.done ? 'done' : 'running', percent: state.percent, index: state.processed, total: state.total };
  }

  private mine(projectPath: string): boolean {
    return !!projectPath && !!this.projectPath && projectPath.toLowerCase() === this.projectPath.toLowerCase();
  }

  private upsert(row: BackgroundRow): void {
    const t = this.doneTimers.get(row.id);
    if (t) { clearTimeout(t); this.doneTimers.delete(row.id); }
    // al suo posto, così le righe non saltano a ogni file
    const rows = this.codeRows$.value;
    const at = rows.findIndex(r => r.id === row.id);
    this.codeRows$.next(at < 0 ? [...rows, row] : rows.map((r, i) => i === at ? row : r));
  }

  private remove(id: string): void {
    this.codeRows$.next(this.codeRows$.value.filter(r => r.id !== id));
  }

  private removeLater(id: string, ms: number): void {
    this.doneTimers.set(id, setTimeout(() => { this.doneTimers.delete(id); this.remove(id); }, ms));
  }
}
