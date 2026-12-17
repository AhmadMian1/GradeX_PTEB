import { DatePipe } from '@angular/common';
import { Component, inject, signal } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { finalize } from 'rxjs';
import { AuthService } from '../../core/auth/auth.service';
import { ApiError } from '../../core/http/api-error';
import { NotificationService } from '../../core/ui/notification.service';
import { DATE_TIME } from '../../shared/audit-activity';
import { PageHeader } from '../../shared/page-header';
import { SecretBox } from '../../shared/secret-box';
import { StateMessage } from '../../shared/state-message';
import { ChangePasswordForm } from '../auth/change-password-form';
import { CodeField, codeControl } from '../auth/code-field';

@Component({
  selector: 'gx-account',
  imports: [PageHeader, StateMessage, DatePipe, MatButtonModule, ChangePasswordForm, CodeField, SecretBox],
  template: `
    <gx-page-header heading="My account" description="Your details and sign-in security." />
    @if (account.error()) { <div class="gx-card"><gx-state icon="cloud_off" heading="Your account could not be loaded" [retryable]="true" (retry)="account.reload()" /></div> }
    @else if (account.value(); as a) {
      <div class="gx-stack">
        <section class="gx-card gx-card-pad">
          <dl class="gx-facts">
            <div><dt>Name</dt><dd>{{ a.fullName }}</dd></div><div><dt>Username</dt><dd>{{ a.username }}</dd></div>
            <div><dt>Email</dt><dd>{{ a.email }}</dd></div><div><dt>Phone</dt><dd>{{ a.phoneNumber ?? 'Not given' }}</dd></div>
            <div><dt>Roles</dt><dd>{{ a.roles.join(', ') || 'No role' }}</dd></div>
            <div><dt>Last sign-in</dt><dd>{{ a.lastLoginAt | date: dateTime }}</dd></div>
            <div><dt>Password changed</dt><dd>{{ a.passwordChangedAt | date: dateTime }}</dd></div>
          </dl>
          <p class="gx-muted gx-small note">To correct these details, contact your administrator.</p>
        </section>
        <div class="two">
          <section class="gx-card gx-card-pad gx-stack"><div><h2>Change password</h2><p class="gx-muted gx-small">Other devices will be signed out.</p></div><gx-change-password-form (changed)="passwordChanged()" /></section>
          <section class="gx-card gx-card-pad gx-stack">
            <div><h2>Recovery codes</h2><p class="gx-muted gx-small">Use one to sign in when you do not have your phone.</p></div>
            @if (codes(); as list) {
              <p class="gx-alert">Save these now. They are shown only once, and your old codes no longer work.</p>
              <gx-secret-box [lines]="list" fileName="gradex-recovery-codes.txt" />
              <div><button mat-button type="button" (click)="codes.set(null)">I have saved them</button></div>
            } @else {
              <p [class.gx-alert]="a.recoveryCodesRemaining < 3">{{ a.recoveryCodesRemaining }} of 10 codes left.</p>
              @if (error(); as message) { <p class="gx-alert error" role="alert">{{ message }}</p> }
              <form class="gx-form" (submit)="$event.preventDefault(); regenerate()">
                <p class="gx-small">To replace them, confirm with your authenticator.</p>
                <gx-code-field [control]="code" />
                <div><button mat-stroked-button type="submit" [disabled]="busy()">Create new codes</button></div>
              </form>
            }
          </section>
        </div>
      </div>
    } @else { <div class="gx-card"><gx-state icon="hourglass_empty" heading="Loading…" /></div> }
  `,
  styles: `.note { margin-top: 18px; } .two { display: grid; grid-template-columns: repeat(auto-fit, minmax(min(340px, 100%), 1fr)); gap: 20px; align-items: start; }`,
})
export class AccountPage {
  private readonly auth = inject(AuthService);
  private readonly notify = inject(NotificationService);
  protected readonly dateTime = DATE_TIME;
  protected readonly account = rxResource({ stream: () => this.auth.myAccount() });
  protected readonly code = codeControl();
  protected readonly codes = signal<string[] | null>(null);
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);

  protected passwordChanged(): void {
    this.notify.success('Password changed. Other devices were signed out.');
    this.account.reload();
  }
  protected regenerate(): void {
    if (this.code.invalid) return this.code.markAsTouched();
    this.busy.set(true);
    this.error.set(null);
    this.auth.regenerateRecoveryCodes(this.code.value).pipe(finalize(() => { this.busy.set(false); this.code.reset(); })).subscribe({
      next: codes => { this.codes.set(codes); this.account.reload(); },
      error: (e: unknown) => this.error.set(ApiError.from(e).message),
    });
  }
}
