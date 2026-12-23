import { Component, OnDestroy, computed, effect, inject, input, numberAttribute } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatIcon } from '@angular/material/icon';
import { switchMap } from 'rxjs';
import { CandidateDetail, Registration } from '../../core/api/academic.models';
import { CandidatesApi, ExaminationsApi } from '../../core/api/academic.services';
import { AuthService } from '../../core/auth/auth.service';
import { Permissions } from '../../core/auth/permissions';
import { ApiError } from '../../core/http/api-error';
import { NotificationService } from '../../core/ui/notification.service';
import { BreadcrumbService } from '../../layout/breadcrumbs';
import { DialogService } from '../../shared/dialogs';
import { FormDialogs } from '../../shared/form-dialog';
import { PageHeader } from '../../shared/page-header';
import { RecordStatus } from '../../shared/record-status';
import { StateMessage } from '../../shared/state-message';
import { CandidateForm } from './candidate-list';

@Component({
  selector: 'gx-candidate-detail',
  imports: [PageHeader, StateMessage, RecordStatus, MatButtonModule, MatIcon],
  template: `
    @if (errorText(); as message) {
      <div class="gx-card"><gx-state icon="person_off" heading="This candidate could not be opened" [message]="message" [retryable]="true" (retry)="data.reload()" /></div>
    } @else if (data.value(); as c) {
      <gx-page-header [heading]="c.fullName" [description]="c.registrationNumber">
        @if (canManage) {
          @if (c.isActive) { <button mat-stroked-button type="button" (click)="register(c)"><mat-icon>how_to_reg</mat-icon>Register for examination</button> }
          <button mat-flat-button type="button" (click)="edit(c)"><mat-icon>edit</mat-icon>Edit</button>
        }
      </gx-page-header>
      <div class="gx-stack">
        <section class="gx-card gx-card-pad"><dl class="gx-facts">
          <div><dt>Status</dt><dd><gx-record-status [status]="c.isActive ? 'active' : 'inactive'" /></dd></div>
          <div><dt>Technology</dt><dd>{{ c.technology }}</dd></div>
          <div><dt>Father’s name</dt><dd>{{ c.fatherName ?? 'Not given' }}</dd></div>
        </dl></section>
        @for (r of c.registrations; track r.id) {
          <section class="gx-card">
            <div class="gx-card-head">
              <div><h2>Roll number {{ r.rollNumber }}</h2><p class="gx-muted gx-small">{{ r.examinationName }} ({{ r.examinationCode }})</p></div>
              <div class="gx-row"><gx-record-status [status]="r.status" />
                @if (canManage && r.isRegistrationOpen && r.status === 'registered') {
                  <button mat-stroked-button type="button" (click)="editSubjects(r)">Change subjects</button>
                  <button mat-button type="button" (click)="cancel(r)">Cancel registration</button>
                }</div>
            </div>
            <div class="gx-scroll"><table class="gx-table">
              <thead><tr><th>Code</th><th>Subject</th><th class="end">Maximum marks</th><th>Papers</th></tr></thead>
              <tbody>@for (s of r.subjects; track s.examinationSubjectId) {
                <tr><td>{{ s.code }}</td><td>{{ s.name }}</td><td class="end">{{ s.maximumMarks }}</td>
                  <td>@for (p of s.papers; track p.paperId) { <div>@if (s.papers.length > 1) { Paper {{ p.paperType }}: }{{ s.papers.length > 1 ? '' : 'Paper ' + p.paperType }}</div> } @empty { <span class="gx-muted">No paper yet</span> }</td></tr> }</tbody>
            </table></div>
          </section>
        } @empty { <div class="gx-card"><gx-state icon="how_to_reg" heading="Not registered for any examination yet" message="Registration needs an open examination and a roll number from its official list." /></div> }
      </div>
    } @else { <div class="gx-card"><gx-state icon="hourglass_empty" heading="Loading…" /></div> }
  `,
})
export class CandidateDetailPage implements OnDestroy {
  private readonly api = inject(CandidatesApi);
  private readonly examinations = inject(ExaminationsApi);
  private readonly form = inject(CandidateForm);
  private readonly forms = inject(FormDialogs);
  private readonly dialogs = inject(DialogService);
  private readonly notify = inject(NotificationService);
  private readonly breadcrumb = inject(BreadcrumbService);
  readonly id = input.required({ transform: numberAttribute });

  protected readonly canManage = inject(AuthService).can(Permissions.candidatesManage);
  protected readonly data = rxResource({ params: () => this.id(), stream: ({ params }) => this.api.get(params) });
  protected readonly errorText = computed(() => this.data.error() ? ApiError.from(this.data.error()).message : null);

  constructor() { effect(() => this.breadcrumb.current.set(this.data.hasValue() ? this.data.value().fullName : null)); }
  ngOnDestroy(): void { this.breadcrumb.current.set(null); }

  protected edit(c: CandidateDetail): void { this.form.open(c).subscribe({ next: () => this.changed('Changes saved.'), error: e => this.failed(e) }); }

  protected register(c: CandidateDetail): void {
    this.examinations.options().pipe(switchMap(list => this.forms.open({
      title: 'Register for examination', submit: 'Register',
      note: `Registers ${c.fullName} for every ${c.technology} subject. You can change the subjects afterwards.`,
      fields: [
        { key: 'examinationId', label: 'Examination', type: 'select', required: true, hint: 'Only examinations with open registration are listed.', options: list.filter(e => e.isRegistrationOpen).map(e => ({ value: e.id, label: `${e.code} ${e.name}` })) },
        { key: 'rollNumber', label: 'Roll number', required: true, maxLength: 20, hint: 'Checked against the official list.' },
      ],
      save: v => this.api.register({ ...v, candidateId: c.id }),
    }))).subscribe({ next: () => this.changed('Candidate registered.'), error: e => this.failed(e) });
  }

  protected editSubjects(r: Registration): void {
    this.examinations.get(r.examinationId).pipe(switchMap(e => this.forms.open<unknown>({
      title: `Subjects of ${r.rollNumber}`, submit: 'Save subjects',
      fields: [{
        key: 'examinationSubjectIds', label: 'Subjects', type: 'multiselect', required: true, value: r.subjects.map(s => s.examinationSubjectId),
        options: (e.technologies.find(t => t.technologyId === r.technologyId)?.subjects ?? []).map(s => ({ value: s.id, label: `${s.code} ${s.name}` })),
      }],
      save: v => this.api.setSubjects(r.id, { ...v, rowVersion: r.rowVersion }),
    }))).subscribe({ next: () => this.changed('Subjects saved.'), error: e => this.failed(e) });
  }

  protected cancel(r: Registration): void {
    this.dialogs.confirm({ title: 'Cancel this registration?', message: `Roll number ${r.rollNumber} will no longer be valid for ${r.examinationCode}. You can register the candidate again while registration is open.`, confirm: 'Cancel registration', destructive: true })
      .pipe(switchMap(() => this.api.cancel(r.id))).subscribe({ next: () => this.changed('Registration cancelled.'), error: () => undefined });
  }

  private failed(error: unknown): void { this.notify.error(ApiError.from(error).message); }
  private changed(message: string): void { this.notify.success(message); this.data.reload(); }
}
