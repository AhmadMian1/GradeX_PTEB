import { Component, DestroyRef, inject, input, output, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIcon } from '@angular/material/icon';
import { MatProgressBar } from '@angular/material/progress-bar';
import { Router, RouterLink } from '@angular/router';
import { Subscription } from 'rxjs';
import { CheckingApi } from '../../core/api/checking.services';
import { FrontPage } from '../../core/api/front-page.models';
import { FrontPagesApi } from '../../core/api/front-page.services';
import { ApiError } from '../../core/http/api-error';
import { NotificationService } from '../../core/ui/notification.service';
import { PageHeader } from '../../shared/page-header';
import { fileSize } from '../paper-uploads/paper-upload-list';

export const MAXIMUM_FRONT_PAGE_BYTES = 15 * 1024 * 1024;

/** Checks the browser can make before sending; the server checks the content again. */
export function frontPageProblem(file: File): string | null {
  const image = ['image/jpeg', 'image/png'].includes(file.type) || /\.(jpe?g|png)$/i.test(file.name);
  if (!image) return 'Choose a JPG, JPEG or PNG image of the front page.';
  if (file.size === 0) return 'This file is empty.';
  if (file.size > MAXIMUM_FRONT_PAGE_BYTES) return `This image is ${fileSize(file.size)}. A front page may be at most 15 MB.`;
  return null;
}

/** Step 1: choose a front-page image and let the GradeX server read it. Embedded: step 1 of the checking flow, which handles what was read. */
@Component({
  selector: 'gx-front-page-scan',
  imports: [PageHeader, RouterLink, MatButtonModule, MatIcon, MatProgressBar],
  template: `
    @if (!embedded()) { <gx-page-header heading="Scan Student Answer Sheet – Front Page" description="Upload a clear image of the front page. GradeX reads it on its own server; nothing is sent to an outside service." /> }
    <div class="layout">
      <section class="gx-card gx-card-pad">
        <h2>1. Choose the image</h2>
        <label class="drop" [class.over]="over()" (dragover)="$event.preventDefault(); over.set(true)" (dragleave)="over.set(false)" (drop)="dropped($event)">
          <mat-icon aria-hidden="true">add_photo_alternate</mat-icon>
          <strong>Drop the front-page image here, or click to choose it</strong>
          <span class="gx-muted gx-small">JPG, JPEG or PNG, at most 15 MB. Scan or photograph the whole page, straight and in good light.</span>
          <input type="file" accept=".jpg,.jpeg,.png,image/jpeg,image/png" [disabled]="reading()" (change)="chosen($event)">
        </label>
        @if (problem(); as message) { <p class="gx-alert error" role="alert"><mat-icon aria-hidden="true">error</mat-icon>{{ message }}</p> }
        @if (file(); as f) {
          <div class="file"><mat-icon aria-hidden="true">image</mat-icon><span class="grow">{{ f.name }}<br><span class="gx-muted gx-small">{{ size(f.size) }}</span></span>
            <button mat-button type="button" [disabled]="reading()" (click)="clear()">Remove</button></div>
        }
        @if (reading()) {
          <div class="reading" role="status" aria-live="polite"><mat-progress-bar mode="indeterminate" />
            <p>Reading the front page… This can take up to a minute. Keep this page open.</p></div>
        }
        <div class="gx-row actions">
          @if (!embedded()) { <a mat-button routerLink="/front-pages">Back to front pages</a> }
          <span class="grow"></span>
          <button mat-flat-button type="button" [disabled]="!file() || !!problem() || reading()" (click)="upload()"><mat-icon>document_scanner</mat-icon>Upload and read</button>
        </div>
      </section>
      <section class="gx-card gx-card-pad preview">
        <h2>Preview</h2>
        @if (preview(); as src) { <img [src]="src" alt="The chosen front page"> }
        @else { <p class="gx-muted empty">The image you choose appears here, so you can check it is the right page before it is read.</p> }
      </section>
    </div>
    @if (!embedded()) {
    <section class="gx-card gx-card-pad next">
      <h2>What happens next</h2>
      <ol class="gx-small">
        <li>GradeX reads the barcode, serial number, roll number, examination, date, subject, technology and paper type from the image.</li>
        <li>You see the image beside the values that were read. Anything unclear or not found is marked, and nothing is guessed.</li>
        <li>You correct what is wrong, tick the unclear values you checked, and confirm. Only then is the front page saved.</li>
      </ol>
    </section>
    }
  `,
  styles: `
    .layout { display: grid; grid-template-columns: minmax(0, 1fr) minmax(0, 1fr); gap: 16px; }
    @media (max-width: 900px) { .layout { grid-template-columns: 1fr; } }
    h2 { font-size: 16px; margin: 0 0 12px; }
    .drop { position: relative; display: grid; justify-items: center; gap: 6px; text-align: center; padding: 32px 16px; border: 2px dashed var(--gx-line); border-radius: var(--gx-radius); cursor: pointer; background: var(--gx-bg); }
    .drop.over, .drop:hover, .drop:focus-within { border-color: var(--gx-accent); }
    .drop mat-icon { font-size: 40px; width: 40px; height: 40px; color: var(--gx-accent); }
    .drop input { position: absolute; inset: 0; opacity: 0; cursor: pointer; }
    .file { display: flex; align-items: center; gap: 10px; margin-top: 14px; padding: 10px 12px; border: 1px solid var(--gx-line); border-radius: var(--gx-radius); }
    .grow { flex: 1; }
    .reading { margin-top: 14px; } .reading p { margin: 8px 0 0; }
    .actions { margin-top: 18px; }
    .error { margin-top: 14px; border-color: var(--gx-error-border, var(--gx-warning-border)); }
    .preview img { display: block; max-width: 100%; max-height: 70vh; margin: 0 auto; border: 1px solid var(--gx-line); }
    .empty { padding: 40px 10px; text-align: center; }
    .next { margin-top: 16px; } .next ol { margin: 0; padding-left: 20px; line-height: 1.7; }
  `,
})
export class FrontPageScan {
  private readonly api = inject(FrontPagesApi);
  private readonly checking = inject(CheckingApi);
  /** Inside the checking flow: the image is read the same way, and what was read is handed to the parent. */
  readonly embedded = input(false);
  readonly read = output<FrontPage>();
  private readonly router = inject(Router);
  private readonly notify = inject(NotificationService);
  protected readonly file = signal<File | null>(null);
  protected readonly preview = signal<string | null>(null);
  protected readonly problem = signal<string | null>(null);
  protected readonly reading = signal(false);
  protected readonly over = signal(false);
  protected readonly size = fileSize;
  private request?: Subscription;

  constructor() {
    inject(DestroyRef).onDestroy(() => { this.request?.unsubscribe(); this.release(); });
  }

  protected chosen(event: Event): void {
    const input = event.target as HTMLInputElement;
    this.choose(input.files?.[0] ?? null);
    input.value = '';
  }
  protected dropped(event: DragEvent): void {
    event.preventDefault();
    this.over.set(false);
    if (!this.reading()) this.choose(event.dataTransfer?.files?.[0] ?? null);
  }
  protected clear(): void { this.choose(null); }

  protected upload(): void {
    const file = this.file();
    if (!file || this.problem()) return;
    this.reading.set(true);
    this.request = (this.embedded() ? this.checking.uploadFrontPage(file) : this.api.upload(file)).subscribe({
      next: page => {
        this.notify.success(page.readError ? 'The image was saved, but it could not be read. Type the values from the page.' : 'Front page read. Check the values and confirm.');
        if (this.embedded()) { this.reading.set(false); this.choose(null); this.read.emit(page); return; }
        void this.router.navigate(['/front-pages', page.id]);
      },
      error: (e: unknown) => { this.reading.set(false); this.problem.set(ApiError.from(e).message); },
    });
  }

  private choose(file: File | null): void {
    this.release();
    this.file.set(file);
    this.problem.set(file ? frontPageProblem(file) : null);
    this.preview.set(file && !this.problem() ? URL.createObjectURL(file) : null);
  }
  private release(): void {
    const url = this.preview();
    if (url) URL.revokeObjectURL(url);
  }
}
