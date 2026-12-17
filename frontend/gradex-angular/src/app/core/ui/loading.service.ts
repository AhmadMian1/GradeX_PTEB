import { Injectable, computed, signal } from '@angular/core';

/** Counts requests in flight; the layouts show a progress bar while there are any. */
@Injectable({ providedIn: 'root' })
export class LoadingService {
  private readonly active = signal(0);
  readonly isLoading = computed(() => this.active() > 0);
  start(): void { this.active.update(n => n + 1); }
  stop(): void { this.active.update(n => n - 1); }
}
