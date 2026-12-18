import { DatePipe } from '@angular/common';
import { HttpEventType } from '@angular/common/http';
import { Component, DestroyRef, computed, effect, inject, input, numberAttribute, signal, untracked } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIcon } from '@angular/material/icon';
import { MatProgressBar } from '@angular/material/progress-bar';
import { MatSelectModule } from '@angular/material/select';
import { MatSlideToggle } from '@angular/material/slide-toggle';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { Subscription } from 'rxjs';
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
import { fileSize } from '../paper-uploads/paper-upload-list';
import { BatchForms } from './batch-list';
import { BOOK_STATUSES, BookStatus, ScanLabelPipe } from './scan-ui';

export const MAXIMUM_BOOK_BYTES = 50 * 1024 * 1024;
/** The server refuses a request over 300 MB; files are sent in groups below that. */
export const MAXIMUM_REQUEST_BYTES = 280 * 1024 * 1024;
const EXTENSIONS = /\.(pdf|jpe?g|png)$/i;
const TYPES = ['application/pdf', 'image/jpeg', 'image/png'];
const POLL_MS = 3000;

/** Checks the browser can make before sending a scan; the server checks the content and the checksum again. */
export function scanProblem(file: File): string | null {
  if (!TYPES.includes(file.type) && !EXTENSIONS.test(file.name)) return 'Not a PDF, JPG or PNG file.';
  if (file.size === 0) return 'This file is empty.';
  if (file.size > MAXIMUM_BOOK_BYTES) return `This file is ${fileSize(file.size)}. One answer book may be at most 50 MB.`;
  return null;
}

/** Splits files into requests the server accepts. */
export function uploadGroups(files: File[]): File[][] {
  const groups: File[][] = [];
  let current: File[] = [], size = 0;
  for (const file of files) {
    if (current.length && (size + file.size > MAXIMUM_REQUEST_BYTES || current.length >= 50)) { groups.push(current); current = []; size = 0; }
    current.push(file);
    size += file.size;
  }
  if (current.length) groups.push(current);
  return groups;
}

interface Chosen { file: File; problem: string | null; }

/** Screens 4 to 6: batch details, uploading scans, and following each answer book as it is read. */
@Component({
  selector: 'gx-batch-detail',
  imports: [PageHeader, StateMessage, DataTable, Cell, SearchField, RecordStatus, BookStatus, ScanLabelPipe, DatePipe, RouterLink,
    MatButtonModule, MatIcon, MatProgressBar, MatSlideToggle, MatFormFieldModule, MatSelectModule],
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
          <section class="gx-card gx-card-pad" aria-label="Upload scanned answer books">
            <h2>Upload scanned answer books</h2>
            <div class="drop" [class.over]="dragging()" (dragover)="$event.preventDefault(); dragging.set(true)" (dragleave)="dragging.set(false)" (drop)="dropped($event)">
              <mat-icon aria-hidden="true">upload_file</mat-icon>
              <p><strong>Drag scanned answer books here</strong><br>
                <span class="gx-muted">One PDF per answer book, cover first. JPG and PNG pages are accepted too. Up to 50 MB and 64 pages a book. Originals are stored encrypted and never changed.</span></p>
              <input #picker type="file" multiple accept=".pdf,.jpg,.jpeg,.png,application/pdf,image/jpeg,image/png" hidden (change)="picked(picker)">
              <button mat-stroked-button type="button" (click)="picker.click()"><mat-icon>folder_open</mat-icon>Choose files</button>
            </div>
            @if (chosen().length) {
              <div class="gx-scroll"><table class="gx-table chosen">
                <caption class="gx-small gx-muted">{{ ready().length }} of {{ chosen().length }} files ready to upload</caption>
                <thead><tr><th>File</th><th class="end">Size</th><th>Check</th><th></th></tr></thead>
                <tbody>@for (c of chosen(); track $index) {
                  <tr><td class="name">{{ c.file.name }}</td><td class="end gx-nowrap">{{ size(c.file.size) }}</td>
                    <td>@if (c.problem) { <span class="bad">{{ c.problem }}</span> } @else { Ready }</td>
                    <td class="end"><button mat-icon-button type="button" [attr.aria-label]="'Remove ' + c.file.name" [disabled]="uploading()" (click)="remove($index)"><mat-icon>close</mat-icon></button></td></tr>
                }</tbody>
              </table></div>
              @if (hasImages()) {
                <mat-slide-toggle [checked]="combine()" (change)="combine.set($event.checked)">Treat the chosen images as the pages of one answer book, in the order listed</mat-slide-toggle>
              }
              @if (uploading()) {
                <div class="progress" aria-live="polite"><mat-progress-bar mode="determinate" [value]="progress()" /><span class="gx-small">Sending {{ progress() }}%</span></div>
              }
              <div class="gx-row">
                <button mat-flat-button type="button" [disabled]="uploading() || !ready().length" (click)="upload(b)"><mat-icon>cloud_upload</mat-icon>
                  {{ uploading() ? 'Uploading…' : 'Upload ' + ready().length + (ready().length === 1 ? ' file' : ' files') }}</button>
                <button mat-button type="button" [disabled]="uploading()" (click)="chosen.set([])">Clear</button>
              </div>
            }
            @if (uploadError(); as e) { <p class="gx-alert error" role="alert">{{ e }}</p> }
            @if (results(); as r) {
              <div class="gx-alert" [class.info]="!r.failed" role="status"><mat-icon>{{ r.failed ? 'warning' : 'check_circle' }}</mat-icon>
                <span>{{ r.accepted }} answer {{ r.accepted === 1 ? 'book' : 'books' }} received and queued for reading. @if (r.failed) { {{ r.failed }} {{ r.failed === 1 ? 'file was' : 'files were' }} refused. }</span></div>
              @if (r.failed) {
                <ul class="refused">@for (f of r.files; track $index) { @if (f.error) { <li><strong>{{ f.fileName }}</strong>: {{ f.error }}</li> } }</ul>
              }
            }
          </section>
        } @else if (canManage && b.status === 'draft') {
          <p class="gx-alert info"><mat-icon>info</mat-icon>Open the batch to upload scans.</p>
        }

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
    .drop { display: flex; flex-wrap: wrap; align-items: center; gap: 16px; padding: 22px; border: 2px dashed var(--gx-drop-border); border-radius: var(--gx-radius); background: var(--gx-bg); }
    .drop.over { border-color: var(--gx-accent); background: var(--gx-drop-active); }
    .drop p { flex: 1 1 260px; margin: 0; } .drop > mat-icon { font-size: 36px; width: 36px; height: 36px; color: var(--gx-accent); }
    .chosen { margin: 16px 0 8px; } .name { overflow-wrap: anywhere; } .end { text-align: right; }
    .bad { color: var(--gx-error-text); }
    .progress { display: flex; align-items: center; gap: 12px; margin: 12px 0; } mat-progress-bar { flex: 1; }
    .gx-row { margin-top: 12px; } .gx-alert { margin-top: 16px; }
    .refused { margin: 8px 0 0; padding-left: 20px; overflow-wrap: anywhere; }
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
  protected readonly size = fileSize;
  protected readonly statuses = Object.entries(BOOK_STATUSES);
  protected readonly batch = rxResource({ params: () => this.id(), stream: ({ params }) => this.api.batch(params) });
  protected readonly books = new PagedList<AnswerBookListItem>(q => this.booksApi.list({ ...q, batchId: this.batchId }), {}, 25);
  protected readonly columns: Column[] = [
    { key: 'code', label: 'Answer book' }, { key: 'barcodeSerial', label: 'Barcode' }, { key: 'rollNumber', label: 'Roll number' },
    { key: 'pageCount', label: 'Pages' }, { key: 'status', label: 'Status' },
  ];

  protected readonly busy = signal(false);
  protected readonly dragging = signal(false);
  protected readonly chosen = signal<Chosen[]>([]);
  protected readonly ready = computed(() => this.chosen().filter(c => !c.problem).map(c => c.file));
  protected readonly hasImages = computed(() => this.ready().length > 1 && this.ready().every(f => /^image\//.test(f.type) || /\.(jpe?g|png)$/i.test(f.name)));
  protected readonly combine = signal(false);
  protected readonly uploading = signal(false);
  protected readonly progress = signal(0);
  protected readonly uploadError = signal<string | null>(null);
  protected readonly results = signal<UploadResult | null>(null);
  protected readonly watching = computed(() => this.books.items().some(b => b.status === 'uploaded' || b.status === 'processing'));
  private timer?: ReturnType<typeof setTimeout>;
  private request?: Subscription;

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
    inject(DestroyRef).onDestroy(() => { clearTimeout(this.timer); this.request?.unsubscribe(); this.breadcrumb.current.set(null); });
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

  protected picked(input: HTMLInputElement): void { this.add([...(input.files ?? [])]); input.value = ''; }
  protected dropped(event: DragEvent): void { event.preventDefault(); this.dragging.set(false); this.add([...(event.dataTransfer?.files ?? [])]); }
  private add(files: File[]): void {
    this.results.set(null);
    this.uploadError.set(null);
    this.chosen.update(list => [...list, ...files.map(file => ({ file, problem: scanProblem(file) }))]);
  }
  protected remove(index: number): void { this.chosen.update(list => list.filter((_, i) => i !== index)); }

  protected upload(b: Batch): void {
    const groups = this.combine() && this.hasImages() ? [this.ready()] : uploadGroups(this.ready());
    const total = this.ready().reduce((sum, f) => sum + f.size, 0) || 1;
    const combined: UploadResult = { accepted: 0, failed: 0, files: [] };
    let sent = 0;
    this.uploading.set(true);
    this.progress.set(0);
    this.uploadError.set(null);
    const next = (index: number): void => {
      if (index >= groups.length) return this.finish(combined);
      const group = groups[index];
      const groupSize = group.reduce((sum, f) => sum + f.size, 0);
      this.request = this.api.upload(b.id, group, this.combine()).subscribe({
        next: event => {
          if (event.type === HttpEventType.UploadProgress) this.progress.set(Math.round(((sent + (event.loaded / (event.total ?? groupSize)) * groupSize) / total) * 100));
          else if (event.type === HttpEventType.Response && event.body) {
            combined.accepted += event.body.accepted;
            combined.failed += event.body.failed;
            combined.files.push(...event.body.files);
            sent += groupSize;
            next(index + 1);
          }
        },
        error: (e: unknown) => {
          this.uploadError.set(`${ApiError.from(e).message}${combined.accepted ? ` ${combined.accepted} books were received before this happened.` : ''}`);
          this.finish(combined.files.length ? combined : null);
        },
      });
    };
    next(0);
  }

  private finish(result: UploadResult | null): void {
    this.uploading.set(false);
    this.results.set(result);
    if (result) {
      const refused = new Set(result.files.filter(f => f.error).map(f => f.fileName));
      this.chosen.update(list => list.filter(c => refused.has(c.file.name) && !c.problem).map(c => ({ ...c, problem: result.files.find(f => f.fileName === c.file.name)?.error ?? null })));
      if (result.accepted) this.notify.success(`${result.accepted} answer ${result.accepted === 1 ? 'book' : 'books'} uploaded. GradeX is reading them.`);
    }
    this.combine.set(false);
    this.books.reload();
    this.batch.reload();
  }

  protected openBook(a: AnswerBookListItem): void { void this.router.navigate(['/scanning/answer-books', a.id]); }
}
