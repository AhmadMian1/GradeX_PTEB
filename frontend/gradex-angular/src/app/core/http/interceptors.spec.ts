import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { Session } from '../api/models';
import { AuthService } from '../auth/auth.service';
import { authGuard, permissionGuard } from '../auth/guards';
import { Permissions } from '../auth/permissions';
import { authInterceptor, errorInterceptor } from './interceptors';

const session = (accessToken: string, user: Partial<Session['user']> = {}): Session => ({
  accessToken, accessTokenExpiresAt: new Date(Date.now() + 600_000).toISOString(), idleTimeoutMinutes: 30,
  user: { id: 1, username: 'u', fullName: 'U', roles: [], permissions: [Permissions.usersView], mustChangePassword: false, ...user },
});

describe('authentication', () => {
  let http: HttpClient, server: HttpTestingController, auth: AuthService, navigate: ReturnType<typeof vi.spyOn>;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideRouter([]), provideHttpClient(withInterceptors([errorInterceptor, authInterceptor])), provideHttpClientTesting()],
    });
    http = TestBed.inject(HttpClient);
    server = TestBed.inject(HttpTestingController);
    auth = TestBed.inject(AuthService);
    navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);
  });
  afterEach(() => server.verify());

  const reject = (url: string) => server.expectOne(url).flush(null, { status: 401, statusText: 'Unauthorized' });

  it('refreshes once for parallel 401s, then repeats each request with the new token', () => {
    auth.openSession(session('old'));
    const results: unknown[] = [];
    http.get('/api/a').subscribe(r => results.push(r));
    http.get('/api/b').subscribe(r => results.push(r));
    reject('/api/a');
    reject('/api/b');
    server.expectOne('/api/auth/refresh').flush(session('new'));
    for (const url of ['/api/a', '/api/b']) {
      const retry = server.expectOne(url);
      expect(retry.request.headers.get('Authorization')).toBe('Bearer new');
      retry.flush('ok');
    }
    expect(results).toEqual(['ok', 'ok']);
  });

  it('ends the session when the refresh is refused', () => {
    auth.openSession(session('old'));
    http.get('/api/a').subscribe({ error: () => undefined });
    reject('/api/a');
    reject('/api/auth/refresh');
    expect(auth.user()).toBeNull();
    expect(navigate).toHaveBeenCalledWith(['/login'], expect.objectContaining({ queryParams: expect.objectContaining({ reason: 'expired' }) }));
  });

  it('keeps the session when the refresh fails for a network reason', () => {
    auth.openSession(session('old'));
    http.get('/api/a').subscribe({ error: () => undefined });
    reject('/api/a');
    server.expectOne('/api/auth/refresh').error(new ProgressEvent('error'));
    expect(auth.user()).not.toBeNull();
  });

  it('guards routes by sign-in, temporary password and permission', () => {
    const run = (guard: typeof authGuard) => String(TestBed.runInInjectionContext(() => guard({} as never, { url: '/users' } as never)));
    expect(run(authGuard)).toBe('/login?returnUrl=%2Fusers');
    auth.openSession(session('t', { mustChangePassword: true }));
    expect(run(authGuard)).toBe('/change-password');
    auth.openSession(session('t'));
    expect(run(authGuard)).toBe('true');
    expect(run(permissionGuard(Permissions.usersView))).toBe('true');
    expect(run(permissionGuard(Permissions.auditLogsView))).toBe('/forbidden');
  });
});
