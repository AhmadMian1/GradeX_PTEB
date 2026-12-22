import { Component, DestroyRef, effect, inject, input, model, signal, untracked } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIcon } from '@angular/material/icon';
import { Observable, Subscription } from 'rxjs';
import { PaperUploadsApi } from '../core/api/academic.services';
import { ApiError } from '../core/http/api-error';

/**
 * One page of an uploaded question paper (`uploadId`) or of any other scan (`source`) at a time. Pages are fetched with the sign-in token and shown
 * from a blob URL, which is released when the page changes or the viewer closes.
 */
@Component({
  selector: 'gx-page-viewer',
  imports: [MatButtonModule, MatIcon],
  template: `
    <div class="bar">
      <button mat-icon-button type="button" aria-label="Previous page" [disabled]="page() <= 1" (click)="page.set(page() - 1)"><mat-icon>chevron_left</mat-icon></button>
      <span class="gx-small" aria-live="polite">Page {{ page() }} of {{ pageCount() }}</span>
      <button mat-icon-button type="button" aria-label="Next page" [disabled]="page() >= pageCount()" (click)="page.set(page() + 1)"><mat-icon>chevron_right</mat-icon></button>
      <span class="grow"></span>
      <button mat-icon-button type="button" aria-label="Zoom out" [disabled]="zoom() <= 1" (click)="zoom.set(zoom() - 0.5)"><mat-icon>zoom_out</mat-icon></button>
      <button mat-icon-button type="button" aria-label="Zoom in" [disabled]="zoom() >= 3" (click)="zoom.set(zoom() + 0.5)"><mat-icon>zoom_in</mat-icon></button>
    </div>
    <div class="frame">
      @if (error(); as message) {
        <p class="gx-muted note" role="alert">{{ message }} <button mat-button type="button" (click)="load()">Try again</button></p>
      } @else if (url(); as src) {
        <img [src]="src" [style.width.%]="zoom() * 100" [alt]="'Page ' + page() + ' of ' + label()">
      } @else { <p class="gx-muted note">Loading page…</p> }
    </div>
  `,
  styles: `
    :host { display: flex; flex-direction: column; min-height: 0; background: var(--gx-white); border: 1px solid var(--gx-line); border-radius: var(--gx-radius); overflow: hidden; }
    .bar { display: flex; align-items: center; gap: 2px; padding: 2px 6px; border-bottom: 1px solid var(--gx-line); background: var(--gx-bg); }
    .grow { flex: 1; }
    .frame { overflow: auto; flex: 1; min-height: 320px; max-height: 78vh; background: var(--gx-preview-bg); }
    img { display: block; max-width: none; margin: 0 auto; box-shadow: 0 1px 4px rgb(0 0 0 / 0.15); background: #fff; }
    .note { padding: 40px 20px; text-align: center; }
  `,
})
export class PageViewer {
  private readonly api = inject(PaperUploadsApi);
  readonly uploadId = input<number>();
  readonly source = input<(page: number) => Observable<Blob>>();
  /** Completes "Page 2 of …" for screen readers. */
  readonly label = input('the original question paper');
  readonly pageCount = input.required<number>();
  readonly page = model(1);

  protected readonly zoom = signal(1);
  protected readonly url = signal<string | null>(null);
  protected readonly error = signal<string | null>(null);
  private request?: Subscription;

  constructor() {
    effect(() => { this.uploadId(); this.source(); this.page(); this.pageCount(); untracked(() => this.load()); });
    inject(DestroyRef).onDestroy(() => { this.request?.unsubscribe(); this.release(); });
  }

  protected load(): void {
    const page = Math.min(Math.max(1, this.page()), Math.max(1, this.pageCount()));
    this.request?.unsubscribe();
    this.release();
    this.error.set(null);
    const source = this.source();
    this.request = (source ? source(page) : this.api.page(this.uploadId()!, page)).subscribe({
      next: blob => this.url.set(URL.createObjectURL(blob)),
      error: (e: unknown) => this.error.set(ApiError.from(e).status === 404 ? 'This page is not available.' : ApiError.from(e).status === 422 ? ApiError.from(e).message : 'The page could not be shown.'),
    });
  }

  private release(): void {
    const url = this.url();
    if (url) URL.revokeObjectURL(url);
    this.url.set(null);
  }
}
