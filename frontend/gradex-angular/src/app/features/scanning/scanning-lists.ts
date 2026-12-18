import { DatePipe } from '@angular/common';
import { Component, computed, inject, signal } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIcon } from '@angular/material/icon';
import { MatSelectModule } from '@angular/material/select';
import { Router, RouterLink } from '@angular/router';
import { catchError, finalize, of } from 'rxjs';
import { ExaminationsApi } from '../../core/api/academic.services';
import { AnswerBookListItem, BarcodeImportResult, BarcodeInventoryItem, ReadyBook } from '../../core/api/scanning.models';
import { AnswerBooksApi, ScanningApi } from '../../core/api/scanning.services';
import { AuthService } from '../../core/auth/auth.service';
import { Permissions } from '../../core/auth/permissions';
import { ApiError } from '../../core/http/api-error';
import { NotificationService } from '../../core/ui/notification.service';
import { Can } from '../../shared/can.directive';
import { Cell, Column, DataTable } from '../../shared/data-table';
import { FormDialogs } from '../../shared/form-dialog';
import { PageHeader } from '../../shared/page-header';
import { PagedList } from '../../shared/paged-list';
import { SearchField } from '../../shared/search-field';
import { StatusChip } from '../../shared/status-chip';
import { BOOK_STATUSES, BookStatus, ScanLabelPipe } from './scan-ui';

/** Every scanned answer book, across batches. */
@Component({
  selector: 'gx-answer-book-list',
  imports: [PageHeader, DataTable, Cell, SearchField, BookStatus, ScanLabelPipe, DatePipe, RouterLink, MatButtonModule, MatFormFieldModule, MatSelectModule],
  template: `
    <gx-page-header heading="Answer books" description="Every scanned answer book. Open one to check its barcode, cover, records and pages." />
    <section class="gx-card">
      <div class="gx-filters">
        <gx-search class="grow" label="Search code, barcode, roll number, candidate or batch" [value]="list.query()['search']" (search)="list.update({ search: $event })" />
        <mat-form-field subscriptSizing="dynamic"><mat-label>Examination</mat-label>
          <mat-select [value]="list.query()['examinationId'] ?? ''" (valueChange)="list.update({ examinationId: $event })">
            <mat-option value="">All examinations</mat-option>
            @for (e of exams.value() ?? []; track e.id) { <mat-option [value]="'' + e.id">{{ e.code }}</mat-option> }
          </mat-select></mat-form-field>
        <mat-form-field subscriptSizing="dynamic"><mat-label>Status</mat-label>
          <mat-select [value]="list.query()['status'] ?? ''" (valueChange)="list.update({ status: $event })">
            <mat-option value="">Any status</mat-option>
            @for (s of statuses; track s[0]) { <mat-option [value]="s[0]">{{ s[1].label }}</mat-option> }
          </mat-select></mat-form-field>
        @if (list.filtered()) { <button mat-button type="button" (click)="list.clear()">Clear filters</button> }
      </div>
      <gx-data-table label="Answer books" [list]="list" [columns]="columns" emptyText="No answer books scanned yet" [clickable]="true" (rowClick)="open($event)">
        <ng-template gxCell="code" let-a><a class="gx-code" [routerLink]="['/scanning/answer-books', a.id]" (click)="$event.stopPropagation()">{{ a.code }}</a>
          <div class="gx-muted gx-small"><a [routerLink]="['/scanning/batches', a.batchId]" (click)="$event.stopPropagation()">{{ a.batchNumber }}</a></div></ng-template>
        <ng-template gxCell="barcodeSerial" let-a>{{ a.barcodeSerial ?? '–' }}@if (a.barcodeValidation && a.barcodeValidation !== 'valid') { <div class="gx-small bad">{{ a.barcodeValidation | scanLabel: 'barcode' }}</div> }</ng-template>
        <ng-template gxCell="rollNumber" let-a>{{ a.rollNumber ?? '–' }}<div class="gx-muted gx-small">{{ a.candidateName ?? '' }}</div></ng-template>
        <ng-template gxCell="subjectCode" let-a>{{ a.subjectCode }}, paper {{ a.paperType }}</ng-template>
        <ng-template gxCell="pageCount" let-a><span class="gx-nowrap">{{ a.pageCount }} received</span>
          <div class="gx-muted gx-small gx-nowrap">{{ a.writtenPages }} written · {{ a.blankPages }} blank@if (a.unaccountedPages) { · <span class="bad">{{ a.unaccountedPages }} to check</span> }</div></ng-template>
        <ng-template gxCell="createdAt" let-a><span class="gx-nowrap">{{ a.createdAt | date: 'd MMM y, h:mm a' }}</span></ng-template>
        <ng-template gxCell="status" let-a><gx-book-status [status]="a.status" />@if (a.openExceptions) { <div class="gx-small gx-muted">{{ a.openExceptions }} open ({{ a.criticalExceptions }} critical)</div> }</ng-template>
      </gx-data-table>
    </section>
  `,
  styles: `.bad { color: var(--gx-error-text); }`,
})
export class AnswerBookList {
  private readonly api = inject(AnswerBooksApi);
  private readonly scanning = inject(ScanningApi);
  private readonly router = inject(Router);
  protected readonly statuses = Object.entries(BOOK_STATUSES);
  protected readonly exams = rxResource({ stream: () => this.scanning.options().pipe(catchError(() => of([]))) });
  protected readonly list = new PagedList<AnswerBookListItem>(q => this.api.list(q));
  protected readonly columns: Column[] = [
    { key: 'code', label: 'Answer book' }, { key: 'barcodeSerial', label: 'Barcode' }, { key: 'rollNumber', label: 'Candidate' }, { key: 'subjectCode', label: 'Paper' },
    { key: 'pageCount', label: 'Pages' }, { key: 'createdAt', label: 'Uploaded' }, { key: 'status', label: 'Status' },
  ];
  protected open(a: AnswerBookListItem): void { void this.router.navigate(['/scanning/answer-books', a.id]); }
}

/** Screen 17: approved answer books handed over to AI evaluation, and those waiting for their marking scheme. */
@Component({
  selector: 'gx-ready-list',
  imports: [PageHeader, DataTable, Cell, SearchField, BookStatus, Can, DatePipe, RouterLink, MatButtonModule, MatIcon, MatFormFieldModule, MatSelectModule],
  template: `
    <gx-page-header heading="Ready for AI evaluation" description="Approved answer books. They move to AI evaluation once their paper has an approved answer key and marking rubric. AI marks are recommendations only.">
      <button *gxCan="P.answerBooksApprove" mat-stroked-button type="button" [disabled]="busy()" (click)="handOver()"><mat-icon>send</mat-icon>Hand over waiting books</button>
    </gx-page-header>
    <section class="gx-card">
      <div class="gx-filters">
        <gx-search class="grow" label="Search code, barcode, roll number or candidate" [value]="list.query()['search']" (search)="list.update({ search: $event })" />
        <mat-form-field subscriptSizing="dynamic"><mat-label>Examination</mat-label>
          <mat-select [value]="list.query()['examinationId'] ?? ''" (valueChange)="list.update({ examinationId: $event })">
            <mat-option value="">All examinations</mat-option>
            @for (e of exams.value() ?? []; track e.id) { <mat-option [value]="'' + e.id">{{ e.code }}</mat-option> }
          </mat-select></mat-form-field>
        <mat-form-field subscriptSizing="dynamic"><mat-label>Status</mat-label>
          <mat-select [value]="list.query()['status'] ?? ''" (valueChange)="list.update({ status: $event })">
            <mat-option value="">Approved or ready</mat-option><mat-option value="readyForEvaluation">Ready for AI evaluation</mat-option>
            <mat-option value="approved">Approved, waiting for marking scheme</mat-option>
          </mat-select></mat-form-field>
        @if (list.filtered()) { <button mat-button type="button" (click)="list.clear()">Clear filters</button> }
      </div>
      <gx-data-table label="Answer books ready for evaluation" [list]="list" [columns]="columns" emptyText="No approved answer books yet" [clickable]="true" (rowClick)="open($event)">
        <ng-template gxCell="code" let-a><a class="gx-code" [routerLink]="['/scanning/answer-books', a.id]" (click)="$event.stopPropagation()">{{ a.code }}</a>
          <div class="gx-muted gx-small">{{ a.batchNumber }} · {{ a.barcodeSerial }}</div></ng-template>
        <ng-template gxCell="rollNumber" let-a>{{ a.rollNumber }}<div class="gx-muted gx-small">{{ a.candidateName }} · {{ a.registrationNumber }}</div></ng-template>
        <ng-template gxCell="subjectCode" let-a>{{ a.subjectCode }} {{ a.subjectName }}<div class="gx-muted gx-small">{{ a.examinationCode }} · paper {{ a.paperType }}, version {{ a.paperVersionNumber }}</div></ng-template>
        <ng-template gxCell="pageCount" let-a>{{ a.pageCount }}<div class="gx-muted gx-small">{{ a.writtenPages }} written · {{ a.blankPages }} blank</div></ng-template>
        <ng-template gxCell="approvedAt" let-a><span class="gx-nowrap">{{ a.approvedAt | date: 'd MMM y, h:mm a' }}</span><div class="gx-muted gx-small">{{ a.approvedBy }}</div></ng-template>
        <ng-template gxCell="status" let-a><gx-book-status [status]="a.status" /></ng-template>
      </gx-data-table>
    </section>
  `,
})
export class ReadyList {
  private readonly api = inject(AnswerBooksApi);
  private readonly scanning = inject(ScanningApi);
  private readonly router = inject(Router);
  private readonly notify = inject(NotificationService);
  protected readonly P = Permissions;
  protected readonly busy = signal(false);
  protected readonly exams = rxResource({ stream: () => this.scanning.options().pipe(catchError(() => of([]))) });
  protected readonly list = new PagedList<ReadyBook>(q => this.api.ready(q));
  protected readonly columns: Column[] = [
    { key: 'code', label: 'Answer book' }, { key: 'rollNumber', label: 'Candidate' }, { key: 'subjectCode', label: 'Paper' },
    { key: 'pageCount', label: 'Pages' }, { key: 'approvedAt', label: 'Approved' }, { key: 'status', label: 'Status' },
  ];

  protected handOver(): void {
    this.busy.set(true);
    this.api.handOver().pipe(finalize(() => this.busy.set(false))).subscribe(({ moved }) => {
      this.notify.success(moved ? `${moved} answer ${moved === 1 ? 'book' : 'books'} handed over to AI evaluation.` : 'No waiting book has an approved answer key and rubric yet.');
      this.list.reload();
    });
  }
  protected open(b: ReadyBook): void { void this.router.navigate(['/scanning/answer-books', b.id]); }
}

/** The answer-book serial numbers issued for each examination. A barcode is valid only for the examination it was issued for. */
@Component({
  selector: 'gx-barcode-inventory',
  imports: [PageHeader, DataTable, Cell, SearchField, StatusChip, Can, RouterLink, MatButtonModule, MatIcon, MatFormFieldModule, MatSelectModule],
  template: `
    <gx-page-header heading="Barcode inventory" description="Serial numbers printed on the answer books issued for each examination. The barcode identifies only the physical answer book, never the candidate.">
      <ng-container *gxCan="P.barcodeInventoryManage">
        <input #picker type="file" accept=".csv,.xlsx,text/csv,application/vnd.openxmlformats-officedocument.spreadsheetml.sheet" hidden (change)="import(picker)">
        <button mat-stroked-button type="button" [disabled]="!examinationId() || busy()" (click)="picker.click()"><mat-icon>upload_file</mat-icon>Import list</button>
        <button mat-flat-button type="button" [disabled]="!examinationId() || busy()" (click)="addRange()"><mat-icon>add</mat-icon>Add a range</button>
      </ng-container>
    </gx-page-header>

    @if (summary.hasValue() ? summary.value() : null; as all) {
      @if (all.length) {
        <section class="summary" aria-label="Serial numbers by examination">
          @for (s of all; track s.examinationId) {
            <button type="button" class="gx-card gx-card-pad exam" [class.active]="examinationId() === s.examinationId" (click)="list.update({ examinationId: '' + s.examinationId })">
              <strong>{{ s.examinationCode }}</strong><span class="gx-small">{{ s.issued }} issued · {{ s.used }} used · {{ s.voided }} voided</span></button>
          }
        </section>
      }
    }

    <section class="gx-card">
      <div class="gx-filters">
        <mat-form-field subscriptSizing="dynamic"><mat-label>Examination</mat-label>
          <mat-select [value]="list.query()['examinationId'] ?? ''" (valueChange)="list.update({ examinationId: $event })">
            <mat-option value="">All examinations</mat-option>
            @for (e of exams.value() ?? []; track e.id) { <mat-option [value]="'' + e.id">{{ e.code }}: {{ e.name }}</mat-option> }
          </mat-select></mat-form-field>
        <gx-search class="grow" label="Search serial number" [value]="list.query()['search']" (search)="list.update({ search: $event })" />
        <mat-form-field subscriptSizing="dynamic"><mat-label>Status</mat-label>
          <mat-select [value]="list.query()['status'] ?? ''" (valueChange)="list.update({ status: $event })">
            <mat-option value="">Any status</mat-option><mat-option value="issued">Issued</mat-option><mat-option value="voided">Voided</mat-option>
          </mat-select></mat-form-field>
        <mat-form-field subscriptSizing="dynamic"><mat-label>Use</mat-label>
          <mat-select [value]="list.query()['used'] ?? ''" (valueChange)="list.update({ used: $event })">
            <mat-option value="">Used or not</mat-option><mat-option value="true">Used by an answer book</mat-option><mat-option value="false">Not used yet</mat-option>
          </mat-select></mat-form-field>
        @if (list.filtered()) { <button mat-button type="button" (click)="list.clear()">Clear filters</button> }
      </div>
      @if (canManage && !examinationId()) { <p class="gx-small gx-muted hint">Choose an examination to import or add serial numbers for it.</p> }
      @if (result(); as r) {
        <div class="gx-alert" [class.info]="!r.failed" role="status"><mat-icon>{{ r.failed ? 'warning' : 'check_circle' }}</mat-icon>
          <span>{{ r.added }} added, {{ r.alreadyListed }} already listed, {{ r.failed }} refused.</span></div>
        @if (r.problems.length) {
          <ul class="problems">@for (p of r.problems.slice(0, 20); track $index) { <li>Line {{ p.line }}@if (p.serial) { ({{ p.serial }}) }: {{ p.error }}</li> }
            @if (r.problems.length > 20) { <li>and {{ r.problems.length - 20 }} more.</li> }</ul>
        }
      }
      @if (error(); as e) { <p class="gx-alert error" role="alert">{{ e }}</p> }
      <gx-data-table label="Barcode inventory" [list]="list" [columns]="columns" emptyText="No serial numbers issued yet">
        <ng-template gxCell="serial" let-i><span class="gx-code">{{ i.serial }}</span></ng-template>
        <ng-template gxCell="centre" let-i>{{ i.centre ?? '–' }}</ng-template>
        <ng-template gxCell="answerBookCode" let-i>@if (i.answerBookId) { <a [routerLink]="['/scanning/answer-books', i.answerBookId]">{{ i.answerBookCode }}</a> } @else { <span class="gx-muted">Not used</span> }</ng-template>
        <ng-template gxCell="status" let-i><gx-status [tone]="i.status === 'issued' ? 'good' : 'neutral'">{{ i.status === 'issued' ? 'Issued' : 'Voided' }}</gx-status>
          @if (i.voidReason) { <div class="gx-small gx-muted">{{ i.voidReason }}</div> }</ng-template>
        <ng-template gxCell="actions" let-i>@if (canManage && i.status === 'issued' && !i.answerBookId) {
          <button mat-button type="button" (click)="voidSerial(i)">Void</button> }</ng-template>
      </gx-data-table>
    </section>
  `,
  styles: `
    .summary { display: grid; grid-template-columns: repeat(auto-fill, minmax(220px, 1fr)); gap: 12px; margin-bottom: 16px; }
    .exam { display: grid; gap: 4px; text-align: left; font: inherit; color: inherit; cursor: pointer; }
    .exam.active { outline: 2px solid var(--gx-accent); } .exam:hover { background: var(--gx-hover); }
    .hint, .gx-alert, .problems { margin: 0 20px 12px; } .problems { padding-left: 20px; overflow-wrap: anywhere; }
  `,
})
export class BarcodeInventoryPage {
  private readonly api = inject(ScanningApi);
  private readonly examinations = inject(ExaminationsApi);
  private readonly forms = inject(FormDialogs);
  private readonly notify = inject(NotificationService);
  protected readonly P = Permissions;
  protected readonly canManage = inject(AuthService).can(Permissions.barcodeInventoryManage);
  protected readonly exams = rxResource({ stream: () => this.examinations.options().pipe(catchError(() => of([]))) });
  protected readonly summary = rxResource({ stream: () => this.api.barcodeSummary() });
  protected readonly list = new PagedList<BarcodeInventoryItem>(q => this.api.barcodes(q), {}, 25);
  protected readonly examinationId = computed(() => Number(this.list.query()['examinationId']) || null);
  protected readonly busy = signal(false);
  protected readonly result = signal<BarcodeImportResult | null>(null);
  protected readonly error = signal<string | null>(null);
  protected readonly columns: Column[] = [
    { key: 'serial', label: 'Serial number' }, { key: 'examinationCode', label: 'Examination' }, { key: 'centre', label: 'Centre' },
    { key: 'answerBookCode', label: 'Answer book' }, { key: 'status', label: 'Status' }, { key: 'actions', label: '', align: 'end' },
  ];

  protected import(input: HTMLInputElement): void {
    const file = input.files?.[0];
    input.value = '';
    const examinationId = this.examinationId();
    if (!file || !examinationId) return;
    this.busy.set(true);
    this.error.set(null);
    this.api.importBarcodes(examinationId, file).pipe(finalize(() => this.busy.set(false))).subscribe({
      next: r => this.done(r),
      error: (e: unknown) => this.error.set(ApiError.from(e).message),
    });
  }

  protected addRange(): void {
    const examinationId = this.examinationId();
    if (!examinationId) return;
    this.forms.open<BarcodeImportResult>({
      title: 'Add a range of serial numbers', submit: 'Add',
      note: 'For example: prefix empty, from 123456001 to 123457000. Numbers are padded with zeros to the width given.',
      fields: [
        { key: 'prefix', label: 'Prefix', maxLength: 20, hint: 'Letters or digits printed before the number, if any.' },
        { key: 'first', label: 'From', type: 'number', required: true, min: 0 },
        { key: 'last', label: 'To', type: 'number', required: true, min: 0 },
        { key: 'width', label: 'Digits', type: 'number', required: true, min: 1, max: 18, value: 9, hint: 'How many digits the number has, with leading zeros.' },
        { key: 'centre', label: 'Centre', maxLength: 100 },
      ],
      save: v => this.api.addBarcodeRange({ ...v, examinationId }),
    }).subscribe(r => this.done(r));
  }

  protected voidSerial(item: BarcodeInventoryItem): void {
    this.forms.open<true>({
      title: `Void ${item.serial}?`, submit: 'Void',
      note: 'A voided serial number can no longer be used by any answer book. This is kept in the audit log.',
      fields: [{ key: 'reason', label: 'Reason', type: 'textarea', required: true, maxLength: 500, hint: 'For example: book spoiled at the centre.' }],
      save: v => this.api.voidBarcode(item.id, v['reason']),
    }).subscribe(() => { this.notify.success(`${item.serial} voided.`); this.list.reload(); this.summary.reload(); });
  }

  private done(r: BarcodeImportResult): void {
    this.result.set(r);
    if (r.added) this.notify.success(`${r.added} serial ${r.added === 1 ? 'number' : 'numbers'} added.`);
    this.list.reload();
    this.summary.reload();
  }
}
