import { DatePipe } from '@angular/common';
import { Component, computed, effect, inject, input, numberAttribute, signal } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { FormControl, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIcon } from '@angular/material/icon';
import { MatInput } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { Router, RouterLink } from '@angular/router';
import { finalize } from 'rxjs';
import { BookException, ExceptionType } from '../../core/api/scanning.models';
import { BookExceptionsApi } from '../../core/api/scanning.services';
import { AuthService } from '../../core/auth/auth.service';
import { Permission, Permissions } from '../../core/auth/permissions';
import { ApiError } from '../../core/http/api-error';
import { NotificationService } from '../../core/ui/notification.service';
import { BreadcrumbService } from '../../layout/breadcrumbs';
import { Cell, Column, DataTable } from '../../shared/data-table';
import { PageHeader } from '../../shared/page-header';
import { PagedList } from '../../shared/paged-list';
import { SearchField } from '../../shared/search-field';
import { StateMessage } from '../../shared/state-message';
import { StatusChip } from '../../shared/status-chip';
import { KpiCard } from '../dashboard/kpi-card';
import { EXCEPTION_TYPES, ScanLabelPipe, fixTab } from './scan-ui';

/** Whether this user may accept the exception as it stands. The server decides again. */
export function canSettle(e: BookException, can: (...p: Permission[]) => boolean): boolean {
  if (e.status !== 'open' || !e.canAccept) return false;
  return e.severity === 'critical' ? can(Permissions.answerBooksResolveCritical) : can(Permissions.answerBooksResolveExceptions, Permissions.answerBooksResolveCritical);
}

/** Screen 14: open exceptions across batches, by type and severity. */
@Component({
  selector: 'gx-exception-list',
  imports: [PageHeader, DataTable, Cell, SearchField, StatusChip, KpiCard, ScanLabelPipe, DatePipe, RouterLink, MatButtonModule, MatFormFieldModule, MatSelectModule],
  template: `
    <gx-page-header heading="Answer book exceptions" description="Problems found while scanning and checking answer books. A critical exception holds the book until it is corrected or settled by someone authorised." />
    @if (summary.hasValue() ? summary.value() : null; as s) {
      <section class="kpis" aria-label="Exceptions">
        <gx-kpi label="Open exceptions" icon="report" [value]="s.open" />
        <gx-kpi label="Critical" icon="pause_circle" [value]="s.critical" note="Hold the answer book" />
        <gx-kpi label="Warnings" icon="warning" [value]="s.warnings" note="Need a person to decide" />
        <gx-kpi label="Answer books on hold" icon="menu_book" [value]="s.booksOnHold" />
      </section>
      @if (s.byType.length) {
        <div class="types" aria-label="Open exceptions by type">
          @for (t of s.byType; track t.type + t.severity) {
            <button type="button" class="type" [class.active]="list.query()['type'] === t.type" (click)="list.update({ type: list.query()['type'] === t.type ? null : t.type })">
              <gx-status [tone]="t.severity === 'critical' ? 'bad' : 'warn'">{{ t.type | scanLabel: 'exception' }}</gx-status><strong>{{ t.count }}</strong></button>
          }
        </div>
      }
    }
    <section class="gx-card">
      <div class="gx-filters">
        <gx-search class="grow" label="Search answer book, batch or description" [value]="list.query()['search']" (search)="list.update({ search: $event })" />
        <mat-form-field subscriptSizing="dynamic"><mat-label>Type</mat-label>
          <mat-select [value]="list.query()['type'] ?? ''" (valueChange)="list.update({ type: $event })">
            <mat-option value="">Any type</mat-option>
            @for (t of types; track t[0]) { <mat-option [value]="t[0]">{{ t[1] }}</mat-option> }
          </mat-select></mat-form-field>
        <mat-form-field subscriptSizing="dynamic"><mat-label>Severity</mat-label>
          <mat-select [value]="list.query()['severity'] ?? ''" (valueChange)="list.update({ severity: $event })">
            <mat-option value="">Any severity</mat-option><mat-option value="critical">Critical</mat-option><mat-option value="warning">Warning</mat-option>
          </mat-select></mat-form-field>
        <mat-form-field subscriptSizing="dynamic"><mat-label>Status</mat-label>
          <mat-select [value]="list.query()['status'] ?? 'open'" (valueChange)="list.update({ status: $event === 'open' ? null : $event })">
            <mat-option value="open">Open</mat-option><mat-option value="resolved">Settled</mat-option>
          </mat-select></mat-form-field>
        @if (list.filtered()) { <button mat-button type="button" (click)="list.clear()">Clear filters</button> }
      </div>
      @if (list.query()['answerBookId'] || list.query()['batchId']) {
        <p class="gx-small gx-muted scope">Showing one {{ list.query()['answerBookId'] ? 'answer book' : 'batch' }} only.</p>
      }
      <gx-data-table label="Exceptions" [list]="list" [columns]="columns" emptyText="No exceptions. Every answer book is clear." [clickable]="true" (rowClick)="open($event)">
        <ng-template gxCell="answerBookCode" let-e><a class="gx-code" [routerLink]="['/scanning/exceptions', e.id]" (click)="$event.stopPropagation()">{{ e.answerBookCode }}</a>
          <div class="gx-muted gx-small">{{ e.batchNumber }}@if (e.pageSequence) { · page {{ e.pageSequence }} }</div></ng-template>
        <ng-template gxCell="type" let-e><gx-status [tone]="e.severity === 'critical' ? 'bad' : 'warn'">{{ e.type | scanLabel: 'exception' }}</gx-status>
          <div class="gx-muted gx-small">{{ e.severity === 'critical' ? 'Critical' : 'Warning' }}</div></ng-template>
        <ng-template gxCell="description" let-e><span class="desc">{{ e.description }}</span></ng-template>
        <ng-template gxCell="raisedAt" let-e><span class="gx-nowrap">{{ e.raisedAt | date: 'd MMM y, h:mm a' }}</span></ng-template>
        <ng-template gxCell="status" let-e>@if (e.status === 'open') { <gx-status tone="warn">Open</gx-status> }
          @else { <gx-status tone="good">{{ e.resolution === 'accepted' ? 'Accepted' : e.resolution === 'rejected' ? 'Book rejected' : 'Corrected' }}</gx-status><div class="gx-muted gx-small">{{ e.resolvedBy ?? 'GradeX' }}</div> }</ng-template>
      </gx-data-table>
    </section>
  `,
  styles: `
    .kpis { display: grid; grid-template-columns: repeat(auto-fit, minmax(190px, 1fr)); gap: 14px; margin-bottom: 14px; }
    .types { display: flex; flex-wrap: wrap; gap: 8px; margin-bottom: 16px; }
    .type { display: inline-flex; align-items: center; gap: 8px; padding: 5px 9px; font: inherit; border: 1px solid var(--gx-line); border-radius: 6px; background: var(--gx-white); cursor: pointer; }
    .type.active { outline: 2px solid var(--gx-accent); } .type:hover { background: var(--gx-hover); }
    .desc { display: block; max-width: 60ch; overflow-wrap: anywhere; } .scope { padding: 0 20px; }
  `,
})
export class ExceptionList {
  private readonly api = inject(BookExceptionsApi);
  private readonly router = inject(Router);
  protected readonly types = Object.entries(EXCEPTION_TYPES) as [ExceptionType, string][];
  protected readonly list = new PagedList<BookException>(q => this.api.list(q));
  protected readonly summary = rxResource({ params: () => this.list.query()['batchId'], stream: ({ params }) => this.api.summary(params ? Number(params) : undefined) });
  protected readonly columns: Column[] = [
    { key: 'answerBookCode', label: 'Answer book' }, { key: 'type', label: 'Exception' }, { key: 'description', label: 'Description' },
    { key: 'raisedAt', label: 'Raised' }, { key: 'status', label: 'Status' },
  ];
  protected open(e: BookException): void { void this.router.navigate(['/scanning/exceptions', e.id]); }
}

/** Screen 15: one exception, where it is fixed, and accepting it with a reason. */
@Component({
  selector: 'gx-exception-detail',
  imports: [PageHeader, StateMessage, StatusChip, ScanLabelPipe, DatePipe, RouterLink, ReactiveFormsModule, MatButtonModule, MatIcon, MatFormFieldModule, MatInput],
  template: `
    @if (data.error(); as e) {
      <div class="gx-card"><gx-state icon="report" heading="This exception could not be opened" [message]="message(e)" [retryable]="true" (retry)="data.reload()" /></div>
    } @else if (data.value(); as e) {
      <gx-page-header [heading]="(e.type | scanLabel: 'exception')" [description]="'Answer book ' + e.answerBookCode + ' · batch ' + e.batchNumber">
        <a mat-stroked-button [routerLink]="['/scanning/answer-books', e.answerBookId, tab()]"><mat-icon>menu_book</mat-icon>Open the answer book</a>
      </gx-page-header>
      <div class="grid">
        <section class="gx-card gx-card-pad">
          <dl class="gx-facts">
            <div><dt>Severity</dt><dd><gx-status [tone]="e.severity === 'critical' ? 'bad' : 'warn'">{{ e.severity === 'critical' ? 'Critical: the book is on hold' : 'Warning' }}</gx-status></dd></div>
            <div><dt>Status</dt><dd>{{ e.status === 'open' ? 'Open' : 'Settled' }}</dd></div>
            <div><dt>Raised</dt><dd>{{ e.raisedAt | date: 'd MMM y, h:mm:ss a' }}</dd></div>
            @if (e.pageSequence) { <div><dt>Page</dt><dd>{{ e.pageSequence }}</dd></div> }
            @if (e.expected) { <div><dt>Expected (PBTE record)</dt><dd>{{ e.expected }}</dd></div> }
            @if (e.found) { <div><dt>Found</dt><dd>{{ e.found }}</dd></div> }
          </dl>
          <p class="desc">{{ e.description }}</p>
          <p class="gx-alert info"><mat-icon>build</mat-icon><span><strong>How to settle it:</strong> {{ e.remedy }}
            <a [routerLink]="['/scanning/answer-books', e.answerBookId, tab()]">Go there</a></span></p>
        </section>

        <section class="gx-card gx-card-pad">
          @if (e.status === 'resolved') {
            <h2>Settled</h2>
            <dl class="gx-facts">
              <div><dt>How</dt><dd>{{ e.resolution === 'accepted' ? 'Accepted as it is' : e.resolution === 'rejected' ? 'The answer book was rejected' : 'Corrected' }}</dd></div>
              <div><dt>By</dt><dd>{{ e.resolvedBy ?? 'GradeX, when the problem was no longer found' }}</dd></div>
              <div><dt>When</dt><dd>{{ e.resolvedAt | date: 'd MMM y, h:mm:ss a' }}</dd></div>
              @if (e.resolutionNote) { <div><dt>Reason</dt><dd>{{ e.resolutionNote }}</dd></div> }
            </dl>
          } @else if (settle()) {
            <h2>Accept as it is</h2>
            <p class="gx-muted">Use this only when the record is right as it stands, for example a signature that is present but faint. Your name, the time and the reason are kept.
              @if (e.severity === 'critical') { This is a critical exception: accepting it needs the authority to settle mismatches. }</p>
            <form (submit)="$event.preventDefault(); accept(e)" class="gx-form">
              @if (error(); as message) { <p class="gx-alert error" role="alert">{{ message }}</p> }
              <mat-form-field><mat-label>Reason</mat-label><textarea matInput [formControl]="reason" rows="3" maxlength="500"></textarea>
                <mat-error>Say why the exception can be accepted.</mat-error></mat-form-field>
              <div class="gx-row"><button mat-flat-button type="submit" [disabled]="busy()"><mat-icon>task_alt</mat-icon>Accept exception</button></div>
            </form>
          } @else {
            <h2>Correct it on the answer book</h2>
            <p class="gx-muted">@if (!e.canAccept) { This exception cannot be accepted as it stands: correct the record, or reject the answer book. It closes by itself once the problem is no longer found. }
              @else { You do not have the authority to accept this exception. }</p>
          }
        </section>
      </div>
    } @else { <div class="gx-card"><gx-state icon="hourglass_empty" heading="Loading…" /></div> }
  `,
  styles: `
    .grid { display: grid; grid-template-columns: repeat(auto-fit, minmax(340px, 1fr)); gap: 16px; }
    h2 { margin: 0 0 10px; } .desc { margin: 16px 0; overflow-wrap: anywhere; } .gx-alert a { margin-left: 6px; }
  `,
})
export class ExceptionDetail {
  private readonly api = inject(BookExceptionsApi);
  private readonly auth = inject(AuthService);
  private readonly notify = inject(NotificationService);
  private readonly breadcrumb = inject(BreadcrumbService);
  readonly id = input.required({ transform: numberAttribute });
  protected readonly data = rxResource({ params: () => this.id(), stream: ({ params }) => this.api.get(params) });
  protected readonly tab = computed(() => { const e = this.data.hasValue() ? this.data.value() : null; return e ? fixTab(e.type) : 'overview'; });
  protected readonly settle = computed(() => { const e = this.data.hasValue() ? this.data.value() : null; return !!e && canSettle(e, (...p) => this.auth.can(...p)); });
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly reason = new FormControl('', { nonNullable: true, validators: [Validators.required, Validators.pattern(/\S/)] });

  constructor() {
    effect(() => { const e = this.data.hasValue() ? this.data.value() : null; this.breadcrumb.current.set(e ? `${e.answerBookCode}: ${EXCEPTION_TYPES[e.type]}` : null); });
  }
  ngOnDestroy(): void { this.breadcrumb.current.set(null); }

  protected message(e: unknown): string { return ApiError.from(e).message; }

  protected accept(e: BookException): void {
    if (this.reason.invalid) return this.reason.markAsTouched();
    this.busy.set(true);
    this.error.set(null);
    this.api.accept(e.id, this.reason.value.trim()).pipe(finalize(() => this.busy.set(false))).subscribe({
      next: () => { this.notify.success('Exception accepted. The answer book was checked again.'); this.reason.reset(); this.data.reload(); },
      error: (err: unknown) => this.error.set(ApiError.from(err).message),
    });
  }
}
