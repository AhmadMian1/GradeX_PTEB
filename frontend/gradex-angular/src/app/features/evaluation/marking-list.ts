import { DatePipe, DecimalPipe } from '@angular/common';
import { Component, inject } from '@angular/core';
import { MatButtonToggleModule } from '@angular/material/button-toggle';
import { Router, RouterLink } from '@angular/router';
import { MarkingBook } from '../../core/api/evaluation.models';
import { MarkingApi } from '../../core/api/evaluation.services';
import { Cell, Column, DataTable } from '../../shared/data-table';
import { PageHeader } from '../../shared/page-header';
import { PagedList } from '../../shared/paged-list';
import { SearchField } from '../../shared/search-field';
import { StageChip } from './evaluation-ui';

/** Physical Examination Control: books whose AI marks passed the automated checks. Shown by code only, so the candidate stays unknown. */
@Component({
  selector: 'gx-marking-list',
  imports: [PageHeader, DataTable, Cell, SearchField, StageChip, DatePipe, DecimalPipe, RouterLink, MatButtonToggleModule],
  template: `
    <gx-page-header heading="Physical Examination Control"
      description="An Exam Admin checks the AI marks of each question and changes a mark with a reason where needed. A Super Admin then approves the book (marks become final) or sends it back with a reason." />
    <section class="gx-card">
      <div class="gx-filters">
        <gx-search class="grow" label="Search answer book or subject code" [value]="list.query()['search']" (search)="list.update({ search: $event })" />
        <mat-button-toggle-group [value]="list.query()['filter'] ?? 'toCheck'" (change)="list.update({ filter: $event.value })" aria-label="Show books" hideSingleSelectionIndicator>
          <mat-button-toggle value="toCheck">To check</mat-button-toggle><mat-button-toggle value="approved">Approved</mat-button-toggle>
          <mat-button-toggle value="returned">Sent back</mat-button-toggle><mat-button-toggle value="">All</mat-button-toggle>
        </mat-button-toggle-group>
      </div>
      <gx-data-table label="Answer books for approval" [list]="list" [columns]="columns" emptyText="No answer book is waiting for approval" [clickable]="true" (rowClick)="open($event)">
        <ng-template gxCell="code" let-b><a class="gx-code gx-nowrap" [routerLink]="['/marking', b.answerBookId]" (click)="$event.stopPropagation()">{{ b.code }}</a>
          <div class="gx-muted gx-small">{{ b.writtenPages }} written {{ b.writtenPages === 1 ? 'page' : 'pages' }}</div></ng-template>
        <ng-template gxCell="subject" let-b>{{ b.subjectCode }} {{ b.subjectName }}<div class="gx-muted gx-small">Paper {{ b.paperType }}</div></ng-template>
        <ng-template gxCell="stage" let-b><gx-evaluation-stage [stage]="b.stage" />
          @if (b.needsReview && b.stage !== 'approved') { <div class="gx-muted gx-small">{{ b.needsReview }} {{ b.needsReview === 1 ? 'answer needs' : 'answers need' }} a closer look</div> }
          @if (!b.canReview && b.blocker && b.stage !== 'approved' && b.stage !== 'returned') { <div class="gx-muted gx-small">{{ b.blocker }}</div> }</ng-template>
        <ng-template gxCell="marked" let-b>{{ b.marked }} of {{ b.questions }}</ng-template>
        <ng-template gxCell="reviewer" let-b>{{ b.reviewer ?? '–' }}</ng-template>
        <ng-template gxCell="totalMarks" let-b>@if (b.totalMarks !== null) { <strong>{{ b.totalMarks | number: '1.0-2' }}</strong> of {{ b.maximumMarks | number: '1.0-2' }} } @else { <span class="gx-muted">–</span> }</ng-template>
        <ng-template gxCell="decidedAt" let-b>{{ b.decidedAt ? (b.decidedAt | date: 'd MMM y, h:mm a') : '–' }}</ng-template>
      </gx-data-table>
    </section>
  `,
})
export class MarkingList {
  private readonly api = inject(MarkingApi);
  private readonly router = inject(Router);
  protected readonly list = new PagedList<MarkingBook>(q => this.api.list(q), { filter: 'toCheck' });
  protected readonly columns: Column[] = [
    { key: 'code', label: 'Answer book' }, { key: 'subject', label: 'Paper' }, { key: 'stage', label: 'Stage' }, { key: 'marked', label: 'Questions checked', align: 'end' },
    { key: 'reviewer', label: 'Reviewer' }, { key: 'totalMarks', label: 'Total', align: 'end' }, { key: 'decidedAt', label: 'Decided' },
  ];
  protected open(b: MarkingBook): void { void this.router.navigate(['/marking', b.answerBookId]); }
}
