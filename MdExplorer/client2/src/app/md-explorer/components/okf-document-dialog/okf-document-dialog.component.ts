import { Component, Inject, OnInit } from '@angular/core';
import { MAT_LEGACY_DIALOG_DATA as MAT_DIALOG_DATA, MatLegacyDialogRef as MatDialogRef } from '@angular/material/legacy-dialog';
import { ProjectSettingsService } from '../../../projects/services/project-settings.service';

export interface OkfDocumentDialogData {
  projectPath: string;
  /** Il documento, relativo al progetto. */
  path: string;
  name: string;
}

/**
 * Gli attributi OKF del documento aperto (sprint 2026-12-13-Progetti-Conformi-A-OKF, F4): type, status, description e
 * tags, le chiavi che OKF definisce al primo livello dei metadati. Si apre dal pulsante della barra degli strumenti, solo
 * nei progetti con OKF acceso. Il servizio cambia solo le righe di quelle chiavi.
 */
@Component({
  selector: 'app-okf-document-dialog',
  templateUrl: './okf-document-dialog.component.html',
  styleUrls: ['./okf-document-dialog.component.scss'],
})
export class OkfDocumentDialogComponent implements OnInit {
  loading = true;
  saving = false;
  error: string | null = null;
  type = '';
  status = '';
  description = '';
  tags = '';
  types: string[] = [];
  readonly statuses = ['draft', 'stable', 'deprecated'];

  constructor(
    private dialogRef: MatDialogRef<OkfDocumentDialogComponent>,
    @Inject(MAT_DIALOG_DATA) public data: OkfDocumentDialogData,
    private projectSettings: ProjectSettingsService,
  ) { }

  ngOnInit(): void {
    this.projectSettings.getOkfDocument(this.data.projectPath, this.data.path).subscribe({
      next: (res) => {
        this.type = res.type || '';
        // uno stato fuori dalle tre parole (testo libero di prima) non si può tenere: si sceglie di nuovo
        this.status = this.statuses.includes(res.status || '') ? (res.status as string) : '';
        this.description = res.description || '';
        this.tags = (res.tags || []).join(', ');
        this.types = res.types || [];
        this.loading = false;
      },
      error: (err) => { this.error = err?.error?.error || err?.message || 'error'; this.loading = false; }
    });
  }

  canSave(): boolean { return !this.loading && !this.saving && this.type.trim().length > 0; }

  save(): void {
    if (!this.canSave()) return;
    this.saving = true;
    this.error = null;
    this.projectSettings.saveOkfDocument(this.data.projectPath, {
      path: this.data.path,
      type: this.type.trim(),
      status: this.status,
      description: this.description.trim(),
      tags: this.tags.split(',').map(t => t.trim()).filter(t => t.length > 0),
    }).subscribe({
      next: (res) => this.dialogRef.close(res?.changed === true),
      error: (err) => { this.error = err?.error?.error || err?.message || 'error'; this.saving = false; }
    });
  }

  cancel(): void { this.dialogRef.close(false); }
}
