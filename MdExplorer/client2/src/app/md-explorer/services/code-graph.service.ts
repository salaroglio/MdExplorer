import { Injectable } from '@angular/core';
import { HttpClient, HttpParams } from '@angular/common/http';
import { Observable } from 'rxjs';
import { LongJobService } from '../../services/long-job.service';

/** Un linguaggio rilevato nella cartella: quanti file e se l'estrattore è pronto (sprint «Il grafo del codice», D16). */
export interface DetectedLanguage {
  id: string;
  displayName: string;
  files: number;
  extractorKind: string;
  /** 'ready' oppure il motivo per cui oggi non si analizza. */
  availability: string;
  /** La grammatica tree-sitter da scaricare per renderlo pronto, se è questo il motivo. */
  grammarId?: string | null;
  grammarSizeKb?: number | null;
  /** C / C++: il compilatore è da scaricare e pesa circa tanti MB. */
  compilerSizeMb?: number | null;
  /** Linguaggio definito nel progetto: la cartella del suo pacchetto (`.mde-languages/<id>/`). */
  definitionPath?: string | null;
}

/** Una definizione di linguaggio del progetto che non si può usare: la finestra la mostra col motivo. */
/** Esito di «Importa linguaggio…»: il pacchetto copiato in `.mde-languages/<id>/` e le skill installate. */
/** «Analizza questo programma» (F3, 10/11/2026): un file della chiusura di un seme. */
export interface SeedClosureFile {
  path: string;
  depth: number;
  from: string | null;
  written: string | null;
  whole: boolean;
  lines: number;
  symbolCount: number;
  symbols: string[];
}

/** Un riferimento che la scoperta non ha seguito, una volta sola con quante volte compare. */
export interface SeedClosureMiss {
  kind: 'unresolved' | 'ambiguous' | 'pruned' | 'frontier' | 'dynamic';
  written: string | null;
  uses: number;
  from: string[];
  candidates: string[];
}

/** F4c: un metodo di interfaccia raggiunto e le classi che lo implementano; auto = seguita da sola (reason). */
export interface SeedImplementations {
  contract: string;
  candidates: string[];
  created: string[];
  followed: string[];
  auto: boolean;
  reason: 'unique' | 'created' | null;
}

export interface SeedPreview {
  seed: string;
  language: string;
  budgetReached: boolean;
  lines: number;
  /** I file oltre la profondità scelta (20/11/2026): con «Analizza» entrano fra le esclusioni del seme. */
  depthCut?: string[];
  files: SeedClosureFile[];
  misses: SeedClosureMiss[];
  implementations: SeedImplementations[];
}

export interface SeedAnalysis {
  seed: string;
  needsConfirmation: boolean;
  added: string[];
  removed: string[];
  budgetReached: boolean;
  outcome: { files: number; reparsed: number; scriptsRemoved: number; crossLinked: number; loaded: number | null; failed: number | null; firstError: string | null; warnings: string[] } | null;
}

/** F5: i programmi che MarkAgent propone di analizzare (code_analysis_propose). */
export interface SeedProposal { id: string; projectPath: string; seeds: string[]; reason: string; proposedBy: string; proposedAt: string; }

export interface SeedEntry { seed: string; pruned: string[]; included: string[]; language: string | null; files: number | null; confirmedAt: string | null; }

/** «Esporta linguaggio…» (10/11/2026): dove è finito lo zip; unchanged = c'era già, identico. */
export interface LanguagePackageExported {
  id: string;
  displayName: string;
  version: number;
  zipPath: string;
  files: number;
  unchanged: boolean;
}

export interface LanguagePackageImported {
  id: string;
  displayName: string;
  version: number;
  replaced: boolean;
  folder: string;
  skills: string[];
  hasPrompt: boolean;
  installed: string[];
}

export interface LanguageDefinitionProblem {
  id: string;
  definitionPath: string;
  message: string;
}

export interface CodeFolderLanguages {
  folder: string;
  isProgramFolder: boolean;
  selected: string[];
  detected: DetectedLanguage[];
  /** 'git' oppure 'hash' (cartella fuori da un repository). */
  scanMode: string;
  /** 'all' = la descrizione parte da sola dopo le scansioni; 'onDemand' = solo a richiesta (punto 2b del 14/10). */
  describe: 'all' | 'onDemand';
  /** Quante descrizioni insieme, dalle preferenze dell'utente. */
  descriptionParallel: number;
  /** Le definizioni in `.mde-languages/` che non si possono usare, col motivo. */
  definitionProblems?: LanguageDefinitionProblem[];
  /** Che cosa ha fatto MdExplorer leggendo i linguaggi (un file piatto spostato nel suo pacchetto). */
  languageNotices?: string[];
}

export interface CodeFolderAnalysisOutcome {
  folder: string;
  mode: string;
  reason: string;
  languages: string[];
  filesInPerimeter: number;
  candidates: number;
  reparsed: number;
  scriptsRemoved: number;
  filesWithoutExtractor: { [language: string]: number };
  warnings: string[];
  load?: { loaded: number; skipped: number; removed: number; failed: number; firstError?: string; sqlRelinked?: number; sqlRelinkedScripts?: string[] };
  error?: string;
}

/** La stima del peso di una cartella nel database: (MB del dataset del codice − preallocati) × triple della cartella / triple totali. */
export interface FolderWeight {
  folderTriples: number;
  totalTriples: number;
  datasetMb: number;
  /** Lo spazio che TDB2 riserva comunque (8 MB per file): non si ripartisce fra le cartelle. */
  preallocatedMb: number;
  share: number;
  estimatedMb: number;
  /** Quando è stato contato; null = mai (e gli altri campi mancano). */
  computedAt?: string | null;
}

/** Il modello di «Descrivi con Mark» (22/10/2026): l'harness è quello del progetto, il modello si sceglie a parte. */
export interface DescriptionModelInfo {
  /** 'claude' | 'copilot' | 'opencode' | 'none'. */
  engine: string;
  engineName: string;
  /** Il modello scelto per descrivere, null = il predefinito per descrivere (o quello del tab se il motore non ne ha). */
  model: string | null;
  /** Il predefinito per descrivere del motore: haiku (Claude Code), gpt-6-luna (Copilot), null (opencode). */
  defaultModel: string | null;
  tabModel: string | null;
}

/** Gli script AST scritti da un estrattore precedente (D25): il grafo di quei file è quello vecchio. */
export interface OutdatedScripts {
  count: number;
  /** Per linguaggio: da quale estrattore a quale, quanti file. */
  changes: { language: string; from: string; to: string; files: number }[];
  scripts: { folder: string; source: string; language: string; extractor?: string; version?: string; currentExtractor?: string; currentVersion?: string }[];
}

export interface CodeGraphStatus {
  scriptsFolderExists: boolean;
  scriptsOnDisk: number;
  scriptsLoaded: number;
  scriptsPending: number;
  files: number;
  symbols: number;
  externalSymbols: number;
  parameters: number;
  edges: number;
  describedSymbols: number;
}

/**
 * Il grafo del codice: parla SOLO col backend .NET (`/api/codegraph`), che a sua volta legge il DB dedicato.
 * `folderPath` può essere assoluto (il fullPath del nodo dell'albero) o relativo alla radice del progetto.
 */
/** La traccia di una descrizione del codice (punti 2c-2d del 14/10/2026). */
export interface DescriptionRun {
  programFolder: string;
  status: 'running' | 'done' | 'cancelled' | 'failed';
  engine: string;
  startedAt: string;
  updatedAt: string;
  fileIndex: number;
  fileTotal: number;
  currentFile?: string;
  filesDescribed: number;
  /** Le domande finite: il numero da mostrare (fileIndex è la prima non finita, per riprendere). Assente nelle tracce di prima del 22/10/2026. */
  questionsDone?: number;
  error?: string;
  /** Solo per un lavoro vivo: da quando e da quale file è partita questa sessione (per la stima del tempo). */
  sessionStartedAt?: string;
  sessionStartIndex?: number;
}

export interface BackgroundWork {
  descriptions: { state: 'running' | 'interrupted' | 'failed' | 'stopped'; run: DescriptionRun }[];
  scans: ScanProgress[];
  /** Com'è finita, di recente, la scansione di ogni cartella: per chi era scollegato quando è arrivato l'evento. */
  finished?: ScanFinished[];
}

export interface ScanFinished {
  folder: string;
  phase: 'done' | 'failed';
  files?: number;
  reparsed?: number;
  outdated?: number;
  error?: string;
  finishedAt: string;
}

/**
 * A che punto è la scansione di una cartella (13/11/2026): queued (aspetta un'altra analisi), scanning, reading/extracting
 * (per linguaggio), writing, su Fuseki removing/loading/relinking/externals/compacting, poi pageScripts/xmlCatalogs/rules/registrations/report; total 0 = la fase non si conta.
 */
/** L'esito di «Ricarica questa cartella da capo»: gli script e i MB del database nei tre momenti. */
export interface FolderReloadOutcome {
  folder: string;
  loaded: number;
  failed: number;
  firstError?: string;
  databaseMbBefore: number;
  databaseMbAfterReload: number;
  databaseMbAfterCompact: number;
  /** La compattazione è partita (database cresciuto oltre la soglia). */
  compacted?: boolean;
}

/** L'esito di una ricarica del grafo dagli script. */
export interface ScriptsLoadOutcome {
  /** «Annulla» premuto: gli altri numeri non ci sono. */
  cancelled?: boolean;
  scriptsFolderMissing: boolean;
  loaded: number;
  skipped: number;
  removed: number;
  failed: number;
  firstError?: string;
}

export interface ScanProgress {
  folder: string;
  /** Non un'analisi: la ricarica del grafo dagli script già scritti, per tutto il progetto. */
  reload?: boolean;
  /** La sola compattazione del database, chiesta con «Compatta adesso». */
  compact?: boolean;
  startedAt: string;
  phase?: 'queued' | 'scanning' | 'reading' | 'extracting' | 'writing' | 'removing' | 'removing-project' | 'loading' | 'relinking' | 'externals' | 'compacting'
    | 'pageScripts' | 'xmlCatalogs' | 'rules' | 'registrations' | 'report';
  language?: string;
  done?: number;
  total?: number;
  phaseStartedAt?: string;
  /** La frase del passo scritta dal pacchetto (messages.yml), già nella lingua dell'interfaccia; assente = il testo di MdExplorer. */
  label?: string;
}

/** Quanto occupa il database del grafo (Fuseki, unico per tutti i progetti): per dataset, con le generazioni TDB2. */
export interface GraphStorage {
  dataDirectory: string;
  totalMb: number;
  datasets: GraphDatasetStorage[];
}

export interface GraphDatasetStorage {
  name: string;
  generations: string[];
  databaseMb: number;
  textIndexMb: number;
  /** Ogni generazione col suo peso: l'ultima è quella in uso. */
  generationDetails: { name: string; mb: number }[];
  /** La generazione dell'ultima compattazione riuscita, quanto pesava appena compattata e quando; null se non segnata. */
  compactedGeneration: string | null;
  compactedMb: number | null;
  compactedAt: string | null;
}

/** «Salute del database Fuseki»: chi lo occupa, quanto pesa una tripla, se gli script del progetto combaciano col grafo. */
export interface DatabaseHealth {
  totalTriples: number;
  otherTriples: number;
  dataMb: number;
  bytesPerTriple: number | null;
  projects: { hash: string; name: string | null; path: string | null; known: boolean; folderExists: boolean; current: boolean; triples: number; share: number; estimatedMb: number }[];
  alignment: { onDisk: number; inGraph: number; missingInGraph: number; notOnDisk: number; dataWithoutState: number };
}

/** L'anteprima di un giro di descrizioni (F12b), come la calcola il backend (CodeDocPreview). */
export interface DescribePreview {
  folder: string;
  /** Quando i numeri sono stati calcolati; null = mai. */
  computedAt?: string | null;
  /** I file del grafo della cartella sono cambiati dopo il calcolo. */
  stale?: boolean;
  questions: number;
  levels: number;
  missing: number;
  signatureChanged: number;
  bodyChanged: number;
  /** Descrizioni incomplete (manca il significato di un parametro o del valore restituito): si rifanno. */
  incomplete: number;
  reviewContext: number;
  reviewPrompt: number;
  reviewNoFingerprint: number;
  /** Le descrizioni a posto che «Rivedi» trascina con sé: chiamano o contengono un simbolo riscritto, a salire. */
  cascade: number;
  /** Quanti a cascata per livello: [0] = livello 1 (tocca un riscritto). */
  cascadeByLevel: number[];
  fresh: number;
  trivial: number;
  bodyUnknown: number;
  /** I file con qualcosa da chiedere all'LLM in questo giro. */
  files: number;
  /** I file della cartella analizzati (con uno script AST). */
  analyzedFiles: number;
  /** Il peso su disco degli script del grafo della cartella (.mde-code). */
  scriptsBytes: number;
  /** I collegamenti delle regole con una domanda «describe» da descrivere in questo giro (punti file:riga). */
  links: number;
}

/** Il gestore di sorgenti di una cartella (git o SVN, rilevato da solo), come lo dà il backend (SourceControlInfo). */
export interface SourceControlInfo {
  kind: 'git' | 'svn' | 'none' | 'unknown';
  revision: string | null;
  /** L'ultimo commit (git) o l'ultima revisione cambiata (SVN) della CARTELLA: dice se i sorgenti sono cambiati. */
  folderRevision: string | null;
  branch: string | null;
  localChanges: number;
  note: string | null;
}

/** La riga «Sorgenti»: lo stato dei sorgenti all'ultima scansione e adesso (CodeSourceControlView). */
export interface SourceControlView {
  folder: string;
  scannedAt: string | null;
  scanned: SourceControlInfo | null;
  now: SourceControlInfo;
}

/** Regole di arricchimento del grafo (D42): una cartella in cui la regola trova chiamate, per scegliere la portata. */
export interface CodeRuleContext { prefix: string; depth: number; callSites: number; resolved: number; }

export interface CodeRuleSiteResult {
  site: { callerId: string; callee: string; path: string; line: number; receiver?: string | null; arguments: { [position: string]: string } };
  value: string;
  ownerKey?: string | null;
  memberName?: string | null;
  miss?: string | null;
  targets: { ownerQualifiedName: string; memberId: string; memberName: string; memberQualifiedName?: string | null }[];
}

/** La prova a secco di una regola: i numeri, gli esempi e il verdetto di MdExplorer. */
export interface CodeRulePreview {
  ruleId: string;
  callSites: number;
  notLiteral: number;
  excluded: number;
  resolved: number;
  unresolved: number;
  outOfScope: number;
  /** Regole di registrazione: punti letti bene ma con un capo fuori dal grafo (una classe di libreria); non pesano sulla quota. */
  outsideGraph?: number;
  resolvedShare: number;
  contexts: CodeRuleContext[];
  missCounts: { [reason: string]: number };
  accepted: boolean;
  rejectReasons: string[];
  edgeCount: number;
  sample: CodeRuleSiteResult[];
  missExamples: CodeRuleSiteResult[];
}

export interface CodeRuleAnalysis { title: string; description?: string | null; problem?: string | null; proposedBy?: string | null; proposedAt?: string | null; status: string; }

export interface CodeEnrichmentRule { id: string; description: string; kind?: 'dispatch' | 'registration'; describe?: string | null; scope?: string[]; writtenBy?: string | null; writtenAt?: string | null; [key: string]: any; }

/** Una regola proposta da MarkAgent che aspetta il «Sì» nel wizard «Migliora il grafo». */
export interface CodeRuleProposal {
  id: string;
  projectPath: string;
  rule: CodeEnrichmentRule;
  problem: string;
  sampleChecks: { path: string; line: number; ok: boolean; note?: string | null }[];
  furtherAnalyses: CodeRuleAnalysis[];
  preview: CodeRulePreview;
  proposedBy: string;
  proposedAt: string;
}

/** La prova a secco di un linguaggio scritto da MarkAgent (D42 passo 2): di solito il dialetto delle pagine a direttive. */
export interface CodeLanguagePreview {
  languageId: string;
  displayName: string;
  kind: 'pages' | 'lines';
  version: number;
  extensions: string[];
  replacesVersion?: number | null;
  folders: { folder: string; files: number }[];
  files: number;
  filesRead: number;
  truncated: boolean;
  symbolsByKind: { [kind: string]: number };
  edgesByRelation: { [relation: string]: number };
  externalTargets: number;
  pages?: {
    controls: number; guardedControls: number; functions: number; callSites: number;
    includes: number; includesResolved: number; dynamicIncludes: number;
    unresolvedIncludes: { [target: string]: number };
    words: { [word: string]: number };
    unknownWords: { [word: string]: number };
    unknownWordExamples: { [word: string]: string };
    placeholders: number;
  } | null;
  warningCount: number;
  filesWithWarnings: number;
  warnings: string[];
  sample: { path: string; facts: string[] }[];
  notes: string[];
  accepted: boolean;
  rejectReasons: string[];
}

/** Un linguaggio proposto da MarkAgent che aspetta il «Sì» nel wizard. */
export interface CodeLanguageProposal {
  id: string;
  projectPath: string;
  definition: string;
  problem: string;
  sampleChecks: { path: string; ok: boolean; note?: string | null }[];
  furtherAnalyses: CodeRuleAnalysis[];
  preview: CodeLanguagePreview;
  proposedBy: string;
  proposedAt: string;
}

@Injectable({ providedIn: 'root' })
export class CodeGraphService {
  // ---- linguaggi scritti da MarkAgent (D42 passo 2)

  languageProposals(projectPath: string): Observable<CodeLanguageProposal[]> {
    return this.http.get<CodeLanguageProposal[]>('../api/codegraph/languages/proposals', { params: new HttpParams().set('projectPath', projectPath) });
  }

  applyLanguageProposal(projectPath: string, proposalId: string): Observable<{ languageId: string; preview: CodeLanguagePreview }> {
    return this.http.post<{ languageId: string; preview: CodeLanguagePreview }>('../api/codegraph/languages/proposals/apply', { projectPath, proposalId });
  }

  discardLanguageProposal(projectPath: string, proposalId: string): Observable<{ removed: boolean }> {
    return this.http.post<{ removed: boolean }>('../api/codegraph/languages/proposals/discard', { projectPath, proposalId });
  }

  undoLanguage(projectPath: string, languageId: string): Observable<{ undone: boolean }> {
    return this.http.post<{ undone: boolean }>('../api/codegraph/languages/undo', { projectPath, languageId });
  }

  // ---- regole di arricchimento (D42)

  ruleProposals(projectPath: string): Observable<CodeRuleProposal[]> {
    return this.http.get<CodeRuleProposal[]>('../api/codegraph/rules/proposals', { params: new HttpParams().set('projectPath', projectPath) });
  }

  previewRuleProposal(projectPath: string, proposalId: string, scope: string[]): Observable<CodeRulePreview> {
    return this.http.post<CodeRulePreview>('../api/codegraph/rules/proposals/preview', { projectPath, proposalId, scope });
  }

  applyRuleProposal(projectPath: string, proposalId: string, scope: string[]): Observable<{ ruleId: string; preview: CodeRulePreview }> {
    return this.http.post<{ ruleId: string; preview: CodeRulePreview }>('../api/codegraph/rules/proposals/apply', { projectPath, proposalId, scope });
  }

  discardRuleProposal(projectPath: string, proposalId: string): Observable<{ removed: boolean }> {
    return this.http.post<{ removed: boolean }>('../api/codegraph/rules/proposals/discard', { projectPath, proposalId });
  }

  rules(projectPath: string): Observable<{ rules: CodeEnrichmentRule[]; analyses: CodeRuleAnalysis[] }> {
    return this.http.get<{ rules: CodeEnrichmentRule[]; analyses: CodeRuleAnalysis[] }>('../api/codegraph/rules', { params: new HttpParams().set('projectPath', projectPath) });
  }

  removeRule(projectPath: string, ruleId: string): Observable<{ removed: boolean }> {
    return this.http.post<{ removed: boolean }>('../api/codegraph/rules/remove', { projectPath, ruleId });
  }

  constructor(private http: HttpClient, private jobs: LongJobService) { }

  getLanguages(projectPath: string, folderPath: string): Observable<CodeFolderLanguages> {
    const params = new HttpParams().set('projectPath', projectPath).set('folderPath', folderPath);
    return this.http.get<CodeFolderLanguages>('../api/codegraph/languages', { params });
  }

  saveLanguages(projectPath: string, folderPath: string, languages: string[], describe?: 'all' | 'onDemand' | null): Observable<any> {
    return this.http.post('../api/codegraph/languages', { projectPath, folderPath, languages, describe: describe ?? null });
  }

  analyze(projectPath: string, folderPath?: string): Observable<{ folder?: CodeFolderAnalysisOutcome; folders?: CodeFolderAnalysisOutcome[] }> {
    return this.jobs.run<any>('../api/codegraph/analyze', { projectPath, folderPath });
  }

  /** «Ricarica il grafo dai file»: carica in Fuseki gli script già scritti, senza leggere i sorgenti. */
  generate(projectPath: string): Observable<ScriptsLoadOutcome> {
    return this.jobs.run<ScriptsLoadOutcome>('../api/codegraph/generate', { projectPath });
  }

  /** «Annulla» sulla ricarica del database del grafo dai file. */
  cancelGenerate(projectPath: string): Observable<{ cancelling: boolean }> {
    return this.http.post<{ cancelling: boolean }>('../api/codegraph/generate/cancel', { projectPath });
  }

  describe(projectPath: string, folderPath: string, connectionId: string, force = false, review = false): Observable<any> {
    return this.http.post('../api/codegraph/describe', { projectPath, folderPath, connectionId, force, review });
  }

  /** «Ricarica questa cartella da capo»: una cartella program tolta dal grafo e ricaricata dai suoi script, poi compattato. */
  reloadFolder(projectPath: string, folderPath: string): Observable<FolderReloadOutcome> {
    return this.jobs.run<FolderReloadOutcome>('../api/codegraph/reload-folder', { projectPath, folderPath });
  }

  /** «Compatta adesso»: compatta il database Fuseki del grafo (di tutti i progetti); risponde con i MB prima e dopo. */
  compactDatabase(projectPath: string): Observable<{ databaseMbBefore: number; databaseMbAfter: number }> {
    return this.jobs.run<{ databaseMbBefore: number; databaseMbAfter: number }>('../api/codegraph/compact', { projectPath });
  }

  /** «Elimina» su un progetto non più noto: toglie dal database i grafi di quell'hash e compatta; risponde con i MB prima e dopo. */
  removeUnknownProject(projectPath: string, hash: string): Observable<{ databaseMbBefore: number; databaseMbAfter: number }> {
    return this.jobs.run<{ databaseMbBefore: number; databaseMbAfter: number }>('../api/codegraph/remove-unknown-project', { projectPath, hash });
  }

  /** «Salute del database Fuseki»: legge tutto il database, si chiede con «Controlla». */
  databaseHealth(projectPath: string): Observable<DatabaseHealth> {
    return this.http.get<DatabaseHealth>('../api/codegraph/database-health', { params: { projectPath } });
  }

  /** Quanto occupa il database del grafo su disco (non avvia Fuseki). */
  storage(): Observable<GraphStorage> {
    return this.http.get<GraphStorage>('../api/codegraph/storage');
  }

  /** Quanto della cartella sta nel database del grafo, stimato dalle triple (22/10/2026). */
  folderWeight(projectPath: string, folderPath: string, connectionId = '', cached = false): Observable<FolderWeight> {
    const params: { [k: string]: string } = { projectPath, folderPath };
    // cached: l'ultimo conteggio con la sua data, senza contare (03/12/2026)
    if (cached) { params['cached'] = 'true'; }
    if (connectionId) { params['connectionId'] = connectionId; }
    return this.http.get<FolderWeight>('../api/codegraph/folder-weight', { params });
  }

  /** Il motore del progetto e il modello di «Descrivi con Mark» (null = come il tab MarkAgent), con quello del tab. */
  descriptionModel(projectPath: string): Observable<DescriptionModelInfo> {
    return this.http.get<DescriptionModelInfo>('../api/codegraph/description-model', { params: { projectPath } });
  }

  /** Salva il modello di «Descrivi con Mark» per il motore in vigore; null = come il tab MarkAgent. */
  saveDescriptionModel(projectPath: string, model: string | null): Observable<{ model: string | null }> {
    return this.http.post<{ model: string | null }>('../api/codegraph/description-model', { projectPath, model });
  }

  /** Gli script della cartella scritti da un estrattore precedente (D25); `folder` relativa alla radice del progetto o «@alias». */
  sourceControl(projectPath: string, folderPath: string): Observable<SourceControlView> {
    return this.http.get<SourceControlView>('../api/codegraph/source-control', { params: { projectPath, folderPath } });
  }

  outdated(projectPath: string, folder: string): Observable<OutdatedScripts> {
    return this.http.get<OutdatedScripts>('../api/codegraph/outdated', { params: { projectPath, folder } });
  }

  /** «Aggiorna la struttura»: riestrae solo i file dell'estrattore precedente. */
  upgradeOutdated(projectPath: string, folder: string): Observable<{ reparsed: number }> {
    return this.jobs.run<{ reparsed: number }>('../api/codegraph/outdated/upgrade', { projectPath, folder });
  }

  /** L'anteprima di «Descrivi con Mark» (F12b): da descrivere, da rivedere e perché. Non scrive niente. */
  describePreview(projectPath: string, folderPath: string, cached = true, connectionId = ''): Observable<DescribePreview> {
    // cached (03/12/2026): i numeri dell'ultima volta con la data; senza, il servizio rilegge tutti i file del grafo della cartella
    const params: { [k: string]: string } = { projectPath, folderPath };
    if (cached) { params['cached'] = 'true'; }
    if (connectionId) { params['connectionId'] = connectionId; }
    return this.http.get<DescribePreview>('../api/codegraph/describe/preview', { params });
  }

  /** Il pannello dei lavori in sfondo: descrizioni in corso o da riprendere, scansioni in corso (punto 2d). */
  background(projectPath: string): Observable<BackgroundWork> {
    return this.http.get<BackgroundWork>('../api/codegraph/background', { params: new HttpParams().set('projectPath', projectPath) });
  }

  /** «Ferma» una descrizione in corso, da qualunque finestra: la traccia resta, da riprendere. */
  stopDescribe(projectPath: string, folder: string): Observable<any> {
    return this.http.post('../api/codegraph/describe/stop', { projectPath, folder });
  }

  /** «Riprendi»: riparte dal file a cui era arrivata. */
  resumeDescribe(projectPath: string, folder: string, connectionId: string): Observable<any> {
    return this.http.post('../api/codegraph/describe/resume', { projectPath, folder, connectionId });
  }

  /** «Lascia stare»: la traccia si toglie. */
  dismissDescribe(projectPath: string, folder: string): Observable<any> {
    return this.http.post('../api/codegraph/describe/dismiss', { projectPath, folder });
  }

  cancelDescribe(connectionId: string): Observable<any> {
    return this.http.post('../api/codegraph/describe/cancel', { connectionId });
  }

  /** Importa un pacchetto di linguaggio da una cartella o da uno .zip; 409 = c'è già (`existingVersion`, `importedVersion`): si rimanda con `replace`. */
  importLanguagePackage(projectPath: string, sourcePath: string, replace: boolean): Observable<LanguagePackageImported> {
    return this.http.post<LanguagePackageImported>('../api/codegraph/language-packages/import', { projectPath, sourcePath, replace });
  }

  /** F3: la chiusura di un file, senza scrivere niente. */
  previewSeed(projectPath: string, seed: string, pruned: string[], included: string[] = [], connectionId: string | null = null,
    maxDepth: number | null = null): Observable<SeedPreview> {
    return this.http.post<SeedPreview>('../api/codegraph/seeds/preview', { projectPath, seed, pruned, included, connectionId, maxDepth });
  }

  /** F3: salva il seme con le sue potature e analizza i soli file della chiusura (confirm = accetta la differenza). */
  applySeed(projectPath: string, seed: string, pruned: string[], confirm: boolean, included: string[] = []): Observable<SeedAnalysis> {
    return this.jobs.run<SeedAnalysis>('../api/codegraph/seeds/apply', { projectPath, seed, pruned, confirm, included });
  }

  analyzeSeed(projectPath: string, seed: string, confirm: boolean): Observable<SeedAnalysis> {
    return this.jobs.run<SeedAnalysis>('../api/codegraph/seeds/analyze', { projectPath, seed, confirm });
  }

  removeSeed(projectPath: string, seed: string): Observable<SeedAnalysis> {
    return this.jobs.run<SeedAnalysis>('../api/codegraph/seeds/remove', { projectPath, seed });
  }

  seedProposals(projectPath: string): Observable<SeedProposal[]> {
    return this.http.get<SeedProposal[]>('../api/codegraph/seeds/proposals', { params: { projectPath } });
  }

  seedProposalDone(projectPath: string, seed: string): Observable<{ removed: boolean }> {
    return this.http.post<{ removed: boolean }>('../api/codegraph/seeds/proposals/done', { projectPath, seed });
  }

  listSeeds(projectPath: string): Observable<SeedEntry[]> {
    return this.http.get<SeedEntry[]>('../api/codegraph/seeds', { params: { projectPath } });
  }

  exportLanguagePackage(projectPath: string, id: string, destinationFolder: string): Observable<LanguagePackageExported> {
    return this.http.post<LanguagePackageExported>('../api/codegraph/language-packages/export', { projectPath, id, destinationFolder });
  }

  /** Scarica il compilatore C/C++ (Clang) da mdexplorer.net: può durare minuti. */
  downloadCompiler(): Observable<any> {
    return this.http.post('../api/codegraph/compiler/download', {});
  }

  downloadGrammar(grammarId: string): Observable<any> {
    return this.http.post('../api/codegraph/grammars/download', { grammarId });
  }

  status(projectPath: string): Observable<CodeGraphStatus> {
    const params = new HttpParams().set('projectPath', projectPath);
    return this.http.get<CodeGraphStatus>('../api/codegraph/status', { params });
  }
}
