import { DecimalPipe, PercentPipe } from '@angular/common';
import { Component, computed, effect, inject, input, output, signal } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatCheckbox } from '@angular/material/checkbox';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIcon } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatProgressBar } from '@angular/material/progress-bar';
import { of } from 'rxjs';
import { CheckingPaper, CheckingQuestion, Submission } from '../../core/api/checking.models';
import { CheckingApi } from '../../core/api/checking.services';
import { ApiError } from '../../core/http/api-error';
import { NotificationService } from '../../core/ui/notification.service';
import { StatusChip } from '../../shared/status-chip';
import { fileSize } from '../paper-uploads/paper-upload-list';
import { PaperStatusChip } from './checking-ui';

export const MAXIMUM_PAPER_BYTES = 20 * 1024 * 1024;
export const RELIABLE = 0.85;

/** Checks the browser can make before sending; the server checks the content again. */
export function paperProblem(file: File): string | null {
  if (!/\.(pdf|jpe?g|png)$/i.test(file.name) && !['application/pdf', 'image/jpeg', 'image/png'].includes(file.type)) return 'Choose a PDF, JPG or PNG file of the question paper.';
  if (file.size === 0) return 'This file is empty.';
  if (file.size > MAXIMUM_PAPER_BYTES) return `This file is ${fileSize(file.size)}. A question paper may be at most 20 MB.`;
  return null;
}

interface Row { question: CheckingQuestion; text: string; marks: number; checked: boolean; }

/** Step 2: the question paper of the subject, read on the server and used only as the reference for checking. */
@Component({
  selector: 'gx-checking-paper-step',
  imports: [PaperStatusChip, StatusChip, DecimalPipe, PercentPipe, MatButtonModule, MatCheckbox, MatFormFieldModule, MatIcon, MatInputModule, MatProgressBar],
  template: `
    <p class="gx-muted intro">The question paper of <strong>{{ book().subjectCode }}</strong> is the reference the answers are checked against. Upload it once:
      every answer book of this subject and examination uses it. No examination form and no typing of questions: GradeX reads them on its own server.</p>

    @if (paper.value(); as p) {
      <div class="head">
        <h3>{{ p.number }} <span class="gx-muted gx-small">version {{ p.version }} · {{ p.fileName }}</span></h3>
        <gx-paper-status [status]="p.status" />
        <span class="grow"></span>
        <button mat-button type="button" (click)="open(p)"><mat-icon>open_in_new</mat-icon>Open the paper</button>
      </div>
      @switch (p.status) {
        @case ('reading') {
          <div role="status" aria-live="polite"><mat-progress-bar mode="indeterminate" /><p>Reading the questions… This can take a minute or two.</p></div>
        }
        @case ('failed') { <p class="gx-alert error" role="alert"><mat-icon aria-hidden="true">error</mat-icon>{{ p.readError }} Upload the paper again.</p> }
        @case ('review') {
          <p class="gx-small">Check each question against the paper. Correct the text or the marks where they were misread, and tick the ones read with less than 85% confidence.</p>
          @if (p.instructions) { <p class="gx-small"><strong>Instructions read:</strong> {{ p.instructions }}</p> }
          <ol class="questions">
            @for (r of rows(); track r.question.id) {
              <li class="q" [class.unclear]="unclear(r)">
                <div class="q-head"><strong>{{ r.question.part }} · Question {{ r.question.number }}</strong>
                  @if (r.question.partAttemptCount) { <span class="gx-muted gx-small">attempt any {{ r.question.partAttemptCount }}</span> }
                  <span class="grow"></span>
                  <gx-status [tone]="r.question.confidence >= reliable ? 'good' : 'warn'">Read {{ r.question.confidence | percent }}</gx-status></div>
                <div class="q-body">
                  <mat-form-field class="text" subscriptSizing="dynamic"><mat-label>Question text</mat-label>
                    <textarea matInput rows="3" maxlength="4000" [value]="r.text" (input)="edit(r, 'text', $any($event.target).value)"></textarea></mat-form-field>
                  <mat-form-field class="marks" subscriptSizing="dynamic"><mat-label>Marks</mat-label>
                    <input matInput type="number" min="0.5" max="1000" step="0.5" [value]="r.marks" (input)="edit(r, 'marks', $any($event.target).value)"></mat-form-field>
                </div>
                @if (r.question.reviewReason) { <p class="gx-small gx-muted">{{ r.question.reviewReason }}</p> }
                @if (unclear(r)) { <mat-checkbox [checked]="r.checked" (change)="r.checked = $event.checked; touched.update(n => n + 1)">I checked this question against the paper</mat-checkbox> }
              </li>
            }
          </ol>
          @if (problem(); as message) { <p class="gx-alert error" role="alert"><mat-icon aria-hidden="true">error</mat-icon>{{ message }}</p> }
          <div class="gx-row actions">
            <span class="gx-small">{{ rows().length }} questions · {{ total() | number: '1.0-2' }} marks
              @if (toCheck()) { · <strong>{{ toCheck() }} still to check</strong> }</span>
            <span class="grow"></span>
            @if (p.canChange) { <button mat-flat-button type="button" [disabled]="busy()" (click)="confirm(p)"><mat-icon>task_alt</mat-icon>{{ busy() ? 'Confirming…' : 'Confirm question paper' }}</button> }
          </div>
        }
        @case ('ready') {
          <p class="gx-alert good"><mat-icon aria-hidden="true">check_circle</mat-icon>
            <span>Confirmed and locked: {{ p.questions.length }} questions, {{ p.totalMarks | number: '1.0-2' }} marks@if (p.readyBy) {, by {{ p.readyBy }}}. Only the question text and marks are given to the AI.</span></p>
          <ol class="summary gx-small">
            @for (q of p.questions; track q.id) { <li><strong>{{ q.number }}</strong> ({{ q.marks | number: '1.0-2' }} marks) {{ q.text }}</li> }
          </ol>
        }
      }
    } @else if (!paperId()) {
      <p class="gx-alert neutral"><mat-icon aria-hidden="true">info</mat-icon><span>No question paper of {{ book().subjectCode }} has been uploaded yet.</span></p>
    }

    @if (book().canEdit && (!paper.value() || ['ready', 'failed'].includes(paper.value()!.status))) {
      @if (paper.value()?.status === 'ready' && !replacing()) {
        <button mat-stroked-button type="button" (click)="replacing.set(true)"><mat-icon>sync</mat-icon>Replace the question paper</button>
      } @else {
        <section class="upload">
          <h3>{{ paper.value() ? 'Upload a new question paper' : 'Upload the question paper' }}</h3>
          @if (paper.value()?.status === 'ready') { <p class="gx-small gx-muted">The new paper takes the place of {{ paper.value()!.number }} once you confirm it. Answer books already sent keep the paper they were checked against.</p> }
          <input #picker type="file" accept=".pdf,.jpg,.jpeg,.png,application/pdf,image/jpeg,image/png" [disabled]="busy()" (change)="upload(picker)">
          <p class="gx-small gx-muted">PDF, JPG or PNG, at most 20 MB.</p>
          @if (uploadProblem(); as message) { <p class="gx-alert error" role="alert"><mat-icon aria-hidden="true">error</mat-icon>{{ message }}</p> }
          @if (replacing()) { <button mat-button type="button" (click)="replacing.set(false)">Keep the current paper</button> }
        </section>
      }
    }
  `,
  styles: `
    .intro { margin: 8px 0 14px; }
    .head { display: flex; align-items: center; gap: 10px; flex-wrap: wrap; } h3 { margin: 0; font-size: 16px; }
    .grow { flex: 1; }
    .questions { list-style: none; padding: 0; margin: 12px 0; display: grid; gap: 10px; }
    .q { border: 1px solid var(--gx-line); border-radius: var(--gx-radius); padding: 10px 12px; }
    .q.unclear { border-color: var(--gx-warning-border); background: var(--gx-warning-bg); }
    .q-head { display: flex; align-items: center; gap: 8px; margin-bottom: 8px; }
    .q-body { display: grid; grid-template-columns: 1fr 120px; gap: 10px; }
    @media (max-width: 700px) { .q-body { grid-template-columns: 1fr; } }
    .summary { line-height: 1.6; padding-left: 20px; max-height: 320px; overflow: auto; }
    .upload { margin-top: 16px; padding: 14px; border: 2px dashed var(--gx-line); border-radius: var(--gx-radius); background: var(--gx-bg); }
    .upload h3 { margin-bottom: 8px; }
    .actions { margin-top: 10px; }
  `,
})
export class CheckingPaperStep {
  private readonly api = inject(CheckingApi);
  private readonly notify = inject(NotificationService);
  readonly book = input.required<Submission>();
  /** The paper changed: the parent loads the answer book again. */
  readonly changed = output<void>();

  protected readonly reliable = RELIABLE;
  protected readonly paperId = computed(() => this.book().questionPaper?.id);
  /** Follows the answer book, which the parent loads again while the paper is read. */
  protected readonly paper = rxResource({
    params: () => ({ id: this.paperId(), status: this.book().questionPaper?.status }),
    stream: ({ params }) => params.id ? this.api.paper(params.id) : of(null as CheckingPaper | null),
  });
  protected readonly rows = signal<Row[]>([]);
  protected readonly touched = signal(0);
  protected readonly busy = signal(false);
  protected readonly replacing = signal(false);
  protected readonly problem = signal<string | null>(null);
  protected readonly uploadProblem = signal<string | null>(null);
  protected readonly total = computed(() => { this.touched(); return this.rows().reduce((sum, r) => sum + (Number(r.marks) || 0), 0); });
  protected readonly toCheck = computed(() => { this.touched(); return this.rows().filter(r => this.unclear(r) && !r.checked).length; });

  constructor() {
    effect(() => {
      const p = this.paper.value();
      this.rows.set(p ? p.questions.map(q => ({ question: q, text: q.text, marks: q.marks, checked: q.checked })) : []);
    });
  }

  /** Read with less than 85% confidence and kept as read: a person must tick it. */
  protected unclear(r: Row): boolean { return r.question.confidence < RELIABLE && r.text.trim() === r.question.text && Number(r.marks) === r.question.marks; }
  protected edit(r: Row, key: 'text' | 'marks', value: string): void {
    if (key === 'text') r.text = value; else r.marks = Number(value);
    this.touched.update(n => n + 1);
  }

  protected upload(picker: HTMLInputElement): void {
    const file = picker.files?.[0];
    picker.value = '';
    if (!file) return;
    const problem = paperProblem(file);
    this.uploadProblem.set(problem);
    if (problem) return;
    const b = this.book();
    this.busy.set(true);
    this.api.uploadPaper(b.subjectCode, b.examinationName, file, !!this.paper.value()).subscribe({
      next: () => { this.busy.set(false); this.replacing.set(false); this.notify.success('Question paper uploaded. GradeX is reading the questions.'); this.changed.emit(); },
      error: (e: unknown) => { this.busy.set(false); this.uploadProblem.set(ApiError.from(e).message); },
    });
  }

  protected confirm(p: CheckingPaper): void {
    this.problem.set(null);
    const rows = this.rows();
    if (rows.some(r => !r.text.trim() || !(Number(r.marks) > 0))) { this.problem.set('Every question needs its text and marks.'); return; }
    if (this.toCheck()) { this.problem.set(`Tick the ${this.toCheck()} unclear ${this.toCheck() === 1 ? 'question' : 'questions'} after checking against the paper, or correct them.`); return; }
    this.busy.set(true);
    this.api.confirmPaper(p.id, { questions: rows.map(r => ({ id: r.question.id, text: r.text.trim(), marks: Number(r.marks), checked: r.checked })), instructions: null, rowVersion: p.rowVersion })
      .subscribe({
        next: () => { this.busy.set(false); this.notify.success(`${p.number} is the question paper of ${p.subjectCode}.`); this.changed.emit(); },
        error: (e: unknown) => { this.busy.set(false); const error = ApiError.from(e); this.problem.set(Object.values(error.fields).flat().join(' ') || error.message); },
      });
  }

  protected open(p: CheckingPaper): void {
    this.api.paperFile(p.id).subscribe({
      next: blob => { const url = URL.createObjectURL(blob); window.open(url, '_blank', 'noopener'); setTimeout(() => URL.revokeObjectURL(url), 60_000); },
      error: (e: unknown) => this.notify.error(ApiError.from(e).message),
    });
  }
}
