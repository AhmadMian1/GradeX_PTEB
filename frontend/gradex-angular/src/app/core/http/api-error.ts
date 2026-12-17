import { HttpContextToken, HttpErrorResponse } from '@angular/common/http';
import { FormGroup } from '@angular/forms';

/** Set by callers that display failures themselves; otherwise the interceptor shows a notification. */
export const HANDLES_OWN_ERRORS = new HttpContextToken<boolean>(() => false);
/** Requests that work without a session: no bearer token, and a 401 is a normal answer. */
export const ANONYMOUS = new HttpContextToken<boolean>(() => false);

export class ApiError extends Error {
  constructor(readonly status: number, message: string, readonly fields: Record<string, string[]> = {}) {
    super(message);
  }

  static from(error: unknown): ApiError {
    if (error instanceof ApiError) return error;
    if (!(error instanceof HttpErrorResponse)) return new ApiError(0, 'Something went wrong. Please try again.');
    if (error.status === 0 || error.status === 502 || error.status === 504)
      return new ApiError(error.status, 'The GradeX server cannot be reached. Check your connection and try again.');
    if (error.status === 429) return new ApiError(429, 'Too many attempts. Wait a minute and try again.');
    const fallback = error.status === 403 ? 'You do not have permission to do this.' : 'Something went wrong. Please try again.';
    const title: unknown = error.error?.title;
    const useTitle = typeof title === 'string' && title !== 'Forbidden' && title !== 'Unauthorized';
    return new ApiError(error.status, useTitle ? title : fallback, error.error?.errors ?? {});
  }
}

/** Puts server validation messages on the matching controls. Returns the message for anything left over. */
export function showErrorsOn(form: FormGroup, error: unknown): string | null {
  const apiError = ApiError.from(error);
  let unmatched = Object.keys(apiError.fields).length === 0;
  for (const [field, messages] of Object.entries(apiError.fields)) {
    const control = form.get(field);
    if (control) {
      control.setErrors({ server: messages[0] });
      control.markAsTouched();
    } else unmatched = true;
  }
  return unmatched ? apiError.message : null;
}
