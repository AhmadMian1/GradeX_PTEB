import { Injectable, effect, inject, untracked } from '@angular/core';
import { catchError, of } from 'rxjs';
import { AuthService } from './auth.service';

const LAST_ACTIVITY = 'gradex.lastActivity';

/**
 * Signs out after the idle limit, and renews the token while the user is working, so typing in a long form
 * does not count as idle. Activity is shared between tabs.
 */
@Injectable({ providedIn: 'root' })
export class IdleService {
  private readonly auth = inject(AuthService);
  private lastWrite = 0;

  constructor() {
    effect(onCleanup => {
      const signedIn = this.auth.user()?.id;
      if (!signedIn) return;
      untracked(() => this.record(true));
      const onActivity = () => this.record();
      const events = ['pointerdown', 'keydown', 'wheel', 'touchstart'];
      events.forEach(e => document.addEventListener(e, onActivity, { passive: true, capture: true }));
      const timer = setInterval(() => this.check(), 15_000);
      onCleanup(() => {
        clearInterval(timer);
        events.forEach(e => document.removeEventListener(e, onActivity, { capture: true }));
      });
    });
  }

  private record(force = false): void {
    const now = Date.now();
    if (!force && now - this.lastWrite < 5_000) return;
    this.lastWrite = now;
    localStorage.setItem(LAST_ACTIVITY, String(now));
  }

  private check(): void {
    const idleFor = Date.now() - Number(localStorage.getItem(LAST_ACTIVITY));
    if (idleFor >= this.auth.idleTimeoutMinutes() * 60_000) return this.auth.logout('idle');
    const expiresIn = this.auth.accessTokenExpiresAt() - Date.now();
    if (expiresIn < 60_000 && idleFor < 10 * 60_000) this.auth.refresh().pipe(catchError(() => of(null))).subscribe();
  }
}
