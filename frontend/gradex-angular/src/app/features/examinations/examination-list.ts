import { DatePipe } from '@angular/common';
import { Component, Injectable, inject } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIcon } from '@angular/material/icon';
import { MatSelectModule } from '@angular/material/select';
import { Router, RouterLink } from '@angular/router';
import { Observable, catchError, of, switchMap } from 'rxjs';
import { ExaminationDetail, ExaminationListItem } from '../../core/api/academic.models';
import { ExaminationsApi, SetupApi } from '../../core/api/academic.services';
import { Permissions } from '../../core/auth/permissions';
import { NotificationService } from '../../core/ui/notification.service';
import { Can } from '../../shared/can.directive';
import { Cell, Column, DataTable } from '../../shared/data-table';
import { FormDialogs } from '../../shared/form-dialog';
import { PageHeader } from '../../shared/page-header';
import { PagedList } from '../../shared/paged-list';
import { DATE, RecordStatus, statusLabel } from '../../shared/record-status';
import { SearchField } from '../../shared/search-field';

/** The create and edit form, used by the list and the detail page. */
@Injectable({ providedIn: 'root' })
export class ExaminationForm {
  private readonly api = inject(ExaminationsApi);
  private readonly setup = inject(SetupApi);
  private readonly forms = inject(FormDialogs);

  open(e?: ExaminationDetail): Observable<{ id: number }> {
    return this.setup.options().pipe(switchMap(({ sessions }) => this.forms.open({
      title: e ? 'Edit examination' : 'Create examination', submit: e ? 'Save changes' : 'Create examination',
      fields: [
        { key: 'code', label: 'Examination code', value: e?.code, required: true, maxLength: 30, hint: 'Unique identifier, for example DAE-2027-A1.' },
        { key: 'name', label: 'Examination name', value: e?.name, required: true, maxLength: 200 },
        {
          key: 'academicSessionId', label: 'Session', type: 'select', required: true, value: e?.academicSessionId,
          options: [...(e && !sessions.some(s => s.id === e.academicSessionId) ? [{ id: e.academicSessionId, name: e.session }] : []), ...sessions].map(s => ({ value: s.id, label: s.name })),
        },
        { key: 'startDate', label: 'Start date', type: 'date', value: e?.startDate, required: true },
        { key: 'endDate', label: 'End date', type: 'date', value: e?.endDate, required: true },
      ],
      save: v => this.api.saveExamination(e?.id, { ...v, rowVersion: e?.rowVersion }),
    })));
  }
}

@Component({
  selector: 'gx-examination-list',
  imports: [PageHeader, DataTable, Cell, SearchField, RecordStatus, Can, DatePipe, RouterLink, MatButtonModule, MatIcon, MatFormFieldModule, MatSelectModule],
  template: `
    <gx-page-header heading="Examinations" description="Plan examinations, their subjects, date sheet and registration.">
      <button *gxCan="P.examinationsManage" mat-flat-button type="button" (click)="create()"><mat-icon>add</mat-icon>Create examination</button>
    </gx-page-header>
    <section class="gx-card">
      <div class="gx-filters">
        <gx-search class="grow" label="Search code or name" [value]="list.query()['search']" (search)="list.update({ search: $event })" />
        <mat-form-field subscriptSizing="dynamic"><mat-label>Session</mat-label>
          <mat-select [value]="list.query()['sessionId'] ?? ''" (valueChange)="list.update({ sessionId: $event })">
            <mat-option value="">All sessions</mat-option>
            @for (s of options()?.sessions; track s.id) { <mat-option [value]="s.id + ''">{{ s.name }}</mat-option> }
          </mat-select></mat-form-field>
        <mat-form-field subscriptSizing="dynamic"><mat-label>Status</mat-label>
          <mat-select [value]="list.query()['status'] ?? ''" (valueChange)="list.update({ status: $event })">
            <mat-option value="">Any status</mat-option>
            @for (s of statuses; track s) { <mat-option [value]="s">{{ label(s) }}</mat-option> }
          </mat-select></mat-form-field>
        @if (list.filtered()) { <button mat-button type="button" (click)="list.clear()">Clear filters</button> }
      </div>
      <gx-data-table label="Examinations" [list]="list" [columns]="columns" emptyText="No examinations yet" [clickable]="true" (rowClick)="open($event.id)">
        <ng-template gxCell="code" let-e><a class="gx-nowrap" [routerLink]="['/examinations', e.id]" (click)="$event.stopPropagation()">{{ e.code }}</a></ng-template>
        <ng-template gxCell="name" let-e>{{ e.name }}<div class="gx-muted gx-small">{{ e.session }}</div></ng-template>
        <ng-template gxCell="startDate" let-e><span class="gx-nowrap">{{ e.startDate | date: date }}</span> to <span class="gx-nowrap">{{ e.endDate | date: date }}</span></ng-template>
        <ng-template gxCell="status" let-e><gx-record-status [status]="e.status" /></ng-template>
        <ng-template gxCell="registration" let-e><gx-record-status [status]="e.isRegistrationOpen ? 'open' : 'closed'" /></ng-template>
      </gx-data-table>
    </section>
  `,
})
export class ExaminationList {
  private readonly api = inject(ExaminationsApi);
  private readonly form = inject(ExaminationForm);
  private readonly router = inject(Router);
  private readonly notify = inject(NotificationService);
  protected readonly P = Permissions;
  protected readonly date = DATE;
  protected readonly label = statusLabel;
  protected readonly statuses = ['draft', 'scheduled', 'inProgress', 'completed', 'cancelled'];
  protected readonly options = toSignal(inject(SetupApi).options().pipe(catchError(() => of(null))), { initialValue: null });
  protected readonly list = new PagedList<ExaminationListItem>(q => this.api.list(q), { sortBy: 'startDate', descending: 'true' });
  protected readonly columns: Column[] = [
    { key: 'code', label: 'Code', sortable: true }, { key: 'name', label: 'Examination', sortable: true }, { key: 'startDate', label: 'Dates', sortable: true },
    { key: 'subjectCount', label: 'Subjects', align: 'end' }, { key: 'candidateCount', label: 'Candidates', align: 'end' },
    { key: 'status', label: 'Status' }, { key: 'registration', label: 'Registration' },
  ];

  protected open(id: number): void { void this.router.navigate(['/examinations', id]); }
  protected create(): void {
    this.form.open().subscribe({ next: ({ id }) => { this.notify.success('Examination created. Add its subjects next.'); this.open(id); }, error: () => this.notify.error('The form could not be opened. Try again.') });
  }
}
