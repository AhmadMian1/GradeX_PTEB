import { DatePipe } from '@angular/common';
import { Component, computed, inject } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatDialog } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIcon } from '@angular/material/icon';
import { MatInput } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { catchError, of } from 'rxjs';
import { AuditApi } from '../../core/api/api.services';
import { AuditLog } from '../../core/api/models';
import { AuditLabelPipe, DATE_TIME } from '../../shared/audit-activity';
import { Cell, Column, DataTable } from '../../shared/data-table';
import { PageHeader } from '../../shared/page-header';
import { ListQuery, PagedList } from '../../shared/paged-list';
import { SearchField } from '../../shared/search-field';
import { StatusChip } from '../../shared/status-chip';
import { AuditDetailDialog } from './audit-detail-dialog';

/** Local midnight of a yyyy-mm-dd date as an instant. Dates in the filter mean the reader's own days. */
export function dayStart(date: string | undefined, addDays = 0): string | null {
  const [y, m, d] = (date ?? '').split('-').map(Number);
  return y && m && d ? new Date(y, m - 1, d + addDays).toISOString() : null;
}

@Component({
  selector: 'gx-audit-log-list',
  imports: [PageHeader, DataTable, Cell, SearchField, StatusChip, DatePipe, AuditLabelPipe, MatButtonModule, MatIcon, MatInput, MatFormFieldModule, MatSelectModule],
  template: `
    <gx-page-header heading="Audit log" description="A permanent record of sign-ins and administrative changes. Entries cannot be edited or deleted.">
      <button mat-stroked-button type="button" (click)="list.reload()"><mat-icon>refresh</mat-icon>Refresh</button>
    </gx-page-header>
    <section class="gx-card">
      <div class="gx-filters">
        <gx-search class="grow" label="Search user, details or IP address" [value]="q()['search']" (search)="list.update({ search: $event })" />
        <mat-form-field subscriptSizing="dynamic"><mat-label>Action</mat-label><mat-select [value]="q()['action'] ?? ''" (valueChange)="list.update({ action: $event })"><mat-option value="">All actions</mat-option>@for (a of actions(); track a) { <mat-option [value]="a">{{ a | auditLabel }}</mat-option> }</mat-select></mat-form-field>
        <mat-form-field subscriptSizing="dynamic"><mat-label>Result</mat-label><mat-select [value]="q()['succeeded'] ?? ''" (valueChange)="list.update({ succeeded: $event })"><mat-option value="">Any result</mat-option><mat-option value="true">Succeeded</mat-option><mat-option value="false">Failed</mat-option></mat-select></mat-form-field>
        <mat-form-field subscriptSizing="dynamic" floatLabel="always"><mat-label>From date</mat-label><input matInput type="date" [value]="q()['from'] ?? ''" [max]="q()['to'] ?? ''" (change)="list.update({ from: $any($event.target).value })"></mat-form-field>
        <mat-form-field subscriptSizing="dynamic" floatLabel="always"><mat-label>To date</mat-label><input matInput type="date" [value]="q()['to'] ?? ''" [min]="q()['from'] ?? ''" (change)="list.update({ to: $any($event.target).value })"></mat-form-field>
        @if (list.filtered()) { <button mat-button type="button" (click)="list.clear()">Clear filters</button> }
      </div>
      <gx-data-table label="Audit entries" [list]="list" [columns]="columns" [clickable]="true" (rowClick)="open($event)">
        <ng-template gxCell="occurredAt" let-a><button class="gx-link gx-nowrap" type="button" (click)="$event.stopPropagation(); open(a)" [attr.aria-label]="'Open entry ' + a.id">{{ a.occurredAt | date: dateTime }}</button></ng-template>
        <ng-template gxCell="action" let-a>{{ a.action | auditLabel }}</ng-template>
        <ng-template gxCell="succeeded" let-a><gx-status [tone]="a.succeeded ? 'good' : 'bad'">{{ a.succeeded ? 'Succeeded' : 'Failed' }}</gx-status></ng-template>
      </gx-data-table>
    </section>
  `,
})
export class AuditLogList {
  private readonly api = inject(AuditApi);
  private readonly dialog = inject(MatDialog);
  protected readonly dateTime = DATE_TIME;
  protected readonly list = new PagedList<AuditLog>((q: ListQuery) =>
    this.api.list({ ...q, from: dayStart(q['from']), to: dayStart(q['to'], 1) }), {}, 25);
  protected readonly q = computed(() => this.list.query());
  protected readonly actions = toSignal(this.api.actions().pipe(catchError(() => of([]))), { initialValue: [] });
  protected readonly columns: Column[] = [
    { key: 'occurredAt', label: 'When' }, { key: 'actorName', label: 'User' }, { key: 'action', label: 'Action' },
    { key: 'description', label: 'Details' }, { key: 'succeeded', label: 'Result' }, { key: 'ipAddress', label: 'IP address' },
  ];
  protected open(entry: AuditLog): void { this.dialog.open(AuditDetailDialog, { data: entry, width: '640px' }); }
}
