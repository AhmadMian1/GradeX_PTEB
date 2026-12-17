import { BreakpointObserver } from '@angular/cdk/layout';
import { Component, computed, inject, viewChild } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatIcon } from '@angular/material/icon';
import { MatMenuModule } from '@angular/material/menu';
import { MatProgressBar } from '@angular/material/progress-bar';
import { MatSidenav, MatSidenavModule } from '@angular/material/sidenav';
import { RouterLink, RouterOutlet } from '@angular/router';
import { map } from 'rxjs';
import { AuthService } from '../core/auth/auth.service';
import { LoadingService } from '../core/ui/loading.service';
import { Breadcrumbs } from './breadcrumbs';
import { Sidebar } from './sidebar';

@Component({
  selector: 'gx-main-layout',
  imports: [RouterOutlet, RouterLink, MatSidenavModule, MatButtonModule, MatIcon, MatMenuModule, MatProgressBar, Sidebar, Breadcrumbs],
  template: `
    <a class="skip" href="#content" (click)="$event.preventDefault(); content.focus()">Skip to content</a>
    <mat-sidenav-container>
      <mat-sidenav #nav [mode]="narrow() ? 'over' : 'side'" [opened]="!narrow()">
        <gx-sidebar (navigated)="closeOnNarrow()" />
      </mat-sidenav>
      <mat-sidenav-content>
        <header>
          <button mat-icon-button type="button" (click)="nav.toggle()" aria-label="Toggle navigation"><mat-icon>menu</mat-icon></button>
          <gx-breadcrumbs />
          <button class="user" type="button" [matMenuTriggerFor]="menu" aria-label="Account menu">
            <span class="avatar" aria-hidden="true">{{ initials() }}</span>
            <span class="who"><strong>{{ auth.user()?.fullName }}</strong><small>{{ auth.user()?.roles?.join(', ') || 'No role' }}</small></span>
            <mat-icon>expand_more</mat-icon>
          </button>
          <mat-menu #menu="matMenu" xPosition="before">
            <a mat-menu-item routerLink="/account"><mat-icon>manage_accounts</mat-icon>My account</a>
            <button mat-menu-item type="button" (click)="auth.logout()"><mat-icon>logout</mat-icon>Sign out</button>
          </mat-menu>
        </header>
        <div class="progress">@if (loading.isLoading()) { <mat-progress-bar mode="indeterminate" aria-label="Loading" /> }</div>
        <main #content tabindex="-1"><router-outlet /></main>
      </mat-sidenav-content>
    </mat-sidenav-container>
  `,
  styles: `
    mat-sidenav-container { min-height: 100vh; background: var(--gx-bg); color: var(--gx-text); }
    mat-sidenav { width: 256px; background: var(--gx-brand); border: 0; border-radius: 0; position: fixed; }
    header { position: sticky; top: 0; z-index: 5; display: flex; align-items: center; gap: 8px; height: 60px; padding: 0 20px 0 12px; background: #fff; border-bottom: 1px solid var(--gx-line); }
    gx-breadcrumbs { flex: 1; min-width: 0; }
    .user { display: flex; align-items: center; gap: 10px; border: 0; background: none; font: inherit; color: inherit; cursor: pointer; padding: 6px 8px; border-radius: 8px; text-align: left; }
    .user:hover { background: var(--gx-bg); }
    .avatar { display: grid; place-items: center; width: 34px; height: 34px; border-radius: 50%; background: var(--gx-primary); color: #fff; font-size: 13px; font-weight: 650; }
    .who { display: grid; line-height: 1.25; font-size: 14px; max-width: 220px; }
    .who > * { overflow: hidden; text-overflow: ellipsis; white-space: nowrap; }
    .who small { color: var(--gx-muted); font-size: 12px; }
    .progress { height: 4px; position: sticky; top: 60px; z-index: 5; }
    main { padding: 20px 28px 40px; max-width: 1320px; margin: 0 auto; outline: none; }
    .skip { position: fixed; left: 8px; top: -60px; z-index: 10; background: #fff; padding: 10px 14px; border-radius: 6px; }
    .skip:focus { top: 8px; }
    @media (max-width: 700px) { .who { display: none; } main { padding: 16px 14px 32px; } header { padding-right: 8px; } }
  `,
})
export class MainLayout {
  protected readonly auth = inject(AuthService);
  protected readonly loading = inject(LoadingService);
  private readonly nav = viewChild.required<MatSidenav>('nav');
  protected readonly narrow = toSignal(inject(BreakpointObserver).observe('(max-width: 1000px)').pipe(map(r => r.matches)), { initialValue: false });
  protected readonly initials = computed(() =>
    (this.auth.user()?.fullName ?? '').split(/\s+/).filter(Boolean).slice(0, 2).map(w => w[0].toUpperCase()).join(''));

  protected closeOnNarrow(): void {
    if (this.narrow()) void this.nav().close();
  }
}
