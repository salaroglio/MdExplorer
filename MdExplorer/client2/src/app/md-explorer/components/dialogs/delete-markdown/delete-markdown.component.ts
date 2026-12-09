import { Component, Inject, OnInit } from '@angular/core';
import { MatLegacyDialog as MatDialog, MatLegacyDialogRef as MatDialogRef, MAT_LEGACY_DIALOG_DATA as MAT_DIALOG_DATA } from '@angular/material/legacy-dialog';
import { MdFile } from '../../../models/md-file';
import { MdFileService } from '../../../services/md-file.service';
import { MatLegacySnackBar as MatSnackBar } from '@angular/material/legacy-snack-bar';
import { TranslateService } from '@ngx-translate/core';

@Component({
  selector: 'app-delete-markdown',
  templateUrl: './delete-markdown.component.html',
  styleUrls: ['./delete-markdown.component.scss']
})
export class DeleteMarkdownComponent implements OnInit {

  constructor(
    private dialogRef: MatDialogRef<DeleteMarkdownComponent>,
    private mdFileService: MdFileService,
    @Inject(MAT_DIALOG_DATA) public data: MdFile,
    private snackBar: MatSnackBar,
    private translate: TranslateService,
  ) { }

  ngOnInit(): void {
  }

  dismiss() {
    this.dialogRef.close();
  }

  delete() {
    
    this.mdFileService.deleteFile(this.data)
      .subscribe((res: any) => {
        // Un documento di workflow esce anche dall'elenco dei workflow del progetto: lo si dice.
        const removed: string[] = res?.workflowDocsRemoved ?? [];
        if (removed.length) {
          this.snackBar.open(this.translate.instant('DELETE_MARKDOWN.WORKFLOW_REMOVED', { docs: removed.join(', ') }), 'OK', { duration: 8000 });
        }
        let filePath = this.mdFileService.recursiveSearchForShowData(this.data);
        filePath.reverse().pop(); // i'm ripping away the file element
        let folderContainer = filePath.reverse(); // i'm putting the array in the shape tha like to structure setSelectionMdFile
        this.mdFileService.recursiveDeleteFileFromDataStore(this.data);
        this.mdFileService.setSelectionMdFile(folderContainer);
        this.dialogRef.close();
      });
    
  }
}
