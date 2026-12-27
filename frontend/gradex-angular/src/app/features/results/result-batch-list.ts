import { DatePipe } from '@angular/common';
import { Component, Injectable, inject } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIcon } from '@angular/material/icon';
import { MatSelectModule } from '@angular/material/select';
import { Router, RouterLink } from '@angular/router';
import { Observable, catchError, forkJoin, map, of, switchMap } from 'rxjs';
import { ExaminationsApi } from '../../core/api/academic.services';
import { ExaminationDetail } from '../../core/api/academic.models';
import { ResultBatchListItem } from '../../core/api/result.models';
import { ResultsApi } from '../../core/api/result.services';
import { Permissions } from '../../core/auth/permissions';
import { Can } from '../../shared/can.directive';
import { Cell, Column, DataTable } from '../../shared/data-table';
import { FormDialogs, FormValues } from '../../shared/form-dialog';
import { PageHeader } from '../../shared/page-header';
import { PagedList } from '../../shared/paged-list';
import { StatusChip } from '../../shared/status-chip';

/** The compile form. Examinations and their technologies are loaded when it opens. */
@Injectable({ providedIn: 'root' })
export class CompileForm {
  private readonly api = inject(ResultsApi);
  private readonly exams = inject(ExaminationsApi);
  private readonly forms = inject(FormDialogs);

  open(): Observable<number> {
    return this.exams.options().pipe(
      map(options => options.filter(e => e.status === 'inProgress' || e.status === 'completed')),
      switchMap(options => options.length ? forkJoin(options.map(e => this.exams.get(e.id))) : of([] as ExaminationDetail[])),
      switchMap(details => this.forms.open<{ id: number }>({
        title: 'Compile results',
        submit: 'Compile',
        note: 'Results are built only from marks a Super Admin approved in Physical Examination Control, then checked at once. They stay provisional: marks and percentage only, until the official PBTE result rules are configured.',
        fields: [
          { key: 'examinationId', label: 'Examination', type: 'select', required: true,
            options: details.map(e => ({ value: e.id, label: `${e.code}: ${e.name} (${e.session})` })), hint: 'Only active or completed examinations are listed.' },
          { key: 'technologyId', label: 'Technology', type: 'select',
            options: (v: FormValues) => (details.find(e => e.id === v['examinationId'])?.technologies ?? []).map(t => ({ value: t.technologyId, label: t.name })),
            hint: 'Leave empty for every technology of the examination.' },
        ],
        save: v => this.api.compile({ examinationId: v['examinationId'] as number, technologyId: (v['technologyId'] as number | null) ?? null }),
      })),
      map(result => result.id));
  }
}

/** Result batches: each a compilation of candidate results for one examination. */
@Component({
  selector: 'gx-result-batch-list',
  imports: [PageHeader, DataTable, Cell, Can, StatusChip, DatePipe, RouterLink, MatButtonModule, MatIcon, MatFormFieldModule, MatSelectModule],
  template: `
    <gx-page-header heading="Result compilation" description="Candidate results compiled from approved subject marks, then validated. Approval and publication follow in the next stages.">
      <a mat-stroked-button routerLink="/results/subject-marks"><mat-icon>fact_check</mat-icon>Approved subject marks</a>
      <button *gxCan="P.resultsCompile" mat-flat-button type="button" (click)="compile()"><mat-icon>calculate</mat-icon>Compile results</button>
    </gx-page-header>
    <p class="gx-alert info"><span>Results are <strong>provisional</strong>: marks and percentage only. Pass, fail and grades follow once the official PBTE result rules are configured.</span></p>
    <section class="gx-card">
      <div class="gx-filters">
        <mat-form-field subscriptSizing="dynamic"><mat-label>Examination</mat-label>
          <mat-select [value]="list.query()['examinationId'] ?? ''" (valueChange)="list.update({ examinationId: $event })">
            <mat-option value="">All examinations</mat-option>
            @for (e of exams.value() ?? []; track e.id) { <mat-option [value]="'' + e.id">{{ e.code }}</mat-option> }
          </mat-select></mat-form-field>
        <mat-form-field subscriptSizing="dynamic"><mat-label>Status</mat-label>
          <mat-select [value]="list.query()['status'] ?? ''" (valueChange)="list.update({ status: $event })">
            <mat-option value="">Any status</mat-option><mat-option value="draft">Draft</mat-option><mat-option value="discarded">Discarded</mat-option>
          </mat-select></mat-form-field>
        @if (list.filtered()) { <button mat-button type="button" (click)="list.clear()">Clear filters</button> }
      </div>
      <gx-data-table label="Result batches" [list]="list" [columns]="columns" emptyText="No results compiled yet" [clickable]="true" (rowClick)="open($event)">
        <ng-template gxCell="number" let-b><a class="gx-code" [routerLink]="['/results/batches', b.id]" (click)="$event.stopPropagation()">{{ b.number }}</a></ng-template>
        <ng-template gxCell="examination" let-b>{{ b.examinationCode }} {{ b.examinationName }}<div class="gx-muted gx-small">{{ b.technology ?? 'All technologies' }}</div></ng-template>
        <ng-template gxCell="candidates" let-b><strong>{{ b.completed }}</strong> of {{ b.candidates }} complete</ng-template>
        <ng-template gxCell="validation" let-b>
          @if (b.status === 'discarded') { <gx-status tone="neutral">Discarded</gx-status> }
          @else if (b.validationPassed) { <gx-status tone="good">All checks passed</gx-status> }
          @else { <gx-status tone="bad">Exceptions to settle</gx-status> }</ng-template>
        <ng-template gxCell="compiledAt" let-b><span class="gx-nowrap">{{ b.compiledAt | date: 'd MMM y, h:mm a' }}</span><div class="gx-muted gx-small">{{ b.compiledBy }}</div></ng-template>
      </gx-data-table>
    </section>
  `,
})
export class ResultBatchList {
  private readonly api = inject(ResultsApi);
  private readonly router = inject(Router);
  private readonly compileForm = inject(CompileForm);
  protected readonly P = Permissions;
  protected readonly exams = rxResource({ stream: () => inject(ExaminationsApi).options().pipe(catchError(() => of([]))) });
  protected readonly list = new PagedList<ResultBatchListItem>(q => this.api.batches(q));
  protected readonly columns: Column[] = [
    { key: 'number', label: 'Batch' }, { key: 'examination', label: 'Examination' }, { key: 'candidates', label: 'Candidates' },
    { key: 'validation', label: 'Validation' }, { key: 'compiledAt', label: 'Compiled' },
  ];

  protected compile(): void { this.compileForm.open().subscribe(id => void this.router.navigate(['/results/batches', id])); }
  protected open(b: ResultBatchListItem): void { void this.router.navigate(['/results/batches', b.id]); }
}
