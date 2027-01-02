import { Component, DestroyRef, effect, inject, input, signal, untracked } from '@angular/core';
import { Observable, Subscription } from 'rxjs';
import { CheckingPaperStatus, SubmissionStatus } from '../../core/api/checking.models';
import { StatusChip, Tone } from '../../shared/status-chip';

export const SUBMISSION_STATUSES: Record<SubmissionStatus, { label: string; tone: Tone }> = {
  draft: { label: 'Adding pages', tone: 'info' },
  queued: { label: 'Ready for AI checking', tone: 'info' },
  evaluating: { label: 'AI checking', tone: 'info' },
  aiFailed: { label: 'AI checking failed', tone: 'bad' },
  marked: { label: 'Marks to check', tone: 'warn' },
  awaitingApproval: { label: 'Waiting for approval', tone: 'warn' },
  approved: { label: 'Approved', tone: 'good' },
  cancelled: { label: 'Cancelled', tone: 'neutral' },
};

export const PAPER_STATUSES: Record<CheckingPaperStatus, { label: string; tone: Tone }> = {
  reading: { label: 'Being read', tone: 'info' },
  review: { label: 'To confirm', tone: 'warn' },
  ready: { label: 'Ready', tone: 'good' },
  failed: { label: 'Could not be read', tone: 'bad' },
  replaced: { label: 'Replaced', tone: 'neutral' },
};


@Component({
  selector: 'gx-submission-status',
  imports: [StatusChip],
  template: `<gx-status [tone]="info().tone">{{ info().label }}</gx-status>`,
})
export class SubmissionStatusChip {
  readonly status = input.required<SubmissionStatus>();
  protected info = () => SUBMISSION_STATUSES[this.status()];
}

@Component({
  selector: 'gx-paper-status',
  imports: [StatusChip],
  template: `<gx-status [tone]="info().tone">{{ info().label }}</gx-status>`,
})
export class PaperStatusChip {
  readonly status = input.required<CheckingPaperStatus>();
  protected info = () => PAPER_STATUSES[this.status()];
}

/** An image fetched with the sign-in token and shown from a blob URL, released when it changes or the component closes. */
@Component({
  selector: 'gx-blob-image',
  template: `@if (url(); as src) { <img [src]="src" [alt]="alt()"> } @else if (failed()) { <span class="gx-muted gx-small">Not loaded</span> } @else { <span class="gx-muted gx-small">Loading…</span> }`,
  styles: `:host { display: grid; place-items: center; } img { display: block; max-width: 100%; max-height: 100%; }`,
})
export class BlobImage {
  readonly source = input.required<() => Observable<Blob>>();
  readonly alt = input('');
  protected readonly url = signal<string | null>(null);
  protected readonly failed = signal(false);
  private request?: Subscription;

  constructor() {
    effect(() => {
      const source = this.source();
      untracked(() => {
        this.release();
        this.request = source().subscribe({ next: blob => this.url.set(URL.createObjectURL(blob)), error: () => this.failed.set(true) });
      });
    });
    inject(DestroyRef).onDestroy(() => this.release());
  }

  private release(): void {
    this.request?.unsubscribe();
    const url = this.url();
    if (url) URL.revokeObjectURL(url);
    this.url.set(null);
    this.failed.set(false);
  }
}
