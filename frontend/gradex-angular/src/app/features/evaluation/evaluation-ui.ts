import { DecimalPipe, PercentPipe } from '@angular/common';
import { Component, computed, input } from '@angular/core';
import { MatIcon } from '@angular/material/icon';
import { EvaluationStage, Recommendation } from '../../core/api/evaluation.models';
import { StatusChip, Tone } from '../../shared/status-chip';

/** In the order a book goes through them. */
export const STAGES: Record<EvaluationStage, { label: string; short: string; tone: Tone }> = {
  notEvaluated: { label: 'Not evaluated yet', short: 'Not evaluated', tone: 'neutral' },
  reading: { label: 'AI is reading the handwriting', short: 'Reading', tone: 'info' },
  mappingReview: { label: 'Answers to check', short: 'Answers to check', tone: 'warn' },
  aiMarking: { label: 'AI is marking', short: 'AI marking', tone: 'info' },
  failed: { label: 'AI evaluation failed', short: 'Failed', tone: 'bad' },
  needsCorrection: { label: 'Automated checks found problems', short: 'Needs correction', tone: 'bad' },
  awaitingApproval: { label: 'Waiting for Physical Examination Control', short: 'Awaiting approval', tone: 'warn' },
  underReview: { label: 'Physical Examination Control is checking', short: 'Under review', tone: 'info' },
  returned: { label: 'Sent back by Physical Examination Control', short: 'Returned', tone: 'bad' },
  approved: { label: 'Approved, marks final', short: 'Approved', tone: 'good' },
};
/** The stages in which the AI is still busy with a book. */
export const AI_BUSY: EvaluationStage[] = ['reading', 'aiMarking'];

@Component({
  selector: 'gx-evaluation-stage',
  imports: [StatusChip],
  template: `<gx-status [tone]="info().tone">{{ info().label }}</gx-status>`,
})
export class StageChip {
  readonly stage = input.required<EvaluationStage>();
  protected readonly info = computed(() => STAGES[this.stage()]);
}

/** What the AI read for one question, its marks for each rubric point with the reason, and its feedback for the student. */
@Component({
  selector: 'gx-recommendation',
  imports: [DecimalPipe, PercentPipe, MatIcon],
  template: `
    @let r = value();
    @if (r.needsReview) { <p class="gx-alert"><mat-icon aria-hidden="true">visibility</mat-icon><span><strong>Look at this one yourself.</strong> {{ r.reviewReason }}</span></p> }
    @if (r.isAnswered) {
      <div class="answer">
        <h4>Student's answer, as read by the AI @if (r.pages.length) { <span class="gx-muted">(page {{ r.pages.join(', ') }})</span> }</h4>
        <blockquote>{{ r.transcript }}</blockquote>
      </div>
    } @else { <p class="gx-muted">The AI found no answer to this question.</p> }
    @if (r.criteria.length) {
      <div class="gx-scroll"><table class="gx-table">
        <thead><tr><th>Rubric point</th><th class="end">Marks</th><th>Why</th></tr></thead>
        <tbody>@for (c of r.criteria; track $index) {
          <tr><td>{{ c.description }}</td><td class="end gx-nowrap">{{ c.marks | number: '1.0-2' }} of {{ c.maximumMarks | number: '1.0-2' }}</td><td>{{ c.reason }}</td></tr>
        }</tbody>
      </table></div>
    }
    @if (r.reasoning) { <div><h4>Reason for the marks</h4><p>{{ r.reasoning }}</p></div> }
    @if (r.feedback && showFeedback()) { <div><h4>Suggested feedback for the student</h4><p>{{ r.feedback }}</p></div> }
    @if (r.isAnswered) {
      <p class="gx-muted gx-small">AI confidence: reading {{ r.readingConfidence | percent }}, matching to the question {{ r.mappingConfidence | percent }}, marking {{ r.markingConfidence | percent }}.</p>
    }
  `,
  styles: `
    :host { display: grid; grid-template-columns: minmax(0, 1fr); gap: 14px; }
    h4 { margin: 0 0 4px; font-size: 14px; font-weight: 650; } h4 span { font-weight: 400; }
    blockquote { margin: 0; padding: 12px 14px; background: var(--gx-soft); border-radius: 6px; white-space: pre-wrap; overflow-wrap: anywhere; }
    p { white-space: pre-line; max-width: 80ch; }
    .gx-table th:first-child, .gx-table td:first-child { padding-left: 0; }
  `,
})
export class RecommendationView {
  readonly value = input.required<Recommendation>();
  readonly showFeedback = input(true);
}
