import { DatePipe, DecimalPipe } from '@angular/common';
import { Component, inject, signal } from '@angular/core';
import { rxResource, toSignal } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIcon } from '@angular/material/icon';
import { MatSelectModule } from '@angular/material/select';
import { Router, RouterLink } from '@angular/router';
import { catchError, finalize, of } from 'rxjs';
import { ExaminationsApi } from '../../core/api/academic.services';
import { EvaluationListItem, EvaluationService, EvaluationStage } from '../../core/api/evaluation.models';
import { EvaluationsApi } from '../../core/api/evaluation.services';
import { AuthService } from '../../core/auth/auth.service';
import { Permissions } from '../../core/auth/permissions';
import { NotificationService } from '../../core/ui/notification.service';
import { Can } from '../../shared/can.directive';
import { Cell, Column, DataTable } from '../../shared/data-table';
import { PageHeader } from '../../shared/page-header';
import { PagedList } from '../../shared/paged-list';
import { SearchField } from '../../shared/search-field';
import { STAGES, StageChip } from './evaluation-ui';

/** Every handed-over answer book: where its evaluation stands, and its marks once the examiner has confirmed them. */
@Component({
  selector: 'gx-evaluation-list',
  imports: [PageHeader, DataTable, Cell, SearchField, StageChip, Can, DatePipe, DecimalPipe, RouterLink, MatButtonModule, MatIcon, MatFormFieldModule, MatSelectModule],
  template: `
    <gx-page-header heading="AI evaluation" description="The AI reads each student's answers, finds the question each one belongs to, and recommends marks from the approved answer key and rubric. An examiner confirms or changes every mark.">
      <button mat-stroked-button type="button" (click)="refresh()"><mat-icon>refresh</mat-icon>Refresh</button>
      <button *gxCan="P.evaluationsRun" mat-flat-button type="button" [disabled]="busy() || !canRun()" (click)="runWaiting()"><mat-icon>play_arrow</mat-icon>Evaluate waiting books</button>
    </gx-page-header>

    @if (service.hasValue() ? service.value() : null; as s) {
      @if (!s.configured) {
        <p class="gx-alert setup" role="status"><mat-icon aria-hidden="true">key_off</mat-icon><span><strong>The AI service is not set up on this server.</strong>
          Books wait here until a server administrator adds the API key (see the README). Examiners can still mark them from the scanned pages.</span></p>
      }
      <section class="stages" aria-label="Books at each stage">
        @for (c of counts(s); track c.stage) {
          <button type="button" class="gx-card stage" [class.active]="list.query()['stage'] === c.stage" [attr.aria-pressed]="list.query()['stage'] === c.stage"
            (click)="list.update({ stage: list.query()['stage'] === c.stage ? null : c.stage })"><strong>{{ c.count | number }}</strong><span class="gx-small">{{ c.label }}</span></button>
        }
      </section>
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
          @else if (e.needsReview && e.stage !== 'submitted') { <div class="gx-small gx-muted">{{ e.needsReview }} {{ e.needsReview === 1 ? 'answer needs' : 'answers need' }} a closer look</div> }</ng-template>
        <ng-template gxCell="examiner" let-e>{{ e.examiner ?? 'Not assigned' }}<div class="gx-muted gx-small">{{ e.marked }} of {{ e.questions }} questions marked</div></ng-template>
        <ng-template gxCell="totalMarks" let-e>@if (e.totalMarks !== null) { <strong>{{ e.totalMarks | number: '1.0-2' }}</strong> of {{ e.maximumMarks | number: '1.0-2' }} } @else { <span class="gx-muted">Not confirmed</span> }</ng-template>
        <ng-template gxCell="completedAt" let-e>{{ e.completedAt ? (e.completedAt | date: 'd MMM y, h:mm a') : '–' }}</ng-template>
      </gx-data-table>
    </section>
  `,
  styles: `
    .setup { margin: 0 0 16px; } .bad { color: var(--gx-error-text); max-width: 36ch; }
    .stages { display: grid; grid-template-columns: repeat(auto-fit, minmax(140px, 1fr)); gap: 12px; margin-bottom: 16px; }
    .stage { display: grid; gap: 2px; padding: 12px 14px; text-align: left; font: inherit; color: inherit; cursor: pointer; }
    .stage:hover { background: var(--gx-hover); } .stage.active { outline: 2px solid var(--gx-accent); outline-offset: -1px; }
    .stage strong { font-size: 22px; font-variant-numeric: tabular-nums; } .stage span { color: var(--gx-muted); }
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
  protected readonly service = rxResource({ stream: () => this.api.service() });
  protected readonly list = new PagedList<EvaluationListItem>(q => this.api.list(q));
  protected readonly columns: Column[] = [
    { key: 'code', label: 'Answer book' }, ...(this.seesCandidates ? [{ key: 'rollNumber', label: 'Candidate' }] : []), { key: 'subject', label: 'Paper' },
    { key: 'stage', label: 'Stage' }, { key: 'examiner', label: 'Examiner' }, { key: 'totalMarks', label: 'Marks', align: 'end' }, { key: 'completedAt', label: 'AI finished' },
  ];

  protected counts(s: EvaluationService): { stage: EvaluationStage; label: string; count: number }[] {
    return [
      { stage: 'notEvaluated', label: 'Not evaluated yet', count: s.waiting }, { stage: 'queued', label: 'Waiting for the AI', count: s.queued },
      { stage: 'running', label: 'AI is marking', count: s.running }, { stage: 'failed', label: 'Failed', count: s.failed },
      { stage: 'evaluated', label: 'Waiting for examiner', count: s.evaluated }, { stage: 'marking', label: 'Examiner is marking', count: s.marking },
      { stage: 'submitted', label: 'Marks confirmed', count: s.submitted },
    ];
  }
  protected canRun(): boolean { return this.service.hasValue() && this.service.value().configured && this.service.value().waiting > 0; }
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
