import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { Router } from '@angular/router';
import { catchError, throwError } from 'rxjs';
import { ProblemDetails } from '../models/api.models';
import { AuthService } from '../services/auth.service';
import { NotificationService } from '../services/notification.service';

/** Central place that turns API ProblemDetails into user-facing messages. */
export const errorInterceptor: HttpInterceptorFn = (req, next) => {
  const auth = inject(AuthService);
  const router = inject(Router);
  const notify = inject(NotificationService);

  return next(req).pipe(
    catchError((error: HttpErrorResponse) => {
      const problem = error.error as ProblemDetails | null;
      const isAuthCall = req.url.includes('/auth/');

      if (error.status === 401 && !isAuthCall) {
        auth.logout(false);
        router.navigate(['/login'], { queryParams: { returnUrl: router.url } });
        notify.error('Your session has expired. Please sign in again.');
      } else if (error.status === 0) {
        notify.error('Cannot reach the server. Is the API running on port 5102?');
      } else if (error.status === 429) {
        notify.error('Too many attempts. Please wait a minute and try again.');
      } else {
        notify.error(describe(problem) ?? `Request failed (${error.status}).`);
      }
      return throwError(() => error);
    })
  );
};

function describe(problem: ProblemDetails | null): string | null {
  if (!problem || typeof problem !== 'object') return null;
  if (problem.errors) {
    const first = Object.values(problem.errors).flat()[0];
    if (first) return first;
  }
  return problem.detail ?? problem.title ?? null;
}
