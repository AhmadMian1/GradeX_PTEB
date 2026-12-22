import { DatePipe, DecimalPipe } from '@angular/common';
import { Component, DestroyRef, Injectable, computed, effect, inject, input, numberAttribute, signal, untracked } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatIcon } from '@angular/material/icon';
import { MatMenuModule } from '@angular/material/menu';
import { MatTabsModule } from '@angular/material/tabs';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { AnswerBook, ScannedFile } from '../../core/api/scanning.models';
import { AnswerBooksApi } from '../../core/api/scanning.services';
import { AuthService } from '../../core/auth/auth.service';
import { Permissions } from '../../core/auth/permissions';
import { ApiError } from '../../core/http/api-error';
import { NotificationService } from '../../core/ui/notification.service';
import { BreadcrumbService } from '../../layout/breadcrumbs';
import { DialogService } from '../../shared/dialogs';
import { PageHeader } from '../../shared/page-header';
import { StateMessage } from '../../shared/state-message';
import { fileSize } from '../paper-uploads/paper-upload-list';
import { BookStatus, CheckResultChip, ScanLabelPipe, isOpen, saveBlob } from './scan-ui';

const POLL_MS = 3000;

/** The answer book open in the booklet screens, shared by the shell and its tabs. */
@Injectable()
export class BookContext {
  private readonly api = inject(AnswerBooksApi);
  private readonly auth = inject(AuthService);
  readonly id = signal(0);
  readonly book = rxResource({ params: () => this.id() || undefined, stream: ({ params }) => this.api.get(params) });
  /** Bumped after every change, so tabs reload what they show. */
  readonly version = signal(0);
  readonly canManage = this.auth.can(Permissions.scanningManage);
  /** Whether this user may change the book now. */
  /** The loaded book, or undefined while loading or after an error. */
  readonly current = computed(() => this.book.hasValue() ? this.book.value() : undefined);
  readonly workable = computed(() => { const b = this.current(); return !!b && this.canManage && isOpen(b.status) && !b.isProcessing; });

  refresh(): void { this.book.reload(); this.version.update(n => n + 1); }
}

/** The booklet screens (7 to 13 and 16) of one answer book, as tabs. */
@Component({
  selector: 'gx-book-shell',
  providers: [BookContext],
  imports: [PageHeader, StateMessage, BookStatus, CheckResultChip, ScanLabelPipe, DatePipe, DecimalPipe, RouterLink, RouterLinkActive, RouterOutlet,
    MatButtonModule, MatIcon, MatMenuModule, MatTabsModule],
  template: `
    @if (context.book.error(); as e) {
      <div class="gx-card"><gx-state icon="menu_book" heading="This answer book could not be opened" [message]="message(e)" [retryable]="true" (retry)="context.refresh()" /></div>
    } @else if (context.current(); as b) {
      <gx-page-header class="gx-no-print" [heading]="'Answer book ' + b.code" [description]="b.examinationCode + ' · ' + b.subjectCode + ' ' + b.subjectName + ', paper ' + b.paperType + ' · batch ' + b.batchNumber">
        @if (context.canManage && !b.isProcessing && b.status !== 'approved' && b.status !== 'readyForEvaluation' && b.status !== 'rejected') {
          <button mat-stroked-button type="button" [disabled]="busy()" (click)="reprocess(b)"><mat-icon>document_scanner</mat-icon>Read again</button>
        }
        @if (canVerify && !b.isProcessing && b.status !== 'approved' && b.status !== 'readyForEvaluation' && b.status !== 'rejected') {
          <button mat-stroked-button type="button" [disabled]="busy()" (click)="verify(b)"><mat-icon>fact_check</mat-icon>Check again</button>
        }
        <button mat-stroked-button type="button" [matMenuTriggerFor]="files"><mat-icon>download</mat-icon>Original scan</button>
        <mat-menu #files="matMenu">
          @for (f of b.files; track f.id) { <button mat-menu-item type="button" (click)="download(b, f)">{{ f.fileName }} ({{ size(f.sizeBytes) }})</button> }
        </mat-menu>
      </gx-page-header>

      <section class="summary gx-card gx-card-pad gx-no-print" aria-label="Summary">
        <div><span class="gx-muted gx-small">Status</span><gx-book-status [status]="b.status" /></div>
        <div><span class="gx-muted gx-small">Barcode</span><strong>{{ b.barcodeSerial ?? 'Not read' }}</strong>
          @if (b.barcodeValidation) { <span class="gx-small" [class.bad]="b.barcodeValidation !== 'valid'">{{ b.barcodeValidation | scanLabel: 'barcode' }}</span> }</div>
        <div><span class="gx-muted gx-small">Candidate</span><strong>{{ b.rollNumber ?? 'No roll number' }}</strong><span class="gx-small">{{ b.candidateName ?? 'Not linked yet' }}</span></div>
        <div><span class="gx-muted gx-small">Pages</span><strong>{{ b.pageCount }} received</strong>
          <span class="gx-small">{{ b.writtenPages }} written · {{ b.blankPages }} blank@if (b.unaccountedPages) { · <span class="bad">{{ b.unaccountedPages }} to check</span> }</span></div>
        <div><span class="gx-muted gx-small">Verification</span>
          @if (b.verification; as v) { <gx-check-result [result]="v.outcome" /><span class="gx-small gx-muted">{{ v.verifiedAt | date: 'd MMM, h:mm a' }}</span> }
          @else { <span class="gx-small">Not checked yet</span> }</div>
        <div><span class="gx-muted gx-small">Exceptions</span><strong>{{ b.openExceptions | number }} open</strong>
          @if (b.criticalExceptions) { <span class="gx-small bad">{{ b.criticalExceptions }} critical</span> }</div>
      </section>

      @if (b.isProcessing) {
        <p class="gx-alert info" role="status"><mat-icon>sync</mat-icon>GradeX is reading this answer book on the server. This page refreshes by itself.</p>
      } @else if (b.statusReason && b.status !== 'readyForEvaluation') {
        <p class="gx-alert" [class.error]="b.status === 'exception'" [class.info]="b.status === 'verified' || b.status === 'approved'" role="status">
          <mat-icon>{{ b.status === 'exception' ? 'pause_circle' : 'info' }}</mat-icon>
          <span>{{ b.statusReason }}@if (b.openExceptions) { <a [routerLink]="['/scanning/exceptions']" [queryParams]="{ answerBookId: b.id }">See the {{ b.openExceptions }} open {{ b.openExceptions === 1 ? 'exception' : 'exceptions' }}</a> }</span></p>
      }

      <nav mat-tab-nav-bar [tabPanel]="panel" aria-label="Answer book screens">
        @for (t of tabs; track t.path) {
          <a mat-tab-link [routerLink]="t.path" routerLinkActive #active="routerLinkActive" [active]="active.isActive">{{ t.label }}</a>
        }
      </nav>
      <mat-tab-nav-panel #panel><div class="panel"><router-outlet /></div></mat-tab-nav-panel>
    } @else { <div class="gx-card"><gx-state icon="hourglass_empty" heading="Loading…" /></div> }
  `,
  styles: `
    .summary { display: grid; grid-template-columns: repeat(auto-fit, minmax(160px, 1fr)); gap: 16px; margin-bottom: 16px; }
    .summary > div { display: grid; gap: 3px; align-content: start; justify-items: start; }
    .bad { color: var(--gx-error-text); }
    .gx-alert { margin: 0 0 16px; } .gx-alert a { margin-left: 6px; }
    nav { margin-bottom: 16px; background: transparent; }
    .panel { padding-top: 4px; }
  `,
})
export class BookShell {
  protected readonly context = inject(BookContext);
  private readonly api = inject(AnswerBooksApi);
  private readonly notify = inject(NotificationService);
  private readonly dialogs = inject(DialogService);
  private readonly breadcrumb = inject(BreadcrumbService);
  readonly id = input.required({ transform: numberAttribute });

  protected readonly canVerify = inject(AuthService).can(Permissions.scanningManage, Permissions.answerBooksResolveExceptions);
  protected readonly busy = signal(false);
  protected readonly size = fileSize;
  protected readonly tabs = [
    { path: 'first-page', label: 'First page scanner' }, { path: 'pages', label: 'Answer pages' }, { path: 'verification', label: 'Record verification' },
    { path: 'approval', label: 'Approval' }, ...(inject(AuthService).can(Permissions.evaluationsView) ? [{ path: 'evaluation', label: 'AI evaluation' }] : []),
    { path: 'overview', label: 'Booklet details' }, { path: 'history', label: 'History' },
  ];
  private timer?: ReturnType<typeof setTimeout>;

  constructor() {
    effect(() => this.context.id.set(this.id()));
    effect(() => { const b = this.context.current(); this.breadcrumb.current.set(b ? b.code : null); });
    effect(() => {
      const book = this.context.current(); // a new object on every load, so polling continues while the book is read
      const processing = book?.isProcessing;
      untracked(() => { clearTimeout(this.timer); if (processing) this.timer = setTimeout(() => this.context.refresh(), POLL_MS); });
    });
    inject(DestroyRef).onDestroy(() => { clearTimeout(this.timer); this.breadcrumb.current.set(null); });
  }

  protected message(e: unknown): string { return ApiError.from(e).message; }

  protected reprocess(b: AnswerBook): void {
    this.dialogs.confirm({
      title: `Read ${b.code} again?`, confirm: 'Read again',
      message: 'GradeX reads the original scan again. Values a person entered or confirmed, and pages a person settled, are kept.',
    }).subscribe(() => this.run(this.api.reprocess(b.id), 'Reading the answer book again.'));
  }

  protected verify(b: AnswerBook): void { this.run(this.api.verify(b.id), 'Checked against the PBTE records again.'); }

  private run(request: ReturnType<AnswerBooksApi['verify']>, done: string): void {
    this.busy.set(true);
    request.subscribe({
      next: () => { this.busy.set(false); this.notify.success(done); this.context.refresh(); },
      error: () => this.busy.set(false),
    });
  }

  protected download(b: AnswerBook, f: ScannedFile): void {
    this.api.original(b.id, f.id).subscribe({
      next: blob => saveBlob(blob, f.fileName),
      error: (e: unknown) => this.notify.error(ApiError.from(e).message),
    });
  }
}
