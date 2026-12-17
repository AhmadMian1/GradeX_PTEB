import { Component, Injectable, inject } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIcon } from '@angular/material/icon';
import { MatSelectModule } from '@angular/material/select';
import { Router, RouterLink } from '@angular/router';
import { Observable, catchError, of, switchMap } from 'rxjs';
import { CandidateDetail, CandidateListItem } from '../../core/api/academic.models';
import { CandidatesApi, SetupApi } from '../../core/api/academic.services';
import { Permissions } from '../../core/auth/permissions';
import { ApiError } from '../../core/http/api-error';
import { NotificationService } from '../../core/ui/notification.service';
import { Can } from '../../shared/can.directive';
import { Cell, Column, DataTable } from '../../shared/data-table';
import { FormDialogs } from '../../shared/form-dialog';
import { PageHeader } from '../../shared/page-header';
import { PagedList } from '../../shared/paged-list';
import { RecordStatus } from '../../shared/record-status';
import { SearchField } from '../../shared/search-field';

@Injectable({ providedIn: 'root' })
export class CandidateForm {
  private readonly api = inject(CandidatesApi);
  private readonly setup = inject(SetupApi);
  private readonly forms = inject(FormDialogs);

  open(c?: CandidateDetail): Observable<{ id: number }> {
    const fixed = !!c?.registrations.length;
    return this.setup.options().pipe(switchMap(({ technologies }) => this.forms.open({
      title: c ? 'Edit candidate' : 'Add candidate', submit: c ? 'Save changes' : 'Add candidate',
      note: fixed ? 'The registration number and technology are fixed because the candidate has been registered for an examination.' : undefined,
      fields: [
        { key: 'registrationNumber', label: 'Registration number', value: c?.registrationNumber, required: true, maxLength: 30, disabled: fixed },
        { key: 'fullName', label: 'Candidate name', value: c?.fullName, required: true, maxLength: 150, hint: 'As written in the official records.' },
        { key: 'fatherName', label: 'Father’s name', value: c?.fatherName, maxLength: 150 },
        {
          key: 'technologyId', label: 'Technology', type: 'select', required: true, value: c?.technologyId, disabled: fixed,
          options: [...(c && !technologies.some(t => t.id === c.technologyId) ? [{ id: c.technologyId, name: c.technology }] : []), ...technologies].map(t => ({ value: t.id, label: t.name })),
        },
        { key: 'isActive', label: 'Active', type: 'toggle', value: c?.isActive ?? true, hint: 'An inactive candidate cannot be registered for examinations.' },
      ],
      save: v => this.api.saveCandidate(c?.id, { ...v, rowVersion: c?.rowVersion }),
    })));
  }
}

@Component({
  selector: 'gx-candidate-list',
  imports: [PageHeader, DataTable, Cell, SearchField, RecordStatus, Can, RouterLink, MatButtonModule, MatIcon, MatFormFieldModule, MatSelectModule],
  template: `
    <gx-page-header heading="Candidates" description="Students, their registration numbers and technologies.">
      <button *gxCan="P.candidatesManage" mat-flat-button type="button" (click)="create()"><mat-icon>person_add</mat-icon>Add candidate</button>
    </gx-page-header>
    <section class="gx-card">
      <div class="gx-filters">
        <gx-search class="grow" label="Search name, registration or roll number" [value]="list.query()['search']" (search)="list.update({ search: $event })" />
        <mat-form-field subscriptSizing="dynamic"><mat-label>Technology</mat-label>
          <mat-select [value]="list.query()['technologyId'] ?? ''" (valueChange)="list.update({ technologyId: $event })">
            <mat-option value="">All technologies</mat-option>
            @for (t of options()?.technologies; track t.id) { <mat-option [value]="t.id + ''">{{ t.name }}</mat-option> }
          </mat-select></mat-form-field>
        <mat-form-field subscriptSizing="dynamic"><mat-label>Status</mat-label>
          <mat-select [value]="list.query()['isActive'] ?? ''" (valueChange)="list.update({ isActive: $event })">
            <mat-option value="">Any status</mat-option><mat-option value="true">Active</mat-option><mat-option value="false">Inactive</mat-option>
          </mat-select></mat-form-field>
        @if (list.filtered()) { <button mat-button type="button" (click)="list.clear()">Clear filters</button> }
      </div>
      <gx-data-table label="Candidates" [list]="list" [columns]="columns" emptyText="No candidates yet" [clickable]="true" (rowClick)="open($event.id)">
        <ng-template gxCell="fullName" let-c><a [routerLink]="['/candidates', c.id]" (click)="$event.stopPropagation()">{{ c.fullName }}</a>@if (c.fatherName) { <div class="gx-muted gx-small">Father: {{ c.fatherName }}</div> }</ng-template>
        <ng-template gxCell="latest" let-c>@if (c.latestRollNumber) { {{ c.latestRollNumber }}<div class="gx-muted gx-small">{{ c.latestExamination }}</div> } @else { <span class="gx-muted">Not registered yet</span> }</ng-template>
        <ng-template gxCell="status" let-c><gx-record-status [status]="c.isActive ? 'active' : 'inactive'" /></ng-template>
      </gx-data-table>
    </section>
  `,
})
export class CandidateList {
  private readonly api = inject(CandidatesApi);
  private readonly form = inject(CandidateForm);
  private readonly router = inject(Router);
  private readonly notify = inject(NotificationService);
  protected readonly P = Permissions;
  protected readonly options = toSignal(inject(SetupApi).options().pipe(catchError(() => of(null))), { initialValue: null });
  protected readonly list = new PagedList<CandidateListItem>(q => this.api.list(q), { sortBy: 'fullName' });
  protected readonly columns: Column[] = [
    { key: 'fullName', label: 'Candidate', sortable: true }, { key: 'registrationNumber', label: 'Registration number', sortable: true },
    { key: 'technology', label: 'Technology' }, { key: 'latest', label: 'Latest roll number' }, { key: 'status', label: 'Status' },
  ];
  protected open(id: number): void { void this.router.navigate(['/candidates', id]); }
  protected create(): void {
    this.form.open().subscribe({ next: ({ id }) => { this.notify.success('Candidate added.'); this.open(id); }, error: e => this.notify.error(ApiError.from(e).message) });
  }
}
