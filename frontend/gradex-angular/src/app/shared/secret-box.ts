import { Component, inject, input } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIcon } from '@angular/material/icon';
import { NotificationService } from '../core/ui/notification.service';

/** Shows a one-time secret with a copy button, and a download button when a file name is given. */
@Component({
  selector: 'gx-secret-box',
  imports: [MatButtonModule, MatIcon],
  template: `
    <div class="lines gx-code" [class.many]="lines().length > 1">@for (line of lines(); track line) { <span>{{ line }}</span> }</div>
    <div class="gx-row">
      <button mat-stroked-button type="button" (click)="copy()"><mat-icon>content_copy</mat-icon>Copy</button>
      @if (fileName()) { <button mat-stroked-button type="button" (click)="download()"><mat-icon>download</mat-icon>Download</button> }
    </div>
  `,
  styles: `
    :host { display: grid; gap: 12px; }
    .lines { background: var(--gx-soft); border: 1px solid var(--gx-line); border-radius: var(--gx-radius); padding: 14px 16px; font-size: 16px; display: grid; gap: 6px 20px; user-select: all; overflow-wrap: anywhere; }
    .many { grid-template-columns: repeat(auto-fit, minmax(150px, 1fr)); font-size: 15px; }
  `,
})
export class SecretBox {
  private readonly notify = inject(NotificationService);
  readonly lines = input.required<string[]>();
  readonly fileName = input<string>();

  protected async copy(): Promise<void> {
    try {
      await navigator.clipboard.writeText(this.lines().join('\n'));
      this.notify.success('Copied to the clipboard.');
    } catch {
      this.notify.error('Copying was blocked by the browser. Select the text and copy it manually.');
    }
  }

  protected download(): void {
    const link = document.createElement('a');
    link.href = URL.createObjectURL(new Blob([this.lines().join('\r\n')], { type: 'text/plain' }));
    link.download = this.fileName()!;
    link.click();
    URL.revokeObjectURL(link.href);
  }
}
