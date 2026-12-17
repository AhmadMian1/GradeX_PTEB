import { Component, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInput } from '@angular/material/input';
import { MatSlideToggle } from '@angular/material/slide-toggle';
import { Observable, finalize } from 'rxjs';
import { RolesApi } from '../../core/api/api.services';
import { RoleDetail } from '../../core/api/models';
import { showErrorsOn } from '../../core/http/api-error';

@Component({
  selector: 'gx-role-form-dialog',
  imports: [ReactiveFormsModule, MatDialogModule, MatFormFieldModule, MatInput, MatButtonModule, MatSlideToggle],
  template: `
    <h2 mat-dialog-title>{{ role ? 'Edit role' : 'Create role' }}</h2>
    <form [formGroup]="form" (ngSubmit)="save()">
      <mat-dialog-content class="gx-form">
        @if (error(); as message) { <p class="gx-alert error" role="alert">{{ message }}</p> }
        <mat-form-field><mat-label>Role name</mat-label><input matInput formControlName="name" maxlength="100">
          @if (role?.isSystem) { <mat-hint>System roles cannot be renamed or deactivated.</mat-hint> }
          <mat-error>{{ form.controls.name.getError('server') ?? 'Enter a role name.' }}</mat-error></mat-form-field>
        <mat-form-field><mat-label>Description (optional)</mat-label><textarea matInput formControlName="description" rows="3" maxlength="300"></textarea></mat-form-field>
        @if (role && !role.isSystem) { <mat-slide-toggle formControlName="isActive">Active</mat-slide-toggle><p class="gx-muted gx-small">An inactive role gives its {{ role.userCount }} users no permissions.</p> }
      </mat-dialog-content>
      <mat-dialog-actions align="end"><button mat-button mat-dialog-close type="button">Cancel</button><button mat-flat-button type="submit" [disabled]="busy()">{{ role ? 'Save changes' : 'Create role' }}</button></mat-dialog-actions>
    </form>
  `,
})
export class RoleFormDialog {
  private readonly api = inject(RolesApi);
  private readonly dialog = inject(MatDialogRef);
  protected readonly role = inject<{ role?: RoleDetail }>(MAT_DIALOG_DATA).role;
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly form = inject(FormBuilder).nonNullable.group({
    name: [{ value: this.role?.name ?? '', disabled: !!this.role?.isSystem }, [Validators.required, Validators.pattern(/\S/)]],
    description: [this.role?.description ?? ''],
    isActive: [this.role?.isActive ?? true],
  });

  protected save(): void {
    if (this.form.invalid) return this.form.markAllAsTouched();
    const { name, description, isActive } = this.form.getRawValue();
    const request: Observable<unknown> = this.role
      ? this.api.update(this.role.id, { name, description: description || null, isActive, rowVersion: this.role.rowVersion })
      : this.api.create({ name, description: description || null });
    this.busy.set(true);
    this.error.set(null);
    request.pipe(finalize(() => this.busy.set(false))).subscribe({
      next: result => this.dialog.close(result ?? true),
      error: (e: unknown) => this.error.set(showErrorsOn(this.form, e)),
    });
  }
}
