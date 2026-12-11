import { Component, Inject, OnInit } from '@angular/core';
import { MatLegacyDialogRef as MatDialogRef, MAT_LEGACY_DIALOG_DATA as MAT_DIALOG_DATA } from '@angular/material/legacy-dialog';
import { MdFile } from '../../../models/md-file';
import { MdFileService } from '../../../services/md-file.service';
import { Snippet } from './models/snippet';
import { TranslateService } from '@ngx-translate/core';

import { switchMap } from 'rxjs/operators';
import { MatLegacySnackBar as MatSnackBar } from '@angular/material/legacy-snack-bar';
import { GitUserService } from '../../../../git/services/git-user.service';
import { ProjectsService } from '../../../services/projects.service';

@Component({
  selector: 'app-new-markdown',
  templateUrl: './new-markdown.component.html',
  styleUrls: ['./new-markdown.component.scss']
})
export class NewMarkdownComponent implements OnInit {
  public markdownTitle: string;

  documentTypes: Snippet[] = [];

  private initDocumentTypes(): void {
    this.documentTypes = [
      { id: 0, name: this.translate.instant('NEW_MARKDOWN.TEXT_DOC'), documentType: 'document' },
      { id: 8, name: this.translate.instant('NEW_MARKDOWN.PROMPTLAB'), documentType: 'promptlab' },
      { id: 7, name: this.translate.instant('NEW_MARKDOWN.SLIDES'), documentType: 'slides' }
    ];
    this.selectedTemplate = this.documentTypes[0];
  }

  selectedTemplate: Snippet;

  constructor(
    @Inject(MAT_DIALOG_DATA) public data: MdFile,
    private dialogRef: MatDialogRef<NewMarkdownComponent>,
    private mdFileService: MdFileService,
    private translate: TranslateService,
    private gitUser: GitUserService,
    private projectsService: ProjectsService,
    private snackBar: MatSnackBar
  ) {
    this.initDocumentTypes();
  }

  ngOnInit(): void {
  }

  dismiss() {
    this.dialogRef.close();
  }

  save() {
    if (!this.markdownTitle || !this.markdownTitle.trim()) {
      return;
    }
    const path = this.data.fullPath, title = this.markdownTitle, level = this.data.level, template = this.selectedTemplate;
    this.dialogRef.close();
    // L'intestazione del documento porta autore ed email di git: se mancano, prima si chiedono. Il documento nasce
    // comunque, anche se la persona rimanda.
    this.gitUser.ensure(this.projectsService.currentProjects$.getValue()?.path ?? '').pipe(
      switchMap(() => this.mdFileService.CreateNewMd(path, title, level, template.id, template.documentType)),
    ).subscribe({
      next: data => {
        this.mdFileService.addNewFile(data);
        this.mdFileService.setSelectedMdFileFromSideNav(data[data.length - 1]);
      },
      error: err => this.snackBar.open(
        this.translate.instant('GIT_USER.NEW_DOCUMENT_FAILED', { title, why: err?.error?.error ?? err?.message ?? '' }),
        'OK', { duration: 12000 }),
    });
  }
}
