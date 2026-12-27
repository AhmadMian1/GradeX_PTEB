import { DatePipe } from '@angular/common';
import { Component, DestroyRef, computed, effect, inject, input, numberAttribute, signal, untracked } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIcon } from '@angular/material/icon';
import { MatSelectModule } from '@angular/material/select';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { AnswerBookListItem, Batch, UploadResult } from '../../core/api/scanning.models';
import { AnswerBooksApi, ScanningApi } from '../../core/api/scanning.services';
import { AuthService } from '../../core/auth/auth.service';
import { Permissions } from '../../core/auth/permissions';
import { ApiError } from '../../core/http/api-error';
import { NotificationService } from '../../core/ui/notification.service';
import { BreadcrumbService } from '../../layout/breadcrumbs';
import { Cell, Column, DataTable } from '../../shared/data-table';
import { DialogService } from '../../shared/dialogs';
import { PageHeader } from '../../shared/page-header';
import { PagedList } from '../../shared/paged-list';
import { RecordStatus } from '../../shared/record-status';
import { SearchField } from '../../shared/search-field';
import { StateMessage } from '../../shared/state-message';
import { BatchForms } from './batch-list';
import { AnswerPagesPanel } from './answer-pages';
import { BOOK_STATUSES, BookStatus, ScanLabelPipe } from './scan-ui';
import { ScanUploader } from './scan-uploader';

const POLL_MS = 3000;


/** Screens 4 to 6: batch details, the two scanning steps (first pages, then answer pages), and following each answer book as it is read. */
@Component({
  selector: 'gx-batch-detail',
  imports: [PageHeader, StateMessage, DataTable, Cell, SearchField, RecordStatus, BookStatus, ScanLabelPipe, DatePipe, RouterLink,
    MatButtonModule, MatIcon, MatFormFieldModule, MatSelectModule, ScanUploader, AnswerPagesPanel],
  template: `
    @if (batch.error(); as e) {
      <div class="gx-card"><gx-state icon="inventory_2" heading="This batch could not be opened" [message]="message(e)" [retryable]="true" (retry)="batch.reload()" /></div>
    } @else if (batch.value(); as b) {
      <gx-page-header [heading]="'Batch ' + b.batchNumber" [description]="b.examinationCode + ' · ' + b.subjectCode + ' ' + b.subjectName + ', paper ' + b.paperType">
        @if (canManage) {
          @if (b.status === 'draft') {
            <button mat-stroked-button type="button" (click)="edit(b)"><mat-icon>edit</mat-icon>Change</button>
            <button mat-flat-button type="button" [disabled]="busy()" (click)="setStatus(b, 'open')"><mat-icon>play_arrow</mat-icon>Open for scanning</button>
          }
          @if (b.status === 'open') { <button mat-stroked-button type="button" [disabled]="busy()" (click)="setStatus(b, 'closed')"><mat-icon>lock</mat-icon>Close batch</button> }
          @if (b.status === 'closed') { <button mat-stroked-button type="button" [disabled]="busy()" (click)="setStatus(b, 'open')"><mat-icon>lock_open</mat-icon>Reopen</button> }
        }
        <a mat-stroked-button routerLink="/scanning/exceptions" [queryParams]="{ batchId: b.id }"><mat-icon>report</mat-icon>Exceptions ({{ b.openExceptions }})</a>
      </gx-page-header>

      <div class="gx-stack">
        <section class="gx-card gx-card-pad">
          <dl class="gx-facts facts">
            <div><dt>Status</dt><dd><gx-record-status [status]="b.status" /></dd></div>
            <div><dt>Examination</dt><dd>{{ b.examinationName }} ({{ b.session }})</dd></div>
            <div><dt>Paper</dt><dd>{{ b.paperTitle }}@if (b.examDate) {, {{ b.examDate | date: 'd MMM y' }}}</dd></div>
            <div><dt>Technology</dt><dd>{{ b.technology ?? 'Any that sit this paper' }}</dd></div>
            <div><dt>Centre</dt><dd>{{ b.centre ?? '–' }}</dd></div>
            <div><dt>Scan date</dt><dd>{{ b.scanDate | date: 'd MMM y' }}</dd></div>
            <div><dt>Operator</dt><dd>{{ b.operator }}</dd></div>
            <div><dt>Files uploaded</dt><dd>{{ b.files }}</dd></div>
          </dl>
          @if (b.description) { <p class="gx-muted">{{ b.description }}</p> }
          @if (b.books.length) {
            <div class="counts" aria-label="Answer books by status">
              @for (s of b.books; track s.status) {
                <button type="button" class="count" (click)="books.update({ status: s.status })"><gx-book-status [status]="s.status" /> <strong>{{ s.count }}</strong></button>
              }
            </div>
          }
        </section>

        @if (canManage && b.status === 'open') {
          <div class="steps">
            <gx-scan-uploader step="Step 1" heading="Scan the first pages" icon="badge" dropLabel="Drag the scanned first pages here"
              instructions="Scan only the front page of each answer book. Every page becomes one answer book: its serial number, barcode, roll number, name, date and subject are read from it. A PDF may hold many first pages, one per page."
              [send]="sendFirstPages" [describe]="describeFirstPages" (done)="uploaded()" />
            <gx-scan-uploader step="Step 2" heading="Scan the answer pages" icon="auto_stories" dropLabel="Drag the scanned answer pages here"
              instructions="Scan the written pages of the books whose first page is already scanned, in any order and in as many files as needed. Each page goes into its book by the barcode printed on it and is put in page order. Pages without a usable barcode wait below for a person."
              [send]="sendAnswerPages" [describe]="describeAnswerPages" (done)="uploaded()" />
          </div>
        } @else if (canManage && b.status === 'draft') {
          <p class="gx-alert info"><mat-icon>info</mat-icon>Open the batch to upload scans.</p>
        }
        <gx-answer-pages [batchId]="b.id" [open]="b.status === 'open'" [canManage]="canManage" [refresh]="refresh()" (changed)="books.reload(); batch.reload()" />

        <section class="gx-card" aria-label="Answer books in this batch">
          <div class="gx-card-head"><h2>Answer books</h2>
            @if (watching()) { <span class="gx-small gx-muted live"><mat-icon>sync</mat-icon>Reading in progress, refreshing</span> }</div>
          <div class="gx-filters">
            <gx-search class="grow" label="Search code, barcode or roll number" [value]="books.query()['search']" (search)="books.update({ search: $event })" />
            <mat-form-field subscriptSizing="dynamic"><mat-label>Status</mat-label>
              <mat-select [value]="books.query()['status'] ?? ''" (valueChange)="books.update({ status: $event })">
                <mat-option value="">Any status</mat-option>
                @for (s of statuses; track s[0]) { <mat-option [value]="s[0]">{{ s[1].label }}</mat-option> }
              </mat-select></mat-form-field>
            @if (books.filtered()) { <button mat-button type="button" (click)="books.clear()">Clear filters</button> }
          </div>
          <gx-data-table label="Answer books in this batch" [list]="books" [columns]="columns" emptyText="No answer books uploaded yet" [clickable]="true" (rowClick)="openBook($event)">
            <ng-template gxCell="code" let-a><a class="gx-code" [routerLink]="['/scanning/answer-books', a.id]" (click)="$event.stopPropagation()">{{ a.code }}</a>
              <div class="gx-muted gx-small">{{ a.createdAt | date: 'd MMM y, h:mm a' }}</div></ng-template>
            <ng-template gxCell="barcodeSerial" let-a>{{ a.barcodeSerial ?? '–' }}@if (a.barcodeValidation && a.barcodeValidation !== 'valid') { <div class="gx-small bad">{{ a.barcodeValidation | scanLabel: 'barcode' }}</div> }</ng-template>
            <ng-template gxCell="rollNumber" let-a>{{ a.rollNumber ?? '–' }}<div class="gx-muted gx-small">{{ a.candidateName ?? '' }}</div></ng-template>
            <ng-template gxCell="pageCount" let-a><span class="gx-nowrap">{{ a.pageCount }} received</span>
              <div class="gx-muted gx-small gx-nowrap">{{ a.writtenPages }} written · {{ a.blankPages }} blank@if (a.unaccountedPages) { · <span class="bad">{{ a.unaccountedPages }} to check</span> }</div></ng-template>
            <ng-template gxCell="status" let-a><gx-book-status [status]="a.status" />@if (a.openExceptions) { <div class="gx-small gx-muted">{{ a.openExceptions }} open ({{ a.criticalExceptions }} critical)</div> }</ng-template>
          </gx-data-table>
        </section>
      </div>
    } @else { <div class="gx-card"><gx-state icon="hourglass_empty" heading="Loading…" /></div> }
  `,
  styles: `
    h2 { margin: 0 0 12px; }
    .facts { grid-template-columns: repeat(auto-fit, minmax(200px, 1fr)); }
    .counts { display: flex; flex-wrap: wrap; gap: 8px; margin-top: 16px; }
    .count { display: inline-flex; align-items: center; gap: 6px; border: 1px solid var(--gx-line); border-radius: 6px; background: var(--gx-white); padding: 4px 8px; cursor: pointer; font: inherit; }
    .count:hover { background: var(--gx-hover); }
    .steps { display: grid; grid-template-columns: repeat(auto-fit, minmax(380px, 1fr)); gap: 16px; align-items: start; }
    .bad { color: var(--gx-error-text); }
    .live { display: inline-flex; align-items: center; gap: 4px; } .live mat-icon { font-size: 18px; width: 18px; height: 18px; }
  `,
})
export class BatchDetailPage {
  private readonly api = inject(ScanningApi);
  private readonly booksApi = inject(AnswerBooksApi);
  private readonly router = inject(Router);
  private readonly notify = inject(NotificationService);
  private readonly dialogs = inject(DialogService);
  private readonly batchForms = inject(BatchForms);
  private readonly breadcrumb = inject(BreadcrumbService);
  readonly id = input.required({ transform: numberAttribute });
  private readonly batchId = Number(inject(ActivatedRoute).snapshot.paramMap.get('id'));

  protected readonly canManage = inject(AuthService).can(Permissions.scanningManage);
  protected readonly statuses = Object.entries(BOOK_STATUSES);
  protected readonly batch = rxResource({ params: () => this.id(), stream: ({ params }) => this.api.batch(params) });
  protected readonly books = new PagedList<AnswerBookListItem>(q => this.booksApi.list({ ...q, batchId: this.batchId }), {}, 25);
  protected readonly columns: Column[] = [
    { key: 'code', label: 'Answer book' }, { key: 'barcodeSerial', label: 'Barcode' }, { key: 'rollNumber', label: 'Roll number' },
    { key: 'pageCount', label: 'Pages' }, { key: 'status', label: 'Status' },
  ];

  protected readonly busy = signal(false);
  protected readonly refresh = signal(0);
  protected readonly sendFirstPages = (files: File[]) => this.api.uploadFirstPages(this.batchId, files);
  protected readonly sendAnswerPages = (files: File[]) => this.api.uploadAnswerPiles(this.batchId, files);
  protected readonly describeFirstPages = (r: UploadResult) =>
    `${r.accepted} first ${r.accepted === 1 ? 'page' : 'pages'} received: ${r.accepted === 1 ? 'one answer book was' : r.accepted + ' answer books were'} started and ${r.accepted === 1 ? 'is' : 'are'} being read.`;
  protected readonly describeAnswerPages = (r: UploadResult) =>
    `${r.accepted} ${r.accepted === 1 ? 'file' : 'files'} of answer pages received. GradeX is sorting the pages into their answer books by barcode.`;
  protected readonly watching = computed(() => this.books.items().some(b => b.status === 'uploaded' || b.status === 'processing'));
  private timer?: ReturnType<typeof setTimeout>;

  constructor() {
    effect(() => { const b = this.batch.hasValue() ? this.batch.value() : null; if (b) this.breadcrumb.current.set(b.batchNumber); });
    // Follow the reading of each book until none is waiting (screen 6).
    effect(() => {
      // Runs after every load of the list, not only when "still reading" changes, so polling continues while books are read.
      const watching = this.books.items().some(b => b.status === 'uploaded' || b.status === 'processing');
      untracked(() => {
        clearTimeout(this.timer);
        if (watching) this.timer = setTimeout(() => { this.books.reload(); this.batch.reload(); }, POLL_MS);
      });
    });
    inject(DestroyRef).onDestroy(() => { clearTimeout(this.timer); this.breadcrumb.current.set(null); });
  }

  protected message(e: unknown): string { return ApiError.from(e).message; }

  protected edit(b: Batch): void { this.batchForms.open(b).subscribe(() => { this.notify.success('Batch saved.'); this.batch.reload(); }); }

  protected setStatus(b: Batch, status: 'open' | 'closed'): void {
    const run = () => {
      this.busy.set(true);
      this.api.setBatchStatus(b.id, status).subscribe({
        next: () => { this.busy.set(false); this.notify.success(status === 'open' ? 'The batch is open for scanning.' : 'The batch is closed.'); this.batch.reload(); },
        error: () => this.busy.set(false),
      });
    };
    if (status === 'open') return run();
    this.dialogs.confirm({ title: `Close ${b.batchNumber}?`, message: 'No more scans can be uploaded to a closed batch. Books already in it can still be checked and approved. You can reopen it later.', confirm: 'Close batch' })
      .subscribe(run);
  }

  protected uploaded(): void {
    this.refresh.update(n => n + 1);
    this.books.reload();
    this.batch.reload();
  }

  protected openBook(a: AnswerBookListItem): void { void this.router.navigate(['/scanning/answer-books', a.id]); }
}
