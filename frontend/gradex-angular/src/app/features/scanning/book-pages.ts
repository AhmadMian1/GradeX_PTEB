import { DatePipe, DecimalPipe, PercentPipe, TitleCasePipe } from '@angular/common';
import { Component, computed, effect, inject, signal, untracked } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatButtonToggleModule } from '@angular/material/button-toggle';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIcon } from '@angular/material/icon';
import { MatInput } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { finalize } from 'rxjs';
import { AnswerBookPage, PageClassification, PageInventory } from '../../core/api/scanning.models';
import { AnswerBooksApi } from '../../core/api/scanning.services';
import { ApiError } from '../../core/http/api-error';
import { NotificationService } from '../../core/ui/notification.service';
import { FormDialogs } from '../../shared/form-dialog';
import { StateMessage } from '../../shared/state-message';
import { StatusChip } from '../../shared/status-chip';
import { BookContext } from './book-shell';
import { ScanUploader } from './scan-uploader';
import { UploadResult } from '../../core/api/scanning.models';
import { CLASSIFICATIONS, INVENTORY_STATUSES, PAGE_BARCODES, PERSON_CLASSIFICATIONS, PageClassChip, ScanImage, ScanLabelPipe } from './scan-ui';

export type PageFilter = 'all' | 'review' | 'written' | 'blank';

/** Which pages the gallery shows. */
export function filterPages(pages: AnswerBookPage[], filter: PageFilter): AnswerBookPage[] {
  switch (filter) {
    case 'review': return pages.filter(p => !p.isAccountedFor || p.anomalies.some(a => a.status === 'open'));
    case 'written': return pages.filter(p => p.classification === 'written');
    case 'blank': return pages.filter(p => p.classification === 'blank');
    default: return pages;
  }
}

/** Screens 11 to 13: the page inventory, every page as a thumbnail, and settling the pages the analysis was unsure of. */
@Component({
  selector: 'gx-book-pages',
  imports: [ReactiveFormsModule, DatePipe, DecimalPipe, PercentPipe, TitleCasePipe, StateMessage, StatusChip, PageClassChip, ScanImage, ScanLabelPipe,
    MatButtonModule, MatButtonToggleModule, MatIcon, MatFormFieldModule, MatInput, MatSelectModule, ScanUploader],
  template: `
    @if (inventory.error(); as e) {
      <div class="gx-card"><gx-state icon="cloud_off" heading="The pages could not be loaded" [message]="message(e)" [retryable]="true" (retry)="inventory.reload()" /></div>
    } @else if (inventory.value(); as inv) {
      <section class="gx-card gx-card-pad counts" aria-label="Page inventory">
        <div><span>Received</span><strong>{{ inv.received }}</strong></div>
        <div><span>Written</span><strong>{{ inv.written }}</strong></div>
        <div><span>Blank</span><strong>{{ inv.blank }}</strong></div>
        <div><span>Duplicate, damaged or unreadable</span><strong>{{ inv.flagged }}</strong></div>
        <div [class.bad]="inv.unaccounted"><span>Not yet accounted for</span><strong>{{ inv.unaccounted }}</strong></div>
        <div class="state"><gx-status [tone]="inventoryTone(inv)">{{ inv.status | scanLabel: 'inventory' }}</gx-status>
          @if (inv.note) { <span class="gx-small gx-muted">{{ inv.note }}</span> }</div>
      </section>
      <p class="gx-muted gx-small explain">Every page received is counted, the cover included. Blank pages are recorded as blank, not missing.
        The barcode on each page is compared with the cover, so a page of another booklet is found at once.
        Only when the barcode also carries a page number can GradeX say which page is absent or scanned twice; otherwise it never names a missing page.</p>

      @if (context.workable() && context.current()?.batchStatus === 'open') {
        <gx-scan-uploader step="Step 2" [heading]="context.current()?.status === 'awaitingAnswerPages' ? 'Scan the answer pages of this book' : 'Add answer pages to this book'"
          icon="auto_stories" dropLabel="Drag this book's scanned answer pages here"
          instructions="The pages are added after the pages this book already has, in the order listed, and the book is read again. To scan the answer pages of many books together, use step 2 on the batch instead."
          [send]="sendPages" [describe]="describePages" (done)="context.refresh()" />
      }

      @if (inv.bookAnomalies.length) {
        <section class="gx-card gx-card-pad">
          <h2>Booklet notes</h2>
          <ul class="anomalies">@for (a of inv.bookAnomalies; track a.id) {
            <li><gx-status [tone]="a.status === 'open' ? 'warn' : 'neutral'">{{ a.type | scanLabel: 'anomaly' }}</gx-status> {{ a.description }}
              @if (a.resolution) { <div class="gx-small gx-muted">Settled: {{ a.resolution }}</div> }</li>
          }</ul>
        </section>
      }

      <div class="toolbar">
        <mat-button-toggle-group [value]="filter()" (change)="filter.set($event.value)" aria-label="Show pages" hideSingleSelectionIndicator>
          <mat-button-toggle value="all">All ({{ inv.pages.length }})</mat-button-toggle>
          <mat-button-toggle value="review">To review ({{ count(inv, 'review') }})</mat-button-toggle>
          <mat-button-toggle value="written">Written ({{ inv.written }})</mat-button-toggle>
          <mat-button-toggle value="blank">Blank ({{ inv.blank }})</mat-button-toggle>
        </mat-button-toggle-group>
        @if (context.workable()) {
          <span class="grow"></span>
          <button mat-stroked-button type="button" (click)="recordMissing()"><mat-icon>report</mat-icon>Record missing sheets</button>
          @if (inv.status === 'confirmedMissing' || inv.status === 'suspectedIncomplete') {
            <button mat-button type="button" (click)="clearMissing()">Clear that record</button>
          }
        }
      </div>

      <div class="layout">
        <section class="gallery" aria-label="Thumbnails">
          @for (p of shown(); track p.id) {
            <button type="button" class="thumb" [class.selected]="p.id === selected()?.id" [class.flag]="!p.isAccountedFor" (click)="select(p)"
              [attr.aria-label]="'Page ' + p.scanSequence + ', ' + label(p.classification)" [attr.aria-pressed]="p.id === selected()?.id">
              <gx-scan-image [bookId]="inv.answerBookId" kind="thumbnail" [item]="p.id" [alt]="'Page ' + p.scanSequence" />
              <span class="caption"><strong>{{ p.scanSequence }}</strong>@if (p.isCover) { <span class="gx-small">Cover</span> }<gx-page-class [value]="p.classification" />
                @if (p.barcodeStatus === 'otherBook' || p.barcodeStatus === 'unreadable') { <gx-status [tone]="barcodes[p.barcodeStatus].tone">{{ p.barcodeStatus === 'otherBook' ? 'Other booklet' : 'No barcode' }}</gx-status> }</span>
              @if (p.anomalies.length) { <span class="gx-small anomalies-line">@for (a of p.anomalies; track a.id) { <span [class.open]="a.status === 'open'">{{ a.type | scanLabel: 'anomaly' }}</span> }</span> }
            </button>
          } @empty { <gx-state icon="filter_alt_off" heading="No pages here" /> }
        </section>

        @if (selected(); as p) {
          <section class="gx-card detail" aria-label="Selected page">
            <div class="gx-card-head"><h2>Page {{ p.scanSequence }}@if (p.isCover) { (cover) }</h2>
              <div class="gx-row">
                <button mat-icon-button type="button" aria-label="Turn left" (click)="turn(-90)"><mat-icon>rotate_left</mat-icon></button>
                <button mat-icon-button type="button" aria-label="Turn right" (click)="turn(90)"><mat-icon>rotate_right</mat-icon></button>
                <button mat-icon-button type="button" aria-label="Previous page" [disabled]="!neighbour(-1)" (click)="select(neighbour(-1)!)"><mat-icon>chevron_left</mat-icon></button>
                <button mat-icon-button type="button" aria-label="Next page" [disabled]="!neighbour(1)" (click)="select(neighbour(1)!)"><mat-icon>chevron_right</mat-icon></button>
              </div></div>
            <gx-scan-image class="full" [bookId]="inv.answerBookId" kind="page" [item]="p.id" [rotate]="rotation()" [alt]="'Page ' + p.scanSequence + ' of the scan'" />
            <dl class="gx-facts facts">
              <div><dt>Classification</dt><dd><gx-page-class [value]="p.classification" />@if (p.isReviewed) { <div class="gx-small gx-muted">Settled by {{ p.reviewedBy }}, {{ p.reviewedAt | date: 'd MMM, h:mm a' }}</div> }</dd></div>
              <div><dt>Detected content</dt><dd>{{ p.detectedContent | titlecase }}, {{ p.confidence | percent }} sure</dd></div>
              <div><dt>Ink coverage</dt><dd>{{ p.inkCoverage | percent: '1.1-2' }}</dd></div>
              <div><dt>Scan quality</dt><dd>{{ p.readability | titlecase }} (sharpness {{ p.sharpness | number: '1.0-0' }}, contrast {{ p.contrast | number: '1.0-0' }})</dd></div>
              @if (p.rotationDegrees) { <div><dt>Rotation</dt><dd>Turned {{ p.rotationDegrees }}°</dd></div> }
              @if (p.duplicateOfSequence) { <div><dt>Looks like</dt><dd>Page {{ p.duplicateOfSequence }}</dd></div> }
              <div><dt>Barcode on this page</dt><dd><gx-status [tone]="barcodes[p.barcodeStatus].tone">{{ barcodes[p.barcodeStatus].label }}</gx-status>
                @if (p.barcodeValue) { <div class="gx-small gx-muted">{{ p.barcodeValue }}@if (p.barcodePageNumber) {, page {{ p.barcodePageNumber }}}</div> }</dd></div>
              @if (p.documentPageNumber) { <div><dt>Page number in booklet</dt><dd>{{ p.documentPageNumber }}</dd></div> }
              <div><dt>Original</dt><dd>File page {{ p.filePage }}</dd></div>
            </dl>
            @if (p.note) { <p class="gx-muted gx-small pad">{{ p.note }}</p> }
            @if (p.anomalies.length) {
              <ul class="anomalies pad">@for (a of p.anomalies; track a.id) {
                <li><gx-status [tone]="a.status === 'open' ? 'warn' : 'neutral'">{{ a.type | scanLabel: 'anomaly' }}</gx-status> {{ a.description }}
                  @if (a.resolution) { <div class="gx-small gx-muted">{{ a.resolution }}</div> }</li>
              }</ul>
            }
            @if (context.workable()) {
              <form class="gx-form pad" [formGroup]="form" (ngSubmit)="classify(inv, p)">
                <h3>Settle this page</h3>
                @if (error(); as e) { <p class="gx-alert error" role="alert">{{ e }}</p> }
                <mat-form-field subscriptSizing="dynamic"><mat-label>The page is</mat-label>
                  <mat-select formControlName="classification">
                    @for (c of choices(p); track c) { <mat-option [value]="c">{{ label(c) }}</mat-option> }
                  </mat-select><mat-error>Choose what the page is.</mat-error></mat-form-field>
                <mat-form-field subscriptSizing="dynamic"><mat-label>Reason</mat-label><textarea matInput formControlName="reason" rows="2" maxlength="500"></textarea>
                  <mat-error>Say what you saw on the page.</mat-error></mat-form-field>
                <mat-form-field subscriptSizing="dynamic"><mat-label>Page number printed or written on it (optional)</mat-label>
                  <input matInput type="number" min="1" max="999" formControlName="documentPageNumber"></mat-form-field>
                <div class="gx-row"><button mat-flat-button type="submit" [disabled]="busy()"><mat-icon>task_alt</mat-icon>Save</button></div>
              </form>
            }
          </section>
        }
      </div>
    } @else { <div class="gx-card"><gx-state icon="hourglass_empty" heading="Loading…" /></div> }
  `,
  styles: `
    .counts { display: grid; grid-template-columns: repeat(auto-fit, minmax(130px, 1fr)); gap: 12px; }
    .counts > div { display: grid; gap: 2px; } .counts span { color: var(--gx-muted); font-size: 13px; }
    .counts strong { font-size: 26px; font-variant-numeric: tabular-nums; } .counts .bad strong { color: var(--gx-error-text); }
    .counts .state { align-content: center; justify-items: start; }
    .explain { margin: 8px 0 16px; max-width: 90ch; }
    h2 { margin: 0 0 8px; } h3 { margin: 0 0 4px; font-size: 15px; }
    .anomalies { list-style: none; margin: 0; padding: 0; display: grid; gap: 8px; }
    .toolbar { display: flex; flex-wrap: wrap; align-items: center; gap: 8px; margin: 16px 0; } .grow { flex: 1; }
    .layout { display: grid; grid-template-columns: minmax(0, 1fr) minmax(0, 1.2fr); gap: 16px; align-items: start; }
    @media (max-width: 1100px) { .layout { grid-template-columns: 1fr; } }
    .gallery { display: grid; grid-template-columns: repeat(auto-fill, minmax(140px, 1fr)); gap: 10px; }
    .thumb { display: grid; gap: 6px; padding: 6px; text-align: left; font: inherit; color: inherit; background: var(--gx-white); border: 1px solid var(--gx-line); border-radius: 8px; cursor: pointer; }
    .thumb:hover { border-color: var(--gx-accent); }
    .thumb.selected { outline: 2px solid var(--gx-accent); outline-offset: 1px; }
    .thumb.flag { background: var(--gx-warning-bg); }
    .thumb gx-scan-image { height: 170px; border-radius: 4px; }
    .caption { display: flex; flex-wrap: wrap; align-items: center; gap: 6px; }
    .anomalies-line { display: flex; flex-wrap: wrap; gap: 4px; color: var(--gx-muted); } .anomalies-line .open { color: var(--gx-warning-text); font-weight: 600; }
    .detail { position: sticky; top: 76px; }
    .full { height: 60vh; border-top: 1px solid var(--gx-line); border-bottom: 1px solid var(--gx-line); }
    .facts { padding: 16px 20px; grid-template-columns: repeat(auto-fit, minmax(170px, 1fr)); }
    .pad { padding: 0 20px 16px; margin: 0; }
  `,
})
export class BookPages {
  protected readonly context = inject(BookContext);
  private readonly api = inject(AnswerBooksApi);
  private readonly notify = inject(NotificationService);
  private readonly forms = inject(FormDialogs);
  protected readonly inventory = rxResource({ params: () => ({ id: this.context.id(), v: this.context.version() }), stream: ({ params }) => this.api.pages(params.id) });
  protected readonly barcodes = PAGE_BARCODES;
  protected readonly sendPages = (files: File[]) => this.api.addAnswerPages(this.context.id(), files);
  protected readonly describePages = (r: UploadResult) =>
    `${r.accepted} ${r.accepted === 1 ? 'file' : 'files'} of answer pages added. The book is being read again.`;
  protected readonly filter = signal<PageFilter>('all');
  protected readonly shown = computed(() => filterPages((this.inventory.hasValue() ? this.inventory.value().pages : undefined) ?? [], this.filter()));
  private readonly selectedId = signal<number | null>(null);
  protected readonly selected = computed(() => {
    const pages = (this.inventory.hasValue() ? this.inventory.value().pages : undefined) ?? [];
    return pages.find(p => p.id === this.selectedId()) ?? null;
  });
  protected readonly rotation = signal(0);
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly form = new FormGroup({
    classification: new FormControl<PageClassification | null>(null, Validators.required),
    reason: new FormControl('', { nonNullable: true, validators: [Validators.required, Validators.pattern(/\S/)] }),
    documentPageNumber: new FormControl<number | null>(null, [Validators.min(1), Validators.max(999)]),
  });

  constructor() {
    // Start on the first page that needs a person.
    effect(() => {
      const pages = (this.inventory.hasValue() ? this.inventory.value().pages : undefined);
      if (!pages?.length || untracked(() => this.selected())) return;
      untracked(() => this.select(pages.find(p => !p.isAccountedFor) ?? pages[0]));
    });
  }

  protected message(e: unknown): string { return ApiError.from(e).message; }
  protected label(c: PageClassification): string { return CLASSIFICATIONS[c].label; }
  protected count(inv: PageInventory, filter: PageFilter): number { return filterPages(inv.pages, filter).length; }
  protected inventoryTone(inv: PageInventory) { return INVENTORY_STATUSES[inv.status].tone; }
  protected choices(p: AnswerBookPage): PageClassification[] {
    return PERSON_CLASSIFICATIONS.filter(c => c !== 'suspectedDuplicate' || p.duplicateOfSequence !== null);
  }

  protected select(p: AnswerBookPage): void {
    this.selectedId.set(p.id);
    this.rotation.set(0);
    this.error.set(null);
    this.form.reset({ classification: p.classification === 'written' || p.classification === 'blank' ? p.classification : null, reason: '', documentPageNumber: p.documentPageNumber });
  }
  protected neighbour(step: number): AnswerBookPage | null {
    const pages = this.shown();
    const index = pages.findIndex(p => p.id === this.selectedId());
    return pages[index + step] ?? null;
  }
  protected turn(degrees: number): void { this.rotation.update(r => (r + degrees + 360) % 360); }

  protected classify(inv: PageInventory, p: AnswerBookPage): void {
    if (this.form.invalid) return this.form.markAllAsTouched();
    const { classification, reason, documentPageNumber } = this.form.getRawValue();
    this.busy.set(true);
    this.error.set(null);
    this.api.classify(inv.answerBookId, p.id, classification!, reason.trim(), documentPageNumber || null).pipe(finalize(() => this.busy.set(false))).subscribe({
      next: () => {
        this.notify.success(`Page ${p.scanSequence} recorded as ${this.label(classification!).toLowerCase()}.`);
        const next = inv.pages.find(x => x.id !== p.id && !x.isAccountedFor && x.scanSequence > p.scanSequence) ?? inv.pages.find(x => x.id !== p.id && !x.isAccountedFor);
        if (next) this.select(next);
        this.context.refresh();
      },
      error: (e: unknown) => this.error.set(ApiError.from(e).message),
    });
  }

  protected recordMissing(): void {
    this.forms.open<true>({
      title: 'Record missing sheets', submit: 'Record',
      note: 'Only when the physical booklet shows that sheets are missing. GradeX cannot tell which page is missing, so describe what you see.',
      fields: [
        { key: 'status', label: 'Finding', type: 'select', required: true, value: 'suspectedIncomplete', options: [
          { value: 'suspectedIncomplete', label: 'Possibly incomplete' }, { value: 'confirmedMissing', label: 'Sheets confirmed missing' }] },
        { key: 'note', label: 'Evidence', type: 'textarea', required: true, maxLength: 500, hint: 'For example: a torn stub after the 6th sheet.' },
      ],
      save: v => this.api.recordInventory(this.context.id(), v['status'], v['note']),
    }).subscribe(() => { this.notify.success('Recorded. The book now needs a decision before approval.'); this.context.refresh(); });
  }

  protected clearMissing(): void {
    this.forms.open<true>({
      title: 'Clear the record of missing sheets', submit: 'Clear',
      fields: [{ key: 'note', label: 'Reason', type: 'textarea', required: true, maxLength: 500, hint: 'For example: the sheets were found and scanned.' }],
      save: v => this.api.recordInventory(this.context.id(), 'complete', v['note']),
    }).subscribe(() => { this.notify.success('Cleared.'); this.context.refresh(); });
  }
}
