import { DecimalPipe } from '@angular/common';
import { Component, input } from '@angular/core';
import { MatIcon } from '@angular/material/icon';

/** A null value is shown as "not available yet", never as zero. The dashboard leaves out figures the user may not see. */
@Component({
  selector: 'gx-kpi',
  imports: [DecimalPipe, MatIcon],
  template: `
    <div class="label"><span>{{ label() }}</span><mat-icon aria-hidden="true">{{ icon() }}</mat-icon></div>
    @if (value() !== null) { <strong>{{ value() | number }}</strong><small>{{ note() }}</small> }
    @else { <strong class="none" aria-hidden="true">–</strong><small>Not available yet</small> }
  `,
  styles: `
    :host { display: grid; gap: 4px; padding: 16px 18px; background: var(--gx-white); border: 1px solid var(--gx-line); border-radius: var(--gx-radius); grid-template-rows: 1fr auto auto; }
    .label { display: flex; justify-content: space-between; gap: 8px; font-size: 14px; color: var(--gx-muted); }
    mat-icon { color: var(--gx-accent); flex: none; }
    strong { font-size: 30px; line-height: 1.15; font-weight: 650; font-variant-numeric: tabular-nums; }
    .none { color: var(--gx-muted); }
    small { color: var(--gx-muted); font-size: 12.5px; min-height: 1.5em; }
  `,
})
export class KpiCard {
  readonly label = input.required<string>();
  readonly icon = input.required<string>();
  readonly value = input.required<number | null>();
  readonly note = input('');
}
