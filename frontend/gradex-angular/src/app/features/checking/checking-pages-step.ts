import { DatePipe } from '@angular/common';
import { Component, computed, inject, input, output, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIcon } from '@angular/material/icon';
import { MatProgressBar } from '@angular/material/progress-bar';
import { MatTooltip } from '@angular/material/tooltip';
import { Router, RouterLink } from '@angular/router';
import { Observable } from 'rxjs';
import { Submission, SubmissionPage } from '../../core/api/checking.models';
import { CheckingApi } from '../../core/api/checking.services';
import { AuthService } from '../../core/auth/auth.service';
import { Permissions } from '../../core/auth/permissions';
import { ApiError } from '../../core/http/api-error';
import { NotificationService } from '../../core/ui/notification.service';
import { DialogService } from '../../shared/dialogs';
import { FormDialogs } from '../../shared/form-dialog';
import { fileSize } from '../paper-uploads/paper-upload-list';
import { BlobImage } from './checking-ui';

export const MAXIMUM_PAGES_BYTES = 100 * 1024 * 1024;

/** Checks the browser can make before sending; the server checks the content again. */
export function pagesProblem(files: File[]): string | null {
  const wrong = files.find(f => !/\.(pdf|jpe?g|png)$/i.test(f.name) && !['application/pdf', 'image/jpeg', 'image/png'].includes(f.type));
  if (wrong) return `${wrong.name} is not a PDF, JPG or PNG file.`;
  if (files.some(f => f.size === 0)) return 'One of the files is empty.';
  const total = files.reduce((sum, f) => sum + f.size, 0);
  if (total > MAXIMUM_PAGES_BYTES) return `These files are ${fileSize(total)}. Upload at most 100 MB at a time.`;
  return null;
}

/** Moves one page left (-1) or right (+1) in the order. */
export function moved(ids: number[], index: number, by: -1 | 1): number[] {
  const to = index + by;
  if (to < 0 || to >= ids.length) return ids;
  const next = [...ids];
  [next[index], next[to]] = [next[to], next[index]];
  return next;
}

/** Step 3: the inside pages, in order, without barcodes; then "Save & Send to AI Checking". */
@Component({
  selector: 'gx-checking-pages-step',
  imports: [BlobImage, RouterLink, DatePipe, MatButtonModule, MatIcon, MatProgressBar, MatTooltip],
  template: `
    @let b = book();
    <p class="gx-muted intro">Upload the inside answer pages of roll number {{ b.rollNumber }}: several images, or one PDF of all pages. They are saved in order as
      pages 2, 3, 4…; page 1 is the front page. Only these pages and the questions are sent to the AI, never the front page or the roll number.</p>

    @if (b.canEdit) {
      <label class="drop" [class.over]="over()" (dragover)="$event.preventDefault(); over.set(true)" (dragleave)="over.set(false)" (drop)="dropped($event)">
        <mat-icon aria-hidden="true">upload_file</mat-icon>
        <strong>Drop the answer pages here, or click to choose them</strong>
        <span class="gx-muted gx-small">PDF, JPG or PNG; up to 64 pages in all. New pages go after the ones already here.</span>
        <input type="file" multiple accept=".pdf,.jpg,.jpeg,.png,application/pdf,image/jpeg,image/png" [disabled]="busy()" (change)="chosen($event)">
      </label>
      @if (busy()) { <div role="status" aria-live="polite"><mat-progress-bar mode="indeterminate" /><p class="gx-small">Saving the pages…</p></div> }
    }
    @if (problem(); as message) { <p class="gx-alert error" role="alert"><mat-icon aria-hidden="true">error</mat-icon>{{ message }}</p> }

    @if (b.pages.length) {
      <div class="strip" role="list" aria-label="Answer pages in order">
        @for (p of b.pages; track p.id; let i = $index, last = $last) {
          <div class="thumb" role="listitem" [class.selected]="selected()?.id === p.id">
            <button type="button" class="image" [attr.aria-label]="'Show page ' + p.pageNumber" (click)="selectedId.set(p.id)">
              <gx-blob-image [source]="thumbnail(p)" [alt]="'Page ' + p.pageNumber" /></button>
            <div class="label"><strong>Page {{ p.pageNumber }}</strong></div>
            @if (b.canEdit) {
              <div class="tools">
                <button mat-icon-button type="button" matTooltip="Move left" [disabled]="busy() || i === 0" (click)="move(i, -1)" [attr.aria-label]="'Move page ' + p.pageNumber + ' left'"><mat-icon>chevron_left</mat-icon></button>
                <button mat-icon-button type="button" matTooltip="Remove page" [disabled]="busy()" (click)="remove(p)" [attr.aria-label]="'Remove page ' + p.pageNumber"><mat-icon>delete</mat-icon></button>
                <button mat-icon-button type="button" matTooltip="Move right" [disabled]="busy() || last" (click)="move(i, 1)" [attr.aria-label]="'Move page ' + p.pageNumber + ' right'"><mat-icon>chevron_right</mat-icon></button>
              </div>
            }
          </div>
        }
      </div>
      @if (selected(); as p) {
        <figure class="preview">
          <gx-blob-image [source]="full(p)" [alt]="'Page ' + p.pageNumber + ' in full'" />
          <figcaption class="gx-small gx-muted">Page {{ p.pageNumber }} · {{ p.fileName }}@if (p.filePage > 1) {, page {{ p.filePage }} of the file} · added {{ p.uploadedAt | date: 'd MMM, h:mm a' }}</figcaption>
        </figure>
      }
    } @else {
      <p class="gx-muted empty">No answer pages yet.</p>
    }

    @switch (b.status) {
      @case ('queued') {
        @if (b.aiConfigured) { <div class="state" role="status"><mat-progress-bar mode="indeterminate" /><p>Ready for AI checking. Waiting for the AI… This page updates by itself.</p></div> }
        @else { <p class="gx-alert neutral" role="status"><mat-icon aria-hidden="true">smart_toy</mat-icon><span>Ready for AI checking. The AI is not set up on the server yet (no API key), so this answer book waits in <a routerLink="/checking/ready">Ready for AI checking</a>. It is checked by itself once the key is added. Changing the pages takes it back out of the list until you send it again.</span></p> }
      }
      @case ('evaluating') { <div class="state" role="status"><mat-progress-bar mode="indeterminate" /><p>The AI is reading and marking the answers. This can take a few minutes.</p></div> }
      @case ('aiFailed') { <p class="gx-alert error" role="alert"><mat-icon aria-hidden="true">error</mat-icon>AI checking failed: {{ b.aiError }} Check the pages and send again.</p> }
      @case ('marked') {
        <p class="gx-alert good"><mat-icon aria-hidden="true">check_circle</mat-icon><span>The AI marked this answer book{{ b.aiEngine ? ' (' + b.aiEngine + ')' : '' }}.
          Its marks are recommendations only: an Exam Admin checks each question, then a Super Admin approves.</span></p>
        @if (canMark) { <a mat-flat-button [routerLink]="['/checking', b.id, 'marks']"><mat-icon>fact_check</mat-icon>Check the marks</a> }
      }
      @case ('awaitingApproval') { <p class="gx-alert neutral"><mat-icon aria-hidden="true">hourglass_top</mat-icon>The checked marks wait for a Super Admin's approval.</p> }
      @case ('approved') { <p class="gx-alert good"><mat-icon aria-hidden="true">verified</mat-icon>Approved: {{ b.finalMarks }} of {{ b.maximumMarks }} marks. Final and locked.</p> }
      @case ('cancelled') { <p class="gx-alert neutral"><mat-icon aria-hidden="true">block</mat-icon>This answer book was cancelled.</p> }
    }

    @if (b.canEdit) {
      <div class="gx-row actions">
        <button mat-button type="button" [disabled]="busy()" (click)="cancel(b)">Cancel answer book</button>
        <span class="grow"></span>
        @if (b.status !== 'queued') {
          @if (b.sendBlocker) { <span class="gx-small gx-muted">{{ b.sendBlocker }}</span> }
          <button mat-flat-button type="button" [disabled]="busy() || !b.canSend" (click)="send(b)"><mat-icon>smart_toy</mat-icon>Save &amp; Send to AI Checking</button>
        }
      </div>
    }
  `,
  styles: `
    .intro { margin: 8px 0 14px; }
    .drop { position: relative; display: grid; justify-items: center; gap: 6px; text-align: center; padding: 22px 16px; border: 2px dashed var(--gx-line); border-radius: var(--gx-radius); cursor: pointer; background: var(--gx-bg); }
    .drop.over, .drop:hover, .drop:focus-within { border-color: var(--gx-accent); }
    .drop mat-icon { font-size: 34px; width: 34px; height: 34px; color: var(--gx-accent); }
    .drop input { position: absolute; inset: 0; opacity: 0; cursor: pointer; }
    .strip { display: flex; gap: 10px; overflow-x: auto; padding: 12px 2px; }
    .thumb { flex: 0 0 132px; border: 1px solid var(--gx-line); border-radius: var(--gx-radius); background: var(--gx-white); text-align: center; }
    .thumb.selected { border-color: var(--gx-accent); box-shadow: 0 0 0 2px var(--gx-accent); }
    .image { display: block; width: 100%; height: 170px; padding: 6px; border: 0; background: var(--gx-preview-bg); cursor: pointer; }
    .image gx-blob-image { height: 100%; }
    .label { padding: 4px 0 0; font-size: 13px; }
    .tools { display: flex; justify-content: center; }
    .preview { margin: 6px 0 0; border: 1px solid var(--gx-line); border-radius: var(--gx-radius); padding: 8px; background: var(--gx-preview-bg); }
    .preview gx-blob-image { max-height: 75vh; overflow: auto; }
    figcaption { margin-top: 6px; text-align: center; }
    .empty { padding: 20px; text-align: center; }
    .state { margin-top: 12px; } .state p { margin: 8px 0 0; }
    .actions { margin-top: 14px; } .grow { flex: 1; }
  `,
})
export class CheckingPagesStep {
  private readonly api = inject(CheckingApi);
  private readonly notify = inject(NotificationService);
  private readonly dialogs = inject(DialogService);
  private readonly forms = inject(FormDialogs);
  private readonly router = inject(Router);
  readonly book = input.required<Submission>();
  /** The answer book as the server returned it after a change. */
  readonly changed = output<Submission>();
  /** Something changed that the parent must load again. */
  readonly reload = output<void>();

  protected readonly canMark = inject(AuthService).can(Permissions.checkingMark);
  protected readonly busy = signal(false);
  protected readonly over = signal(false);
  protected readonly problem = signal<string | null>(null);
  protected readonly selectedId = signal<number | null>(null);
  protected readonly selected = computed<SubmissionPage | null>(() => {
    const pages = this.book().pages;
    return pages.find(p => p.id === this.selectedId()) ?? pages[0] ?? null;
  });
  private readonly thumbnails = new Map<number, () => Observable<Blob>>();
  private readonly fulls = new Map<number, () => Observable<Blob>>();

  /** One loader per page, so a thumbnail is not fetched again when the order changes. */
  protected thumbnail(p: SubmissionPage) {
    if (!this.thumbnails.has(p.id)) this.thumbnails.set(p.id, () => this.api.pageImage(this.book().id, p.id, true));
    return this.thumbnails.get(p.id)!;
  }
  protected full(p: SubmissionPage) {
    if (!this.fulls.has(p.id)) this.fulls.set(p.id, () => this.api.pageImage(this.book().id, p.id));
    return this.fulls.get(p.id)!;
  }

  protected chosen(event: Event): void {
    const input = event.target as HTMLInputElement;
    this.add([...(input.files ?? [])]);
    input.value = '';
  }
  protected dropped(event: DragEvent): void {
    event.preventDefault();
    this.over.set(false);
    if (!this.busy()) this.add([...(event.dataTransfer?.files ?? [])]);
  }

  private add(files: File[]): void {
    if (!files.length) return;
    const problem = pagesProblem(files);
    this.problem.set(problem);
    if (problem) return;
    this.run(this.api.addPages(this.book().id, files), book => `${files.length === 1 ? 'The file was' : 'The files were'} added. The answer book has ${book.pages.length} inside pages.`);
  }

  protected move(index: number, by: -1 | 1): void {
    const b = this.book();
    this.run(this.api.orderPages(b.id, moved(b.pages.map(p => p.id), index, by), b.rowVersion));
  }

  protected remove(p: SubmissionPage): void {
    this.dialogs.confirm({ title: `Remove page ${p.pageNumber}?`, message: 'The pages after it move up by one. Upload it again if it was removed by mistake.', confirm: 'Remove page', destructive: true })
      .subscribe(() => { if (this.selectedId() === p.id) this.selectedId.set(null); this.run(this.api.deletePage(this.book().id, p.id, this.book().rowVersion), () => 'Page removed.'); });
  }

  protected send(b: Submission): void {
    this.dialogs.confirm({
      title: 'Send to AI checking?',
      message: b.aiConfigured
        ? `The ${b.pages.length} inside pages and the questions of ${b.subjectCode} go to the AI, with any barcode and page header covered. The front page, roll number and name stay on this server. The pages are locked while the AI checks them.`
        : `The AI is not set up on the server yet, so the answer book waits in Ready for AI checking and is checked once the API key is added. Until then you can still change its pages; that takes it out of the list until you send it again.`,
      confirm: 'Send to AI checking',
    }).subscribe(() => this.run(this.api.send(b.id, b.rowVersion), book => book.aiConfigured ? 'Sent to AI checking. This page updates when the marks are in.' : 'Ready for AI checking. It waits until the AI is set up.'));
  }

  protected cancel(b: Submission): void {
    this.forms.open<void>({
      title: `Cancel ${b.number}?`, submit: 'Cancel answer book',
      note: 'The front page stays saved. A new answer book can then be started for it.',
      fields: [{ key: 'reason', label: 'Reason', type: 'textarea', required: true, maxLength: 500 }],
      save: v => this.api.cancel(b.id, String(v['reason']).trim(), b.rowVersion),
    }).subscribe(() => { this.notify.success(`${b.number} cancelled.`); void this.router.navigate(['/checking']); });
  }

  private run(request: Observable<Submission>, message?: (book: Submission) => string): void {
    this.busy.set(true);
    this.problem.set(null);
    request.subscribe({
      next: book => { this.busy.set(false); if (message) this.notify.success(message(book)); this.changed.emit(book); },
      error: (e: unknown) => {
        this.busy.set(false);
        const error = ApiError.from(e);
        this.problem.set(error.message);
        if (error.status === 409 && /changed|someone else/i.test(error.message)) this.reload.emit();
      },
    });
  }
}
