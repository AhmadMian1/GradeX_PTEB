import { DatePipe } from '@angular/common';
import { Component, inject } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIcon } from '@angular/material/icon';
import { MatSelectModule } from '@angular/material/select';
import { Router, RouterLink } from '@angular/router';
import { catchError, of, switchMap } from 'rxjs';
import { ExaminationDetail, ExaminationOption, PaperListItem } from '../../core/api/academic.models';
import { ExaminationsApi, PapersApi } from '../../core/api/academic.services';
import { Permissions } from '../../core/auth/permissions';
import { ApiError } from '../../core/http/api-error';
import { NotificationService } from '../../core/ui/notification.service';
import { Can } from '../../shared/can.directive';
import { Cell, Column, DataTable } from '../../shared/data-table';
import { FormDialogs } from '../../shared/form-dialog';
import { PageHeader } from '../../shared/page-header';
import { PagedList } from '../../shared/paged-list';
import { DATE, ExamTimePipe, RecordStatus } from '../../shared/record-status';
import { SearchField } from '../../shared/search-field';
import { scheduleFields } from '../examinations/examination-detail';

@Component({
  selector: 'gx-paper-list',
  imports: [PageHeader, DataTable, Cell, SearchField, RecordStatus, ExamTimePipe, Can, DatePipe, RouterLink, MatButtonModule, MatIcon, MatFormFieldModule, MatSelectModule],
  template: `
    <gx-page-header heading="Question papers & answer keys" description="Each paper holds the official question paper, its answer key and its marking rubric, on three tabs. The AI marks student answers against all three.">
      <button *gxCan="P.papersManage" mat-flat-button type="button" (click)="chooseExamination()"><mat-icon>add</mat-icon>Create paper</button>
    </gx-page-header>
    <section class="gx-card">
      <div class="gx-filters">
        <gx-search class="grow" label="Search title or subject" [value]="list.query()['search']" (search)="list.update({ search: $event })" />
        <mat-form-field subscriptSizing="dynamic"><mat-label>Examination</mat-label>
          <mat-select [value]="list.query()['examinationId'] ?? ''" (valueChange)="list.update({ examinationId: $event })" panelWidth="">
            <mat-option value="">All examinations</mat-option>
            @for (e of examinations(); track e.id) { <mat-option [value]="e.id + ''">{{ e.code }}</mat-option> }
          </mat-select></mat-form-field>
        <mat-form-field subscriptSizing="dynamic"><mat-label>Latest version</mat-label>
          <mat-select [value]="list.query()['status'] ?? ''" (valueChange)="list.update({ status: $event })">
            <mat-option value="">Any status</mat-option><mat-option value="draft">Draft</mat-option><mat-option value="submitted">Waiting for approval</mat-option><mat-option value="approved">Approved</mat-option>
          </mat-select></mat-form-field>
        @if (list.filtered()) { <button mat-button type="button" (click)="list.clear()">Clear filters</button> }
      </div>
      <gx-data-table label="Papers" [list]="list" [columns]="columns" emptyText="No papers yet" [clickable]="true" (rowClick)="open($event.id)">
        <ng-template gxCell="title" let-p><a [routerLink]="['/papers', p.id]" (click)="$event.stopPropagation()">{{ p.title }}</a><div class="gx-muted gx-small">{{ p.examinationCode }}</div></ng-template>
        <ng-template gxCell="subjectCode" let-p>{{ p.subjectCode }}<div class="gx-muted gx-small">{{ p.subjectName }}</div></ng-template>
        <ng-template gxCell="examDate" let-p>@if (p.examDate) { <span class="gx-nowrap">{{ p.examDate | date: date }}</span><div class="gx-muted gx-small gx-nowrap">{{ p | examTime }}</div> } @else { <span class="gx-muted">Not scheduled</span> }</ng-template>
        <ng-template gxCell="version" let-p><span class="gx-nowrap">{{ p.latestVersion }} <gx-record-status [status]="p.latestStatus" /></span></ng-template>
        <ng-template gxCell="marking" let-p>
          @if (p.hasApprovedVersion) {
            <div class="gx-nowrap"><a [routerLink]="['/papers', p.id]" [queryParams]="{ tab: 'answerKey' }" (click)="$event.stopPropagation()">Answer key</a>: {{ p.hasApprovedKey ? 'approved' : 'needed' }}</div>
            <div class="gx-nowrap"><a [routerLink]="['/papers', p.id]" [queryParams]="{ tab: 'rubric' }" (click)="$event.stopPropagation()">Rubric</a>: {{ p.hasApprovedRubric ? 'approved' : 'needed' }}</div>
          } @else { <span class="gx-muted">Waiting for the paper</span> }</ng-template>
      </gx-data-table>
    </section>
  `,
})
export class PaperList {
  private readonly api = inject(PapersApi);
  private readonly examinationsApi = inject(ExaminationsApi);
  private readonly forms = inject(FormDialogs);
  private readonly router = inject(Router);
  private readonly notify = inject(NotificationService);
  protected readonly P = Permissions;
  protected readonly date = DATE;
  protected readonly examinations = toSignal(this.examinationsApi.options().pipe(catchError(() => of([]))), { initialValue: [] });
  protected readonly list = new PagedList<PaperListItem>(q => this.api.list(q), { sortBy: 'examDate' });
  protected readonly columns: Column[] = [
    { key: 'title', label: 'Paper', sortable: true }, { key: 'subjectCode', label: 'Subject', sortable: true }, { key: 'paperType', label: 'Type' },
    { key: 'examDate', label: 'Examination date', sortable: true }, { key: 'totalMarks', label: 'Marks', align: 'end' }, { key: 'version', label: 'Version' }, { key: 'marking', label: 'Answer key & rubric' },
  ];

  protected open(id: number): void { void this.router.navigate(['/papers', id]); }

  protected chooseExamination(): void {
    this.examinationsApi.options().subscribe({ next: list => this.choose(list), error: e => this.notify.error(ApiError.from(e).message) });
  }
  private choose(examinations: ExaminationOption[]): void {
    // Two short steps, because the subjects on offer depend on the examination.
    const planning = examinations.filter(e => e.status === 'draft' || e.status === 'scheduled');
    const selected = planning.find(e => String(e.id) === this.list.query()['examinationId']);
    if (selected) return this.create(selected.id);
    this.forms.open<ExaminationDetail>({
      title: 'Create paper', submit: 'Next', width: '480px',
      fields: [{ key: 'id', label: 'Examination', type: 'select', required: true, hint: 'Draft and scheduled examinations are listed.', options: planning.map(e => ({ value: e.id, label: `${e.code} ${e.name}` })) }],
      save: v => this.examinationsApi.get(v['id']),
    }).subscribe(e => this.create(e.id));
  }

  private create(examinationId: number): void {
    this.examinationsApi.get(examinationId).pipe(switchMap(e => {
      const subjects = new Map(e.technologies.flatMap(t => t.subjects).map(s => [s.subjectId, `${s.code} ${s.name} (${s.maximumMarks} marks)`]));
      return this.forms.open({
        title: 'Create paper', submit: 'Create paper', note: `For ${e.name} (${e.code}).`,
        fields: [
          { key: 'subjectId', label: 'Subject', type: 'select', required: true, options: [...subjects].map(([value, label]) => ({ value, label })) },
          { key: 'title', label: 'Paper title', required: true, maxLength: 200 },
          { key: 'paperType', label: 'Paper type', value: 'A', required: true, maxLength: 30, hint: 'A, B or another official type.' },
          { key: 'totalMarks', label: 'Total marks', type: 'number', required: true, min: 1, max: 1000 },
          { key: 'instructions', label: 'Instructions', type: 'textarea', maxLength: 4000 },
          ...scheduleFields(),
        ],
        save: v => this.api.savePaper(undefined, { ...v, examinationId: e.id }),
      });
    })).subscribe({ next: ({ id }) => { this.notify.success('Paper created. Add its parts and questions next.'); this.open(id); }, error: e => this.notify.error(ApiError.from(e).message) });
  }
}
