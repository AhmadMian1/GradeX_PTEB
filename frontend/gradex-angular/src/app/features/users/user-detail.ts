import { DatePipe } from '@angular/common';
import { Component, OnDestroy, computed, effect, inject, input, numberAttribute } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatDialog } from '@angular/material/dialog';
import { MatIcon } from '@angular/material/icon';
import { Observable, switchMap } from 'rxjs';
import { UsersApi } from '../../core/api/api.services';
import { AuditLog, UserDetail } from '../../core/api/models';
import { AuthService } from '../../core/auth/auth.service';
import { Permissions } from '../../core/auth/permissions';
import { ApiError } from '../../core/http/api-error';
import { NotificationService } from '../../core/ui/notification.service';
import { BreadcrumbService } from '../../layout/breadcrumbs';
import { AuditLabelPipe, DATE_TIME } from '../../shared/audit-activity';
import { Can } from '../../shared/can.directive';
import { Cell, Column, DataTable } from '../../shared/data-table';
import { ConfirmOptions, DialogService } from '../../shared/dialogs';
import { PageHeader } from '../../shared/page-header';
import { PagedList } from '../../shared/paged-list';
import { StateMessage } from '../../shared/state-message';
import { StatusChip } from '../../shared/status-chip';
import { UserFormDialog } from './user-form-dialog';
import { UserRolesDialog } from './user-roles-dialog';
import { UserStatus } from './user-status';
import { UserPermissionsCard } from './user-permissions';
import { Router } from '@angular/router';


@Component({
  selector: 'gx-user-detail',
  imports: [PageHeader, StateMessage, UserStatus, StatusChip, DataTable, Cell, Can, DatePipe, AuditLabelPipe, MatButtonModule, MatIcon, UserPermissionsCard],
  templateUrl: './user-detail.html',
  styles: `.head { padding: 16px 20px 0; } .actions { border-top: 1px solid var(--gx-line); margin-top: 20px; padding-top: 16px; } .danger { color: var(--gx-status-bad-text); }`,
})
export class UserDetailPage implements OnDestroy {
  private readonly api = inject(UsersApi);
  private readonly auth = inject(AuthService);
  private readonly dialog = inject(MatDialog);
  private readonly dialogs = inject(DialogService);
  private readonly notify = inject(NotificationService);
  private readonly breadcrumb = inject(BreadcrumbService);
  private readonly router = inject(Router);
  readonly id = input.required({ transform: numberAttribute });

  protected readonly P = Permissions;
  protected readonly dateTime = DATE_TIME;
  protected readonly user = rxResource({ params: () => this.id(), stream: ({ params }) => this.api.get(params) });
  protected readonly errorText = computed(() => this.user.error() ? ApiError.from(this.user.error()).message : null);
  protected readonly isSelf = computed(() => this.id() === this.auth.user()?.id);
  protected readonly activity = this.auth.can(Permissions.usersViewActivity)
    ? new PagedList<AuditLog>(q => this.api.activity(this.id(), { page: q.page, pageSize: q.pageSize })) : null;
  protected readonly activityColumns: Column[] = [
    { key: 'occurredAt', label: 'When' }, { key: 'action', label: 'Action' }, { key: 'description', label: 'Details' },
    { key: 'actorName', label: 'By' }, { key: 'ipAddress', label: 'IP address' },
  ];

  constructor() {
    effect(() => this.breadcrumb.current.set(this.user.hasValue() ? this.user.value().fullName : null));
  }
  ngOnDestroy(): void { this.breadcrumb.current.set(null); }

  protected isExamAdmin(user: UserDetail): boolean { return user.roles.some(r => r.id === 2) && !this.isSuperAdmin(user); }
  protected isSuperAdmin(user: UserDetail): boolean { return user.roles.some(r => r.id === 1); }

  /** Deletes an unused account. One with work can only be deactivated, which is offered instead. */
  protected remove(user: UserDetail): void {
    this.dialogs.confirm({ title: 'Delete this account?', message: `${user.fullName} (${user.username}) will be removed for good. This works only for an account that has never done any work; otherwise you can deactivate it.`, confirm: 'Delete', destructive: true })
      .pipe(switchMap(() => this.api.delete(user.id))).subscribe({
        next: () => { this.notify.success(`${user.fullName} was deleted.`); void this.router.navigate(['/users']); },
        error: (e: unknown) => {
          const error = ApiError.from(e);
          if (error.status !== 422 || !user.isActive) { this.notify.error(error.message); return; }
          this.confirmThen({ title: 'This account cannot be deleted', message: `${error.message} Deactivate it now?`, confirm: 'Deactivate', destructive: true },
            () => this.api.setStatus(user.id, false), 'Account deactivated.');
        },
      });
  }

  protected roleNames(user: UserDetail): string { return user.roles.map(r => r.name).join(', ') || 'No role'; }

  protected edit(user: UserDetail): void {
    this.dialog.open(UserFormDialog, { data: { user }, width: '560px' }).afterClosed()
      .subscribe(saved => { if (saved) this.changed('Changes saved.'); });
  }
  protected editRoles(user: UserDetail): void {
    this.dialog.open(UserRolesDialog, { data: user, width: '560px' }).afterClosed()
      .subscribe(saved => { if (saved) this.changed('Roles updated.'); });
  }
  protected setStatus(user: UserDetail, isActive: boolean): void {
    this.confirmThen(isActive
      ? { title: 'Activate this account?', message: `${user.fullName} will be able to sign in again.`, confirm: 'Activate' }
      : { title: 'Deactivate this account?', message: `${user.fullName} will be signed out now and cannot sign in until the account is activated again. Their records are kept.`, confirm: 'Deactivate', destructive: true },
      () => this.api.setStatus(user.id, isActive), isActive ? 'Account activated.' : 'Account deactivated.');
  }
  protected unlock(user: UserDetail): void {
    this.api.unlock(user.id).subscribe({ next: () => this.changed('Account unlocked.'), error: () => undefined });
  }
  protected resetMfa(user: UserDetail): void {
    this.confirmThen({ title: 'Reset the authenticator?', message: `First make sure this request really comes from ${user.fullName}. They will be signed out and must set up a new authenticator at the next sign-in.`, confirm: 'Reset authenticator', destructive: true },
      () => this.api.resetMfa(user.id), 'Authenticator reset.');
  }
  protected resetPassword(user: UserDetail): void {
    this.dialogs.confirm({ title: 'Reset the password?', message: `${user.fullName} will be signed out and will need the temporary password you are about to receive.`, confirm: 'Reset password', destructive: true })
      .pipe(switchMap(() => this.api.resetPassword(user.id))).subscribe({
        next: result => { this.changed('Password reset.'); this.dialogs.showTemporaryPassword(result.username, result.temporaryPassword); },
        error: () => undefined, // already shown by the interceptor
      });
  }

  private confirmThen(options: ConfirmOptions, action: () => Observable<unknown>, done: string): void {
    this.dialogs.confirm(options).pipe(switchMap(action)).subscribe({ next: () => this.changed(done), error: () => undefined });
  }
  private changed(message: string): void {
    this.notify.success(message);
    this.user.reload();
    this.activity?.reload();
  }
}
