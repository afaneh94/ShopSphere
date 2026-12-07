import { HttpClient } from '@angular/common/http';
import { Injectable, computed, effect, inject, signal } from '@angular/core';
import { Observable, tap } from 'rxjs';
import { environment } from '../../../environments/environment';
import { Cart } from '../models/api.models';
import { AuthService } from './auth.service';

const EMPTY_CART: Cart = { items: [], totalQuantity: 0, subtotal: 0 };

/**
 * Signal-based cart state. The cart itself lives on the server (per user); this service keeps a
 * local copy in a signal so the header badge, cart page and checkout all react to the same state.
 */
@Injectable({ providedIn: 'root' })
export class CartService {
  private readonly http = inject(HttpClient);
  private readonly auth = inject(AuthService);
  private readonly baseUrl = `${environment.apiUrl}/cart`;

  private readonly state = signal<Cart>(EMPTY_CART);

  readonly cart = this.state.asReadonly();
  readonly items = computed(() => this.state().items);
  readonly count = computed(() => this.state().totalQuantity);
  readonly subtotal = computed(() => this.state().subtotal);
  readonly isEmpty = computed(() => this.state().items.length === 0);

  constructor() {
    // Load the server cart whenever a user logs in; reset it on logout.
    effect(() => {
      if (this.auth.isLoggedIn()) {
        this.load().subscribe();
      } else {
        this.state.set(EMPTY_CART);
      }
    });
  }

  load(): Observable<Cart> {
    return this.http.get<Cart>(this.baseUrl).pipe(tap(cart => this.state.set(cart)));
  }

  add(productId: number, quantity = 1): Observable<Cart> {
    return this.http.post<Cart>(`${this.baseUrl}/items`, { productId, quantity }).pipe(tap(cart => this.state.set(cart)));
  }

  updateQuantity(productId: number, quantity: number): Observable<Cart> {
    return this.http.put<Cart>(`${this.baseUrl}/items/${productId}`, { quantity }).pipe(tap(cart => this.state.set(cart)));
  }

  remove(productId: number): Observable<Cart> {
    return this.http.delete<Cart>(`${this.baseUrl}/items/${productId}`).pipe(tap(cart => this.state.set(cart)));
  }

  clear(): Observable<void> {
    return this.http.delete<void>(this.baseUrl).pipe(tap(() => this.state.set(EMPTY_CART)));
  }

  /** Called after a successful checkout: the server already emptied the cart. */
  reset(): void {
    this.state.set(EMPTY_CART);
  }
}
