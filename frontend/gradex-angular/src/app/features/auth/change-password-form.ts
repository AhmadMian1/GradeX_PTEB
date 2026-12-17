import { Component, inject, input, output, signal } from '@angular/core';
import { FormControl, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInput } from '@angular/material/input';
import { finalize } from 'rxjs';
import { AuthService } from '../../core/auth/auth.service';
import { showErrorsOn } from '../../core/http/api-error';
import { PasswordFields, newPasswordForm } from '../../shared/password-fields';

@Component({
  selector: 'gx-change-password-form',
  imports: [ReactiveFormsModule, MatFormFieldModule, MatInput, MatButtonModule, PasswordFields],
  template: `
    @if (error(); as message) { <p class="gx-alert error" role="alert">{{ message }}</p> }
    <form class="gx-form" (submit)="$event.preventDefault(); submit()">
      <mat-form-field><mat-label>{{ currentLabel() }}</mat-label><input matInput type="password" [formControl]="current" autocomplete="current-password"><mat-error>Enter your current password.</mat-error></mat-form-field>
      <gx-password-fields [form]="form" />
      <div><button mat-flat-button type="submit" [disabled]="busy()">Change password</button></div>
    </form>
  `,
  styles: `:host { display: grid; gap: 16px; }`,
})
export class ChangePasswordForm {
  private readonly auth = inject(AuthService);
  readonly currentLabel = input('Current password');
  readonly changed = output<void>();
  protected readonly current = new FormControl('', { nonNullable: true, validators: Validators.required });
  protected readonly form = newPasswordForm();
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);

  protected submit(): void {
    if (this.current.invalid || this.form.invalid) { this.current.markAsTouched(); this.form.markAllAsTouched(); return; }
    this.busy.set(true);
    this.error.set(null);
    this.auth.changePassword(this.current.value, this.form.getRawValue().newPassword).pipe(finalize(() => this.busy.set(false))).subscribe({
      next: () => { this.current.reset(); this.form.reset(); this.changed.emit(); },
      error: (e: unknown) => this.error.set(showErrorsOn(this.form, e)),
    });
  }
}
