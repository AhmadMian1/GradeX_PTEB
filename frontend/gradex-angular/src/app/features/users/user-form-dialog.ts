import { Component, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInput } from '@angular/material/input';
import { Observable, finalize } from 'rxjs';
import { UsersApi } from '../../core/api/api.services';
import { UserDetail } from '../../core/api/models';
import { AuthService } from '../../core/auth/auth.service';
import { Permissions } from '../../core/auth/permissions';
import { showErrorsOn } from '../../core/http/api-error';
import { RolePicker } from './role-picker';

/** Creates a user, or edits the one passed in. Closes with the temporary password or true. */
@Component({
  selector: 'gx-user-form-dialog',
  imports: [ReactiveFormsModule, MatDialogModule, MatFormFieldModule, MatInput, MatButtonModule, RolePicker],
  template: `
    <h2 mat-dialog-title>{{ user ? 'Edit user' : 'Create user' }}</h2>
    <form [formGroup]="form" (ngSubmit)="save()">
      <mat-dialog-content class="gx-form">
        @if (error(); as message) { <p class="gx-alert error" role="alert">{{ message }}</p> }
        <mat-form-field><mat-label>Full name</mat-label><input matInput formControlName="fullName" maxlength="150" autocomplete="off"><mat-error>{{ form.controls.fullName.getError('server') ?? 'Enter the full name.' }}</mat-error></mat-form-field>
        <mat-form-field><mat-label>Username</mat-label><input matInput formControlName="username" maxlength="50" autocomplete="off" autocapitalize="none">
          <mat-hint>{{ user ? 'The username cannot be changed.' : 'Used to sign in. It cannot be changed later.' }}</mat-hint>
          <mat-error>{{ form.controls.username.getError('server') ?? 'Use 3 to 50 letters, numbers, dots, hyphens or underscores.' }}</mat-error></mat-form-field>
        <mat-form-field><mat-label>Email</mat-label><input matInput type="email" formControlName="email" maxlength="256" autocomplete="off"><mat-error>{{ form.controls.email.getError('server') ?? 'Enter a valid email address.' }}</mat-error></mat-form-field>
        <mat-form-field><mat-label>Phone (optional)</mat-label><input matInput type="tel" formControlName="phoneNumber" maxlength="20" autocomplete="off" placeholder="+92 300 1234567"><mat-error>{{ form.controls.phoneNumber.getError('server') ?? 'Enter a valid phone number, for example +92 300 1234567.' }}</mat-error></mat-form-field>
        @if (!user && canAssign) { <gx-role-picker [(selected)]="roleIds" /> }
      </mat-dialog-content>
      <mat-dialog-actions align="end">
        <button mat-button mat-dialog-close type="button">Cancel</button>
        <button mat-flat-button type="submit" [disabled]="busy()">{{ user ? 'Save changes' : 'Create user' }}</button>
      </mat-dialog-actions>
    </form>
  `,
})
export class UserFormDialog {
  private readonly api = inject(UsersApi);
  private readonly dialog = inject(MatDialogRef);
  protected readonly user = inject<{ user?: UserDetail }>(MAT_DIALOG_DATA).user;
  protected readonly canAssign = inject(AuthService).can(Permissions.usersAssignRoles);
  protected readonly roleIds = signal<number[]>([]);
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly form = inject(FormBuilder).nonNullable.group({
    fullName: [this.user?.fullName ?? '', [Validators.required, Validators.pattern(/\S/)]],
    username: [{ value: this.user?.username ?? '', disabled: !!this.user }, [Validators.required, Validators.pattern(/^[A-Za-z0-9._-]{3,50}$/)]],
    email: [this.user?.email ?? '', [Validators.required, Validators.email]],
    phoneNumber: [this.user?.phoneNumber ?? '', Validators.pattern(/^\+?\d[\d -]{6,18}$/)],
  });

  protected save(): void {
    if (this.form.invalid) return this.form.markAllAsTouched();
    const { username, phoneNumber, ...rest } = this.form.getRawValue();
    const contact = { ...rest, phoneNumber: phoneNumber || null };
    const request: Observable<unknown> = this.user
      ? this.api.update(this.user.id, { ...contact, rowVersion: this.user.rowVersion })
      : this.api.create({ ...contact, username, roleIds: this.roleIds() });
    this.busy.set(true);
    this.error.set(null);
    request.pipe(finalize(() => this.busy.set(false))).subscribe({
      next: result => this.dialog.close(result ?? true),
      error: (e: unknown) => this.error.set(showErrorsOn(this.form, e)),
    });
  }
}
