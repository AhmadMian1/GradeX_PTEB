import { HttpEvent, HttpEventType } from '@angular/common/http';
import { Component, DestroyRef, computed, inject, input, output, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIcon } from '@angular/material/icon';
import { MatProgressBar } from '@angular/material/progress-bar';
import { Observable, Subscription } from 'rxjs';
import { UploadResult } from '../../core/api/scanning.models';
import { ApiError } from '../../core/http/api-error';
import { NotificationService } from '../../core/ui/notification.service';
import { fileSize } from '../paper-uploads/paper-upload-list';

export const MAXIMUM_BOOK_BYTES = 50 * 1024 * 1024;
/** The server refuses a request over 300 MB; files are sent in groups below that. */
export const MAXIMUM_REQUEST_BYTES = 280 * 1024 * 1024;
const EXTENSIONS = /\.(pdf|jpe?g|png)$/i;
const TYPES = ['application/pdf', 'image/jpeg', 'image/png'];

/** Checks the browser can make before sending a scan; the server checks the content and the checksum again. */
export function scanProblem(file: File): string | null {
  if (!TYPES.includes(file.type) && !EXTENSIONS.test(file.name)) return 'Not a PDF, JPG or PNG file.';
  if (file.size === 0) return 'This file is empty.';
  if (file.size > MAXIMUM_BOOK_BYTES) return `This file is ${fileSize(file.size)}. A file may be at most 50 MB.`;
  return null;
}

/** Splits files into requests the server accepts. */
export function uploadGroups(files: File[]): File[][] {
  const groups: File[][] = [];
  let current: File[] = [], size = 0;
  for (const file of files) {
    if (current.length && (size + file.size > MAXIMUM_REQUEST_BYTES || current.length >= 50)) { groups.push(current); current = []; size = 0; }
    current.push(file);
    size += file.size;
  }
  if (current.length) groups.push(current);
  return groups;
}

interface Chosen { file: File; problem: string | null; }

/**
 * One upload step for scans: choose or drop files, check them in the browser, send them in groups the server accepts,
 * and show what was received and what was refused. What happens to the files is up to the step that uses it.
 */
@Component({
  selector: 'gx-scan-uploader',
  imports: [MatButtonModule, MatIcon, MatProgressBar],
  template: `
    <section class="gx-card gx-card-pad" [attr.aria-label]="heading()">
      <div class="title">@if (step(); as s) { <span class="step">{{ s }}</span> }<h2>{{ heading() }}</h2></div>
      <p class="gx-muted lead">{{ instructions() }}</p>
      <div class="drop" [class.over]="dragging()" (dragover)="$event.preventDefault(); dragging.set(true)" (dragleave)="dragging.set(false)" (drop)="dropped($event)">
        <mat-icon aria-hidden="true">{{ icon() }}</mat-icon>
        <p><strong>{{ dropLabel() }}</strong><br><span class="gx-muted gx-small">PDF, JPG or PNG, up to 50 MB a file. Originals are stored encrypted and never changed.</span></p>
        <input #picker type="file" multiple accept=".pdf,.jpg,.jpeg,.png,application/pdf,image/jpeg,image/png" hidden (change)="picked(picker)">
        <button mat-stroked-button type="button" [disabled]="uploading()" (click)="picker.click()"><mat-icon>folder_open</mat-icon>Choose files</button>
      </div>
      @if (chosen().length) {
        <div class="gx-scroll"><table class="gx-table chosen">
          <caption class="gx-small gx-muted">{{ ready().length }} of {{ chosen().length }} files ready, in the order listed</caption>
          <thead><tr><th>File</th><th class="end">Size</th><th>Check</th><th></th></tr></thead>
          <tbody>@for (c of chosen(); track $index) {
            <tr><td class="name">{{ c.file.name }}</td><td class="end gx-nowrap">{{ size(c.file.size) }}</td>
              <td>@if (c.problem) { <span class="bad">{{ c.problem }}</span> } @else { Ready }</td>
              <td class="end"><button mat-icon-button type="button" [attr.aria-label]="'Remove ' + c.file.name" [disabled]="uploading()" (click)="remove($index)"><mat-icon>close</mat-icon></button></td></tr>
          }</tbody>
        </table></div>
        @if (uploading()) {
          <div class="progress" aria-live="polite"><mat-progress-bar mode="determinate" [value]="progress()" /><span class="gx-small">Sending {{ progress() }}%</span></div>
        }
        <div class="gx-row">
          <button mat-flat-button type="button" [disabled]="uploading() || !ready().length" (click)="upload()"><mat-icon>cloud_upload</mat-icon>
            {{ uploading() ? 'Uploading…' : 'Upload ' + ready().length + (ready().length === 1 ? ' file' : ' files') }}</button>
          <button mat-button type="button" [disabled]="uploading()" (click)="chosen.set([])">Clear</button>
        </div>
      }
      @if (error(); as e) { <p class="gx-alert error" role="alert">{{ e }}</p> }
      @if (result(); as r) {
        <div class="gx-alert" [class.info]="!r.failed" role="status"><mat-icon>{{ r.failed ? 'warning' : 'check_circle' }}</mat-icon>
          <span>{{ describe()(r) }} @if (r.failed) { {{ r.failed }} {{ r.failed === 1 ? 'file was' : 'files were' }} refused. }</span></div>
        @if (r.failed) {
          <ul class="refused">@for (f of r.files; track $index) { @if (f.error) { <li><strong>{{ f.fileName }}</strong>: {{ f.error }}</li> } }</ul>
        }
      }
    </section>
  `,
  styles: `
    .title { display: flex; align-items: center; gap: 10px; margin-bottom: 4px; } h2 { margin: 0; }
    .step { background: var(--gx-primary); color: var(--gx-white); border-radius: 999px; padding: 2px 10px; font-size: 12px; font-weight: 600; white-space: nowrap; }
    .lead { margin: 0 0 12px; }
    .drop { display: flex; flex-wrap: wrap; align-items: center; gap: 16px; padding: 22px; border: 2px dashed var(--gx-drop-border); border-radius: var(--gx-radius); background: var(--gx-bg); }
    .drop.over { border-color: var(--gx-accent); background: var(--gx-drop-active); }
    .drop p { flex: 1 1 220px; margin: 0; } .drop > mat-icon { font-size: 36px; width: 36px; height: 36px; color: var(--gx-accent); }
    .chosen { margin: 16px 0 8px; } .name { overflow-wrap: anywhere; } .end { text-align: right; }
    .bad { color: var(--gx-error-text); }
    .progress { display: flex; align-items: center; gap: 12px; margin: 12px 0; } mat-progress-bar { flex: 1; }
    .gx-row { margin-top: 12px; } .gx-alert { margin-top: 16px; }
    .refused { margin: 8px 0 0; padding-left: 20px; overflow-wrap: anywhere; }
  `,
})
export class ScanUploader {
  private readonly notify = inject(NotificationService);
  readonly heading = input.required<string>();
  readonly step = input<string | null>(null);
  readonly instructions = input.required<string>();
  readonly dropLabel = input('Drag the scans here');
  readonly icon = input('upload_file');
  /** Sends one group of files. */
  readonly send = input.required<(files: File[]) => Observable<HttpEvent<UploadResult>>>();
  /** What the accepted files became, in a sentence. */
  readonly describe = input.required<(result: UploadResult) => string>();
  readonly done = output<UploadResult>();

  protected readonly size = fileSize;
  protected readonly dragging = signal(false);
  protected readonly chosen = signal<Chosen[]>([]);
  protected readonly ready = computed(() => this.chosen().filter(c => !c.problem).map(c => c.file));
  protected readonly uploading = signal(false);
  protected readonly progress = signal(0);
  protected readonly error = signal<string | null>(null);
  protected readonly result = signal<UploadResult | null>(null);
  private request?: Subscription;

  constructor() { inject(DestroyRef).onDestroy(() => this.request?.unsubscribe()); }

  protected picked(input: HTMLInputElement): void { this.add([...(input.files ?? [])]); input.value = ''; }
  protected dropped(event: DragEvent): void { event.preventDefault(); this.dragging.set(false); this.add([...(event.dataTransfer?.files ?? [])]); }
  private add(files: File[]): void {
    this.result.set(null);
    this.error.set(null);
    this.chosen.update(list => [...list, ...files.map(file => ({ file, problem: scanProblem(file) }))]);
  }
  protected remove(index: number): void { this.chosen.update(list => list.filter((_, i) => i !== index)); }

  protected upload(): void {
    const groups = uploadGroups(this.ready());
    const total = this.ready().reduce((sum, f) => sum + f.size, 0) || 1;
    const combined: UploadResult = { accepted: 0, failed: 0, files: [] };
    let sent = 0;
    this.uploading.set(true);
    this.progress.set(0);
    this.error.set(null);
    const next = (index: number): void => {
      if (index >= groups.length) return this.finish(combined);
      const group = groups[index];
      const groupSize = group.reduce((sum, f) => sum + f.size, 0);
      this.request = this.send()(group).subscribe({
        next: event => {
          if (event.type === HttpEventType.UploadProgress) this.progress.set(Math.round(((sent + (event.loaded / (event.total ?? groupSize)) * groupSize) / total) * 100));
          else if (event.type === HttpEventType.Response && event.body) {
            combined.accepted += event.body.accepted;
            combined.failed += event.body.failed;
            combined.files.push(...event.body.files);
            sent += groupSize;
            next(index + 1);
          }
        },
        error: (e: unknown) => {
          this.error.set(`${ApiError.from(e).message}${combined.files.length ? ' The files listed below were sent before this happened.' : ''}`);
          this.finish(combined.files.length ? combined : null);
        },
      });
    };
    next(0);
  }

  private finish(result: UploadResult | null): void {
    this.uploading.set(false);
    this.result.set(result);
    if (!result) return;
    // Refused files stay listed with the reason; the rest are done. A file of first pages is reported once per page.
    const refused = new Map(result.files.filter(f => f.error).map(f => [f.fileName, f.error]));
    this.chosen.update(list => list.filter(c => refused.has(c.file.name) && !c.problem).map(c => ({ ...c, problem: refused.get(c.file.name) ?? null })));
    if (result.accepted) this.notify.success(this.describe()(result));
    this.done.emit(result);
  }
}
