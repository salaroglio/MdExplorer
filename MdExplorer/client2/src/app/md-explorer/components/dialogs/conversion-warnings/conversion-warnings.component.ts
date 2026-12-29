import { Component, Inject } from '@angular/core';
import { MAT_LEGACY_DIALOG_DATA as MAT_DIALOG_DATA } from '@angular/material/legacy-dialog';

/** Che cosa la conversione di un documento non ha portato nel markdown. */
export interface ConversionWarningsData {
  fileName: string;
  warnings: string[];
}

@Component({
  selector: 'app-conversion-warnings',
  template: `
    <h2 mat-dialog-title>{{ 'ADD_FILE.WARNINGS.TITLE' | translate }}</h2>
    <mat-dialog-content>
      <p>{{ 'ADD_FILE.WARNINGS.INTRO' | translate }}</p>
      <ng-container *ngFor="let file of data">
        <strong>{{ file.fileName }}</strong>
        <ul><li *ngFor="let warning of file.warnings">{{ warning }}</li></ul>
      </ng-container>
    </mat-dialog-content>
    <mat-dialog-actions align="end">
      <button mat-button color="primary" mat-dialog-close>{{ 'COMMON.CLOSE' | translate }}</button>
    </mat-dialog-actions>
  `,
  styles: [`
    li { margin-bottom: 8px; line-height: 1.4; overflow-wrap: anywhere; }
  `]
})
export class ConversionWarningsComponent {
  constructor(@Inject(MAT_DIALOG_DATA) public data: ConversionWarningsData[]) { }
}
