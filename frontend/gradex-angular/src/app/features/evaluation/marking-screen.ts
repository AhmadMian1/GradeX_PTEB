import { DatePipe, DecimalPipe } from '@angular/common';
import { Component, DestroyRef, computed, effect, inject, input, numberAttribute, signal, untracked } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIcon } from '@angular/material/icon';
import { MatInput } from '@angular/material/input';
import { finalize } from 'rxjs';
import { MarkingDetail, MarkingQuestion } from '../../core/api/evaluation.models';
import { MarkingApi } from '../../core/api/evaluation.services';
import { ApiError } from '../../core/http/api-error';
import { NotificationService } from '../../core/ui/notification.service';
import { BreadcrumbService } from '../../layout/breadcrumbs';
import { DialogService } from '../../shared/dialogs';
import { FormDialogs } from '../../shared/form-dialog';
import { PageHeader } from '../../shared/page-header';
import { PageViewer } from '../../shared/page-viewer';
import { StateMessage } from '../../shared/state-message';
import { RecommendationView } from './evaluation-ui';

const POLL_MS = 5000;

/** The question to go to after one is marked: the next without a mark, then any earlier one. */
export function nextToMark(questions: MarkingQuestion[], afterId: number | null): MarkingQuestion | null {
  const index = questions.findIndex(q => q.id === afterId);
  return questions.slice(index + 1).find(q => !q.mark) ?? questions.find(q => !q.mark && q.id !== afterId) ?? null;
}

/** The scanned pages beside one question at a time: its answer key, the AI's recommendation, and the mark the examiner gives. */
@Component({
  selector: 'gx-marking-screen',
  imports: [DatePipe, DecimalPipe, ReactiveFormsModule, PageHeader, PageViewer, StateMessage, RecommendationView, MatButtonModule, MatFormFieldModule, MatIcon, MatInput],
  template: `
    @if (detail.error(); as e) {
      <div class="gx-card"><gx-state icon="grading" heading="This answer book could not be opened" [message]="message(e)" [retryable]="true" (retry)="detail.reload()" /></div>
    } @else if (book(); as b) {
      <gx-page-header [heading]="'Mark ' + b.code" [description]="b.subjectCode + ' ' + b.subjectName + ', paper ' + b.paperType">
        @if (b.status === 'submitted') { <span class="total">Submitted: <strong>{{ b.currentTotal | number: '1.0-2' }}</strong> of {{ b.maximumMarks | number: '1.0-2' }}</span> }
        @else {
          <span class="total">{{ marked() }} of {{ b.questions.length }} marked · total so far <strong>{{ b.currentTotal | number: '1.0-2' }}</strong> of {{ b.maximumMarks | number: '1.0-2' }}</span>
          <button mat-flat-button type="button" [disabled]="!b.canMark || marked() < b.questions.length || busy()" (click)="submit(b)"><mat-icon>send</mat-icon>Submit marks</button>
        }
      </gx-page-header>
      @if (b.status === 'submitted') { <p class="gx-alert info notice"><mat-icon aria-hidden="true">lock</mat-icon>You submitted these marks on {{ b.submittedAt | date: 'd MMM y, h:mm a' }}. They can no longer be changed here.</p> }
      @if (b.notice) { <p class="gx-alert notice" [class.info]="b.evaluation === 'completed'" role="status"><mat-icon aria-hidden="true">info</mat-icon>{{ b.notice }}</p> }

      <div class="layout">
        <gx-page-viewer class="viewer" [source]="source()" [pageCount]="b.pages.length" [(page)]="page" [label]="'answer book ' + b.code" />

        <div class="work">
          <nav class="gx-card numbers" aria-label="Questions">
            @for (x of b.questions; track x.id) {
              <button type="button" [class.selected]="x.id === selectedId()" [class.done]="x.mark" [class.look]="!x.mark && x.recommendation?.needsReview" [attr.aria-current]="x.id === selectedId() ? 'true' : null"
                [attr.aria-label]="'Question ' + x.number + (x.mark ? ', marked' : x.recommendation?.needsReview ? ', needs a closer look' : ', not marked')" (click)="choose(x)">{{ x.number }}</button>
            }
          </nav>

          @if (question(); as q) {
            <section class="gx-card gx-card-pad body" [attr.aria-label]="'Question ' + q.number">
              <div><p class="gx-muted gx-small">{{ q.part }} · {{ q.attemptRule }}</p>
                <h2>Question {{ q.number }} <span class="gx-muted">({{ q.maximumMarks | number: '1.0-2' }} {{ q.maximumMarks === 1 ? 'mark' : 'marks' }})</span></h2><p class="text">{{ q.text }}</p></div>

              <details><summary>Official answer and rubric</summary>
                <div class="key">
                  @if (q.answer; as a) {
                    <p class="text">{{ a.modelAnswer }}</p>
                    @if (a.keyPoints.length) { <ul>@for (k of a.keyPoints; track $index) { <li>{{ k }}</li> }</ul> }
                    @if (a.numericalAnswer !== null) { <p>Numerical answer: <strong>{{ a.numericalAnswer }} {{ a.unit }}</strong></p> }
                    @if (a.acceptedAlternatives.length) { <p>Also accepted: {{ a.acceptedAlternatives.join('; ') }}</p> }
                    @if (a.solution) { <p class="text">Solution: {{ a.solution }}</p> }
                    @if (a.diagramRequirements) { <p class="text">Diagram: {{ a.diagramRequirements }}</p> }
                    @if (a.partialMarks) { <p class="text">Partial marks: {{ a.partialMarks }}</p> }
                  }
                  @if (q.rule; as r) {
                    <table class="gx-table"><thead><tr><th>Rubric point</th><th class="end">Marks</th></tr></thead>
                      <tbody>@for (p of r.points; track $index) { <tr><td>{{ p.description }}@if (p.evidence) { <div class="gx-muted gx-small">{{ p.evidence }}</div> }</td><td class="end">{{ p.marks | number: '1.0-2' }}</td></tr> }</tbody></table>
                    @if (r.partialMarkingRules) { <p class="text">Partial marks: {{ r.partialMarkingRules }}</p> }
                    @if (r.zeroMarkConditions) { <p class="text">No marks when: {{ r.zeroMarkConditions }}</p> }
                    @if (r.alternativeMethods.length) { <p>Other accepted methods: {{ r.alternativeMethods.join('; ') }}</p> }
                    @if (r.commonMistakes.length) { <p>Common mistakes: {{ r.commonMistakes.join('; ') }}</p> }
                    @if (r.numericalTolerance !== null) { <p>Tolerance: {{ r.numericalTolerance }}{{ r.toleranceType === 'percent' ? '%' : '' }}</p> }
                  }
                  @if (b.rubricInstructions) { <p class="gx-muted text">{{ b.rubricInstructions }}</p> }
                </div></details>

              @if (q.recommendation; as r) {
                <div class="ai"><h3>AI recommends {{ r.recommendedMarks | number: '1.0-2' }} of {{ q.maximumMarks | number: '1.0-2' }}</h3>
                  @if (r.pages.length) { <div class="gx-row pages"><span class="gx-small gx-muted">Show</span>@for (p of r.pages; track p) { <button class="gx-link gx-small" type="button" (click)="page.set(p)">page {{ p }}</button> }</div> }
                  <gx-recommendation [value]="r" [showFeedback]="false" /></div>
              }

              <form class="decision" [formGroup]="form" (ngSubmit)="save(b, q)">
                <h3>Your decision</h3>
                @if (error(); as e) { <p class="gx-alert error" role="alert">{{ e }}</p> }
                <div class="row">
                  <mat-form-field class="mark" subscriptSizing="dynamic"><mat-label>Marks</mat-label><input matInput type="number" min="0" [max]="q.maximumMarks" step="any" inputmode="decimal" formControlName="marks">
                    <span matTextSuffix class="gx-nowrap">&nbsp;of {{ q.maximumMarks | number: '1.0-2' }}</span><mat-error>0 to {{ q.maximumMarks | number: '1.0-2' }}, at most two decimals.</mat-error></mat-form-field>
                  <mat-form-field class="grow" subscriptSizing="dynamic"><mat-label>{{ differs(q) ? 'Why your mark differs from the AI' : 'Reason (optional)' }}</mat-label>
                    <textarea matInput formControlName="reason" rows="1" maxlength="1000"></textarea></mat-form-field>
                </div>
                <mat-form-field subscriptSizing="dynamic"><mat-label>Feedback for the student (optional)</mat-label><textarea matInput formControlName="feedback" rows="2" maxlength="2000"></textarea></mat-form-field>
                @if (b.canMark) {
                  <div class="gx-row">
                    <button mat-flat-button type="submit" [disabled]="busy()"><mat-icon>check</mat-icon>{{ q.recommendation && !differs(q) ? 'Confirm AI mark' : 'Save my mark' }}{{ last(b, q) ? '' : ' and go on' }}</button>
                    @if (q.mark) { <span class="gx-small gx-muted">Marked {{ q.mark.markedAt | date: 'd MMM, h:mm a' }}</span> }
                  </div>
                }
                @if (q.mark?.counts === false) { <p class="gx-muted gx-small">Not counted in the total: more questions were answered than asked for, and the best ones count.</p> }
              </form>
            </section>
          }

          @if (b.unmatched.length) {
            <section class="gx-card gx-card-pad"><h3>Writing the AI could not place</h3><p class="gx-muted gx-small">Check whether it belongs to one of the questions.</p>
              <ul>@for (u of b.unmatched; track $index) { <li><button class="gx-link" type="button" (click)="page.set(u.page)">Page {{ u.page }}</button>: {{ u.transcript }}<div class="gx-muted gx-small">{{ u.note }}</div></li> }</ul></section>
          }
          @if (b.comment) { <section class="gx-card gx-card-pad"><h3>Your comment</h3><p class="text">{{ b.comment }}</p></section> }
        </div>
      </div>
    } @else { <div class="gx-card"><gx-state icon="hourglass_empty" heading="Loading…" /></div> }
  `,
  styles: `
    .total { color: var(--gx-muted); } .total strong { color: var(--gx-text); font-size: 17px; }
    .notice { margin: 0 0 16px; }
    .layout { display: grid; grid-template-columns: minmax(0, 1fr) minmax(0, 1fr); gap: 16px; align-items: start; }
    .viewer { position: sticky; top: 76px; height: calc(100vh - 92px); }
    .work { display: grid; grid-template-columns: minmax(0, 1fr); gap: 16px; }
    .numbers { display: flex; flex-wrap: wrap; gap: 6px; padding: 12px; }
    .numbers button { min-width: 40px; height: 34px; padding: 0 8px; font: inherit; font-size: 14px; color: inherit; background: var(--gx-white); border: 1px solid var(--gx-outline); border-radius: 6px; cursor: pointer; }
    .numbers .look { background: var(--gx-warning-bg); border-color: var(--gx-warning-border); color: var(--gx-warning-text); }
    .numbers .done { background: var(--gx-status-good-bg); border-color: transparent; color: var(--gx-status-good-text); }
    .numbers .selected { outline: 2px solid var(--gx-accent); outline-offset: 1px; font-weight: 700; }
    .body { display: grid; grid-template-columns: minmax(0, 1fr); gap: 18px; }
    h2 { margin: 2px 0 6px; } h2 span { font-weight: 400; } h3 { margin: 0 0 8px; font-size: 15px; font-weight: 650; }
    .text { white-space: pre-line; max-width: 80ch; } ul { margin: 0; padding-left: 18px; display: grid; gap: 4px; }
    summary { cursor: pointer; color: var(--gx-primary); font-weight: 550; } .key { display: grid; gap: 10px; padding-top: 12px; }
    .key .gx-table th:first-child, .key .gx-table td:first-child { padding-left: 0; }
    .ai, .decision { border-top: 1px solid var(--gx-line); padding-top: 16px; } .pages { gap: 10px; margin-bottom: 10px; }
    .decision { display: grid; gap: 12px; } .decision h3 { margin: 0; } .row { display: flex; gap: 12px; flex-wrap: wrap; } .mark { width: 170px; } .grow { flex: 1 1 260px; }
    @media (max-width: 1100px) { .layout { grid-template-columns: 1fr; } .viewer { position: static; height: 70vh; } }
  `,
})
export class MarkingScreen {
  private readonly api = inject(MarkingApi);
  private readonly notify = inject(NotificationService);
  private readonly dialogs = inject(DialogService);
  private readonly forms = inject(FormDialogs);
  private readonly breadcrumb = inject(BreadcrumbService);
  readonly id = input.required({ transform: numberAttribute });

  protected readonly detail = rxResource({ params: () => this.id(), stream: ({ params }) => this.api.get(params) });
  protected readonly book = computed(() => this.detail.hasValue() ? this.detail.value() : undefined);
  protected readonly selectedId = signal<number | null>(null);
  protected readonly question = computed(() => this.book()?.questions.find(q => q.id === this.selectedId()));
  protected readonly marked = computed(() => this.book()?.questions.filter(q => q.mark).length ?? 0);
  protected readonly page = signal(1);
  protected readonly source = computed(() => { const id = this.id(); return (page: number) => this.api.page(id, page); });
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly form = new FormGroup({
    marks: new FormControl<number | null>(null),
    reason: new FormControl('', { nonNullable: true }),
    feedback: new FormControl('', { nonNullable: true }),
  });
  private timer?: ReturnType<typeof setTimeout>;

  constructor() {
    effect(() => {
      const b = this.book();
      untracked(() => {
        clearTimeout(this.timer);
        this.breadcrumb.current.set(b?.code ?? null);
        if (!b) return;
        if (b.evaluation === 'queued' || b.evaluation === 'running') this.timer = setTimeout(() => this.detail.reload(), POLL_MS);
        if (!this.question()) { const first = nextToMark(b.questions, null) ?? b.questions[0]; if (first) this.show(first); }
        else if (this.form.pristine) this.fill(this.question()!);
      });
    });
    inject(DestroyRef).onDestroy(() => { clearTimeout(this.timer); this.breadcrumb.current.set(null); });
  }

  protected message(e: unknown): string { return ApiError.from(e).message; }
  protected differs(q: MarkingQuestion): boolean { const marks = this.form.controls.marks.value; return !!q.recommendation && marks !== null && marks !== q.recommendation.recommendedMarks; }
  protected last(b: MarkingDetail, q: MarkingQuestion): boolean { return !nextToMark(b.questions, q.id); }

  protected choose(q: MarkingQuestion): void {
    if (q.id === this.selectedId()) return;
    if (this.form.pristine) return this.show(q);
    this.dialogs.confirm({ title: 'Leave without saving?', message: `Your changes to question ${this.question()?.number} are not saved.`, confirm: 'Leave' }).subscribe(() => this.show(q));
  }

  /** Opens a question on the page its answer begins on. */
  private show(q: MarkingQuestion): void {
    this.selectedId.set(q.id);
    this.fill(q);
    const pages = q.recommendation?.pages;
    const first = this.book()?.pages.find(p => !p.isCover)?.number;
    if (pages?.length) this.page.set(pages[0]);
    else if (this.page() === 1 && first) this.page.set(first);
  }

  private fill(q: MarkingQuestion): void {
    this.error.set(null);
    this.form.controls.marks.setValidators([Validators.required, Validators.min(0), Validators.max(q.maximumMarks), Validators.pattern(/^\d+(\.\d{1,2})?$/)]);
    this.form.reset({ marks: q.mark?.marks ?? q.recommendation?.recommendedMarks ?? null, reason: q.mark?.reason ?? '', feedback: (q.mark ? q.mark.feedback : q.recommendation?.feedback) ?? '' });
    if (this.book()?.canMark) this.form.enable(); else this.form.disable();
  }

  protected save(b: MarkingDetail, q: MarkingQuestion): void {
    if (this.form.invalid) return this.form.markAllAsTouched();
    const { marks, reason, feedback } = this.form.getRawValue();
    if (this.differs(q) && !reason.trim()) return this.error.set(`Say why your mark differs from the recommended ${q.recommendation!.recommendedMarks}.`);
    this.busy.set(true);
    this.error.set(null);
    this.api.save(b.answerBookId, q.id, { marks: marks!, reason: reason.trim() || null, feedback: feedback.trim() || null, recommendationId: q.recommendation?.id ?? null })
      .pipe(finalize(() => this.busy.set(false))).subscribe({
        next: () => {
          this.form.markAsPristine();
          const next = nextToMark(b.questions, q.id);
          if (next) this.show(next);
          else this.notify.success('Every question has a mark. Check the total, then submit the book.');
          this.detail.reload();
        },
        error: (e: unknown) => this.error.set(ApiError.from(e).message),
      });
  }

  protected submit(b: MarkingDetail): void {
    this.forms.open<{ totalMarks: number }>({
      title: `Submit ${b.code}`, submit: 'Submit marks',
      note: `Total: ${b.currentTotal} of ${b.maximumMarks}. After you submit, the marks are locked and cannot be changed here.`,
      fields: [{ key: 'comment', label: 'Comment (optional)', type: 'textarea', maxLength: 1000 }],
      save: v => this.api.submit(b.answerBookId, v['comment'] || null),
    }).subscribe(({ totalMarks }) => { this.notify.success(`Submitted: ${totalMarks} of ${b.maximumMarks}.`); this.detail.reload(); });
  }
}
