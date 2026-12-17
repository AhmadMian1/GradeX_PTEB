import { DatePipe } from '@angular/common';
import { Component, Pipe, PipeTransform, input } from '@angular/core';
import { AuditLog } from '../core/api/models';
import { StatusChip } from './status-chip';

export const DATE_TIME = 'd MMM y, h:mm a';

/** "Auth.LoginFailed" becomes "Login failed"; "User.Created" becomes "User created". */
export function auditLabel(action: string): string {
  const [area, name] = action.split('.');
  const words = (area === 'Auth' ? name : area + name).replace(/([a-z])([A-Z])/g, '$1 $2').toLowerCase().replace('mfa', 'MFA');
  return words[0].toUpperCase() + words.slice(1);
}

@Pipe({ name: 'auditLabel' })
export class AuditLabelPipe implements PipeTransform {
  transform(action: string): string { return auditLabel(action); }
}

/** Compact list of audit entries. */
@Component({
  selector: 'gx-activity-list',
  imports: [DatePipe, StatusChip],
  template: `
    <ul>
      @for (entry of entries(); track entry.id) {
        <li>
          <div><span class="what">{{ entry.description }}</span> @if (!entry.succeeded) { <gx-status tone="bad">Failed</gx-status> }</div>
          <div class="gx-muted gx-small">{{ entry.actorName ?? 'System' }} · <time [attr.datetime]="entry.occurredAt">{{ entry.occurredAt | date: dateTime }}</time></div>
        </li>
      }
    </ul>
  `,
  styles: `ul { list-style: none; margin: 0; padding: 0; } li { padding: 11px 20px; border-top: 1px solid var(--gx-line); } .what { margin-right: 6px; overflow-wrap: anywhere; }`,
})
export class ActivityList {
  readonly entries = input.required<AuditLog[]>();
  protected readonly dateTime = DATE_TIME;
}
