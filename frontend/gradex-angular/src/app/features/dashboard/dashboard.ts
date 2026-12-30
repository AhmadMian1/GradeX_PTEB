import { DecimalPipe } from '@angular/common';
import { Component, computed, inject } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { MatButton } from '@angular/material/button';
import { MatIcon } from '@angular/material/icon';
import { RouterLink } from '@angular/router';
import { DashboardApi } from '../../core/api/api.services';
import { Permissions } from '../../core/auth/permissions';
import { ApiError } from '../../core/http/api-error';
import { ActivityList } from '../../shared/audit-activity';
import { Can } from '../../shared/can.directive';
import { PageHeader } from '../../shared/page-header';
import { StateMessage } from '../../shared/state-message';
import { KpiCard } from './kpi-card';
import { WorkflowSteps } from './workflow-steps';

@Component({
  selector: 'gx-dashboard',
  imports: [PageHeader, KpiCard, WorkflowSteps, StateMessage, ActivityList, MatButton, MatIcon, RouterLink, Can, DecimalPipe],
  templateUrl: './dashboard.html',
  styles: `
    .steps { display: block; margin-bottom: 20px; }
    .operations { margin-bottom: 20px; }
    .operation { display: flex; align-items: center; gap: 16px; padding: 4px 20px 18px; flex-wrap: wrap; }
    .operation h3 { margin: 0 0 4px; font-size: 16px; }
    .operation p { margin: 0 0 6px; }
    .op-icon { font-size: 36px; width: 36px; height: 36px; color: var(--gx-accent); }
    .grow { flex: 1; min-width: 240px; }
    .figures { font-variant-numeric: tabular-nums; }
    .kpis { display: grid; grid-template-columns: repeat(auto-fit, minmax(190px, 1fr)); gap: 14px; margin-bottom: 20px; }
    .columns { display: grid; grid-template-columns: minmax(0, 3fr) minmax(0, 2fr); gap: 20px; align-items: start; }
    .head { display: flex; justify-content: space-between; align-items: center; padding: 12px 20px; min-height: 60px; }
    table { width: 100%; border-collapse: collapse; }
    th, td { padding: 10px 20px; border-top: 1px solid var(--gx-line); text-align: left; font-weight: 400; }
    td { text-align: right; font-variant-numeric: tabular-nums; font-weight: 600; }
    .attention { color: var(--gx-amber-text); }
    @media (max-width: 960px) { .columns { grid-template-columns: 1fr; } }
  `,
})
export class DashboardPage {
  private readonly api = inject(DashboardApi);
  protected readonly P = Permissions;
  protected readonly data = rxResource({ stream: () => this.api.get() });
  protected readonly errorText = computed(() => this.data.error() ? ApiError.from(this.data.error()).message : null);
}
