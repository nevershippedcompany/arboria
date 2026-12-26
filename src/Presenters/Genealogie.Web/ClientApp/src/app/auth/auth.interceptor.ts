import { HttpErrorResponse, HttpInterceptorFn, HttpRequest } from '@angular/common/http';
import { inject } from '@angular/core';
import { catchError, switchMap, throwError } from 'rxjs';
import { AppConfig } from '../core/app-config';
import { WITHOUT_ACCESS_TOKEN } from './auth-api';
import { Session } from './auth.models';
import { AuthStore } from './auth.store';

/**
 * Sends the access token to the API only, renewing the session when the token has expired or is refused; the store
 * ends the session when it can no longer be renewed.
 */
export const authInterceptor: HttpInterceptorFn = (request, next) => {
  if (request.url === '/config.json') {
    return next(request);
  }

  const auth = inject(AuthStore);
  const session = auth.session();
  const toApi = request.url.startsWith(inject(AppConfig).apiUrl);
  if (!toApi || !session || request.context.get(WITHOUT_ACCESS_TOKEN)) {
    return next(request);
  }

  return auth.freshSession(session).pipe(
    switchMap((fresh) =>
      next(authorised(request, fresh)).pipe(
        catchError((error: unknown) =>
          error instanceof HttpErrorResponse && error.status === 401
            ? auth.renewSession(fresh).pipe(switchMap((renewed) => next(authorised(request, renewed))))
            : throwError(() => error),
        ),
      ),
    ),
  );
};

function authorised(request: HttpRequest<unknown>, session: Session): HttpRequest<unknown> {
  return request.clone({ setHeaders: { Authorization: `Bearer ${session.accessToken}` } });
}
