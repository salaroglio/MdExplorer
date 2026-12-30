import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable } from '@angular/core';
import { Observable } from 'rxjs';

/** Il testo di «già in carico a …» da un 409 del primo disponibile; null se l'errore è un altro. */
export function takenMessage(err: any, translate: { instant(key: string, params?: object): string }): string | null {
  const taken = err?.error?.taken;
  if (!taken) return null;
  return translate.instant(taken.at ? 'AGENT_MAIL.TAKEN_BY_AT' : 'AGENT_MAIL.TAKEN_BY', {
    who: taken.name || taken.by,
    at: taken.at ? new Date(taken.at).toLocaleTimeString([], { hour: '2-digit', minute: '2-digit' }) : '',
  });
}

/** Un messaggio della inbox dell'umano (agente→user), §13 Fase 4a. */
export interface MailboxMessage {
  id: string;
  conversationId: string;
  fromAgent: string;
  projectPath: string;
  body: string;
  bodyPreview: string;
  /** I KB, solo se il messaggio è molto lungo: è comunque intero. */
  longKb?: number | null;
  topics: string[];
  createdAt: string;
  readAt: string | null;
  read: boolean;
  /** Archiviato: fuori dall'elenco della posta, ma non cancellato. */
  archived?: boolean;
  /** Il turno di lavoro dell'agente che l'ha scritto: lega il messaggio alla richiesta di approvazione dello stesso turno. */
  runId?: string | null;
  /** Le risposte che l'agente propone: i pulsanti sotto il messaggio. */
  replies?: MailReply[];
  /** La scheda dell'agente dichiara le sue risposte: se il messaggio non ne propone, l'agente non chiede niente. */
  declaresReplies?: boolean;
  /** L'artefatto del turno che ha scritto il messaggio: 'pending' = da decidere, 'rejected' = rifiutato; in entrambi i casi non si risponde. */
  artifact?: string | null;
  /** I lavori che il turno di questo messaggio ha chiesto ad altri agenti, con il loro stato: per chi li aspetta. */
  awaited?: AwaitedWork[];
  /** A un messaggio con pulsanti la persona ha già risposto (pulsante del workflow, o una risposta scritta dopo). */
  answered?: boolean;
  /** «Tocca a te»: il passo di una persona nel workflow. I pulsanti sono i suoi esiti e chiudono il passo. */
  personStep?: boolean;
  /** Un agente lanciato a mano che ha finito senza consegnare file: da fare finché non si apre. */
  nothingDelivered?: boolean;
  /** Il suo lancio, se si può entrare nella sua copia e rieseguirlo. */
  launchRun?: string | null;
  /** Un lavoro andato male (in errore, non pubblicato, senza file): la riga è rossa. */
  failed?: boolean;
  /** «Rifai o tieni?» (D17): un passo già fatto dipende da un passo rifatto dopo un ritorno. */
  recheck?: boolean;
  /** D20: il giro del passo. */
  workflowRound?: string;
  /** D20: il passo si chiude dalla copia del giro. */
  roundCopy?: boolean;
}

/** Un lavoro chiesto a un altro agente, visto da chi lo aspetta. */
/**
 * Un incarico che il workflow dice di far avviare al responsabile dell'agente (start: ask-owner): aspetta nella posta
 * che la persona lo avvii dalla schermata di lancio, o lo rifiuti con un motivo.
 */
export interface ToStartAssignment {
  id: string;
  conversationId: string;
  /** Il giro dell'incarico: prima di avviare si guarda la sua copia, se ne ha una (D20). */
  workflowRound?: string | null;
  fromAgent: string;
  toAgent: string;
  body: string;
  /** Perché il passo si rifà (un rifiuto, o la nota di un ritorno a un passo precedente): l'agente la riceve partendo. */
  reworkNote?: string | null;
  createdAt: string;
  runId?: string | null;
  /** Il passo del workflow, con il suo titolo («Scheda tecnica»). */
  step?: string | null;
  agentFilePath?: string | null;
  /** A chi lo si può passare: chi risponde dello stesso agente con te (un team). */
  passTo?: TeamMember[];
  /** Il primo disponibile (17/12/2026): a chi è aperto lo step, me compreso; vuoto se ne risponde uno solo. */
  openTo?: TeamMember[];
  /** Gli entry point del passo: i valori che il responsabile dà avviandolo (01/12/2026). */
  entries?: { id: string; label: string; required: boolean; value?: string | null }[];
  /** La scelta del responsabile: i passi di questo agente partono da soli. */
  autoStart?: boolean;
  /** La scheda del passo per chi ne risponde (11/12/2026); null se l'incarico non è di un giro o non si ricompone. */
  sheet?: StepSheet | null;
}

export interface StepSheetNeighbour { step: string; label: string; who: string; person: boolean; input?: string | null; }
export interface StepSheetPerson { name?: string | null; email: string; me?: boolean; }
export interface StepSheetInput {
  id: string; description?: string | null; kind: 'entry' | 'files' | 'text'; value?: string | null; required: boolean; ask?: string | null;
  variables: { name: string; origin: 'launch' | 'button' | 'step'; step?: string | null; stepLabel?: string | null; button?: string | null }[];
  files: { path: string; step: string; stepLabel: string; output: string; commit?: string | null }[];
}
/** Un passo diviso per la persona: chi passa il lavoro, che cosa riceve l'agente e da dove, che cosa consegna e a chi. */
export interface StepSheet {
  step: string; label: string; agent: string;
  from: StepSheetNeighbour[]; button?: string | null; pressedBy?: StepSheetPerson | null; anyOfFrom: boolean;
  inputs: StepSheetInput[];
  job?: string | null; brief?: string | null;
  deliveries: { id: string; path: string; action: string; note?: string | null; usedBy: StepSheetNeighbour[] }[];
  values: { id: string; description?: string | null; variable?: string | null; usedBy: StepSheetNeighbour[] }[];
  reads: { path: string; section?: string | null; note?: string | null }[];
  approval?: { role?: string | null; byWorkflow: boolean; people: StepSheetPerson[] } | null;
  blocked?: string | null;
}

/** Una richiesta di modifica fra due passi di un workflow: chi chiede, che cosa, a chi tocca farla. */
export interface WorkflowChangeRequest {
  id: string; workflow?: string | null; workflowTitle?: string | null; round?: string | null;
  step: string; stepLabel: string; other: string; otherLabel: string; otherAgent?: string | null;
  /** before: a chi chiede manca qualcosa da chi viene prima; after: chi chiede deve dare di più a chi viene dopo. */
  direction: 'before' | 'after';
  what: string; why?: string | null; by: string; byName: string; at: string;
  status: 'pending' | 'done' | 'declined'; decidedBy?: string | null; decidedAt?: string | null; note?: string | null; seen: boolean;
  owners: { name?: string | null; email: string; role?: string | null }[];
  mine: boolean; askedByMe: boolean;
}

/** Un parametro di un agente in un passo, con il suo legame: da dove riceve il valore. */
export interface WorkflowSettingsParameter {
  id: string;
  description?: string | null;
  /** name (per nome), variable, text, from, ask-required, ask-optional, none. */
  kind: string;
  value?: string | null;
  label?: string | null;
}

export interface WorkflowSettingsStep {
  id: string;
  label: string;
  agent?: string | null;
  person?: string | null;
  first: boolean;
  problem?: string | null;
  parameters: WorkflowSettingsParameter[];
  /** Le uscite dei passi prima, come «passo.uscita». */
  outputs: string[];
  /** I pulsanti dello step che possono portare un valore: esiti di una persona, risposte della scheda di un agente. */
  buttons?: string[];
}

/** Un workflow nelle sue impostazioni: variabili, passi con i legami, e ciò che il controllo dice. */
/** Un punto del workflow in cui una variabile è usata o nasce: ciò che toglierla o rinominarla tocca. */
export interface WorkflowVariableUse {
  step: string;
  stepLabel: string;
  agent?: string | null;
  /** parameter, input, task, brief, outcome, computed, reply. */
  kind: string;
  detail?: string | null;
  card?: string | null;
}

export interface WorkflowSettingsVariable {
  name: string; description?: string | null; from?: string | null; initial: boolean;
  type?: string; typeDeclared?: boolean; typeConflict?: boolean; default?: string | null;
  uses?: WorkflowVariableUse[];
}

/** La prova dei giri possibili di un workflow; `checked` falso = non fatta, e `reason` dice perché. */
export interface WorkflowRounds {
  checked: boolean;
  reason?: string | null;
  issues: { severity: string; path?: string; message: string; fix?: string }[];
}

/** Lean su questo computer. */
export interface WorkflowRoundTool { installed: boolean; missing?: string | null; version: string; removable: boolean; approxDownloadMb: number; }

export interface WorkflowSettingsView {
  document: string;
  jsonPath: string;
  title?: string | null;
  version: number;
  valid: boolean;
  variables: WorkflowSettingsVariable[];
  steps: WorkflowSettingsStep[];
  /** Le schede degli agenti degli step che il controllo segnala. */
  cardsToHarmonize?: string[];
  /** Il nome del ramo dei giri: la parte fissa `workflow/<workflow>/`, i pezzi dell'ultima parte, le variabili che lo possono diventare. */
  branchBase?: string;
  branchPieces?: string[];
  branchChoices?: string[];
  issues: { severity: string; path?: string | null; message: string; fix?: string | null }[];
}

/** Un workflow che si può avviare, con le sue variabili iniziali. */
export interface StartableWorkflow {
  document: string;
  title: string;
  description?: string | null;
  firstSteps: string[];
  /** I ruoli che lo avviano (`launch.by`); vuoto: chiunque. */
  launchBy?: string[];
  /** Chi guarda lo può avviare; `launchNote` dice perché no. */
  canLaunch?: boolean;
  launchNote?: string | null;
  /** `type`: text, file, dir, files (più documenti, in ordine). */
  variables: { name: string; description?: string | null; type?: string; default?: string | null }[];
  /** La parte fissa del nome del ramo del giro: `workflow/<workflow>/`. */
  branchBase?: string;
  /** I pezzi dell'ultima parte del nome del ramo (`"branch": { "from": [ … ] }`): variabili e `@date`; vuoto: la data. */
  branchPieces?: string[];
  /** Gli step che partono con l'avvio e hanno più responsabili: a chi vanno (17/12/2026). */
  choices?: { step: string; label: string; agent: string; owners: TeamMember[] }[];
}

/** Una persona che risponde di un agente. */
export interface TeamMember {
  name?: string | null;
  email: string;
}

/** Un passo che un pulsante fa partire, e chi ne può rispondere: con un team, chi preme sceglie. */
export interface ReplyTarget {
  step: string;
  label: string;
  agent: string | null;
  /** Il passo di una persona: il suo ruolo. */
  person?: string | null;
  needsChoice: boolean;
  owners: TeamMember[];
}

export interface AwaitedWork {
  messageId: string;
  agent: string;
  /**
   * tostart = aspetta che il responsabile lo avvii · declined = il responsabile non l'ha avviato · working = sta lavorando ·
   * approval = artefatto in approvazione · approved · rejected = rifiutato, fermo · reworking · done = concluso senza artefatto · failed
   */
  state: 'waiting' | 'tostart' | 'asked' | 'declined' | 'working' | 'approval' | 'approved' | 'rejected' | 'reworking' | 'done' | 'failed';
  /** Il motivo del rifiuto, quando c'è. */
  note?: string | null;
  /** Un passo di un giro del workflow: il suo titolo e chi ne risponde (waiting = aspetta i passi prima di lui). */
  label?: string | null;
  owner?: string | null;
  /** Il turno che ha consegnato il passo non ti ha scritto: il messaggio non arriverà. */
  silent?: boolean;
  /** Il passo di una persona: il suo ruolo (asked = tocca a lei). */
  person?: string | null;
  /** L'id del passo nel workflow (nei passi di un giro). */
  step?: string;
  /** Il passo è di chi non risponde più dell'agente e tu, che ne rispondi, puoi prenderlo («Prendo io»). */
  canTake?: boolean;
  /** Lo step è fermo (non riuscito o non avviato) e si può far ripartire. */
  canRestart?: boolean;
  /** Lo step lavora, ma l'agente ha una sessione d'intervento aperta da questa data: non parte finché non si esce dalla copia. */
  heldSince?: string | null;
}

/** Un giro del workflow, visto dalla posta: una voce con i suoi passi e i turni dei suoi messaggi. */
export interface MailRound {
  id: string;
  /** Il titolo del workflow («Gara»). */
  title: string;
  /** I valori del giro (il bando). */
  values: string[];
  /** I valori del giro col loro nome, nell'ordine delle variabili del workflow. */
  namedValues?: { name: string; value: string }[];
  startedAt: string;
  startedBy?: string | null;
  lastActivityAt: string;
  finished: boolean;
  /** Non concluso ma fermo: nessun passo va più avanti senza far ripartire uno rifiutato. Si archivia come un concluso. */
  stopped?: boolean;
  /** Annullato da chi l'ha lanciato: niente del giro riparte, si archivia (30/11/2026). */
  cancelled?: boolean;
  cancelledBy?: string | null;
  cancelNote?: string | null;
  /** Puoi annullarlo tu: l'hai lanciato, e non è concluso. */
  canCancel?: boolean;
  /** Giro aperto che chi guarda non può annullare: chi può. */
  whyNotCancel?: string;
  /** Il ramo in cui entra il lavoro del giro. */
  branch?: string | null;
  /** Il ramo di partenza, solo se il giro ha un ramo suo. */
  baseBranch?: string | null;
  /** Il giro lavora in un ramo suo (la spunta all'avvio). */
  ownBranch?: boolean;
  /** Come è finito il ramo del giro: 'fuso' o 'ramo-di-progetto'; null finché non è finito. */
  endedHow?: string | null;
  /** Il ramo in cui è stato fuso, o il nome del ramo di progetto. */
  endedBranch?: string | null;
  /** Archiviato: per tutto il progetto, o (segni di prima del 22/12/2026) solo su questo computer. */
  archived?: boolean;
  /** Chi l'ha archiviato per tutti, e quando. */
  archivedBy?: string | null;
  archivedAt?: string | null;
  /** Giro chiuso che chi guarda non può archiviare: chi può. */
  whyNotArchive?: string | null;
  /** Chiuso e non ancora archiviato per tutti: lo prende «Archivia i giri chiusi». */
  toArchive?: boolean;
  stepsDone: number;
  stepsTotal: number;
  /** I turni di lavoro del giro, senza trattini: un messaggio con uno di questi `runId` è del giro. */
  runs: string[];
  steps: AwaitedWork[];
}

/** Un messaggio di un agente letto dal registro del giro, da qualunque computer. */
export interface RoundMessage {
  id: string;
  at: string;
  step: string;
  attempt: number;
  agent: string;
  body: string;
  /** I testi dei pulsanti proposti (qui non si premono). */
  replies: string[];
  /** I KB, solo se il messaggio è molto lungo: è comunque intero. */
  longKb?: number | null;
  /** È anche nella posta di questo computer. */
  here: boolean;
}

/** Un file della struttura del workflow cambiato nel ramo del giro (D19). */
export interface RoundStructureFile {
  path: string;
  /** agent, skill, ownership, workflow, config, instructions, other. */
  kind: string;
  /** added, modified, deleted. */
  change: string;
  /** Cambiato anche nel ramo in cui portarlo: si sceglie quale versione tenere. */
  changedInTarget: boolean;
  /** La spunta proposta. */
  checked: boolean;
}

export interface RoundStructure {
  round: string;
  branch: string;
  baseBranch: string;
  target: string;
  files: RoundStructureFile[];
}

/** Una risposta dichiarata dalla scheda dell'agente e proposta con il messaggio. */
export interface MailReply {
  id: string;
  /** Il testo del pulsante. */
  label: string;
  /** Che cosa succede premendo: chi viene contattato e per ottenere cosa. */
  description: string;
  /** Il messaggio che l'agente riceve. */
  message: string;
  /** L'esito del passo di una persona: i valori che porta, da scrivere prima di premere (nome → vuoto). */
  values?: { [name: string]: string } | null;
}

export interface MailboxInbox {
  messages: MailboxMessage[];
  unread: number;
  /** Quante cose aspettano una tua decisione: il numero del badge. */
  todo?: number;
  /** Gli incarichi che aspettano te per partire. */
  toStart?: ToStartAssignment[];
}

/** Riepilogo di un thread di conversazione (§8), per l'osservabilità/governo (Fase 4b). */
export interface ConversationSummary {
  id: string;
  projectPath: string;
  startedBy: string;
  status: string;              // active | completed | killed | exhausted
  hopCount: number;
  hopLimit: number;
  messageCount: number;
  participants: string[];
  startedAt: string;
  lastActivityAt: string;
  federationId?: string | null;
  remoteOwner?: string | null;
  remoteAgent?: string | null;
  federated?: boolean;
}

/** Un messaggio dentro un thread (vista dettaglio). */
export interface ConversationMessage {
  id: string;
  fromAgent: string;
  toAgent: string;
  body: string;
  topics: string[];
  state: string;
  createdAt: string;
  processedAt: string | null;
  readAt: string | null;
  error: string | null;
}

export interface ConversationThread {
  conversation: ConversationSummary;
  messages: ConversationMessage[];
}

/**
 * La porta dell'umano sulla mailbox della città (§13 Fase 4a): legge i messaggi
 * indirizzati a `user`, li marca letti e risponde risvegliando l'agente nella stessa
 * conversazione. Speculare a MailboxController lato Service (/api/A2A/mailbox).
 */
/** Un giro appena avviato: il ramo in cui lavora e se è un ramo suo. */
export interface StartedWorkflow {
  started: boolean;
  round: string;
  branch: string;
  ownBranch: boolean;
  notes: string[];
}

/** Un ramo da cui può partire un giro: da dove nasce e quanto lo si sa (radice, certa, dedotta, ambigua). */
export interface WorkflowBranch {
  name: string;
  parent: string | null;
  certainty: 'radice' | 'certa' | 'dedotta' | 'ambigua';
  candidates: string[];
  /** Per una parentela dedotta: «linea-principale» o «cronologia-git». */
  evidence: string | null;
  published: boolean;
  current: boolean;
  /** Dal registro di MDE: «giro», «progetto», «title-bar». */
  kind: string | null;
  createdBy: string | null;
  createdAt: string | null;
}

export interface WorkflowBranchesView {
  root: string | null;
  current: string | null;
  lineageProblem: string | null;
  branches: WorkflowBranch[];
}

@Injectable({ providedIn: 'root' })
export class MailboxService {
  constructor(private http: HttpClient) {}

  /** `archived` = solo l'archivio; altrimenti ciò che è in posta (tutto, o solo i non letti). */
  inbox(projectPath: string, includeRead = false, archived = false): Observable<MailboxInbox> {
    let params = new HttpParams().set('includeRead', includeRead).set('archived', archived);
    if (projectPath) params = params.set('projectPath', projectPath);
    return this.http.get<MailboxInbox>('/api/A2A/mailbox/inbox', { params });
  }

  /** Avvia un incarico in attesa del responsabile, con le sue indicazioni e il motore e il modello scelti. */
  /** I workflow del progetto che si possono avviare (si avvia il workflow, non un agente). */
  startableWorkflows(projectPath: string, branch: string | null = null): Observable<{ workflows: StartableWorkflow[]; currentBranch: string | null; changes: string[] }> {
    let params = new HttpParams().set('projectPath', projectPath);
    if (branch) params = params.set('branch', branch);
    return this.http.get<{ workflows: StartableWorkflow[]; currentBranch: string | null; changes: string[] }>('/api/A2A/workflow/startable', { params });
  }

  /** I rami da cui può partire un giro, con la loro parentela (ramo del workflow, F2). */
  workflowBranches(projectPath: string): Observable<WorkflowBranchesView> {
    const params = new HttpParams().set('projectPath', projectPath);
    return this.http.get<WorkflowBranchesView>('/api/A2A/workflow/branches', { params });
  }

  /** Le richieste di modifica che riguardano chi guarda: da fare, o chieste da lui e non ancora viste. */
  changes(projectPath: string): Observable<WorkflowChangeRequest[]> {
    return this.http.get<WorkflowChangeRequest[]>('/api/A2A/workflow/changes', { params: new HttpParams().set('projectPath', projectPath) });
  }

  askChange(body: { projectPath: string; workflow?: string | null; round?: string | null; step: string; other: string; direction: string; what: string; why?: string | null }): Observable<WorkflowChangeRequest> {
    return this.http.post<WorkflowChangeRequest>('/api/A2A/workflow/changes', body);
  }

  decideChange(projectPath: string, id: string, done: boolean, note: string | null): Observable<{ request: WorkflowChangeRequest; adopted?: boolean | null; message?: string | null }> {
    return this.http.post<{ request: WorkflowChangeRequest; adopted?: boolean | null; message?: string | null }>(`/api/A2A/workflow/changes/${encodeURIComponent(id)}/decide`, { projectPath, done, note });
  }

  seenChange(projectPath: string, id: string): Observable<unknown> {
    return this.http.post(`/api/A2A/workflow/changes/${encodeURIComponent(id)}/seen`, { projectPath });
  }

  /** «Vale subito»: il giro aperto prende legami e interfacce del workflow com'è adesso. */
  adoptRound(projectPath: string, roundId: string): Observable<{ adopted: boolean; message: string; changed: string[]; toRedo: string[] }> {
    return this.http.post<{ adopted: boolean; message: string; changed: string[]; toRedo: string[] }>(
      `/api/A2A/workflow/rounds/${encodeURIComponent(roundId)}/adopt`, {}, { params: new HttpParams().set('projectPath', projectPath) });
  }

  /** Il contesto della richiesta va a MarkAgent, davanti al prossimo messaggio. */
  briefChange(projectPath: string, id: string, connectionId: string): Observable<unknown> {
    return this.http.post(`/api/A2A/workflow/changes/${encodeURIComponent(id)}/brief`, { projectPath, connectionId });
  }

  /** I documenti dei workflow del progetto (anche quelli con errori: è nelle impostazioni che si correggono). */
  workflowDocuments(projectPath: string): Observable<{ documents: string[] }> {
    const params = new HttpParams().set('projectPath', projectPath);
    return this.http.get<{ documents: string[] }>('/api/A2A/workflow/settings/list', { params });
  }

  workflowSettings(projectPath: string, document: string): Observable<WorkflowSettingsView> {
    const params = new HttpParams().set('projectPath', projectPath).set('document', document);
    return this.http.get<WorkflowSettingsView>('/api/A2A/workflow/settings', { params });
  }

  /** Il controllo completo di un workflow, con la prova di tutti i giri possibili (se su questo computer c'è Lean). */
  checkWorkflow(projectPath: string, path: string): Observable<{ rounds: WorkflowRounds }> {
    return this.http.get<{ rounds: WorkflowRounds }>('/api/A2A/workflow/check', { params: new HttpParams().set('projectPath', projectPath).set('path', path) });
  }

  roundTool(): Observable<WorkflowRoundTool> { return this.http.get<WorkflowRoundTool>('/api/A2A/workflow/round-tool'); }
  /** Scarica Lean da mdexplorer.net: può durare minuti. */
  downloadRoundTool(): Observable<WorkflowRoundTool> { return this.http.post<WorkflowRoundTool>('/api/A2A/workflow/round-tool/download', {}); }
  removeRoundTool(): Observable<WorkflowRoundTool> { return this.http.delete<WorkflowRoundTool>('/api/A2A/workflow/round-tool'); }

  /** Lega un parametro di un passo; torna il workflow aggiornato. */
  setWorkflowInput(projectPath: string, document: string, step: string, input: string, kind: string, value: string, label: string): Observable<WorkflowSettingsView> {
    return this.http.post<WorkflowSettingsView>('/api/A2A/workflow/settings/input', { projectPath, document, step, input, kind, value, label });
  }

  /** Aggiunge, cambia o toglie una variabile iniziale; torna il workflow aggiornato. */
  /** Crea una variabile con la sua origine: `launch`, `step.pulsante` o `step`. `card` = la scheda dell'agente da aggiornare, se serve. */
  createWorkflowVariable(projectPath: string, document: string, name: string, description: string, from: string, type?: string): Observable<{ view: WorkflowSettingsView; card?: string | null }> {
    return this.http.post<{ view: WorkflowSettingsView; card?: string | null }>('/api/A2A/workflow/settings/variable/create', { projectPath, document, name, description, from, type: type || null });
  }

  /** Il tipo di dato di una variabile, qualunque sia la sua origine. */
  /** I pezzi dell'ultima parte del nome del ramo dei giri, scritti nel workflow (vuoto = la data). */
  setWorkflowBranch(projectPath: string, document: string, pieces: string[]): Observable<WorkflowSettingsView> {
    return this.http.post<WorkflowSettingsView>('/api/A2A/workflow/settings/branch', { projectPath, document, pieces });
  }

  setWorkflowVariableType(projectPath: string, document: string, name: string, type: string): Observable<WorkflowSettingsView> {
    return this.http.post<WorkflowSettingsView>('/api/A2A/workflow/settings/variable/type', { projectPath, document, name, type });
  }

  /** «Scrivi i tipi ricavati»: a ogni variabile senza tipo quello ricavato dai parametri degli agenti. */
  writeDerivedWorkflowTypes(projectPath: string, document: string): Observable<{ written: { name: string; type: string }[]; settings: WorkflowSettingsView }> {
    return this.http.post<{ written: { name: string; type: string }[]; settings: WorkflowSettingsView }>('/api/A2A/workflow/settings/variable/derived-types', { projectPath, document });
  }

  setWorkflowVariable(projectPath: string, document: string, name: string, description: string, remove: boolean, type?: string): Observable<WorkflowSettingsView> {
    return this.http.post<WorkflowSettingsView>('/api/A2A/workflow/settings/variable', { projectPath, document, name, description, remove, type: type || null });
  }

  /** «Sistema con MarkAgent»: controllo, schede coinvolte ed eventuale rinomina vanno a MarkAgent, davanti al prossimo messaggio. */
  briefWorkflowSettings(projectPath: string, document: string, connectionId: string, name?: string, newName?: string): Observable<unknown> {
    return this.http.post('/api/A2A/workflow/settings/brief', { projectPath, document, connectionId, name: name || null, newName: newName || null });
  }

  /** Rinomina una variabile in tutto il workflow (le schede degli agenti restano come sono); torna il workflow aggiornato. */
  renameWorkflowVariable(projectPath: string, document: string, name: string, newName: string): Observable<WorkflowSettingsView> {
    return this.http.post<WorkflowSettingsView>('/api/A2A/workflow/settings/variable/rename', { projectPath, document, name, newName });
  }

  /** Avvia un workflow con le sue variabili iniziali: apre un giro. */
  /** `remember`: i valori dati diventano quelli proposti del workflow per i prossimi avvii. */
  /** Avvia un workflow; con `ownBranch` il giro lavora in un ramo suo, nato da `baseBranch` (assente = il ramo corrente). */
  startWorkflow(projectPath: string, workflow: string, values: { [name: string]: string }, remember = false,
                ownBranch = false, baseBranch: string | null = null, carryChanges = false,
                branchName: string | null = null, assign: { [step: string]: string } | null = null): Observable<StartedWorkflow> {
    return this.http.post<StartedWorkflow>('/api/A2A/workflow/start', { projectPath, workflow, values, remember, ownBranch, baseBranch, carryChanges, branchName, assign });
  }

  /** I valori proposti delle variabili iniziali, scritti nel workflow (vuoto = tolto). */
  setWorkflowDefaults(projectPath: string, document: string, values: { [name: string]: string }): Observable<WorkflowSettingsView> {
    return this.http.post<WorkflowSettingsView>('/api/A2A/workflow/settings/defaults', { projectPath, workflow: document, values });
  }

  startAssignment(messageId: string, body: { note?: string; provider?: string; model?: string; entries?: { [id: string]: string }; autoStart?: boolean }): Observable<{ messageId: string; toAgent: string }> {
    return this.http.post<{ messageId: string; toAgent: string }>(`/api/A2A/mailbox/to-start/${messageId}/start`, body);
  }

  /** I giri del workflow del progetto (vuoto se il progetto non ne ha). */
  rounds(projectPath: string): Observable<{ rounds: MailRound[] }> {
    const params = new HttpParams().set('projectPath', projectPath);
    return this.http.get<{ rounds: MailRound[] }>('/api/A2A/workflow/rounds', { params });
  }

  /** I passi che un pulsante fa partire, con chi ne può rispondere. */
  replyTargets(messageId: string, replyId: string): Observable<{ targets: ReplyTarget[] }> {
    const params = new HttpParams().set('messageId', messageId).set('replyId', replyId);
    return this.http.get<{ targets: ReplyTarget[] }>('/api/A2A/mailbox/reply-targets', { params });
  }

  /** Passa un incarico «da avviare» a un collega che risponde dello stesso agente. */
  passAssignment(messageId: string, to: string, note?: string): Observable<{ messageId: string; to: string }> {
    return this.http.post<{ messageId: string; to: string }>(`/api/A2A/mailbox/to-start/${messageId}/pass`, { to, note });
  }

  /** Il responsabile non avvia l'incarico, e dice perché. */
  declineAssignment(messageId: string, reason: string): Observable<{ messageId: string }> {
    return this.http.post<{ messageId: string }>(`/api/A2A/mailbox/to-start/${messageId}/decline`, { reason });
  }

  unreadCount(projectPath: string): Observable<{ unread: number; todo?: number }> {
    let params = new HttpParams();
    if (projectPath) params = params.set('projectPath', projectPath);
    return this.http.get<{ unread: number; todo?: number }>('/api/A2A/mailbox/inbox/count', { params });
  }

  /** Segna come letti tutti i messaggi aperti del progetto: la posta si svuota, niente viene cancellato. */
  markAllRead(projectPath: string): Observable<{ read: number }> {
    const params = new HttpParams().set('projectPath', projectPath);
    return this.http.post<{ read: number }>('/api/A2A/mailbox/inbox/read-all', null, { params });
  }

  /** Archivia un messaggio: esce dall'elenco, non viene cancellato. */
  archive(messageId: string): Observable<{ archived: boolean }> {
    return this.http.post<{ archived: boolean }>(`/api/A2A/mailbox/inbox/${messageId}/archive`, null);
  }

  /** Riporta in posta un messaggio archiviato. */
  unarchive(messageId: string): Observable<{ archived: boolean }> {
    return this.http.post<{ archived: boolean }>(`/api/A2A/mailbox/inbox/${messageId}/unarchive`, null);
  }

  /** Archivia i messaggi indicati («Archivia i letti»). */
  archiveMany(messageIds: string[]): Observable<{ archived: number }> {
    return this.http.post<{ archived: number }>('/api/A2A/mailbox/inbox/archive-many', { messageIds });
  }

  /** Archivia un giro concluso, con i suoi messaggi; o lo riporta in posta. */
  /** «Prendo io»: un passo di chi non risponde più dell'agente passa a te, che ne rispondi. */
  takeStep(projectPath: string, roundId: string, stepId: string): Observable<{ taken: boolean }> {
    const params = new HttpParams().set('projectPath', projectPath);
    return this.http.post<{ taken: boolean }>(
      `/api/A2A/workflow/rounds/${encodeURIComponent(roundId)}/steps/${encodeURIComponent(stepId)}/take`, null, { params });
  }

  /** «Annulla il giro»: lo annulla chi l'ha lanciato; niente del giro riparte, e va nell'archivio. */
  /** «Fai ripartire» un passo non riuscito di un giro: torna «da avviare» al suo responsabile. */
  retryStep(projectPath: string, roundId: string, stepId: string): Observable<{ retried: boolean }> {
    const params = new HttpParams().set('projectPath', projectPath);
    return this.http.post<{ retried: boolean }>(
      `/api/A2A/mailbox/rounds/${encodeURIComponent(roundId)}/steps/${encodeURIComponent(stepId)}/retry`, {}, { params });
  }

  cancelRound(projectPath: string, roundId: string, note: string, carry?: { path: string; overwrite: boolean }[]): Observable<{ archived: boolean; messages: number }> {
    const params = new HttpParams().set('projectPath', projectPath);
    return this.http.post<{ archived: boolean; messages: number }>(
      `/api/A2A/mailbox/rounds/${encodeURIComponent(roundId)}/cancel`, { note: note?.trim() || null, carry: carry?.length ? carry : null }, { params });
  }

  /** D19: i file che definiscono il workflow, cambiati nel ramo del giro rispetto al ramo scelto. */
  roundStructure(projectPath: string, roundId: string, target: string, extra: string[]): Observable<RoundStructure> {
    let params = new HttpParams().set('projectPath', projectPath).set('target', target || '');
    for (const e of extra || []) params = params.append('extra', e);
    return this.http.get<RoundStructure>(`/api/A2A/workflow/rounds/${encodeURIComponent(roundId)}/structure`, { params });
  }

  roundStructureDiff(projectPath: string, roundId: string, target: string, path: string): Observable<{ diff: string }> {
    const params = new HttpParams().set('projectPath', projectPath).set('target', target || '').set('path', path);
    return this.http.get<{ diff: string }>(`/api/A2A/workflow/rounds/${encodeURIComponent(roundId)}/structure/diff`, { params });
  }

  /** Porta i file scelti nel ramo scelto; con keepAs tiene anche il ramo del giro come ramo di progetto. */
  carryRoundStructure(projectPath: string, roundId: string, target: string, files: { path: string; overwrite: boolean }[], keepAs: string | null): Observable<any> {
    return this.http.post(`/api/A2A/workflow/rounds/${encodeURIComponent(roundId)}/structure`, { projectPath, target, files, keepAs });
  }

  /** «Fondi nel ramo di partenza». */
  mergeRound(projectPath: string, roundId: string): Observable<{ how: string; branch: string; commit: string; folder?: string | null }> {
    const params = new HttpParams().set('projectPath', projectPath);
    return this.http.post<{ how: string; branch: string; commit: string; folder?: string | null }>(
      `/api/A2A/workflow/rounds/${encodeURIComponent(roundId)}/merge`, null, { params });
  }

  /** I messaggi degli agenti salvati nel registro del giro. */
  roundMessages(projectPath: string, roundId: string): Observable<{ messages: RoundMessage[] }> {
    const params = new HttpParams().set('projectPath', projectPath);
    return this.http.get<{ messages: RoundMessage[] }>(`/api/A2A/workflow/rounds/${encodeURIComponent(roundId)}/messages`, { params });
  }

  /** «Archivia i giri chiusi»: tutti quelli conclusi, fermi o annullati, per tutto il progetto. */
  archiveClosedRounds(projectPath: string): Observable<{ rounds: number }> {
    const params = new HttpParams().set('projectPath', projectPath);
    return this.http.post<{ rounds: number }>('/api/A2A/mailbox/rounds/archive-closed', null, { params });
  }

  archiveRound(projectPath: string, roundId: string, archive: boolean): Observable<{ archived: boolean; messages: number }> {
    const params = new HttpParams().set('projectPath', projectPath);
    return this.http.post<{ archived: boolean; messages: number }>(
      `/api/A2A/mailbox/rounds/${encodeURIComponent(roundId)}/${archive ? 'archive' : 'unarchive'}`, null, { params });
  }

  /**
   * Archivia tutto ciò che è chiuso nella posta del progetto: messaggi e giri conclusi o fermi. Restano (e la risposta li
   * conta) i giri in corso, gli incarichi da avviare, i lavori da approvare e i messaggi con pulsanti da premere.
   */
  archiveAll(projectPath: string): Observable<ArchiveAllResult> {
    const params = new HttpParams().set('projectPath', projectPath);
    return this.http.post<ArchiveAllResult>('/api/A2A/mailbox/inbox/archive-all', null, { params });
  }

  markRead(messageId: string): Observable<{ read: boolean; readAt: string }> {
    return this.http.post<{ read: boolean; readAt: string }>(
      `/api/A2A/mailbox/inbox/${messageId}/read`, null);
  }

  /** choice = true: body è il messaggio di uno dei pulsanti proposti; false: testo libero, che arriva con il messaggio citato.
   *  messageId: il messaggio a cui si risponde (senza, l'ultimo del thread). */
  reply(conversationId: string, body: string, choice = false, messageId?: string, assign?: { [step: string]: string },
        values?: { [name: string]: string }):
    Observable<{ accepted: boolean; taskId: string; conversationId: string; toAgent: string; workflow?: boolean }> {
    return this.http.post<{ accepted: boolean; taskId: string; conversationId: string; toAgent: string; workflow?: boolean }>(
      '/api/A2A/mailbox/reply', { conversationId, body, choice, messageId, assign, values });
  }

  // ---- 4b: osservabilità e governo dei thread ----

  conversations(projectPath: string): Observable<{ conversations: ConversationSummary[] }> {
    let params = new HttpParams();
    if (projectPath) params = params.set('projectPath', projectPath);
    return this.http.get<{ conversations: ConversationSummary[] }>(
      '/api/A2A/mailbox/conversations', { params });
  }

  conversationMessages(conversationId: string): Observable<ConversationThread> {
    return this.http.get<ConversationThread>(
      `/api/A2A/mailbox/conversations/${conversationId}/messages`);
  }

  kill(conversationId: string): Observable<{ status: string }> {
    return this.http.post<{ status: string }>(
      `/api/A2A/mailbox/conversations/${conversationId}/kill`, null);
  }

  reopen(conversationId: string): Observable<{ status: string; hopCount: number }> {
    return this.http.post<{ status: string; hopCount: number }>(
      `/api/A2A/mailbox/conversations/${conversationId}/reopen`, null);
  }

  // ---- Consolidamento memoria (Fase 7f) ----

  /** Fatti in memoria del progetto (tutti gli agenti + shared), per la scelta di promozione. */
  memoryFacts(projectPath: string): Observable<{ facts: MemFact[] }> {
    const params = new HttpParams().set('projectPath', projectPath || '');
    return this.http.get<{ facts: MemFact[] }>('/api/mem/facts', { params });
  }

  /** Consolida una conversazione: promuove i fatti scelti nel .agent.md e decade il resto. */
  consolidate(conversationId: string, projectPath: string, promote: { factUri: string; graph: string; statement: string }[])
    : Observable<{ consolidated: boolean; memoryDisabled?: boolean; promoted?: number; decayed?: number; deleted?: number; agents?: string[] }> {
    return this.http.post<any>(
      `/api/mem/conversations/${conversationId}/consolidate`, { projectPath, promote });
  }
}

/** Un fatto in memoria (proiezione di /api/mem/facts). */
export interface MemFact {
  factUri: string;
  graph: string;
  agent: string;
  statement: string;
  confidence: number;
  tags: string[];
  shared: boolean;
}

export interface ArchiveAllResult {
  archived: number;
  messages: number;
  rounds: number;
  remaining: { roundsInProgress: number; messagesInRoundsInProgress: number; messagesAwaitingChoice: number; toStart: number; todo: number };
}
