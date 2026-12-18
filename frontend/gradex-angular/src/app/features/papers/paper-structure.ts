import { NgTemplateOutlet } from '@angular/common';
import { Component, inject, input, output } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIcon } from '@angular/material/icon';
import { Observable, switchMap } from 'rxjs';
import { AnswerType, PaperPart, PaperVersion, Question } from '../../core/api/academic.models';
import { PapersApi } from '../../core/api/academic.services';
import { NotificationService } from '../../core/ui/notification.service';
import { DialogService } from '../../shared/dialogs';
import { Field, FormDialogs } from '../../shared/form-dialog';
import { StateMessage } from '../../shared/state-message';

export const ANSWER_TYPES: Record<AnswerType, string> = { short: 'Short answer', long: 'Long answer', numerical: 'Numerical', diagram: 'Diagram or drawing' };
const MAXIMUM_DEPTH = 3;

/** Parts, questions and subquestions of one paper version. */
@Component({
  selector: 'gx-paper-structure',
  imports: [NgTemplateOutlet, StateMessage, MatButtonModule, MatIcon],
  template: `
    <div class="gx-stack">
      @if (version().instructions) { <section class="gx-card gx-card-pad"><h2>Instructions</h2><p class="text">{{ version().instructions }}</p></section> }
      @if (version().status === 'draft') {
        @if (version().issues.length) {
          <div class="gx-alert"><mat-icon>rule</mat-icon><div><strong>Before this version can be submitted for approval:</strong><ul>@for (issue of version().issues; track issue) { <li>{{ issue }}</li> }</ul></div></div>
        } @else { <p class="gx-alert info"><mat-icon>check_circle</mat-icon>The marks and attempt rules add up. This version can be submitted for approval.</p> }
      }
      @for (part of version().parts; track part.id) {
        <section class="gx-card">
          <div class="gx-card-head">
            <div><h2>{{ part.title }}</h2><p class="gx-muted gx-small">{{ part.attemptRule }}. {{ part.maximumMarks }} marks.</p></div>
            @if (editable()) {
              <div class="gx-row">
                <button mat-stroked-button type="button" (click)="addQuestion(part)"><mat-icon>add</mat-icon>Add questions</button>
                <button mat-icon-button type="button" [attr.aria-label]="'Edit ' + part.title" (click)="editPart(part)"><mat-icon>edit</mat-icon></button>
                <button mat-icon-button type="button" [attr.aria-label]="'Delete ' + part.title" (click)="removePart(part)"><mat-icon>delete</mat-icon></button>
              </div>
            }
          </div>
          @if (part.instructions) { <p class="text note">{{ part.instructions }}</p> }
          <ng-container [ngTemplateOutlet]="questions" [ngTemplateOutletContext]="{ $implicit: part.questions, part, depth: 1 }" />
          @if (!part.questions.length) { <gx-state icon="quiz" heading="No questions in this part yet" /> }
        </section>
      } @empty { <div class="gx-card"><gx-state icon="segment" heading="No parts yet" message="A paper is made of parts, for example Part I: Short Questions." /></div> }
      @if (editable()) { <div><button mat-stroked-button type="button" (click)="editPart()"><mat-icon>add</mat-icon>Add part</button></div> }
    </div>

    <ng-template #questions let-list let-part="part" let-depth="depth">
      @for (q of list; track q.id; let first = $first; let i = $index) {
        @if (q.choiceGroup && !first && list[i - 1].choiceGroup === q.choiceGroup) { <div class="or" [style.padding-left.px]="20 + (depth - 1) * 28">or</div> }
        <div class="question" [class.joined]="q.choiceGroup && !first && list[i - 1].choiceGroup === q.choiceGroup" [style.padding-left.px]="20 + (depth - 1) * 28">
          <strong class="number">{{ depth === 1 ? q.number + '.' : '(' + q.number + ')' }}</strong>
          <div class="body">
            <p class="text">{{ q.text }}</p>
            <p class="gx-muted gx-small">{{ q.children.length ? q.attemptRule : typeName(q) }}{{ q.isCompulsory ? ' · Compulsory' : '' }}{{ q.choiceGroup ? ' · ' + (q.choiceGroup.startsWith('Choice') ? q.choiceGroup : 'Choice ' + q.choiceGroup) : '' }}
              @if (q.sourcePage) { · <button type="button" class="gx-link page" (click)="showPage.emit(q.sourcePage)" [attr.aria-label]="'Show page ' + q.sourcePage + ' of the original, where question ' + q.fullNumber + ' is'">page {{ q.sourcePage }}</button> }
              @if (q.confidence !== null && q.confidence < 0.85) { · read with {{ percent(q.confidence) }} certainty }</p>
            @if (q.reviewReason && version().status === 'draft') {
              <p class="review gx-small"><mat-icon aria-hidden="true">flag</mat-icon><span><strong>Check against the original:</strong> {{ q.reviewReason }}</span>
                @if (editable()) { <button mat-button type="button" (click)="verify(q)">Mark as checked</button> }</p>
            }
          </div>
          <span class="marks gx-nowrap">{{ q.maximumMarks }} {{ q.maximumMarks === 1 ? 'mark' : 'marks' }}</span>
          @if (editable()) {
            <div class="tools">
              @if (depth < maximumDepth) { <button mat-icon-button type="button" [attr.aria-label]="'Add subquestions to question ' + q.fullNumber" (click)="addQuestion(part, q)"><mat-icon>playlist_add</mat-icon></button> }
              <button mat-icon-button type="button" [attr.aria-label]="'Edit question ' + q.fullNumber" (click)="editQuestion(part, q)"><mat-icon>edit</mat-icon></button>
              <button mat-icon-button type="button" [attr.aria-label]="'Delete question ' + q.fullNumber" (click)="removeQuestion(q)"><mat-icon>delete</mat-icon></button>
            </div>
          }
        </div>
        @if (q.children.length) { <ng-container [ngTemplateOutlet]="questions" [ngTemplateOutletContext]="{ $implicit: q.children, part, depth: depth + 1 }" /> }
      }
    </ng-template>
  `,
  styles: `
    .text { white-space: pre-wrap; overflow-wrap: anywhere; }
    h2 + .text { margin-top: 8px; }
    .note { padding: 0 20px 14px; color: var(--gx-muted); }
    ul { margin: 6px 0 0; padding-left: 18px; }
    .question { display: flex; gap: 12px; align-items: flex-start; padding: 12px 12px 12px 20px; border-top: 1px solid var(--gx-line); }
    .question.joined { border-top: 0; padding-top: 4px; }
    .or { padding: 0 20px; color: var(--gx-muted); font-size: 13px; font-weight: 600; }
    .number { min-width: 26px; }
    .body { flex: 1; min-width: 0; }
    .marks { font-variant-numeric: tabular-nums; font-weight: 600; padding-right: 8px; }
    .tools { display: flex; margin: -8px 0; }
    .review { display: flex; flex-wrap: wrap; align-items: center; gap: 4px 8px; margin: 6px 0 0; padding: 4px 4px 4px 8px; border-radius: 6px; background: var(--gx-warning-bg); color: var(--gx-warning-text); }
    .review mat-icon { font-size: 17px; width: 17px; height: 17px; } .review span { flex: 1 1 240px; }
    .page { font-size: inherit; }
    @media (max-width: 720px) { .question { flex-wrap: wrap; } .tools { margin: 0 0 0 auto; } }
  `,
})
export class PaperStructure {
  private readonly api = inject(PapersApi);
  private readonly forms = inject(FormDialogs);
  private readonly dialogs = inject(DialogService);
  private readonly notify = inject(NotificationService);
  readonly version = input.required<PaperVersion>();
  readonly editable = input(false);
  readonly changed = output<void>();
  /** Asks the page to show this page of the original. */
  readonly showPage = output<number>();
  protected percent(value: number): string { return `${Math.round(value * 100)}%`; }
  protected verify(q: Question): void { this.done(this.api.verifyQuestion(q.id, q.rowVersion), `Question ${q.fullNumber} marked as checked.`); }
  protected typeName(q: Question): string { return ANSWER_TYPES[q.answerType]; }
  protected readonly maximumDepth = MAXIMUM_DEPTH;

  protected editPart(part?: PaperPart): void {
    const { id } = this.version();
    this.done(this.forms.open<unknown>({
      title: part ? 'Edit part' : 'Add part', submit: part ? 'Save changes' : 'Add part',
      fields: [
        { key: 'title', label: 'Part title', value: part?.title, required: true, maxLength: 200, hint: 'For example Part I: Short Questions.' },
        { key: 'maximumMarks', label: 'Maximum marks', type: 'number', value: part?.maximumMarks, required: true, min: 0.25, max: 1000 },
        { key: 'attemptCount', label: 'Questions to attempt', type: 'number', value: part?.attemptCount, min: 1, hint: 'Leave empty to attempt all. Alternatives count as one question.' },
        { key: 'instructions', label: 'Instructions', type: 'textarea', value: part?.instructions, maxLength: 2000 },
      ],
      save: v => part ? this.api.updatePart(part.id, { ...v, rowVersion: part.rowVersion }) : this.api.addPart(id, v),
    }), 'Part saved.');
  }

  protected addQuestion(part: PaperPart, parent?: Question): void {
    const siblings = parent ? parent.children : part.questions;
    this.done(this.forms.open<unknown>({
      title: parent ? `Add subquestions to question ${parent.fullNumber}` : `Add questions to ${part.title}`, submit: 'Add',
      fields: [
        ...this.fields({ number: nextNumber(siblings, !!parent), maximumMarks: siblings.at(-1)?.maximumMarks, answerType: siblings.at(-1)?.answerType }, parent ? 2 : 1),
        { key: 'count', label: 'How many to add', type: 'number', value: 1, required: true, min: 1, max: 50, hint: 'Adds several with the same marks, numbered in order. Then edit each text.' },
      ],
      save: v => this.api.addQuestion(part.id, { ...v, parentId: parent?.id }),
    }), 'Questions added.');
  }

  protected editQuestion(part: PaperPart, q: Question): void {
    this.done(this.forms.open<unknown>({
      title: `Edit question ${q.fullNumber}`, submit: 'Save changes', fields: this.fields(q, 1),
      save: v => this.api.updateQuestion(q.id, { ...v, partId: part.id, rowVersion: q.rowVersion }),
    }), 'Question saved.');
  }

  private fields(q: Partial<Question>, level: number): Field[] {
    return [
      { key: 'number', label: 'Question number', value: q.number, required: true, maxLength: 10 },
      { key: 'text', label: level > 1 ? 'Subquestion text' : 'Question text', type: 'textarea', value: q.text, required: true, maxLength: 4000, error: 'Enter the question text.' },
      { key: 'answerType', label: 'Type of answer', type: 'select', value: q.answerType ?? 'short', required: true, options: Object.entries(ANSWER_TYPES).map(([value, label]) => ({ value, label })) },
      { key: 'maximumMarks', label: 'Maximum marks', type: 'number', value: q.maximumMarks, required: true, min: 0, max: 1000 },
      { key: 'choiceGroup', label: 'Choice label', value: q.choiceGroup, maxLength: 20, hint: 'Questions with the same label are alternatives: the candidate answers one of them.' },
      { key: 'attemptCount', label: 'Subquestions to attempt', type: 'number', value: q.attemptCount, min: 1, hint: 'Leave empty to attempt all, or if there are none.' },
      { key: 'isCompulsory', label: 'Compulsory', type: 'toggle', value: q.isCompulsory, hint: 'Must be attempted even when the part offers a choice.' },
    ];
  }

  protected removePart(part: PaperPart): void {
    this.done(this.dialogs.confirm({ title: `Delete ${part.title}?`, message: 'The part and all its questions will be deleted from this draft.', confirm: 'Delete part', destructive: true })
      .pipe(switchMap(() => this.api.deletePart(part.id))), 'Part deleted.');
  }
  protected removeQuestion(q: Question): void {
    this.done(this.dialogs.confirm({ title: `Delete question ${q.fullNumber}?`, message: q.children.length ? 'Its subquestions will be deleted too.' : 'It will be deleted from this draft.', confirm: 'Delete question', destructive: true })
      .pipe(switchMap(() => this.api.deleteQuestion(q.id))), 'Question deleted.');
  }

  private done(action: Observable<unknown>, message: string): void {
    action.subscribe({ next: () => { this.notify.success(message); this.changed.emit(); }, error: () => this.changed.emit() }); // the interceptor reports errors
  }
}

/** "7" is followed by "8" and "b" by "c"; an empty list starts at "1" or, for subquestions, "a". */
export function nextNumber(siblings: { number: string }[], isSubquestion: boolean): string {
  const last = siblings.at(-1)?.number;
  if (!last) return isSubquestion ? 'a' : '1';
  if (/^\d+$/.test(last)) return String(Number(last) + 1);
  return /^[a-y]$/i.test(last) ? String.fromCharCode(last.charCodeAt(0) + 1) : '';
}
