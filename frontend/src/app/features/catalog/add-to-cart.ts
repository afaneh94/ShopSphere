import { inject } from '@angular/core';
import { Router } from '@angular/router';
import { Product } from '../../core/models/api.models';
import { AuthService } from '../../core/services/auth.service';
import { CartService } from '../../core/services/cart.service';
import { NotificationService } from '../../core/services/notification.service';

/** Shared "add to cart" behaviour: guests are sent to login first. Must be called in an injection context. */
export function injectAddToCart(): (product: Product, quantity?: number) => void {
  const auth = inject(AuthService);
  const cart = inject(CartService);
  const router = inject(Router);
  const notify = inject(NotificationService);

  return (product: Product, quantity = 1) => {
    if (!auth.isLoggedIn()) {
      notify.error('Please sign in to add items to your cart.');
      void router.navigate(['/login'], { queryParams: { returnUrl: router.url } });
      return;
    }
    cart.add(product.id, quantity).subscribe(() => notify.success(`Added ${product.name} to your cart.`));
  };
}
