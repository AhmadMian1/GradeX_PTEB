import { DatePipe } from '@angular/common';
import { Injectable, Component, inject } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIcon } from '@angular/material/icon';
import { MatSelectModule } from '@angular/material/select';
import { Router, RouterLink } from '@angular/router';
import { Observable, catchError, map, of, switchMap } from 'rxjs';
import { Batch, BatchListItem, ScanExaminationOption } from '../../core/api/scanning.models';
import { ScanningApi } from '../../core/api/scanning.services';
import { Permissions } from '../../core/auth/permissions';
import { Can } from '../../shared/can.directive';
import { Cell, Column, DataTable } from '../../shared/data-table';
import { Field, FormDialogs, FormValues } from '../../shared/form-dialog';
import { PageHeader } from '../../shared/page-header';
import { PagedList } from '../../shared/paged-list';
import { RecordStatus } from '../../shared/record-status';
import { SearchField } from '../../shared/search-field';

const today = () => new Date().toISOString().slice(0, 10);

/** The create and edit batch form (screen 3). Its choices are loaded when it opens, from active examinations with an approved paper. */
@Injectable({ providedIn: 'root' })
export class BatchForms {
  private readonly api = inject(ScanningApi);
  private readonly forms = inject(FormDialogs);

  open(batch?: Batch): Observable<number> {
    return this.api.options().pipe(switchMap(options => this.forms.open<{ id: number } | true>({
      title: batch ? `Change ${batch.batchNumber}` : 'Create scanning batch',
      submit: batch ? 'Save' : 'Create batch',
      note: batch ? 'A batch can be changed only while it is a draft.'
        : 'A batch holds the answer books of one paper of an active examination. Candidates are found later by the roll number on each cover, never from the barcode.',
      fields: this.fields(options, batch),
      save: v => batch ? this.api.updateBatch(batch.id, { ...v, rowVersion: batch.rowVersion }).pipe(map(() => true as const)) : this.api.createBatch(v),
    })), map(result => result === true ? batch!.id : result.id));
  }

  private fields(options: ScanExaminationOption[], batch?: Batch): Field[] {
    const exam = (v: FormValues) => options.find(e => e.id === (v['examinationId'] ?? batch?.examinationId));
    const paper = (v: FormValues) => exam(v)?.papers.find(p => p.id === v['paperId']);
    const fields: Field[] = [
      { key: 'paperId', label: 'Paper', type: 'select', required: true, value: batch?.paperId,
        options: v => (exam(v)?.papers ?? []).map(p => ({ value: p.id, label: `${p.subjectCode} ${p.subjectName}, paper ${p.paperType}${p.examDate ? ` (${p.examDate})` : ''}` })),
        hint: 'Only papers with an approved version can be scanned.' },
      { key: 'technologyId', label: 'Technology', type: 'select', value: batch?.technologyId,
        options: v => (paper(v)?.technologies ?? []).map(t => ({ value: t.id, label: t.name })),
        hint: 'Leave empty when the batch mixes technologies that sit this paper.' },
      { key: 'centre', label: 'Examination centre', type: 'select', value: batch?.centre,
        options: v => (exam(v)?.centres ?? []).map(c => ({ value: c, label: c })) },
      { key: 'scanDate', label: 'Scan date', type: 'date', required: true, value: batch?.scanDate ?? today() },
      { key: 'description', label: 'Description', type: 'textarea', maxLength: 500, value: batch?.description, hint: 'For example: bundle numbers or the room the books came from.' },
    ];
    return batch ? fields : [
      { key: 'examinationId', label: 'Examination', type: 'select', required: true,
        options: options.map(e => ({ value: e.id, label: `${e.code}: ${e.name} (${e.session})` })), hint: 'Only active examinations are listed.' },
      ...fields,
    ];
  }
}

/** Screen 2: scanning batches. */
@Component({
  selector: 'gx-batch-list',
  imports: [PageHeader, DataTable, Cell, SearchField, RecordStatus, Can, DatePipe, RouterLink, MatButtonModule, MatIcon, MatFormFieldModule, MatSelectModule],
  template: `
    <gx-page-header heading="Scanning batches" description="Each batch holds the scanned answer books of one paper. Open a batch to upload scans.">
      <button *gxCan="P.scanningManage" mat-flat-button type="button" (click)="create()"><mat-icon>add</mat-icon>Create batch</button>
    </gx-page-header>
    <section class="gx-card">
      <div class="gx-filters">
        <gx-search class="grow" label="Search batch, subject, examination or centre" [value]="list.query()['search']" (search)="list.update({ search: $event })" />
        <mat-form-field subscriptSizing="dynamic"><mat-label>Examination</mat-label>
          <mat-select [value]="list.query()['examinationId'] ?? ''" (valueChange)="list.update({ examinationId: $event })">
            <mat-option value="">All examinations</mat-option>
            @for (e of options.value() ?? []; track e.id) { <mat-option [value]="'' + e.id">{{ e.code }}</mat-option> }
          </mat-select></mat-form-field>
        <mat-form-field subscriptSizing="dynamic"><mat-label>Status</mat-label>
          <mat-select [value]="list.query()['status'] ?? ''" (valueChange)="list.update({ status: $event })">
            <mat-option value="">Any status</mat-option><mat-option value="draft">Draft</mat-option><mat-option value="open">Open</mat-option><mat-option value="closed">Closed</mat-option>
          </mat-select></mat-form-field>
        @if (list.filtered()) { <button mat-button type="button" (click)="list.clear()">Clear filters</button> }
      </div>
      <gx-data-table label="Scanning batches" [list]="list" [columns]="columns" emptyText="No batches yet" [clickable]="true" (rowClick)="open($event)">
        <ng-template gxCell="batchNumber" let-b><a [routerLink]="['/scanning/batches', b.id]" (click)="$event.stopPropagation()" class="gx-code">{{ b.batchNumber }}</a>
          <div class="gx-muted gx-small">{{ b.examinationCode }} · {{ b.session }}</div></ng-template>
        <ng-template gxCell="subjectCode" let-b>{{ b.subjectCode }} {{ b.subjectName }}<div class="gx-muted gx-small">Paper {{ b.paperType }}@if (b.technology) { · {{ b.technology }} }@if (b.centre) { · {{ b.centre }} }</div></ng-template>
        <ng-template gxCell="scanDate" let-b><span class="gx-nowrap">{{ b.scanDate | date: 'd MMM y' }}</span><div class="gx-muted gx-small">{{ b.operator }}</div></ng-template>
        <ng-template gxCell="books" let-b><strong>{{ b.books }}</strong>
          <div class="gx-muted gx-small gx-nowrap">@if (b.processing) { {{ b.processing }} reading · }{{ b.pending }} to check · {{ b.exceptions }} on hold · {{ b.verified + b.approved }} done</div></ng-template>
        <ng-template gxCell="status" let-b><gx-record-status [status]="b.status" /></ng-template>
      </gx-data-table>
    </section>
  `,
})
export class BatchList {
  private readonly api = inject(ScanningApi);
  private readonly router = inject(Router);
  private readonly batchForms = inject(BatchForms);
  protected readonly P = Permissions;
  protected readonly options = rxResource({ stream: () => this.api.options().pipe(catchError(() => of([]))) });
  protected readonly list = new PagedList<BatchListItem>(q => this.api.batches(q));
  protected readonly columns: Column[] = [
    { key: 'batchNumber', label: 'Batch' }, { key: 'subjectCode', label: 'Paper' }, { key: 'scanDate', label: 'Scanned' },
    { key: 'books', label: 'Answer books' }, { key: 'status', label: 'Status' },
  ];

  protected create(): void { this.batchForms.open().subscribe(id => void this.router.navigate(['/scanning/batches', id])); }
  protected open(b: BatchListItem): void { void this.router.navigate(['/scanning/batches', b.id]); }
}
