import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { API, cart, storeSession } from '../../../testing/fixtures';
import { AuthService } from './auth.service';
import { CartService } from './cart.service';

describe('CartService (signal store)', () => {
  let http: HttpTestingController;

  function create(): CartService {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])] });
    http = TestBed.inject(HttpTestingController);
    return TestBed.inject(CartService);
  }

  beforeEach(() => localStorage.clear());
  afterEach(() => http.verify());

  it('starts empty and does not call the API for guests', () => {
    const service = create();
    TestBed.flushEffects();

    expect(service.isEmpty()).toBeTrue();
    expect(service.count()).toBe(0);
    http.expectNone(`${API}/cart`);
  });

  it('loads the server cart when a user is signed in and derives count and subtotal', () => {
    storeSession();
    const service = create();
    TestBed.flushEffects();

    http.expectOne(`${API}/cart`).flush(cart());

    expect(service.count()).toBe(2);
    expect(service.subtotal()).toBe(179);
    expect(service.items().length).toBe(1);
  });

  it('replaces state with the server response after add/update/remove', () => {
    const service = create();

    service.add(7, 3).subscribe();
    const add = http.expectOne(`${API}/cart/items`);
    expect(add.request.body).toEqual({ productId: 7, quantity: 3 });
    add.flush(cart({ totalQuantity: 3, subtotal: 268.5 }));
    expect(service.count()).toBe(3);

    service.updateQuantity(7, 1).subscribe();
    http.expectOne(r => r.method === 'PUT' && r.url === `${API}/cart/items/7`).flush(cart({ totalQuantity: 1, subtotal: 89.5 }));
    expect(service.subtotal()).toBe(89.5);

    service.remove(7).subscribe();
    http.expectOne(r => r.method === 'DELETE' && r.url === `${API}/cart/items/7`).flush(cart({ items: [], totalQuantity: 0, subtotal: 0 }));
    expect(service.isEmpty()).toBeTrue();
  });

  it('clears local state when the user signs out', () => {
    storeSession();
    const service = create();
    TestBed.flushEffects();
    http.expectOne(`${API}/cart`).flush(cart());

    TestBed.inject(AuthService).logout(false);
    http.expectOne(`${API}/auth/logout`).flush(null);
    TestBed.flushEffects();

    expect(service.isEmpty()).toBeTrue();
  });
});
