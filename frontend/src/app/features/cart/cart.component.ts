import { CurrencyPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatDividerModule } from '@angular/material/divider';
import { MatIconModule } from '@angular/material/icon';
import { RouterLink } from '@angular/router';
import { CartItem } from '../../core/models/api.models';
import { CartService } from '../../core/services/cart.service';
import { NotificationService } from '../../core/services/notification.service';

@Component({
  selector: 'app-cart',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [CurrencyPipe, RouterLink, MatButtonModule, MatCardModule, MatIconModule, MatDividerModule],
  template: `
    <div class="page-header">
      <h1>Your cart</h1>
      @if (!cart.isEmpty()) {
        <button mat-button (click)="clear()"><mat-icon>remove_shopping_cart</mat-icon> Clear cart</button>
      }
    </div>

    @if (cart.isEmpty()) {
      <div class="center-state">
        <mat-icon>shopping_cart</mat-icon>
        <p>Your cart is empty.</p>
        <a mat-flat-button routerLink="/products">Browse products</a>
      </div>
    } @else {
      <div class="layout">
        <mat-card appearance="outlined">
          @for (item of cart.items(); track item.productId; let last = $last) {
            <div class="line">
              <img [src]="item.imageUrl" [alt]="item.productName" width="96" height="72" />
              <div class="name">
                <a [routerLink]="['/products', item.productId]">{{ item.productName }}</a>
                <div class="muted">{{ item.unitPrice | currency }} each</div>
              </div>
              <div class="qty">
                <button mat-icon-button (click)="change(item, -1)" [disabled]="item.quantity <= 1" aria-label="Decrease quantity">
                  <mat-icon>remove</mat-icon>
                </button>
                <span>{{ item.quantity }}</span>
                <button mat-icon-button (click)="change(item, 1)" [disabled]="item.quantity >= item.availableStock" aria-label="Increase quantity">
                  <mat-icon>add</mat-icon>
                </button>
              </div>
              <div class="total">{{ item.lineTotal | currency }}</div>
              <button mat-icon-button (click)="remove(item)" aria-label="Remove item"><mat-icon>delete</mat-icon></button>
            </div>
            @if (!last) { <mat-divider /> }
          }
        </mat-card>

        <mat-card appearance="outlined" class="summary">
          <mat-card-content>
            <h3>Summary</h3>
            <div class="row"><span>Items</span><span>{{ cart.count() }}</span></div>
            <div class="row"><span>Shipping</span><span>Free</span></div>
            <mat-divider />
            <div class="row strong"><span>Total</span><span class="price">{{ cart.subtotal() | currency }}</span></div>
          </mat-card-content>
          <mat-card-actions>
            <a mat-flat-button routerLink="/checkout" class="full-width">Proceed to checkout</a>
          </mat-card-actions>
        </mat-card>
      </div>
    }
  `,
  styles: `
    .layout { display: grid; grid-template-columns: minmax(0, 2fr) minmax(260px, 1fr); gap: 24px; align-items: start; }
    .line { display: grid; grid-template-columns: 96px 1fr auto 100px auto; gap: 16px; align-items: center; padding: 12px 16px; }
    .line img { border-radius: 8px; object-fit: cover; }
    .name a { color: inherit; font-weight: 500; text-decoration: none; }
    .qty { display: flex; align-items: center; gap: 4px; }
    .total { text-align: right; font-weight: 500; }
    .summary h3 { margin-top: 0; }
    .row { display: flex; justify-content: space-between; margin: 12px 0; }
    .strong { font-size: 18px; font-weight: 500; }
    @media (max-width: 800px) {
      .layout { grid-template-columns: 1fr; }
      .line { grid-template-columns: 64px 1fr auto; }
      .line img { width: 64px; height: 48px; }
      .total { display: none; }
    }
  `
})
export class CartComponent {
  protected readonly cart = inject(CartService);
  private readonly notify = inject(NotificationService);

  change(item: CartItem, delta: number): void {
    this.cart.updateQuantity(item.productId, item.quantity + delta).subscribe();
  }

  remove(item: CartItem): void {
    this.cart.remove(item.productId).subscribe(() => this.notify.success(`Removed ${item.productName}.`));
  }

  clear(): void {
    this.cart.clear().subscribe(() => this.notify.success('Cart cleared.'));
  }
}
