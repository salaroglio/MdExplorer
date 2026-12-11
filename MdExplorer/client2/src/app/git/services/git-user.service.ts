import { HttpClient } from '@angular/common/http';
import { Injectable } from '@angular/core';
import { MatLegacyDialog as MatDialog } from '@angular/material/legacy-dialog';
import { Observable, of } from 'rxjs';
import { catchError, finalize, map, shareReplay, switchMap } from 'rxjs/operators';
import { GitUserDialogComponent } from '../components/git-user-dialog/git-user-dialog.component';

/** Nome ed email con cui git firma in un progetto. `missing` = repository senza almeno uno dei due. */
export interface GitUser {
  repository: boolean;
  name: string;
  email: string;
  missing: boolean;
}

/**
 * Nome ed email di git (11/12/2026). `ensure` li controlla e, se in un repository ne manca uno, apre la finestra che li
 * chiede: MDE li scrive in git. Si chiama all'apertura del progetto e prima delle azioni che firmano (documento nuovo).
 */
@Injectable({ providedIn: 'root' })
export class GitUserService {
  /** Un controllo alla volta per progetto: due richiami vicini aprono una sola finestra. */
  private readonly running = new Map<string, Observable<boolean>>();

  constructor(private http: HttpClient, private dialog: MatDialog) {}

  get(projectPath: string): Observable<GitUser> {
    return this.http.get<GitUser>(`../api/ModernGitToolbar/git-user?projectPath=${encodeURIComponent(projectPath)}`);
  }

  save(projectPath: string, name: string, email: string, onlyThisProject: boolean): Observable<GitUser> {
    return this.http.post<GitUser>('../api/ModernGitToolbar/git-user', { projectPath, name, email, onlyThisProject });
  }

  /**
   * True se alla fine git ha nome ed email (o il progetto non è un repository); false se mancano ancora, perché la
   * persona ha rimandato o il controllo non è riuscito. Chi chiama prosegue comunque.
   */
  ensure(projectPath: string): Observable<boolean> {
    if (!projectPath) return of(true);
    const key = projectPath.replace(/\\/g, '/').toLowerCase();
    const current = this.running.get(key);
    if (current) return current;
    const check = this.get(projectPath).pipe(
      switchMap(user => {
        if (!user.repository || !user.missing) return of(true);
        return this.dialog.open(GitUserDialogComponent, {
          data: { projectPath, name: user.name, email: user.email },
          disableClose: true,
          autoFocus: true,
        }).afterClosed().pipe(map(saved => !!saved && !saved.missing));
      }),
      catchError(() => of(false)),
      finalize(() => this.running.delete(key)),
      shareReplay(1),
    );
    this.running.set(key, check);
    return check;
  }
}
