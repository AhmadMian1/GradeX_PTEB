import { DatePipe } from '@angular/common';
import { Component, inject } from '@angular/core';
import { Assignment } from '../../core/api/academic.models';
import { AssignmentsApi } from '../../core/api/academic.services';
import { Cell, Column, DataTable } from '../../shared/data-table';
import { PageHeader } from '../../shared/page-header';
import { PagedList } from '../../shared/paged-list';
import { DATE, RecordStatus } from '../../shared/record-status';

/** What an examiner has been given. Marking itself arrives with a later phase. */
@Component({
  selector: 'gx-my-assignments',
  imports: [PageHeader, DataTable, Cell, RecordStatus, DatePipe],
  template: `
    <gx-page-header heading="My assignments" description="Papers assigned to you, with the number of answer books." />
    <section class="gx-card">
      <gx-data-table label="My assignments" [list]="list" [columns]="columns" emptyText="Nothing has been assigned to you yet">
        <ng-template gxCell="subject" let-a>{{ a.subjectName }}<div class="gx-muted gx-small">{{ a.subjectCode }}, paper {{ a.paperType }}</div></ng-template>
        <ng-template gxCell="assignedOn" let-a>{{ a.assignedOn | date: date }}</ng-template>
        <ng-template gxCell="status" let-a><gx-record-status [status]="a.status" /></ng-template>
      </gx-data-table>
    </section>
  `,
})
export class MyAssignments {
  private readonly api = inject(AssignmentsApi);
  protected readonly date = DATE;
  protected readonly list = new PagedList<Assignment>(q => this.api.mine(q));
  protected readonly columns: Column[] = [
    { key: 'subject', label: 'Subject' }, { key: 'examinationCode', label: 'Examination' }, { key: 'allocated', label: 'Answer books', align: 'end' },
    { key: 'assignedOn', label: 'Assigned' }, { key: 'status', label: 'Status' },
  ];
}
