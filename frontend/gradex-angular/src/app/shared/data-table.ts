import { NgTemplateOutlet } from '@angular/common';
import { Component, Directive, TemplateRef, computed, contentChildren, inject, input, output } from '@angular/core';
import { MatPaginatorModule, PageEvent } from '@angular/material/paginator';
import { MatSortModule, Sort } from '@angular/material/sort';
import { MatTableModule } from '@angular/material/table';
import { PagedList } from './paged-list';
import { StateMessage } from './state-message';

export interface Column { key: string; label: string; sortable?: boolean; align?: 'end'; }

/** Custom cell: <ng-template gxCell="status" let-row>...</ng-template>. Columns without one show row[key]. */
@Directive({ selector: 'ng-template[gxCell]' })
export class Cell {
  readonly gxCell = input.required<string>();
  readonly template = inject<TemplateRef<{ $implicit: any }>>(TemplateRef);
}

/** Server-paged table with sorting, loading, empty and error states. Project <gx-filters> style content above it. */
@Component({
  selector: 'gx-data-table',
  imports: [MatTableModule, MatSortModule, MatPaginatorModule, NgTemplateOutlet, StateMessage],
  template: `
    @if (list().error(); as error) {
      <gx-state icon="cloud_off" heading="This list could not be loaded" [message]="error" [retryable]="true" (retry)="list().reload()" />
    } @else {
      <div class="scroll" [class.stale]="list().loading()" [attr.aria-busy]="list().loading()">
        <table mat-table [dataSource]="rows()" matSort matSortDisableClear [matSortActive]="list().query()['sortBy'] ?? ''"
          [matSortDirection]="list().query()['descending'] === 'true' ? 'desc' : 'asc'" (matSortChange)="sort($event)" [attr.aria-label]="label()">
          @for (column of columns(); track column.key) {
            <ng-container [matColumnDef]="column.key">
              <th mat-header-cell *matHeaderCellDef [mat-sort-header]="column.key" [disabled]="!column.sortable" [class.end]="column.align">{{ column.label }}</th>
              <td mat-cell *matCellDef="let row" [class.end]="column.align">
                @if (templates()[column.key]; as template) { <ng-container [ngTemplateOutlet]="template" [ngTemplateOutletContext]="{ $implicit: row }" /> }
                @else { {{ row[column.key] ?? '–' }} }
              </td>
            </ng-container>
          }
          <tr mat-header-row *matHeaderRowDef="keys()"></tr>
          <tr mat-row *matRowDef="let row; columns: keys()" [class.clickable]="clickable()" (click)="clickable() && rowClick.emit(row)"></tr>
        </table>
      </div>
      @if (rows().length === 0) {
        @if (list().loading()) { <gx-state icon="hourglass_empty" heading="Loading…" /> }
        @else if (list().filtered()) { <gx-state icon="search_off" heading="Nothing matches these filters" message="Change or clear the filters to see more." /> }
        @else { <gx-state [heading]="emptyText()" /> }
      }
      <mat-paginator [length]="list().total()" [pageIndex]="list().page() - 1" [pageSize]="list().pageSize()" [pageSizeOptions]="[10, 25, 50, 100]" (page)="paged($event)" [attr.aria-label]="label() + ' pages'" />
    }
  `,
  styles: `
    .scroll { overflow-x: auto; transition: opacity .15s; }
    .stale { opacity: .55; }
    table { width: 100%; min-width: 640px; background: transparent; }
    th { white-space: nowrap; }
    td { padding-top: 10px; padding-bottom: 10px; }
    .end { text-align: right; }
    .clickable { cursor: pointer; }
    .clickable:hover { background: var(--gx-hover); }
    mat-paginator { background: transparent; }
  `,
})
export class DataTable<T> {
  readonly list = input.required<PagedList<T>>();
  readonly columns = input.required<Column[]>();
  readonly label = input.required<string>();
  readonly emptyText = input('There is nothing here yet');
  readonly clickable = input(false);
  readonly rowClick = output<T>();
  private readonly cells = contentChildren(Cell);

  protected readonly rows = computed(() => this.list().items());
  protected readonly keys = computed(() => this.columns().map(c => c.key));
  protected readonly templates = computed<Record<string, TemplateRef<any>>>(() => Object.fromEntries(this.cells().map(c => [c.gxCell(), c.template])));

  protected sort(sort: Sort): void {
    this.list().update({ sortBy: sort.active, descending: sort.direction === 'desc' ? 'true' : null });
  }
  protected paged(event: PageEvent): void {
    const sizeChanged = event.pageSize !== this.list().pageSize();
    this.list().update({ page: sizeChanged ? null : String(event.pageIndex + 1), pageSize: String(event.pageSize) });
  }
}
