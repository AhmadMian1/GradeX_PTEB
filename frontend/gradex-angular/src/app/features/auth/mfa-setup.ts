import { Component, inject, signal } from '@angular/core';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatCheckbox } from '@angular/material/checkbox';
import { RouterLink } from '@angular/router';
import { finalize } from 'rxjs';
import { MfaEnrollment, Session } from '../../core/api/models';
import { AuthService } from '../../core/auth/auth.service';
import { ApiError } from '../../core/http/api-error';
import { SecretBox } from '../../shared/secret-box';
import { CodeField, codeControl } from './code-field';

@Component({
  selector: 'gx-mfa-setup',
  imports: [ReactiveFormsModule, MatButtonModule, MatCheckbox, SecretBox, CodeField, RouterLink],
  template: `
    <div class="gx-stack">
      @if (done(); as result) {
        <div><h1>Save your recovery codes</h1><p class="gx-muted">If you lose your phone, each code lets you sign in once. Keep them somewhere safe, away from your phone.</p></div>
        <gx-secret-box [lines]="result.recoveryCodes" fileName="gradex-recovery-codes.txt" />
        <mat-checkbox [formControl]="saved">I have saved these codes</mat-checkbox>
        <button mat-flat-button type="button" [disabled]="!saved.value" (click)="finish(result.session)">Continue to GradeX</button>
      } @else {
        <div><h1>Set up your authenticator</h1><p class="gx-muted">GradeX asks for a code from your phone every time you sign in.</p></div>
        @if (error(); as message) { <p class="gx-alert error" role="alert">{{ message }}</p> }
        @if (enrollment(); as setup) {
          <ol>
            <li>Install <strong>Google Authenticator</strong> on your phone.</li>
            <li>In the app, tap <strong>+</strong> and scan this code.
              <img [src]="setup.qrCodeDataUrl" width="196" height="196" alt="QR code for the authenticator app">
              <details><summary>Cannot scan it?</summary><p class="gx-small">Choose “Enter a setup key”, name it GradeX and type this key:</p><p class="gx-code key">{{ setup.manualKey }}</p></details>
            </li>
            <li>Enter the 6-digit code the app shows.
              <form class="gx-form" (submit)="$event.preventDefault(); confirm()"><gx-code-field [control]="code" /><button mat-flat-button type="submit" [disabled]="busy()">{{ busy() ? 'Checking…' : 'Confirm code' }}</button></form>
            </li>
          </ol>
        }
        <a routerLink="/login">Start again</a>
      }
    </div>
  `,
  styles: `
    ol { margin: 0; padding-left: 20px; display: grid; gap: 16px; }
    li::marker { font-weight: 650; color: var(--gx-accent-text); }
    img { display: block; margin: 12px 0 8px; border: 1px solid var(--gx-line); border-radius: var(--gx-radius); background: #fff; }
    summary { cursor: pointer; color: var(--gx-primary); font-size: 14px; }
    .key { margin-top: 6px; user-select: all; overflow-wrap: anywhere; }
    form { margin-top: 12px; }
  `,
})
export class MfaSetup {
  private readonly auth = inject(AuthService);
  protected readonly code = codeControl();
  protected readonly saved = new FormControl(false, { nonNullable: true });
  protected readonly enrollment = signal<MfaEnrollment | null>(null);
  protected readonly done = signal<{ session: Session; recoveryCodes: string[] } | null>(null);
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);

  constructor() {
    this.auth.startEnrollment().subscribe({ next: e => this.enrollment.set(e), error: (e: unknown) => this.error.set(ApiError.from(e).message) });
  }

  protected confirm(): void {
    if (this.code.invalid) return this.code.markAsTouched();
    this.busy.set(true);
    this.error.set(null);
    this.auth.confirmEnrollment(this.code.value).pipe(finalize(() => this.busy.set(false))).subscribe({
      next: result => this.done.set(result),
      error: (e: unknown) => { this.error.set(ApiError.from(e).message); this.code.reset(); },
    });
  }

  protected finish(session: Session): void { this.auth.openSession(session); }
}
