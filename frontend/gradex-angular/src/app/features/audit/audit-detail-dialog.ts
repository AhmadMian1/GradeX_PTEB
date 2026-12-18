import { DatePipe } from '@angular/common';
import { Component, inject } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MAT_DIALOG_DATA, MatDialogModule } from '@angular/material/dialog';
import { AuditLog } from '../../core/api/models';
import { AuditLabelPipe } from '../../shared/audit-activity';

@Component({
  selector: 'gx-audit-detail-dialog', imports: [MatDialogModule, MatButtonModule, DatePipe, AuditLabelPipe],
  template: `
    <h2 mat-dialog-title>{{ entry.action | auditLabel }}</h2>
    <mat-dialog-content class="gx-stack">
      <p>{{ entry.description }}</p>
      <dl class="gx-facts">
        <div><dt>When</dt><dd>{{ entry.occurredAt | date: 'd MMM y, h:mm:ss a' }}</dd></div>
        <div><dt>Result</dt><dd>{{ entry.succeeded ? 'Succeeded' : 'Failed' }}</dd></div>
        <div><dt>Done by</dt><dd>{{ entry.actorName ?? 'System' }}</dd></div>
        <div><dt>Affected record</dt><dd>{{ entry.targetName ?? (entry.entityType ? entry.entityType + ' ' + entry.entityId : 'None') }}</dd></div>
        <div><dt>IP address</dt><dd>{{ entry.ipAddress ?? 'Unknown' }}</dd></div>
        <div><dt>Browser</dt><dd class="gx-small">{{ entry.userAgent ?? 'Unknown' }}</dd></div>
      </dl>
      @if (details) { <div><h3>Recorded values</h3><pre class="gx-code">{{ details }}</pre></div> }
    </mat-dialog-content>
    <mat-dialog-actions align="end"><button mat-flat-button mat-dialog-close type="button">Close</button></mat-dialog-actions>
  `,
  styles: `h3 { font-size: 14px; margin-bottom: 8px; } pre { margin: 0; padding: 12px 14px; background: var(--gx-soft); border-radius: var(--gx-radius); overflow: auto; max-height: 280px; font-size: 13px; }`,
})
export class AuditDetailDialog {
  protected readonly entry = inject<AuditLog>(MAT_DIALOG_DATA);
  protected readonly details = this.entry.details ? JSON.stringify(JSON.parse(this.entry.details), null, 2) : null;
}
