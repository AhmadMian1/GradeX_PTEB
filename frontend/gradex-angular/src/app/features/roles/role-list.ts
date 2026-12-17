import { Component, inject } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatDialog } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIcon } from '@angular/material/icon';
import { MatSelectModule } from '@angular/material/select';
import { Router, RouterLink } from '@angular/router';
import { RolesApi } from '../../core/api/api.services';
import { RoleListItem } from '../../core/api/models';
import { Permissions } from '../../core/auth/permissions';
import { NotificationService } from '../../core/ui/notification.service';
import { Can } from '../../shared/can.directive';
import { Cell, Column, DataTable } from '../../shared/data-table';
import { PageHeader } from '../../shared/page-header';
import { PagedList } from '../../shared/paged-list';
import { SearchField } from '../../shared/search-field';
import { StatusChip } from '../../shared/status-chip';
import { RoleFormDialog } from './role-form-dialog';

@Component({
  selector: 'gx-role-list',
  imports: [PageHeader, DataTable, Cell, SearchField, StatusChip, Can, RouterLink, MatButtonModule, MatIcon, MatFormFieldModule, MatSelectModule],
  template: `
    <gx-page-header heading="Roles & permissions" description="A role is a set of permissions. Users can hold several roles.">
      <button *gxCan="P.rolesManage" mat-flat-button type="button" (click)="create()"><mat-icon>add</mat-icon>Create role</button>
    </gx-page-header>
    <section class="gx-card">
      <div class="gx-filters">
        <gx-search class="grow" label="Search roles" [value]="list.query()['search']" (search)="list.update({ search: $event })" />
        <mat-form-field subscriptSizing="dynamic"><mat-label>Status</mat-label>
          <mat-select [value]="list.query()['isActive'] ?? ''" (valueChange)="list.update({ isActive: $event })"><mat-option value="">Any status</mat-option><mat-option value="true">Active</mat-option><mat-option value="false">Inactive</mat-option></mat-select></mat-form-field>
        @if (list.filtered()) { <button mat-button type="button" (click)="list.clear()">Clear filters</button> }
      </div>
      <gx-data-table label="Roles" [list]="list" [columns]="columns" [clickable]="true" (rowClick)="open($event.id)">
        <ng-template gxCell="name" let-r><a [routerLink]="['/roles', r.id]" (click)="$event.stopPropagation()">{{ r.name }}</a><div class="gx-muted gx-small">{{ r.description }}</div></ng-template>
        <ng-template gxCell="isSystem" let-r>{{ r.isSystem ? 'System' : 'Custom' }}</ng-template>
        <ng-template gxCell="isActive" let-r><gx-status [tone]="r.isActive ? 'good' : 'neutral'">{{ r.isActive ? 'Active' : 'Inactive' }}</gx-status></ng-template>
      </gx-data-table>
    </section>
  `,
})
export class RoleList {
  private readonly api = inject(RolesApi);
  private readonly dialog = inject(MatDialog);
  private readonly router = inject(Router);
  private readonly notify = inject(NotificationService);
  protected readonly P = Permissions;
  protected readonly list = new PagedList<RoleListItem>(q => this.api.list(q));
  protected readonly columns: Column[] = [
    { key: 'name', label: 'Role' }, { key: 'isSystem', label: 'Type' }, { key: 'isActive', label: 'Status' },
    { key: 'userCount', label: 'Users', align: 'end' }, { key: 'permissionCount', label: 'Permissions', align: 'end' },
  ];

  protected open(id: number): void { void this.router.navigate(['/roles', id]); }
  protected create(): void {
    this.dialog.open<RoleFormDialog, unknown, { id: number }>(RoleFormDialog, { data: {}, width: '480px' }).afterClosed().subscribe(created => {
      if (!created) return;
      this.notify.success('Role created. Now choose its permissions.');
      this.open(created.id);
    });
  }
}
