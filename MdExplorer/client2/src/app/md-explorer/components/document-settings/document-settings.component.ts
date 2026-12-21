import { Component, OnInit } from '@angular/core';
import { MatLegacySnackBar as MatSnackBar } from '@angular/material/legacy-snack-bar';
import { TranslateService } from '@ngx-translate/core';
import { MdFile } from '../../models/md-file';
import { MdFileService } from '../../services/md-file.service';
import { IDocumentSettings } from '../../services/Types/IDocumentSettings';

@Component({
  selector: 'app-document-settings',
  templateUrl: './document-settings.component.html',
  styleUrls: ['./document-settings.component.scss']
})
export class DocumentSettingsComponent implements OnInit {

  standardTemplates = [{ name: "project",fullPath:"" }, {name:"minute",fullPath:""}]
  selectedMdFile: MdFile;
  documentDescriptor: IDocumentSettings = {
    author: 'Mario Rossi',
    date: '2022',
    documentType: 'document',
    email: 'mario.rossi@example.com',
    title: 'title',
    wordSection: {
      documentHeader: 'None',
      writeToc: true,
      templateSection: {
        customTemplate: "",
        inheritFromTemplate: "minute",
        templateType: "inherit"
        }
      }
  };
;

  //////////////////////////////////
  constructor(
    private mdFileService: MdFileService,
    private _snackBar: MatSnackBar,
    private translate: TranslateService) {
  }
  /////////////////////////////////

  ngOnInit(): void {
    this.mdFileService.selectedMdFileFromSideNav.subscribe(
      currentMdFile => {
        this.selectedMdFile = currentMdFile;
        //
        this.mdFileService.getDocumentSettings(currentMdFile).subscribe(descriptor => {
          this.documentDescriptor = descriptor;
        });
      }

    );
  }

  openSelectedInheritingTemplateWord() {
    this.mdFileService.openInheritingTemplateWord(this.documentDescriptor.wordSection.templateSection.inheritFromTemplate)
      .subscribe(_ => {
        this._snackBar.open(this.translate.instant('DOC_SETTINGS.OPENING_TEMPLATE'));
      });
  }

  saveSettings() {
    this.mdFileService.setDocumentSettings(this.documentDescriptor, this.selectedMdFile)
      .subscribe({
        next: _ => this._snackBar.open(this.translate.instant('DOC_SETTINGS.SAVED')),
        error: err => this._snackBar.open(err?.error?.error || this.translate.instant('DOC_SETTINGS.NOT_SAVED'), 'OK', { duration: 10000 }),
      });
  }

  openCustomWord() {
    this.mdFileService.opencustomwordtemplate(this.selectedMdFile)
      .subscribe(_=>
        {
          this._snackBar.open(this.translate.instant('DOC_SETTINGS.OPENING_TEMPLATE'));
        });
  }
}
