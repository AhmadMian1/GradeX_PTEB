import { Component, Injectable, inject } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MAT_DIALOG_DATA, MatDialog, MatDialogModule } from '@angular/material/dialog';
import { Observable, filter, map } from 'rxjs';
import { SecretBox } from './secret-box';

export interface ConfirmOptions { title: string; message: string; confirm: string; destructive?: boolean; }

@Component({
  imports: [MatDialogModule, MatButtonModule],
  template: `
    <h2 mat-dialog-title>{{ data.title }}</h2>
    <mat-dialog-content>{{ data.message }}</mat-dialog-content>
    <mat-dialog-actions align="end">
      <button mat-button mat-dialog-close type="button">Cancel</button>
      <button mat-flat-button type="button" [class.danger]="data.destructive" [mat-dialog-close]="true">{{ data.confirm }}</button>
    </mat-dialog-actions>
  `,
  styles: `.danger { --mat-button-filled-container-color: var(--gx-red); }`,
})
class ConfirmDialog {
  protected readonly data = inject<ConfirmOptions>(MAT_DIALOG_DATA);
}

@Component({
  imports: [MatDialogModule, MatButtonModule, SecretBox],
  template: `
    <h2 mat-dialog-title>Temporary password</h2>
    <mat-dialog-content class="gx-stack">
      <p>Give this password to <strong>{{ data.username }}</strong> privately. They must choose a new one after signing in.</p>
      <gx-secret-box [lines]="[data.password]" />
      <p class="gx-alert">It is shown only once and cannot be looked up later.</p>
    </mat-dialog-content>
    <mat-dialog-actions align="end"><button mat-flat-button mat-dialog-close type="button">Done</button></mat-dialog-actions>
  `,
})
class TemporaryPasswordDialog {
  protected readonly data = inject<{ username: string; password: string }>(MAT_DIALOG_DATA);
}

@Injectable({ providedIn: 'root' })
export class DialogService {
  private readonly dialog = inject(MatDialog);

  /** Emits once if confirmed, and completes silently if cancelled. */
  confirm(options: ConfirmOptions): Observable<void> {
    return this.dialog.open(ConfirmDialog, { data: options, width: '440px', role: 'alertdialog' })
      .afterClosed().pipe(filter(ok => ok === true), map(() => undefined));
  }

  showTemporaryPassword(username: string, password: string): Observable<void> {
    return this.dialog.open(TemporaryPasswordDialog, { data: { username, password }, width: '460px', disableClose: true }).afterClosed();
  }
}
