import { DatePipe, PercentPipe } from '@angular/common';
import { Component, DestroyRef, computed, effect, inject, input, numberAttribute, signal, untracked } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatIcon } from '@angular/material/icon';
import { Router, RouterLink } from '@angular/router';
import { finalize, throwError } from 'rxjs';
import { AnswerReading, MappingQuestion, ReadAnswer, ReadAnswerStatus } from '../../core/api/evaluation.models';
import { EvaluationsApi } from '../../core/api/evaluation.services';
import { ApiError } from '../../core/http/api-error';
import { NotificationService } from '../../core/ui/notification.service';
import { BreadcrumbService } from '../../layout/breadcrumbs';
import { DialogService } from '../../shared/dialogs';
import { FieldOption, FormDialogs } from '../../shared/form-dialog';
import { PageHeader } from '../../shared/page-header';
import { PageViewer } from '../../shared/page-viewer';
import { StateMessage } from '../../shared/state-message';
import { StatusChip, Tone } from '../../shared/status-chip';
import { AI_BUSY, StageChip } from './evaluation-ui';

const POLL_MS = 5000;

export const READ_STATUS: Record<ReadAnswerStatus, { label: string; tone: Tone; choice: string }> = {
  needsReview: { label: 'To check', tone: 'warn', choice: 'Needs another look' },
  confirmed: { label: 'Confirmed', tone: 'good', choice: 'Belongs to the question chosen below' },
  unreadable: { label: 'Unreadable', tone: 'bad', choice: 'Cannot be read: Physical Examination Control reads it from the page' },
  notAnAnswer: { label: 'Not an answer', tone: 'neutral', choice: 'Not an answer (rough work, crossed out, notes)' },
};

export interface TextPart { text: string; mark: 'unsure' | 'unclear' | null; }

/** Splits what the AI read so that words it was unsure of, written [?word?], and words it could not read, [unclear], can be shown apart. */
export function textParts(text: string): TextPart[] {
  return text.split(/(\[\?[^\]\n]*?\?\]|\[unclear\])/g).filter(Boolean).map(part =>
    part === '[unclear]' ? { text: part, mark: 'unclear' }
      : part.startsWith('[?') && part.endsWith('?]') ? { text: part.slice(2, -2), mark: 'unsure' } : { text: part, mark: null });
}

/**
 * Screen 15: what the AI read in one answer book and the question it tied each piece of writing to. A person confirms
 * the ties the AI was unsure of; only confirmed answers are sent for marking. The book is shown by its code only.
 */
@Component({
  selector: 'gx-answer-mapping',
  imports: [DatePipe, PercentPipe, PageHeader, PageViewer, StateMessage, StatusChip, StageChip, RouterLink, MatButtonModule, MatIcon],
  template: `
    @if (reading.error(); as e) {
      <div class="gx-card"><gx-state icon="cloud_off" heading="The answers could not be loaded" [message]="message(e)" [retryable]="true" (retry)="reading.reload()" /></div>
    } @else if (data(); as r) {
      <gx-page-header [heading]="'Answers as read, ' + r.code"
        description="The AI wrote down each answer and chose the question it belongs to. Check the ones it was unsure of against the page; only confirmed answers are marked.">
        <a mat-stroked-button [routerLink]="['/evaluations', r.answerBookId]"><mat-icon>assignment</mat-icon>Evaluation report</a>
        @if (r.canReview) {
          <button mat-flat-button type="button" [disabled]="waiting() > 0 || busy()" (click)="send(r)"><mat-icon>send</mat-icon>Send for AI marking</button>
        }
      </gx-page-header>

      <section class="gx-card gx-card-pad summary">
        <dl class="gx-facts">
          <div><dt>Paper</dt><dd>{{ r.subjectCode }} {{ r.subjectName }}, paper {{ r.paperType }}</dd></div>
          <div><dt>Stage</dt><dd><gx-evaluation-stage [stage]="r.stage" /></dd></div>
          <div><dt>Read</dt><dd>{{ r.completedAt ? (r.completedAt | date: 'd MMM y, h:mm a') : 'Not yet' }}@if (r.engine) { <div class="gx-small gx-muted">by {{ r.engine }}</div> }</dd></div>
          <div><dt>Answers</dt><dd>{{ count('confirmed') }} confirmed · <strong>{{ waiting() }} to check</strong>@if (count('unreadable')) { · {{ count('unreadable') }} unreadable }@if (count('notAnAnswer')) { · {{ count('notAnAnswer') }} not an answer }</dd></div>
        </dl>
        @if (r.error) { <p class="gx-alert error" role="alert"><mat-icon aria-hidden="true">error</mat-icon>{{ r.error }}</p> }
        @if (busyStages.includes(r.stage)) { <p class="gx-alert info" role="status"><mat-icon aria-hidden="true">sync</mat-icon>The AI is working on this answer book. This page refreshes by itself.</p> }
        @if (r.notice) { <p class="gx-alert" [class.info]="!waiting()" role="status"><mat-icon aria-hidden="true">info</mat-icon>{{ r.notice }}</p> }
        <p class="gx-muted gx-small">The AI is unsure below {{ r.reliableConfidence | percent }}. <span class="unsure">Dotted words</span> are ones it was not sure of; <span class="unclear">[unclear]</span> marks words it could not read. What the AI read is kept as it was; a correction is stored beside it.</p>
      </section>

      <div class="layout">
        <gx-page-viewer class="viewer" [source]="source()" [pageCount]="pageCount()" [(page)]="page" [label]="'answer book ' + r.code" />

        <section class="gx-card answers" aria-label="Answers">
          @if (!r.answers.length) {
            <gx-state icon="draft" heading="No answers" [message]="r.readingId ? 'The AI found no writing on the inside pages. Every question counts as not answered.' : 'The AI has not read this answer book yet.'" />
          } @else {
            <div class="gx-scroll"><table class="gx-table">
              <thead><tr><th>#</th><th>Page</th><th>Writing as read</th><th>Question</th><th>Status and AI confidence</th>@if (r.canReview) { <th aria-label="Decide"></th> }</tr></thead>
              <tbody>@for (a of r.answers; track a.id) {
                <tr [class.selected]="a.id === selectedId()" [class.look]="a.status === 'needsReview'" (click)="select(a)">
                  <td>{{ a.sequence }}</td>
                  <td class="gx-nowrap">@for (p of a.pages; track p) { <button type="button" class="page-link" (click)="$event.stopPropagation(); page.set(p)" [attr.aria-label]="'Show page ' + p">{{ p }}</button> } @empty { – }</td>
                  <td class="text">
                    <div class="read" [class.clamp]="a.id !== selectedId()">@for (t of parts(a.correctedTranscript ?? a.transcript); track $index) {<span [class]="t.mark" [attr.title]="t.mark === 'unsure' ? 'The AI was not sure of this word' : null">{{ t.text }}</span>}</div>
                    @if (a.correctedTranscript) { <div class="gx-small gx-muted">Corrected by a person. @if (a.id === selectedId()) { The AI read: “{{ a.transcript }}” } </div> }
                    @if (a.note) { <div class="gx-small gx-muted">AI note: {{ a.note }}</div> }
                    @for (d of a.doubts; track $index) { @if (a.status === 'needsReview') { <div class="gx-small doubt">{{ d }}</div> } }
                  </td>
                  <td>@if (question(r, a.questionId); as q) { <strong class="gx-nowrap" [attr.title]="q.part + ': ' + q.text">Q {{ q.number }}</strong> } @else { <span class="gx-muted">None</span> }
                    @if (a.suggestedQuestionId !== a.questionId) { <div class="gx-small gx-muted gx-nowrap">AI said {{ question(r, a.suggestedQuestionId)?.number ?? 'none' }}</div> }</td>
                  <td><gx-status [tone]="statuses[a.status].tone">{{ statuses[a.status].label }}</gx-status>
                    <div class="gx-small gx-muted">{{ a.reviewedBy ? 'by ' + a.reviewedBy : a.status === 'confirmed' ? 'AI was sure' : '' }}</div>
                    <div class="gx-small gx-muted gx-nowrap">writing {{ a.readingConfidence | percent }} · question {{ a.mappingConfidence | percent }}</div></td>
                  @if (r.canReview) { <td><button mat-stroked-button type="button" (click)="$event.stopPropagation(); decide(r, a)">Decide</button></td> }
                </tr>
              }</tbody>
            </table></div>
          }
        </section>
      </div>

      @if (r.history.length) {
        <section class="gx-card gx-card-pad">
          <h2>Changes made by people</h2>
          <div class="gx-scroll"><table class="gx-table">
            <thead><tr><th>When</th><th>Who</th><th>Answer</th><th>Change</th><th>Reason</th></tr></thead>
            <tbody>@for (c of r.history; track $index) {
              <tr><td class="gx-nowrap">{{ c.changedAt | date: 'd MMM y, h:mm a' }}</td><td>{{ c.changedBy }}</td><td>#{{ c.sequence }}</td>
                <td>{{ statuses[c.fromStatus].label }} → {{ statuses[c.toStatus].label }}@if (c.fromQuestionId !== c.toQuestionId) {, question {{ question(r, c.fromQuestionId)?.number ?? 'none' }} → {{ question(r, c.toQuestionId)?.number ?? 'none' }} }@if (c.textChanged) {, text corrected }</td>
                <td>{{ c.reason ?? '–' }}</td></tr>
            }</tbody>
          </table></div>
        </section>
      }
    } @else { <div class="gx-card"><gx-state icon="hourglass_empty" heading="Loading…" /></div> }
  `,
  styles: `
    :host { display: grid; gap: 16px; }
    .summary { display: grid; gap: 12px; } .summary .gx-alert { margin: 0; }
    .layout { display: grid; grid-template-columns: minmax(300px, 4fr) minmax(0, 7fr); gap: 16px; align-items: start; }
    .viewer { position: sticky; top: 72px; height: calc(100vh - 100px); }
    tbody tr { cursor: pointer; } tr.selected { background: var(--gx-hover); } tr.look td:first-child { box-shadow: inset 4px 0 0 var(--gx-tangerine); }
    .text { min-width: 200px; } .read { white-space: pre-wrap; overflow-wrap: anywhere; }
    .clamp { display: -webkit-box; -webkit-line-clamp: 4; -webkit-box-orient: vertical; overflow: hidden; }
    .unsure { text-decoration: underline dotted var(--gx-amber); text-underline-offset: 3px; text-decoration-thickness: 2px; }
    .unclear { color: var(--gx-warning-text); font-style: italic; }
    .doubt { color: var(--gx-warning-text); }
    .page-link { border: 0; background: none; padding: 0 4px; color: var(--gx-accent-text); text-decoration: underline; cursor: pointer; font: inherit; }
    h2 { margin: 0 0 12px; font-size: 17px; }
    @media (max-width: 1100px) { .layout { grid-template-columns: 1fr; } .viewer { position: static; height: 70vh; } }
  `,
})
export class AnswerMappingPage {
  private readonly api = inject(EvaluationsApi);
  private readonly forms = inject(FormDialogs);
  private readonly dialogs = inject(DialogService);
  private readonly notify = inject(NotificationService);
  private readonly router = inject(Router);
  private readonly breadcrumb = inject(BreadcrumbService);
  readonly id = input.required({ transform: numberAttribute });

  protected readonly statuses = READ_STATUS;
  protected readonly busyStages = AI_BUSY;
  protected readonly reading = rxResource({ params: () => this.id(), stream: ({ params }) => this.api.reading(params) });
  protected readonly data = computed(() => this.reading.hasValue() ? this.reading.value() : undefined);
  protected readonly waiting = computed(() => this.data()?.answers.filter(a => a.status === 'needsReview').length ?? 0);
  protected readonly pageCount = computed(() => Math.max(1, ...(this.data()?.pages.map(p => p.number) ?? [])));
  protected readonly selectedId = signal<number | null>(null);
  protected readonly page = signal(2);
  protected readonly busy = signal(false);
  /** The first page holds the candidate's details, so it is never shown here. */
  protected readonly source = computed(() => {
    const id = this.id();
    return (page: number) => page === 1 ? throwError(() => new ApiError(422, 'The first page holds the candidate’s details, so it is not shown here.')) : this.api.readingPage(id, page);
  });
  private timer?: ReturnType<typeof setTimeout>;

  constructor() {
    effect(() => {
      const r = this.data();
      untracked(() => {
        clearTimeout(this.timer);
        this.breadcrumb.current.set(r?.code ?? null);
        if (r && AI_BUSY.includes(r.stage)) this.timer = setTimeout(() => this.reading.reload(), POLL_MS);
        // Start with the first answer that needs a decision, on its page.
        if (r && this.selectedId() === null) { const first = r.answers.find(a => a.status === 'needsReview') ?? r.answers[0]; if (first) this.select(first); }
      });
    });
    inject(DestroyRef).onDestroy(() => { clearTimeout(this.timer); this.breadcrumb.current.set(null); });
  }

  protected message(e: unknown): string { return ApiError.from(e).message; }
  protected parts(text: string): TextPart[] { return textParts(text); }
  protected count(status: ReadAnswerStatus): number { return this.data()?.answers.filter(a => a.status === status).length ?? 0; }
  protected question(r: AnswerReading, id: number | null): MappingQuestion | undefined { return id === null ? undefined : r.questions.find(q => q.id === id); }

  protected select(a: ReadAnswer): void {
    this.selectedId.set(a.id);
    if (a.pages.length) this.page.set(a.pages[0]);
  }

  /** The question list is taken from the reading that is open, so it is never empty when the dialog opens. */
  protected decide(r: AnswerReading, a: ReadAnswer): void {
    this.select(a);
    const questions: FieldOption[] = [{ value: null, label: 'No question' },
      ...r.questions.map(q => ({ value: q.id, label: `${q.number} (${q.part}): ${q.text.length > 60 ? q.text.slice(0, 60) + '…' : q.text}` }))];
    this.forms.open({
      title: `Answer #${a.sequence}${a.pages.length ? ', page ' + a.pages.join(', ') : ''}`, submit: 'Save decision', width: '640px',
      note: a.doubts.length ? a.doubts.join(' ') : undefined,
      fields: [
        { key: 'status', label: 'Decision', type: 'select', required: true, value: a.status === 'needsReview' && a.questionId !== null ? 'confirmed' : a.status,
          options: (Object.keys(READ_STATUS) as ReadAnswerStatus[]).map(s => ({ value: s, label: READ_STATUS[s].choice })) },
        { key: 'questionId', label: 'Question', type: 'select', value: a.questionId, options: questions,
          hint: 'Needed when the answer is confirmed. Writing that is not an answer belongs to no question.' },
        { key: 'transcript', label: 'Text', type: 'textarea', value: a.correctedTranscript ?? a.transcript, required: true, maxLength: 20000,
          hint: 'Correct what the AI misread. Replace [?word?] and [unclear] with what is written, where you can read it.' },
        { key: 'reason', label: 'Reason', type: 'textarea', maxLength: 500 },
      ],
      save: v => this.api.review(r.answerBookId, a.id, {
        status: v['status'] as ReadAnswerStatus, questionId: v['status'] === 'notAnAnswer' ? null : (v['questionId'] as number | null),
        transcript: v['transcript'] as string, reason: (v['reason'] as string | null) ?? null,
      }),
    }).subscribe(() => { this.notify.success('Decision saved.'); this.reading.reload(); });
  }

  protected send(r: AnswerReading): void {
    const confirmed = this.count('confirmed');
    this.dialogs.confirm({
      title: `Send ${r.code} for AI marking?`, confirm: 'Send for marking',
      message: `${confirmed} confirmed ${confirmed === 1 ? 'answer goes' : 'answers go'} to the AI with the approved answer key and rubric. Unreadable writing is reported by the automated checks. The answers can no longer be changed afterwards.`,
    }).subscribe(() => {
      this.busy.set(true);
      this.api.sendForMarking(r.answerBookId).pipe(finalize(() => this.busy.set(false))).subscribe(() => {
        this.notify.success('Sent for AI marking.');
        void this.router.navigate(['/evaluations', r.answerBookId]);
      });
    });
  }
}
