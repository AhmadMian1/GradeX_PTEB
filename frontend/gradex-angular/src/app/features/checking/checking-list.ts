import { DatePipe, DecimalPipe } from '@angular/common';
import { Component, inject } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIcon } from '@angular/material/icon';
import { MatSelectModule } from '@angular/material/select';
import { Router, RouterLink } from '@angular/router';
import { ApprovalQueueItem, SubmissionListItem } from '../../core/api/checking.models';
import { CheckingApi } from '../../core/api/checking.services';
import { Permissions } from '../../core/auth/permissions';
import { Can } from '../../shared/can.directive';
import { Cell, Column, DataTable } from '../../shared/data-table';
import { PageHeader } from '../../shared/page-header';
import { PagedList } from '../../shared/paged-list';
import { SearchField } from '../../shared/search-field';
import { SUBMISSION_STATUSES, SubmissionStatusChip } from './checking-ui';

/** Every answer book started from a front page, by roll number and subject. */
@Component({
  selector: 'gx-checking-list',
  imports: [PageHeader, DataTable, Cell, SearchField, SubmissionStatusChip, Can, DatePipe, DecimalPipe, RouterLink, MatButtonModule, MatIcon, MatFormFieldModule, MatSelectModule],
  template: `
    <gx-page-header heading="Answer checking" description="Answer books checked in three steps: front page, question paper, answer pages. AI marks are checked by an Exam Admin and approved by a Super Admin.">
      <a *gxCan="P.checkingUpload" mat-flat-button routerLink="/checking/new"><mat-icon>add_task</mat-icon>Check an answer book</a>
    </gx-page-header>
    <section class="gx-card">
      <div class="gx-filters">
        <gx-search class="grow" label="Search answer book, roll number or subject code" [value]="list.query()['search']" (search)="list.update({ search: $event })" />
        <mat-form-field subscriptSizing="dynamic"><mat-label>Status</mat-label>
          <mat-select [value]="list.query()['status'] ?? ''" (valueChange)="list.update({ status: $event })">
            <mat-option value="">Any status</mat-option>
            @for (s of statuses; track s[0]) { <mat-option [value]="s[0]">{{ s[1].label }}</mat-option> }
          </mat-select></mat-form-field>
        @if (list.filtered()) { <button mat-button type="button" (click)="list.clear()">Clear filters</button> }
      </div>
      <gx-data-table label="Answer books" [list]="list" [columns]="columns" emptyText="No answer books checked yet" [clickable]="true" (rowClick)="open($event)">
        <ng-template gxCell="number" let-s><a class="gx-code" [routerLink]="['/checking', s.id]" (click)="$event.stopPropagation()">{{ s.number }}</a></ng-template>
        <ng-template gxCell="subjectCode" let-s>{{ s.subjectCode }}@if (s.subjectName) { <div class="gx-muted gx-small">{{ s.subjectName }}</div> }</ng-template>
        <ng-template gxCell="marks" let-s>@if (s.finalMarks !== null) { {{ s.finalMarks | number: '1.0-2' }} / {{ s.maximumMarks | number: '1.0-2' }} } @else { – }</ng-template>
        <ng-template gxCell="createdAt" let-s><span class="gx-nowrap">{{ s.createdAt | date: 'd MMM y, h:mm a' }}</span><div class="gx-muted gx-small">{{ s.createdBy }}</div></ng-template>
        <ng-template gxCell="status" let-s><gx-submission-status [status]="s.status" /></ng-template>
      </gx-data-table>
    </section>
  `,
})
export class CheckingList {
  private readonly api = inject(CheckingApi);
  private readonly router = inject(Router);
  protected readonly P = Permissions;
  protected readonly statuses = Object.entries(SUBMISSION_STATUSES);
  protected readonly list = new PagedList<SubmissionListItem>(q => this.api.list(q));
  protected readonly columns: Column[] = [
    { key: 'number', label: 'Answer book' }, { key: 'rollNumber', label: 'Roll number' }, { key: 'subjectCode', label: 'Subject' },
    { key: 'pages', label: 'Pages' }, { key: 'marks', label: 'Final marks' }, { key: 'createdAt', label: 'Started' }, { key: 'status', label: 'Status' },
  ];
  protected open(s: SubmissionListItem): void {
    void this.router.navigate(s.status === 'marked' || s.status === 'awaitingApproval' || s.status === 'approved' ? ['/checking', s.id, 'marks'] : ['/checking', s.id]);
  }
}

/** Super Admin: checked marks waiting for approval, by answer book number only. */
@Component({
  selector: 'gx-checking-approvals',
  imports: [PageHeader, DataTable, Cell, SearchField, DatePipe, DecimalPipe, RouterLink],
  template: `
    <gx-page-header heading="Approve checked marks" description="Answer books whose AI marks an Exam Admin has checked. Approving makes the marks final. You cannot approve an answer book you worked on." />
    <section class="gx-card">
      <div class="gx-filters"><gx-search class="grow" label="Search answer book or subject code" [value]="list.query()['search']" (search)="list.update({ search: $event })" /></div>
      <gx-data-table label="Waiting for approval" [list]="list" [columns]="columns" emptyText="Nothing waits for approval" [clickable]="true" (rowClick)="open($event)">
        <ng-template gxCell="number" let-s><a class="gx-code" [routerLink]="['/checking/approvals', s.id]" (click)="$event.stopPropagation()">{{ s.number }}</a></ng-template>
        <ng-template gxCell="subjectCode" let-s>{{ s.subjectCode }}@if (s.subjectName) { <div class="gx-muted gx-small">{{ s.subjectName }}</div> }</ng-template>
        <ng-template gxCell="checkedTotal" let-s>{{ s.checkedTotal ?? '–' }} / {{ s.maximumMarks | number: '1.0-2' }}</ng-template>
        <ng-template gxCell="submittedAt" let-s><span class="gx-nowrap">{{ s.submittedAt | date: 'd MMM y, h:mm a' }}</span><div class="gx-muted gx-small">{{ s.submittedBy }}</div></ng-template>
      </gx-data-table>
    </section>
  `,
})
export class CheckingApprovals {
  private readonly api = inject(CheckingApi);
  private readonly router = inject(Router);
  protected readonly list = new PagedList<ApprovalQueueItem>(q => this.api.approvals(q));
  protected readonly columns: Column[] = [
    { key: 'number', label: 'Answer book' }, { key: 'subjectCode', label: 'Subject' }, { key: 'checkedTotal', label: 'Checked marks' }, { key: 'submittedAt', label: 'Sent for approval' },
  ];
  protected open(s: ApprovalQueueItem): void { void this.router.navigate(['/checking/approvals', s.id]); }
}

/** Answer books sent for AI checking that the AI has not taken yet: all of them while the server has no AI key. */
@Component({
  selector: 'gx-ready-for-ai-list',
  imports: [PageHeader, DataTable, Cell, SearchField, DatePipe, RouterLink],
  template: `
    <gx-page-header heading="Ready for AI checking" description="Answer books with their inside pages uploaded and their question paper confirmed, sent for AI checking. The AI takes them in the order they were sent. Without an API key on the server they wait here, and are checked by themselves once the key is added. AI marks are recommendations only." />
    <section class="gx-card">
      <div class="gx-filters"><gx-search class="grow" label="Search answer book, roll number or subject code" [value]="list.query()['search']" (search)="list.update({ search: $event })" /></div>
      <gx-data-table label="Ready for AI checking" [list]="list" [columns]="columns" emptyText="No answer books wait for AI checking. Send one from step 3 of Check an answer book." [clickable]="true" (rowClick)="open($event)">
        <ng-template gxCell="number" let-s><a class="gx-code" [routerLink]="['/checking', s.id]" (click)="$event.stopPropagation()">{{ s.number }}</a></ng-template>
        <ng-template gxCell="subjectCode" let-s>{{ s.subjectCode }}@if (s.subjectName) { <div class="gx-muted gx-small">{{ s.subjectName }}</div> }</ng-template>
        <ng-template gxCell="createdAt" let-s><span class="gx-nowrap">{{ s.createdAt | date: 'd MMM y, h:mm a' }}</span><div class="gx-muted gx-small">{{ s.createdBy }}</div></ng-template>
      </gx-data-table>
    </section>
  `,
})
export class ReadyForAiList {
  private readonly api = inject(CheckingApi);
  private readonly router = inject(Router);
  protected readonly list = new PagedList<SubmissionListItem>(q => this.api.list({ ...q, status: 'queued' }));
  protected readonly columns: Column[] = [
    { key: 'number', label: 'Answer book' }, { key: 'rollNumber', label: 'Roll number' }, { key: 'subjectCode', label: 'Subject' },
    { key: 'pages', label: 'Pages' }, { key: 'createdAt', label: 'Started' },
  ];
  protected open(s: SubmissionListItem): void { void this.router.navigate(['/checking', s.id]); }
}
