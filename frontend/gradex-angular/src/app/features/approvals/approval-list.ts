import { DatePipe } from '@angular/common';
import { Component, inject } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { DocumentKind, PendingApproval } from '../../core/api/academic.models';
import { ApprovalsApi } from '../../core/api/academic.services';
import { DATE_TIME } from '../../shared/audit-activity';
import { Cell, Column, DataTable } from '../../shared/data-table';
import { PageHeader } from '../../shared/page-header';
import { PagedList } from '../../shared/paged-list';
import { StatusChip } from '../../shared/status-chip';

const KINDS: Record<DocumentKind, string> = { paper: 'Paper', answerKey: 'Answer key', rubric: 'Marking rubric' };

/** Everything waiting for a decision of the kinds this user may approve. The decision is made where the content can be read. */
@Component({
  selector: 'gx-approval-list',
  imports: [PageHeader, DataTable, Cell, StatusChip, DatePipe, RouterLink],
  template: `
    <gx-page-header heading="Approvals" description="Papers, answer keys and rubrics waiting for approval by someone who did not work on them." />
    <section class="gx-card">
      <gx-data-table label="Waiting for approval" [list]="list" [columns]="columns" emptyText="Nothing is waiting for approval" [clickable]="true" (rowClick)="open($event)">
        <ng-template gxCell="paperTitle" let-a><a [routerLink]="['/papers', a.paperId]" [queryParams]="target(a)" (click)="$event.stopPropagation()">{{ a.paperTitle }}</a><div class="gx-muted gx-small">{{ a.examinationCode }}, {{ a.subjectCode }}</div></ng-template>
        <ng-template gxCell="kind" let-a><span class="gx-nowrap">{{ kinds[a.kind] }}</span><div class="gx-muted gx-small gx-nowrap">Version {{ a.versionNumber }}</div></ng-template>
        <ng-template gxCell="submittedAt" let-a>{{ a.submittedByName }}<div class="gx-muted gx-small gx-nowrap">{{ a.submittedAt | date: dateTime }}</div></ng-template>
        <ng-template gxCell="isOwnWork" let-a>@if (a.isOwnWork) { <gx-status tone="neutral">Needs another person</gx-status> } @else { <gx-status tone="info">You can review</gx-status> }</ng-template>
      </gx-data-table>
    </section>
  `,
})
export class ApprovalList {
  private readonly api = inject(ApprovalsApi);
  private readonly router = inject(Router);
  protected readonly dateTime = DATE_TIME;
  protected readonly kinds: Record<string, string> = KINDS;
  protected readonly list = new PagedList<PendingApproval>(q => this.api.pending(q));
  protected readonly columns: Column[] = [
    { key: 'paperTitle', label: 'Paper' }, { key: 'kind', label: 'Document' }, { key: 'submittedAt', label: 'Submitted' }, { key: 'isOwnWork', label: 'Review' },
  ];
  protected target(a: PendingApproval) { return { version: a.paperVersionId, tab: a.kind }; }
  protected open(a: PendingApproval): void { void this.router.navigate(['/papers', a.paperId], { queryParams: this.target(a) }); }
}
