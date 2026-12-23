import { HttpParams } from '@angular/common/http';
import { RoundStructure } from './mailbox.service';
import { Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';

/** Come è cambiato un file nel lavoro dell'agente. */
/** Un passo a cui si può tornare (D17). */
export interface ReturnTarget {
  step: string;
  label: string;
  agent: string;
  owner?: string | null;
  mine: boolean;
}

/** Che cosa ha fatto «Torna a un passo precedente». */
export interface ReturnDone {
  to: string;
  startedHere: boolean;
  owner?: string | null;
  reopened: string[];
  toDecide: string[];
}

export type FileChange = 'added' | 'modified' | 'deleted' | 'renamed';

export interface ChangedFile {
  change: FileChange;
  path: string;
}

/**
 * Una richiesta di merge: un agente ha finito e chiede di entrare nel ramo principale.
 * I file toccati sono una FOTOGRAFIA presa al momento della richiesta — è ciò su cui
 * l'umano decide, e non deve cambiargli sotto gli occhi mentre lo guarda.
 */
export interface MergeRequest {
  id: string;
  agentName: string;
  branch: string;
  headSha: string;
  createdAt: string;
  status: string;
  note: string | null;
  /** Chi ha lanciato l'agente, se la consegna arriva dal computer di un collega. Assente = nata qui. */
  launchedBy?: string | null;
  /** Perché questa persona non può decidere; assente se può. */
  cannotDecide?: string | null;
  /** Il turno di lavoro che ha prodotto l'artefatto: lo stesso scritto sul messaggio dell'agente. */
  runId?: string | null;
  /** Qualcuno aspetta questo artefatto (l'aveva chiesto un altro agente): rifiutarlo lo fa rifare. */
  someoneWaiting?: boolean;
  /** Rifiutato: quante volte il workflow lascia ancora farlo ripartire. null/undefined = senza limite. */
  reworksLeft?: number | null;
  /** Da approvare, in un giro: si può tornare a un passo precedente (D17). */
  canReturn?: boolean;
  /** D18: la consegna è di un passo di un giro; chiuderla senza autorizzarla lascia fuori le sue correzioni. */
  inRound?: boolean;
  /** A zero: perché non si può più far ripartire (il massimo del ciclo, o nessun ciclo nel workflow). */
  reworkBlocked?: string | null;
  /** C'è una sessione d'intervento aperta su questo agente: ci stai già lavorando. */
  sessionOpen: boolean;
  files: ChangedFile[];
  /** Che cosa fa l'agente che ha consegnato (dalla sua scheda); assente se non lo dichiara. */
  agentSummary?: string | null;
  /** A chi può passare il lavoro chi approva (scheda dell'agente: `on_approval_notify`). Vuota = nessun avviso. */
  notifyCandidates: NotifyCandidate[];
  /** Esito dell'avviso, presente solo nella risposta a «Autorizza». */
  notice?: { notified: boolean; recipient: string; error: string | null } | null;
  /** Dopo «Autorizza»: il ramo in cui il lavoro è entrato. */
  into?: string | null;
  /** Dopo «Autorizza»: se la cartella del progetto è stata portata avanti (D11, 04/12/2026). */
  folder?: { updated: boolean; sameBranch: boolean; problem: string | null } | null;
}

/** Un collega a cui «Autorizza» può passare il lavoro, e se oggi è raggiungibile. */
export interface NotifyCandidate {
  name: string;
  role: string | null;
  available: boolean;
  /** Perché non è raggiungibile (non esiste, non è fidato…); null se lo è. */
  reason: string | null;
}

/** La scelta di chi approva: un collega, oppure nessuno. */
export interface ApproveChoice {
  notify?: string;
  nobody?: boolean;
  /** La versione mostrata (l'`headSha` della richiesta): il servizio approva quella, e rifiuta se nel frattempo è cambiata. */
  commit?: string;
}

/** Un documento citato in un messaggio, e dove sta: in una consegna da approvare, nel progetto, da nessuna parte. */
export interface MailArtifact {
  path: string;
  /** `toPull` = approvato, sul ramo principale di origin, non ancora scaricato nella cartella. */
  /** `inRound` = nel ramo del giro (D20): si apre entrando nella copia del giro. */
  state: 'pending' | 'inProject' | 'toPull' | 'missing' | 'inRound';
  /** Il giro, quando è `inRound`. */
  roundId?: string | null;
  /** La richiesta da approvare che lo contiene, quando è `pending`. */
  requestId: string | null;
  agentName: string | null;
}

export interface TakeResult {
  worktreePath: string;
  folderOpened: boolean;
  sessionOpen: boolean;
  agentQueued: boolean;
}

@Injectable({ providedIn: 'root' })
export class AgentReviewService {
  constructor(private http: HttpClient) {}

  pending(projectPath: string): Observable<{ requests: MergeRequest[] }> {
    return this.http.get<{ requests: MergeRequest[] }>('../api/AgentReview/requests', {
      params: { projectPath },
    });
  }

  /** Dove stanno i documenti che un messaggio cita. */
  artifacts(projectPath: string, agent: string, paths: string[], roundId?: string | null): Observable<{ artifacts: MailArtifact[] }> {
    return this.http.post<{ artifacts: MailArtifact[] }>('../api/AgentReview/artifacts', { projectPath, agent, paths, roundId: roundId || undefined });
  }

  approve(id: string, choice: ApproveChoice = {}): Observable<MergeRequest> {
    return this.http.post<MergeRequest>(`../api/AgentReview/requests/${id}/approve`, choice);
  }

  reject(id: string, note?: string, carry?: { path: string; overwrite: boolean }[]): Observable<MergeRequest> {
    return this.http.post<MergeRequest>(`../api/AgentReview/requests/${id}/reject`, { note, carry: carry?.length ? carry : null });
  }

  /** D18: i file del workflow cambiati nella consegna, rispetto al ramo in cui entrerebbe. */
  structure(id: string): Observable<RoundStructure> {
    return this.http.get<RoundStructure>(`../api/AgentReview/requests/${id}/structure`);
  }

  structureDiff(id: string, path: string): Observable<{ diff: string }> {
    return this.http.get<{ diff: string }>(`../api/AgentReview/requests/${id}/structure/diff`, { params: new HttpParams().set('path', path) });
  }

  /** «Fai ripartire» un lavoro rifiutato che qualcuno aspetta: l'incarico torna in coda con il motivo del rifiuto. */
  rework(id: string): Observable<MergeRequest> {
    return this.http.post<MergeRequest>(`../api/AgentReview/requests/${id}/rework`, {});
  }

  /** «Torna a un passo precedente» (D17): i passi di un agente prima di quello della consegna. */
  returnTargets(id: string): Observable<ReturnTarget[]> {
    return this.http.get<ReturnTarget[]>(`../api/AgentReview/requests/${id}/return-targets`);
  }

  /** Si torna a <step> con una nota: la consegna si chiude, il passo si rifà, quelli dopo si rifanno o si decidono. */
  returnToStep(id: string, step: string, note: string, carry?: { path: string; overwrite: boolean }[]): Observable<ReturnDone> {
    return this.http.post<ReturnDone>(`../api/AgentReview/requests/${id}/return`, { step, note, carry: carry?.length ? carry : null });
  }

  /** Apre la sessione d'intervento e la cartella del worktree sul filesystem. */
  take(id: string): Observable<TakeResult> {
    return this.http.post<TakeResult>(`../api/AgentReview/requests/${id}/take`, {});
  }

  /** Chiude la sessione. `discard` = ho annullato: il lavoro torna in coda all'agente. */
  release(id: string, discard: boolean): Observable<{ closed: boolean; requeued: number; message: string }> {
    return this.http.post<any>(`../api/AgentReview/requests/${id}/release`, {}, {
      params: { discard },
    });
  }
}
