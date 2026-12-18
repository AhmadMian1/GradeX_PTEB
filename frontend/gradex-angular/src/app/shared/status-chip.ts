import { Component, input } from '@angular/core';

export type Tone = 'good' | 'warn' | 'bad' | 'neutral' | 'info';

/** Text always carries the meaning; colour only reinforces it. */
@Component({
  selector: 'gx-status',
  template: `<ng-content />`,
  host: { '[class]': 'tone()' },
  styles: `
    :host { display: inline-flex; align-items: center; gap: 6px; padding: 2px 9px; border-radius: 5px; font-size: 13px; font-weight: 550; white-space: nowrap; }
    :host::before { content: ''; width: 7px; height: 7px; border-radius: 50%; background: currentColor; }
    :host(.good) { background: var(--gx-status-good-bg); color: var(--gx-status-good-text); }
    :host(.warn) { background: var(--gx-status-warn-bg); color: var(--gx-status-warn-text); }
    :host(.bad) { background: var(--gx-status-bad-bg); color: var(--gx-status-bad-text); }
    :host(.info) { background: var(--gx-status-info-bg); color: var(--gx-status-info-text); }
    :host(.neutral) { background: var(--gx-status-neutral-bg); color: var(--gx-status-neutral-text); }
  `,
})
export class StatusChip {
  readonly tone = input<Tone>('neutral');
}
