import { Component, inject } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatSelectModule } from '@angular/material/select';
import { Router, RouterLink } from '@angular/router';
import { RolesApi } from '../../core/api/api.services';
import { RoleListItem } from '../../core/api/models';
import { Cell, Column, DataTable } from '../../shared/data-table';
import { PageHeader } from '../../shared/page-header';
import { PagedList } from '../../shared/paged-list';
import { SearchField } from '../../shared/search-field';
import { StatusChip } from '../../shared/status-chip';

@Component({
  selector: 'gx-role-list',
  imports: [PageHeader, DataTable, Cell, SearchField, StatusChip, RouterLink, MatButtonModule, MatFormFieldModule, MatSelectModule],
  template: `
    <gx-page-header heading="Roles & permissions"
      description="GradeX has two staff roles, Super Admin and Exam Admin, and the Student role for published results. Every Exam Admin does all examination work and checking; a Super Admin gives every approval." />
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
  private readonly router = inject(Router);
  protected readonly list = new PagedList<RoleListItem>(q => this.api.list(q));
  protected readonly columns: Column[] = [
    { key: 'name', label: 'Role' }, { key: 'isSystem', label: 'Type' }, { key: 'isActive', label: 'Status' },
    { key: 'userCount', label: 'Users', align: 'end' }, { key: 'permissionCount', label: 'Permissions', align: 'end' },
  ];

  protected open(id: number): void { void this.router.navigate(['/roles', id]); }
}
