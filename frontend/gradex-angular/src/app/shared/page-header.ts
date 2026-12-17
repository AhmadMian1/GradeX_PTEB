import { Component, input } from '@angular/core';

/** Page title with an optional description. Project action buttons as content. */
@Component({
  selector: 'gx-page-header',
  template: `<div><h1>{{ heading() }}</h1>@if (description()) { <p class="gx-muted">{{ description() }}</p> }</div><div class="gx-row"><ng-content /></div>`,
  styles: `:host { display: flex; justify-content: space-between; align-items: flex-start; gap: 16px; flex-wrap: wrap; margin-bottom: 20px; } p { margin-top: 4px; max-width: 65ch; }`,
})
export class PageHeader {
  readonly heading = input.required<string>();
  readonly description = input<string>();
}
