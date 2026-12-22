import { DatePipe } from '@angular/common';
import { Component, inject } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIcon } from '@angular/material/icon';
import { MatSelectModule } from '@angular/material/select';
import { Router, RouterLink } from '@angular/router';
import { catchError, forkJoin, of, switchMap } from 'rxjs';
import { Assignment, ExaminationOption, ExaminerOption } from '../../core/api/academic.models';
import { AssignmentsApi, ExaminationsApi } from '../../core/api/academic.services';
import { Permissions } from '../../core/auth/permissions';
import { ApiError } from '../../core/http/api-error';
import { NotificationService } from '../../core/ui/notification.service';
import { Can } from '../../shared/can.directive';
import { Cell, Column, DataTable } from '../../shared/data-table';
import { FormDialogs } from '../../shared/form-dialog';
import { PageHeader } from '../../shared/page-header';
import { PagedList } from '../../shared/paged-list';
import { DATE, RecordStatus, statusLabel } from '../../shared/record-status';
import { SearchField } from '../../shared/search-field';

@Component({
  selector: 'gx-assignment-list',
  imports: [PageHeader, DataTable, Cell, SearchField, RecordStatus, Can, DatePipe, RouterLink, MatButtonModule, MatIcon, MatFormFieldModule, MatSelectModule],
  template: `
    <gx-page-header heading="Examiner assignments" description="Each subject is assigned on its own, so a candidate’s subjects can go to different examiners. Only a Super Admin assigns examiners.">
      <button *gxCan="P.assignmentsManage" mat-flat-button type="button" (click)="create()"><mat-icon>assignment_ind</mat-icon>Assign examiner</button>
    </gx-page-header>
    <section class="gx-card">
      <div class="gx-filters">
        <gx-search class="grow" label="Search examiner or subject" [value]="list.query()['search']" (search)="list.update({ search: $event })" />
        <mat-form-field subscriptSizing="dynamic"><mat-label>Examination</mat-label>
          <mat-select [value]="list.query()['examinationId'] ?? ''" (valueChange)="list.update({ examinationId: $event })" panelWidth="">
            <mat-option value="">All examinations</mat-option>
            @for (e of examinations(); track e.id) { <mat-option [value]="e.id + ''">{{ e.code }}</mat-option> }
          </mat-select></mat-form-field>
        <mat-form-field subscriptSizing="dynamic"><mat-label>Status</mat-label>
          <mat-select [value]="list.query()['status'] ?? ''" (valueChange)="list.update({ status: $event })">
            <mat-option value="">Any status</mat-option>
            @for (s of statuses; track s) { <mat-option [value]="s">{{ label(s) }}</mat-option> }
          </mat-select></mat-form-field>
        @if (list.filtered()) { <button mat-button type="button" (click)="list.clear()">Clear filters</button> }
      </div>
      <gx-data-table label="Examiner assignments" [list]="list" [columns]="columns" emptyText="No examiners assigned yet" [clickable]="true" (rowClick)="open($event.id)">
        <ng-template gxCell="examiner" let-a><a [routerLink]="['/assignments', a.id]" (click)="$event.stopPropagation()">{{ a.examiner }}</a></ng-template>
        <ng-template gxCell="subject" let-a>{{ a.subjectName }}<div class="gx-muted gx-small">{{ a.subjectCode }}, paper {{ a.paperType }}, version {{ a.paperVersion }}</div></ng-template>
        <ng-template gxCell="books" let-a>{{ a.allocated }} of {{ a.workload }}</ng-template>
        <ng-template gxCell="assignedOn" let-a><span class="gx-nowrap">{{ a.assignedOn | date: date }}</span></ng-template>
        <ng-template gxCell="status" let-a><gx-record-status [status]="a.status" /></ng-template>
      </gx-data-table>
    </section>
  `,
})
export class AssignmentList {
  private readonly api = inject(AssignmentsApi);
  private readonly examinationsApi = inject(ExaminationsApi);
  private readonly forms = inject(FormDialogs);
  private readonly router = inject(Router);
  private readonly notify = inject(NotificationService);
  protected readonly P = Permissions;
  protected readonly date = DATE;
  protected readonly label = statusLabel;
  protected readonly statuses = ['assigned', 'inProgress', 'completed', 'cancelled'];
  protected readonly examinations = toSignal(this.examinationsApi.options().pipe(catchError(() => of([]))), { initialValue: [] });
  protected readonly list = new PagedList<Assignment>(q => this.api.list(q));
  protected readonly columns: Column[] = [
    { key: 'examiner', label: 'Examiner' }, { key: 'subject', label: 'Subject' }, { key: 'examinationCode', label: 'Examination' },
    { key: 'books', label: 'Answer books', align: 'end' }, { key: 'assignedOn', label: 'Assigned' }, { key: 'status', label: 'Status' },
  ];
  protected open(id: number): void { void this.router.navigate(['/assignments', id]); }

  protected create(): void {
    this.examinationsApi.options().subscribe({ next: list => this.choose(list), error: e => this.notify.error(ApiError.from(e).message) });
  }
  private choose(examinations: ExaminationOption[]): void {
    const open = examinations.filter(e => e.status !== 'completed');
    const selected = open.find(e => String(e.id) === this.list.query()['examinationId']);
    if (selected) return this.assign(selected.id);
    this.forms.open<{ id: number }>({
      title: 'Assign examiner', submit: 'Next', width: '480px',
      fields: [{ key: 'id', label: 'Examination', type: 'select', required: true, options: open.map(e => ({ value: e.id, label: `${e.code} ${e.name}` })) }],
      save: v => of({ id: v['id'] }),
    }).subscribe(({ id }) => this.assign(id));
  }

  private assign(examinationId: number): void {
    const load = (e: ExaminerOption) => e.openAssignments ? `, ${e.openWorkload} books in ${e.openAssignments} open ${e.openAssignments === 1 ? 'assignment' : 'assignments'}` : ', no open work';
    forkJoin({ papers: this.api.papers(examinationId), examiners: this.api.examiners() }).pipe(switchMap(({ papers, examiners }) => this.forms.open({
      title: 'Assign examiner', submit: 'Assign examiner',
      note: papers.length ? undefined : 'This examination has no approved papers yet. Approve a paper before assigning examiners.',
      fields: [
        { key: 'paperId', label: 'Paper', type: 'select', required: true, options: papers.map(p => ({ value: p.paperId, label: p.name })) },
        { key: 'examinerId', label: 'Examiner', type: 'select', required: true, hint: 'Active users with the Examiner role.', options: examiners.map(e => ({ value: e.id, label: e.name + load(e) })) },
        { key: 'workload', label: 'Workload in answer books', type: 'number', value: 100, required: true, min: 1, max: 5000, hint: 'The most books this examiner can be given for this paper.' },
        { key: 'assignedOn', label: 'Assignment date', type: 'date', hint: 'Today if left empty.' },
      ],
      save: v => this.api.saveAssignment(undefined, v),
    }))).subscribe({ next: ({ id }) => { this.notify.success('Examiner assigned. Allocate answer books next.'); this.open(id); }, error: e => this.notify.error(ApiError.from(e).message) });
  }
}
