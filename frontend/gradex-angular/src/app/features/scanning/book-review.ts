import { DatePipe, PercentPipe } from '@angular/common';
import { Component, computed, effect, inject, signal, untracked } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatCheckbox } from '@angular/material/checkbox';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIcon } from '@angular/material/icon';
import { MatInput } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { RouterLink } from '@angular/router';
import { finalize } from 'rxjs';
import { AnswerBook, CoverField, VerificationFinding } from '../../core/api/scanning.models';
import { AnswerBooksApi } from '../../core/api/scanning.services';
import { ApiError } from '../../core/http/api-error';
import { NotificationService } from '../../core/ui/notification.service';
import { StateMessage } from '../../shared/state-message';
import { StatusChip } from '../../shared/status-chip';
import { fileSize } from '../paper-uploads/paper-upload-list';
import { BookContext } from './book-shell';
import { CheckResultChip, ScanImage, ScanLabelPipe } from './scan-ui';

/** Values under this confidence wait for a person, as on the server. */
export const RELIABLE = 0.85;

/** Screen 10: the assembled booklet and the records it is linked to. */
@Component({
  selector: 'gx-book-overview',
  imports: [DatePipe, RouterLink, ScanLabelPipe],
  template: `
    @if (context.current(); as b) {
      <div class="grid">
        <section class="gx-card gx-card-pad">
          <h2>Candidate</h2>
          <dl class="gx-facts">
            <div><dt>Roll number</dt><dd>{{ b.rollNumber ?? '–' }}</dd></div>
            <div><dt>Name</dt><dd>@if (b.candidateId) { <a [routerLink]="['/candidates', b.candidateId]">{{ b.candidateName }}</a> } @else { Not linked yet }</dd></div>
            <div><dt>Father's name</dt><dd>{{ b.fatherName ?? '–' }}</dd></div>
            <div><dt>Registration number</dt><dd>{{ b.registrationNumber ?? '–' }}</dd></div>
            <div><dt>Technology</dt><dd>{{ b.technology ?? '–' }}</dd></div>
            <div><dt>Registered for this subject</dt><dd>{{ b.registrationSubjectId ? 'Yes' : 'Not confirmed' }}</dd></div>
          </dl>
          <p class="gx-muted gx-small">The candidate is found by the roll number on the cover and the official registration. The barcode identifies only the physical answer book.</p>
        </section>
        <section class="gx-card gx-card-pad">
          <h2>Examination and paper</h2>
          <dl class="gx-facts">
            <div><dt>Examination</dt><dd>{{ b.examinationName }} ({{ b.examinationCode }}, {{ b.session }})</dd></div>
            <div><dt>Subject</dt><dd>{{ b.subjectCode }} {{ b.subjectName }}</dd></div>
            <div><dt>Paper</dt><dd><a [routerLink]="['/papers', b.paperId]">{{ b.paperTitle }}</a>, paper {{ b.paperType }}</dd></div>
            <div><dt>Date</dt><dd>{{ b.examDate ? (b.examDate | date: 'd MMM y') : '–' }}</dd></div>
            <div><dt>Paper version</dt><dd>{{ b.paperVersionNumber ? 'Version ' + b.paperVersionNumber + ' (approved)' : '–' }}</dd></div>
            <div><dt>Batch</dt><dd><a [routerLink]="['/scanning/batches', b.batchId]">{{ b.batchNumber }}</a></dd></div>
          </dl>
        </section>
        <section class="gx-card gx-card-pad">
          <h2>Answer book</h2>
          <dl class="gx-facts">
            <div><dt>Serial number (barcode)</dt><dd>{{ b.barcodeSerial ?? '–' }}</dd></div>
            <div><dt>Barcode check</dt><dd>{{ b.barcodeValidation | scanLabel: 'barcode' }}</dd></div>
            <div><dt>Pages</dt><dd>{{ b.pageCount }} received: {{ b.writtenPages }} written, {{ b.blankPages }} blank, {{ b.unaccountedPages }} not yet accounted for</dd></div>
            <div><dt>Page inventory</dt><dd>{{ b.inventoryStatus | scanLabel: 'inventory' }}@if (b.inventoryNote) { <div class="gx-small gx-muted">{{ b.inventoryNote }}</div> }</dd></div>
          </dl>
        </section>
        <section class="gx-card gx-card-pad">
          <h2>Progress</h2>
          <dl class="gx-facts">
            <div><dt>Uploaded</dt><dd>{{ b.createdAt | date: 'd MMM y, h:mm a' }}@if (b.uploadedBy) { by {{ b.uploadedBy }} }</dd></div>
            <div><dt>Read</dt><dd>{{ b.processedAt ? (b.processedAt | date: 'd MMM y, h:mm a') : 'Not yet' }}</dd></div>
            <div><dt>Verified</dt><dd>{{ b.verifiedAt ? (b.verifiedAt | date: 'd MMM y, h:mm a') : 'Not yet' }}</dd></div>
            <div><dt>Approved</dt><dd>@if (b.approvedAt) { {{ b.approvedAt | date: 'd MMM y, h:mm a' }} by {{ b.approvedBy }} } @else { Not yet }</dd></div>
            <div><dt>Ready for AI evaluation</dt><dd>{{ b.readyAt ? (b.readyAt | date: 'd MMM y, h:mm a') : 'Not yet' }}</dd></div>
            @if (b.rejectedAt) { <div><dt>Rejected</dt><dd>{{ b.rejectedAt | date: 'd MMM y, h:mm a' }} by {{ b.rejectedBy }}</dd></div> }
          </dl>
        </section>
      </div>
      <section class="gx-card">
        <div class="gx-card-head"><h2>Scanned files</h2></div>
        <div class="gx-scroll"><table class="gx-table">
          <thead><tr><th>File</th><th class="end">Size</th><th class="end">Pages</th><th>SHA-256 checksum</th><th>Uploaded</th></tr></thead>
          <tbody>@for (f of b.files; track f.id) {
            <tr><td class="name">{{ f.fileName }}@if (f.error) { <div class="gx-small bad">{{ f.error }}</div> }</td><td class="end">{{ size(f.sizeBytes) }}</td><td class="end">{{ f.pageCount }}</td>
              <td><code class="hash">{{ f.sha256 }}</code></td><td class="gx-nowrap">{{ f.uploadedAt | date: 'd MMM y, h:mm a' }}<div class="gx-muted gx-small">{{ f.uploadedBy }}</div></td></tr>
          }</tbody>
        </table></div>
        <p class="gx-muted gx-small note">Originals are stored encrypted and never changed. The checksum stops the same file being uploaded twice.</p>
      </section>
    }
  `,
  styles: `
    .grid { display: grid; grid-template-columns: repeat(auto-fit, minmax(340px, 1fr)); gap: 16px; margin-bottom: 16px; }
    h2 { margin: 0 0 12px; } .end { text-align: right; } .name { overflow-wrap: anywhere; } .bad { color: var(--gx-error-text); }
    .hash { font-size: 12px; overflow-wrap: anywhere; } .note { padding: 0 20px 16px; }
  `,
})
export class BookOverview {
  protected readonly context = inject(BookContext);
  protected readonly size = fileSize;
}

/** Screen 7: the barcode read from the cover, checked against the examination's inventory, and manual entry. */
@Component({
  selector: 'gx-barcode-review',
  imports: [ReactiveFormsModule, DatePipe, PercentPipe, StateMessage, ScanImage, ScanLabelPipe, StatusChip, MatButtonModule, MatIcon, MatFormFieldModule, MatInput],
  template: `
    @if (context.current(); as b) {
      <div class="grid">
        <section class="gx-card gx-card-pad">
          <h2>Barcode on the cover</h2>
          @if (latestImage(); as r) {
            <gx-scan-image class="crop" [bookId]="b.id" kind="barcode" [item]="r.id" alt="The barcode area of the cover" />
          } @else { <p class="gx-muted">No barcode image was kept for this book.</p> }
          <dl class="gx-facts">
            <div><dt>Serial number</dt><dd><strong>{{ b.barcodeSerial ?? 'Not read' }}</strong></dd></div>
            <div><dt>Inventory check</dt><dd><gx-status [tone]="b.barcodeValidation === 'valid' ? 'good' : 'bad'">{{ b.barcodeValidation | scanLabel: 'barcode' }}</gx-status></dd></div>
            @if (latest(); as r) {
              <div><dt>Read by</dt><dd>{{ r.source === 'manual' ? 'Entered by ' + r.userName : 'Scanner' + (r.format ? ' (' + r.format + ')' : '') }}@if (r.confidence !== null) {, {{ r.confidence | percent }} sure}</dd></div>
              @if (r.evidence) { <div><dt>Note</dt><dd>{{ r.evidence }}</dd></div> }
            }
          </dl>
          @if (b.barcodeMessage) { <p class="gx-alert" [class.info]="b.barcodeValidation === 'valid'">{{ b.barcodeMessage }}</p> }
          <p class="gx-muted gx-small">The barcode is only the serial number of the physical answer book. It must be in the inventory issued for {{ b.examinationCode }} and used by no other book.</p>
        </section>

        @if (context.workable()) {
          <section class="gx-card gx-card-pad">
            <h2>Enter the serial number</h2>
            <p class="gx-muted">When the barcode is unreadable or wrong, type the number printed on the answer book. It is checked against the inventory, and the reading is kept in the history.</p>
            <form [formGroup]="form" (ngSubmit)="save(b.id, b.rowVersion)" class="gx-form">
              @if (error(); as e) { <p class="gx-alert error" role="alert">{{ e }}</p> }
              <mat-form-field><mat-label>Serial number</mat-label><input matInput formControlName="serial" maxlength="50" autocomplete="off">
                <mat-error>Enter the serial number printed on the book.</mat-error></mat-form-field>
              <mat-form-field><mat-label>Reason</mat-label><textarea matInput formControlName="reason" rows="2" maxlength="500"></textarea>
                <mat-hint>For example: barcode torn; typed from the printed number.</mat-hint><mat-error>Say why the serial number is entered by hand.</mat-error></mat-form-field>
              <div class="gx-row"><button mat-flat-button type="submit" [disabled]="busy()"><mat-icon>keyboard</mat-icon>Save serial number</button></div>
            </form>
          </section>
        }
      </div>

      <section class="gx-card">
        <div class="gx-card-head"><h2>Barcode history</h2></div>
        @if (history.hasValue() ? history.value() : null; as h) {
          <div class="gx-scroll"><table class="gx-table">
            <thead><tr><th>When</th><th>Serial</th><th>Source</th><th>Result</th><th>Reason</th></tr></thead>
            <tbody>@for (r of h.barcodes; track r.id) {
              <tr><td class="gx-nowrap">{{ r.recordedAt | date: 'd MMM y, h:mm:ss a' }}<div class="gx-muted gx-small">{{ r.userName ?? 'GradeX reader' }}</div></td>
                <td>{{ r.serial ?? '–' }}</td><td>{{ r.source === 'manual' ? 'Manual entry' : 'Scanned' }}@if (r.confidence !== null) { <div class="gx-muted gx-small">{{ r.confidence | percent }} sure</div> }</td>
                <td>{{ r.validation | scanLabel: 'barcode' }}</td><td>{{ r.reason ?? r.evidence ?? '–' }}</td></tr>
            } @empty { <tr><td colspan="5" class="gx-muted">Nothing recorded yet.</td></tr> }</tbody>
          </table></div>
        } @else if (history.error()) { <gx-state icon="cloud_off" heading="The history could not be loaded" [retryable]="true" (retry)="history.reload()" /> }
        @else { <gx-state icon="hourglass_empty" heading="Loading…" /> }
      </section>
    }
  `,
  styles: `
    .grid { display: grid; grid-template-columns: repeat(auto-fit, minmax(340px, 1fr)); gap: 16px; margin-bottom: 16px; }
    h2 { margin: 0 0 12px; } .crop { height: 120px; border: 1px solid var(--gx-line); border-radius: 6px; margin-bottom: 14px; }
    .gx-alert { margin-top: 12px; }
  `,
})
export class BarcodeReview {
  protected readonly context = inject(BookContext);
  private readonly api = inject(AnswerBooksApi);
  private readonly notify = inject(NotificationService);
  protected readonly history = rxResource({ params: () => ({ id: this.context.id(), v: this.context.version() }), stream: ({ params }) => this.api.history(params.id) });
  protected readonly latest = computed(() => (this.history.hasValue() ? this.history.value().barcodes : undefined)?.at(-1) ?? null);
  protected readonly latestImage = computed(() => [...((this.history.hasValue() ? this.history.value().barcodes : undefined) ?? [])].reverse().find(r => r.hasImage) ?? null);
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly form = new FormGroup({
    serial: new FormControl('', { nonNullable: true, validators: [Validators.required, Validators.pattern(/\S/)] }),
    reason: new FormControl('', { nonNullable: true, validators: [Validators.required, Validators.pattern(/\S/)] }),
  });

  protected save(id: number, rowVersion: string): void {
    if (this.form.invalid) return this.form.markAllAsTouched();
    const { serial, reason } = this.form.getRawValue();
    this.busy.set(true);
    this.error.set(null);
    this.api.enterBarcode(id, serial.trim(), reason.trim(), rowVersion).pipe(finalize(() => this.busy.set(false))).subscribe({
      next: ({ validation }) => {
        this.form.reset();
        if (validation === 'valid') this.notify.success('Serial number saved. It is in the inventory of this examination.');
        else this.notify.error('Serial number saved, but it failed the inventory check. The book stays on hold.');
        this.context.refresh();
      },
      error: (e: unknown) => this.error.set(ApiError.from(e).message),
    });
  }
}

interface FieldShape { type: 'text' | 'date' | 'select'; choices?: string[]; hint?: string; }
const SHAPES: Partial<Record<CoverField, FieldShape>> = {
  rollNumber: { type: 'text', hint: 'Exactly as written in the boxes.' },
  examDate: { type: 'date' },
  paperType: { type: 'text', hint: 'A or B.' },
  candidateSignature: { type: 'select', choices: ['Present', 'Not found'] },
  superintendentSignature: { type: 'select', choices: ['Present', 'Not found'] },
  marksTable: { type: 'select', choices: ['Blank', 'Has entries'], hint: 'Must be blank: marks are entered only during evaluation.' },
};

/** Screen 8: every cover value beside the part of the cover it was read from. Changed values need a reason; confirming does not. */
@Component({
  selector: 'gx-cover-review',
  imports: [ReactiveFormsModule, PercentPipe, ScanImage, StatusChip, MatButtonModule, MatIcon, MatFormFieldModule, MatInput, MatSelectModule, MatCheckbox],
  template: `
    @if (context.current(); as b) {
      <section class="gx-card">
        <div class="gx-card-head"><div><h2>Cover details</h2>
          <p class="gx-muted gx-small">{{ toReview() }} Values read with less than 85% confidence must be checked against the cover image by a person.</p></div></div>
        @if (error(); as e) { <p class="gx-alert error pad" role="alert">{{ e }}</p> }
        <form [formGroup]="form" (submit)="$event.preventDefault(); save(b)">
          @for (f of fields(); track f.field) {
            @let shape = shapeOf(f.field);
            <div class="row" [class.flag]="f.needsReview">
              <div class="label"><strong>{{ f.label }}</strong>@if (f.isRequired) { <span class="gx-small gx-muted">Required</span> }</div>
              <div class="image">@if (f.hasImage) { <gx-scan-image [bookId]="b.id" kind="cover" [item]="f.field" [alt]="'The ' + f.label + ' area of the cover'" /> }
                @else { <span class="gx-muted gx-small">No image</span> }</div>
              <div class="value">
                <mat-form-field subscriptSizing="dynamic">
                  <mat-label>{{ f.label }}</mat-label>
                  @switch (shape.type) {
                    @case ('date') { <input matInput type="date" [formControlName]="f.field"> }
                    @case ('select') { <mat-select [formControlName]="f.field"><mat-option [value]="null">Not set</mat-option>
                      @for (c of shape.choices; track c) { <mat-option [value]="c">{{ c }}</mat-option> }</mat-select> }
                    @default { <input matInput [formControlName]="f.field" maxlength="200" autocomplete="off"> }
                  }
                  @if (shape.hint) { <mat-hint>{{ shape.hint }}</mat-hint> }
                </mat-form-field>
                <div class="meta gx-small">
                  @if (f.confidence !== null) {
                    <gx-status [tone]="f.confidence >= reliable ? 'good' : 'warn'">{{ f.confidence >= reliable ? 'High' : 'Low' }} confidence, {{ f.confidence | percent }}</gx-status>
                  } @else { <gx-status tone="warn">Not read</gx-status> }
                  @if (f.extractedValue !== null && f.extractedValue !== f.value) { <span class="gx-muted">Read as “{{ f.extractedValue }}”</span> }
                  @if (f.evidence) { <span class="gx-muted">{{ f.evidence }}</span> }
                </div>
              </div>
              <div class="confirm">
                <mat-checkbox [checked]="confirmed().has(f.field)" [disabled]="!context.workable()" (change)="toggle(f.field, $event.checked)">Checked against the cover</mat-checkbox>
              </div>
            </div>
          }
          @if (context.workable()) {
            <div class="foot">
              <mat-form-field subscriptSizing="dynamic" class="reason"><mat-label>Reason for changed values</mat-label>
                <textarea matInput [formControl]="reason" rows="2" maxlength="500"></textarea>
                <mat-hint>Needed when a value differs from what was read. Kept with the old value, your name and the time.</mat-hint></mat-form-field>
              <div class="gx-row">
                <button mat-stroked-button type="button" (click)="confirmAll()"><mat-icon>done_all</mat-icon>Mark all as checked</button>
                <button mat-flat-button type="submit" [disabled]="busy()"><mat-icon>save</mat-icon>Save and check records</button>
              </div>
            </div>
          }
        </form>
      </section>
    }
  `,
  styles: `
    .pad { margin: 0 20px 12px; }
    .row { display: grid; grid-template-columns: 180px 260px minmax(0, 1fr) 200px; gap: 16px; align-items: start; padding: 14px 20px; border-top: 1px solid var(--gx-line); }
    .row.flag { background: var(--gx-warning-bg); }
    .label { display: grid; gap: 2px; padding-top: 8px; }
    .image gx-scan-image { height: 64px; border: 1px solid var(--gx-line); border-radius: 6px; }
    .value mat-form-field { width: 100%; }
    .meta { display: flex; flex-wrap: wrap; gap: 6px 10px; align-items: center; margin-top: 6px; }
    .confirm { padding-top: 8px; }
    .foot { display: grid; gap: 12px; padding: 16px 20px; border-top: 1px solid var(--gx-line); }
    :host { display: block; container-type: inline-size; }
    @container (max-width: 1000px) { .row { grid-template-columns: 1fr 1fr; gap: 8px 16px; } .confirm { padding-top: 0; } }
    @container (max-width: 520px) { .row { grid-template-columns: 1fr; } }
  `,
})
export class CoverReview {
  protected readonly context = inject(BookContext);
  private readonly api = inject(AnswerBooksApi);
  private readonly notify = inject(NotificationService);
  protected readonly reliable = RELIABLE;
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly confirmed = signal(new Set<CoverField>());
  protected readonly form = new FormGroup<Record<string, FormControl<string | null>>>({});
  protected readonly reason = new FormControl('', { nonNullable: true });
  /** The barcode has its own screen, where it is checked against the inventory. */
  protected readonly fields = computed(() => (this.context.current()?.coverFields ?? []).filter(f => f.field !== 'barcodeSerial'));
  protected readonly toReview = computed(() => {
    const open = this.fields().filter(f => f.needsReview).length;
    return open ? `${open} ${open === 1 ? 'value needs' : 'values need'} checking.` : 'Every required value is checked or read reliably.';
  });

  constructor() {
    effect(() => { const book = this.context.current(); if (book) untracked(() => this.reset(book)); });
  }

  protected shapeOf(field: CoverField): FieldShape { return SHAPES[field] ?? { type: 'text' }; }

  private reset(book: AnswerBook): void {
    for (const f of book.coverFields) {
      if (f.field === 'barcodeSerial') continue;
      const control = this.form.get(f.field) as FormControl<string | null> | null;
      if (control) control.setValue(f.value);
      else this.form.addControl(f.field, new FormControl<string | null>(f.value));
    }
    if (this.context.workable()) this.form.enable(); else this.form.disable();
    this.confirmed.set(new Set(book.coverFields.filter(f => f.isConfirmed).map(f => f.field)));
    this.reason.setValue('');
    this.error.set(null);
  }

  protected toggle(field: CoverField, on: boolean): void {
    this.confirmed.update(set => { const next = new Set(set); if (on) next.add(field); else next.delete(field); return next; });
  }
  protected confirmAll(): void { this.confirmed.set(new Set(this.fields().map(f => f.field))); }

  protected save(book: AnswerBook): void {
    const values = this.form.getRawValue();
    const fields = this.fields().map(f => ({ field: f.field, value: (values[f.field] ?? '').toString().trim() || null, isConfirmed: this.confirmed().has(f.field) }));
    const edited = fields.filter(input => input.value !== (this.fields().find(f => f.field === input.field)?.value ?? null));
    const reason = this.reason.value.trim() || null;
    if (edited.length && !reason) return this.error.set(`Say why ${edited.length === 1 ? 'the value was' : 'these values were'} changed from what was read.`);
    this.busy.set(true);
    this.error.set(null);
    this.api.saveCover(book.id, fields, reason, book.rowVersion).pipe(finalize(() => this.busy.set(false))).subscribe({
      next: () => { this.notify.success('Cover details saved and checked against the PBTE records.'); this.context.refresh(); },
      error: (e: unknown) => this.error.set(ApiError.from(e).message),
    });
  }

}

const CHECK_NAMES = ['Barcode integrity', 'Candidate match', 'Examination match', 'Subject match', 'Paper match', 'Cover data quality'];

/** Screen 9: the six checks against the PBTE records, with what was expected and what was found. */
@Component({
  selector: 'gx-record-verification',
  imports: [DatePipe, StateMessage, CheckResultChip, MatIcon],
  template: `
    @if (context.current(); as b) {
      @if (b.verification; as v) {
        <section class="checks" aria-label="Checks">
          @for (c of v.checks; track c.name) {
            <div class="gx-card gx-card-pad check" [class.failed]="c.result === 'failed'">
              <mat-icon aria-hidden="true">{{ c.result === 'passed' ? 'check_circle' : c.result === 'failed' ? 'cancel' : 'help' }}</mat-icon>
              <div><strong>{{ c.name }}</strong><gx-check-result [result]="c.result" /></div>
            </div>
          }
        </section>
        <section class="gx-card">
          <div class="gx-card-head"><div><h2>Findings</h2>
            <p class="gx-muted gx-small">Checked {{ v.verifiedAt | date: 'd MMM y, h:mm:ss a' }} by {{ v.requestedBy ?? 'GradeX' }}. A failed critical check holds the book until it is corrected or settled by someone authorised.</p></div></div>
          @for (group of groups(v.findings); track group.check) {
            <h3>{{ group.check }}</h3>
            <div class="gx-scroll"><table class="gx-table">
              <thead><tr><th>Item</th><th>Expected (PBTE record)</th><th>Found</th><th>Result</th><th>Explanation</th></tr></thead>
              <tbody>@for (f of group.findings; track $index) {
                <tr><td>{{ f.item }}</td><td>{{ f.expected ?? '–' }}</td><td>{{ f.found ?? '–' }}</td><td><gx-check-result [result]="f.result" /></td><td>{{ f.message }}</td></tr>
              }</tbody>
            </table></div>
          }
        </section>
      } @else { <div class="gx-card"><gx-state icon="fact_check" heading="Not checked yet" message="The records are checked once the answer book has been read." /></div> }
    }
  `,
  styles: `
    .checks { display: grid; grid-template-columns: repeat(auto-fit, minmax(190px, 1fr)); gap: 12px; margin-bottom: 16px; }
    .check { display: flex; gap: 10px; align-items: flex-start; } .check div { display: grid; gap: 6px; justify-items: start; }
    .check mat-icon { color: var(--gx-accent); } .check.failed mat-icon { color: var(--gx-red); }
    h3 { margin: 16px 20px 8px; font-size: 15px; }
  `,
})
export class RecordVerification {
  protected readonly context = inject(BookContext);
  protected groups(findings: VerificationFinding[]): { check: string; findings: VerificationFinding[] }[] {
    const names = [...new Set([...CHECK_NAMES, ...findings.map(f => f.check)])];
    return names.map(check => ({ check, findings: findings.filter(f => f.check === check) })).filter(g => g.findings.length);
  }
}
