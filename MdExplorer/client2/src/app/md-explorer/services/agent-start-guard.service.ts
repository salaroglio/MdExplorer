import { HttpClient } from '@angular/common/http';
import { Injectable } from '@angular/core';
import { MatLegacyDialog as MatDialog } from '@angular/material/legacy-dialog';
import { MatLegacySnackBar as MatSnackBar } from '@angular/material/legacy-snack-bar';
import { TranslateService } from '@ngx-translate/core';
import { Observable, defer, forkJoin, of } from 'rxjs';
import { catchError, map, switchMap } from 'rxjs/operators';
import {
  CHECK_AGAIN, LaunchProblem, LeaveAgentCopyDialogComponent, NewBranchAnswer, PendingInCopy, PROCEED_WITHOUT_SAVING,
} from '../components/leave-agent-copy-dialog/leave-agent-copy-dialog.component';
import { GITService } from '../../git/services/gitservice.service';
import { MarkAssistantService } from '../../mark-assistant/mark-assistant.service';
import { MdServerMessagesService } from '../../signalR/services/server-messages.service';

/** Come parte l'agente: `baseBranch` = il ramo nuovo con dentro il lavoro aperto (la casella), assente = come sempre. */
export interface StartDecision {
  baseBranch?: string;
}

/** Che cosa si sta lanciando a mano: i controlli guardano anche i documenti scelti e il motore. */
export interface ManualLaunch {
  agentFilePath: string;
  prompt: string;
  parameterValues: { [name: string]: string };
  engine?: string;
  /** false = nella cartella del progetto: l'agente vede tutto, git non c'entra. */
  isolated: boolean;
}

/**
 * Brigitte (23/12/2026): prima che un agente parta controlla ciò che lo bloccherebbe, e se trova qualcosa si affaccia.
 *
 * Prima che un agente parta. La copia in cui lavora nasce da ciò che è pubblicato su `origin`: i file che la
 * persona non ha committato e i commit che non ha pubblicato, l'agente non li vede. Qui lo si dice a chi sta
 * per farlo partire, e gli si offre di committare e pubblicare prima — oppure di partire lo stesso. Nel lancio a
 * mano c'è in più la casella «nel ramo nuovo» (sprint 2026-11-25-Nuovo-Ramo-E-Lavoro-All-Agente, B3).
 */
@Injectable({ providedIn: 'root' })
export class AgentStartGuardService {
  constructor(
    private http: HttpClient,
    private dialog: MatDialog,
    private snackBar: MatSnackBar,
    private translate: TranslateService,
    private git: GITService,
    private serverMessages: MdServerMessagesService,
    private mark: MarkAssistantService,
  ) {}

  /**
   * Emette `true` se l'agente può partire, `false` se la persona ha annullato o il salvataggio non è riuscito. Con `roundId`
   * (un passo di un giro con la sua copia, D20) si guarda la copia del giro, e il salvataggio va nel ramo del giro.
   */
  beforeStart(projectPath: string, agent: string, roundId?: string | null): Observable<boolean> {
    return this.guard(projectPath, agent, undefined, roundId || undefined).pipe(map(decision => decision !== null));
  }

  /**
   * Il lancio a mano con la copia isolata: come {@link beforeStart}, e con la casella spuntata il lavoro aperto va
   * in un ramo nuovo (commit della persona, pubblicato) da cui l'agente parte. Emette null se l'agente non parte.
   */
  beforeManualLaunch(projectPath: string, agent: string, launch: ManualLaunch): Observable<StartDecision | null> {
    return this.guard(projectPath, agent, launch);
  }

  private guard(projectPath: string, agent: string, launch?: ManualLaunch, roundId?: string): Observable<StartDecision | null> {
    const isolated = launch?.isolated !== false;
    return defer(() => forkJoin({
      pending: isolated ? this.http.post<PendingInCopy>('../api/AgentWorkspace/project-pending', { projectPath, roundId })
        : of<PendingInCopy>({ uncommitted: [], unpublished: [] }),
      check: this.http.post<{ problems: LaunchProblem[] }>('../api/AgentWorkspace/launch-check', {
        projectPath, agentName: agent, roundId, manual: !!launch, isolated,
        agentFilePath: launch?.agentFilePath, prompt: launch?.prompt, parameterValues: launch?.parameterValues, engine: launch?.engine,
      }),
    })).pipe(
      // Se non si sa com'è la cartella non si parte alla cieca: lo si dice, e l'agente non parte.
      catchError(err => {
        this.fail(err?.error?.error || this.translate.instant('BEFORE_START.PENDING_FAILED'));
        return of(null);
      }),
      switchMap(found => {
        if (found === null) return of(null);
        const { pending, check } = found;
        if (!pending.uncommitted.length && !pending.unpublished.length && !check.problems.length) return of({});
        return this.dialog.open(LeaveAgentCopyDialogComponent, {
          data: { agent, pending, problems: check.problems, mode: 'start', offerNewBranch: !!launch }, autoFocus: false,
          // Nell'angolo, come Mark; se lì c'è lui, dall'altra parte.
          panelClass: 'brigitte-panel', width: '640px', maxWidth: '96vw',
          position: this.mark.currentState === 'hidden' ? { bottom: '32px', right: '32px' } : { bottom: '32px', left: '32px' },
        })
          .afterClosed().pipe(
            switchMap((answer: string | NewBranchAnswer | null | undefined) => {
              if (answer === null || answer === undefined) return of(null);
              if (answer === PROCEED_WITHOUT_SAVING) return of({});
              if (answer === CHECK_AGAIN) return this.guard(projectPath, agent, launch, roundId);
              if (typeof answer !== 'string') return this.intoNewBranch(projectPath, answer);
              return this.http.post('../api/AgentWorkspace/project-save', { projectPath, roundId, commitMessage: answer }).pipe(
                map(() => ({}) as StartDecision),
                catchError(err => {
                  this.fail(err?.error?.error || this.translate.instant('BEFORE_START.SAVE_FAILED'));
                  return of(null);
                }));
            }));
      }),
    );
  }

  /**
   * «Nuovo ramo» con il messaggio: il ramo nasce dal punto in cui si è, il lavoro aperto vi si registra con il commit
   * della persona e si pubblica. L'agente parte da `origin/<ramo>`, quindi senza commit o senza pubblicazione non parte.
   */
  private intoNewBranch(projectPath: string, answer: NewBranchAnswer): Observable<StartDecision | null> {
    return this.git.createNewBranch(projectPath, answer.branch, this.serverMessages.connectionId, answer.message).pipe(
      map(result => {
        const problem = !result.created ? result.error
          : !result.committed ? (result.commitProblem || this.translate.instant('BEFORE_START.NOTHING_COMMITTED'))
          : !result.published ? result.publishProblem
          : null;
        if (problem) {
          this.fail(this.translate.instant('BEFORE_START.NEW_BRANCH_FAILED', { problem }));
          return null;
        }
        // La barra in alto legge il ramo da currentBranch$: la persona adesso è sul ramo nuovo, senza file aperti.
        this.git.modernGetBranchStatus(projectPath).subscribe({ next: b => this.git.currentBranch$.next(b), error: () => {} });
        return { baseBranch: result.branch || answer.branch };
      }),
      catchError(err => {
        this.fail(this.translate.instant('BEFORE_START.NEW_BRANCH_FAILED',
          { problem: err?.error?.error || err?.message || '' }));
        return of(null);
      }));
  }

  private fail(text: string): void {
    this.snackBar.open(text, this.translate.instant('COMMON.CLOSE'), { duration: 12000 });
  }
}
