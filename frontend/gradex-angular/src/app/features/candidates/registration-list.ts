import { Component, inject } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIcon } from '@angular/material/icon';
import { MatSelectModule } from '@angular/material/select';
import { Router, RouterLink } from '@angular/router';
import { catchError, of } from 'rxjs';
import { RegistrationListItem } from '../../core/api/academic.models';
import { CandidatesApi, ExaminationsApi, SetupApi } from '../../core/api/academic.services';
import { Cell, Column, DataTable } from '../../shared/data-table';
import { PageHeader } from '../../shared/page-header';
import { PagedList } from '../../shared/paged-list';
import { RecordStatus } from '../../shared/record-status';
import { SearchField } from '../../shared/search-field';

@Component({
  selector: 'gx-registration-list',
  imports: [PageHeader, DataTable, Cell, SearchField, RecordStatus, RouterLink, MatButtonModule, MatIcon, MatFormFieldModule, MatSelectModule],
  template: `
    <gx-page-header heading="Registrations" description="Who sits which examination, and under which roll number.">
      @if (list.query()['examinationId']; as id) { <a mat-stroked-button [routerLink]="['/examinations', id, 'roll-numbers']"><mat-icon>format_list_numbered</mat-icon>Official roll numbers</a> }
    </gx-page-header>
    <section class="gx-card">
      <div class="gx-filters">
        <gx-search class="grow" label="Search roll number, registration number or name" [value]="list.query()['search']" (search)="list.update({ search: $event })" />
        <mat-form-field subscriptSizing="dynamic"><mat-label>Examination</mat-label>
          <mat-select [value]="list.query()['examinationId'] ?? ''" (valueChange)="list.update({ examinationId: $event })" panelWidth="">
            <mat-option value="">All examinations</mat-option>
            @for (e of examinations(); track e.id) { <mat-option [value]="e.id + ''">{{ e.code }}</mat-option> }
          </mat-select></mat-form-field>
        <mat-form-field subscriptSizing="dynamic"><mat-label>Technology</mat-label>
          <mat-select [value]="list.query()['technologyId'] ?? ''" (valueChange)="list.update({ technologyId: $event })" panelWidth="">
            <mat-option value="">All technologies</mat-option>
            @for (t of options()?.technologies; track t.id) { <mat-option [value]="t.id + ''">{{ t.name }}</mat-option> }
          </mat-select></mat-form-field>
        <mat-form-field subscriptSizing="dynamic"><mat-label>Status</mat-label>
          <mat-select [value]="list.query()['status'] ?? ''" (valueChange)="list.update({ status: $event })">
            <mat-option value="">Any status</mat-option><mat-option value="registered">Registered</mat-option><mat-option value="cancelled">Cancelled</mat-option>
          </mat-select></mat-form-field>
        @if (list.filtered()) { <button mat-button type="button" (click)="list.clear()">Clear filters</button> }
      </div>
      <gx-data-table label="Registrations" [list]="list" [columns]="columns" emptyText="No registrations yet" [clickable]="true" (rowClick)="open($event)">
        <ng-template gxCell="rollNumber" let-r><a [routerLink]="['/candidates', r.candidateId]" (click)="$event.stopPropagation()">{{ r.rollNumber }}</a></ng-template>
        <ng-template gxCell="status" let-r><gx-record-status [status]="r.status" /></ng-template>
      </gx-data-table>
    </section>
  `,
})
export class RegistrationList {
  private readonly api = inject(CandidatesApi);
  private readonly router = inject(Router);
  protected readonly examinations = toSignal(inject(ExaminationsApi).options().pipe(catchError(() => of([]))), { initialValue: [] });
  protected readonly options = toSignal(inject(SetupApi).options().pipe(catchError(() => of(null))), { initialValue: null });
  protected readonly list = new PagedList<RegistrationListItem>(q => this.api.registrations(q));
  protected readonly columns: Column[] = [
    { key: 'rollNumber', label: 'Roll number' }, { key: 'candidateName', label: 'Candidate' }, { key: 'registrationNumber', label: 'Registration number' },
    { key: 'examinationCode', label: 'Examination' }, { key: 'technology', label: 'Technology' }, { key: 'subjectCount', label: 'Subjects', align: 'end' }, { key: 'status', label: 'Status' },
  ];
  protected open(r: RegistrationListItem): void { void this.router.navigate(['/candidates', r.candidateId]); }
}
