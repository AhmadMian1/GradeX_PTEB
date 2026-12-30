import { HttpClient, HttpContext } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
import { MatDialog } from '@angular/material/dialog';
import { Router } from '@angular/router';
import { Observable, catchError, finalize, firstValueFrom, map, of, shareReplay, tap } from 'rxjs';
import { LoginResult, MfaEnrollment, MyAccount, Session, SignedInUser } from '../api/models';
import { ANONYMOUS, HANDLES_OWN_ERRORS } from '../http/api-error';
import { Permission, Permissions } from './permissions';

export type SignOutReason = 'signedOut' | 'expired' | 'idle';

/** Only remembers that a session might exist, to avoid a pointless refresh call. Not a credential. */
const SESSION_HINT = 'gradex.session';

/**
 * The access token is held in memory only and the refresh token in an HttpOnly cookie,
 * so injected script can read neither from storage.
 */
@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly http = inject(HttpClient);
  private readonly router = inject(Router);
  private readonly dialogs = inject(MatDialog);
  private readonly session = signal<Session | null>(null);
  private readonly otherTabs = new BroadcastChannel('gradex-auth');
  private refreshing: Observable<Session> | null = null;

  readonly user = computed<SignedInUser | null>(() => this.session()?.user ?? null);
  readonly accessToken = computed(() => this.session()?.accessToken ?? null);
  readonly accessTokenExpiresAt = computed(() => Date.parse(this.session()?.accessTokenExpiresAt ?? ''));
  readonly idleTimeoutMinutes = computed(() => this.session()?.idleTimeoutMinutes ?? 30);
  /** Set between the password step and the MFA step. Lost on reload, which safely restarts sign-in. */
  readonly challenge = signal<(LoginResult & { returnUrl: string | null }) | null>(null);

  private readonly anonymous = { context: new HttpContext().set(ANONYMOUS, true).set(HANDLES_OWN_ERRORS, true) };
  private readonly local = { context: new HttpContext().set(HANDLES_OWN_ERRORS, true) };

  constructor() {
    this.otherTabs.onmessage = () => { if (this.session()) this.sessionEnded('signedOut', false); };
  }

  can(...anyOf: Permission[]): boolean {
    const held = this.user()?.permissions ?? [];
    return anyOf.some(p => held.includes(p));
  }

  homeUrl(): string {
    if (this.user()?.mustChangePassword) return '/change-password';
    // The three-step checking flow is the Exam Admin's main screen (user decision, 2026-12-30); approvers start on the dashboard.
    if (this.can(Permissions.checkingUpload) && !this.can(Permissions.evaluationsApprove)) return '/checking/new';
    return this.can(Permissions.dashboardView) ? '/dashboard' : '/account';
  }

  /** Runs once at startup so a page reload keeps the user signed in. */
  restore(): Promise<unknown> {
    if (!localStorage.getItem(SESSION_HINT)) return Promise.resolve();
    return firstValueFrom(this.refresh().pipe(catchError(() => of(null))));
  }

  login(username: string, password: string, returnUrl: string | null): Observable<LoginResult> {
    return this.http.post<LoginResult>('/api/auth/login', { username, password }, this.anonymous)
      .pipe(tap(result => this.challenge.set({ ...result, returnUrl })));
  }

  startEnrollment(): Observable<MfaEnrollment> {
    return this.http.post<MfaEnrollment>('/api/auth/mfa/enroll', { mfaToken: this.challenge()?.mfaToken }, this.anonymous);
  }

  /** The session is returned, not opened, so the recovery codes stay on screen until the user has saved them. */
  confirmEnrollment(code: string): Observable<{ session: Session; recoveryCodes: string[] }> {
    return this.http.post<{ session: Session; recoveryCodes: string[] }>(
      '/api/auth/mfa/enroll/confirm', { mfaToken: this.challenge()?.mfaToken, code }, this.anonymous);
  }

  verifyMfa(code: string): Observable<Session> {
    return this.http.post<Session>('/api/auth/mfa/verify', { mfaToken: this.challenge()?.mfaToken, code }, this.anonymous);
  }

  useRecoveryCode(recoveryCode: string): Observable<Session> {
    return this.http.post<Session>('/api/auth/mfa/recovery', { mfaToken: this.challenge()?.mfaToken, recoveryCode }, this.anonymous);
  }

  openSession(session: Session): void {
    const returnUrl = this.challenge()?.returnUrl;
    this.accept(session);
    this.challenge.set(null);
    void this.router.navigateByUrl(session.user.mustChangePassword || !returnUrl ? this.homeUrl() : returnUrl);
  }

  /** Concurrent callers share one request. */
  refresh(): Observable<Session> {
    return this.refreshing ??= this.http.post<Session>('/api/auth/refresh', {}, this.anonymous).pipe(
      tap({ next: session => this.accept(session), error: e => { if (e.status === 401) localStorage.removeItem(SESSION_HINT); } }),
      finalize(() => (this.refreshing = null)),
      shareReplay(1),
    );
  }

  logout(reason: SignOutReason = 'signedOut'): void {
    this.http.post('/api/auth/logout', {}, this.anonymous).pipe(catchError(() => of(null))).subscribe();
    this.sessionEnded(reason);
  }

  /** Clears local state after the server ended, or was told to end, the session. */
  sessionEnded(reason: SignOutReason, tellOtherTabs = true): void {
    if (!this.session()) return;
    const returnUrl = reason === 'signedOut' ? null : this.router.url;
    this.session.set(null);
    localStorage.removeItem(SESSION_HINT);
    this.dialogs.closeAll();
    if (tellOtherTabs) this.otherTabs.postMessage('ended');
    void this.router.navigate(['/login'], { queryParams: { reason, returnUrl } });
  }

  forgotPassword(usernameOrEmail: string): Observable<unknown> {
    return this.http.post('/api/auth/forgot-password', { usernameOrEmail }, this.anonymous);
  }

  resetPassword(token: string, newPassword: string): Observable<unknown> {
    return this.http.post('/api/auth/reset-password', { token, newPassword }, this.anonymous);
  }

  myAccount(): Observable<MyAccount> {
    return this.http.get<MyAccount>('/api/auth/me');
  }

  changePassword(currentPassword: string, newPassword: string): Observable<unknown> {
    return this.http.post('/api/auth/change-password', { currentPassword, newPassword }, this.local);
  }

  regenerateRecoveryCodes(code: string): Observable<string[]> {
    return this.http.post<{ recoveryCodes: string[] }>('/api/auth/mfa/recovery-codes', { code }, this.local).pipe(map(r => r.recoveryCodes));
  }

  private accept(session: Session): void {
    this.session.set(session);
    localStorage.setItem(SESSION_HINT, '1');
  }
}
