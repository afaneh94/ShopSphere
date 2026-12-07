import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { API, authResponse, customer, storeSession } from '../../../testing/fixtures';
import { AuthService } from './auth.service';

describe('AuthService', () => {
  let http: HttpTestingController;

  function create(): AuthService {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])] });
    http = TestBed.inject(HttpTestingController);
    return TestBed.inject(AuthService);
  }

  beforeEach(() => localStorage.clear());
  afterEach(() => http.verify());

  it('stores the session after login and exposes it as signals', () => {
    const auth = create();

    auth.login({ email: customer.email, password: 'secret' }).subscribe();
    http.expectOne(`${API}/auth/login`).flush(authResponse());

    expect(auth.isLoggedIn()).toBeTrue();
    expect(auth.currentUser()?.email).toBe(customer.email);
    expect(auth.accessToken()).toBe('access-1');
    expect(localStorage.getItem('shopsphere.auth')).toContain('refresh-1');
  });

  it('restores a persisted session but ignores one whose refresh token expired', () => {
    storeSession();
    expect(create().isLoggedIn()).toBeTrue();

    TestBed.resetTestingModule();
    localStorage.setItem('shopsphere.auth', JSON.stringify({ accessToken: 'a', refreshToken: 'r', refreshTokenExpiresAt: '2000-01-01T00:00:00Z', user: customer }));
    expect(create().isLoggedIn()).toBeFalse();
  });

  it('shares a single refresh request between concurrent callers', () => {
    storeSession();
    const auth = create();
    const results: string[] = [];

    auth.refresh().subscribe(t => results.push(t));
    auth.refresh().subscribe(t => results.push(t));

    const request = http.expectOne(`${API}/auth/refresh`);
    expect(request.request.body).toEqual({ refreshToken: 'refresh-1' });
    request.flush(authResponse({ accessToken: 'access-2', refreshToken: 'refresh-2' }));

    expect(results).toEqual(['access-2', 'access-2']);
    expect(auth.accessToken()).toBe('access-2');

    // Once settled, a later refresh is a new request with the rotated token.
    auth.refresh().subscribe();
    expect(http.expectOne(`${API}/auth/refresh`).request.body).toEqual({ refreshToken: 'refresh-2' });
  });

  it('revokes the session server-side on logout and clears local state', () => {
    storeSession();
    const auth = create();
    const navigate = spyOn(TestBed.inject(Router), 'navigate').and.resolveTo(true);

    auth.logout();

    expect(http.expectOne(`${API}/auth/logout`).request.body).toEqual({ refreshToken: 'refresh-1' });
    expect(auth.isLoggedIn()).toBeFalse();
    expect(localStorage.getItem('shopsphere.auth')).toBeNull();
    expect(navigate).toHaveBeenCalledWith(['/']);
  });
});
