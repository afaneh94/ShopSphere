import { HttpErrorResponse, HttpInterceptorFn, HttpRequest } from '@angular/common/http';
import { inject } from '@angular/core';
import { catchError, switchMap, throwError } from 'rxjs';
import { environment } from '../../../environments/environment';
import { AuthService } from '../services/auth.service';

const AUTH_ENDPOINTS = ['/auth/login', '/auth/register', '/auth/refresh', '/auth/logout'];

const withToken = (req: HttpRequest<unknown>, token: string) =>
  req.clone({ setHeaders: { Authorization: `Bearer ${token}` } });

/**
 * Attaches the access token to requests for our own API (never to third-party URLs) and transparently
 * recovers from an expired token: on 401 it refreshes once and replays the request. Requests that fail
 * while a refresh is already running wait for that same refresh instead of starting another one.
 */
export const authInterceptor: HttpInterceptorFn = (req, next) => {
  const auth = inject(AuthService);
  if (!req.url.startsWith(environment.apiUrl) || AUTH_ENDPOINTS.some(path => req.url.includes(path))) {
    return next(req);
  }

  const sentToken = auth.accessToken();
  return next(sentToken ? withToken(req, sentToken) : req).pipe(
    catchError((error: unknown) => {
      if (!(error instanceof HttpErrorResponse) || error.status !== 401 || !sentToken) {
        return throwError(() => error);
      }

      // Another request already refreshed while this one was in flight: just replay with the new token.
      const current = auth.accessToken();
      if (current && current !== sentToken) {
        return next(withToken(req, current));
      }

      return auth.refresh().pipe(
        switchMap(token => next(withToken(req, token))),
        // Refresh failed (expired or revoked session): surface the original 401 to the error interceptor.
        catchError(() => throwError(() => error))
      );
    })
  );
};
