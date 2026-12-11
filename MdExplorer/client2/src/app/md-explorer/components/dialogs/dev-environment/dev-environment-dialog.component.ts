import { Component, Inject, OnDestroy, OnInit } from '@angular/core';
import { Observable, Subject, finalize, of, switchMap, takeUntil } from 'rxjs';
import { MdServerMessagesService } from '../../../../signalR/services/server-messages.service';
import { MatLegacyDialog as MatDialog, MatLegacyDialogRef as MatDialogRef, MAT_LEGACY_DIALOG_DATA as MAT_DIALOG_DATA } from '@angular/material/legacy-dialog';
import { ShowFileSystemComponent } from '../../../../commons/components/show-file-system/show-file-system.component';
import { ShowFileMetadata } from '../../../../commons/components/show-file-system/show-file-metadata';
import { TranslateService } from '@ngx-translate/core';
import { CodeGraphService, CodeFolderAnalysisOutcome, DescribePreview, DescriptionModelInfo, SourceControlInfo, SourceControlView, FolderWeight, DescriptionRun, DetectedLanguage, OutdatedScripts, LanguageDefinitionProblem, LanguagePackageImported, LanguagePackageExported, ScriptsLoadOutcome, FolderReloadOutcome, GraphDatasetStorage, DatabaseHealth } from '../../../services/code-graph.service';
import { AiChatService } from '../../../../services/ai-chat.service';
import { DevelopmentConfigStateService } from '../../../services/development-config-state.service';

export interface DevEnvironmentDialogData {
  /** Il fullPath della cartella nell'albero. */
  folderPath: string;
  folderName: string;
  projectRoot: string;
  /** true quando il dialogo si apre marcando la cartella (il tag `program` è appena stato messo). */
  justMarked: boolean;
}

export interface DevEnvironmentDialogResult {
  languages: string[];
  analysis?: CodeFolderAnalysisOutcome;
  /** Che cosa aprire chiudendo: la pagina del grafo o il report (F6). */
  open?: 'graph' | 'report';
}

/**
 * La finestra «Ambiente di sviluppo» (sprint «Il grafo del codice», D16): si apre quando una cartella viene marcata
 * come ambiente di sviluppo e chiede con quale linguaggio è scritto il programma. Mostra i linguaggi RILEVATI
 * (conteggio dei file per estensione, dopo gli ignore), per ciascuno se l'estrattore è pronto; la scelta va in
 * `.development.yml` (codeGraph.languages) e, confermando, parte l'analisi della cartella.
 * Due passi uno sotto l'altro (22/10/2026): «1 · Struttura» = il parser (AST), «2 · Significato» = Mark descrive; con
 * script di un estrattore precedente la finestra lo dice e chiede prima di descrivere sul grafo vecchio.
 */
@Component({
  selector: 'app-dev-environment-dialog',
  templateUrl: './dev-environment-dialog.component.html',
  styleUrls: ['./dev-environment-dialog.component.scss']
})
export class DevEnvironmentDialogComponent implements OnInit, OnDestroy {
  private destroy$ = new Subject<void>();
  public loading = true;
  public saving = false;
  public analyzing = false;
  public errorMessage = '';
  public detected: DetectedLanguage[] = [];
  public selected = new Set<string>();
  /** La cartella aveva già dei linguaggi salvati: la finestra si è aperta dal menu, non dal segno appena messo. */
  public configured = false;
  public scanMode = '';
  public outcome: CodeFolderAnalysisOutcome | null = null;
  /** La grammatica in download, per lo spinner sulla riga giusta. */
  public downloading: string | null = null;
  /** «Descrivi il codice» (F4): in corso, righe di progresso, esito. */
  public describing = false;
  public describeLog: string[] = [];
  public describeDone: { files: number; described: number; rejected: number } | null = null;
  /** A fine giro: domande senza risposta, a metà e non partite perché dipendono da quelle (22/10/2026). */
  public describeNotAll: { failed: number; partial: number; blocked: number } | null = null;
  /** L'anteprima del prossimo giro (F12b): campi semplici, niente getter che allocano nel template. */
  public preview: DescribePreview | null = null;
  public previewTodo = 0;
  public previewReview = 0;
  /** «liv 1: 18 · liv 2: 15»: la cascata di «Rivedi» per livello, calcolata una volta (mai un getter nel template). */
  public cascadeDetail = '';
  /** Gli script dell'estrattore precedente (D25): l'avviso in alto e la domanda prima di «Descrivi con Mark». */
  public outdated: OutdatedScripts | null = null;
  public showOutdatedFiles = false;
  public upgrading = false;
  /** «Descrivi con Mark» premuto con la struttura vecchia: la domanda è aperta (review = il giro «da rivedere»). */
  public askBeforeDescribe: { review: boolean } | null = null;

  constructor(
    @Inject(MAT_DIALOG_DATA) public data: DevEnvironmentDialogData,
    private dialogRef: MatDialogRef<DevEnvironmentDialogComponent, DevEnvironmentDialogResult | undefined>,
    private codeGraph: CodeGraphService,
    private translate: TranslateService,
    private serverMessages: MdServerMessagesService,
    private aiChat: AiChatService,
    private dialog: MatDialog,
    private developmentConfig: DevelopmentConfigStateService
  ) { }

  /** L'avviso sui gruppi spenti di .development.yml (vuoto se va tutto bene). */
  public configNotice = '';

  ngOnInit(): void {
    // Sprint «Schema di .development.yml», F4: i gruppi spenti del file, in testa (lo stato «spento: aggiorna MDE»).
    this.developmentConfig.get(this.data.projectRoot).subscribe({ next: s => this.configNotice = s?.notice ?? '', error: () => { } });
    this.loadLanguages();
    this.loadDescriptionModel();
    this.serverMessages.codeDocProgress$.pipe(takeUntil(this.destroy$)).subscribe(p => this.onDescribeProgress(p));
    this.serverMessages.codeDocPreviewProgress$.pipe(takeUntil(this.destroy$)).subscribe(p => {
      if (this.previewLoading && p.projectPath === this.data.projectRoot && p.folderPath === this.data.folderPath) { this.previewProgress = { step: p.step, done: p.done, total: p.total }; }
    });
    this.serverMessages.codeFolderWeightProgress$.pipe(takeUntil(this.destroy$)).subscribe(p => {
      if (this.folderWeightLoading && p.projectPath === this.data.projectRoot && p.folderPath === this.data.folderPath) { this.folderWeightProgress = { done: p.done, total: p.total }; }
    });
    // una descrizione già in corso su questa cartella (lanciata prima, o da un'altra finestra): la finestra lo dice e non
    // offre di lanciarne un'altra; si aggiorna a ogni avanzamento e si riattiva quando finisce (22/10/2026)
    this.loadRunning();
    this.serverMessages.codeDescriptionStatus$.pipe(takeUntil(this.destroy$)).subscribe(s => this.onRunStatus(s));
    this.serverMessages.codeScanStatus$.pipe(takeUntil(this.destroy$)).subscribe(e => this.onReloadStatus(e));
  }

  /** La descrizione in corso su QUESTA cartella, se c'è (null altrimenti). */
  public runningRun: DescriptionRun | null = null;

  /** La cartella come la chiama il servizio: relativa alla radice del progetto, con «/» (o «@alias»). */
  private get folderRelative(): string {
    const norm = (x: string) => (x || '').replace(/\\/g, '/').replace(/\/+$/, '');
    const root = norm(this.data.projectRoot), folder = norm(this.data.folderPath);
    const rel = folder.toLowerCase().startsWith(root.toLowerCase() + '/') ? folder.substring(root.length + 1) : folder;
    return rel.replace(/^\/+/, '');
  }

  private loadRunning(): void {
    this.codeGraph.background(this.data.projectRoot).subscribe({
      next: b => {
        const live = (b.descriptions ?? []).find(d => d.state === 'running' && d.run.programFolder === this.folderRelative);
        this.runningRun = live ? live.run : null;
      },
      error: () => { this.runningRun = null; }
    });
  }

  private onRunStatus(s: any): void {
    const run: DescriptionRun | undefined = s?.run;
    if (!run || run.programFolder !== this.folderRelative) { return; }
    const wasRunning = this.runningRun != null;
    this.runningRun = run.status === 'running' ? run : null;
    if (wasRunning && !this.runningRun) { this.loadPreview(); }
  }

  /** «Ferma» la descrizione in corso, anche se l'ha lanciata un'altra finestra. */
  stopRunning(): void {
    this.codeGraph.stopDescribe(this.data.projectRoot, this.folderRelative).subscribe({
      error: (err) => { this.errorMessage = err?.error?.error || err?.message || this.translate.instant('COMMON.ERROR'); }
    });
  }

  ngOnDestroy(): void { this.destroy$.next(); this.destroy$.complete(); }

  /** La cartella ha già dei linguaggi scelti: si può descrivere senza rifare l'analisi. */
  get canDescribe(): boolean { return this.structureReady && !this.loading && !this.saving && !this.analyzing && !this.upgrading && this.runningRun == null; }

  /**
   * Nessuno script AST per la cartella: l'anteprima risponde 409 (o la cartella non è mai stata configurata). Senza
   * struttura «Descrivi con Mark» non ha niente da descrivere; un altro errore dell'anteprima non lo spegne.
   */
  public noStructure = true;
  get structureReady(): boolean { return this.outcome != null || !this.noStructure; }

  /** La riga «Sorgenti» (30/10/2026): testi calcolati una volta all'arrivo, mai un getter nel template. */
  public sourceControl: SourceControlView | null = null;
  public sourceControlLine = '';
  public sourceControlScanned = '';
  public sourceControlBehind = false;
  public sourceControlError = '';

  private loadSourceControl(): void {
    this.codeGraph.sourceControl(this.data.projectRoot, this.data.folderPath).subscribe({
      next: v => {
        this.sourceControl = v;
        this.sourceControlError = '';
        this.sourceControlLine = this.describeSourceControl(v.now);
        const at = v.scannedAt ? new Date(v.scannedAt).toLocaleString() : '';
        const then = v.scanned, now = v.now;
        // i sorgenti sono cambiati se è cambiato l'ultimo commit della CARTELLA, non quello del repository (13/11/2026: un
        // commit di documenti o del grafo stesso nello stesso repository non tocca i sorgenti)
        const byFolder = !!(then?.folderRevision && now.folderRevision);
        this.sourceControlBehind = byFolder && then!.folderRevision !== now.folderRevision;
        const aligned = byFolder ? !this.sourceControlBehind : !!(then?.revision && then.revision === now.revision);
        this.sourceControlScanned =
          !v.scannedAt ? this.translate.instant('DEV_ENV.SCM_NEVER')
          : !then ? this.translate.instant('DEV_ENV.SCM_NOT_RECORDED', { at })
          : this.sourceControlBehind ? this.translate.instant('DEV_ENV.SCM_BEHIND', { revision: this.shortRevision(then, then.folderRevision), at })
          : aligned
            ? this.translate.instant(then.localChanges > 0 ? 'DEV_ENV.SCM_ALIGNED_LOCAL' : 'DEV_ENV.SCM_ALIGNED', { at, count: then.localChanges })
          : then.revision && now.revision && !then.folderRevision
            ? this.translate.instant('DEV_ENV.SCM_FOLDER_NOT_RECORDED', { revision: this.shortRevision(then), at })
          : this.translate.instant('DEV_ENV.SCM_SCANNED_AT', { at, state: this.describeSourceControl(then) });
      },
      error: (err) => { this.sourceControl = null; this.sourceControlError = err?.error?.error || err?.message || ''; }
    });
  }

  private shortRevision(s: SourceControlInfo, revision: string | null = s.revision): string {
    return s.kind === 'git' ? (revision ?? '').substring(0, 8) : 'r' + revision;
  }

  private describeSourceControl(s: SourceControlInfo): string {
    if (s.kind === 'none') { return this.translate.instant('DEV_ENV.SCM_NONE'); }
    if (s.kind === 'unknown') { return s.note ?? this.translate.instant('DEV_ENV.SCM_UNKNOWN'); }
    const parts = [s.kind === 'git' ? 'git' : 'SVN'];
    if (s.revision) { parts[0] += ' ' + this.shortRevision(s); }
    if (s.branch) { parts.push(s.branch); }
    if (s.localChanges > 0) { parts.push(this.translate.instant('DEV_ENV.SCM_LOCAL', { count: s.localChanges })); }
    if (s.note) { parts.push(s.note); }
    return parts.join(' · ');
  }

  private loadOutdated(): void {
    this.codeGraph.outdated(this.data.projectRoot, this.folderRelative).subscribe({
      next: o => { this.outdated = o.count > 0 ? o : null; },
      error: (err) => { this.outdated = null; this.errorMessage = this.translate.instant('DEV_ENV.OUTDATED_CHECK_FAILED', { detail: err?.error?.error || err?.message || '' }); }
    });
  }

  /** «Aggiorna la struttura»: riestrae solo i file dell'estrattore precedente; poi, se chiesto, descrive. */
  upgradeStructure(then?: () => void): void {
    if (this.upgrading) { return; }
    this.upgrading = true;
    this.errorMessage = '';
    this.codeGraph.upgradeOutdated(this.data.projectRoot, this.folderRelative).subscribe({
      next: () => {
        this.upgrading = false;
        this.outdated = null;
        this.showOutdatedFiles = false;
        this.loadOutdated(); this.loadSourceControl();
        this.loadPreview();
        if (then) { then(); }
      },
      error: (err) => {
        this.upgrading = false;
        this.errorMessage = err?.error?.error || err?.message || this.translate.instant('COMMON.ERROR');
      }
    });
  }

  /** «Descrivi con Mark»: con la struttura vecchia prima si chiede, perché le domande all'LLM costano. */
  requestDescribe(review = false): void {
    if (this.outdated) { this.askBeforeDescribe = { review }; return; }
    this.describe(false, review);
  }

  upgradeThenDescribe(): void {
    const review = this.askBeforeDescribe?.review ?? false;
    this.askBeforeDescribe = null;
    this.upgradeStructure(() => this.describe(false, review));
  }

  describeAnyway(): void {
    const review = this.askBeforeDescribe?.review ?? false;
    this.askBeforeDescribe = null;
    this.describe(false, review);
  }

  /**
   * Il modello di «Descrivi con Mark» (scelta dell'utente 22/10/2026): l'harness resta quello del progetto, l'elenco è quello
   * del suo motore (lo stesso del tab MarkAgent), la scelta vale per questo progetto su questa macchina. '' = come il tab.
   */
  public descriptionModelInfo: DescriptionModelInfo | null = null;
  public descriptionModel = '';
  /** Le voci della combo, calcolate quando cambiano: niente getter che allocano dentro mat-select. */
  public descriptionModelChoices: { id: string; name: string; notListed: boolean }[] = [];
  public descriptionModelsLoading = false;
  public descriptionModelsError = '';
  public savingDescriptionModel = false;
  /** Il modello che vale con la voce vuota della combo (predefinito per descrivere, o quello del tab), e se il motore non lo elenca. */
  public descriptionDefaultLabel = '';
  public descriptionDefaultNotListed = false;
  private descriptionModels: { id: string; name: string }[] = [];

  private loadDescriptionModel(): void {
    this.codeGraph.descriptionModel(this.data.projectRoot).subscribe({
      next: info => {
        this.descriptionModelInfo = info;
        this.descriptionModel = info.model ?? '';
        this.loadDescriptionModels(info.engine);
      },
      error: (err) => { this.descriptionModelInfo = null; this.descriptionModelsError = err?.error?.error || err?.message || this.translate.instant('COMMON.ERROR'); }
    });
  }

  /** I modelli del motore: prima quelli salvati; se non ce ne sono si chiedono al motore, come la finestra di lancio degli agenti. */
  private loadDescriptionModels(engine: string): void {
    this.descriptionModels = [];
    this.descriptionModelsError = '';
    if (engine === 'none') { this.updateDescriptionModelChoices(); return; }
    const cached = (): Observable<{ id: string; name: string }[]> => this.aiChat.getChatModelsFor(engine);
    const refresh = (): Observable<unknown> => this.aiChat.refreshModelsFor(engine);
    this.descriptionModelsLoading = true;
    cached().pipe(
      switchMap(list => list.length ? of(list) : refresh().pipe(switchMap(() => cached()))),
      finalize(() => { this.descriptionModelsLoading = false; this.updateDescriptionModelChoices(); }),
    ).subscribe({
      next: list => {
        this.descriptionModels = list.map(m => ({ id: m.id, name: m.name || m.id }));
        if (!this.descriptionModels.length) { this.descriptionModelsError = this.translate.instant('DEV_ENV.MODELS_NONE'); }
      },
      error: err => { this.descriptionModelsError = this.translate.instant('DEV_ENV.MODELS_ERROR', { error: err?.error?.error || err?.error?.message || err?.message || err }); }
    });
  }

  /** Un modello scelto che il motore non elenca più si vede, con l'avviso, invece di sparire. */
  private updateDescriptionModelChoices(): void {
    const choices = this.descriptionModels.map(m => ({ ...m, notListed: false }));
    if (this.descriptionModel && !this.descriptionModelsLoading && !choices.some(c => c.id === this.descriptionModel)) {
      choices.unshift({ id: this.descriptionModel, name: this.descriptionModel, notListed: true });
    }
    this.descriptionModelChoices = choices;
    const info = this.descriptionModelInfo;
    const fallback = info?.defaultModel || info?.tabModel || '';
    this.descriptionDefaultLabel = info?.defaultModel
      ? this.translate.instant('DEV_ENV.DESCRIBE_MODEL_DEFAULT', { model: info.defaultModel })
      : this.translate.instant('DEV_ENV.DESCRIBE_MODEL_AS_TAB', { model: info?.tabModel || this.translate.instant('DEV_ENV.ENGINE_DEFAULT') });
    // il CLI accetta un modello che non ha e ne usa un altro in silenzio: se il predefinito non c'è, si dice
    this.descriptionDefaultNotListed = !this.descriptionModel && !!fallback && !this.descriptionModelsLoading
      && this.descriptionModels.length > 0 && !this.descriptionModels.some(m => m.id === fallback);
  }

  saveDescriptionModel(model: string): void {
    this.descriptionModel = model;
    this.savingDescriptionModel = true;
    this.errorMessage = '';
    this.codeGraph.saveDescriptionModel(this.data.projectRoot, model || null).subscribe({
      next: () => { this.savingDescriptionModel = false; this.updateDescriptionModelChoices(); },
      error: (err) => {
        this.savingDescriptionModel = false;
        this.errorMessage = err?.error?.error || err?.message || this.translate.instant('COMMON.ERROR');
        this.loadDescriptionModel();
      }
    });
  }

  /** Il peso degli script del grafo della cartella, già scritto per la tabella. */
  public scriptsMb = '';

  /** La stima del peso della cartella nel database, già scritta: a parte, il conteggio delle triple non frena la finestra. */
  public folderWeight: { estimated: string; percent: string; preallocatedMb: number; triples: string; total: string } | null = null;
  public folderWeightLoading = false;
  public folderWeightError = '';
  /** Le triple della cartella nel grafo, come numero: zero con dei file analizzati = il grafo non contiene la cartella. */
  private folderTriples: number | null = null;
  public reloading = false;
  public reloadDone: ScriptsLoadOutcome | null = null;

  /** Gli script della cartella ci sono e il grafo non ne ha nessuna tripla: va ricaricato dai file. */
  get graphMissing(): boolean {
    return !this.folderWeightLoading && !this.reloading && this.folderTriples === 0 && (this.preview?.analyzedFiles ?? 0) > 0;
  }

  /** «Ricarica questa cartella da capo»: prima la conferma (la cartella esce dal grafo mentre si ricarica), poi l'esito. */
  public folderReloadAsking = false;
  public folderReloading = false;
  public folderReloadDone: FolderReloadOutcome | null = null;
  /** Le triple della cartella prima della ricarica, da mettere accanto a quelle ricontate dopo. */
  public folderTriplesBeforeReload: number | null = null;
  get folderTriplesNow(): number | null { return this.folderWeightLoading ? null : this.folderTriples; }

  reloadFolderFromScratch(): void {
    if (this.folderReloading) { return; }
    this.folderReloadAsking = false;
    this.folderReloading = true;
    this.folderReloadDone = null;
    this.reloadProgress = null;
    this.folderTriplesBeforeReload = this.folderTriples;
    this.errorMessage = '';
    this.codeGraph.reloadFolder(this.data.projectRoot, this.data.folderPath).subscribe({
      next: (o) => {
        this.folderReloading = false;
        this.folderReloadDone = o;
        if (o.failed > 0 && o.firstError) { this.errorMessage = o.firstError; }
        this.loadPreview(false, true); this.loadSourceControl();
      },
      error: (err) => {
        this.folderReloading = false;
        this.errorMessage = err?.error?.error || err?.message || this.translate.instant('COMMON.ERROR');
        this.loadPreview();
      }
    });
  }

  /** Il passo della ricarica in corso (del progetto o della cartella) e i suoi numeri, dagli stessi eventi del pannello delle attività. */
  public reloadProgress: { phase: string; label: string; done: number; total: number } | null = null;

  private onReloadStatus(e: any): void {
    if (!e || !e.reload || e.projectPath !== this.data.projectRoot || !(this.reloading || this.folderReloading)) { return; }
    const p = e.phase === 'progress' ? e.progress : null;
    this.reloadProgress = p ? { phase: p.phase || 'loading', label: p.label || '', done: p.done || 0, total: p.total || 0 } : null;
  }

  /** «Ricarica il grafo dai file»: gli script già scritti di tutto il progetto, senza rileggere i sorgenti. */
  reloadFromFiles(): void {
    if (this.reloading) { return; }
    this.reloading = true;
    this.reloadCancelled = false;
    this.reloadCancelling = false;
    this.reloadDone = null;
    this.reloadProgress = null;
    this.errorMessage = '';
    this.codeGraph.generate(this.data.projectRoot).subscribe({
      next: (o) => {
        this.reloading = false;
        this.reloadCancelling = false;
        if (o.cancelled) { this.reloadCancelled = true; this.loadPreview(false, true); return; }
        this.reloadDone = o;
        if (o.failed > 0 && o.firstError) { this.errorMessage = o.firstError; }
        this.loadPreview(false, true); this.loadSourceControl();
      },
      error: (err) => {
        this.reloading = false;
        this.reloadCancelling = false;
        this.errorMessage = err?.error?.error || err?.message || this.translate.instant('COMMON.ERROR');
      }
    });
  }

  /** «Annulla» premuto, in attesa che la ricarica si fermi. */
  public reloadCancelling = false;
  /** L'ultima ricarica è stata annullata. */
  public reloadCancelled = false;

  /** «Annulla» sulla ricarica dai file: quello che è già nel database resta. */
  cancelReload(): void {
    if (!this.reloading || this.reloadCancelling) { return; }
    this.reloadCancelling = true;
    this.codeGraph.cancelGenerate(this.data.projectRoot).subscribe({
      next: (r) => { if (!r.cancelling) { this.reloadCancelling = false; } },
      error: (err) => {
        this.reloadCancelling = false;
        this.errorMessage = err?.error?.error || err?.message || this.translate.instant('COMMON.ERROR');
      }
    });
  }
  /** Gli script della cartella già contati sul totale, mentre il conteggio gira. */
  public folderWeightProgress: { done: number; total: number } | null = null;

  /** Quando le triple della cartella sono state contate l'ultima volta, già scritto; vuoto = mai. */
  public folderWeightAt = '';

  /** Il peso della cartella: l'ultimo conteggio con la sua data, oppure (<paramref name="count"/>) contato adesso a blocchi. */
  private loadFolderWeight(count = false): void {
    this.folderWeightLoading = true;
    this.folderWeightError = '';
    this.folderWeightProgress = null;
    this.codeGraph.folderWeight(this.data.projectRoot, this.data.folderPath, count ? (this.serverMessages.connectionId || '') : '', !count).subscribe({
      next: (w: FolderWeight) => {
        this.folderWeightLoading = false;
        this.folderWeightProgress = null;
        this.folderWeightAt = w.computedAt ? new Date(w.computedAt).toLocaleString() : '';
        if (!w.computedAt) { this.folderTriples = null; this.folderWeight = null; return; }
        this.folderTriples = w.folderTriples;
        const pct = w.share * 100;
        this.folderWeight = {
          estimated: w.estimatedMb < 1 ? this.translate.instant('DEV_ENV.T_FOLDER_UNDER_1')
            : this.translate.instant('DEV_ENV.T_FOLDER_ABOUT', { mb: this.formatMb(w.estimatedMb * 1024 * 1024) }),
          percent: pct >= 10 ? pct.toFixed(0) : pct >= 0.1 ? pct.toFixed(1) : pct.toFixed(2),
          preallocatedMb: w.preallocatedMb,
          triples: w.folderTriples.toLocaleString(),
          total: w.totalTriples.toLocaleString(),
        };
      },
      error: (err) => {
        this.folderWeightLoading = false;
        this.folderWeightProgress = null;
        this.folderTriples = null;
        this.folderWeight = null;
        this.folderWeightError = err?.error?.error || err?.message || this.translate.instant('COMMON.ERROR');
      }
    });
  }

  private formatMb(bytes: number): string {
    const mb = bytes / (1024 * 1024);
    return mb >= 10 ? mb.toFixed(0) : mb >= 0.1 ? mb.toFixed(1) : mb.toFixed(2);
  }

  /** Il database del grafo su disco (tutti i progetti): dimensione e generazioni del dataset del codice, testo pronto. */
  /** Il dataset del codice su disco: generazioni e ultima compattazione, per la riga «Salute del database Fuseki». */
  public codeStorage: GraphDatasetStorage | null = null;
  public health: DatabaseHealth | null = null;
  public healthLoading = false;
  public healthError = '';
  /** Dall'ultima compattazione il database è cresciuto almeno di tanto: conviene compattare. */
  static readonly GrowthToCompact = 0.25;

  /** La generazione che Fuseki usa: la più alta. */
  get generationInUse(): { name: string; mb: number } | null {
    const g = this.codeStorage?.generationDetails ?? [];
    return g.length ? g[g.length - 1] : null;
  }
  /** I MB delle generazioni che non sono quella in uso. */
  get oldGenerationsMb(): number {
    const g = this.codeStorage?.generationDetails ?? [];
    return g.slice(0, -1).reduce((sum, x) => sum + x.mb, 0);
  }
  /** La generazione in uso è quella uscita da una compattazione riuscita. */
  get inUseIsCompacted(): boolean {
    return !!this.generationInUse && this.codeStorage?.compactedGeneration === this.generationInUse.name;
  }
  /** Di quanto è cresciuta la generazione in uso da quando è stata compattata (0,25 = 25%); null se non si sa. */
  get growthSinceCompaction(): number | null {
    const now = this.generationInUse, then = this.codeStorage?.compactedMb;
    if (!now || !this.inUseIsCompacted || !then) { return null; }
    return (now.mb - then) / then;
  }
  get growthPercent(): string { const g = this.growthSinceCompaction; return g === null ? '' : (g * 100).toFixed(0); }
  get compactedAtText(): string { const at = this.codeStorage?.compactedAt; return at ? new Date(at).toLocaleString() : ''; }
  get shouldCompact(): boolean { const g = this.growthSinceCompaction; return g !== null && g >= DevEnvironmentDialogComponent.GrowthToCompact; }
  /** Niente da segnalare fra gli indicatori che non costano: una generazione, segnata, cresciuta poco. */
  get healthOk(): boolean {
    return !!this.codeStorage && (this.codeStorage.generationDetails?.length ?? 0) === 1 && this.inUseIsCompacted && !this.shouldCompact;
  }
  get scriptsAligned(): boolean {
    const a = this.health?.alignment;
    return !!a && a.missingInGraph === 0 && a.notOnDisk === 0 && a.dataWithoutState === 0;
  }
  percentOf(share: number): string { const p = share * 100; return p >= 10 ? p.toFixed(0) : p >= 0.1 ? p.toFixed(1) : p.toFixed(2); }
  mbText(mb: number): string { return mb >= 10 ? mb.toFixed(0) : mb >= 0.1 ? mb.toFixed(1) : mb.toFixed(2); }

  /** «Compatta adesso»: prima la conferma (dura, e alla fine Fuseki si riavvia), poi i MB prima e dopo. */
  public compactAsking = false;
  public compacting = false;
  public compactDone: { databaseMbBefore: number; databaseMbAfter: number } | null = null;

  compactNow(): void {
    if (this.compacting) { return; }
    this.compactAsking = false;
    this.compacting = true;
    this.compactDone = null;
    this.errorMessage = '';
    this.codeGraph.compactDatabase(this.data.projectRoot).subscribe({
      next: (o) => { this.compacting = false; this.compactDone = o; this.loadStorage(); },
      error: (err) => {
        this.compacting = false;
        this.errorMessage = err?.error?.error || err?.message || this.translate.instant('COMMON.ERROR');
        this.loadStorage();
      }
    });
  }

  /** L'hash del progetto non più noto di cui si sta chiedendo conferma per l'eliminazione. */
  public removeAskingHash: string | null = null;
  public removingProject = false;
  public removeDone: { databaseMbBefore: number; databaseMbAfter: number } | null = null;

  /** Elimina dal database un progetto non più noto e compatta: come la compattazione, tiene fermi gli altri comandi. */
  removeUnknownProject(hash: string): void {
    if (this.compacting) { return; }
    this.removeAskingHash = null;
    this.compacting = true;
    this.removingProject = true;
    this.removeDone = null;
    this.compactDone = null;
    this.errorMessage = '';
    const finish = () => { this.compacting = false; this.removingProject = false; this.loadStorage(); this.checkHealth(); };
    this.codeGraph.removeUnknownProject(this.data.projectRoot, hash).subscribe({
      next: (o) => { this.removeDone = o; finish(); },
      error: (err) => {
        this.errorMessage = err?.error?.error || err?.message || this.translate.instant('COMMON.ERROR');
        finish();
      }
    });
  }

  checkHealth(): void {
    if (this.healthLoading) { return; }
    this.healthLoading = true;
    this.healthError = '';
    this.codeGraph.databaseHealth(this.data.projectRoot).subscribe({
      next: (h) => { this.healthLoading = false; this.health = h; },
      error: (err) => { this.healthLoading = false; this.healthError = err?.error?.error || err?.message || this.translate.instant('COMMON.ERROR'); }
    });
  }

  public storageMb: number | null = null;
  public storageGenerations = 0;
  public storageLoading = false;

  /**
   * I conteggi della tabella arrivano da tre chiamate, la più lenta dopo le altre (28/10/2026): la tabella si mostra subito
   * intera, un valore che non c'è ancora dice «calcolo…» e uno di prima resta in grigio finché arriva il nuovo.
   */
  public previewLoading = false;
  get recalculating(): boolean { return this.previewLoading || this.storageLoading || this.folderWeightLoading; }

  private loadStorage(): void {
    this.storageLoading = true;
    this.codeGraph.storage().subscribe({
      next: st => {
        const code = (st.datasets ?? []).find(d => d.name === 'code');
        this.storageMb = st.totalMb;
        this.storageGenerations = code ? code.generations.length : 0;
        this.codeStorage = code ?? null;
        this.storageLoading = false;
      },
      error: () => { this.storageMb = null; this.storageLoading = false; }
    });
  }

  /** Quando i numeri delle descrizioni sono stati calcolati, già scritto; vuoto = mai. */
  public previewAt = '';
  /** Il passo del ricalcolo in corso e i file letti sul totale. */
  public previewProgress: { step: string; done: number; total: number } | null = null;

  /** «Ricalcola»: l'unico punto in cui si rileggono i file del grafo della cartella e si contano le triple (03/12/2026). */
  recalculate(): void {
    if (this.previewLoading || this.folderWeightLoading) { return; }
    this.loadPreview(true);
  }

  /**
   * Quante da descrivere e quante da rivedere. Di norma i numeri dell'ultima volta con la data: rileggere migliaia di file
   * del grafo a ogni apertura teneva ferma la finestra. <paramref name="recalculate"/> li rifà (e conta le triple, insieme);
   * <paramref name="countWeight"/> conta solo le triple, dopo una ricarica del database.
   */
  private loadPreview(recalculate = false, countWeight = false): void {
    this.loadStorage();
    this.previewLoading = true;
    // dal clic: la barra c'è subito, senza numeri finché non arriva il primo file letto
    this.previewProgress = recalculate ? { step: 'analyses', done: 0, total: 0 } : null;
    this.loadFolderWeight(recalculate || countWeight);
    this.codeGraph.describePreview(this.data.projectRoot, this.data.folderPath, !recalculate, recalculate ? (this.serverMessages.connectionId || '') : '').subscribe({
      next: (p) => {
        this.previewLoading = false;
        this.previewProgress = null;
        this.preview = p;
        this.previewAt = p.computedAt ? new Date(p.computedAt).toLocaleString() : '';
        this.noStructure = false;
        this.previewTodo = p.missing + p.signatureChanged + p.bodyChanged + (p.incomplete ?? 0);
        this.previewReview = p.reviewContext + p.reviewPrompt + p.reviewNoFingerprint;
        this.cascadeDetail = this.cascadeLevels(p.cascadeByLevel);
        this.scriptsMb = this.formatMb(p.scriptsBytes ?? 0);
        this.updateEstimate();
      },
      // niente script ancora (mai analizzata): l'anteprima non c'è, la finestra funziona lo stesso
      error: (err) => { this.previewLoading = false; this.previewProgress = null; this.noStructure = err?.status === 409; this.preview = null; this.previewTodo = 0; this.previewReview = 0; this.updateEstimate(); }
    });
  }

  describe(force = false, review = false): void {
    const connectionId = this.serverMessages.connectionId;
    if (!connectionId || this.describing) { return; }
    this.describing = true;
    this.describeLog = [];
    this.describeDone = null;
    this.describeNotAll = null;
    this.errorMessage = '';
    this.codeGraph.describe(this.data.projectRoot, this.data.folderPath, connectionId, force, review).subscribe({
      error: (err) => {
        this.describing = false;
        this.errorMessage = err?.error?.error || err?.message || this.translate.instant('COMMON.ERROR');
      }
    });
  }

  openGraph(): void { this.dialogRef.close({ languages: this.selectedList, analysis: this.outcome ?? undefined, open: 'graph' }); }
  openReport(): void { this.dialogRef.close({ languages: this.selectedList, analysis: this.outcome ?? undefined, open: 'report' }); }

  cancelDescribe(): void {
    const connectionId = this.serverMessages.connectionId;
    if (connectionId) { this.codeGraph.cancelDescribe(connectionId).subscribe(); }
  }

  private cascadeLevels(byLevel: number[] | null | undefined): string {
    return (byLevel ?? []).map((n, i) => this.translate.instant('DEV_ENV.CASCADE_LEVEL', { level: i + 1, count: n })).join(' · ');
  }

  private onDescribeProgress(p: any): void {
    if (!p) { return; }
    switch (p.phase) {
      case 'started':
        this.describeLog.push(this.translate.instant('DEV_ENV.DESCRIBE_STARTED', { provider: p.provider, total: p.fileTotal, levels: p.levels, symbols: p.symbols, trivial: p.trivial }));
        if (p.cascade > 0) { this.describeLog.push(this.translate.instant('DEV_ENV.DESCRIBE_CASCADE', { count: p.cascade, detail: this.cascadeLevels(p.cascadeByLevel) })); }
        if (p.links > 0) { this.describeLog.push(this.translate.instant('DEV_ENV.DESCRIBE_LINKS_PLANNED', { count: p.links })); }
        break;
      case 'links': this.describeLog.push(this.translate.instant('DEV_ENV.DESCRIBE_LINKS', { rule: p.rule, points: p.points })); break;
      case 'links-done': this.describeLog.push(this.translate.instant('DEV_ENV.DESCRIBE_LINKS_DONE', { rule: p.rule, described: p.described })); break;
      case 'describing':
        this.describeLog.push(this.translate.instant('DEV_ENV.DESCRIBE_FILE', { index: p.fileIndex, total: p.fileTotal, level: p.level, file: p.file, symbols: p.symbols })
          + (p.cascade > 0 ? this.translate.instant('DEV_ENV.DESCRIBE_FILE_CASCADE', { count: p.cascade, from: (p.cascadeFrom ?? []).join(', ') }) : ''));
        break;
      case 'file-done': this.describeLog.push(this.translate.instant('DEV_ENV.DESCRIBE_FILE_DONE', { file: p.file, described: p.described, rejected: p.rejected })); break;
      case 'file-failed': case 'file-skipped': case 'file-blocked': this.describeLog.push(`⚠ ${p.file}: ${p.detail}`); break;
      case 'done':
        this.describing = false;
        this.describeDone = { files: p.files, described: p.described, rejected: p.rejected };
        this.describeNotAll = (p.failed || 0) + (p.partial || 0) + (p.blocked || 0) > 0 ? { failed: p.failed || 0, partial: p.partial || 0, blocked: p.blocked || 0 } : null;
        this.loadPreview();
        break;
      case 'cancelled': this.describing = false; this.describeLog.push(this.translate.instant('DEV_ENV.DESCRIBE_CANCELLED')); break;
      case 'error': this.describing = false; this.errorMessage = p.detail || p.message; break;
    }
    if (this.describeLog.length > 200) { this.describeLog.splice(0, this.describeLog.length - 200); }
  }

  private loadLanguages(): void {
    this.loading = true;
    this.codeGraph.getLanguages(this.data.projectRoot, this.data.folderPath).subscribe({
      next: (res) => {
        this.detected = res.detected ?? [];
        this.definitionProblems = res.definitionProblems ?? [];
        this.languageNotices = res.languageNotices ?? [];
        this.scanMode = res.scanMode;
        this.selected = new Set(res.selected ?? []);
        this.configured = (res.selected?.length ?? 0) > 0;
        this.descriptionMode = this.configured ? res.describe : null;
        if (this.configured) { this.loadPreview(); this.loadOutdated(); this.loadSourceControl(); }
        this.descriptionParallel = res.descriptionParallel || 3;
        // Prima volta: si propongono i linguaggi rilevati che hanno un estrattore pronto.
        if (this.selected.size === 0) {
          this.detected.filter(d => d.availability === 'ready').forEach(d => this.selected.add(d.id));
        }
        this.updateEstimate();
        this.loading = false;
      },
      error: (err) => {
        this.errorMessage = err?.error?.error || err?.message || this.translate.instant('COMMON.ERROR');
        this.loading = false;
      }
    });
  }

  isSelected(id: string): boolean { return this.selected.has(id); }

  toggle(id: string, checked: boolean): void {
    if (checked) { this.selected.add(id); } else { this.selected.delete(id); }
    this.updateEstimate();
  }

  isReady(d: DetectedLanguage): boolean { return d.availability === 'ready'; }

  canDownload(d: DetectedLanguage): boolean { return !this.isReady(d) && (!!d.grammarId || !!d.compilerSizeMb); }
  /** Che cosa si sta scaricando per questa riga: la grammatica, o il compilatore del linguaggio. */
  downloadKey(d: DetectedLanguage): string { return d.grammarId || 'compiler:' + d.id; }

  /** Le definizioni di linguaggio del progetto che non si possono usare: si mostrano col motivo, non si ignorano. */
  public definitionProblems: LanguageDefinitionProblem[] = [];
  public languageNotices: string[] = [];

  /** «Importa linguaggio…» in corso; il pacchetto che c'è già e aspetta la conferma per essere sostituito; l'esito. */
  public importing = false;
  public pendingReplace: { sourcePath: string; message: string } | null = null;
  public importDone: string | null = null;
  /** L'id del linguaggio che si sta esportando (null = nessuno). */
  public exporting: string | null = null;

  /**
   * «Importa linguaggio…» (B6d): si sceglie, sul file system del servizio, la cartella di un pacchetto o uno .zip; il
   * backend lo legge tutto prima di copiarlo in `.mde-languages/<id>/`. Uno che c'è già si sostituisce solo dopo la
   * conferma qui sotto, con le due versioni.
   */
  importLanguage(from: 'folder' | 'zip'): void {
    const picker = new ShowFileMetadata();
    picker.title = this.translate.instant(from === 'folder' ? 'DEV_ENV.IMPORT_PICK_FOLDER' : 'DEV_ENV.IMPORT_PICK_ZIP');
    picker.typeOfSelection = from === 'folder' ? 'Folders' : 'FoldersAndFiles';
    picker.buttonText = this.translate.instant('DEV_ENV.IMPORT_BUTTON');
    picker.start = 'root';
    this.dialog.open(ShowFileSystemComponent, { width: '900px', height: '700px', panelClass: 'resizable-dialog-container', data: picker })
      .afterClosed().subscribe(result => {
        const path = typeof result?.data === 'string' ? result.data : null;
        if (path) { this.runImport(path, false); }
      });
  }

  /** «Esporta…» (10/11/2026): il pacchetto del progetto in uno zip, nella cartella scelta; lo zip si reimporta così com'è. */
  exportLanguage(d: DetectedLanguage): void {
    const picker = new ShowFileMetadata();
    picker.title = this.translate.instant('DEV_ENV.EXPORT_PICK_FOLDER', { name: d.displayName });
    picker.typeOfSelection = 'Folders';
    picker.buttonText = this.translate.instant('DEV_ENV.EXPORT_BUTTON');
    picker.start = 'root';
    this.dialog.open(ShowFileSystemComponent, { width: '900px', height: '700px', panelClass: 'resizable-dialog-container', data: picker })
      .afterClosed().subscribe(result => {
        const folder = typeof result?.data === 'string' ? result.data : null;
        if (!folder) { return; }
        this.exporting = d.id;
        this.errorMessage = '';
        this.importDone = null;
        this.codeGraph.exportLanguagePackage(this.data.projectRoot, d.id, folder).subscribe({
          next: (r: LanguagePackageExported) => {
            this.exporting = null;
            this.importDone = this.translate.instant(r.unchanged ? 'DEV_ENV.EXPORT_UNCHANGED' : 'DEV_ENV.EXPORT_DONE',
              { name: r.displayName, version: r.version, path: r.zipPath, files: r.files });
          },
          error: (err) => {
            this.exporting = null;
            this.errorMessage = err?.error?.error || err?.message || this.translate.instant('COMMON.ERROR');
          }
        });
      });
  }

  confirmReplace(): void {
    if (this.pendingReplace) { this.runImport(this.pendingReplace.sourcePath, true); }
  }

  cancelReplace(): void { this.pendingReplace = null; }

  private runImport(sourcePath: string, replace: boolean): void {
    this.importing = true;
    this.errorMessage = '';
    this.importDone = null;
    this.pendingReplace = null;
    this.codeGraph.importLanguagePackage(this.data.projectRoot, sourcePath, replace).subscribe({
      next: (r: LanguagePackageImported) => {
        this.importing = false;
        this.importDone = this.translate.instant(r.replaced ? 'DEV_ENV.IMPORT_REPLACED' : 'DEV_ENV.IMPORT_DONE',
          { name: r.displayName, version: r.version, folder: r.folder, skills: r.skills.length });
        this.loadLanguages();
      },
      error: (err) => {
        this.importing = false;
        if (err?.status === 409) {
          this.pendingReplace = { sourcePath, message: err?.error?.error || '' };
          return;
        }
        this.errorMessage = err?.error?.error || err?.message || this.translate.instant('COMMON.ERROR');
      }
    });
  }

  /** Scarica la grammatica (D8) o il compilatore C/C++ e rilegge i linguaggi: la riga passa a «pronto» e resta selezionabile. */
  download(d: DetectedLanguage): void {
    if (!this.canDownload(d) || this.downloading) { return; }
    this.downloading = this.downloadKey(d);
    this.errorMessage = '';
    (d.grammarId ? this.codeGraph.downloadGrammar(d.grammarId) : this.codeGraph.downloadCompiler()).subscribe({
      next: () => {
        this.downloading = null;
        this.selected.add(d.id);
        this.loadLanguages();
      },
      error: (err) => {
        this.downloading = null;
        this.errorMessage = err?.error?.error || err?.message || this.translate.instant('COMMON.ERROR');
      }
    });
  }

  get selectedList(): string[] { return Array.from(this.selected); }

  /**
   * «Descrivi tutto» o «Solo su richiesta» (punto 2b del 14/10/2026). Alla prima configurazione non c'è una scelta
   * preimpostata: la descrizione costa ore e quota del motore, la decide l'utente.
   */
  descriptionMode: 'all' | 'onDemand' | null = null;
  descriptionParallel = 3;
  /**
   * La stima per «descrivi tutto»: le DOMANDE all'LLM dell'anteprima (20-60 s l'una, N insieme). Dal basso (F12a) una
   * domanda non è più un file: in PlantUML 13.429 domande per 3.545 file, e la stima per file era 4 volte troppo bassa.
   * Prima della prima scansione le domande non si sanno: si mostrano i file e lo si dice. Calcolata al cambio, non in un getter.
   */
  estimate = { files: 0, questions: null as number | null, low: '', high: '' };

  private updateEstimate(): void {
    const files = this.detected.filter(d => this.selected.has(d.id)).reduce((n, d) => n + d.files, 0);
    const questions = this.preview ? this.preview.questions : null;
    const hours = (secondsPerQuestion: number) => (questions ?? 0) * secondsPerQuestion / 3600 / Math.max(1, this.descriptionParallel);
    const fmt = (h: number) => h < 1 ? `${Math.max(1, Math.round(h * 60))} min` : `${Math.round(h)} h`;
    this.estimate = { files, questions, low: fmt(hours(20)), high: fmt(hours(60)) };
  }

  get needsDescriptionChoice(): boolean { return this.hasReadySelection && this.descriptionMode == null; }

  get hasReadySelection(): boolean {
    return this.detected.some(d => this.selected.has(d.id) && this.isReady(d));
  }

  /** Salva la scelta e avvia l'analisi della cartella; il dialogo resta aperto a mostrare l'esito. */
  confirm(): void {
    if (this.saving || this.analyzing) { return; }
    this.saving = true;
    this.errorMessage = '';
    const languages = this.selectedList;
    this.codeGraph.saveLanguages(this.data.projectRoot, this.data.folderPath, languages, this.descriptionMode).subscribe({
      next: () => {
        this.saving = false;
        if (languages.length === 0) { this.dialogRef.close({ languages }); return; }
        // da qui la cartella ha i suoi linguaggi: tabella dei numeri e «Ricalcola» compaiono già dopo la prima analisi
        this.configured = true;
        this.analyzing = true;
        this.codeGraph.analyze(this.data.projectRoot, this.data.folderPath).subscribe({
          next: (res) => {
            this.analyzing = false;
            this.outcome = res.folder ?? null;
            if (this.outcome?.error) { this.errorMessage = this.outcome.error; } else { this.loadPreview(); this.loadOutdated(); this.loadSourceControl(); }
          },
          error: (err) => {
            this.analyzing = false;
            this.errorMessage = err?.error?.error || err?.message || this.translate.instant('COMMON.ERROR');
          }
        });
      },
      error: (err) => {
        this.saving = false;
        this.errorMessage = err?.error?.error || err?.message || this.translate.instant('COMMON.ERROR');
      }
    });
  }

  close(): void {
    this.dialogRef.close(this.outcome || this.selected.size > 0 ? { languages: this.selectedList, analysis: this.outcome ?? undefined } : undefined);
  }

  /** «TypeScript: 980 file, estrattore non ancora disponibile» — i file senza estrattore si dichiarano, non si saltano. */
  get withoutExtractor(): { language: string; files: number }[] {
    const map = this.outcome?.filesWithoutExtractor ?? {};
    return Object.keys(map).map(k => ({ language: this.detected.find(d => d.id === k)?.displayName ?? k, files: map[k] }));
  }
}
