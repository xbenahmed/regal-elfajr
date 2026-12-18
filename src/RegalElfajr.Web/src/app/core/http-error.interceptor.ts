import { HttpContext, HttpContextToken, HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { catchError, throwError } from 'rxjs';
import { authErrorText } from './auth-errors';
import { ToastService } from './toast.service';

/** Services that handle errors themselves (inline form error or background sync) opt out of the global toast. */
export const SILENT_HTTP_ERRORS = new HttpContextToken<boolean>(() => false);

export function silentHttpContext(): HttpContext {
  return new HttpContext().set(SILENT_HTTP_ERRORS, true);
}

/** Shows an Arabic toast for unhandled network (status 0) and 5xx server failures on `/api/` requests. */
export const httpErrorInterceptor: HttpInterceptorFn = (req, next) => {
  const toast = inject(ToastService);
  return next(req).pipe(
    catchError((err: unknown) => {
      if (
        !req.context.get(SILENT_HTTP_ERRORS) &&
        req.url.startsWith('/api/') &&
        err instanceof HttpErrorResponse &&
        (err.status === 0 || err.status >= 500)
      ) {
        toast.show(authErrorText(err.status === 0 ? 'offline' : 'error'));
      }
      return throwError(() => err);
    }),
  );
};
