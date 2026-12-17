import { Component, inject } from '@angular/core';
import { MatButton } from '@angular/material/button';
import { Router } from '@angular/router';
import { AuthService } from '../../core/auth/auth.service';
import { NotificationService } from '../../core/ui/notification.service';
import { ChangePasswordForm } from './change-password-form';

@Component({
  selector: 'gx-first-password',
  imports: [ChangePasswordForm, MatButton],
  template: `
    <div class="gx-stack">
      <div><h1>Choose your own password</h1><p class="gx-muted">You signed in with a temporary password. Replace it to continue.</p></div>
      <gx-change-password-form currentLabel="Temporary password" (changed)="done()" />
      <div><button mat-button type="button" (click)="auth.logout()">Sign out</button></div>
    </div>
  `,
})
export class FirstPassword {
  protected readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  private readonly notify = inject(NotificationService);

  /** Permissions were withheld until now, so fetch them before entering the app. */
  protected done(): void {
    this.auth.refresh().subscribe(() => {
      this.notify.success('Password changed.');
      void this.router.navigateByUrl(this.auth.homeUrl());
    });
  }
}
