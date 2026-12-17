import { Component, inject, signal } from '@angular/core';
import { FormControl, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInput } from '@angular/material/input';
import { RouterLink } from '@angular/router';
import { finalize } from 'rxjs';
import { AuthService } from '../../core/auth/auth.service';
import { ApiError } from '../../core/http/api-error';
import { CodeField, codeControl } from './code-field';

@Component({
  selector: 'gx-mfa-verify',
  imports: [ReactiveFormsModule, MatFormFieldModule, MatInput, MatButtonModule, RouterLink, CodeField],
  template: `
    <div class="gx-stack">
      <div>
        <h1>{{ recovery() ? 'Use a recovery code' : 'Enter your verification code' }}</h1>
        <p class="gx-muted">{{ recovery() ? 'Enter one of the codes you saved when you set up your authenticator. Each works once.' : 'Open Google Authenticator and enter the 6-digit code for GradeX.' }}</p>
      </div>
      @if (error(); as message) { <p class="gx-alert error" role="alert">{{ message }}</p> }
      <form class="gx-form" (submit)="$event.preventDefault(); submit()">
        @if (recovery()) {
          <mat-form-field><mat-label>Recovery code</mat-label><input matInput class="gx-code" [formControl]="recoveryCode" autocomplete="off" spellcheck="false" placeholder="XXXX-XXXX-XXXX"><mat-error>Enter a recovery code.</mat-error></mat-form-field>
        } @else { <gx-code-field [control]="code" /> }
        <button mat-flat-button type="submit" [disabled]="busy()">{{ busy() ? 'Checking…' : 'Verify and sign in' }}</button>
      </form>
      <div class="gx-row">
        <button mat-button type="button" (click)="recovery.set(!recovery()); error.set(null)">{{ recovery() ? 'Use an authenticator code' : 'I do not have my phone' }}</button>
        <a mat-button routerLink="/login">Start again</a>
      </div>
      @if (recovery()) { <p class="gx-muted gx-small">No recovery codes either? Ask your administrator to reset your authenticator.</p> }
    </div>
  `,
})
export class MfaVerify {
  private readonly auth = inject(AuthService);
  protected readonly code = codeControl();
  protected readonly recoveryCode = new FormControl('', { nonNullable: true, validators: Validators.required });
  protected readonly recovery = signal(false);
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);

  protected submit(): void {
    const control = this.recovery() ? this.recoveryCode : this.code;
    if (control.invalid) return control.markAsTouched();
    this.busy.set(true);
    this.error.set(null);
    (this.recovery() ? this.auth.useRecoveryCode(control.value) : this.auth.verifyMfa(control.value))
      .pipe(finalize(() => this.busy.set(false))).subscribe({
        next: session => this.auth.openSession(session),
        error: (e: unknown) => { this.error.set(ApiError.from(e).message); control.reset(); },
      });
  }
}
