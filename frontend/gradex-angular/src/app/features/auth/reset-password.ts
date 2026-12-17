import { Component, inject, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { finalize } from 'rxjs';
import { AuthService } from '../../core/auth/auth.service';
import { showErrorsOn } from '../../core/http/api-error';
import { PasswordFields, newPasswordForm } from '../../shared/password-fields';

@Component({
  selector: 'gx-reset-password',
  imports: [MatButtonModule, RouterLink, PasswordFields],
  template: `
    <div class="gx-stack">
      <h1>Choose a new password</h1>
      @if (!token) { <p class="gx-alert error" role="alert">This page needs the link from your reset email.</p> }
      @else {
        @if (error(); as message) { <p class="gx-alert error" role="alert">{{ message }}</p> }
        <form class="gx-form" (submit)="$event.preventDefault(); submit()">
          <gx-password-fields [form]="form" />
          <button mat-flat-button type="submit" [disabled]="busy()">Save new password</button>
        </form>
      }
      <a routerLink="/forgot-password">Request a new link</a>
    </div>
  `,
})
export class ResetPassword {
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  protected readonly token = inject(ActivatedRoute).snapshot.fragment;
  protected readonly form = newPasswordForm();
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);

  protected submit(): void {
    if (this.form.invalid) return this.form.markAllAsTouched();
    this.busy.set(true);
    this.auth.resetPassword(this.token!, this.form.getRawValue().newPassword).pipe(finalize(() => this.busy.set(false))).subscribe({
      next: () => void this.router.navigate(['/login'], { queryParams: { reason: 'passwordReset' } }),
      error: (e: unknown) => this.error.set(showErrorsOn(this.form, e)),
    });
  }
}
