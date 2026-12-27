import { DatePipe } from '@angular/common';
import { Component, computed, inject } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { MatIcon } from '@angular/material/icon';
import { RouterLink } from '@angular/router';
import { AnswerBook, CoverField } from '../../core/api/scanning.models';
import { AnswerBooksApi } from '../../core/api/scanning.services';
import { StatusChip } from '../../shared/status-chip';
import { BarcodeReview, CoverReview } from './book-review';
import { BookContext } from './book-shell';
import { ScanImage, ScanLabelPipe } from './scan-ui';

/** The first page of the answer book, and the form GradeX filled from it. */
@Component({
  selector: 'gx-first-page',
  imports: [DatePipe, RouterLink, MatIcon, StatusChip, ScanImage, ScanLabelPipe, CoverReview, BarcodeReview],
  template: `
    @if (context.current(); as b) {
      <div class="layout">
        <section class="gx-card cover" aria-label="The scanned first page">
          <div class="gx-card-head"><h2>Scanned first page</h2></div>
          @if (cover(); as id) { <gx-scan-image [bookId]="b.id" kind="page" [item]="id" alt="The first page of the answer book" /> }
          @else { <p class="gx-muted none">{{ b.isProcessing || pages.isLoading() ? 'Loading…' : 'No cover page was recognised in this scan.' }}</p> }
        </section>
        <div class="side">
          <section class="gx-card gx-card-pad">
            <h2>Filled in from the first page</h2>
            <dl class="gx-facts">
              <div><dt>Serial number (barcode)</dt><dd><strong>{{ b.barcodeSerial ?? 'Not read' }}</strong>
                @if (b.barcodeValidation) { <div><gx-status [tone]="b.barcodeValidation === 'valid' ? 'good' : 'bad'">{{ b.barcodeValidation | scanLabel: 'barcode' }}</gx-status></div> }</dd></div>
              <div><dt>Roll number</dt><dd><strong>{{ value(b, 'rollNumber') ?? 'Not read' }}</strong></dd></div>
              <div><dt>Candidate name</dt><dd><strong>{{ b.candidateName ?? 'Not found yet' }}</strong><div class="gx-small gx-muted">From the registration of this roll number</div></dd></div>
              <div><dt>Date</dt><dd><strong>{{ value(b, 'examDate') ? (value(b, 'examDate') | date: 'd MMM y') : 'Not read' }}</strong></dd></div>
              <div><dt>Technology</dt><dd><strong>{{ value(b, 'technology') ?? 'Not read' }}</strong></dd></div>
              <div><dt>Subject</dt><dd><strong>{{ value(b, 'subjectName') ?? 'Not read' }}</strong></dd></div>
            </dl>
            @if (b.status === 'awaitingAnswerPages') {
              <p class="gx-alert pages"><mat-icon aria-hidden="true">auto_stories</mat-icon><span>Only the first page of this book is scanned so far.
                Scan its answer pages next (step 2): on the batch together with other books, or <a routerLink="../pages">on this book's pages</a>.</span></p>
            } @else {
            <p class="gx-alert info pages"><mat-icon aria-hidden="true">auto_stories</mat-icon><span>{{ b.pageCount }} {{ b.pageCount === 1 ? 'page is' : 'pages are' }} linked to this serial number, the first page included.
              <a routerLink="../pages">See the answer pages</a></span></p>
            }
          </section>
          <gx-cover-review />
        </div>
      </div>
      <gx-barcode-review />
    }
  `,
  styles: `
    .layout { display: grid; grid-template-columns: minmax(0, 5fr) minmax(0, 7fr); gap: 16px; align-items: start; margin-bottom: 16px; }
    .side { display: grid; grid-template-columns: minmax(0, 1fr); gap: 16px; }
    .cover { position: sticky; top: 76px; overflow: hidden; }
    .cover gx-scan-image { height: calc(100vh - 170px); min-height: 420px; border-top: 1px solid var(--gx-line); }
    .none { padding: 0 20px 20px; } h2 { margin: 0 0 12px; } .cover h2 { margin: 0; } .pages { margin: 16px 0 0; }
    @media (max-width: 1100px) { .layout { grid-template-columns: 1fr; } .cover { position: static; } }
  `,
})
export class FirstPage {
  protected readonly context = inject(BookContext);
  private readonly api = inject(AnswerBooksApi);
  protected readonly pages = rxResource({ params: () => ({ id: this.context.id(), v: this.context.version() }), stream: ({ params }) => this.api.pages(params.id) });
  protected readonly cover = computed(() => this.pages.hasValue() ? this.pages.value().pages.find(p => p.isCover)?.id : undefined);
  protected value(b: AnswerBook, field: CoverField): string | null { return b.coverFields.find(f => f.field === field)?.value ?? null; }
}
