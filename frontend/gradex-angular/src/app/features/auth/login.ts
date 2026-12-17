import { Component, computed, inject, input, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIcon } from '@angular/material/icon';
import { MatInput } from '@angular/material/input';
import { Router, RouterLink } from '@angular/router';
import { finalize } from 'rxjs';
import { AuthService } from '../../core/auth/auth.service';
import { ApiError } from '../../core/http/api-error';

const NOTICES: Record<string, string> = {
  signedOut: 'You have signed out.',
  expired: 'Your session has ended. Sign in to continue where you left off.',
  idle: 'You were signed out because the session was idle.',
  passwordReset: 'Your password has been changed. Sign in with the new one.',
};

@Component({
  selector: 'gx-login',
  imports: [ReactiveFormsModule, MatFormFieldModule, MatInput, MatButtonModule, MatIcon, RouterLink],
  template: `
    <div class="gx-stack">
      <div><h1>Welcome back</h1><p class="gx-muted">Use the account issued by your administrator.</p></div>
      @if (error(); as message) { <p class="gx-alert error" role="alert">{{ message }}</p> }
      @else if (notice(); as message) { <p class="gx-alert info" role="status">{{ message }}</p> }
      <form class="gx-form" [formGroup]="form" (ngSubmit)="submit()">
        <mat-form-field>
          <mat-label>Username</mat-label>
          <mat-icon matIconPrefix>person</mat-icon>
          <input matInput formControlName="username" autocomplete="username" autocapitalize="none" spellcheck="false">
          <mat-error>Enter your username.</mat-error>
        </mat-form-field>
        <mat-form-field>
          <mat-label>Password</mat-label>
          <mat-icon matIconPrefix>lock</mat-icon>
          <input matInput formControlName="password" [type]="visible() ? 'text' : 'password'" autocomplete="current-password">
          <button mat-icon-button matSuffix type="button" (click)="visible.set(!visible())" [attr.aria-label]="visible() ? 'Hide password' : 'Show password'"><mat-icon>{{ visible() ? 'visibility_off' : 'visibility' }}</mat-icon></button>
          <mat-error>Enter your password.</mat-error>
        </mat-form-field>
        <a class="forgot" routerLink="/forgot-password">Forgot password?</a>
        <button mat-flat-button type="submit" [disabled]="busy()">{{ busy() ? 'Checking…' : 'Sign in' }}@if (!busy()) {<mat-icon iconPositionEnd>arrow_forward</mat-icon>}</button>
      </form>
    </div>
  `,
  styles: `.forgot { justify-self: end; margin: -4px 0 12px; }`,
})
export class Login {
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  readonly reason = input<string>();
  readonly returnUrl = input<string>();

  protected readonly form = inject(FormBuilder).nonNullable.group({ username: ['', Validators.required], password: ['', Validators.required] });
  protected readonly busy = signal(false);
  protected readonly visible = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly notice = computed(() => NOTICES[this.reason() ?? ''] ?? null);

  protected submit(): void {
    if (this.form.invalid) return this.form.markAllAsTouched();
    this.busy.set(true);
    this.error.set(null);
    const { username, password } = this.form.getRawValue();
    this.auth.login(username, password, this.returnUrl() ?? null).pipe(finalize(() => this.busy.set(false))).subscribe({
      next: result => void this.router.navigateByUrl(result.nextStep === 'enroll' ? '/login/setup' : '/login/verify'),
      error: (e: unknown) => this.error.set(ApiError.from(e).message),
    });
  }
}
