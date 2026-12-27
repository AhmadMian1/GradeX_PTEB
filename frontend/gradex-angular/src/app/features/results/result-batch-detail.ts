import { DatePipe, DecimalPipe } from '@angular/common';
import { Component, DestroyRef, computed, effect, inject, input, numberAttribute } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatButtonToggleModule } from '@angular/material/button-toggle';
import { MatDialog, MatDialogModule, MAT_DIALOG_DATA } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIcon } from '@angular/material/icon';
import { MatSelectModule } from '@angular/material/select';
import { RouterLink } from '@angular/router';
import { Observable, of } from 'rxjs';
import { PagedResult } from '../../core/api/models';
import { CandidateResultListItem, ResultBatch, ResultException } from '../../core/api/result.models';
import { ResultsApi } from '../../core/api/result.services';
import { Permissions } from '../../core/auth/permissions';
import { ApiError } from '../../core/http/api-error';
import { NotificationService } from '../../core/ui/notification.service';
import { BreadcrumbService } from '../../layout/breadcrumbs';
import { KpiCard } from '../dashboard/kpi-card';
import { Can } from '../../shared/can.directive';
import { Cell, Column, DataTable } from '../../shared/data-table';
import { DialogService } from '../../shared/dialogs';
import { FormDialogs } from '../../shared/form-dialog';
import { PageHeader } from '../../shared/page-header';
import { ListQuery, PagedList } from '../../shared/paged-list';
import { SearchField } from '../../shared/search-field';
import { StateMessage } from '../../shared/state-message';
import { StatusChip } from '../../shared/status-chip';
import { CATEGORY_KEYS, CandidateResultStatusChip, EXCEPTION_CATEGORIES, SubjectResultStatusChip, saveFile } from './result-ui';

const NONE: PagedResult<never> = { items: [], page: 1, pageSize: 10, totalCount: 0 };

/** One candidate's subjects, each with the approved mark sheet it came from. */
@Component({
  selector: 'gx-candidate-result-dialog',
  imports: [MatDialogModule, MatButtonModule, DecimalPipe, DatePipe, StateMessage, CandidateResultStatusChip, SubjectResultStatusChip, RouterLink],
  template: `
    <h2 mat-dialog-title>Result of roll number {{ data.rollNumber }}</h2>
    <mat-dialog-content>
      @if (result.error()) { <gx-state icon="cloud_off" heading="This result could not be loaded" [retryable]="true" (retry)="result.reload()" /> }
      @else if (result.value(); as r) {
        <div class="head">
          <div><strong>{{ r.candidate }}</strong>@if (r.fatherName) { <span class="gx-muted"> s/o {{ r.fatherName }}</span> }
            <div class="gx-muted gx-small">Registration {{ r.registrationNumber }} · {{ r.technology }}</div></div>
          <div class="total"><gx-candidate-result-status [status]="r.status" />
            <div>@if (r.obtainedMarks !== null) { <strong>{{ r.obtainedMarks | number: '1.0-2' }}</strong> of {{ r.maximumMarks | number: '1.0-2' }}
              @if (r.percentage !== null) { <span class="gx-muted"> ({{ r.percentage | number: '1.2-2' }}%)</span> } } @else { <span class="gx-muted">No total yet</span> }</div></div>
        </div>
        <table class="gx-table">
          <thead><tr><th>Subject</th><th>Status</th><th class="end">Marks</th><th>Source</th></tr></thead>
          <tbody>
            @for (s of r.subjects; track s.examinationSubjectId) {
              <tr><td>{{ s.subjectCode }} {{ s.subjectName }}</td>
                <td><gx-subject-result-status [status]="s.status" />@if (s.note) { <div class="gx-muted gx-small">{{ s.note }}</div> }</td>
                <td class="end">@if (s.obtainedMarks !== null) { {{ s.obtainedMarks | number: '1.0-2' }} of {{ (s.paperMaximumMarks ?? s.maximumMarks) | number: '1.0-2' }} } @else { – }
                  @if (s.paperMaximumMarks !== null && s.paperMaximumMarks !== s.maximumMarks) { <div class="gx-muted gx-small">Subject total {{ s.maximumMarks | number: '1.0-2' }}</div> }</td>
                <td>@if (s.bookCode) { <a class="gx-code" [routerLink]="['/marking', s.answerBookId]" mat-dialog-close>{{ s.bookCode }}</a> } @else { – }
                  @if (s.approvedAt) { <div class="gx-muted gx-small">Approved {{ s.approvedAt | date: 'd MMM y' }}{{ s.approvedBy ? ' by ' + s.approvedBy : '' }}</div> }</td></tr>
            }
          </tbody>
        </table>
        <p class="gx-muted gx-small">Compiled {{ r.compiledAt | date: 'd MMM y, h:mm a' }}. Provisional: marks and percentage only.</p>
      } @else { <gx-state icon="hourglass_empty" heading="Loading…" /> }
    </mat-dialog-content>
    <mat-dialog-actions align="end"><button mat-button mat-dialog-close type="button">Close</button></mat-dialog-actions>
  `,
  styles: `
    .head { display: flex; justify-content: space-between; gap: 16px; flex-wrap: wrap; margin-bottom: 12px; }
    .total { display: grid; gap: 4px; justify-items: end; }
    table { width: 100%; } .end { text-align: right; }
  `,
})
export class CandidateResultDialog {
  protected readonly data = inject<{ batchId: number; candidateResultId: number; rollNumber: string }>(MAT_DIALOG_DATA);
  private readonly api = inject(ResultsApi);
  protected readonly result = rxResource({ stream: () => this.api.candidate(this.data.batchId, this.data.candidateResultId) });
}

/** A compiled result batch: validation checks, candidate results and exceptions. */
@Component({
  selector: 'gx-result-batch-detail',
  imports: [PageHeader, KpiCard, DataTable, Cell, Can, SearchField, StateMessage, StatusChip, CandidateResultStatusChip, DatePipe, DecimalPipe,
    MatButtonModule, MatButtonToggleModule, MatIcon, MatFormFieldModule, MatSelectModule],
  template: `
    @if (detail.error(); as e) {
      <div class="gx-card"><gx-state icon="calculate" heading="This result batch could not be opened" [message]="message(e)" [retryable]="true" (retry)="detail.reload()" /></div>
    } @else if (batch(); as b) {
      <gx-page-header [heading]="'Result batch ' + b.number" [description]="b.examinationCode + ': ' + b.examinationName + ' (' + b.session + '), ' + (b.technology ?? 'all technologies')">
        @if (b.status === 'draft') {
          <ng-container *gxCan="P.resultsCompile">
            <button mat-stroked-button type="button" (click)="validate(b)"><mat-icon>rule</mat-icon>Validate again</button>
            <button mat-stroked-button type="button" (click)="recompile(b)"><mat-icon>refresh</mat-icon>Recompile</button>
            <button mat-stroked-button type="button" (click)="export(b)"><mat-icon>download</mat-icon>Export CSV</button>
            <button mat-button type="button" class="danger" (click)="discard(b)"><mat-icon>delete_outline</mat-icon>Discard</button>
          </ng-container>
        }
      </gx-page-header>

      @if (b.status === 'discarded') { <p class="gx-alert error"><span>This batch was discarded: {{ b.discardReason }}</span></p> }
      <p class="gx-alert info"><span>{{ b.ruleNote }}</span></p>

      <div class="gx-kpis">
        <gx-kpi label="Candidates" icon="groups" [value]="b.candidates" [note]="'Compiled ' + (b.compiledAt | date: 'd MMM y') + ' by ' + b.compiledBy" />
        <gx-kpi label="Complete" icon="task_alt" [value]="b.completed" note="Every subject has approved marks" />
        <gx-kpi label="Pending" icon="hourglass_top" [value]="b.pending" note="Marks still being evaluated or approved" />
        <gx-kpi label="Exceptions" icon="report" [value]="b.exceptions" note="Need a person before results go further" />
      </div>

      <section class="gx-card">
        <div class="gx-row between"><h2>Validation</h2>
          @if (b.validationPassed) { <gx-status tone="good">All checks passed</gx-status> } @else if (b.validationPassed === false) { <gx-status tone="bad">Some checks failed</gx-status> } @else { <gx-status tone="neutral">Not validated</gx-status> }</div>
        @if (b.validatedAt) { <p class="gx-muted gx-small">Last run {{ b.validatedAt | date: 'd MMM y, h:mm a' }}{{ b.validatedBy ? ' by ' + b.validatedBy : '' }}.</p> }
        <table class="gx-table">
          <thead><tr><th>Check</th><th class="end">Records</th><th class="end">Failed</th><th>Result</th></tr></thead>
          <tbody>@for (c of b.checks; track c.key) {
            <tr><td>{{ c.label }}</td><td class="end">{{ c.records | number }}</td><td class="end">{{ c.failed | number }}</td>
              <td>@if (c.failed === 0) { <gx-status tone="good">Passed</gx-status> } @else { <gx-status tone="bad">Failed</gx-status> }</td></tr>
          } @empty { <tr><td colspan="4" class="gx-muted">No validation has run yet.</td></tr> }</tbody>
        </table>
      </section>

      <section class="gx-card">
        <div class="gx-filters">
          <mat-button-toggle-group [value]="view()" (change)="switchView($event.value)" aria-label="Show" hideSingleSelectionIndicator>
            <mat-button-toggle value="candidates">Candidates</mat-button-toggle>
            <mat-button-toggle value="exceptions">Exceptions ({{ b.exceptions }})</mat-button-toggle>
          </mat-button-toggle-group>
          <gx-search class="grow" label="Search roll number or name" [value]="query()['search']" (search)="update({ search: $event })" />
          @if (view() === 'candidates') {
            <mat-form-field subscriptSizing="dynamic"><mat-label>Status</mat-label>
              <mat-select [value]="query()['status'] ?? ''" (valueChange)="update({ status: $event })">
                <mat-option value="">Any status</mat-option><mat-option value="complete">Complete</mat-option>
                <mat-option value="pending">Pending</mat-option><mat-option value="exception">Exception</mat-option>
              </mat-select></mat-form-field>
          } @else {
            <mat-form-field subscriptSizing="dynamic"><mat-label>Category</mat-label>
              <mat-select [value]="query()['category'] ?? ''" (valueChange)="update({ category: $event })">
                <mat-option value="">Any category</mat-option>
                @for (k of categories; track k) { <mat-option [value]="k">{{ categoryLabels[k] }}</mat-option> }
              </mat-select></mat-form-field>
          }
        </div>
        @if (view() === 'candidates') {
          <gx-data-table label="Candidate results" [list]="candidates" [columns]="candidateColumns" emptyText="No candidates in this batch" [clickable]="true" (rowClick)="openCandidate(b, $event)">
            <ng-template gxCell="rollNumber" let-c><span class="gx-code">{{ c.rollNumber }}</span></ng-template>
            <ng-template gxCell="candidate" let-c>{{ c.candidate }}<div class="gx-muted gx-small">{{ c.technology }}</div></ng-template>
            <ng-template gxCell="status" let-c><gx-candidate-result-status [status]="c.status" /></ng-template>
            <ng-template gxCell="subjects" let-c>{{ c.approvedSubjects }} of {{ c.subjects }}</ng-template>
            <ng-template gxCell="marks" let-c>@if (c.obtainedMarks !== null) { <strong>{{ c.obtainedMarks | number: '1.0-2' }}</strong> of {{ c.maximumMarks | number: '1.0-2' }} } @else { <span class="gx-muted">–</span> }</ng-template>
            <ng-template gxCell="percentage" let-c>{{ c.percentage !== null ? (c.percentage | number: '1.2-2') + '%' : '–' }}</ng-template>
          </gx-data-table>
        } @else {
          <gx-data-table label="Validation exceptions" [list]="exceptions" [columns]="exceptionColumns" emptyText="No exceptions: every check passed">
            <ng-template gxCell="category" let-x><gx-status tone="bad">{{ categoryLabels[x.category] ?? x.category }}</gx-status></ng-template>
            <ng-template gxCell="rollNumber" let-x>@if (x.rollNumber) { <span class="gx-code">{{ x.rollNumber }}</span> } @else { – }</ng-template>
            <ng-template gxCell="action" let-x>
              @if (x.candidateResultId && b.status === 'draft') { <button *gxCan="P.resultsCompile" mat-button type="button" (click)="recompileOne(b, x)">Recompile candidate</button> }</ng-template>
          </gx-data-table>
        }
      </section>
    } @else { <div class="gx-card"><gx-state icon="hourglass_empty" heading="Loading…" /></div> }
  `,
  styles: `
    .gx-kpis { display: grid; grid-template-columns: repeat(auto-fit, minmax(200px, 1fr)); gap: 16px; margin-bottom: 16px; }
    .between { justify-content: space-between; } h2 { margin: 0; font-size: 18px; }
    table { width: 100%; } .end { text-align: right; } .danger { color: var(--gx-status-bad-text); }
    section + section { margin-top: 16px; }
  `,
})
export class ResultBatchDetail {
  private readonly api = inject(ResultsApi);
  private readonly notify = inject(NotificationService);
  private readonly dialogs = inject(DialogService);
  private readonly forms = inject(FormDialogs);
  private readonly dialog = inject(MatDialog);
  private readonly breadcrumb = inject(BreadcrumbService);
  readonly id = input.required({ transform: numberAttribute });
  protected readonly P = Permissions;
  protected readonly categories = CATEGORY_KEYS;
  protected readonly categoryLabels: Partial<Record<string, string>> = EXCEPTION_CATEGORIES;

  protected readonly detail = rxResource({ params: () => this.id(), stream: ({ params }) => this.api.batch(params) });
  protected readonly batch = computed(() => this.detail.hasValue() ? this.detail.value() : undefined);

  // Both lists read the same URL, so only the visible one asks the server.
  protected readonly candidates = new PagedList<CandidateResultListItem>(q => this.fetch(q, 'candidates', rest => this.api.candidates(this.id(), rest)));
  protected readonly exceptions = new PagedList<ResultException>(q => this.fetch(q, 'exceptions', rest => this.api.exceptions(this.id(), rest)));
  protected readonly query = this.candidates.query;
  protected readonly view = computed(() => this.query()['view'] === 'exceptions' ? 'exceptions' : 'candidates');

  protected readonly candidateColumns: Column[] = [
    { key: 'rollNumber', label: 'Roll number' }, { key: 'candidate', label: 'Candidate' }, { key: 'status', label: 'Status' },
    { key: 'subjects', label: 'Subjects approved', align: 'end' }, { key: 'marks', label: 'Marks', align: 'end' }, { key: 'percentage', label: 'Percentage', align: 'end' },
  ];
  protected readonly exceptionColumns: Column[] = [
    { key: 'category', label: 'Category' }, { key: 'rollNumber', label: 'Roll number' }, { key: 'subjectCode', label: 'Subject' },
    { key: 'message', label: 'What is wrong' }, { key: 'action', label: '' },
  ];

  constructor() {
    effect(() => this.breadcrumb.current.set(this.batch()?.number ?? null));
    inject(DestroyRef).onDestroy(() => this.breadcrumb.current.set(null));
  }

  private fetch<T>(q: ListQuery, view: 'candidates' | 'exceptions', load: (rest: ListQuery) => Observable<PagedResult<T>>): Observable<PagedResult<T>> {
    const { view: shown, ...rest } = q;
    if ((shown === 'exceptions' ? 'exceptions' : 'candidates') !== view) return of(NONE as PagedResult<T>);
    // The other list's filter would mean nothing to this endpoint.
    if (view === 'candidates') delete rest['category']; else delete rest['status'];
    return load(rest);
  }

  protected update(patch: Record<string, string | null>): void { this.candidates.update(patch); }
  protected switchView(view: string): void { this.candidates.update({ view: view === 'exceptions' ? view : null, status: null, category: null, search: null }); }
  protected message(e: unknown): string { return ApiError.from(e).message; }

  private refresh(): void { this.detail.reload(); this.candidates.reload(); this.exceptions.reload(); }

  protected validate(b: ResultBatch): void {
    this.api.validate(b.id).subscribe(() => { this.notify.success('Validation ran again.'); this.refresh(); });
  }

  protected recompile(b: ResultBatch): void {
    this.dialogs.confirm({
      title: 'Recompile every candidate?', confirm: 'Recompile',
      message: `Every result in ${b.number} is built again from the marks approved now, new registrations are added, and validation runs again.`,
    }).subscribe(() => this.api.recompile(b.id, b.rowVersion).subscribe(() => { this.notify.success(`${b.number} was recompiled.`); this.refresh(); }));
  }

  protected recompileOne(b: ResultBatch, x: ResultException): void {
    this.api.recompile(b.id, b.rowVersion, [x.candidateResultId!]).subscribe(() => {
      this.notify.success(x.rollNumber ? `Roll number ${x.rollNumber} was recompiled.` : 'The candidate was recompiled.'); this.refresh();
    });
  }

  protected export(b: ResultBatch): void {
    this.api.export(b.id).subscribe(blob => saveFile(blob, `${b.number}-provisional.csv`));
  }

  protected discard(b: ResultBatch): void {
    this.forms.open<boolean>({
      title: `Discard ${b.number}?`, submit: 'Discard',
      note: 'A discarded batch stays on record but can no longer be used. You can compile the same candidates again afterwards.',
      fields: [{ key: 'reason', label: 'Reason', type: 'textarea', required: true, maxLength: 500 }],
      save: v => this.api.discard(b.id, v['reason'] as string, b.rowVersion),
    }).subscribe(() => { this.notify.success(`${b.number} was discarded.`); this.refresh(); });
  }

  protected openCandidate(b: ResultBatch, c: CandidateResultListItem): void {
    this.dialog.open(CandidateResultDialog, { data: { batchId: b.id, candidateResultId: c.id, rollNumber: c.rollNumber }, width: '760px', maxWidth: '95vw' });
  }
}
