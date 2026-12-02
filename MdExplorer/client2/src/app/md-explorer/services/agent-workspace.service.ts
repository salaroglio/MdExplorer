import { HttpClient } from '@angular/common/http';
import { Injectable } from '@angular/core';
import { BehaviorSubject, Observable, Subject, of } from 'rxjs';
import { MatLegacyDialog as MatDialog } from '@angular/material/legacy-dialog';
import { LeaveAgentCopyDialogComponent, PendingInCopy } from '../components/leave-agent-copy-dialog/leave-agent-copy-dialog.component';
import { CopyRerunAnswer, CopyRerunPlan, RerunAgentCopyDialogComponent } from '../components/rerun-agent-copy-dialog/rerun-agent-copy-dialog.component';
import { finalize, map, switchMap, tap } from 'rxjs/operators';
import { MdServerMessagesService } from '../../signalR/services/server-messages.service';
import { MdFile } from '../models/md-file';
import { MdFileService } from './md-file.service';
import { ProjectsService } from './projects.service';
import { ReviewContextService } from './review-context.service';

/**
 * Lavorare nella copia di un agente «come dopo un cambio di ramo».
 *
 * Entrando, il servizio ripunta QUESTA finestra sulla scrivania dell'agente: l'albero, l'indice, la ricerca e
 * i documenti sono i suoi, e si possono modificare. Il progetto resta lo stesso per tutto ciò che è della
 * città (posta, registro, differenze). Uscendo si torna alla propria cartella; se nella copia c'è lavoro da
 * salvare, la persona autorizza commit e pubblicazione in un gesto solo, oppure resta.
 */
@Injectable({ providedIn: 'root' })
export class AgentWorkspaceService {
  /** L'agente nella cui copia lavora questa finestra (null = il proprio progetto). */
  readonly inside$ = new BehaviorSubject<string | null>(null);

  /**
   * Cosa sta succedendo adesso: entrare e uscire durano qualche secondo (controlli, pubblicazione, albero da
   * ricaricare), e in quel tempo chi ha premuto deve vederlo. Serve anche da guardia: un secondo clic mentre
   * il primo lavora non fa partire niente.
   */
  readonly busy$ = new BehaviorSubject<{ what: 'entering' | 'leaving' | 'saving'; agent: string } | null>(null);

  constructor(
    private http: HttpClient,
    private projects: ProjectsService,
    private messages: MdServerMessagesService,
    private mdFiles: MdFileService,
    private review: ReviewContextService,
    private dialog: MatDialog,
  ) {
    this.messages.agentCopyRerun$.subscribe(e => {
      if (e.agentName !== this.inside && e.agentName !== this.rerunning$.value) return;
      this.rerunning$.next(e.phase === 'started' ? e.agentName : null);
      if (e.phase !== 'started') {
        this.rerunEnded$.next({ agent: e.agentName, error: e.error || null, files: e.files || 0 });
        // Il lavoro rifatto è nella copia: albero e differenze da capo.
        if (this.inside) this.mdFiles.loadAll(null, null);
      }
    });
  }

  /** L'agente che sta rilavorando in questa copia (null = nessuno). */
  readonly rerunning$ = new BehaviorSubject<string | null>(null);
  /** Il rilancio è finito: com'è andata (error null = bene). */
  readonly rerunEnded$ = new Subject<{ agent: string; error: string | null; files: number }>();

  /**
   * «Rilancia l'agente qui»: mostra che cosa l'agente rifarà (passo, giro, valori) e lo fa partire nella copia, con la
   * scheda della copia. Emette true se è partito, false se la persona ha lasciato stare.
   */
  rerun(): Observable<boolean> {
    const agentName = this.inside;
    if (!agentName || this.busy$.value || this.rerunning$.value) return of(false);
    return this.http.post<CopyRerunPlan>('../api/AgentWorkspace/rerun-plan', this.body(agentName)).pipe(
      switchMap(plan => this.dialog.open<RerunAgentCopyDialogComponent, CopyRerunPlan, CopyRerunAnswer | null>(
        RerunAgentCopyDialogComponent, { data: plan, autoFocus: false }).afterClosed()),
      switchMap(answer => {
        if (!answer) return of(false);
        this.rerunning$.next(agentName);
        return this.http.post('../api/AgentWorkspace/rerun', { ...this.body(agentName), ...answer }).pipe(
          map(() => true),
          tap({ error: () => this.rerunning$.next(null) }),
        );
      }),
    );
  }

  /** Il ramo git della copia in cui si lavora (la striscia lo dice). */
  insideBranch: string | null = null;

  get inside(): string | null {
    return this.inside$.value;
  }

  private body(agentName: string) {
    return {
      projectPath: this.projects.currentProjects$.value?.path || '',
      agentName,
      connectionId: this.messages.connectionId,
    };
  }

  enter(agentName: string): Observable<{ worktreePath: string; branch: string } | null> {
    if (this.busy$.value) return of(null);
    this.busy$.next({ what: 'entering', agent: agentName });
    return this.http.post<{ worktreePath: string; branch: string }>('../api/AgentWorkspace/enter', this.body(agentName)).pipe(
      tap(r => {
        this.insideBranch = r?.branch || null;
        this.inside$.next(agentName);
        this.review.enterAgent(agentName);
        this.reloadEverything();
      }),
      finalize(() => this.busy$.next(null)),
    );
  }

  /**
   * Torna al proprio lavoro. Fuori da una copia è solo l'uscita dalla revisione. Dentro una copia, se c'è
   * lavoro da salvare si apre la finestra di uscita: la persona vede cosa verrà committato e pubblicato e lo
   * autorizza, oppure resta. Emette ciò che è stato pubblicato; `null` = è rimasta nella copia.
   */
  leave(): Observable<string[] | null> {
    const agentName = this.inside;
    if (!agentName) {
      this.review.backToUser();
      return of([]);
    }
    if (this.busy$.value) return of(null);
    this.busy$.next({ what: 'leaving', agent: agentName });
    return this.http.post<PendingInCopy>('../api/AgentWorkspace/pending', this.body(agentName)).pipe(
      switchMap(pending => {
        if (!pending.uncommitted.length && !pending.unpublished.length) return this.postLeave(agentName, false, null);
        return this.dialog.open(LeaveAgentCopyDialogComponent, { data: { agent: agentName, pending }, autoFocus: false })
          .afterClosed().pipe(
            switchMap(message => {
              if (message === null || message === undefined) return of(null);
              this.busy$.next({ what: 'saving', agent: agentName });
              return this.postLeave(agentName, true, message);
            }));
      }),
      finalize(() => this.busy$.next(null)),
    );
  }

  private postLeave(agentName: string, authorized: boolean, commitMessage: string | null): Observable<string[]> {
    return this.http.post<{ published?: string[] }>('../api/AgentWorkspace/leave',
      { ...this.body(agentName), authorized, commitMessage }).pipe(
      map(r => r?.published || []),
      tap(() => {
        this.insideBranch = null;
        this.inside$.next(null);
        this.review.backToUser();
        this.reloadEverything();
      }),
    );
  }

  /** La finestra è stata ricaricata mentre si era dentro una copia: lo stato sta nel servizio, e si riprende. */
  resume(): void {
    const projectPath = this.projects.currentProjects$.value?.path;
    if (!projectPath || this.inside) return;
    this.http.get<{ agent: string | null }>('../api/AgentWorkspace/current', { params: { projectPath } }).subscribe({
      next: r => { if (r?.agent && !this.inside) this.enter(r.agent).subscribe({ error: () => { /* la copia non c'è più */ } }); },
      error: () => { /* nessuna copia da riprendere */ },
    });
  }

  /** La cartella di lavoro è cambiata: via il documento aperto (era dell'altra cartella), albero da capo. */
  private reloadEverything(): void {
    const welcome = new MdFile('Welcome to MDExplorer', '/../welcome.html', 0, false);
    welcome.relativePath = '/../../welcome.html';
    this.mdFiles.setSelectedMdFileFromSideNav(welcome);
    this.mdFiles.loadAll(null, null);
  }
}
