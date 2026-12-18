import { Component, input, output } from '@angular/core';
import { MatButton } from '@angular/material/button';
import { MatIcon } from '@angular/material/icon';

/** Empty, error and no-result states. */
@Component({
  selector: 'gx-state',
  imports: [MatIcon, MatButton],
  template: `
    <mat-icon aria-hidden="true">{{ icon() }}</mat-icon>
    <p [attr.role]="retryable() ? 'alert' : null"><strong>{{ heading() }}</strong>@if (message()) { <br>{{ message() }} }</p>
    @if (retryable()) { <button mat-stroked-button type="button" (click)="retry.emit()">Try again</button> }
    <ng-content />
  `,
  styles: `:host { display: grid; justify-items: center; gap: 10px; text-align: center; padding: 44px 20px; color: var(--gx-muted); } strong { color: var(--gx-text); } mat-icon { font-size: 34px; width: 34px; height: 34px; color: var(--gx-muted); }`,
})
export class StateMessage {
  readonly icon = input('inbox');
  readonly heading = input.required<string>();
  readonly message = input<string | null>();
  readonly retryable = input(false);
  readonly retry = output<void>();
}
