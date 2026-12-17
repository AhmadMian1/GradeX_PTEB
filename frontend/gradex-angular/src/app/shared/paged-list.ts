import { Signal, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed, toObservable, toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Router } from '@angular/router';
import { Observable, catchError, of, switchMap, tap } from 'rxjs';
import { PagedResult } from '../core/api/models';
import { ApiError } from '../core/http/api-error';

export type ListQuery = Record<string, string | undefined>;

/**
 * State of a server-paged list. Filters, sorting and paging live in the URL, so Back, reload and
 * shared links all return to the same view.
 */
export class PagedList<T> {
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  private readonly result = signal<PagedResult<T> | null>(null);
  private readonly reloads = signal(0);
  private readonly params = toSignal(this.route.queryParams, { initialValue: {} as ListQuery });

  readonly query: Signal<ListQuery>;
  readonly loading = signal(true);
  readonly error = signal<string | null>(null);
  readonly items = computed(() => this.result()?.items ?? []);
  readonly total = computed(() => this.result()?.totalCount ?? 0);
  readonly page = computed(() => Math.max(1, Number(this.query()['page']) || 1));
  readonly pageSize = computed(() => Number(this.query()['pageSize']) || this.defaultPageSize);
  readonly filtered = computed(() => Object.entries(this.params())
    .some(([key, value]) => value && !['page', 'pageSize', 'sortBy', 'descending'].includes(key)));

  constructor(fetch: (query: ListQuery & { page: string; pageSize: string }) => Observable<PagedResult<T>>,
    defaults: ListQuery = {}, private readonly defaultPageSize = 10) {
    this.query = computed(() => ({ ...defaults, ...this.params() }));
    const request = computed(() => {
      this.reloads();
      return { ...this.query(), page: String(this.page()), pageSize: String(this.pageSize()) };
    });
    toObservable(request).pipe(
      tap(() => { this.loading.set(true); this.error.set(null); }),
      switchMap(query => fetch(query).pipe(catchError((e: unknown) => { this.error.set(ApiError.from(e).message); return of(null); }))),
      takeUntilDestroyed(),
    ).subscribe(result => {
      this.loading.set(false);
      if (!result) return;
      this.result.set(result);
      // The last row of the last page may have gone; step back rather than show an empty page.
      const lastPage = Math.max(1, Math.ceil(result.totalCount / result.pageSize));
      if (result.page > lastPage) this.update({ page: String(lastPage) });
    });
  }

  /** Null or empty removes a filter. Anything except paging returns to page 1. */
  update(patch: Record<string, string | null>): void {
    const queryParams: Record<string, string | null> = 'page' in patch ? {} : { page: null };
    for (const [key, value] of Object.entries(patch)) queryParams[key] = value || null;
    void this.router.navigate([], { relativeTo: this.route, queryParams, queryParamsHandling: 'merge', replaceUrl: true });
  }

  clear(): void {
    void this.router.navigate([], { relativeTo: this.route, queryParams: {}, replaceUrl: true });
  }

  reload(): void { this.reloads.update(n => n + 1); }
}
