import { DatePipe, NgTemplateOutlet, PercentPipe } from '@angular/common';
import { Component, DestroyRef, OnDestroy, computed, effect, inject, input, numberAttribute, signal, untracked } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { FormControl, FormGroup, ReactiveFormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatCheckbox } from '@angular/material/checkbox';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIcon } from '@angular/material/icon';
import { MatInput } from '@angular/material/input';
import { MatProgressSpinner } from '@angular/material/progress-spinner';
import { Router, RouterLink } from '@angular/router';
import { Observable, finalize, map, of, switchMap } from 'rxjs';
import { FieldInput, PaperField, PaperUpload, PaperUploadField } from '../../core/api/academic.models';
import { PaperUploadsApi } from '../../core/api/academic.services';
import { AuthService } from '../../core/auth/auth.service';
import { Permissions } from '../../core/auth/permissions';
import { ApiError } from '../../core/http/api-error';
import { NotificationService } from '../../core/ui/notification.service';
import { BreadcrumbService } from '../../layout/breadcrumbs';
import { DialogService } from '../../shared/dialogs';
import { PageHeader } from '../../shared/page-header';
import { PageViewer } from '../../shared/page-viewer';
import { StateMessage } from '../../shared/state-message';
import { StatusChip } from '../../shared/status-chip';
import { fileSize } from './paper-upload-list';

interface FieldInfo { label: string; type?: 'date' | 'time' | 'number' | 'textarea'; hint?: string; wide?: boolean; }

/** The order and wording of the auto-filled form. */
export const PAPER_FIELDS: [PaperField, FieldInfo][] = [
  ['examinationName', { label: 'Examination name', wide: true, hint: 'For example: DAE 1st Annual Examination 2026.' }],
  ['session', { label: 'Session', hint: 'Enter it yourself, for example: 2026-2027.' }],
  ['examDate', { label: 'Examination date', type: 'date' }],
  ['startTime', { label: 'Start time', type: 'time' }],
  ['programme', { label: 'Programme or level', hint: 'For example: DAE.' }],
  ['board', { label: 'Board or region' }],
  ['technology', { label: 'Technology or trade', hint: 'Enter it as on the paper, for example: Information Technology.' }],
  ['subjectName', { label: 'Subject name' }],
  ['subjectCode', { label: 'Subject code', hint: 'Enter it as on the paper, for example: CIT-214.' }],
  ['paperType', { label: 'Paper', hint: 'A, B or another official type.' }],
  ['duration', { label: 'Duration in minutes', type: 'number' }],
  ['totalMarks', { label: 'Total marks', type: 'number' }],
  ['passingMarks', { label: 'Passing marks', type: 'number', hint: 'Only for a new subject: they are not printed on the paper.' }],
  ['centres', { label: 'Candidate scope or centres', wide: true, hint: 'Enter “All centres”, or the centre names separated by semicolons.' }],
  ['instructions', { label: 'Instructions on the paper', type: 'textarea', wide: true }],
];
const LABELS = new Map(PAPER_FIELDS.map(([field, info]) => [field, info.label]));
const POLL_MS = 3000;

/** Screens 3 to 5: reading progress, the auto-filled form, and checking it against the original before it is saved. */
@Component({
  selector: 'gx-paper-upload-review',
  imports: [PageHeader, StateMessage, StatusChip, PageViewer, NgTemplateOutlet, ReactiveFormsModule, DatePipe, PercentPipe, RouterLink,
    MatButtonModule, MatIcon, MatFormFieldModule, MatInput, MatCheckbox, MatProgressSpinner],
  template: `
    @if (errorText(); as message) {
      <div class="gx-card"><gx-state icon="document_scanner" heading="This upload could not be opened" [message]="message" [retryable]="true" (retry)="upload.reload()" /></div>
    } @else if (current(); as u) {
      <gx-page-header [heading]="u.fileName" [description]="size(u.sizeBytes) + ' · ' + u.pageCount + (u.pageCount === 1 ? ' page' : ' pages') + ' · uploaded ' + (u.createdAt | date: 'd MMM y, h:mm a') + (u.uploadedBy ? ' by ' + u.uploadedBy : '')">
        <button mat-stroked-button type="button" (click)="openOriginal(u)"><mat-icon>open_in_new</mat-icon>Preview original</button>
        <button mat-stroked-button type="button" [attr.aria-expanded]="showHistory()" (click)="showHistory.set(!showHistory())"><mat-icon>history</mat-icon>{{ showHistory() ? 'Hide' : 'View' }} extraction history</button>
        @if (editable(u)) {
          <button mat-stroked-button type="button" [disabled]="busy()" (click)="readAgain(u)"><mat-icon>refresh</mat-icon>Read again</button>
          <button mat-button type="button" [disabled]="busy()" (click)="discard(u)"><mat-icon>delete</mat-icon>Discard</button>
        }
      </gx-page-header>

      <div class="gx-stack">
        @if (showHistory()) {
          <section class="gx-card" aria-label="Extraction history">
            <div class="gx-card-head"><h2>Extraction history</h2></div>
            @if (history.value(); as h) {
              <div class="gx-scroll"><table class="gx-table">
                <caption class="gx-small gx-muted">Readings of the file</caption>
                <thead><tr><th>Requested</th><th>Engine</th><th>Result</th><th class="end">Mean confidence</th></tr></thead>
                <tbody>@for (r of h.runs; track r.id) {
                  <tr><td class="gx-nowrap">{{ r.requestedAt | date: 'd MMM y, h:mm:ss a' }}<div class="gx-muted gx-small">{{ r.requestedBy ?? 'GradeX' }}</div></td><td>{{ r.engine ?? '–' }}</td>
                    <td>{{ runLabel(r.status) }}@if (r.error) { <div class="gx-small bad">{{ r.error }}</div> }</td>
                    <td class="end">{{ r.meanConfidence === null ? '–' : (r.meanConfidence | percent) }}</td></tr>
                }</tbody>
              </table></div>
              <div class="gx-scroll"><table class="gx-table">
                <caption class="gx-small gx-muted">Every value read, edited or confirmed</caption>
                <thead><tr><th>When</th><th>Field</th><th>Change</th><th>From</th><th>To</th></tr></thead>
                <tbody>@for (c of h.changes; track c.id) {
                  <tr><td class="gx-nowrap">{{ c.occurredAt | date: 'd MMM y, h:mm:ss a' }}<div class="gx-muted gx-small">{{ c.userName ?? 'GradeX reader' }}</div></td><td>{{ label(c.field) }}</td>
                    <td>{{ changeLabel(c.type) }}@if (c.confidence !== null) { <div class="gx-muted gx-small">{{ c.confidence | percent }} sure</div> }</td>
                    <td class="value">{{ c.oldValue ?? '–' }}</td><td class="value">{{ c.newValue ?? '–' }}</td></tr>
                } @empty { <tr><td colspan="5" class="gx-muted">Nothing recorded yet.</td></tr> }</tbody>
              </table></div>
            } @else if (history.error()) { <gx-state icon="cloud_off" heading="The history could not be loaded" [retryable]="true" (retry)="history.reload()" /> }
            @else { <gx-state icon="hourglass_empty" heading="Loading…" /> }
          </section>
        }

        @switch (u.status) {
          @case ('verified') {
            <section class="gx-card gx-card-pad done">
              <p class="gx-alert info"><mat-icon>check_circle</mat-icon><span>Checked by {{ u.verifiedBy }} on {{ u.verifiedAt | date: 'd MMM y, h:mm a' }}. The examination details are saved and this file is the original of the paper.</span></p>
              <div class="gx-row">
                @if (u.paperId) { <a mat-flat-button [routerLink]="['/papers', u.paperId]"><mat-icon>quiz</mat-icon>Open the paper and its questions</a> }
                @if (u.examinationId) { <a mat-stroked-button [routerLink]="['/examinations', u.examinationId]"><mat-icon>event_note</mat-icon>Open the examination</a> }
              </div>
            </section>
          }
          @case ('discarded') { <p class="gx-alert"><mat-icon>delete</mat-icon>This upload was discarded and its file deleted. The record is kept for the history.</p> }
          @case ('queued') { <ng-container [ngTemplateOutlet]="progress" /> }
          @case ('processing') { <ng-container [ngTemplateOutlet]="progress" /> }
        }
        @if (u.status === 'failed') {
          <div class="gx-alert error" role="alert"><mat-icon>error</mat-icon><div><strong>The paper could not be read.</strong><p>{{ u.error }}</p>
            <p class="gx-small">Read it again, upload a clearer scan, or type the details below while looking at the original.</p></div></div>
        }

        <div class="split" [class.single]="!u.pageCount">
          <div class="gx-stack">
            @if (u.status === 'needsReview' || u.status === 'failed' || u.status === 'verified') {
              <section class="gx-card">
                <div class="gx-card-head">
                  <div><h2>Examination details</h2>
                    <p class="gx-muted gx-small">@if (editable(u)) { {{ toReview() }} } @else { As saved. }</p></div>
                </div>
                <form class="fields" [formGroup]="form" (ngSubmit)="save(u)">
                  @for (f of fields; track f[0]) {
                    @let field = byField().get(f[0]);
                    @if (f[0] !== 'passingMarks' || field?.issue || form.controls.passingMarks.value) {
                    <div class="field" [class.wide]="f[1].wide" [class.flag]="field?.needsReview || field?.issue">
                      <mat-form-field subscriptSizing="dynamic">
                        <mat-label>{{ f[1].label }}{{ field?.isOptional ? ' (optional)' : '' }}</mat-label>
                        @switch (f[1].type) {
                          @case ('textarea') { <textarea matInput [formControlName]="f[0]" rows="3" maxlength="4000"></textarea> }
                          @case ('date') { <input matInput type="date" [formControlName]="f[0]"> }
                          @case ('time') { <input matInput type="time" [formControlName]="f[0]"> }
                          @case ('number') { <input matInput type="number" step="any" min="0" [formControlName]="f[0]"> }
                          @default { <input matInput [formControlName]="f[0]" maxlength="500" autocomplete="off"> }
                        }
                        @if (f[1].hint && editable(u)) { <mat-hint>{{ f[1].hint }}</mat-hint> }
                      </mat-form-field>
                      <div class="meta gx-small">
                        @if (field?.issue && editable(u)) { <span class="issue"><mat-icon>error</mat-icon>{{ field?.issue }}</span> }
                        @if (field?.note && editable(u)) { <span class="note"><mat-icon>add_circle</mat-icon>{{ field?.note }}</span> }
                        @if (field?.confidence != null) {
                          <gx-status [tone]="field!.confidence! >= reliable ? 'good' : 'warn'">{{ field!.confidence! >= reliable ? 'High' : 'Low' }} confidence, {{ field!.confidence | percent }}</gx-status>
                        } @else if (field?.extractedValue == null && editable(u)) {
                          <gx-status tone="neutral">{{ field?.value ? (field?.enteredByPerson && field?.isConfirmed ? 'Entered by a person' : 'Suggested from GradeX records') : (field?.enteredByPerson ? 'Enter it from the paper' : 'Not found on the paper') }}</gx-status>
                        }
                        @if (field?.needsReview && editable(u)) { <gx-status tone="warn">Needs review</gx-status> }
                        @if (field?.isConfirmed) { <gx-status tone="good">Checked by a person</gx-status> }
                        @if (field?.extractedValue != null && field?.extractedValue !== field?.value) { <span class="gx-muted">Read from the paper as “{{ field?.extractedValue }}”</span> }
                        @if (field?.evidence) {
                          <button type="button" class="gx-link evidence" (click)="page.set(field!.page ?? 1)" [attr.aria-label]="'Show page ' + (field?.page ?? 1) + ' where ' + f[1].label + ' was found'">
                            Page {{ field?.page ?? 1 }}: “{{ field?.evidence }}”</button>
                        }
                        @if (editable(u) && field && (field.needsReview || field.isConfirmed) && form.controls[f[0]].value) {
                          <mat-checkbox [checked]="confirmed().has(f[0])" (change)="toggle(f[0], $event.checked)">I compared this with the original</mat-checkbox>
                        }
                      </div>
                    </div>
                    }
                  }
                  @if (editable(u)) {
                    <div class="wide outcome">
                      @if (formError(); as message) { <p class="gx-alert error" role="alert">{{ message }}</p> }
                      @if (u.outcome) { <p class="gx-alert info"><mat-icon>info</mat-icon>{{ u.outcome }}</p> }
                      <div class="gx-row">
                        <button mat-stroked-button type="submit" [disabled]="busy()"><mat-icon>save</mat-icon>Save draft</button>
                        @if (canVerify) {
                          <button mat-flat-button type="button" [disabled]="busy()" (click)="verify(u)"><mat-icon>task_alt</mat-icon>Save examination and continue</button>
                        }
                      </div>
                      <p class="gx-muted gx-small">Saving creates or updates the examination, adds the subject, and attaches this file to a draft paper version.
                        You then check its questions and submit the paper for approval; another person approves it.</p>
                    </div>
                  }
                </form>
              </section>
            }
          </div>
          @if (u.pageCount && u.status !== 'discarded') {
            <aside class="original" aria-label="Original question paper">
              <gx-page-viewer [uploadId]="u.id" [pageCount]="u.pageCount" [(page)]="page" />
            </aside>
          }
        </div>
      </div>

      <ng-template #progress>
        <section class="gx-card gx-card-pad" aria-live="polite">
          <h2>Reading the paper</h2>
          <ol class="steps">
            <li class="done"><mat-icon>check_circle</mat-icon>Uploaded and checked: {{ u.pageCount }} {{ u.pageCount === 1 ? 'page' : 'pages' }}, stored encrypted</li>
            <li [class.done]="u.status === 'processing'" [class.now]="u.status === 'queued'">
              @if (u.status === 'queued') { <mat-spinner diameter="18" /> } @else { <mat-icon>check_circle</mat-icon> }Waiting for the reader</li>
            <li [class.now]="u.status === 'processing'">@if (u.status === 'processing') { <mat-spinner diameter="18" /> } @else { <mat-icon>radio_button_unchecked</mat-icon> }
              Recognizing text and filling in the details</li>
            <li><mat-icon>radio_button_unchecked</mat-icon>Ready for you to check</li>
          </ol>
          <p class="gx-muted gx-small">Scanned pages take a few seconds each. This page updates by itself.</p>
        </section>
      </ng-template>
    } @else { <div class="gx-card"><gx-state icon="hourglass_empty" heading="Loading…" /></div> }
  `,
  styles: `
    .split { display: grid; grid-template-columns: minmax(0, 1.1fr) minmax(0, 1fr); gap: 20px; align-items: start; }
    .split.single { grid-template-columns: 1fr; }
    .original { position: sticky; top: 76px; display: flex; flex-direction: column; }
    .fields { display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); gap: 14px 16px; padding: 4px 20px 20px; }
    .field { display: grid; gap: 6px; align-content: start; padding: 8px; margin: -8px; border-radius: 8px; }
    .field.flag { background: var(--gx-warning-bg); }
    .wide { grid-column: 1 / -1; }
    .meta { display: flex; flex-wrap: wrap; gap: 6px 10px; align-items: center; }
    .issue { display: flex; align-items: center; gap: 4px; color: var(--gx-status-bad-text); flex-basis: 100%; } .issue mat-icon { font-size: 17px; width: 17px; height: 17px; flex: none; }
    .note { display: flex; align-items: center; gap: 4px; color: var(--gx-primary); flex-basis: 100%; } .note mat-icon { font-size: 17px; width: 17px; height: 17px; flex: none; }
    .evidence { text-align: left; overflow-wrap: anywhere; font-size: inherit; }
    .outcome { display: grid; gap: 12px; border-top: 1px solid var(--gx-line); padding-top: 16px; } .outcome .gx-alert { margin: 0; }
    .steps { list-style: none; padding: 0; margin: 12px 0; display: grid; gap: 10px; }
    .steps li { display: flex; align-items: center; gap: 10px; color: var(--gx-muted); }
    .steps li.done { color: var(--gx-text); } .steps li.done mat-icon { color: var(--gx-accent); } .steps li.now { color: var(--gx-text); font-weight: 600; }
    .done .gx-alert { margin-bottom: 16px; }
    .value { overflow-wrap: anywhere; max-width: 280px; } .bad { color: var(--gx-status-bad-text); }
    caption { text-align: left; padding: 10px 20px 4px; }
    @media (max-width: 1100px) { .split { grid-template-columns: 1fr; } .original { position: static; order: -1; } }
    @media (max-width: 640px) { .fields { grid-template-columns: 1fr; } }
  `,
})
export class PaperUploadReview implements OnDestroy {
  private readonly api = inject(PaperUploadsApi);
  private readonly router = inject(Router);
  private readonly dialogs = inject(DialogService);
  private readonly notify = inject(NotificationService);
  private readonly breadcrumb = inject(BreadcrumbService);
  private readonly auth = inject(AuthService);
  readonly id = input.required({ transform: numberAttribute });

  protected readonly fields = PAPER_FIELDS;
  protected readonly reliable = 0.85;
  protected readonly size = fileSize;
  protected readonly canManage = this.auth.can(Permissions.papersManage);
  protected readonly canVerify = this.canManage && this.auth.can(Permissions.examinationsManage);
  protected readonly page = signal(1);
  protected readonly busy = signal(false);
  protected readonly formError = signal<string | null>(null);
  protected readonly showHistory = signal(false);
  protected readonly confirmed = signal(new Set<PaperField>());
  protected readonly form = new FormGroup(Object.fromEntries(PAPER_FIELDS.map(([f]) => [f, new FormControl<string | number | null>(null)])) as Record<PaperField, FormControl<string | number | null>>);

  protected readonly upload = rxResource({ params: () => this.id(), stream: ({ params }) => this.api.get(params) });
  /** Keeps the page on screen while it is read again in the background. */
  private readonly last = signal<PaperUpload | undefined>(undefined);
  protected readonly current = computed(() => this.upload.hasValue() ? this.upload.value() : this.last());
  protected readonly byField = computed(() => new Map((this.current()?.fields ?? []).map(f => [f.field, f])));
  protected readonly errorText = computed(() => this.upload.error() && !this.last() ? ApiError.from(this.upload.error()).message : null);
  protected readonly history = rxResource({
    params: () => this.showHistory() ? { id: this.id(), at: this.current()?.rowVersion } : undefined,
    stream: ({ params }) => this.api.history(params.id),
  });
  protected readonly toReview = computed(() => {
    const u = this.current();
    const flagged = u?.fields.filter(f => f.needsReview || f.issue).length ?? 0;
    if (u?.isComplete) return 'Every value is filled in and checked. Save the examination to continue.';
    return flagged === 1 ? '1 value needs your attention. It is highlighted.' : `${flagged} values need your attention. They are highlighted.`;
  });
  private timer?: ReturnType<typeof setTimeout>;

  constructor() {
    effect(() => {
      if (!this.upload.hasValue()) return;
      const u = this.upload.value();
      untracked(() => { this.last.set(u); this.fill(u); });
      clearTimeout(this.timer);
      if (u.status === 'queued' || u.status === 'processing') this.timer = setTimeout(() => this.upload.reload(), POLL_MS);
    });
    effect(() => this.breadcrumb.current.set(this.current()?.fileName ?? null));
    inject(DestroyRef).onDestroy(() => clearTimeout(this.timer));
  }
  ngOnDestroy(): void { this.breadcrumb.current.set(null); }

  protected editable(u: PaperUpload): boolean { return this.canManage && (u.status === 'needsReview' || u.status === 'failed'); }
  protected label(field: PaperField): string { return LABELS.get(field) ?? field; }
  protected runLabel(status: string): string { return ({ queued: 'Waiting', processing: 'Reading', completed: 'Read', failed: 'Failed' } as Record<string, string>)[status] ?? status; }
  protected changeLabel(type: string): string { return ({ extracted: 'Read from the paper', edited: 'Edited', confirmed: 'Checked' } as Record<string, string>)[type] ?? type; }
  protected toggle(field: PaperField, on: boolean): void {
    const next = new Set(this.confirmed());
    if (on) next.add(field); else next.delete(field);
    this.confirmed.set(next);
    this.form.markAsDirty();
  }

  /** Puts the saved values into the form, unless the user has unsaved changes. */
  private fill(u: PaperUpload): void {
    if (this.form.dirty) return;
    for (const [field] of PAPER_FIELDS) this.form.controls[field].setValue(this.byField().get(field)?.value ?? null, { emitEvent: false });
    this.confirmed.set(new Set(u.fields.filter(f => f.isConfirmed).map(f => f.field)));
    if (this.editable(u)) this.form.enable({ emitEvent: false }); else this.form.disable({ emitEvent: false });
  }

  private values(): FieldInput[] {
    return PAPER_FIELDS.map(([field]) => {
      const raw = this.form.controls[field].value;
      const value = raw === null || raw === undefined || String(raw).trim() === '' ? null : String(raw).trim();
      return { field, value, isConfirmed: this.confirmed().has(field) };
    });
  }

  /** Saves the form if it changed, then reads the upload again so the next step uses its new row version. */
  private persist(u: PaperUpload): Observable<PaperUpload> {
    if (!this.form.dirty) return of(u);
    return this.api.saveFields(u.id, this.values(), u.rowVersion).pipe(switchMap(() => { this.form.markAsPristine(); return this.api.get(u.id); }));
  }

  protected save(u: PaperUpload): void {
    if (!this.form.dirty) return this.notify.success('Nothing to save.');
    this.run(this.persist(u), () => this.notify.success('Draft saved.'));
  }

  protected verify(u: PaperUpload): void {
    this.formError.set(null);
    this.busy.set(true);
    this.persist(u).pipe(
      switchMap(saved => {
        this.upload.set(saved);
        if (!saved.isComplete) throw new ApiError(400, 'Some values still need attention. Correct or confirm the highlighted fields first.');
        return this.dialogs.confirm({ title: 'Save this examination?', message: saved.outcome ?? 'The examination and a draft paper will be saved.', confirm: 'Save and continue' })
          .pipe(switchMap(() => this.api.verify(saved.id, saved.rowVersion)));
      }),
      finalize(() => this.busy.set(false)),
    ).subscribe({
      next: r => { this.notify.success('Examination saved. Now check the questions of the paper.'); void this.router.navigate(['/papers', r.paperId]); },
      error: (e: unknown) => { this.formError.set(ApiError.from(e).message); this.upload.reload(); },
    });
  }

  protected readAgain(u: PaperUpload): void {
    this.run(this.dialogs.confirm({ title: 'Read the paper again?', message: 'Values you typed or checked are kept. The others are replaced by the new reading.', confirm: 'Read again' })
      .pipe(switchMap(() => this.api.readAgain(u.id)), map(() => undefined)), () => this.notify.success('The paper is being read again.'));
  }

  protected discard(u: PaperUpload): void {
    this.dialogs.confirm({ title: 'Discard this upload?', message: 'The file is deleted from storage. Its history is kept.', confirm: 'Discard', destructive: true })
      .pipe(switchMap(() => this.api.discard(u.id))).subscribe({ next: () => { this.notify.success('Upload discarded.'); void this.router.navigate(['/paper-uploads']); }, error: () => undefined });
  }

  protected openOriginal(u: PaperUpload): void {
    // Opened before the request so that pop-up blockers allow it.
    const tab = window.open('', '_blank');
    this.api.original(u.id).subscribe({
      next: blob => {
        const url = URL.createObjectURL(blob);
        if (tab) tab.location.href = url; else window.location.assign(url);
        setTimeout(() => URL.revokeObjectURL(url), 60_000);
      },
      error: () => tab?.close(),
    });
  }

  private run(action: Observable<unknown>, done: () => void): void {
    this.busy.set(true);
    this.formError.set(null);
    action.pipe(finalize(() => this.busy.set(false))).subscribe({
      next: () => { done(); this.upload.reload(); },
      error: (e: unknown) => { this.formError.set(ApiError.from(e).message); this.upload.reload(); },
    });
  }
}
