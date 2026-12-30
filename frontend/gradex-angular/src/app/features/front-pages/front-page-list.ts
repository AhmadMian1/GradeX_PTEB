import { DatePipe } from '@angular/common';
import { Component, inject } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIcon } from '@angular/material/icon';
import { MatSelectModule } from '@angular/material/select';
import { Router, RouterLink } from '@angular/router';
import { FrontPageListItem } from '../../core/api/front-page.models';
import { FrontPagesApi } from '../../core/api/front-page.services';
import { Permissions } from '../../core/auth/permissions';
import { Can } from '../../shared/can.directive';
import { Cell, Column, DataTable } from '../../shared/data-table';
import { PageHeader } from '../../shared/page-header';
import { PagedList } from '../../shared/paged-list';
import { SearchField } from '../../shared/search-field';
import { FRONT_PAGE_STATUSES, FrontPageStatusChip } from './front-page-ui';

/** Every front page uploaded, with what is still waiting for a person. */
@Component({
  selector: 'gx-front-page-list',
  imports: [PageHeader, DataTable, Cell, SearchField, FrontPageStatusChip, Can, DatePipe, RouterLink, MatButtonModule, MatIcon, MatFormFieldModule, MatSelectModule],
  template: `
    <gx-page-header heading="Front pages" description="Front pages of student answer sheets. Each one is read on the GradeX server, checked by a person and then saved.">
      <a *gxCan="P.frontPagesScan" mat-flat-button routerLink="/front-pages/scan"><mat-icon>document_scanner</mat-icon>Scan a front page</a>
    </gx-page-header>
    <section class="gx-card">
      <div class="gx-filters">
        <gx-search class="grow" label="Search number, barcode, serial, roll number or subject code" [value]="list.query()['search']" (search)="list.update({ search: $event })" />
        <mat-form-field subscriptSizing="dynamic"><mat-label>Status</mat-label>
          <mat-select [value]="list.query()['status'] ?? ''" (valueChange)="list.update({ status: $event })">
            <mat-option value="">Any status</mat-option>
            @for (s of statuses; track s[0]) { <mat-option [value]="s[0]">{{ s[1].label }}</mat-option> }
          </mat-select></mat-form-field>
        @if (list.filtered()) { <button mat-button type="button" (click)="list.clear()">Clear filters</button> }
      </div>
      <gx-data-table label="Front pages" [list]="list" [columns]="columns" emptyText="No front pages scanned yet" [clickable]="true" (rowClick)="open($event)">
        <ng-template gxCell="number" let-f><a class="gx-code" [routerLink]="['/front-pages', f.id]" (click)="$event.stopPropagation()">{{ f.number }}</a></ng-template>
        <ng-template gxCell="barcode" let-f>{{ f.barcode ?? f.serialNumber ?? '–' }}</ng-template>
        <ng-template gxCell="rollNumber" let-f>{{ f.rollNumber ?? '–' }}</ng-template>
        <ng-template gxCell="subjectCode" let-f>{{ f.subjectCode ?? '–' }}</ng-template>
        <ng-template gxCell="uploadedAt" let-f><span class="gx-nowrap">{{ f.uploadedAt | date: 'd MMM y, h:mm a' }}</span><div class="gx-muted gx-small">{{ f.uploadedBy }}</div></ng-template>
        <ng-template gxCell="status" let-f><gx-front-page-status [status]="f.status" />
          @if (f.status === 'review' && f.toCheck) { <div class="gx-small gx-muted">{{ f.toCheck }} {{ f.toCheck === 1 ? 'field' : 'fields' }} to check</div> }
          @if (f.savedAt) { <div class="gx-small gx-muted">{{ f.savedAt | date: 'd MMM, h:mm a' }} by {{ f.savedBy }}</div> }</ng-template>
      </gx-data-table>
    </section>
  `,
})
export class FrontPageList {
  private readonly api = inject(FrontPagesApi);
  private readonly router = inject(Router);
  protected readonly P = Permissions;
  protected readonly statuses = Object.entries(FRONT_PAGE_STATUSES);
  protected readonly list = new PagedList<FrontPageListItem>(q => this.api.list(q));
  protected readonly columns: Column[] = [
    { key: 'number', label: 'Front page' }, { key: 'barcode', label: 'Barcode / serial' }, { key: 'rollNumber', label: 'Roll number' },
    { key: 'subjectCode', label: 'Subject code' }, { key: 'uploadedAt', label: 'Uploaded' }, { key: 'status', label: 'Status' },
  ];
  protected open(f: FrontPageListItem): void { void this.router.navigate(['/front-pages', f.id]); }
}
