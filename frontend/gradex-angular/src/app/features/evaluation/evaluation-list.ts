import { DatePipe, DecimalPipe, PercentPipe } from '@angular/common';
import { Component, inject, signal } from '@angular/core';
import { rxResource, toSignal } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIcon } from '@angular/material/icon';
import { MatSelectModule } from '@angular/material/select';
import { Router, RouterLink } from '@angular/router';
import { catchError, finalize, of } from 'rxjs';
import { ExaminationsApi } from '../../core/api/academic.services';
import { EvaluationListItem, EvaluationStage } from '../../core/api/evaluation.models';
import { EvaluationsApi } from '../../core/api/evaluation.services';
import { AuthService } from '../../core/auth/auth.service';
import { Permissions } from '../../core/auth/permissions';
import { NotificationService } from '../../core/ui/notification.service';
import { Can } from '../../shared/can.directive';
import { FormDialogs } from '../../shared/form-dialog';
import { Cell, Column, DataTable } from '../../shared/data-table';
import { PageHeader } from '../../shared/page-header';
import { PagedList } from '../../shared/paged-list';
import { SearchField } from '../../shared/search-field';
import { STAGES, StageChip } from './evaluation-ui';

/** Every handed-over answer book: where its evaluation stands, and its marks once Physical Examination Control has approved them. */
@Component({
  selector: 'gx-evaluation-list',
  imports: [PageHeader, DataTable, Cell, SearchField, StageChip, Can, DatePipe, DecimalPipe, PercentPipe, RouterLink, MatButtonModule, MatIcon, MatFormFieldModule, MatSelectModule],
  template: `
    <gx-page-header heading="AI evaluation" description="The AI reads each student's answers and finds the question each one belongs to. A person checks the answers it is unsure of; then the AI recommends marks from the approved answer key and rubric. Automated checks follow, and Physical Examination Control approves the marks or sends the book back.">
      <button mat-stroked-button type="button" (click)="refresh()"><mat-icon>refresh</mat-icon>Refresh</button>
      <button *gxCan="P.evaluationsConfigure" mat-stroked-button type="button" (click)="settings()"><mat-icon>tune</mat-icon>Settings</button>
      <button *gxCan="P.evaluationsRun" mat-flat-button type="button" [disabled]="busy() || !canRun()" (click)="runWaiting()"><mat-icon>play_arrow</mat-icon>Evaluate waiting books</button>
    </gx-page-header>

    @if (service.hasValue() ? service.value() : null; as s) {
      @if (!s.configured) {
        <p class="gx-alert setup" role="status"><mat-icon aria-hidden="true">key_off</mat-icon><span><strong>The AI service is not set up on this server.</strong>
          Books wait here until a server administrator adds the API key (see the README).</span></p>
      }
      <section class="stages" aria-label="Books at each stage">
        @for (c of s.stages; track c.stage) {
          <button type="button" class="gx-card stage" [class.active]="list.query()['stage'] === c.stage" [attr.aria-pressed]="list.query()['stage'] === c.stage"
            [class.attention]="c.count > 0 && (c.stage === 'mappingReview' || c.stage === 'failed' || c.stage === 'needsCorrection' || c.stage === 'returned')"
            (click)="list.update({ stage: list.query()['stage'] === c.stage ? null : c.stage })"><strong>{{ c.count | number }}</strong><span class="gx-small">{{ labels[c.stage].short }}</span></button>
        }
      </section>
      <p class="gx-muted gx-small rule">Answers the AI reads or ties to a question with less than {{ s.reliableConfidence | percent }} confidence wait for a person in <em>Answers to check</em>.</p>
    }

    <section class="gx-card">
      <div class="gx-filters">
        <gx-search class="grow" [label]="seesCandidates ? 'Search code, roll number or candidate' : 'Search answer book code'" [value]="list.query()['search']" (search)="list.update({ search: $event })" />
        <mat-form-field subscriptSizing="dynamic"><mat-label>Examination</mat-label>
          <mat-select [value]="list.query()['examinationId'] ?? ''" (valueChange)="list.update({ examinationId: $event })" panelWidth="">
            <mat-option value="">All examinations</mat-option>
            @for (e of examinations(); track e.id) { <mat-option [value]="e.id + ''">{{ e.code }}</mat-option> }
          </mat-select></mat-form-field>
        <mat-form-field subscriptSizing="dynamic"><mat-label>Stage</mat-label>
          <mat-select [value]="list.query()['stage'] ?? ''" (valueChange)="list.update({ stage: $event })" panelWidth="">
            <mat-option value="">Any stage</mat-option>
            @for (s of stages; track s) { <mat-option [value]="s">{{ labels[s].label }}</mat-option> }
          </mat-select></mat-form-field>
        @if (list.filtered()) { <button mat-button type="button" (click)="list.clear()">Clear filters</button> }
      </div>
      <gx-data-table label="Evaluations" [list]="list" [columns]="columns" emptyText="No answer book has been handed over for evaluation yet" [clickable]="true" (rowClick)="open($event)">
        <ng-template gxCell="code" let-e><a class="gx-code gx-nowrap" [routerLink]="['/evaluations', e.answerBookId]" (click)="$event.stopPropagation()">{{ e.code }}</a></ng-template>
        <ng-template gxCell="rollNumber" let-e>{{ e.rollNumber }}<div class="gx-muted gx-small">{{ e.candidate }}</div></ng-template>
        <ng-template gxCell="subject" let-e>{{ e.subjectCode }} {{ e.subjectName }}<div class="gx-muted gx-small">{{ e.examinationCode }} · paper {{ e.paperType }}</div></ng-template>
        <ng-template gxCell="stage" let-e><gx-evaluation-stage [stage]="e.stage" />
          @if (e.error) { <div class="gx-small bad">{{ e.error }}</div> }
          @else if (e.stage === 'mappingReview') { <a class="gx-small" [routerLink]="['/evaluations', e.answerBookId, 'answers']" (click)="$event.stopPropagation()">{{ e.answersToCheck }} {{ e.answersToCheck === 1 ? 'answer' : 'answers' }} to check</a> }
          @else if (e.stage === 'needsCorrection') { <a class="gx-small" [routerLink]="['/evaluations', e.answerBookId]" (click)="$event.stopPropagation()">{{ e.problems }} {{ e.problems === 1 ? 'problem' : 'problems' }} found by the checks</a> }
          @else if (e.needsReview && e.stage !== 'approved') { <div class="gx-small gx-muted">{{ e.needsReview }} {{ e.needsReview === 1 ? 'answer needs' : 'answers need' }} a closer look</div> }</ng-template>
        <ng-template gxCell="reviewer" let-e>{{ e.reviewer ?? '–' }}@if (e.reviewer) { <div class="gx-muted gx-small">{{ e.marked }} of {{ e.questions }} questions checked</div> }</ng-template>
        <ng-template gxCell="totalMarks" let-e>@if (e.totalMarks !== null) { <strong>{{ e.totalMarks | number: '1.0-2' }}</strong> of {{ e.maximumMarks | number: '1.0-2' }} } @else { <span class="gx-muted">Not approved</span> }</ng-template>
        <ng-template gxCell="completedAt" let-e>{{ e.completedAt ? (e.completedAt | date: 'd MMM y, h:mm a') : '–' }}</ng-template>
      </gx-data-table>
    </section>
  `,
  styles: `
    .setup { margin: 0 0 16px; } .bad { color: var(--gx-error-text); max-width: 36ch; }
    .stages { display: grid; grid-template-columns: repeat(5, minmax(0, 1fr)); gap: 12px; margin-bottom: 16px; }
    @media (max-width: 700px) { .stages { grid-template-columns: repeat(2, minmax(0, 1fr)); } }
    .stage { display: grid; gap: 2px; padding: 12px 14px; text-align: left; font: inherit; color: inherit; cursor: pointer; }
    .stage:hover { background: var(--gx-hover); } .stage.active { outline: 2px solid var(--gx-accent); outline-offset: -1px; }
    .stage strong { font-size: 22px; font-variant-numeric: tabular-nums; } .stage span { color: var(--gx-muted); }
    .stage.attention { border-left: 4px solid var(--gx-tangerine); } .rule { margin: -6px 0 16px; }
  `,
})
export class EvaluationList {
  private readonly api = inject(EvaluationsApi);
  private readonly router = inject(Router);
  private readonly notify = inject(NotificationService);
  protected readonly P = Permissions;
  protected readonly labels = STAGES;
  protected readonly stages = Object.keys(STAGES) as EvaluationStage[];
  protected readonly seesCandidates = inject(AuthService).can(Permissions.candidatesView);
  protected readonly busy = signal(false);
  protected readonly examinations = toSignal(inject(ExaminationsApi).options().pipe(catchError(() => of([]))), { initialValue: [] });
  protected readonly service = rxResource({
    params: () => ({ examinationId: this.list.query()['examinationId'] }), stream: ({ params }) => this.api.service(params),
  });
  private readonly dialogs = inject(FormDialogs);
  protected readonly list = new PagedList<EvaluationListItem>(q => this.api.list(q));
  protected readonly columns: Column[] = [
    { key: 'code', label: 'Answer book' }, ...(this.seesCandidates ? [{ key: 'rollNumber', label: 'Candidate' }] : []), { key: 'subject', label: 'Paper' },
    { key: 'stage', label: 'Stage' }, { key: 'reviewer', label: 'Physical Control' }, { key: 'totalMarks', label: 'Marks', align: 'end' }, { key: 'completedAt', label: 'AI finished' },
  ];

  protected canRun(): boolean {
    return this.service.hasValue() && this.service.value().configured && (this.service.value().stages.find(s => s.stage === 'notEvaluated')?.count ?? 0) > 0;
  }

  /** The options are loaded when the dialog opens. */
  protected settings(): void {
    this.api.settings().subscribe(s => this.dialogs.open({
      title: 'Evaluation settings', submit: 'Save settings',
      note: 'AI results below the confidence you set go to a person: answers it is unsure of are checked before marking, and marks it is unsure of are pointed out to Physical Examination Control.',
      fields: [
        { key: 'percent', label: 'Reliable confidence (%)', type: 'number', value: Math.round(s.reliableConfidence * 100), required: true, min: 50, max: 99,
          hint: 'Between 50 and 99. Higher sends more to a person.' },
        { key: 'autoConfirmMappings', label: 'Confirm answers the AI is sure of without a person', type: 'toggle', value: s.autoConfirmMappings,
          hint: 'Off: a person confirms the question of every answer before it is marked.' },
      ],
      save: v => this.api.saveSettings({ reliableConfidence: Number(v['percent']) / 100, autoConfirmMappings: !!v['autoConfirmMappings'] }),
    }).subscribe(() => { this.notify.success('Evaluation settings saved.'); this.service.reload(); }));
  }
  protected refresh(): void { this.service.reload(); this.list.reload(); }
  protected open(e: EvaluationListItem): void { void this.router.navigate(['/evaluations', e.answerBookId]); }

  protected runWaiting(): void {
    this.busy.set(true);
    this.api.runWaiting().pipe(finalize(() => this.busy.set(false))).subscribe(({ queued }) => {
      this.notify.success(queued ? `${queued} answer ${queued === 1 ? 'book' : 'books'} sent to the AI.` : 'No book is waiting for the AI.');
      this.refresh();
    });
  }
}
