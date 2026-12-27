import { Component, DestroyRef, Pipe, PipeTransform, computed, effect, inject, input, signal, untracked } from '@angular/core';
import { MatIcon } from '@angular/material/icon';
import { Observable, Subscription } from 'rxjs';
import {
  AnomalyType, AnswerBookStatus, BarcodeValidation, CheckResult, CoverField, ExceptionType, InventoryStatus, PageBarcodeStatus, PageClassification,
} from '../../core/api/scanning.models';
import { AnswerBooksApi } from '../../core/api/scanning.services';
import { StatusChip, Tone } from '../../shared/status-chip';

export const BOOK_STATUSES: Record<AnswerBookStatus, { label: string; tone: Tone }> = {
  uploaded: { label: 'Uploaded', tone: 'neutral' },
  processing: { label: 'Reading', tone: 'info' },
  barcodeVerificationPending: { label: 'Barcode to check', tone: 'warn' },
  barcodeVerified: { label: 'Barcode verified', tone: 'info' },
  coverVerificationPending: { label: 'Cover to check', tone: 'warn' },
  candidateVerificationPending: { label: 'Candidate to check', tone: 'warn' },
  pageVerificationPending: { label: 'Pages to check', tone: 'warn' },
  exception: { label: 'On hold: exception', tone: 'bad' },
  manualReview: { label: 'Manual review', tone: 'warn' },
  verified: { label: 'Verified, awaiting approval', tone: 'info' },
  approved: { label: 'Approved', tone: 'good' },
  readyForEvaluation: { label: 'Ready for AI evaluation', tone: 'good' },
  rejected: { label: 'Rejected', tone: 'neutral' },
  awaitingAnswerPages: { label: 'Waiting for answer pages', tone: 'warn' },
};

export const BARCODE_RESULTS: Record<BarcodeValidation, string> = {
  valid: 'Valid', unreadable: 'Unreadable', notInInventory: 'Not in the inventory', otherExamination: 'Issued for another examination',
  voided: 'Voided', alreadyUsed: 'Already used', duplicateInBatch: 'Duplicate in this batch',
};

export const CLASSIFICATIONS: Record<PageClassification, { label: string; tone: Tone }> = {
  written: { label: 'Written', tone: 'good' }, blank: { label: 'Blank', tone: 'neutral' }, unreadable: { label: 'Unreadable', tone: 'bad' },
  damaged: { label: 'Damaged', tone: 'bad' }, rotated: { label: 'Rotated', tone: 'warn' }, suspectedDuplicate: { label: 'Suspected duplicate', tone: 'warn' },
  uncertain: { label: 'Uncertain', tone: 'warn' },
};

/** What a person may record a page as. Rotated and Uncertain are only ever the system's opinion. */
export const PERSON_CLASSIFICATIONS: PageClassification[] = ['written', 'blank', 'unreadable', 'damaged', 'suspectedDuplicate'];

export const CHECK_RESULTS: Record<CheckResult, { label: string; tone: Tone }> = {
  passed: { label: 'Passed', tone: 'good' }, failed: { label: 'Failed', tone: 'bad' }, manualReview: { label: 'Manual review', tone: 'warn' },
};

export const INVENTORY_STATUSES: Record<InventoryStatus, { label: string; tone: Tone }> = {
  complete: { label: 'Every page accounted for', tone: 'good' }, suspectedIncomplete: { label: 'Possibly incomplete', tone: 'warn' },
  uncertain: { label: 'Pages to review', tone: 'warn' }, confirmedMissing: { label: 'Pages recorded missing', tone: 'bad' },
};

export const ANOMALIES: Record<AnomalyType, string> = {
  suspectedDuplicate: 'Suspected duplicate', damaged: 'Damaged', unreadable: 'Unreadable', poorQuality: 'Poor scan quality', rotated: 'Rotated',
  uncertainContent: 'Uncertain content', uncertainOrder: 'Uncertain order', suspectedIncomplete: 'Possibly incomplete', confirmedMissing: 'Confirmed missing',
};

export const EXCEPTION_TYPES: Record<ExceptionType, string> = {
  processingFailed: 'Processing failed', barcodeUnreadable: 'Barcode unreadable', barcodeNotInInventory: 'Barcode not in inventory',
  barcodeOtherExamination: 'Barcode of another examination', barcodeVoided: 'Voided barcode', barcodeAlreadyUsed: 'Barcode already used',
  barcodeDuplicateInBatch: 'Duplicate barcode in batch', rollNumberUnreadable: 'Roll number unreadable', rollNumberNotFound: 'Roll number not found',
  registrationCancelled: 'Registration cancelled', notRegisteredForSubject: 'Not registered for subject', duplicateCandidateBook: 'Second book for candidate',
  technologyMismatch: 'Technology mismatch', examinationMismatch: 'Examination mismatch', dateMismatch: 'Date mismatch', subjectMismatch: 'Subject mismatch',
  subjectCodeMismatch: 'Subject code mismatch', paperMismatch: 'Paper mismatch', lowConfidence: 'Low confidence', missingCoverField: 'Missing cover detail',
  missingSignature: 'Missing signature', marksAlreadyEntered: 'Marks already on cover', duplicatePage: 'Duplicate page', damagedPage: 'Damaged page',
  unreadablePage: 'Unreadable page', rotatedPage: 'Rotated page', uncertainPage: 'Uncertain page', pageOrder: 'Page order', incompleteBooklet: 'Incomplete booklet',
  returnedByApprover: 'Returned by approver', pageFromOtherBook: 'Page of another booklet', pageBarcodeUnreadable: 'Page barcode unreadable',
};

export const PAGE_BARCODES: Record<PageBarcodeStatus, { label: string; tone: Tone }> = {
  notChecked: { label: 'No barcode to check', tone: 'neutral' }, matched: { label: 'Belongs to this booklet', tone: 'good' },
  otherBook: { label: 'Belongs to another booklet', tone: 'bad' }, unreadable: { label: 'Barcode unreadable', tone: 'warn' },
};

/** Where in the booklet screens a problem of this type is fixed. */
export function fixTab(type: ExceptionType): 'first-page' | 'verification' | 'pages' | 'overview' {
  if (type.startsWith('barcode') || ['lowConfidence', 'missingCoverField', 'missingSignature', 'marksAlreadyEntered', 'rollNumberUnreadable'].includes(type)) return 'first-page';
  if (['duplicatePage', 'damagedPage', 'unreadablePage', 'rotatedPage', 'uncertainPage', 'pageOrder', 'incompleteBooklet', 'pageFromOtherBook', 'pageBarcodeUnreadable'].includes(type)) return 'pages';
  if (type === 'processingFailed' || type === 'returnedByApprover') return 'overview';
  return 'verification';
}

/** Statuses a book can still be worked on in. */
export function isOpen(status: AnswerBookStatus): boolean {
  return !['approved', 'readyForEvaluation', 'rejected'].includes(status);
}

@Pipe({ name: 'scanLabel' })
export class ScanLabelPipe implements PipeTransform {
  transform(value: string | null | undefined, kind: 'barcode' | 'exception' | 'anomaly' | 'classification' | 'inventory' | 'book'): string {
    if (!value) return '–';
    switch (kind) {
      case 'barcode': return BARCODE_RESULTS[value as BarcodeValidation] ?? value;
      case 'exception': return EXCEPTION_TYPES[value as ExceptionType] ?? value;
      case 'anomaly': return ANOMALIES[value as AnomalyType] ?? value;
      case 'classification': return CLASSIFICATIONS[value as PageClassification]?.label ?? value;
      case 'inventory': return INVENTORY_STATUSES[value as InventoryStatus]?.label ?? value;
      case 'book': return BOOK_STATUSES[value as AnswerBookStatus]?.label ?? value;
    }
  }
}

/** Status of an answer book. */
@Component({
  selector: 'gx-book-status',
  imports: [StatusChip],
  template: `<gx-status [tone]="info().tone">{{ info().label }}</gx-status>`,
})
export class BookStatus {
  readonly status = input.required<AnswerBookStatus>();
  protected readonly info = computed(() => BOOK_STATUSES[this.status()] ?? { label: this.status(), tone: 'neutral' as Tone });
}

/** Passed, Failed or Manual review, for a verification check. */
@Component({
  selector: 'gx-check-result',
  imports: [StatusChip],
  template: `<gx-status [tone]="info().tone">{{ info().label }}</gx-status>`,
})
export class CheckResultChip {
  readonly result = input.required<CheckResult>();
  protected readonly info = computed(() => CHECK_RESULTS[this.result()]);
}

/** Page classification. */
@Component({
  selector: 'gx-page-class',
  imports: [StatusChip],
  template: `<gx-status [tone]="info().tone">{{ info().label }}</gx-status>`,
})
export class PageClassChip {
  readonly value = input.required<PageClassification>();
  protected readonly info = computed(() => CLASSIFICATIONS[this.value()]);
}

/** unmatched: a page of a pile no book was found for; item is its id and the book is ignored. */
export type ScanImageKind = 'thumbnail' | 'page' | 'cover' | 'barcode' | 'unmatched';

/**
 * A stored scan image. Scans are confidential, so they are fetched with the sign-in token and shown from a blob URL,
 * released when the image changes or leaves the screen.
 */
@Component({
  selector: 'gx-scan-image',
  imports: [MatIcon],
  template: `
    @if (url(); as src) { <img [src]="src" [alt]="alt()" [style.transform]="rotate() ? 'rotate(' + rotate() + 'deg)' : null"> }
    @else if (failed()) { <span class="note"><mat-icon aria-hidden="true">image_not_supported</mat-icon>{{ failed() }}</span> }
    @else { <span class="note">Loading…</span> }
  `,
  styles: `
    :host { display: flex; align-items: center; justify-content: center; background: var(--gx-preview-bg); overflow: hidden; }
    img { display: block; max-width: 100%; max-height: 100%; object-fit: contain; background: #fff; }
    .note { display: inline-flex; align-items: center; gap: 6px; padding: 12px; color: var(--gx-muted); font-size: 13px; text-align: center; }
  `,
})
export class ScanImage {
  private readonly api = inject(AnswerBooksApi);
  readonly bookId = input.required<number>();
  readonly kind = input.required<ScanImageKind>();
  /** Page id, barcode record id or cover field. */
  readonly item = input.required<number | CoverField>();
  readonly alt = input.required<string>();
  readonly rotate = input(0);

  protected readonly url = signal<string | null>(null);
  protected readonly failed = signal<string | null>(null);
  private request?: Subscription;

  constructor() {
    effect(() => {
      const [book, kind, item] = [this.bookId(), this.kind(), this.item()];
      untracked(() => this.load(book, kind, item));
    });
    inject(DestroyRef).onDestroy(() => { this.request?.unsubscribe(); this.release(); });
  }

  private load(book: number, kind: ScanImageKind, item: number | CoverField): void {
    this.request?.unsubscribe();
    this.release();
    this.failed.set(null);
    const source: Observable<Blob> = kind === 'thumbnail' ? this.api.thumbnail(book, item as number)
      : kind === 'page' ? this.api.pageImage(book, item as number)
      : kind === 'cover' ? this.api.coverImage(book, item as CoverField)
      : kind === 'unmatched' ? this.api.unmatchedImage(item as number)
      : this.api.barcodeImage(book, item as number);
    this.request = source.subscribe({
      next: blob => this.url.set(URL.createObjectURL(blob)),
      error: () => this.failed.set('Image not available'),
    });
  }

  private release(): void {
    const url = this.url();
    if (url) URL.revokeObjectURL(url);
    this.url.set(null);
  }
}

/** Saves a blob the browser received, such as the original scan. */
export function saveBlob(blob: Blob, fileName: string): void {
  const url = URL.createObjectURL(blob);
  const link = document.createElement('a');
  link.href = url;
  link.download = fileName;
  link.click();
  setTimeout(() => URL.revokeObjectURL(url), 1000);
}
