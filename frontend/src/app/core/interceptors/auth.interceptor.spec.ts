import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { API, authResponse, storeSession } from '../../../testing/fixtures';
import { authInterceptor } from './auth.interceptor';

describe('authInterceptor', () => {
  let http: HttpClient;
  let backend: HttpTestingController;

  beforeEach(() => {
    localStorage.clear();
    storeSession(undefined, 'access-1', 'refresh-1');
    TestBed.configureTestingModule({
      providers: [provideHttpClient(withInterceptors([authInterceptor])), provideHttpClientTesting(), provideRouter([])]
    });
    http = TestBed.inject(HttpClient);
    backend = TestBed.inject(HttpTestingController);
  });

  afterEach(() => backend.verify());

  const unauthorized = { status: 401, statusText: 'Unauthorized' };

  it('adds the bearer token to API calls only', () => {
    http.get(`${API}/orders/mine`).subscribe();
    http.get('https://cdn.example.com/image.png').subscribe();

    expect(backend.expectOne(`${API}/orders/mine`).request.headers.get('Authorization')).toBe('Bearer access-1');
    expect(backend.expectOne('https://cdn.example.com/image.png').request.headers.has('Authorization')).toBeFalse();
  });

  it('refreshes once on 401 and replays the request with the new token', () => {
    let body: unknown;
    http.get(`${API}/orders/mine`).subscribe(r => (body = r));

    backend.expectOne(`${API}/orders/mine`).flush(null, unauthorized);
    backend.expectOne(`${API}/auth/refresh`).flush(authResponse({ accessToken: 'access-2', refreshToken: 'refresh-2' }));

    const retry = backend.expectOne(`${API}/orders/mine`);
    expect(retry.request.headers.get('Authorization')).toBe('Bearer access-2');
    retry.flush({ ok: true });
    expect(body).toEqual({ ok: true });
  });

  it('queues concurrent 401s behind a single refresh', () => {
    http.get(`${API}/cart`).subscribe();
    http.get(`${API}/orders/mine`).subscribe();

    backend.expectOne(`${API}/cart`).flush(null, unauthorized);
    backend.expectOne(`${API}/orders/mine`).flush(null, unauthorized);

    // Exactly one refresh call, even though two requests failed.
    backend.expectOne(`${API}/auth/refresh`).flush(authResponse({ accessToken: 'access-2', refreshToken: 'refresh-2' }));

    for (const url of [`${API}/cart`, `${API}/orders/mine`]) {
      const retry = backend.expectOne(url);
      expect(retry.request.headers.get('Authorization')).toBe('Bearer access-2');
      retry.flush({});
    }
  });

  it('surfaces the original 401 when the refresh is rejected', () => {
    let status = 0;
    http.get(`${API}/cart`).subscribe({ error: e => (status = (e as { status: number }).status) });

    backend.expectOne(`${API}/cart`).flush(null, unauthorized);
    backend.expectOne(`${API}/auth/refresh`).flush(null, unauthorized);

    expect(status).toBe(401);
  });

  it('never attaches a token to the auth endpoints', () => {
    http.post(`${API}/auth/login`, {}).subscribe();
    expect(backend.expectOne(`${API}/auth/login`).request.headers.has('Authorization')).toBeFalse();
  });
});
