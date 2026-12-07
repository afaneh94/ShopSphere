import { HttpErrorResponse } from '@angular/common/http';
import { signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideNoopAnimations } from '@angular/platform-browser/animations';
import { provideRouter } from '@angular/router';
import { Observable, of, throwError } from 'rxjs';
import { CheckoutRequest, Order } from '../../core/models/api.models';
import { AuthService } from '../../core/services/auth.service';
import { CartService } from '../../core/services/cart.service';
import { OrderService } from '../../core/services/order.service';
import { cart, customer, order } from '../../../testing/fixtures';
import { CheckoutComponent } from './checkout.component';

describe('CheckoutComponent', () => {
  let fixture: ComponentFixture<CheckoutComponent>;
  let checkout: jasmine.Spy<(request: CheckoutRequest, key: string) => Observable<Order>>;
  let cartService: jasmine.SpyObj<CartService>;

  beforeEach(() => {
    const items = cart();
    cartService = jasmine.createSpyObj<CartService>('CartService', ['load', 'reset'], {
      isEmpty: signal(false), items: signal(items.items), subtotal: signal(items.subtotal)
    });
    cartService.load.and.returnValue(of(items));
    checkout = jasmine.createSpy('checkout');

    TestBed.configureTestingModule({
      imports: [CheckoutComponent],
      providers: [
        provideRouter([]),
        provideNoopAnimations(),
        { provide: CartService, useValue: cartService },
        { provide: OrderService, useValue: { checkout } },
        { provide: AuthService, useValue: { currentUser: signal(customer) } }
      ]
    });
    fixture = TestBed.createComponent(CheckoutComponent);
    fixture.detectChanges();
  });

  function fillAndSubmit(): void {
    const el = fixture.nativeElement as HTMLElement;
    const set = (name: string, value: string) => {
      const input = el.querySelector<HTMLInputElement>(`input[formControlName="${name}"]`)!;
      input.value = value;
      input.dispatchEvent(new Event('input'));
    };
    set('addressLine', '1 Main St');
    set('city', 'Town');
    set('postalCode', '12345');
    set('country', 'Land');
    el.querySelector<HTMLButtonElement>('button[type="submit"]')!.click();
    fixture.detectChanges();
  }

  const keyOf = (call: number) => checkout.calls.argsFor(call)[1];

  it('places the order, resets the cart and shows the confirmation', () => {
    checkout.and.returnValue(of(order()));

    fillAndSubmit();

    expect(checkout.calls.mostRecent().args[0]).toEqual(jasmine.objectContaining({ fullName: customer.fullName, city: 'Town' }));
    expect(cartService.reset).toHaveBeenCalled();
    expect((fixture.nativeElement as HTMLElement).textContent).toContain('SS-20261207-ABCD1234');
  });

  it('reuses the idempotency key when the request may not have reached the server', () => {
    checkout.and.returnValues(throwError(() => new HttpErrorResponse({ status: 0 })), of(order()));

    fillAndSubmit();
    fillAndSubmit();

    expect(keyOf(0)).toBeTruthy();
    expect(keyOf(1)).toBe(keyOf(0));
  });

  it('uses a new key after a definitive rejection and refreshes the cart on 409', () => {
    checkout.and.returnValues(throwError(() => new HttpErrorResponse({ status: 409 })), of(order()));

    fillAndSubmit();
    fillAndSubmit();

    expect(keyOf(1)).not.toBe(keyOf(0));
    expect(cartService.load).toHaveBeenCalledTimes(2); // once on init, once after the conflict
  });

  it('does not submit an invalid form', () => {
    (fixture.nativeElement as HTMLElement).querySelector<HTMLButtonElement>('button[type="submit"]')!.click();
    expect(checkout).not.toHaveBeenCalled();
  });
});
