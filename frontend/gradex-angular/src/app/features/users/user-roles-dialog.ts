import { Component, inject, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { finalize } from 'rxjs';
import { UsersApi } from '../../core/api/api.services';
import { UserDetail } from '../../core/api/models';
import { ApiError } from '../../core/http/api-error';
import { RolePicker } from './role-picker';

@Component({
  selector: 'gx-user-roles-dialog', imports: [MatDialogModule, MatButtonModule, RolePicker],
  template: `
    <h2 mat-dialog-title>Roles for {{ user.fullName }}</h2>
    <mat-dialog-content class="gx-form">
      @if (error(); as message) { <p class="gx-alert error" role="alert">{{ message }}</p> }
      <p class="gx-muted">Changes apply to the user's next action. They do not need to sign in again.</p>
      <gx-role-picker [(selected)]="selected" />
    </mat-dialog-content>
    <mat-dialog-actions align="end">
      <button mat-button mat-dialog-close type="button">Cancel</button>
      <button mat-flat-button type="button" [disabled]="busy()" (click)="save()">Save roles</button>
    </mat-dialog-actions>
  `,
})
export class UserRolesDialog {
  private readonly api = inject(UsersApi);
  private readonly dialog = inject(MatDialogRef);
  protected readonly user = inject<UserDetail>(MAT_DIALOG_DATA);
  protected readonly selected = signal(this.user.roles.map(r => r.id));
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);

  protected save(): void {
    this.busy.set(true);
    this.api.setRoles(this.user.id, this.selected()).pipe(finalize(() => this.busy.set(false))).subscribe({
      next: () => this.dialog.close(true), error: (e: unknown) => this.error.set(ApiError.from(e).message),
    });
  }
}
