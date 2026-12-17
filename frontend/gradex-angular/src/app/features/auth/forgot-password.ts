import { Component, inject, signal } from '@angular/core';
import { FormControl, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInput } from '@angular/material/input';
import { RouterLink } from '@angular/router';
import { finalize } from 'rxjs';
import { AuthService } from '../../core/auth/auth.service';
import { ApiError } from '../../core/http/api-error';

@Component({
  selector: 'gx-forgot-password',
  imports: [ReactiveFormsModule, MatFormFieldModule, MatInput, MatButtonModule, RouterLink],
  template: `
    <div class="gx-stack">
      @if (sent()) {
        <h1>Check your email</h1>
        <p role="status">If an active account matches, a reset link is on its way. It works once and expires in 30 minutes.</p>
        <p class="gx-muted">Nothing after a few minutes? Check the spam folder, or ask your administrator to reset your password.</p>
      } @else {
        <div><h1>Forgot your password?</h1><p class="gx-muted">We will email a reset link to the address on your account.</p></div>
        @if (error(); as message) { <p class="gx-alert error" role="alert">{{ message }}</p> }
        <form class="gx-form" (submit)="$event.preventDefault(); submit()">
          <mat-form-field><mat-label>Username or email</mat-label><input matInput [formControl]="account" autocomplete="username" autocapitalize="none" maxlength="256"><mat-error>Enter your username or email.</mat-error></mat-form-field>
          <button mat-flat-button type="submit" [disabled]="busy()">Send reset link</button>
        </form>
      }
      <a routerLink="/login">Back to sign in</a>
    </div>
  `,
})
export class ForgotPassword {
  private readonly auth = inject(AuthService);
  protected readonly account = new FormControl('', { nonNullable: true, validators: Validators.required });
  protected readonly sent = signal(false);
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);

  protected submit(): void {
    if (this.account.invalid) return this.account.markAsTouched();
    this.busy.set(true);
    this.auth.forgotPassword(this.account.value).pipe(finalize(() => this.busy.set(false))).subscribe({
      next: () => this.sent.set(true), error: (e: unknown) => this.error.set(ApiError.from(e).message),
    });
  }
}
