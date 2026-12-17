import { Component, input } from '@angular/core';
import { StatusChip } from '../../shared/status-chip';

@Component({
  selector: 'gx-user-status', imports: [StatusChip],
  template: `
    @if (!user().isActive) { <gx-status tone="neutral">Inactive</gx-status> }
    @else if (user().isLocked) { <gx-status tone="warn">Locked</gx-status> }
    @else { <gx-status tone="good">Active</gx-status> }
  `,
})
export class UserStatus {
  readonly user = input.required<{ isActive: boolean; isLocked: boolean }>();
}
