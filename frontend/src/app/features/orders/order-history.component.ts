import { CurrencyPipe, DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, OnInit, inject, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatExpansionModule } from '@angular/material/expansion';
import { MatIconModule } from '@angular/material/icon';
import { MatPaginatorModule, PageEvent } from '@angular/material/paginator';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { RouterLink } from '@angular/router';
import { Order, PagedResult } from '../../core/models/api.models';
import { OrderService } from '../../core/services/order.service';
import { OrderStatusChipComponent } from '../../shared/order-status-chip.component';

@Component({
  selector: 'app-order-history',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [CurrencyPipe, DatePipe, RouterLink, MatExpansionModule, MatPaginatorModule, MatProgressBarModule, MatButtonModule, MatIconModule, OrderStatusChipComponent],
  template: `
    <div class="page-header"><h1>My orders</h1></div>
    @if (loading()) { <mat-progress-bar mode="indeterminate" /> }

    @if (result(); as r) {
      @if (r.items.length === 0) {
        <div class="center-state">
          <mat-icon>receipt_long</mat-icon>
          <p>You haven't placed any orders yet.</p>
          <a mat-flat-button routerLink="/products">Start shopping</a>
        </div>
      } @else {
        <mat-accordion multi>
          @for (order of r.items; track order.id) {
            <mat-expansion-panel>
              <mat-expansion-panel-header>
                <mat-panel-title>{{ order.orderNumber }}</mat-panel-title>
                <mat-panel-description>
                  <span>{{ order.createdAt | date: 'medium' }}</span>
                  <span class="spacer"></span>
                  <app-order-status-chip [status]="order.status" />
                  <span class="price">{{ order.totalAmount | currency }}</span>
                </mat-panel-description>
              </mat-expansion-panel-header>

              <table class="items">
                <tr><th>Product</th><th>Unit price</th><th>Qty</th><th>Total</th></tr>
                @for (item of order.items; track item.productId) {
                  <tr>
                    <td><a [routerLink]="['/products', item.productId]">{{ item.productName }}</a></td>
                    <td>{{ item.unitPrice | currency }}</td>
                    <td>{{ item.quantity }}</td>
                    <td>{{ item.lineTotal | currency }}</td>
                  </tr>
                }
              </table>
              @let a = order.shippingAddress;
              <p class="muted ship">Ships to: {{ a.fullName }}, {{ a.addressLine }}, {{ a.city }} {{ a.postalCode }}, {{ a.country }}</p>
            </mat-expansion-panel>
          }
        </mat-accordion>

        <mat-paginator [length]="r.totalCount" [pageIndex]="r.page - 1" [pageSize]="r.pageSize"
                       [pageSizeOptions]="[5, 10, 20]" (page)="onPage($event)" />
      }
    }
  `,
  styles: `
    mat-panel-description { display: flex; align-items: center; gap: 16px; }
    .spacer { flex: 1; }
    .items { width: 100%; border-collapse: collapse; }
    .items th, .items td { text-align: left; padding: 8px; border-bottom: 1px solid var(--mat-sys-outline-variant); }
    .items a { color: inherit; }
    .ship { margin-top: 12px; font-size: 13px; }
    mat-paginator { background: transparent; margin-top: 12px; }
  `
})
export class OrderHistoryComponent implements OnInit {
  private readonly orders = inject(OrderService);

  protected readonly result = signal<PagedResult<Order> | null>(null);
  protected readonly loading = signal(false);
  private page = 1;
  private pageSize = 10;

  ngOnInit(): void {
    this.load();
  }

  onPage(e: PageEvent): void {
    this.page = e.pageIndex + 1;
    this.pageSize = e.pageSize;
    this.load();
  }

  private load(): void {
    this.loading.set(true);
    this.orders.getMyOrders({ page: this.page, pageSize: this.pageSize }).subscribe({
      next: r => { this.result.set(r); this.loading.set(false); },
      error: () => this.loading.set(false)
    });
  }
}
