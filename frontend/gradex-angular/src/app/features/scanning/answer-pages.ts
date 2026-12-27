import { DatePipe } from '@angular/common';
import { Component, DestroyRef, computed, effect, inject, input, output, signal, untracked } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatIcon } from '@angular/material/icon';
import { finalize } from 'rxjs';
import { AnswerPile, ScannedFileStatus, UnmatchedPage } from '../../core/api/scanning.models';
import { AnswerBooksApi, ScanningApi } from '../../core/api/scanning.services';
import { NotificationService } from '../../core/ui/notification.service';
import { FormDialogs } from '../../shared/form-dialog';
import { StatusChip, Tone } from '../../shared/status-chip';
import { ScanImage } from './scan-ui';

const POLL_MS = 3000;
const PILE_STATUS: Partial<Record<ScannedFileStatus, { label: string; tone: Tone }>> = {
  sorting: { label: 'Being sorted', tone: 'info' }, sorted: { label: 'Sorted', tone: 'good' }, failed: { label: 'Could not be read', tone: 'bad' },
};

/**
 * Step 2 follow-up: the piles of answer pages of a batch, and the pages GradeX could not put into a book. A person
 * looks at each such page and puts it into the right book, or sets it aside, always with a reason.
 */
@Component({
  selector: 'gx-answer-pages',
  imports: [DatePipe, MatButtonModule, MatIcon, StatusChip, ScanImage],
  template: `
    @if (data.value(); as d) {
      @if (d.piles.length || d.unmatched.length) {
        <section class="gx-card" aria-label="Answer pages sorted into books">
          <div class="gx-card-head"><h2>Answer pages sorted by barcode</h2>
            @if (canManage() && open() && (d.unmatched.length || failed())) {
              <button mat-stroked-button type="button" [disabled]="busy()" (click)="sortAgain()"><mat-icon>sync</mat-icon>Sort again</button>
            }
          </div>
          @if (d.piles.length) {
            <div class="gx-scroll"><table class="gx-table">
              <thead><tr><th>File</th><th class="end">Pages</th><th>Status</th><th class="end">Put in books</th><th class="end">Without a book</th><th>Uploaded</th></tr></thead>
              <tbody>@for (p of d.piles; track p.id) {
                <tr><td class="name">{{ p.fileName }}@if (p.error) { <div class="gx-small bad">{{ p.error }}</div> }</td>
                  <td class="end">{{ p.pageCount }}</td>
                  <td><gx-status [tone]="status(p).tone">{{ status(p).label }}</gx-status></td>
                  <td class="end">{{ p.status === 'sorting' ? '–' : p.sorted }}</td>
                  <td class="end">@if (p.unmatched) { <span class="bad">{{ p.unmatched }}</span> } @else { {{ p.status === 'sorting' ? '–' : 0 }} }</td>
                  <td class="gx-nowrap">{{ p.uploadedAt | date: 'd MMM, h:mm a' }}<div class="gx-small gx-muted">{{ p.uploadedBy ?? '' }}</div></td></tr>
              }</tbody>
            </table></div>
          }
          @if (d.unmatched.length) {
            <div class="gx-card-pad">
              <p class="gx-alert warning"><mat-icon aria-hidden="true">help_center</mat-icon>
                <span>{{ d.unmatched.length }} {{ d.unmatched.length === 1 ? 'page has' : 'pages have' }} no answer book yet. Scan any missing first pages (step 1) and press Sort again,
                  or compare each page with the books and put it in the right one.</span></p>
              <ul class="pages">@for (u of d.unmatched; track u.id) {
                <li class="page">
                  <gx-scan-image [bookId]="0" kind="unmatched" [item]="u.id" [alt]="'Page ' + u.page + ' of ' + u.fileName" />
                  <div class="about">
                    <strong>Page {{ u.page }} of {{ u.fileName }}</strong>
                    <div class="gx-small">Barcode: {{ u.barcode ?? 'not read' }}</div>
                    <div class="gx-small gx-muted">{{ u.reason }}</div>
                    @if (canManage() && open()) {
                      <div class="gx-row actions">
                        <button mat-stroked-button type="button" (click)="place(u)"><mat-icon>move_to_inbox</mat-icon>Put in a book</button>
                        <button mat-button type="button" (click)="setAside(u)">Set aside</button>
                      </div>
                    }
                  </div>
                </li>
              }</ul>
            </div>
          }
        </section>
      }
    }
  `,
  styles: `
    h2 { margin: 0; } .name { overflow-wrap: anywhere; } .end { text-align: right; } .bad { color: var(--gx-error-text); }
    .pages { list-style: none; margin: 12px 0 0; padding: 0; display: grid; grid-template-columns: repeat(auto-fill, minmax(320px, 1fr)); gap: 12px; }
    .page { display: grid; grid-template-columns: 120px 1fr; gap: 12px; border: 1px solid var(--gx-line); border-radius: var(--gx-radius); padding: 10px; }
    .page gx-scan-image { height: 160px; border-radius: 4px; }
    .about { display: flex; flex-direction: column; gap: 4px; min-width: 0; overflow-wrap: anywhere; } .actions { margin-top: auto; flex-wrap: wrap; }
  `,
})
export class AnswerPagesPanel {
  private readonly api = inject(ScanningApi);
  private readonly books = inject(AnswerBooksApi);
  private readonly forms = inject(FormDialogs);
  private readonly notify = inject(NotificationService);
  readonly batchId = input.required<number>();
  /** Pages can be changed only while the batch is open. */
  readonly open = input.required<boolean>();
  readonly canManage = input.required<boolean>();
  /** Changes after each upload, so the panel loads again. */
  readonly refresh = input(0);
  /** A page went into a book. */
  readonly changed = output<void>();

  protected readonly busy = signal(false);
  protected readonly data = rxResource({ params: () => ({ id: this.batchId(), refresh: this.refresh() }), stream: ({ params }) => this.api.answerPages(params.id) });
  protected readonly failed = computed(() => this.data.value()?.piles.some(p => p.status === 'failed') ?? false);
  private timer?: ReturnType<typeof setTimeout>;

  constructor() {
    // Follow sorting until no pile is waiting; then the books it filled need refreshing too.
    effect(() => {
      const sorting = this.data.value()?.piles.some(p => p.status === 'sorting') ?? false;
      untracked(() => {
        clearTimeout(this.timer);
        if (sorting) this.timer = setTimeout(() => { this.data.reload(); this.changed.emit(); }, POLL_MS);
      });
    });
    inject(DestroyRef).onDestroy(() => clearTimeout(this.timer));
  }

  protected status(p: AnswerPile): { label: string; tone: Tone } { return PILE_STATUS[p.status] ?? { label: p.status, tone: 'neutral' }; }

  protected sortAgain(): void {
    this.busy.set(true);
    this.api.sortAgain(this.batchId()).pipe(finalize(() => this.busy.set(false))).subscribe(r => {
      this.notify.success(r.placed ? `${r.placed} ${r.placed === 1 ? 'page found its' : 'pages found their'} answer book.` : 'No more pages could be matched yet.');
      this.data.reload();
      this.changed.emit();
    });
  }

  /** Books are loaded when the dialog opens, so the list is never empty because it was still loading. */
  protected place(u: UnmatchedPage): void {
    this.books.list({ batchId: this.batchId(), pageSize: 100 }).subscribe(list => {
      const options = list.items.filter(b => !['approved', 'readyForEvaluation', 'rejected'].includes(b.status))
        .map(b => ({ value: b.id, label: `${b.code} · barcode ${b.barcodeSerial ?? 'not read'}${b.rollNumber ? ` · roll ${b.rollNumber}` : ''}` }));
      this.forms.open<void>({
        title: `Put page ${u.page} of ${u.fileName} in a book`, submit: 'Put in book',
        note: 'Compare the page with the book first: the handwriting, the question numbers and any number printed on the page. The book is read again with this page at its end.',
        fields: [
          { key: 'book', label: 'Answer book', type: 'select', required: true, options },
          { key: 'reason', label: 'How do you know it belongs there?', type: 'textarea', required: true, maxLength: 500 },
        ],
        save: v => this.api.placePage(u.id, Number(v['book']), String(v['reason']).trim()),
      }).subscribe(() => { this.notify.success('The page was added to the book.'); this.data.reload(); this.changed.emit(); });
    });
  }

  protected setAside(u: UnmatchedPage): void {
    this.forms.open<void>({
      title: `Set aside page ${u.page} of ${u.fileName}`, submit: 'Set aside',
      note: 'Only for a page that belongs to no answer book of this batch, such as a practice sheet. The scan is kept in the records.',
      fields: [{ key: 'reason', label: 'Reason', type: 'textarea', required: true, maxLength: 500 }],
      save: v => this.api.setPageAside(u.id, String(v['reason']).trim()),
    }).subscribe(() => { this.notify.success('The page was set aside.'); this.data.reload(); });
  }
}
