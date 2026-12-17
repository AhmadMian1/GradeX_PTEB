import { Component, inject } from '@angular/core';
import { RouterOutlet } from '@angular/router';
import { IdleService } from './core/auth/idle.service';

@Component({ selector: 'gx-root', imports: [RouterOutlet], template: '<router-outlet />' })
export class App {
  // Created here so idle tracking runs for the lifetime of the app.
  protected readonly idle = inject(IdleService);
}
