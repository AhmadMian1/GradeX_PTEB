import { DatePipe } from '@angular/common';
import { Component, inject } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIcon } from '@angular/material/icon';
import { MatSelectModule } from '@angular/material/select';
import { catchError, of, switchMap } from 'rxjs';
import { AcademicOptions, AcademicSession, Subject, Technology } from '../../core/api/academic.models';
import { SetupApi } from '../../core/api/academic.services';
import { AuthService } from '../../core/auth/auth.service';
import { Permissions } from '../../core/auth/permissions';
import { ApiError } from '../../core/http/api-error';
import { NotificationService } from '../../core/ui/notification.service';
import { Can } from '../../shared/can.directive';
import { Cell, Column, DataTable } from '../../shared/data-table';
import { Field, FormDialogs } from '../../shared/form-dialog';
import { PageHeader } from '../../shared/page-header';
import { PagedList } from '../../shared/paged-list';
import { DATE, RecordStatus } from '../../shared/record-status';
import { SearchField } from '../../shared/search-field';

const TABLE = [PageHeader, DataTable, Cell, SearchField, RecordStatus, Can, MatButtonModule, MatIcon, MatFormFieldModule, MatSelectModule];
const active = (record?: { isActive: boolean }): Field =>
  ({ key: 'isActive', label: 'Active', type: 'toggle', value: record?.isActive ?? true, hint: 'Inactive records stay in existing examinations but cannot be chosen for new ones.' });

abstract class SetupList {
  protected readonly api = inject(SetupApi);
  protected readonly forms = inject(FormDialogs);
  protected readonly notify = inject(NotificationService);
  protected readonly P = Permissions;
  protected readonly canManage = inject(AuthService).can(Permissions.academicsManage);
}

@Component({
  selector: 'gx-session-list',
  imports: [...TABLE, DatePipe],
  template: `
    <gx-page-header heading="Academic sessions" description="Every examination belongs to a session.">
      <button *gxCan="P.academicsManage" mat-flat-button type="button" (click)="edit()"><mat-icon>add</mat-icon>Add session</button>
    </gx-page-header>
    <section class="gx-card">
      <div class="gx-filters">
        <gx-search class="grow" label="Search sessions" [value]="list.query()['search']" (search)="list.update({ search: $event })" />
        @if (list.filtered()) { <button mat-button type="button" (click)="list.clear()">Clear filters</button> }
      </div>
      <gx-data-table label="Academic sessions" [list]="list" [columns]="columns" emptyText="No sessions yet" [clickable]="canManage" (rowClick)="edit($event)">
        <ng-template gxCell="startDate" let-s>{{ s.startDate | date: date }}</ng-template>
        <ng-template gxCell="endDate" let-s>{{ s.endDate | date: date }}</ng-template>
        <ng-template gxCell="status" let-s><gx-record-status [status]="s.isActive ? 'active' : 'inactive'" /></ng-template>
        <ng-template gxCell="actions" let-s><button *gxCan="P.academicsManage" mat-icon-button type="button" [attr.aria-label]="'Edit ' + s.name" (click)="$event.stopPropagation(); edit(s)"><mat-icon>edit</mat-icon></button></ng-template>
      </gx-data-table>
    </section>
  `,
})
export class SessionList extends SetupList {
  protected readonly date = DATE;
  protected readonly list = new PagedList<AcademicSession>(q => this.api.sessions(q));
  protected readonly columns: Column[] = [
    { key: 'name', label: 'Session' }, { key: 'startDate', label: 'Starts' }, { key: 'endDate', label: 'Ends' },
    { key: 'examinationCount', label: 'Examinations', align: 'end' }, { key: 'status', label: 'Status' }, { key: 'actions', label: '', align: 'end' },
  ];
  protected edit(s?: AcademicSession): void {
    this.forms.open({
      title: s ? 'Edit session' : 'Add session', submit: s ? 'Save changes' : 'Add session', width: '480px',
      fields: [
        { key: 'name', label: 'Session name', value: s?.name, required: true, maxLength: 50, hint: 'For example 2026-2027.' },
        { key: 'startDate', label: 'Start date', type: 'date', value: s?.startDate, required: true },
        { key: 'endDate', label: 'End date', type: 'date', value: s?.endDate, required: true }, active(s),
      ],
      save: v => this.api.saveSession(s?.id, { ...v, rowVersion: s?.rowVersion }),
    }).subscribe(() => { this.notify.success('Session saved.'); this.list.reload(); });
  }
}

@Component({
  selector: 'gx-technology-list',
  imports: TABLE,
  template: `
    <gx-page-header heading="Technologies & trades" description="The programmes candidates are enrolled in.">
      <button *gxCan="P.academicsManage" mat-flat-button type="button" (click)="edit()"><mat-icon>add</mat-icon>Add technology</button>
    </gx-page-header>
    <section class="gx-card">
      <div class="gx-filters">
        <gx-search class="grow" label="Search code or name" [value]="list.query()['search']" (search)="list.update({ search: $event })" />
        @if (list.filtered()) { <button mat-button type="button" (click)="list.clear()">Clear filters</button> }
      </div>
      <gx-data-table label="Technologies" [list]="list" [columns]="columns" emptyText="No technologies yet" [clickable]="canManage" (rowClick)="edit($event)">
        <ng-template gxCell="status" let-t><gx-record-status [status]="t.isActive ? 'active' : 'inactive'" /></ng-template>
        <ng-template gxCell="actions" let-t><button *gxCan="P.academicsManage" mat-icon-button type="button" [attr.aria-label]="'Edit ' + t.name" (click)="$event.stopPropagation(); edit(t)"><mat-icon>edit</mat-icon></button></ng-template>
      </gx-data-table>
    </section>
  `,
})
export class TechnologyList extends SetupList {
  protected readonly list = new PagedList<Technology>(q => this.api.technologies(q));
  protected readonly columns: Column[] = [
    { key: 'code', label: 'Code' }, { key: 'name', label: 'Technology / trade' }, { key: 'subjectCount', label: 'Subjects', align: 'end' },
    { key: 'status', label: 'Status' }, { key: 'actions', label: '', align: 'end' },
  ];
  protected edit(t?: Technology): void {
    this.forms.open({
      title: t ? 'Edit technology' : 'Add technology', submit: t ? 'Save changes' : 'Add technology', width: '480px',
      fields: [
        { key: 'code', label: 'Code', value: t?.code, required: true, maxLength: 20, hint: 'Used in the official roll number list, for example CIVIL.' },
        { key: 'name', label: 'Name', value: t?.name, required: true, maxLength: 150 }, active(t),
      ],
      save: v => this.api.saveTechnology(t?.id, { ...v, rowVersion: t?.rowVersion }),
    }).subscribe(() => { this.notify.success('Technology saved.'); this.list.reload(); });
  }
}

@Component({
  selector: 'gx-subject-list',
  imports: TABLE,
  template: `
    <gx-page-header heading="Subjects" description="Subjects, their marks and the technologies that teach them.">
      <button *gxCan="P.academicsManage" mat-flat-button type="button" (click)="edit()"><mat-icon>add</mat-icon>Add subject</button>
    </gx-page-header>
    <section class="gx-card">
      <div class="gx-filters">
        <gx-search class="grow" label="Search code or name" [value]="list.query()['search']" (search)="list.update({ search: $event })" />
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
      <gx-data-table label="Subjects" [list]="list" [columns]="columns" emptyText="No subjects yet" [clickable]="canManage" (rowClick)="edit($event)">
        <ng-template gxCell="technologies" let-s>{{ names(s) }}</ng-template>
        <ng-template gxCell="status" let-s><gx-record-status [status]="s.isActive ? 'active' : 'inactive'" /></ng-template>
        <ng-template gxCell="actions" let-s><button *gxCan="P.academicsManage" mat-icon-button type="button" [attr.aria-label]="'Edit ' + s.name" (click)="$event.stopPropagation(); edit(s)"><mat-icon>edit</mat-icon></button></ng-template>
      </gx-data-table>
    </section>
  `,
})
export class SubjectList extends SetupList {
  protected readonly list = new PagedList<Subject>(q => this.api.subjects(q));
  protected readonly options = toSignal(this.api.options().pipe(catchError(() => of(null))), { initialValue: null });
  protected readonly columns: Column[] = [
    { key: 'code', label: 'Code' }, { key: 'name', label: 'Subject' }, { key: 'technologies', label: 'Technologies' },
    { key: 'maximumMarks', label: 'Maximum marks', align: 'end' }, { key: 'passingMarks', label: 'Passing marks', align: 'end' },
    { key: 'status', label: 'Status' }, { key: 'actions', label: '', align: 'end' },
  ];
  protected names(s: Subject): string { return s.technologies.map(t => t.name).join(', '); }
  protected edit(s?: Subject): void {
    this.api.options().pipe(switchMap(options => this.subjectForm(options, s))).subscribe({
      next: () => { this.notify.success('Subject saved.'); this.list.reload(); },
      error: e => this.notify.error(ApiError.from(e).message),
    });
  }
  private subjectForm(options: AcademicOptions, s?: Subject) {
    // Keep technologies the subject already has, even if they are inactive by now.
    const technologies = new Map([...(s?.technologies ?? []), ...options.technologies].map(t => [t.id, t.name]));
    return this.forms.open({
      title: s ? 'Edit subject' : 'Add subject', submit: s ? 'Save changes' : 'Add subject',
      note: s ? 'Examinations that already include this subject keep the marks they were set up with.' : undefined,
      fields: [
        { key: 'code', label: 'Subject code', value: s?.code, required: true, maxLength: 20 },
        { key: 'name', label: 'Subject name', value: s?.name, required: true, maxLength: 150 },
        { key: 'technologyIds', label: 'Technologies', type: 'multiselect', required: true, value: s?.technologies.map(t => t.id), options: [...technologies].map(([value, label]) => ({ value, label })) },
        { key: 'maximumMarks', label: 'Maximum marks', type: 'number', value: s?.maximumMarks ?? 100, required: true, min: 1, max: 1000 },
        { key: 'passingMarks', label: 'Passing marks', type: 'number', value: s?.passingMarks ?? 40, required: true, min: 1, max: 1000 }, active(s),
      ],
      save: v => this.api.saveSubject(s?.id, { ...v, rowVersion: s?.rowVersion }),
    });
  }
}
