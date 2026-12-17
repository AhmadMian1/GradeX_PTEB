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
    :host(.good) { background: #def2e8; color: #0f5c43; }
    :host(.warn) { background: #fef3df; color: #92400e; }
    :host(.bad) { background: #fdecec; color: #991b1b; }
    :host(.info) { background: #eaf0fd; color: #1e3a8a; }
    :host(.neutral) { background: #eef1f6; color: #475569; }
  `,
})
export class StatusChip {
  readonly tone = input<Tone>('neutral');
}
