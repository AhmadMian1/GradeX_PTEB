import { DatePipe, DecimalPipe } from '@angular/common';
import { Component, OnDestroy, computed, effect, inject, input, numberAttribute } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatIcon } from '@angular/material/icon';
import { RouterLink } from '@angular/router';
import { Observable, forkJoin, switchMap } from 'rxjs';
import { ExaminationDetail, ExaminationStatus, ExaminationTechnology, ScheduleItem } from '../../core/api/academic.models';
import { ExaminationsApi, PapersApi, SetupApi } from '../../core/api/academic.services';
import { AuthService } from '../../core/auth/auth.service';
import { Permissions } from '../../core/auth/permissions';
import { ApiError } from '../../core/http/api-error';
import { NotificationService } from '../../core/ui/notification.service';
import { BreadcrumbService } from '../../layout/breadcrumbs';
import { Can } from '../../shared/can.directive';
import { ConfirmOptions, DialogService } from '../../shared/dialogs';
import { Field, FormDialogs } from '../../shared/form-dialog';
import { PageHeader } from '../../shared/page-header';
import { DATE, ExamTimePipe, RecordStatus } from '../../shared/record-status';
import { StateMessage } from '../../shared/state-message';
import { ExaminationForm } from './examination-list';

/** Fields for date, start time and duration, shared by the date sheet and the paper form. */
export const scheduleFields = (s?: { examDate: string | null; startTime: string | null; durationMinutes: number }): Field[] => [
  { key: 'examDate', label: 'Examination date', type: 'date', value: s?.examDate },
  { key: 'startTime', label: 'Start time', type: 'time', value: s?.startTime },
  { key: 'durationMinutes', label: 'Duration in minutes', type: 'number', value: s?.durationMinutes ?? 180, required: true, min: 10, max: 600 },
];

const STEPS: Record<ExaminationStatus, ConfirmOptions & { button: string; icon: string }> = {
  draft: { button: 'Return to draft', icon: 'undo', title: 'Return to draft?', message: 'The examination will no longer be announced as scheduled.', confirm: 'Return to draft' },
  scheduled: { button: 'Schedule', icon: 'event_available', title: 'Schedule this examination?', message: 'Registration can then be opened. Dates and subjects can still change.', confirm: 'Schedule' },
  inProgress: { button: 'Activate', icon: 'play_arrow', title: 'Activate this examination?', message: 'Registration closes, and dates, subjects and candidates can no longer change.', confirm: 'Activate' },
  completed: { button: 'Complete', icon: 'task_alt', title: 'Complete this examination?', message: 'Its papers, answer keys, rubrics and assignments will be locked. This cannot be undone.', confirm: 'Complete' },
  cancelled: { button: 'Cancel examination', icon: 'block', title: 'Cancel this examination?', message: 'All work on it stops and its records are kept. This cannot be undone.', confirm: 'Cancel examination', destructive: true },
};

@Component({
  selector: 'gx-examination-detail',
  imports: [PageHeader, StateMessage, RecordStatus, ExamTimePipe, Can, DatePipe, DecimalPipe, RouterLink, MatButtonModule, MatIcon],
  template: `
    @if (errorText(); as message) {
      <div class="gx-card"><gx-state icon="event_busy" heading="This examination could not be opened" [message]="message" [retryable]="true" (retry)="data.reload()" /></div>
    } @else if (data.value(); as d) {
      @let e = d.exam;
      <gx-page-header [heading]="e.name" [description]="e.code">
        @if (e.canPlan) { <button *gxCan="P.examinationsManage" mat-flat-button type="button" (click)="edit(e)"><mat-icon>edit</mat-icon>Edit</button> }
      </gx-page-header>
      <div class="gx-stack">
        <section class="gx-card gx-card-pad">
          <dl class="gx-facts">
            <div><dt>Status</dt><dd><gx-record-status [status]="e.status" /></dd></div>
            <div><dt>Registration</dt><dd><gx-record-status [status]="e.isRegistrationOpen ? 'open' : 'closed'" /></dd></div>
            <div><dt>Session</dt><dd>{{ e.session }}</dd></div>
            <div><dt>Dates</dt><dd>{{ e.startDate | date: date }} to {{ e.endDate | date: date }}</dd></div>
            <div><dt>Registered candidates</dt><dd>{{ e.candidateCount | number }}</dd></div>
            <div><dt>Programme or level</dt><dd>{{ e.programme ?? '–' }}</dd></div>
            <div><dt>Board or region</dt><dd>{{ e.board ?? '–' }}</dd></div>
            <div><dt>Centres</dt><dd>{{ e.centres.length ? e.centres.join('; ') : 'All centres' }}</dd></div>
          </dl>
          <div class="actions gx-row">
            @if (canManage) {
              @if (e.status === 'scheduled') {
                <button mat-stroked-button type="button" (click)="setRegistration(e, !e.isRegistrationOpen)"><mat-icon>{{ e.isRegistrationOpen ? 'lock' : 'lock_open' }}</mat-icon>{{ e.isRegistrationOpen ? 'Close registration' : 'Open registration' }}</button>
              }
              @for (s of e.nextStatuses; track s) {
                @if (s === 'inProgress') { <a mat-flat-button [routerLink]="['/examinations', e.id, 'activation']"><mat-icon>play_arrow</mat-icon>Check and activate</a> }
                @else { <button mat-stroked-button type="button" (click)="move(e, s)"><mat-icon>{{ steps[s].icon }}</mat-icon>{{ steps[s].button }}</button> }
              }
            }
            @if (e.status !== 'scheduled' || !canManage) { <a mat-button [routerLink]="['/examinations', e.id, 'activation']"><mat-icon>rule</mat-icon>Activation summary</a> }
            <a *gxCan="P.candidatesView" mat-button [routerLink]="['/examinations', e.id, 'register']"><mat-icon>person_add</mat-icon>Register by roll number</a>
            <a *gxCan="P.candidatesView" mat-button [routerLink]="['/examinations', e.id, 'roll-numbers']"><mat-icon>format_list_numbered</mat-icon>Official roll numbers</a>
            <a *gxCan="P.candidatesView" mat-button routerLink="/registrations" [queryParams]="{ examinationId: e.id }"><mat-icon>how_to_reg</mat-icon>Registrations</a>
          </div>
        </section>

        <section class="gx-card">
          <div class="gx-card-head"><h2>Subjects by technology</h2>
            @if (canManage && e.canPlan) { <button mat-stroked-button type="button" (click)="addTechnology(e)"><mat-icon>add</mat-icon>Add technology</button> }</div>
          @for (t of e.technologies; track t.technologyId) {
            <div class="group"><h3>{{ t.name }}</h3>
              @if (canManage && e.canPlan) { <button mat-button type="button" (click)="editSubjects(e, t)">Change subjects</button> }</div>
            <div class="gx-scroll"><table class="gx-table">
              <thead><tr><th>Code</th><th>Subject</th><th class="end">Maximum marks</th><th class="end">Passing marks</th><th class="end">Candidates</th></tr></thead>
              <tbody>@for (s of t.subjects; track s.id) {
                <tr><td>{{ s.code }}</td><td>{{ s.name }}</td><td class="end">{{ s.maximumMarks }}</td><td class="end">{{ s.passingMarks }}</td><td class="end">{{ s.candidateCount | number }}</td></tr> }</tbody>
            </table></div>
          } @empty { <gx-state icon="menu_book" heading="No subjects yet" message="Add a technology and choose the subjects to examine." /> }
        </section>

        <section class="gx-card">
          <div class="gx-card-head"><h2>Date sheet</h2></div>
          @if (d.schedule.length) {
            <div class="gx-scroll"><table class="gx-table">
              <thead><tr><th>Date</th><th>Time</th><th>Subject</th><th>Paper</th><th>Question paper</th><th></th></tr></thead>
              <tbody>@for (p of d.schedule; track p.paperId) {
                <tr>
                  <td class="gx-nowrap">@if (p.examDate) { {{ p.examDate | date: 'EEE, d MMM y' }} } @else { <span class="gx-muted">Not scheduled</span> }</td>
                  <td class="gx-nowrap">{{ p | examTime }}</td><td>{{ p.subjectCode }} {{ p.subjectName }}</td><td>{{ p.paperType }}</td>
                  <td><gx-record-status [status]="p.isApproved ? 'approved' : 'draft'" /></td>
                  <td class="end gx-nowrap">
                    @if (canManage && e.canPlan) { <button mat-button type="button" (click)="reschedule(p)">{{ p.examDate ? 'Change date' : 'Set date' }}</button> }
                    <a *gxCan="P.papersView" mat-button [routerLink]="['/papers', p.paperId]">Open paper</a>
                  </td>
                </tr> }</tbody>
            </table></div>
          } @else {
            <gx-state icon="event_note" heading="No papers yet" message="The date sheet lists the papers created for this examination."><a *gxCan="P.papersManage" mat-stroked-button routerLink="/paper-uploads">Upload a question paper</a></gx-state>
          }
        </section>
      </div>
    } @else { <div class="gx-card"><gx-state icon="hourglass_empty" heading="Loading…" /></div> }
  `,
  styles: `
    .actions { border-top: 1px solid var(--gx-line); margin-top: 20px; padding-top: 16px; }
    .group { display: flex; justify-content: space-between; align-items: center; padding: 6px 12px 6px 20px; border-top: 1px solid var(--gx-line); background: var(--gx-bg); }
    h3 { font-size: 15px; font-weight: 600; }
  `,
})
export class ExaminationDetailPage implements OnDestroy {
  private readonly api = inject(ExaminationsApi);
  private readonly papers = inject(PapersApi);
  private readonly setup = inject(SetupApi);
  private readonly form = inject(ExaminationForm);
  private readonly forms = inject(FormDialogs);
  private readonly dialogs = inject(DialogService);
  private readonly notify = inject(NotificationService);
  private readonly breadcrumb = inject(BreadcrumbService);
  readonly id = input.required({ transform: numberAttribute });

  protected readonly P = Permissions;
  protected readonly date = DATE;
  protected readonly steps = STEPS;
  protected readonly canManage = inject(AuthService).can(Permissions.examinationsManage);
  protected readonly data = rxResource({ params: () => this.id(), stream: ({ params }) => forkJoin({ exam: this.api.get(params), schedule: this.api.schedule(params) }) });
  protected readonly errorText = computed(() => this.data.error() ? ApiError.from(this.data.error()).message : null);

  constructor() { effect(() => this.breadcrumb.current.set(this.data.hasValue() ? this.data.value().exam.code : null)); }
  ngOnDestroy(): void { this.breadcrumb.current.set(null); }

  protected edit(e: ExaminationDetail): void { this.form.open(e).subscribe(() => this.changed('Changes saved.')); }

  protected move(e: ExaminationDetail, status: ExaminationStatus): void {
    this.run(this.dialogs.confirm(STEPS[status]).pipe(switchMap(() => this.api.setStatus(e.id, status))), 'Examination updated.');
  }
  protected setRegistration(e: ExaminationDetail, isOpen: boolean): void {
    this.run(this.api.setRegistration(e.id, isOpen), isOpen ? 'Registration is open.' : 'Registration is closed.');
  }

  protected addTechnology(e: ExaminationDetail): void {
    this.setup.options().pipe(switchMap(o => this.forms.open<unknown>({
      title: 'Add technology', submit: 'Add technology',
      fields: [
        { key: 'technologyId', label: 'Technology', type: 'select', required: true, options: o.technologies.filter(t => !e.technologies.some(x => x.technologyId === t.id)).map(t => ({ value: t.id, label: t.name })) },
        {
          key: 'subjectIds', label: 'Subjects', type: 'multiselect', required: true, hint: 'Choose the technology first.',
          options: v => o.subjects.filter(s => s.technologyIds.includes(v['technologyId'])).map(s => ({ value: s.id, label: `${s.code} ${s.name}` })),
        },
      ],
      save: v => this.api.setSubjects(e.id, v['technologyId'], v['subjectIds']),
    }))).subscribe({ next: () => this.changed('Subjects added.'), error: e => this.failed(e) });
  }
  protected editSubjects(e: ExaminationDetail, t: ExaminationTechnology): void {
    this.setup.options().pipe(switchMap(o => {
      const choices = new Map([...t.subjects.map(s => ({ id: s.subjectId, code: s.code, name: s.name })), ...o.subjects.filter(s => s.technologyIds.includes(t.technologyId))]
        .map(s => [s.id, `${s.code} ${s.name}`]));
      return this.forms.open<unknown>({
        title: `${t.name} subjects`, submit: 'Save subjects', note: 'Clear every subject to remove the technology. Subjects with registered candidates cannot be removed.',
        fields: [{ key: 'subjectIds', label: 'Subjects', type: 'multiselect', value: t.subjects.map(s => s.subjectId), options: [...choices].map(([value, label]) => ({ value, label })) }],
        save: v => this.api.setSubjects(e.id, t.technologyId, v['subjectIds']),
      });
    })).subscribe({ next: () => this.changed('Subjects saved.'), error: e => this.failed(e) });
  }
  protected reschedule(p: ScheduleItem): void {
    this.forms.open<unknown>({
      title: `Schedule ${p.title}`, submit: 'Save schedule', width: '440px', fields: scheduleFields(p),
      save: v => this.papers.schedule(p.paperId, { ...v, rowVersion: p.rowVersion }),
    }).subscribe(() => this.changed('Date sheet updated.'));
  }

  private run(action: Observable<unknown>, done: string): void { action.subscribe({ next: () => this.changed(done), error: () => undefined }); } // the interceptor reports errors
  private failed(error: unknown): void { this.notify.error(ApiError.from(error).message); }
  private changed(message: string): void { this.notify.success(message); this.data.reload(); }
}
