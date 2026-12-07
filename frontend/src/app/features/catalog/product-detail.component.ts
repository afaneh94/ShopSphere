import { CurrencyPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, input, signal } from '@angular/core';
import { toObservable, toSignal } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { RouterLink } from '@angular/router';
import { catchError, of, switchMap } from 'rxjs';
import { Product } from '../../core/models/api.models';
import { CatalogService } from '../../core/services/catalog.service';
import { injectAddToCart } from './add-to-cart';

@Component({
  selector: 'app-product-detail',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [CurrencyPipe, FormsModule, RouterLink, MatButtonModule, MatIconModule, MatFormFieldModule, MatInputModule, MatProgressSpinnerModule],
  template: `
    <a mat-button routerLink="/products"><mat-icon>arrow_back</mat-icon> Back to shop</a>

    @if (product(); as p) {
      <section class="detail">
        <img [src]="p.imageUrl.replace('/400/300', '/800/600')" [alt]="p.name" width="800" height="600" />
        <div class="info">
          <span class="muted category">{{ p.categoryName }}</span>
          <h1>{{ p.name }}</h1>
          <div class="price big">{{ p.price | currency }}</div>
          <p>{{ p.description }}</p>

          @if (p.stock > 0) {
            <p class="muted">{{ p.stock }} in stock</p>
            <div class="buy">
              <mat-form-field appearance="outline" class="qty" subscriptSizing="dynamic">
                <mat-label>Qty</mat-label>
                <input matInput type="number" min="1" [max]="p.stock" [ngModel]="quantity()" (ngModelChange)="quantity.set(+$event)" />
              </mat-form-field>
              <button mat-flat-button (click)="addToCart(p, quantity())" [disabled]="!validQuantity()">
                <mat-icon>add_shopping_cart</mat-icon> Add to cart
              </button>
            </div>
          } @else {
            <p class="out">Currently out of stock</p>
          }
        </div>
      </section>
    } @else if (notFound()) {
      <div class="center-state"><mat-icon>inventory_2</mat-icon><p>Product not found.</p></div>
    } @else {
      <div class="center-state"><mat-spinner diameter="40" /></div>
    }
  `,
  styles: `
    .detail { display: grid; grid-template-columns: minmax(0, 1.2fr) minmax(0, 1fr); gap: 32px; margin-top: 16px; }
    img { width: 100%; height: auto; border-radius: 12px; object-fit: cover; }
    h1 { margin: 4px 0 12px; font-weight: 400; }
    .category { text-transform: uppercase; font-size: 12px; letter-spacing: 0.5px; }
    .big { font-size: 28px; margin-bottom: 16px; }
    .buy { display: flex; gap: 12px; align-items: center; }
    .qty { width: 100px; }
    .out { color: #b3261e; }
    @media (max-width: 800px) { .detail { grid-template-columns: 1fr; } }
  `
})
export class ProductDetailComponent {
  private readonly catalog = inject(CatalogService);
  protected readonly addToCart = injectAddToCart();

  /** Route param bound via withComponentInputBinding(). */
  readonly id = input.required<string>();

  protected readonly quantity = signal(1);
  protected readonly notFound = signal(false);

  protected readonly product = toSignal(
    toObservable(this.id).pipe(
      switchMap(id => this.catalog.getProduct(Number(id)).pipe(
        catchError(() => {
          this.notFound.set(true);
          return of(null as Product | null);
        })
      ))
    ),
    { initialValue: null }
  );

  protected readonly validQuantity = computed(() => {
    const p = this.product();
    const q = this.quantity();
    return !!p && Number.isInteger(q) && q >= 1 && q <= p.stock;
  });
}
