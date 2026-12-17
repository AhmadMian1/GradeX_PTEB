import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { AuthService } from './auth.service';
import { Permission } from './permissions';

/** Signed in, and not still holding a temporary password. */
export const authGuard: CanActivateFn = (_route, state) => {
  const auth = inject(AuthService);
  const router = inject(Router);
  if (!auth.user()) return router.createUrlTree(['/login'], { queryParams: state.url === '/' ? {} : { returnUrl: state.url } });
  return auth.user()!.mustChangePassword ? router.parseUrl('/change-password') : true;
};

/** The forced password change page, only for those who need it. */
export const temporaryPasswordGuard: CanActivateFn = () => {
  const auth = inject(AuthService);
  if (auth.user()?.mustChangePassword) return true;
  return inject(Router).parseUrl(auth.user() ? auth.homeUrl() : '/login');
};

export const guestGuard: CanActivateFn = () => {
  const auth = inject(AuthService);
  return auth.user() ? inject(Router).parseUrl(auth.homeUrl()) : true;
};

/** The MFA pages need a password step that has just succeeded. */
export const mfaGuard = (step: 'verify' | 'enroll'): CanActivateFn => () =>
  inject(AuthService).challenge()?.nextStep === step || inject(Router).parseUrl('/login');

export const permissionGuard = (...anyOf: Permission[]): CanActivateFn => () =>
  inject(AuthService).can(...anyOf) || inject(Router).parseUrl('/forbidden');

export const homeRedirect: CanActivateFn = () => inject(Router).parseUrl(inject(AuthService).homeUrl());
