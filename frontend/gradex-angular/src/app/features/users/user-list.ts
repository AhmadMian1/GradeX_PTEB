import { DatePipe } from '@angular/common';
import { Component, inject } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatDialog } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIcon } from '@angular/material/icon';
import { MatSelectModule } from '@angular/material/select';
import { Router, RouterLink } from '@angular/router';
import { catchError, of } from 'rxjs';
import { RolesApi, UsersApi } from '../../core/api/api.services';
import { TemporaryPassword, UserListItem } from '../../core/api/models';
import { Permissions } from '../../core/auth/permissions';
import { DATE_TIME } from '../../shared/audit-activity';
import { Can } from '../../shared/can.directive';
import { Cell, Column, DataTable } from '../../shared/data-table';
import { DialogService } from '../../shared/dialogs';
import { PageHeader } from '../../shared/page-header';
import { PagedList } from '../../shared/paged-list';
import { SearchField } from '../../shared/search-field';
import { UserFormDialog } from './user-form-dialog';
import { UserStatus } from './user-status';

@Component({
  selector: 'gx-user-list',
  imports: [PageHeader, DataTable, Cell, SearchField, UserStatus, Can, DatePipe, RouterLink, MatButtonModule, MatIcon, MatFormFieldModule, MatSelectModule],
  template: `
    <gx-page-header heading="Users" description="Staff and student accounts, their roles and sign-in status.">
      <button *gxCan="P.usersCreate" mat-flat-button type="button" (click)="create()"><mat-icon>person_add</mat-icon>Create user</button>
    </gx-page-header>
    <section class="gx-card">
      <div class="gx-filters">
        <gx-search class="grow" label="Search name, username or email" [value]="list.query()['search']" (search)="list.update({ search: $event })" />
        <mat-form-field subscriptSizing="dynamic"><mat-label>Role</mat-label>
          <mat-select [value]="list.query()['roleId'] ?? ''" (valueChange)="list.update({ roleId: $event })">
            <mat-option value="">All roles</mat-option>
            @for (role of roles(); track role.id) { <mat-option [value]="role.id + ''">{{ role.name }}</mat-option> }
          </mat-select></mat-form-field>
        <mat-form-field subscriptSizing="dynamic"><mat-label>Status</mat-label>
          <mat-select [value]="list.query()['status'] ?? ''" (valueChange)="list.update({ status: $event })">
            <mat-option value="">Any status</mat-option><mat-option value="active">Active</mat-option><mat-option value="inactive">Inactive</mat-option><mat-option value="locked">Locked</mat-option>
          </mat-select></mat-form-field>
        @if (list.filtered()) { <button mat-button type="button" (click)="list.clear()">Clear filters</button> }
      </div>
      <gx-data-table label="Users" [list]="list" [columns]="columns" emptyText="No users yet" [clickable]="true" (rowClick)="open($event)">
        <ng-template gxCell="fullName" let-u><a [routerLink]="['/users', u.id]" (click)="$event.stopPropagation()">{{ u.fullName }}</a><div class="gx-muted gx-small">{{ u.username }}</div></ng-template>
        <ng-template gxCell="roles" let-u>{{ names(u) || 'No role' }}</ng-template>
        <ng-template gxCell="status" let-u><gx-user-status [user]="u" /></ng-template>
        <ng-template gxCell="mfaEnabled" let-u>{{ u.mfaEnabled ? 'Set up' : 'Not set up' }}</ng-template>
        <ng-template gxCell="lastLoginAt" let-u>{{ u.lastLoginAt ? (u.lastLoginAt | date: dateTime) : 'Never' }}</ng-template>
      </gx-data-table>
    </section>
  `,
})
export class UserList {
  private readonly api = inject(UsersApi);
  private readonly dialog = inject(MatDialog);
  private readonly dialogs = inject(DialogService);
  private readonly router = inject(Router);
  protected readonly P = Permissions;
  protected readonly dateTime = DATE_TIME;
  protected readonly list = new PagedList<UserListItem>(q => this.api.list(q), { sortBy: 'fullName' });
  protected readonly roles = toSignal(inject(RolesApi).options().pipe(catchError(() => of([]))), { initialValue: [] });
  protected readonly columns: Column[] = [
    { key: 'fullName', label: 'Name', sortable: true }, { key: 'email', label: 'Email', sortable: true }, { key: 'roles', label: 'Roles' },
    { key: 'status', label: 'Status' }, { key: 'mfaEnabled', label: 'Authenticator' }, { key: 'lastLoginAt', label: 'Last sign-in', sortable: true },
  ];

  protected names(user: UserListItem): string { return user.roles.map(r => r.name).join(', '); }
  protected open(user: UserListItem): void { void this.router.navigate(['/users', user.id]); }

  protected create(): void {
    this.dialog.open<UserFormDialog, unknown, TemporaryPassword>(UserFormDialog, { data: {}, width: '560px' }).afterClosed().subscribe(created => {
      if (!created) return;
      this.list.reload();
      this.dialogs.showTemporaryPassword(created.username, created.temporaryPassword);
    });
  }
}
