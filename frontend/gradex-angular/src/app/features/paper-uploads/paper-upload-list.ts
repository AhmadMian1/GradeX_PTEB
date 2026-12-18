import { DatePipe } from '@angular/common';
import { Component, DestroyRef, computed, inject, input, numberAttribute, signal } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIcon } from '@angular/material/icon';
import { MatSelectModule } from '@angular/material/select';
import { DomSanitizer, SafeResourceUrl } from '@angular/platform-browser';
import { Router, RouterLink } from '@angular/router';
import { finalize, of } from 'rxjs';
import { PaperUploadListItem, PaperUploadStatus } from '../../core/api/academic.models';
import { PaperUploadsApi, PapersApi, UPLOAD_STATUSES } from '../../core/api/academic.services';
import { Permissions } from '../../core/auth/permissions';
import { ApiError } from '../../core/http/api-error';
import { NotificationService } from '../../core/ui/notification.service';
import { Can } from '../../shared/can.directive';
import { Cell, Column, DataTable } from '../../shared/data-table';
import { PageHeader } from '../../shared/page-header';
import { PagedList } from '../../shared/paged-list';
import { RecordStatus } from '../../shared/record-status';
import { SearchField } from '../../shared/search-field';

export const MAXIMUM_UPLOAD_BYTES = 20 * 1024 * 1024;
const ACCEPTED = new Map([['application/pdf', 'PDF'], ['image/jpeg', 'JPG'], ['image/png', 'PNG']]);
const EXTENSIONS = /\.(pdf|jpe?g|png)$/i;

/** "1.4 MB" or "820 KB". */
export function fileSize(bytes: number): string {
  return bytes >= 1024 * 1024 ? `${(bytes / 1024 / 1024).toFixed(1)} MB` : `${Math.max(1, Math.round(bytes / 1024))} KB`;
}

/** Checks the browser can make before sending; the server checks the content again. */
export function uploadProblem(file: File): string | null {
  if (!ACCEPTED.has(file.type) && !EXTENSIONS.test(file.name)) return 'Choose a PDF, JPG or PNG file.';
  if (file.size === 0) return 'This file is empty.';
  if (file.size > MAXIMUM_UPLOAD_BYTES) return `This file is ${fileSize(file.size)}. A question paper may be at most 20 MB.`;
  return null;
}

/** Screen 2: upload a question paper; also lists earlier uploads and their reading status. */
@Component({
  selector: 'gx-paper-upload-list',
  imports: [PageHeader, DataTable, Cell, SearchField, RecordStatus, Can, DatePipe, RouterLink, MatButtonModule, MatIcon, MatFormFieldModule, MatSelectModule],
  template: `
    <gx-page-header heading="Question paper uploads" description="Upload a question paper. GradeX reads its details on this server, and a person checks every value before anything is saved." />
    <div class="gx-stack">
      <section *gxCan="P.papersManage" class="gx-card gx-card-pad">
        @if (paperId() && target.value(); as t) {
          <p class="gx-alert info"><mat-icon>link</mat-icon><span>This upload will be the original of <strong>{{ t.title }}</strong> ({{ t.examinationCode }}).
            <a [routerLink]="['/papers', t.id]">Back to the paper</a></span></p>
        }
        <div class="drop" [class.over]="dragging()" (dragover)="$event.preventDefault(); dragging.set(true)" (dragleave)="dragging.set(false)" (drop)="dropped($event)">
          <mat-icon aria-hidden="true">upload_file</mat-icon>
          <p><strong>Drag the question paper here</strong><br><span class="gx-muted">PDF, JPG or PNG, up to 20 MB and 30 pages. Scans should be at least 300 dpi.</span></p>
          <input #picker type="file" accept=".pdf,.jpg,.jpeg,.png,application/pdf,image/jpeg,image/png" hidden (change)="picked(picker)">
          <button mat-stroked-button type="button" (click)="picker.click()"><mat-icon>folder_open</mat-icon>Choose file</button>
        </div>
        @if (problem(); as message) { <p class="gx-alert error" role="alert">{{ message }}</p> }
        @if (file(); as f) {
          <div class="chosen">
            <div class="preview">
              @if (previewUrl(); as url) {
                @if (isPdf()) { <iframe [src]="url" title="Preview of the chosen PDF"></iframe> }
                @else { <img [src]="url" alt="Preview of the chosen image"> }
              }
            </div>
            <div class="facts">
              <dl class="gx-facts">
                <div><dt>File name</dt><dd class="name">{{ f.name }}</dd></div>
                <div><dt>Size</dt><dd>{{ size(f.size) }}</dd></div>
                <div><dt>Format</dt><dd>{{ format(f) }}</dd></div>
                <div><dt>Pages</dt><dd>{{ isPdf() ? 'Counted when uploaded' : '1' }}</dd></div>
              </dl>
              <p class="gx-muted gx-small">The file is stored encrypted. Its text is read on this server; nothing is sent to an outside service.</p>
              <div class="gx-row">
                <button mat-flat-button type="button" [disabled]="busy()" (click)="upload(f)"><mat-icon>document_scanner</mat-icon>{{ busy() ? 'Uploading…' : 'Upload and read' }}</button>
                <button mat-button type="button" [disabled]="busy()" (click)="clear()">Choose another file</button>
              </div>
            </div>
          </div>
        }
      </section>

      <section class="gx-card">
        <div class="gx-card-head"><h2>Uploaded papers</h2></div>
        <div class="gx-filters">
          <gx-search class="grow" label="Search file name or subject" [value]="list.query()['search']" (search)="list.update({ search: $event })" />
          <mat-form-field subscriptSizing="dynamic"><mat-label>Status</mat-label>
            <mat-select [value]="list.query()['status'] ?? ''" (valueChange)="list.update({ status: $event })">
              <mat-option value="">Any status</mat-option>
              @for (s of statuses; track s[0]) { <mat-option [value]="s[0]">{{ s[1] }}</mat-option> }
            </mat-select></mat-form-field>
          @if (list.filtered()) { <button mat-button type="button" (click)="list.clear()">Clear filters</button> }
        </div>
        <gx-data-table label="Uploaded question papers" [list]="list" [columns]="columns" emptyText="No question papers uploaded yet" [clickable]="true" (rowClick)="open($event)">
          <ng-template gxCell="fileName" let-u><a class="name" [routerLink]="['/paper-uploads', u.id]" (click)="$event.stopPropagation()">{{ u.fileName }}</a>
            <div class="gx-muted gx-small">{{ size(u.sizeBytes) }} · {{ u.pageCount }} {{ u.pageCount === 1 ? 'page' : 'pages' }}</div></ng-template>
          <ng-template gxCell="subject" let-u>@if (u.subject) { {{ u.subject }}@if (u.paperType) {, paper {{ u.paperType }}} } @else { <span class="gx-muted">Not read yet</span> }</ng-template>
          <ng-template gxCell="createdAt" let-u><span class="gx-nowrap">{{ u.createdAt | date: 'd MMM y, h:mm a' }}</span><div class="gx-muted gx-small">{{ u.uploadedBy }}</div></ng-template>
          <ng-template gxCell="status" let-u><gx-record-status [status]="u.status" /></ng-template>
        </gx-data-table>
      </section>
    </div>
  `,
  styles: `
    .drop { display: flex; flex-wrap: wrap; align-items: center; gap: 16px; padding: 22px; border: 2px dashed var(--gx-drop-border); border-radius: var(--gx-radius); background: var(--gx-bg); }
    .drop.over { border-color: var(--gx-accent); background: var(--gx-drop-active); }
    .drop p { flex: 1 1 260px; margin: 0; } .drop > mat-icon { font-size: 36px; width: 36px; height: 36px; color: var(--gx-accent); }
    .gx-alert { margin: 0 0 16px; } .drop + .gx-alert { margin: 16px 0 0; }
    .chosen { display: grid; grid-template-columns: minmax(0, 320px) minmax(0, 1fr); gap: 20px; margin-top: 20px; }
    .preview { border: 1px solid var(--gx-line); border-radius: 8px; overflow: hidden; background: var(--gx-preview-bg); height: 400px; }
    .preview img { width: 100%; height: 100%; object-fit: contain; } .preview iframe { width: 100%; height: 100%; border: 0; }
    .facts { display: grid; align-content: start; gap: 14px; }
    .name { overflow-wrap: anywhere; }
    @media (max-width: 720px) { .chosen { grid-template-columns: 1fr; } .preview { height: 300px; } }
  `,
})
export class PaperUploadList {
  private readonly api = inject(PaperUploadsApi);
  private readonly papers = inject(PapersApi);
  private readonly router = inject(Router);
  private readonly notify = inject(NotificationService);
  private readonly sanitizer = inject(DomSanitizer);
  /** Set by "Upload original" on a paper. */
  readonly paperId = input(undefined, { transform: (v: unknown) => v ? numberAttribute(v) : undefined });

  protected readonly P = Permissions;
  protected readonly size = fileSize;
  protected readonly statuses = Object.entries(UPLOAD_STATUSES) as [PaperUploadStatus, string][];
  protected readonly file = signal<File | null>(null);
  protected readonly problem = signal<string | null>(null);
  protected readonly busy = signal(false);
  protected readonly dragging = signal(false);
  private readonly objectUrl = signal<string | null>(null);
  protected readonly previewUrl = computed<SafeResourceUrl | null>(() => {
    const url = this.objectUrl();
    return url ? this.sanitizer.bypassSecurityTrustResourceUrl(url) : null; // a blob URL made here from the user's own file
  });
  protected readonly isPdf = computed(() => { const f = this.file(); return !!f && (f.type === 'application/pdf' || /\.pdf$/i.test(f.name)); });
  protected readonly target = rxResource({ params: () => this.paperId(), stream: ({ params }) => params ? this.papers.get(params) : of(null) });
  protected readonly list = new PagedList<PaperUploadListItem>(q => this.api.list(q));
  protected readonly columns: Column[] = [
    { key: 'fileName', label: 'File' }, { key: 'subject', label: 'Subject' }, { key: 'createdAt', label: 'Uploaded' }, { key: 'status', label: 'Status' },
  ];

  constructor() { inject(DestroyRef).onDestroy(() => this.release()); }

  protected format(f: File): string { return ACCEPTED.get(f.type) ?? f.name.split('.').pop()?.toUpperCase() ?? ''; }

  protected picked(input: HTMLInputElement): void {
    const file = input.files?.[0];
    input.value = '';
    if (file) this.choose(file);
  }
  protected dropped(event: DragEvent): void {
    event.preventDefault();
    this.dragging.set(false);
    const file = event.dataTransfer?.files[0];
    if (file) this.choose(file);
  }
  private choose(file: File): void {
    this.clear();
    const problem = uploadProblem(file);
    if (problem) return this.problem.set(problem);
    this.file.set(file);
    this.objectUrl.set(URL.createObjectURL(file));
  }
  protected clear(): void { this.release(); this.file.set(null); this.problem.set(null); }

  protected upload(file: File): void {
    this.busy.set(true);
    this.problem.set(null);
    this.api.upload(file, this.paperId() ?? null).pipe(finalize(() => this.busy.set(false))).subscribe({
      next: ({ id }) => { this.notify.success('Uploaded. GradeX is reading the paper.'); void this.router.navigate(['/paper-uploads', id]); },
      error: (e: unknown) => this.problem.set(ApiError.from(e).message),
    });
  }

  protected open(u: PaperUploadListItem): void { void this.router.navigate(['/paper-uploads', u.id]); }

  private release(): void {
    const url = this.objectUrl();
    if (url) URL.revokeObjectURL(url);
    this.objectUrl.set(null);
  }
}
