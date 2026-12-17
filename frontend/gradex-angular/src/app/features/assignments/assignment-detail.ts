import { DatePipe, DecimalPipe } from '@angular/common';
import { Component, OnDestroy, computed, effect, inject, input, numberAttribute } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatIcon } from '@angular/material/icon';
import { switchMap } from 'rxjs';
import { AllocatedBook, Assignment } from '../../core/api/academic.models';
import { AssignmentsApi } from '../../core/api/academic.services';
import { AuthService } from '../../core/auth/auth.service';
import { Permissions } from '../../core/auth/permissions';
import { ApiError } from '../../core/http/api-error';
import { NotificationService } from '../../core/ui/notification.service';
import { BreadcrumbService } from '../../layout/breadcrumbs';
import { Column, DataTable } from '../../shared/data-table';
import { DialogService } from '../../shared/dialogs';
import { FormDialogs } from '../../shared/form-dialog';
import { PageHeader } from '../../shared/page-header';
import { PagedList } from '../../shared/paged-list';
import { DATE, RecordStatus } from '../../shared/record-status';
import { SearchField } from '../../shared/search-field';
import { StateMessage } from '../../shared/state-message';

@Component({
  selector: 'gx-assignment-detail',
  imports: [PageHeader, StateMessage, RecordStatus, DataTable, SearchField, DatePipe, DecimalPipe, MatButtonModule, MatIcon],
  template: `
    @if (errorText(); as message) {
      <div class="gx-card"><gx-state icon="assignment_late" heading="This assignment could not be opened" [message]="message" [retryable]="true" (retry)="data.reload()" /></div>
    } @else if (data.value(); as d) {
      @let a = d.assignment;
      <gx-page-header [heading]="a.examiner" [description]="a.subjectCode + ' ' + a.subjectName + ', paper ' + a.paperType">
        @if (canManage && open()) { <button mat-flat-button type="button" (click)="edit(a)"><mat-icon>edit</mat-icon>Edit</button> }
      </gx-page-header>
      <div class="gx-stack">
        <section class="gx-card gx-card-pad">
          <dl class="gx-facts">
            <div><dt>Status</dt><dd><gx-record-status [status]="a.status" /></dd></div>
            <div><dt>Examination</dt><dd>{{ a.examinationCode }}</dd></div>
            <div><dt>Paper version</dt><dd>{{ a.paperVersion }}</dd></div>
            <div><dt>Assigned on</dt><dd>{{ a.assignedOn | date: date }}</dd></div>
            <div><dt>Allocated</dt><dd>{{ a.allocated | number }} of {{ a.workload | number }} answer books</dd></div>
            <div><dt>Still without an examiner</dt><dd>{{ d.unallocated | number }} of {{ d.books | number }} for this paper</dd></div>
          </dl>
          @if (canManage && open()) {
            <div class="actions gx-row">
              @if (d.unallocated > 0 && a.allocated < a.workload) { <button mat-stroked-button type="button" (click)="allocate(a)"><mat-icon>playlist_add</mat-icon>Allocate answer books</button> }
              @if (a.allocated > 0 && a.status === 'assigned') { <button mat-stroked-button type="button" (click)="release(a)"><mat-icon>playlist_remove</mat-icon>Release all books</button> }
              @if (d.nextStatuses.includes('cancelled')) { <button mat-stroked-button type="button" (click)="cancel(a)"><mat-icon>block</mat-icon>Cancel assignment</button> }
            </div>
          }
        </section>
        <section class="gx-card">
          <div class="gx-filters"><h2 class="grow">Allocated answer books</h2><gx-search label="Search roll number" [value]="books.query()['search']" (search)="books.update({ search: $event })" /></div>
          <gx-data-table label="Allocated answer books" [list]="books" [columns]="columns" emptyText="No answer books allocated yet" />
        </section>
      </div>
    } @else { <div class="gx-card"><gx-state icon="hourglass_empty" heading="Loading…" /></div> }
  `,
  styles: `.actions { border-top: 1px solid var(--gx-line); margin-top: 20px; padding-top: 16px; }`,
})
export class AssignmentDetailPage implements OnDestroy {
  private readonly api = inject(AssignmentsApi);
  private readonly forms = inject(FormDialogs);
  private readonly dialogs = inject(DialogService);
  private readonly notify = inject(NotificationService);
  private readonly breadcrumb = inject(BreadcrumbService);
  readonly id = input.required({ transform: numberAttribute });

  protected readonly date = DATE;
  protected readonly canManage = inject(AuthService).can(Permissions.assignmentsManage);
  protected readonly data = rxResource({ params: () => this.id(), stream: ({ params }) => this.api.get(params) });
  protected readonly errorText = computed(() => this.data.error() ? ApiError.from(this.data.error()).message : null);
  protected readonly open = computed(() => this.data.hasValue() && ['assigned', 'inProgress'].includes(this.data.value().assignment.status));
  protected readonly books = new PagedList<AllocatedBook>(q => this.api.books(this.id(), q));
  protected readonly columns: Column[] = [{ key: 'rollNumber', label: 'Roll number' }, { key: 'technology', label: 'Technology' }];

  constructor() { effect(() => this.breadcrumb.current.set(this.data.hasValue() ? this.data.value().assignment.examiner : null)); }
  ngOnDestroy(): void { this.breadcrumb.current.set(null); }

  protected edit(a: Assignment): void {
    this.forms.open<unknown>({
      title: 'Edit assignment', submit: 'Save changes', width: '480px',
      fields: [
        { key: 'workload', label: 'Workload in answer books', type: 'number', value: a.workload, required: true, min: 1, max: 5000 },
        { key: 'assignedOn', label: 'Assignment date', type: 'date', value: a.assignedOn, required: true },
      ],
      save: v => this.api.saveAssignment(a.id, { ...v, rowVersion: a.rowVersion }),
    }).subscribe(() => this.changed('Changes saved.'));
  }
  protected allocate(a: Assignment): void {
    this.forms.open<{ count: number }>({
      title: 'Allocate answer books', submit: 'Allocate', width: '480px',
      note: `Gives ${a.examiner} the next books without an examiner, up to ${a.workload - a.allocated} more.`,
      fields: [
        { key: 'fromRollNumber', label: 'From roll number', maxLength: 20 }, { key: 'toRollNumber', label: 'To roll number', maxLength: 20, hint: 'Leave both empty to allocate in roll number order.' },
      ],
      save: v => this.api.allocate(a.id, v),
    }).subscribe(({ count }) => this.changed(count === 1 ? '1 answer book allocated.' : `${count} answer books allocated.`));
  }
  protected release(a: Assignment): void {
    this.dialogs.confirm({ title: 'Release all books?', message: `${a.allocated} answer books go back to the pool and can be given to other examiners.`, confirm: 'Release books', destructive: true })
      .pipe(switchMap(() => this.api.release(a.id))).subscribe({ next: () => this.changed('Answer books released.'), error: () => undefined });
  }
  protected cancel(a: Assignment): void {
    this.dialogs.confirm({ title: 'Cancel this assignment?', message: `${a.examiner} will no longer mark this paper, and any allocated books go back to the pool.`, confirm: 'Cancel assignment', destructive: true })
      .pipe(switchMap(() => this.api.setStatus(a.id, 'cancelled'))).subscribe({ next: () => this.changed('Assignment cancelled.'), error: () => undefined });
  }
  private changed(message: string): void { this.notify.success(message); this.data.reload(); this.books.reload(); }
}
