import { TestBed } from '@angular/core/testing';
import { ActivatedRouteSnapshot, Router, RouterStateSnapshot, UrlTree, provideRouter } from '@angular/router';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { admin, customer, storeSession } from '../../../testing/fixtures';
import { authGuard, guestGuard, roleGuard } from './auth.guards';
import { CanActivateFn } from '@angular/router';

describe('route guards', () => {
  const state = { url: '/orders' } as RouterStateSnapshot;

  function run(guard: CanActivateFn): boolean | UrlTree {
    TestBed.configureTestingModule({ providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()] });
    return TestBed.runInInjectionContext(() => guard({} as ActivatedRouteSnapshot, state)) as boolean | UrlTree;
  }

  const serialize = (result: boolean | UrlTree) => TestBed.inject(Router).serializeUrl(result as UrlTree);

  beforeEach(() => localStorage.clear());

  it('authGuard sends guests to login with the return URL', () => {
    expect(serialize(run(authGuard))).toBe('/login?returnUrl=%2Forders');
  });

  it('authGuard lets signed-in users through', () => {
    storeSession(customer);
    expect(run(authGuard)).toBeTrue();
  });

  it('roleGuard redirects users without the role to the home page', () => {
    storeSession(customer);
    expect(serialize(run(roleGuard('Admin')))).toBe('/');
  });

  it('roleGuard allows users with the role', () => {
    storeSession(admin);
    expect(run(roleGuard('Admin'))).toBeTrue();
  });

  it('guestGuard keeps signed-in users away from the login page', () => {
    storeSession(customer);
    expect(serialize(run(guestGuard))).toBe('/');
  });
});
