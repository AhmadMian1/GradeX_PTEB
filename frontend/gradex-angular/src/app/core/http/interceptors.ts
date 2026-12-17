import { HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { catchError, finalize, switchMap, throwError } from 'rxjs';
import { AuthService } from '../auth/auth.service';
import { LoadingService } from '../ui/loading.service';
import { NotificationService } from '../ui/notification.service';
import { ANONYMOUS, ApiError, HANDLES_OWN_ERRORS } from './api-error';

export const loadingInterceptor: HttpInterceptorFn = (request, next) => {
  const loading = inject(LoadingService);
  loading.start();
  return next(request).pipe(finalize(() => loading.stop()));
};

/** Every failure leaves here as an ApiError. */
export const errorInterceptor: HttpInterceptorFn = (request, next) => {
  const notify = inject(NotificationService);
  return next(request).pipe(catchError((cause: unknown) => {
    const error = ApiError.from(cause);
    if (error.status !== 401 && !request.context.get(HANDLES_OWN_ERRORS)) notify.error(error.message);
    return throwError(() => error);
  }));
};

/** Adds the access token; after a 401 it refreshes the session once and repeats the request. */
export const authInterceptor: HttpInterceptorFn = (request, next) => {
  if (!request.url.startsWith('/api/') || request.context.get(ANONYMOUS)) return next(request);
  const auth = inject(AuthService);
  const send = () => next(request.clone({ setHeaders: { Authorization: `Bearer ${auth.accessToken() ?? ''}` } }));

  return send().pipe(catchError((cause: unknown) => {
    if (ApiError.from(cause).status !== 401) return throwError(() => cause);
    return auth.refresh().pipe(
      catchError((refreshError: unknown) => {
        // Only a definite "no" ends the session; a network fault may pass.
        if (ApiError.from(refreshError).status === 401) auth.sessionEnded('expired');
        return throwError(() => refreshError);
      }),
      switchMap(() => send()),
    );
  }));
};
