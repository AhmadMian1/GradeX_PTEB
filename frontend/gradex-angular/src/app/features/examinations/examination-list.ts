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
import { KpiCard } from '../dashboard/kpi-card';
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
        { key: 'programme', label: 'Programme or level', value: e?.programme, maxLength: 100, hint: 'For example DAE.' },
        { key: 'board', label: 'Board or region', value: e?.board ?? 'PBTE Lahore', maxLength: 100 },
        { key: 'centres', label: 'Examination centres', type: 'lines', value: e?.centres, hint: 'One per line. Leave empty when every centre takes part.' },
      ],
      save: v => this.api.saveExamination(e?.id, { ...v, rowVersion: e?.rowVersion }),
    })));
  }
}

@Component({
  selector: 'gx-examination-list',
  imports: [PageHeader, DataTable, Cell, SearchField, RecordStatus, Can, KpiCard, DatePipe, RouterLink, MatButtonModule, MatIcon, MatFormFieldModule, MatSelectModule],
  template: `
    <gx-page-header heading="Examinations" description="Plan examinations, their subjects, date sheet and registration.">
      <button *gxCan="P.examinationsManage" mat-stroked-button type="button" (click)="create()"><mat-icon>add</mat-icon>Create manually</button>
      <a *gxCan="P.papersManage" mat-flat-button routerLink="/paper-uploads"><mat-icon>upload_file</mat-icon>Upload question paper</a>
    </gx-page-header>
    <div class="kpis" aria-label="Examination overview">
      <gx-kpi label="Active" icon="play_circle" [value]="overview()?.active ?? null" [note]="'Scheduled: ' + (overview()?.scheduled ?? '–')" />
      <gx-kpi label="Draft" icon="edit_note" [value]="overview()?.draft ?? null" [note]="'Completed: ' + (overview()?.completed ?? '–')" />
      <gx-kpi label="Papers to check" icon="document_scanner" [value]="overview()?.papersToReview ?? null" [note]="(overview()?.papersReading ?? 0) + ' being read'" />
      <gx-kpi label="Awaiting approval" icon="verified" [value]="overview()?.awaitingApproval ?? null" note="Papers, answer keys and rubrics" />
      <gx-kpi label="Registered candidates" icon="how_to_reg" [value]="overview()?.registeredCandidates ?? null" note="In scheduled and active examinations" />
    </div>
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
        <ng-template gxCell="name" let-e>{{ e.name }}<div class="gx-muted gx-small">{{ e.programme ? e.programme + ' · ' : '' }}{{ e.session }}</div></ng-template>
        <ng-template gxCell="startDate" let-e><span class="gx-nowrap">{{ e.startDate | date: date }}</span> to <span class="gx-nowrap">{{ e.endDate | date: date }}</span></ng-template>
        <ng-template gxCell="status" let-e><gx-record-status [status]="e.status" /></ng-template>
        <ng-template gxCell="registration" let-e><gx-record-status [status]="e.isRegistrationOpen ? 'open' : 'closed'" /></ng-template>
      </gx-data-table>
    </section>
  `,
  styles: `.kpis { display: grid; grid-template-columns: repeat(auto-fit, minmax(190px, 1fr)); gap: 14px; margin-bottom: 20px; }`,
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
  protected readonly overview = toSignal(this.api.overview().pipe(catchError(() => of(null))), { initialValue: null });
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
