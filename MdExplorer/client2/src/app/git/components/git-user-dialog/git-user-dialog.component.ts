import { Component, Inject } from '@angular/core';
import { MatLegacyDialogRef as MatDialogRef, MAT_LEGACY_DIALOG_DATA as MAT_DIALOG_DATA } from '@angular/material/legacy-dialog';
import { GitUser, GitUserService } from '../../services/git-user.service';

export interface GitUserDialogData {
  projectPath: string;
  name: string;
  email: string;
}

/**
 * Chiede nome ed email di git quando mancano (11/12/2026): MDE li scrive in git (`git config`). Senza, git non firma i
 * salvataggi e i documenti nuovi nascono senza autore.
 */
@Component({
  selector: 'app-git-user-dialog',
  templateUrl: './git-user-dialog.component.html',
  styleUrls: ['./git-user-dialog.component.scss'],
})
export class GitUserDialogComponent {
  name: string;
  email: string;
  onlyThisProject = false;
  saving = false;
  error = '';

  constructor(
    @Inject(MAT_DIALOG_DATA) public data: GitUserDialogData,
    private dialogRef: MatDialogRef<GitUserDialogComponent, GitUser | null>,
    private gitUser: GitUserService,
  ) {
    this.name = data.name ?? '';
    this.email = data.email ?? '';
  }

  get canSave(): boolean {
    const email = this.email.trim();
    const at = email.indexOf('@');
    return !this.saving && this.name.trim().length > 0 && at > 0 && at < email.length - 1 && !/\s/.test(email);
  }

  save(): void {
    if (!this.canSave) return;
    this.saving = true;
    this.error = '';
    this.gitUser.save(this.data.projectPath, this.name.trim(), this.email.trim(), this.onlyThisProject).subscribe({
      next: user => this.dialogRef.close(user),
      error: err => {
        this.saving = false;
        this.error = err?.error?.error ?? err?.message ?? '';
      },
    });
  }

  later(): void {
    this.dialogRef.close(null);
  }
}
