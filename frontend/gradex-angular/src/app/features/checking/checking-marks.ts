import { DatePipe, DecimalPipe, PercentPipe } from '@angular/common';
import { Component, OnDestroy, computed, effect, inject, input, numberAttribute, signal } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIcon } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatProgressBar } from '@angular/material/progress-bar';
import { RouterLink } from '@angular/router';
import { Observable } from 'rxjs';
import { MarkingQuestion, SubmissionMarking } from '../../core/api/checking.models';
import { CheckingApi } from '../../core/api/checking.services';
import { ApiError } from '../../core/http/api-error';
import { NotificationService } from '../../core/ui/notification.service';
import { BreadcrumbService } from '../../layout/breadcrumbs';
import { DialogService } from '../../shared/dialogs';
import { FormDialogs } from '../../shared/form-dialog';
import { PageHeader } from '../../shared/page-header';
import { StateMessage } from '../../shared/state-message';
import { StatusChip } from '../../shared/status-chip';
import { BlobImage, SubmissionStatusChip } from './checking-ui';

interface Entry { marks: string; reason: string; }

/** The checked total, with "attempt any N" of a part counting only its N highest marks, as on the server. */
export function checkedTotal(questions: { part: string; partAttemptCount: number | null; marks: number }[]): number {
  const parts = new Map<string, { attempt: number | null; marks: number[] }>();
  for (const q of questions) {
    const part = parts.get(q.part) ?? { attempt: null, marks: [] };
    part.attempt ??= q.partAttemptCount;
    part.marks.push(q.marks);
    parts.set(q.part, part);
  }
  let total = 0;
  for (const { attempt, marks } of parts.values())
    total += marks.sort((a, b) => b - a).slice(0, attempt && attempt < marks.length ? attempt : marks.length).reduce((s, m) => s + m, 0);
  return Math.round(total * 100) / 100;
}

/**
 * Checking the AI's marks question by question (Exam Admin), and approving them (Super Admin). The answer book is shown by its SUB
 * number only: never the roll number, the name or the front page.
 */
@Component({
  selector: 'gx-checking-marks',
  imports: [PageHeader, StateMessage, StatusChip, SubmissionStatusChip, BlobImage, RouterLink, DatePipe, DecimalPipe, PercentPipe,
    MatButtonModule, MatFormFieldModule, MatIcon, MatInputModule, MatProgressBar],
  template: `
    @if (sheet.isLoading() && !sheet.hasValue()) {
      <mat-progress-bar mode="indeterminate" aria-label="Loading the marks" />
    } @else if (errorText()) {
      <gx-state icon="error_outline" heading="The marks could not be loaded" [message]="errorText()" [retryable]="true" (retry)="sheet.reload()" />
    } @else if (sheet.value(); as s) {
      <gx-page-header [heading]="'Marks of ' + s.number" [description]="s.subjectCode + (s.subjectName ? ' ' + s.subjectName : '') + (s.paperNumber ? ' · question paper ' + s.paperNumber : '')">
        <gx-submission-status [status]="s.status" />
      </gx-page-header>

      <p class="gx-alert" role="note"><mat-icon aria-hidden="true">info</mat-icon><span>{{ s.basis }} The AI's marks are recommendations; the checked marks approved by a Super Admin are final.</span></p>
      @if (s.status === 'approved') {
        <p class="gx-alert good"><mat-icon aria-hidden="true">verified</mat-icon><span>Approved {{ s.approvedAt | date: 'd MMM y, h:mm a' }} by {{ s.approvedBy }}: <strong>{{ s.finalMarks | number: '1.0-2' }} of {{ s.maximumMarks | number: '1.0-2' }}</strong>. Final and locked.</span></p>
      }
      @if (s.approvalBlocker) { <p class="gx-alert neutral"><mat-icon aria-hidden="true">person_off</mat-icon>{{ s.approvalBlocker }}</p> }

      <div class="totals gx-card gx-card-pad">
        <div><span class="gx-muted gx-small">AI recommendation</span><strong>{{ s.aiTotal | number: '1.0-2' }} / {{ s.maximumMarks | number: '1.0-2' }}</strong></div>
        <div><span class="gx-muted gx-small">Checked</span><strong>{{ (s.canCheck ? draftTotal() : s.checkedTotal) ?? '–' }} / {{ s.maximumMarks | number: '1.0-2' }}</strong></div>
        @if (s.canCheck) { <div><span class="gx-muted gx-small">Still to check</span><strong>{{ unchecked() }}</strong></div> }
      </div>

      <div class="layout">
        <section class="questions" aria-label="Questions">
          @for (q of s.questions; track q.questionId) {
            <article class="gx-card q" [class.flag]="!!q.ai?.reviewReason">
              <header><strong>{{ q.part }} · Question {{ q.number }}</strong><span class="gx-muted gx-small">{{ q.maximumMarks | number: '1.0-2' }} marks
                @if (q.partAttemptCount) { · attempt any {{ q.partAttemptCount }} }</span><span class="grow"></span>
                @if (q.ai; as a) { <gx-status [tone]="a.answered ? 'info' : 'neutral'">{{ a.answered ? 'AI: ' + (a.marks | number: '1.0-2') : 'Not answered' }}</gx-status> }
                @if (q.checked) { <gx-status tone="good">Checked: {{ q.checked.marks | number: '1.0-2' }}</gx-status> }</header>
              <p class="text">{{ q.text }}</p>
              @if (q.ai; as a) {
                @if (a.answered) {
                  <details><summary class="gx-small">What the AI read@if (a.pages.length) { on page {{ a.pages.join(', ') }} } ({{ a.readingConfidence | percent }})</summary><pre>{{ a.transcript }}</pre></details>
                  @if (a.reasoning) { <p class="gx-small"><strong>Why:</strong> {{ a.reasoning }}</p> }
                  @if (a.feedback) { <p class="gx-small gx-muted"><strong>Feedback:</strong> {{ a.feedback }}</p> }
                  <p class="gx-small gx-muted">Marking confidence {{ a.markingConfidence | percent }}</p>
                }
                @if (a.reviewReason) { <p class="gx-small review"><mat-icon aria-hidden="true" inline>flag</mat-icon> {{ a.reviewReason }}</p> }
              }
              @if (s.canCheck) {
                <div class="entry">
                  <mat-form-field subscriptSizing="dynamic" class="marks"><mat-label>Checked mark</mat-label>
                    <input matInput type="number" min="0" [max]="q.maximumMarks" step="0.5" [value]="entry(q).marks" (input)="set(q, 'marks', $any($event.target).value)"></mat-form-field>
                  <mat-form-field subscriptSizing="dynamic" class="reason"><mat-label>Reason{{ differs(q) ? ' (needed: differs from the AI)' : ' (optional)' }}</mat-label>
                    <input matInput maxlength="500" [value]="entry(q).reason" (input)="set(q, 'reason', $any($event.target).value)"></mat-form-field>
                </div>
              } @else if (q.checked) {
                <p class="gx-small">Checked by {{ q.checked.checkedBy }} {{ q.checked.checkedAt | date: 'd MMM, h:mm a' }}@if (q.checked.reason) {: {{ q.checked.reason }}}</p>
              }
            </article>
          }
        </section>

        <aside class="pages gx-card gx-card-pad" aria-label="Answer pages">
          <h2>Answer pages</h2>
          <div class="thumbs">
            @for (p of s.pages; track p.id) {
              <button type="button" [class.on]="page() === p.id" (click)="page.set(p.id)" [attr.aria-label]="'Show page ' + p.pageNumber">
                <gx-blob-image [source]="image(s.id, p.id, true)" [alt]="'Page ' + p.pageNumber" /><span class="gx-small">{{ p.pageNumber }}</span></button>
            }
          </div>
          @if (page(); as id) { <gx-blob-image class="full" [source]="image(s.id, id, false)" alt="The selected page" /> }
        </aside>
      </div>

      @if (s.decisions.length) {
        <section class="gx-card gx-card-pad decisions"><h2>Decisions</h2>
          <ul class="gx-small">@for (d of s.decisions; track $index) {
            <li><strong>{{ decisionLabel[d.decision] }}</strong> by {{ d.decidedBy }} {{ d.decidedAt | date: 'd MMM y, h:mm a' }}@if (d.marks !== null) { at {{ d.marks | number: '1.0-2' }} marks }@if (d.reason) {: {{ d.reason }}}</li>
          }</ul>
        </section>
      }

      @if (problem(); as message) { <p class="gx-alert error" role="alert"><mat-icon aria-hidden="true">error</mat-icon>{{ message }}</p> }
      <div class="gx-row actions">
        <a mat-button [routerLink]="s.canApprove || s.status === 'awaitingApproval' ? '/checking/approvals' : '/checking'">Back</a>
        <span class="grow"></span>
        @if (s.canCheck) {
          <button mat-stroked-button type="button" [disabled]="busy()" (click)="save(s)"><mat-icon>save</mat-icon>Save checked marks</button>
          <button mat-flat-button type="button" [disabled]="busy()" (click)="submit(s)"><mat-icon>send</mat-icon>Send for approval</button>
        }
        @if (s.canApprove) {
          <button mat-stroked-button type="button" [disabled]="busy()" (click)="sendBack(s)"><mat-icon>undo</mat-icon>Send back</button>
          <button mat-flat-button type="button" [disabled]="busy()" (click)="approve(s)"><mat-icon>verified</mat-icon>Approve final marks</button>
        }
      </div>
    }
  `,
  styles: `
    .totals { display: flex; gap: 32px; flex-wrap: wrap; margin-bottom: 14px; }
    .totals div { display: grid; } .totals strong { font-size: 20px; }
    .layout { display: grid; grid-template-columns: minmax(0, 1.3fr) minmax(0, 1fr); gap: 16px; align-items: start; }
    @media (max-width: 1000px) { .layout { grid-template-columns: 1fr; } }
    .questions { display: grid; gap: 10px; }
    .q { padding: 12px 14px; } .q.flag { border-left: 4px solid var(--gx-amber); }
    .q header { display: flex; align-items: center; gap: 8px; flex-wrap: wrap; }
    .text { white-space: pre-line; margin: 8px 0; }
    pre { white-space: pre-wrap; font-family: inherit; background: var(--gx-bg); padding: 8px; border-radius: var(--gx-radius); }
    .review { color: var(--gx-warning-text); }
    .entry { display: grid; grid-template-columns: 140px 1fr; gap: 10px; margin-top: 8px; }
    .grow { flex: 1; }
    .pages { position: sticky; top: 8px; } .pages h2, .decisions h2 { font-size: 16px; margin: 0 0 10px; }
    .thumbs { display: flex; gap: 6px; overflow-x: auto; padding-bottom: 6px; }
    .thumbs button { flex: 0 0 70px; height: 100px; display: grid; grid-template-rows: 1fr auto; padding: 3px; border: 1px solid var(--gx-line); border-radius: 6px; background: var(--gx-white); cursor: pointer; }
    .thumbs button.on { border-color: var(--gx-accent); box-shadow: 0 0 0 2px var(--gx-accent); }
    .full { margin-top: 8px; max-height: 75vh; overflow: auto; background: var(--gx-preview-bg); }
    .decisions { margin-top: 14px; }
    .actions { margin-top: 16px; }
  `,
})
export class CheckingMarks implements OnDestroy {
  private readonly api = inject(CheckingApi);
  private readonly notify = inject(NotificationService);
  private readonly dialogs = inject(DialogService);
  private readonly forms = inject(FormDialogs);
  private readonly breadcrumb = inject(BreadcrumbService);
  readonly id = input.required({ transform: numberAttribute });

  protected readonly decisionLabel = { approved: 'Approved', sentBackForCorrection: 'Sent back for correction', sentBackForReevaluation: 'Sent back to be checked by the AI again' };
  protected readonly sheet = rxResource({ params: () => this.id(), stream: ({ params }) => this.api.marking(params) });
  protected readonly errorText = computed(() => this.sheet.error() ? ApiError.from(this.sheet.error()).message : null);
  protected readonly entries = signal<Record<number, Entry>>({});
  protected readonly page = signal<number | null>(null);
  protected readonly busy = signal(false);
  protected readonly problem = signal<string | null>(null);
  private readonly images = new Map<string, () => Observable<Blob>>();

  protected readonly unchecked = computed(() => (this.sheet.value()?.questions ?? []).filter(q => this.entries()[q.questionId]?.marks === '').length);
  protected readonly draftTotal = computed(() => {
    const s = this.sheet.value();
    if (!s || this.unchecked()) return null;
    return checkedTotal(s.questions.map(q => ({ part: q.part, partAttemptCount: q.partAttemptCount, marks: Number(this.entries()[q.questionId]?.marks) || 0 })));
  });

  constructor() {
    effect(() => {
      const s = this.sheet.value();
      this.breadcrumb.current.set(s?.number ?? null);
      if (!s) return;
      // A checked mark stays; otherwise the box starts at the AI's mark, to accept or change.
      this.entries.set(Object.fromEntries(s.questions.map(q => [q.questionId, {
        marks: q.checked ? String(q.checked.marks) : q.ai ? String(q.ai.marks) : '', reason: q.checked?.reason ?? '',
      }])));
      if (!this.page() && s.pages.length) this.page.set(s.pages[0].id);
    });
  }
  ngOnDestroy(): void { this.breadcrumb.current.set(null); }

  protected entry(q: MarkingQuestion): Entry { return this.entries()[q.questionId] ?? { marks: '', reason: '' }; }
  protected set(q: MarkingQuestion, key: keyof Entry, value: string): void {
    this.entries.update(all => ({ ...all, [q.questionId]: { ...this.entry(q), [key]: value } }));
  }
  protected differs(q: MarkingQuestion): boolean { const m = this.entry(q).marks; return m !== '' && Number(m) !== (q.ai?.marks ?? 0); }
  protected image(id: number, pageId: number, thumbnail: boolean) {
    const key = `${pageId}:${thumbnail}`;
    if (!this.images.has(key)) this.images.set(key, () => this.api.pageImage(id, pageId, thumbnail));
    return this.images.get(key)!;
  }

  /** Problems the browser can find; the server checks again. */
  private problems(s: SubmissionMarking): string | null {
    for (const q of s.questions) {
      const { marks, reason } = this.entry(q);
      if (marks === '') continue;
      const value = Number(marks);
      if (!(value >= 0) || value > q.maximumMarks) return `Question ${q.number}: give 0 to ${q.maximumMarks} marks.`;
      if (this.differs(q) && !reason.trim()) return `Question ${q.number}: say why the mark differs from the AI's ${q.ai?.marks ?? 0}.`;
    }
    return null;
  }

  protected save(s: SubmissionMarking, then?: (saved: SubmissionMarking) => void): void {
    const problem = this.problems(s);
    this.problem.set(problem);
    if (problem) return;
    const marks = s.questions.filter(q => this.entry(q).marks !== '')
      .map(q => ({ questionId: q.questionId, marks: Number(this.entry(q).marks), reason: this.entry(q).reason.trim() || null }));
    if (!marks.length) { this.problem.set('Enter a checked mark for at least one question.'); return; }
    this.busy.set(true);
    this.api.saveMarks(s.id, marks, s.rowVersion).subscribe({
      next: saved => { this.busy.set(false); this.sheet.set(saved); if (then) then(saved); else this.notify.success('Checked marks saved.'); },
      error: (e: unknown) => this.failed(e),
    });
  }

  protected submit(s: SubmissionMarking): void {
    if (this.unchecked()) { this.problem.set(`Enter a checked mark for every question first (${this.unchecked()} left).`); return; }
    this.save(s, saved => this.dialogs.confirm({
      title: `Send ${saved.number} for approval?`, message: `Checked total: ${saved.checkedTotal} of ${saved.maximumMarks}. The marks cannot be changed while they wait for approval.`, confirm: 'Send for approval',
    }).subscribe(() => this.act(this.api.submit(saved.id, saved.rowVersion), 'Sent for approval.')));
  }

  protected approve(s: SubmissionMarking): void {
    this.dialogs.confirm({
      title: `Approve the marks of ${s.number}?`, message: `${s.checkedTotal} of ${s.maximumMarks} becomes the final mark and is locked. This cannot be undone.`, confirm: 'Approve final marks',
    }).subscribe(() => this.act(this.api.approve(s.id, s.rowVersion), 'Approved. The marks are final.'));
  }

  protected sendBack(s: SubmissionMarking): void {
    this.forms.open<SubmissionMarking>({
      title: `Send ${s.number} back?`, submit: 'Send back',
      fields: [
        { key: 'to', label: 'Send back', type: 'select', required: true, value: 'correction', options: [
          { value: 'correction', label: 'For the checked marks to be corrected' }, { value: 'reevaluation', label: 'To be checked by the AI again (the checked marks are cleared)' }] },
        { key: 'reason', label: 'Reason', type: 'textarea', required: true, maxLength: 500 },
      ],
      save: v => this.api.sendBack(s.id, v['to'] === 'reevaluation', String(v['reason']).trim(), s.rowVersion),
    }).subscribe(updated => { this.notify.success(`${s.number} sent back.`); this.sheet.set(updated); });
  }

  private act(request: Observable<SubmissionMarking>, message: string): void {
    this.busy.set(true);
    request.subscribe({ next: s => { this.busy.set(false); this.notify.success(message); this.sheet.set(s); }, error: (e: unknown) => this.failed(e) });
  }

  private failed(e: unknown): void {
    this.busy.set(false);
    const error = ApiError.from(e);
    this.problem.set(Object.values(error.fields).flat().join(' ') || error.message);
    if (error.status === 409) this.sheet.reload();
  }
}
