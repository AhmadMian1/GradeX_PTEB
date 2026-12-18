import { DatePipe } from '@angular/common';
import { Component, computed, inject } from '@angular/core';
import { rxResource, toSignal } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIcon } from '@angular/material/icon';
import { MatInput } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { catchError, of } from 'rxjs';
import { ScanningApi } from '../../core/api/scanning.services';
import { Permissions } from '../../core/auth/permissions';
import { ApiError } from '../../core/http/api-error';
import { Can } from '../../shared/can.directive';
import { auditLabel } from '../../shared/audit-activity';
import { PageHeader } from '../../shared/page-header';
import { StateMessage } from '../../shared/state-message';
import { KpiCard } from '../dashboard/kpi-card';
import { BOOK_STATUSES, BookStatus } from './scan-ui';

/** Screen 1: scanning figures for one examination, batch or period. Filters live in the URL. */
@Component({
  selector: 'gx-scanning-dashboard',
  imports: [PageHeader, StateMessage, KpiCard, BookStatus, Can, DatePipe, RouterLink, MatButtonModule, MatIcon, MatFormFieldModule, MatSelectModule, MatInput],
  template: `
    <gx-page-header heading="Scanning dashboard" description="Answer books scanned, verified and handed over to evaluation, from the GradeX database.">
      <a *gxCan="P.scanningManage" mat-flat-button routerLink="/scanning/batches"><mat-icon>add_photo_alternate</mat-icon>Scan answer books</a>
      <button mat-stroked-button type="button" (click)="data.reload()" [disabled]="data.isLoading()"><mat-icon>refresh</mat-icon>Refresh</button>
    </gx-page-header>

    <div class="gx-filters gx-card gx-card-pad filters">
      <mat-form-field subscriptSizing="dynamic"><mat-label>Examination</mat-label>
        <mat-select [value]="query()['examinationId'] ?? ''" (valueChange)="filter({ examinationId: $event })">
          <mat-option value="">All active examinations</mat-option>
          @for (e of options.value() ?? []; track e.id) { <mat-option [value]="'' + e.id">{{ e.code }}: {{ e.name }}</mat-option> }
        </mat-select></mat-form-field>
      <mat-form-field subscriptSizing="dynamic"><mat-label>Uploaded from</mat-label>
        <input matInput type="date" [value]="query()['from'] ?? ''" (change)="filter({ from: $any($event.target).value })"></mat-form-field>
      <mat-form-field subscriptSizing="dynamic"><mat-label>Uploaded to</mat-label>
        <input matInput type="date" [value]="query()['to'] ?? ''" (change)="filter({ to: $any($event.target).value })"></mat-form-field>
      @if (filtered()) { <button mat-button type="button" (click)="clear()">Clear filters</button> }
    </div>

    @if (errorText(); as message) {
      <div class="gx-card"><gx-state icon="cloud_off" heading="The scanning figures could not be loaded" [message]="message" [retryable]="true" (retry)="data.reload()" /></div>
    } @else if (data.value(); as d) {
      <section class="kpis" aria-label="Answer books">
        <gx-kpi label="Batches" icon="inventory_2" [value]="d.kpis.totalBatches" [note]="d.kpis.openBatches + ' open for scanning'" />
        <gx-kpi label="Answer books uploaded" icon="menu_book" [value]="d.kpis.booksUploaded" [note]="d.kpis.processing + ' being read'" />
        <gx-kpi label="Waiting for verification" icon="fact_check" [value]="d.kpis.pendingVerification" note="Barcode, cover, candidate or pages to check" />
        <gx-kpi label="Barcode failures" icon="qr_code_scanner" [value]="d.kpis.barcodeFailed" note="Unreadable, unknown or reused" />
        <gx-kpi label="Page exceptions" icon="find_in_page" [value]="d.kpis.pageExceptions" note="Pages a person must look at" />
        <gx-kpi label="On hold" icon="pause_circle" [value]="d.kpis.onHold" note="Critical exceptions open" />
        <gx-kpi label="Verified" icon="verified" [value]="d.kpis.verified" note="Passed every check, approved books included" />
        <gx-kpi label="Ready for AI evaluation" icon="smart_toy" [value]="d.kpis.readyForAi" [note]="d.kpis.approved + ' approved, waiting for marking scheme'" />
      </section>
      <section class="kpis" aria-label="Pages">
        <gx-kpi label="Pages received" icon="layers" [value]="d.kpis.pagesReceived" note="Every scanned page, cover included" />
        <gx-kpi label="Written pages" icon="edit_note" [value]="d.kpis.pagesWritten" />
        <gx-kpi label="Blank pages" icon="check_box_outline_blank" [value]="d.kpis.pagesBlank" note="Recorded as blank, not missing" />
        <gx-kpi label="Pages not yet accounted for" icon="help" [value]="d.kpis.pagesUnaccounted" note="Unreadable, damaged, duplicate or uncertain" />
      </section>

      <div class="columns">
        <section class="gx-card">
          <div class="gx-card-head"><h2>Answer books by status</h2><a mat-button routerLink="/scanning/answer-books">All answer books</a></div>
          @if (d.byStatus.length) {
            <ul class="bars">
              @for (s of d.byStatus; track s.status) {
                <li>
                  <a [routerLink]="['/scanning/answer-books']" [queryParams]="{ status: s.status, examinationId: query()['examinationId'] }"><gx-book-status [status]="s.status" /></a>
                  <span class="bar" aria-hidden="true"><span [style.width.%]="share(s.count)"></span></span>
                  <strong>{{ s.count }}</strong>
                </li>
              }
            </ul>
          } @else { <gx-state icon="menu_book" heading="No answer books yet" message="Create a batch and upload scans to start." /> }
        </section>

        <section class="gx-card">
          <div class="gx-card-head"><h2>Recent scanning activity</h2><a *gxCan="P.auditLogsView" mat-button routerLink="/audit-logs">Audit log</a></div>
          @if (d.recentActivity.length) {
            <ul class="activity">
              @for (a of d.recentActivity; track a.id) {
                <li><div>{{ a.description }}</div>
                  <div class="gx-muted gx-small">{{ label(a.action) }} · {{ a.actor ?? 'GradeX' }} · <time [attr.datetime]="a.occurredAt">{{ a.occurredAt | date: 'd MMM y, h:mm a' }}</time></div></li>
              }
            </ul>
          } @else { <gx-state icon="history" heading="No scanning activity yet" /> }
        </section>
      </div>
    } @else { <div class="gx-card"><gx-state icon="hourglass_empty" heading="Loading…" /></div> }
  `,
  styles: `
    .filters { margin-bottom: 16px; }
    .kpis { display: grid; grid-template-columns: repeat(auto-fit, minmax(200px, 1fr)); gap: 14px; margin-bottom: 16px; }
    .columns { display: grid; grid-template-columns: minmax(0, 1fr) minmax(0, 1fr); gap: 16px; }
    @media (max-width: 960px) { .columns { grid-template-columns: 1fr; } }
    .bars, .activity { list-style: none; margin: 0; padding: 0; }
    .bars li { display: grid; grid-template-columns: 220px 1fr 48px; align-items: center; gap: 12px; padding: 9px 20px; border-top: 1px solid var(--gx-line); }
    .bars a { text-decoration: none; }
    .bars strong { text-align: right; font-variant-numeric: tabular-nums; }
    .bar { height: 8px; border-radius: 4px; background: var(--gx-soft); overflow: hidden; }
    .bar span { display: block; height: 100%; background: var(--gx-accent); }
    .activity li { padding: 10px 20px; border-top: 1px solid var(--gx-line); overflow-wrap: anywhere; }
  `,
})
export class ScanningDashboardPage {
  private readonly api = inject(ScanningApi);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  protected readonly P = Permissions;
  protected readonly label = auditLabel;
  protected readonly statuses = BOOK_STATUSES;

  protected readonly query = toSignal(this.route.queryParams, { initialValue: {} as Record<string, string> });
  protected readonly filtered = computed(() => Object.values(this.query()).some(Boolean));
  protected readonly options = rxResource({ stream: () => this.api.options().pipe(catchError(() => of([]))) });
  protected readonly data = rxResource({ params: () => this.query(), stream: ({ params }) => this.api.dashboard(params) });
  protected readonly errorText = computed(() => this.data.error() ? ApiError.from(this.data.error()).message : null);
  private readonly total = computed(() => ((this.data.hasValue() ? this.data.value().byStatus : undefined) ?? []).reduce((sum, s) => sum + s.count, 0));

  protected share(count: number): number { return this.total() ? Math.max(2, (count / this.total()) * 100) : 0; }

  protected filter(patch: Record<string, string>): void {
    void this.router.navigate([], { relativeTo: this.route, queryParams: Object.fromEntries(Object.entries(patch).map(([k, v]) => [k, v || null])), queryParamsHandling: 'merge', replaceUrl: true });
  }
  protected clear(): void { void this.router.navigate([], { relativeTo: this.route, queryParams: {}, replaceUrl: true }); }
}
