import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { API, storeSession } from '../../../testing/fixtures';
import { AuthService } from '../services/auth.service';
import { NotificationService } from '../services/notification.service';
import { errorInterceptor } from './error.interceptor';

describe('errorInterceptor', () => {
  let http: HttpClient;
  let backend: HttpTestingController;
  let notify: jasmine.SpyObj<NotificationService>;

  beforeEach(() => {
    localStorage.clear();
    notify = jasmine.createSpyObj<NotificationService>('NotificationService', ['error', 'success']);
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withInterceptors([errorInterceptor])),
        provideHttpClientTesting(),
        provideRouter([]),
        { provide: NotificationService, useValue: notify }
      ]
    });
    http = TestBed.inject(HttpClient);
    backend = TestBed.inject(HttpTestingController);
  });

  it('shows the first validation message from ProblemDetails', () => {
    http.post(`${API}/orders/checkout`, {}).subscribe({ error: () => undefined });
    backend.expectOne(`${API}/orders/checkout`).flush(
      { title: 'One or more validation errors occurred.', errors: { City: ['City is required.'] } },
      { status: 400, statusText: 'Bad Request' });

    expect(notify.error).toHaveBeenCalledWith('City is required.');
  });

  it('ends the session and redirects to login on an unrecoverable 401', () => {
    storeSession();
    const auth = TestBed.inject(AuthService);
    const navigate = spyOn(TestBed.inject(Router), 'navigate').and.resolveTo(true);

    http.get(`${API}/cart`).subscribe({ error: () => undefined });
    backend.expectOne(`${API}/cart`).flush(null, { status: 401, statusText: 'Unauthorized' });
    backend.expectOne(`${API}/auth/logout`).flush(null);

    expect(auth.isLoggedIn()).toBeFalse();
    expect(navigate).toHaveBeenCalledWith(['/login'], jasmine.objectContaining({ queryParams: jasmine.any(Object) }));
    expect(notify.error).toHaveBeenCalledWith('Your session has expired. Please sign in again.');
  });

  it('stays silent for token plumbing calls', () => {
    http.post(`${API}/auth/refresh`, {}).subscribe({ error: () => undefined });
    backend.expectOne(`${API}/auth/refresh`).flush(null, { status: 401, statusText: 'Unauthorized' });

    expect(notify.error).not.toHaveBeenCalled();
  });
});
