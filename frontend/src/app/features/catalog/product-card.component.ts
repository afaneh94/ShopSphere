import { CurrencyPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatIconModule } from '@angular/material/icon';
import { RouterLink } from '@angular/router';
import { Product } from '../../core/models/api.models';

@Component({
  selector: 'app-product-card',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [CurrencyPipe, RouterLink, MatCardModule, MatButtonModule, MatIconModule],
  template: `
    @let p = product();
    <mat-card appearance="outlined" class="card">
      <a [routerLink]="['/products', p.id]" class="image-link">
        <img mat-card-image [src]="p.imageUrl" [alt]="p.name" loading="lazy" width="400" height="300" />
      </a>
      <mat-card-content>
        <div class="category muted">{{ p.categoryName }}</div>
        <a [routerLink]="['/products', p.id]" class="name">{{ p.name }}</a>
        <div class="meta">
          <span class="price">{{ p.price | currency }}</span>
          @if (p.stock === 0) {
            <span class="stock out">Out of stock</span>
          } @else if (p.stock <= 10) {
            <span class="stock low">Only {{ p.stock }} left</span>
          }
        </div>
      </mat-card-content>
      <mat-card-actions>
        <button mat-stroked-button (click)="addToCart.emit(p)" [disabled]="p.stock === 0">
          <mat-icon>add_shopping_cart</mat-icon> Add to cart
        </button>
      </mat-card-actions>
    </mat-card>
  `,
  styles: `
    .card { height: 100%; display: flex; flex-direction: column; overflow: hidden; }
    .image-link img { width: 100%; height: auto; aspect-ratio: 4 / 3; object-fit: cover; margin: 0; }
    mat-card-content { flex: 1; padding-top: 12px; }
    .category { font-size: 12px; text-transform: uppercase; letter-spacing: 0.5px; }
    .name { display: block; margin: 4px 0 8px; font-weight: 500; color: inherit; text-decoration: none; }
    .name:hover { text-decoration: underline; }
    .meta { display: flex; justify-content: space-between; align-items: center; }
    .stock { font-size: 12px; }
    .stock.low { color: #b26a00; }
    .stock.out { color: #b3261e; }
  `
})
export class ProductCardComponent {
  readonly product = input.required<Product>();
  readonly addToCart = output<Product>();
}
