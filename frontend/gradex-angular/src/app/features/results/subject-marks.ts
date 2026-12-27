import { DatePipe, DecimalPipe } from '@angular/common';
import { Component, computed, inject } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatSelectModule } from '@angular/material/select';
import { catchError, of } from 'rxjs';
import { ExaminationsApi } from '../../core/api/academic.services';
import { PagedResult } from '../../core/api/models';
import { ApprovedSubjectMark } from '../../core/api/result.models';
import { ResultsApi } from '../../core/api/result.services';
import { Cell, Column, DataTable } from '../../shared/data-table';
import { PageHeader } from '../../shared/page-header';
import { PagedList } from '../../shared/paged-list';
import { SearchField } from '../../shared/search-field';
import { StateMessage } from '../../shared/state-message';

const NONE: PagedResult<ApprovedSubjectMark> = { items: [], page: 1, pageSize: 10, totalCount: 0 };

/** Stage 5.1: the subject marks a Super Admin approved, which are the only marks results are built from. */
@Component({
  selector: 'gx-subject-marks',
  imports: [PageHeader, DataTable, Cell, SearchField, StateMessage, DatePipe, DecimalPipe, MatFormFieldModule, MatSelectModule],
  template: `
    <gx-page-header heading="Approved subject marks"
      description="Marks become available for results only after a Super Admin approves them in Physical Examination Control. AI recommendations are never used here." />
    <section class="gx-card">
      <div class="gx-filters">
        <mat-form-field subscriptSizing="dynamic"><mat-label>Examination</mat-label>
          <mat-select [value]="examId()" (valueChange)="list.update({ examinationId: $event, technologyId: null, subjectId: null })">
            @for (e of exams.value() ?? []; track e.id) { <mat-option [value]="'' + e.id">{{ e.code }}: {{ e.name }}</mat-option> }
          </mat-select></mat-form-field>
        @if (exam.value(); as x) {
          <mat-form-field subscriptSizing="dynamic"><mat-label>Technology</mat-label>
            <mat-select [value]="list.query()['technologyId'] ?? ''" (valueChange)="list.update({ technologyId: $event, subjectId: null })">
              <mat-option value="">All technologies</mat-option>
              @for (t of x.technologies; track t.technologyId) { <mat-option [value]="'' + t.technologyId">{{ t.name }}</mat-option> }
            </mat-select></mat-form-field>
        }
      </div>
      @if (!examId()) { <gx-state icon="fact_check" heading="Choose an examination" message="Its subjects, and the marks approved so far, are shown here." /> }
      @else {
        <h2>Progress by subject</h2>
        @if (progress.error()) { <gx-state icon="cloud_off" heading="Progress could not be loaded" [retryable]="true" (retry)="progress.reload()" /> }
        @else {
          <table class="gx-table">
            <thead><tr><th>Subject</th><th>Technology</th><th class="end">Maximum</th><th class="end">Registered</th><th class="end">Approved</th><th class="end">Being evaluated</th><th class="end">No answer book</th></tr></thead>
            <tbody>@for (p of progress.value() ?? []; track p.examinationSubjectId) {
              <tr><td>{{ p.subjectCode }} {{ p.subjectName }}</td><td>{{ p.technology }}</td><td class="end">{{ p.maximumMarks | number: '1.0-2' }}</td>
                <td class="end">{{ p.registered | number }}</td><td class="end"><strong>{{ p.approved | number }}</strong></td>
                <td class="end">{{ p.pending | number }}</td><td class="end">{{ p.missing | number }}</td></tr>
            } @empty { <tr><td colspan="7" class="gx-muted">{{ progress.isLoading() ? 'Loading…' : 'This examination has no subjects yet.' }}</td></tr> }</tbody>
          </table>
        }
        <div class="gx-filters marks">
          <h2 class="grow">Approved marks</h2>
          <gx-search label="Search roll number, name or book code" [value]="list.query()['search']" (search)="list.update({ search: $event })" />
          <mat-form-field subscriptSizing="dynamic"><mat-label>Subject</mat-label>
            <mat-select [value]="list.query()['subjectId'] ?? ''" (valueChange)="list.update({ subjectId: $event })">
              <mat-option value="">All subjects</mat-option>
              @for (s of subjects(); track s.id) { <mat-option [value]="'' + s.id">{{ s.code }} {{ s.name }}</mat-option> }
            </mat-select></mat-form-field>
        </div>
        <gx-data-table label="Approved subject marks" [list]="list" [columns]="columns" emptyText="No marks have been approved for this examination yet">
          <ng-template gxCell="rollNumber" let-m><span class="gx-code">{{ m.rollNumber }}</span><div class="gx-muted gx-small">{{ m.registrationNumber }}</div></ng-template>
          <ng-template gxCell="candidate" let-m>{{ m.candidate }}<div class="gx-muted gx-small">{{ m.technology }}</div></ng-template>
          <ng-template gxCell="subject" let-m>{{ m.subjectCode }} {{ m.subjectName }}<div class="gx-muted gx-small">Paper {{ m.paperType }} · book <span class="gx-code">{{ m.bookCode }}</span></div></ng-template>
          <ng-template gxCell="marks" let-m><strong>{{ m.obtainedMarks | number: '1.0-2' }}</strong> of {{ m.paperMaximumMarks | number: '1.0-2' }}
            @if (m.paperMaximumMarks !== m.subjectMaximumMarks) { <div class="gx-muted gx-small">Subject total {{ m.subjectMaximumMarks | number: '1.0-2' }}</div> }</ng-template>
          <ng-template gxCell="approvedAt" let-m><span class="gx-nowrap">{{ m.approvedAt | date: 'd MMM y, h:mm a' }}</span><div class="gx-muted gx-small">{{ m.approvedBy ?? '' }}</div></ng-template>
        </gx-data-table>
      }
    </section>
  `,
  styles: `h2 { margin: 18px 0 10px; font-size: 17px; } .marks { margin-top: 18px; align-items: center; } .marks h2 { margin: 0; } .end { text-align: right; } table { width: 100%; }`,
})
export class SubjectMarks {
  private readonly api = inject(ResultsApi);
  private readonly examinations = inject(ExaminationsApi);
  protected readonly list = new PagedList<ApprovedSubjectMark>(q => q['examinationId'] ? this.api.approvedMarks(q) : of(NONE));
  protected readonly examId = computed(() => this.list.query()['examinationId'] ?? '');
  protected readonly exams = rxResource({ stream: () => this.examinations.options().pipe(catchError(() => of([]))) });
  protected readonly exam = rxResource({ params: () => Number(this.examId()) || undefined, stream: ({ params }) => this.examinations.get(params) });
  protected readonly progress = rxResource({
    params: () => { const id = Number(this.examId()); return id ? { id, technologyId: Number(this.list.query()['technologyId']) || null } : undefined; },
    stream: ({ params }) => this.api.progress(params.id, params.technologyId),
  });
  protected readonly subjects = computed(() => {
    const x = this.exam.value();
    const tech = Number(this.list.query()['technologyId']) || null;
    const all = (x?.technologies ?? []).filter(t => !tech || t.technologyId === tech).flatMap(t => t.subjects);
    return [...new Map(all.map(s => [s.subjectId, { id: s.subjectId, code: s.code, name: s.name }])).values()];
  });
  protected readonly columns: Column[] = [
    { key: 'rollNumber', label: 'Roll number' }, { key: 'candidate', label: 'Candidate' }, { key: 'subject', label: 'Subject' },
    { key: 'marks', label: 'Marks', align: 'end' }, { key: 'approvedAt', label: 'Approved' },
  ];
}
