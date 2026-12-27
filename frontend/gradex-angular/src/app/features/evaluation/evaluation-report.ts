import { DatePipe, DecimalPipe } from '@angular/common';
import { ApplicationRef, Component, DestroyRef, effect, inject, input, numberAttribute, signal, untracked } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatIcon } from '@angular/material/icon';
import { RouterLink } from '@angular/router';
import { finalize } from 'rxjs';
import { EvaluationReport } from '../../core/api/evaluation.models';
import { EvaluationsApi } from '../../core/api/evaluation.services';
import { AuthService } from '../../core/auth/auth.service';
import { Permissions } from '../../core/auth/permissions';
import { ApiError } from '../../core/http/api-error';
import { NotificationService } from '../../core/ui/notification.service';
import { BreadcrumbService } from '../../layout/breadcrumbs';
import { DialogService } from '../../shared/dialogs';
import { FormDialogs } from '../../shared/form-dialog';
import { StateMessage } from '../../shared/state-message';
import { BookContext } from '../scanning/book-shell';
import { AI_BUSY, RecommendationView, StageChip } from './evaluation-ui';

const POLL_MS = 5000;

/** The evaluation of one student's answer book, question by question: the answer, the AI's marks and the mark approved by Physical Examination Control. */
@Component({
  selector: 'gx-evaluation-report',
  imports: [DatePipe, DecimalPipe, StateMessage, StageChip, RecommendationView, MatButtonModule, MatIcon, RouterLink],
  template: `
    @if (report.error(); as e) {
      <div class="gx-card"><gx-state [icon]="notReady(e) ? 'hourglass_empty' : 'cloud_off'" [heading]="notReady(e) ? 'Nothing to evaluate yet' : 'The report could not be loaded'"
        [message]="notReady(e) ? 'The AI evaluates an answer book once a second person has approved it and its paper has an approved answer key and rubric.' : message(e)" [retryable]="!notReady(e)" (retry)="report.reload()" /></div>
    } @else if (report.hasValue() ? report.value() : null; as r) {
      <div class="gx-stack">
        <section class="gx-card gx-card-pad">
          <div class="head">
            <div><h2>Evaluation report, {{ r.code }}</h2><p class="gx-muted">{{ r.subjectCode }} {{ r.subjectName }}, paper {{ r.paperType }} · {{ r.examinationName }} ({{ r.examinationCode }})</p></div>
            <div class="gx-row gx-no-print">
              @if (r.stage !== 'notEvaluated' && r.stage !== 'reading') {
                <a mat-stroked-button [routerLink]="['/evaluations', r.answerBookId, 'answers']"><mat-icon>fact_check</mat-icon>Answers as read</a>
              }
              @if (canRun && !busyStages.includes(r.stage) && r.stage !== 'underReview' && r.stage !== 'approved') {
                <button mat-stroked-button type="button" [disabled]="busy()" (click)="run(r)"><mat-icon>psychology</mat-icon>{{ r.stage === 'notEvaluated' ? 'Evaluate with AI' : 'Evaluate again' }}</button>
              }
              @if (canRun && r.stage === 'needsCorrection') {
                <button mat-stroked-button type="button" [disabled]="busy()" (click)="acceptChecks(r)"><mat-icon>rule</mat-icon>Accept and send for approval</button>
              }
              <button mat-stroked-button type="button" (click)="print()"><mat-icon>print</mat-icon>Print report</button>
            </div>
          </div>
          <dl class="gx-facts">
            @if (r.rollNumber) {
              <div><dt>Candidate</dt><dd><strong>{{ r.candidate }}</strong></dd></div>
              <div><dt>Roll number</dt><dd>{{ r.rollNumber }}</dd></div>
              <div><dt>Registration number</dt><dd>{{ r.registrationNumber }}</dd></div>
              <div><dt>Technology</dt><dd>{{ r.technology }}</dd></div>
              <div><dt>Answer book serial number</dt><dd>{{ r.barcodeSerial }}</dd></div>
            }
            <div><dt>Date</dt><dd>{{ r.examDate ? (r.examDate | date: 'd MMM y') : '–' }}</dd></div>
            <div><dt>Pages</dt><dd>{{ r.pageCount }}: {{ r.writtenPages }} written, {{ r.blankPages }} blank</dd></div>
            <div><dt>Stage</dt><dd><gx-evaluation-stage [stage]="r.stage" /></dd></div>
            <div><dt>Physical Examination Control</dt><dd>{{ r.reviewer ?? 'Not checked yet' }}@if (r.submittedAt && r.totalMarks !== null) { <div class="gx-small gx-muted">Approved{{ r.approvedBy ? ' by ' + r.approvedBy : '' }} {{ r.submittedAt | date: 'd MMM y, h:mm a' }}</div> }</dd></div>
          </dl>
          <div class="totals">
            @if (r.totalMarks !== null) {
              <div class="total"><span>Marks approved by Physical Examination Control</span><strong>{{ r.totalMarks | number: '1.0-2' }}<small> of {{ r.maximumMarks | number: '1.0-2' }}</small></strong>
                @if (r.passed !== null) { <span>{{ r.passed ? 'Pass' : 'Fail' }} (pass mark {{ r.passingMarks | number: '1.0-2' }})</span> }</div>
            }
            @if (r.recommendedTotal !== null) {
              <div class="total ai"><span>Recommended by the AI</span><strong>{{ r.recommendedTotal | number: '1.0-2' }}<small> of {{ r.maximumMarks | number: '1.0-2' }}</small></strong></div>
            }
          </div>
          <p class="gx-alert info"><mat-icon aria-hidden="true">info</mat-icon>{{ r.totalMarks === null
            ? 'These are AI recommendations only. They become final only when Physical Examination Control checks each one and approves the book.'
            : 'Provisional result. It becomes official only after moderation and publication.' }}</p>
          @if (r.stage === 'failed' && r.error) { <p class="gx-alert error" role="alert"><mat-icon aria-hidden="true">error</mat-icon>{{ r.error }}</p> }
          @if (busyStages.includes(r.stage)) { <p class="gx-alert info" role="status"><mat-icon aria-hidden="true">sync</mat-icon>The AI is working on this answer book. This page refreshes by itself.</p> }
          @if (r.stage === 'mappingReview') {
            <p class="gx-alert" role="status"><mat-icon aria-hidden="true">fact_check</mat-icon><span>The AI has read this book. {{ r.answersToCheck
              ? r.answersToCheck + (r.answersToCheck === 1 ? ' answer needs' : ' answers need') + ' a person to confirm which question it belongs to before marking.'
              : 'Every answer is settled; it waits to be sent for marking.' }}
              <a [routerLink]="['/evaluations', r.answerBookId, 'answers']">Check the answers</a></span></p>
          }
          @if (r.problems.length) {
            <div class="gx-alert" [class.error]="r.stage === 'needsCorrection'"><mat-icon aria-hidden="true">rule</mat-icon><div>
              <strong>{{ r.stage === 'needsCorrection' ? 'The automated checks found problems. Correct them and evaluate again, or accept them with a reason.' : 'The automated checks found:' }}</strong>
              <ul class="problems">@for (p of r.problems; track $index) { <li>{{ p }}</li> }</ul>
              @if (r.checksAcceptedBy) { <span class="gx-small">Accepted by {{ r.checksAcceptedBy }}: {{ r.checksNote }}</span> }</div></div>
          }
          @if (r.lastRejection; as j) {
            <p class="gx-alert" [class.error]="r.stage === 'returned'"><mat-icon aria-hidden="true">undo</mat-icon><span>Sent back by Physical Examination Control ({{ j.reviewer }}, {{ j.at | date: 'd MMM y, h:mm a' }}): {{ j.reason }}
              @if (r.stage === 'returned') { Correct the book and evaluate it again. }</span></p>
          }
          @if (r.pagesWithheld.length) { <p class="gx-alert"><mat-icon aria-hidden="true">visibility_off</mat-icon>Page {{ r.pagesWithheld.join(', ') }} was not given to the AI, because the candidate's details or the barcode on it could not be covered. Physical Examination Control reads it.</p> }
          @if (r.comment && r.totalMarks !== null) { <div><h3>Comment from Physical Examination Control</h3><p>{{ r.comment }}</p></div> }
        </section>

        @for (p of r.parts; track $index) {
          <section class="gx-card">
            <div class="gx-card-head"><div><h2>{{ p.title }}</h2><p class="gx-muted gx-small">{{ p.attemptRule }}</p></div>
              <strong>{{ p.marks !== null ? (p.marks | number: '1.0-2') + ' of ' : 'Out of ' }}{{ p.maximumMarks | number: '1.0-2' }}</strong></div>
            @for (q of p.questions; track q.id) {
              <article>
                <div class="question"><div><h3>Question {{ q.number }}</h3><p>{{ q.text }}</p></div>
                  <dl class="marks">
                    <div><dt>Marks</dt><dd>@if (q.mark) { <strong>{{ q.mark.marks | number: '1.0-2' }}</strong> } @else { <span class="gx-muted">Not yet,</span> }<span class="gx-muted">of {{ q.maximumMarks | number: '1.0-2' }}</span></dd></div>
                    @if (q.recommendation) { <div><dt>AI</dt><dd>{{ q.recommendation.recommendedMarks | number: '1.0-2' }}</dd></div> }
                  </dl></div>
                @if (q.mark?.counts === false) { <p class="gx-muted gx-small">Not counted: more questions were answered than asked for, and the best ones count.</p> }
                @if (q.mark?.reason) { <p><strong>Reason for the mark:</strong> {{ q.mark!.reason }}</p> }
                @if (q.mark?.feedback) { <p><strong>Feedback:</strong> {{ q.mark!.feedback }}</p> }
                @if (q.recommendation; as rec) { <details [open]="printing() || null"><summary>Answer, AI marks and reasons</summary><gx-recommendation [value]="rec" [showFeedback]="!q.mark?.feedback" /></details> }
              </article>
            }
          </section>
        }

        @if (r.unmatched.length) {
          <section class="gx-card gx-card-pad"><h2>Writing the AI could not place</h2>
            <p class="gx-muted gx-small">These lines were not matched to any question, so no marks were recommended for them. Physical Examination Control decides.</p>
            <ul>@for (u of r.unmatched; track $index) { <li><strong>Page {{ u.page }}:</strong> {{ u.transcript }}<div class="gx-muted gx-small">{{ u.note }}</div></li> }</ul></section>
        }
        @if (r.evaluatedAt) { <p class="gx-muted gx-small">Evaluated {{ r.evaluatedAt | date: 'd MMM y, h:mm a' }} by {{ r.engine }}, from pages {{ r.pagesSent.join(', ') }}. The first page and the barcodes were not sent.</p> }
      </div>
    } @else { <div class="gx-card"><gx-state icon="hourglass_empty" heading="Loading…" /></div> }
  `,
  styles: `
    .head { display: flex; justify-content: space-between; flex-wrap: wrap; gap: 12px; margin-bottom: 18px; }
    .totals { display: flex; flex-wrap: wrap; gap: 12px 40px; margin: 20px 0 16px; }
    .total { display: grid; gap: 2px; } .total strong { font-size: 30px; line-height: 1.1; font-variant-numeric: tabular-nums; } .total small { font-size: 15px; font-weight: 500; color: var(--gx-muted); }
    .total span { font-size: 13px; color: var(--gx-muted); } .total.ai strong { font-size: 22px; color: var(--gx-muted); }
    .gx-alert { margin: 0 0 8px; }
    h3 { margin: 0 0 4px; font-size: 15px; font-weight: 650; }
    article { display: grid; gap: 10px; padding: 16px 20px; border-top: 1px solid var(--gx-line); break-inside: avoid-page; }
    .question { display: flex; justify-content: space-between; gap: 24px; } .question p { max-width: 75ch; white-space: pre-line; }
    .marks { display: flex; gap: 20px; margin: 0; white-space: nowrap; text-align: right; } .marks dt { font-size: 13px; color: var(--gx-muted); } .marks dd span { margin-left: 3px; } .marks dd { margin: 0; font-variant-numeric: tabular-nums; }
    summary { cursor: pointer; color: var(--gx-primary); font-weight: 550; } details[open] summary { margin-bottom: 12px; }
    ul.problems { margin: 6px 0; gap: 2px; }
    ul { margin: 12px 0 0; padding-left: 18px; display: grid; gap: 8px; }
    @media (max-width: 640px) { .question { flex-direction: column; gap: 8px; } }
  `,
})
export class EvaluationReportView {
  private readonly api = inject(EvaluationsApi);
  private readonly dialogs = inject(DialogService);
  private readonly forms = inject(FormDialogs);
  private readonly notify = inject(NotificationService);
  private readonly breadcrumb = inject(BreadcrumbService);
  readonly bookId = input.required<number>();

  protected readonly canRun = inject(AuthService).can(Permissions.evaluationsRun);
  protected readonly busyStages = AI_BUSY;
  protected readonly busy = signal(false);
  protected readonly printing = signal(false);
  protected readonly report = rxResource({ params: () => this.bookId() || undefined, stream: ({ params }) => this.api.report(params) });
  private timer?: ReturnType<typeof setTimeout>;

  constructor() {
    effect(() => {
      const r = this.report.hasValue() ? this.report.value() : null;
      untracked(() => {
        clearTimeout(this.timer);
        this.breadcrumb.current.set(r?.code ?? null);
        if (r && AI_BUSY.includes(r.stage)) this.timer = setTimeout(() => this.report.reload(), POLL_MS);
      });
    });
    const app = inject(ApplicationRef);
    const opened = () => { this.printing.set(true); app.tick(); }, closed = () => this.printing.set(false);
    window.addEventListener('beforeprint', opened);
    window.addEventListener('afterprint', closed);
    inject(DestroyRef).onDestroy(() => {
      clearTimeout(this.timer);
      this.breadcrumb.current.set(null);
      window.removeEventListener('beforeprint', opened);
      window.removeEventListener('afterprint', closed);
    });
  }

  protected message(e: unknown): string { return ApiError.from(e).message; }
  protected notReady(e: unknown): boolean { return ApiError.from(e).status === 404; }

  /** The `beforeprint` listener opens every answer, so the printed report is complete. */
  protected print(): void { setTimeout(() => window.print()); }

  protected run(r: EvaluationReport): void {
    const start = () => {
      this.busy.set(true);
      this.api.run(r.answerBookId).pipe(finalize(() => this.busy.set(false))).subscribe(() => { this.notify.success('The AI evaluation has been requested.'); this.report.reload(); });
    };
    if (r.stage === 'notEvaluated' || r.stage === 'failed') return start();
    this.dialogs.confirm({ title: `Evaluate ${r.code} again?`, confirm: 'Evaluate again', message: 'The AI reads the book again from the start, and the answers are checked and marked anew. The new recommendations replace the ones shown; the earlier readings and recommendations are kept in the records.' }).subscribe(start);
  }

  /** The problems stay recorded with the reason; the book then goes to Physical Examination Control. */
  protected acceptChecks(r: EvaluationReport): void {
    this.forms.open<void>({
      title: `Accept the checks on ${r.code}`, submit: 'Accept and send',
      note: 'Accept only if the problems do not affect the marks. Physical Examination Control sees your reason beside them.',
      fields: [{ key: 'reason', label: 'Reason', type: 'textarea', required: true, maxLength: 1000 }],
      save: v => this.api.acceptChecks(r.answerBookId, String(v['reason']).trim()),
    }).subscribe(() => { this.notify.success(`${r.code} was sent to Physical Examination Control.`); this.report.reload(); });
  }
}

/** The report on its own page, for people who do not work on the scans. */
@Component({ selector: 'gx-evaluation-report-page', imports: [EvaluationReportView], template: `<gx-evaluation-report [bookId]="id()" />` })
export class EvaluationReportPage {
  readonly id = input.required({ transform: numberAttribute });
}

/** The same report as a tab of the answer book. */
@Component({ selector: 'gx-book-evaluation', imports: [EvaluationReportView], template: `<gx-evaluation-report [bookId]="context.id()" />` })
export class BookEvaluation {
  protected readonly context = inject(BookContext);
}
