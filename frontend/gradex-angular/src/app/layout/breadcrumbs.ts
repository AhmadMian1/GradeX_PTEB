import { Component, Injectable, computed, inject, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { MatIcon } from '@angular/material/icon';
import { ActivatedRouteSnapshot, NavigationEnd, Router, RouterLink } from '@angular/router';
import { filter, map, startWith } from 'rxjs';

/** Lets a detail page replace its generic label with the record's name. */
@Injectable({ providedIn: 'root' })
export class BreadcrumbService {
  readonly current = signal<string | null>(null);
}

@Component({
  selector: 'gx-breadcrumbs',
  imports: [RouterLink, MatIcon],
  template: `
    <nav aria-label="Breadcrumb"><ol>
      @for (crumb of crumbs(); track crumb.url; let last = $last) {
        <li>
          @if (last) { <span aria-current="page">{{ crumb.label }}</span> }
          @else { <a [routerLink]="crumb.url">{{ crumb.label }}</a><mat-icon aria-hidden="true">chevron_right</mat-icon> }
        </li>
      }
    </ol></nav>
  `,
  styles: `
    ol { display: flex; list-style: none; margin: 0; padding: 0; font-size: 14px; }
    li { display: flex; align-items: center; min-width: 0; white-space: nowrap; }
    li:last-child span { overflow: hidden; text-overflow: ellipsis; font-weight: 600; }
    a { color: var(--gx-muted); text-decoration: none; }
    a:hover { color: var(--gx-primary); text-decoration: underline; }
    mat-icon { font-size: 18px; width: 18px; height: 18px; color: var(--gx-muted); margin: 0 4px; }
  `,
})
export class Breadcrumbs {
  private readonly router = inject(Router);
  private readonly service = inject(BreadcrumbService);
  private readonly path = toSignal(this.router.events.pipe(
    filter(e => e instanceof NavigationEnd), startWith(null), map(() => this.read())), { requireSync: true });

  protected readonly crumbs = computed(() => {
    const path = this.path();
    const name = this.service.current();
    return name && path.length > 1 ? [...path.slice(0, -1), { ...path[path.length - 1], label: name }] : path;
  });

  private read(): { label: string; url: string }[] {
    const crumbs: { label: string; url: string }[] = [];
    let url = '';
    for (let route: ActivatedRouteSnapshot | null = this.router.routerState.snapshot.root; route; route = route.firstChild) {
      if (route.url.length) url += '/' + route.url.map(s => s.path).join('/');
      const label: unknown = route.routeConfig?.data?.['breadcrumb'];
      if (typeof label === 'string') crumbs.push({ label, url });
    }
    return crumbs;
  }
}
