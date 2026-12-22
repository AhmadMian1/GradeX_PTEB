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
import { StatusChip, Tone } from '../../shared/status-chip';

/** What an examiner should do next with a book. */
export function markingState(b: MarkingBook): { label: string; tone: Tone } {
  if (b.status === 'submitted') return { label: 'Submitted', tone: 'good' };
  if (b.evaluation === 'queued' || b.evaluation === 'running') return { label: 'AI is marking', tone: 'neutral' };
  if (b.marked > 0) return { label: 'In progress', tone: 'info' };
  return b.evaluation === 'completed' ? { label: 'Ready to confirm', tone: 'warn' } : { label: 'Mark from the pages', tone: 'warn' };
}

/** The examiner's own answer books. Shown by code only, so the candidate stays unknown. */
@Component({
  selector: 'gx-marking-list',
  imports: [PageHeader, DataTable, Cell, SearchField, StatusChip, DatePipe, DecimalPipe, RouterLink, MatButtonToggleModule],
  template: `
    <gx-page-header heading="My marking" description="Answer books assigned to you. The AI suggests marks for each answer; you confirm or change every one before you submit the book." />
    <section class="gx-card">
      <div class="gx-filters">
        <gx-search class="grow" label="Search answer book or subject code" [value]="list.query()['search']" (search)="list.update({ search: $event })" />
        <mat-button-toggle-group [value]="list.query()['submitted'] ?? ''" (change)="list.update({ submitted: $event.value })" aria-label="Show books" hideSingleSelectionIndicator>
          <mat-button-toggle value="">All</mat-button-toggle><mat-button-toggle value="false">To mark</mat-button-toggle><mat-button-toggle value="true">Submitted</mat-button-toggle>
        </mat-button-toggle-group>
      </div>
      <gx-data-table label="My answer books" [list]="list" [columns]="columns" emptyText="No answer book is ready for you to mark yet" [clickable]="true" (rowClick)="open($event)">
        <ng-template gxCell="code" let-b><a class="gx-code gx-nowrap" [routerLink]="['/marking', b.answerBookId]" (click)="$event.stopPropagation()">{{ b.code }}</a>
          <div class="gx-muted gx-small">{{ b.writtenPages }} written {{ b.writtenPages === 1 ? 'page' : 'pages' }}</div></ng-template>
        <ng-template gxCell="subject" let-b>{{ b.subjectCode }} {{ b.subjectName }}<div class="gx-muted gx-small">Paper {{ b.paperType }}</div></ng-template>
        <ng-template gxCell="status" let-b><gx-status [tone]="state(b).tone">{{ state(b).label }}</gx-status>
          @if (b.needsReview && b.status !== 'submitted') { <div class="gx-muted gx-small">{{ b.needsReview }} {{ b.needsReview === 1 ? 'answer needs' : 'answers need' }} a closer look</div> }</ng-template>
        <ng-template gxCell="marked" let-b>{{ b.marked }} of {{ b.questions }}</ng-template>
        <ng-template gxCell="totalMarks" let-b>@if (b.totalMarks !== null) { <strong>{{ b.totalMarks | number: '1.0-2' }}</strong> of {{ b.maximumMarks | number: '1.0-2' }} } @else { <span class="gx-muted">–</span> }</ng-template>
        <ng-template gxCell="submittedAt" let-b>{{ b.submittedAt ? (b.submittedAt | date: 'd MMM y, h:mm a') : '–' }}</ng-template>
      </gx-data-table>
    </section>
  `,
})
export class MarkingList {
  private readonly api = inject(MarkingApi);
  private readonly router = inject(Router);
  protected readonly state = markingState;
  protected readonly list = new PagedList<MarkingBook>(q => this.api.list(q));
  protected readonly columns: Column[] = [
    { key: 'code', label: 'Answer book' }, { key: 'subject', label: 'Paper' }, { key: 'status', label: 'Status' }, { key: 'marked', label: 'Questions marked', align: 'end' },
    { key: 'totalMarks', label: 'Total', align: 'end' }, { key: 'submittedAt', label: 'Submitted' },
  ];
  protected open(b: MarkingBook): void { void this.router.navigate(['/marking', b.answerBookId]); }
}
