import { DatePipe, PercentPipe } from '@angular/common';
import { Component, inject, signal } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatIcon } from '@angular/material/icon';
import { Router, RouterLink } from '@angular/router';
import { AnswerBook, AnswerBookListItem } from '../../core/api/scanning.models';
import { AnswerBooksApi } from '../../core/api/scanning.services';
import { AuthService } from '../../core/auth/auth.service';
import { Permissions } from '../../core/auth/permissions';
import { ApiError } from '../../core/http/api-error';
import { NotificationService } from '../../core/ui/notification.service';
import { Cell, Column, DataTable } from '../../shared/data-table';
import { FormDialogs } from '../../shared/form-dialog';
import { PageHeader } from '../../shared/page-header';
import { PagedList } from '../../shared/paged-list';
import { SearchField } from '../../shared/search-field';
import { StateMessage } from '../../shared/state-message';
import { StatusChip } from '../../shared/status-chip';
import { BookContext } from './book-shell';
import { BookStatus, CheckResultChip, ScanLabelPipe, isOpen } from './scan-ui';

/** Screen 16: the twelve checks before an answer book goes to evaluation, and the decision of a second person. */
@Component({
  selector: 'gx-book-approval',
  imports: [DatePipe, StateMessage, StatusChip, MatButtonModule, MatIcon],
  template: `
    @if (checklist.error(); as e) {
      <div class="gx-card"><gx-state icon="cloud_off" heading="The checklist could not be loaded" [message]="message(e)" [retryable]="true" (retry)="checklist.reload()" /></div>
    } @else if (checklist.value(); as c) {
      @let b = context.current();
      <section class="gx-card">
        <div class="gx-card-head"><div><h2>Approval checklist</h2>
          <p class="gx-muted gx-small">Every item must pass. The person approving must not have scanned, corrected or settled anything on this book.</p></div>
          <gx-status [tone]="c.allPassed ? 'good' : 'warn'">{{ passed(c.items) }} of {{ c.items.length }} passed</gx-status></div>
        <ol class="items">
          @for (i of c.items; track i.number) {
            <li [class.failed]="!i.passed"><mat-icon aria-hidden="true">{{ i.passed ? 'check_circle' : 'cancel' }}</mat-icon>
              <div><strong>{{ i.number }}. {{ i.title }}</strong><span class="gx-small" [class.gx-muted]="i.passed">{{ i.detail }}</span></div>
              <span class="sr-only">{{ i.passed ? 'Passed' : 'Not passed' }}</span></li>
          }
        </ol>
      </section>

      <section class="gx-card gx-card-pad decision">
        @if (c.isMaker) { <p class="gx-alert"><mat-icon>person_off</mat-icon>You worked on this answer book, so someone else must approve or reject it.</p> }
        @else if (c.blocker) { <p class="gx-alert"><mat-icon>info</mat-icon>{{ c.blocker }}</p> }
        @if (c.evaluationPackageReady) { <p class="gx-alert info"><mat-icon>smart_toy</mat-icon>The approved answer key and marking rubric are ready: on approval the book goes straight to AI evaluation.</p> }
        @else if (c.packageProblem) { <p class="gx-alert info"><mat-icon>schedule</mat-icon>{{ c.packageProblem }} The book will wait as approved and move on when they are.</p> }
        @if (canApprove && b && open(b)) {
          <div class="gx-row">
            <button mat-flat-button type="button" [disabled]="!c.canApprove || busy()" (click)="approve(b)"><mat-icon>verified</mat-icon>Approve for evaluation</button>
            <button mat-stroked-button type="button" [disabled]="c.isMaker || busy()" (click)="sendBack(b)"><mat-icon>undo</mat-icon>Return for correction</button>
            <button mat-button type="button" class="danger" [disabled]="c.isMaker || busy()" (click)="reject(b)"><mat-icon>block</mat-icon>Reject</button>
          </div>
        } @else if (b && !open(b)) {
          <p>@switch (b.status) {
            @case ('rejected') { Rejected by {{ b.rejectedBy }} on {{ b.rejectedAt | date: 'd MMM y, h:mm a' }}. }
            @default { Approved by {{ b.approvedBy }} on {{ b.approvedAt | date: 'd MMM y, h:mm a' }}. }
          }</p>
        } @else if (!canApprove) { <p class="gx-muted">Approval is given by someone with the “Approve answer books” permission.</p> }
      </section>
    } @else { <div class="gx-card"><gx-state icon="hourglass_empty" heading="Loading…" /></div> }
  `,
  styles: `
    h2 { margin: 0; }
    .items { list-style: none; margin: 0; padding: 0; }
    .items li { display: flex; gap: 12px; align-items: flex-start; padding: 10px 20px; border-top: 1px solid var(--gx-line); }
    .items li div { display: grid; gap: 2px; } .items mat-icon { color: var(--gx-accent); flex: none; } .items li.failed mat-icon { color: var(--gx-red); }
    .sr-only { position: absolute; width: 1px; height: 1px; overflow: hidden; clip: rect(0 0 0 0); }
    .decision { margin-top: 16px; display: grid; gap: 12px; } .decision .gx-alert { margin: 0; }
    .danger { color: var(--gx-red); }
  `,
})
export class BookApproval {
  protected readonly context = inject(BookContext);
  private readonly api = inject(AnswerBooksApi);
  private readonly forms = inject(FormDialogs);
  private readonly notify = inject(NotificationService);
  protected readonly canApprove = inject(AuthService).can(Permissions.answerBooksApprove);
  protected readonly checklist = rxResource({ params: () => ({ id: this.context.id(), v: this.context.version() }), stream: ({ params }) => this.api.checklist(params.id) });
  protected readonly busy = signal(false);
  protected readonly open = (b: AnswerBook) => isOpen(b.status);

  protected message(e: unknown): string { return ApiError.from(e).message; }
  protected passed(items: { passed: boolean }[]): number { return items.filter(i => i.passed).length; }

  protected approve(b: AnswerBook): void {
    this.forms.open<{ status: string }>({
      title: `Approve ${b.code}?`, submit: 'Approve',
      note: 'The scanned record is then locked: barcode, candidate, cover details and pages cannot change. AI marks stay recommendations until Physical Examination Control approves them.',
      fields: [{ key: 'comment', label: 'Comment', type: 'textarea', maxLength: 500 }],
      save: v => this.api.approve(b.id, v['comment'], b.rowVersion),
    }).subscribe(r => {
      this.notify.success(r.status === 'readyForEvaluation' ? 'Approved. The answer book is ready for AI evaluation.' : 'Approved. It waits for the approved answer key and rubric.');
      this.context.refresh();
    });
  }

  protected sendBack(b: AnswerBook): void {
    this.forms.open<true>({
      title: `Return ${b.code} for correction`, submit: 'Return',
      fields: [{ key: 'reason', label: 'What should be looked at again', type: 'textarea', required: true, maxLength: 500 }],
      save: v => this.api.sendBack(b.id, v['reason'], b.rowVersion),
    }).subscribe(() => { this.notify.success('Returned. The book waits until the note is settled.'); this.context.refresh(); });
  }

  protected reject(b: AnswerBook): void {
    this.forms.open<true>({
      title: `Reject ${b.code}?`, submit: 'Reject',
      note: 'A rejected book is never evaluated. Its barcode and candidate become free, so the right scan can be uploaded.',
      fields: [{ key: 'reason', label: 'Reason', type: 'textarea', required: true, maxLength: 500, hint: 'For example: wrong subject; scanned twice.' }],
      save: v => this.api.reject(b.id, v['reason'], b.rowVersion),
    }).subscribe(() => { this.notify.success('The answer book is rejected.'); this.context.refresh(); });
  }
}

/** Everything recorded about the book: cover changes, page decisions, checks, reading runs and approval decisions. */
@Component({
  selector: 'gx-book-history',
  imports: [DatePipe, PercentPipe, StateMessage, CheckResultChip, ScanLabelPipe],
  template: `
    @if (history.error(); as e) {
      <div class="gx-card"><gx-state icon="cloud_off" heading="The history could not be loaded" [message]="message(e)" [retryable]="true" (retry)="history.reload()" /></div>
    } @else if (history.value(); as h) {
      <div class="gx-stack">
        <section class="gx-card"><div class="gx-card-head"><h2>Cover details: read, corrected and confirmed</h2></div>
          <div class="gx-scroll"><table class="gx-table">
            <thead><tr><th>When</th><th>Field</th><th>Change</th><th>From</th><th>To</th><th>Reason</th></tr></thead>
            <tbody>@for (c of h.coverChanges; track c.id) {
              <tr><td class="gx-nowrap">{{ c.occurredAt | date: 'd MMM y, h:mm:ss a' }}<div class="gx-muted gx-small">{{ c.userName ?? 'GradeX reader' }}</div></td>
                <td>{{ label(c.field) }}</td><td>{{ c.type }}@if (c.originalConfidence !== null) { <div class="gx-muted gx-small">read with {{ c.originalConfidence | percent }}</div> }</td>
                <td>{{ c.oldValue ?? '–' }}</td><td>{{ c.newValue ?? '–' }}</td><td>{{ c.reason ?? '–' }}</td></tr>
            } @empty { <tr><td colspan="6" class="gx-muted">Nothing recorded yet.</td></tr> }</tbody>
          </table></div></section>

        <section class="gx-card"><div class="gx-card-head"><h2>Page classifications</h2></div>
          <div class="gx-scroll"><table class="gx-table">
            <thead><tr><th>When</th><th>Page</th><th>From</th><th>To</th><th>By</th><th>Reason</th></tr></thead>
            <tbody>@for (c of h.classifications; track c.id) {
              <tr><td class="gx-nowrap">{{ c.occurredAt | date: 'd MMM y, h:mm:ss a' }}</td><td>{{ c.scanSequence }}</td>
                <td>{{ c.oldClassification | scanLabel: 'classification' }}</td><td>{{ c.newClassification | scanLabel: 'classification' }}</td>
                <td>{{ c.source === 'person' ? c.userName : 'GradeX' }}@if (c.confidence !== null) { <div class="gx-muted gx-small">{{ c.confidence | percent }} sure</div> }</td><td>{{ c.reason ?? '–' }}</td></tr>
            } @empty { <tr><td colspan="6" class="gx-muted">Nothing recorded yet.</td></tr> }</tbody>
          </table></div></section>

        <section class="gx-card"><div class="gx-card-head"><h2>Record checks</h2></div>
          <div class="gx-scroll"><table class="gx-table">
            <thead><tr><th>When</th><th>Requested by</th><th>Outcome</th><th>Checks</th></tr></thead>
            <tbody>@for (v of h.verifications; track v.id) {
              <tr><td class="gx-nowrap">{{ v.verifiedAt | date: 'd MMM y, h:mm:ss a' }}</td><td>{{ v.requestedBy ?? 'GradeX' }}</td><td><gx-check-result [result]="v.outcome" /></td>
                <td class="gx-small">@for (c of v.checks; track c.name) { <span class="check">{{ c.name }}: <gx-check-result [result]="c.result" /></span> }</td></tr>
            } @empty { <tr><td colspan="4" class="gx-muted">Not checked yet.</td></tr> }</tbody>
          </table></div></section>

        <section class="gx-card"><div class="gx-card-head"><h2>Reading runs</h2></div>
          <div class="gx-scroll"><table class="gx-table">
            <thead><tr><th>Requested</th><th>Status</th><th>Attempts</th><th>Engine</th><th>Finished</th></tr></thead>
            <tbody>@for (j of h.jobs; track j.id) {
              <tr><td class="gx-nowrap">{{ j.requestedAt | date: 'd MMM y, h:mm:ss a' }}<div class="gx-muted gx-small">{{ j.requestedBy ?? 'GradeX' }}</div></td>
                <td>{{ j.status }}@if (j.error) { <div class="gx-small bad">{{ j.error }}</div> }</td><td>{{ j.attempts }}</td><td>{{ j.engine ?? '–' }}</td>
                <td class="gx-nowrap">{{ j.completedAt ? (j.completedAt | date: 'd MMM y, h:mm:ss a') : '–' }}</td></tr>
            } @empty { <tr><td colspan="5" class="gx-muted">None.</td></tr> }</tbody>
          </table></div></section>

        <section class="gx-card"><div class="gx-card-head"><h2>Approval decisions</h2></div>
          <div class="gx-scroll"><table class="gx-table">
            <thead><tr><th>When</th><th>Decision</th><th>By</th><th>Comment</th></tr></thead>
            <tbody>@for (a of h.approvals; track a.id) {
              <tr><td class="gx-nowrap">{{ a.decidedAt | date: 'd MMM y, h:mm:ss a' }}</td><td>{{ a.decision }}</td><td>{{ a.decidedBy }}</td><td>{{ a.comment ?? '–' }}</td></tr>
            } @empty { <tr><td colspan="4" class="gx-muted">No decision yet.</td></tr> }</tbody>
          </table></div></section>
      </div>
    } @else { <div class="gx-card"><gx-state icon="hourglass_empty" heading="Loading…" /></div> }
  `,
  styles: `.check { display: inline-flex; align-items: center; gap: 4px; margin: 2px 10px 2px 0; } .bad { color: var(--gx-error-text); }`,
})
export class BookHistory {
  private readonly context = inject(BookContext);
  private readonly api = inject(AnswerBooksApi);
  protected readonly history = rxResource({ params: () => ({ id: this.context.id(), v: this.context.version() }), stream: ({ params }) => this.api.history(params.id) });
  protected message(e: unknown): string { return ApiError.from(e).message; }
  protected label(field: string): string {
    return this.context.current()?.coverFields.find(f => f.field === field)?.label ?? field;
  }
}

/** Screen 16, list: verified answer books waiting for a second person. */
@Component({
  selector: 'gx-approval-queue',
  imports: [PageHeader, DataTable, Cell, SearchField, BookStatus, DatePipe, RouterLink],
  template: `
    <gx-page-header heading="Answer book approval" description="Verified answer books waiting for approval. You cannot approve a book you scanned, corrected or settled anything on." />
    <section class="gx-card">
      <div class="gx-filters">
        <gx-search class="grow" label="Search code, barcode, roll number or candidate" [value]="list.query()['search']" (search)="list.update({ search: $event })" />
      </div>
      <gx-data-table label="Answer books waiting for approval" [list]="list" [columns]="columns" emptyText="No answer books are waiting for approval" [clickable]="true" (rowClick)="open($event)">
        <ng-template gxCell="code" let-a><a class="gx-code" [routerLink]="['/scanning/answer-books', a.id, 'approval']" (click)="$event.stopPropagation()">{{ a.code }}</a>
          <div class="gx-muted gx-small">{{ a.batchNumber }}</div></ng-template>
        <ng-template gxCell="rollNumber" let-a>{{ a.rollNumber }}<div class="gx-muted gx-small">{{ a.candidateName }}</div></ng-template>
        <ng-template gxCell="subjectCode" let-a>{{ a.subjectCode }}, paper {{ a.paperType }}</ng-template>
        <ng-template gxCell="pageCount" let-a>{{ a.pageCount }}<div class="gx-muted gx-small">{{ a.writtenPages }} written · {{ a.blankPages }} blank</div></ng-template>
        <ng-template gxCell="processedAt" let-a><span class="gx-nowrap">{{ a.processedAt | date: 'd MMM y, h:mm a' }}</span></ng-template>
        <ng-template gxCell="status" let-a><gx-book-status [status]="a.status" /></ng-template>
      </gx-data-table>
    </section>
  `,
})
export class ApprovalQueue {
  private readonly api = inject(AnswerBooksApi);
  private readonly router = inject(Router);
  protected readonly list = new PagedList<AnswerBookListItem>(q => this.api.approvalQueue(q));
  protected readonly columns: Column[] = [
    { key: 'code', label: 'Answer book' }, { key: 'barcodeSerial', label: 'Barcode' }, { key: 'rollNumber', label: 'Candidate' },
    { key: 'subjectCode', label: 'Paper' }, { key: 'pageCount', label: 'Pages' }, { key: 'processedAt', label: 'Read' }, { key: 'status', label: 'Status' },
  ];
  protected open(a: AnswerBookListItem): void { void this.router.navigate(['/scanning/answer-books', a.id, 'approval']); }
}
