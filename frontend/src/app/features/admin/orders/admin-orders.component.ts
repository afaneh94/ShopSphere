import { CurrencyPipe, DatePipe } from '@angular/common';
import { AfterViewInit, ChangeDetectionStrategy, Component, DestroyRef, inject, signal, viewChild } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatMenuModule } from '@angular/material/menu';
import { MatPaginator, MatPaginatorModule } from '@angular/material/paginator';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSelectModule } from '@angular/material/select';
import { MatTableModule } from '@angular/material/table';
import { Subject, catchError, debounceTime, merge, of, startWith, switchMap } from 'rxjs';
import { ORDER_STATUSES, Order, OrderStatus } from '../../../core/models/api.models';
import { NotificationService } from '../../../core/services/notification.service';
import { OrderService } from '../../../core/services/order.service';
import { OrderStatusChipComponent } from '../../../shared/order-status-chip.component';

@Component({
  selector: 'app-admin-orders',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [CurrencyPipe, DatePipe, ReactiveFormsModule, MatTableModule, MatPaginatorModule, MatFormFieldModule, MatInputModule, MatSelectModule, MatButtonModule, MatIconModule, MatMenuModule, MatProgressBarModule, OrderStatusChipComponent],
  template: `
    <div class="page-header"><h1>Orders</h1></div>

    <div class="toolbar">
      <mat-form-field appearance="outline" subscriptSizing="dynamic" class="search">
        <mat-label>Order # or customer email</mat-label>
        <input matInput [formControl]="search" />
        <mat-icon matSuffix>search</mat-icon>
      </mat-form-field>
      <mat-form-field appearance="outline" subscriptSizing="dynamic">
        <mat-label>Status</mat-label>
        <mat-select [formControl]="status">
          <mat-option [value]="null">All statuses</mat-option>
          @for (s of statuses; track s) { <mat-option [value]="s">{{ s }}</mat-option> }
        </mat-select>
      </mat-form-field>
    </div>

    <div class="table-wrap mat-elevation-z1">
      @if (loading()) { <mat-progress-bar mode="indeterminate" /> }
      <table mat-table [dataSource]="rows()">
        <ng-container matColumnDef="orderNumber">
          <th mat-header-cell *matHeaderCellDef>Order</th>
          <td mat-cell *matCellDef="let o">{{ o.orderNumber }}</td>
        </ng-container>
        <ng-container matColumnDef="createdAt">
          <th mat-header-cell *matHeaderCellDef>Placed</th>
          <td mat-cell *matCellDef="let o">{{ o.createdAt | date: 'short' }}</td>
        </ng-container>
        <ng-container matColumnDef="customer">
          <th mat-header-cell *matHeaderCellDef>Customer</th>
          <td mat-cell *matCellDef="let o">{{ o.customerEmail }}</td>
        </ng-container>
        <ng-container matColumnDef="items">
          <th mat-header-cell *matHeaderCellDef>Items</th>
          <td mat-cell *matCellDef="let o" class="items-cell">
            @for (i of o.items; track i.productId) { <div>{{ i.quantity }} × {{ i.productName }}</div> }
          </td>
        </ng-container>
        <ng-container matColumnDef="total">
          <th mat-header-cell *matHeaderCellDef class="num">Total</th>
          <td mat-cell *matCellDef="let o" class="num">{{ o.totalAmount | currency }}</td>
        </ng-container>
        <ng-container matColumnDef="status">
          <th mat-header-cell *matHeaderCellDef>Status</th>
          <td mat-cell *matCellDef="let o"><app-order-status-chip [status]="o.status" /></td>
        </ng-container>
        <ng-container matColumnDef="actions">
          <th mat-header-cell *matHeaderCellDef></th>
          <td mat-cell *matCellDef="let o" class="actions">
            @if (o.allowedNextStatuses.length) {
              <button mat-stroked-button [matMenuTriggerFor]="menu">Update <mat-icon iconPositionEnd>expand_more</mat-icon></button>
              <mat-menu #menu="matMenu">
                @for (next of o.allowedNextStatuses; track next) {
                  <button mat-menu-item (click)="changeStatus(o, next)">Mark as {{ next }}</button>
                }
              </mat-menu>
            }
          </td>
        </ng-container>

        <tr mat-header-row *matHeaderRowDef="columns"></tr>
        <tr mat-row *matRowDef="let row; columns: columns"></tr>
        <tr class="mat-row" *matNoDataRow><td class="mat-cell empty" [attr.colspan]="columns.length">No orders found.</td></tr>
      </table>
      <mat-paginator [length]="total()" [pageSize]="10" [pageSizeOptions]="[10, 25, 50]" showFirstLastButtons />
    </div>
  `,
  styles: `
    .toolbar { display: flex; gap: 16px; margin-bottom: 16px; flex-wrap: wrap; }
    .search { flex: 0 1 360px; }
    .table-wrap { overflow-x: auto; border-radius: 8px; }
    table { width: 100%; }
    .items-cell { font-size: 13px; padding: 8px 16px 8px 0; }
    .num { text-align: right; }
    .actions { text-align: right; white-space: nowrap; }
    .empty { padding: 24px; text-align: center; }
  `
})
export class AdminOrdersComponent implements AfterViewInit {
  private readonly orders = inject(OrderService);
  private readonly notify = inject(NotificationService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly paginator = viewChild.required(MatPaginator);

  protected readonly statuses = ORDER_STATUSES;
  protected readonly columns = ['orderNumber', 'createdAt', 'customer', 'items', 'total', 'status', 'actions'];
  protected readonly search = new FormControl('', { nonNullable: true });
  protected readonly status = new FormControl<OrderStatus | null>(null);

  protected readonly rows = signal<Order[]>([]);
  protected readonly total = signal(0);
  protected readonly loading = signal(false);
  private readonly reload$ = new Subject<void>();

  ngAfterViewInit(): void {
    const paginator = this.paginator();
    const filterChanges = merge(this.search.valueChanges.pipe(debounceTime(300)), this.status.valueChanges);
    filterChanges.pipe(takeUntilDestroyed(this.destroyRef)).subscribe(() => (paginator.pageIndex = 0));

    merge(filterChanges, paginator.page, this.reload$)
      .pipe(
        startWith(null),
        switchMap(() => {
          this.loading.set(true);
          return this.orders.getAllOrders({
            search: this.search.value || null,
            status: this.status.value,
            page: paginator.pageIndex + 1,
            pageSize: paginator.pageSize
          }).pipe(catchError(() => of(null)));
        }),
        takeUntilDestroyed(this.destroyRef)
      )
      .subscribe(result => {
        this.loading.set(false);
        if (!result) return;
        this.rows.set(result.items);
        this.total.set(result.totalCount);
      });
  }

  changeStatus(order: Order, next: OrderStatus): void {
    if (next === 'Cancelled' && !confirm(`Cancel ${order.orderNumber}? Stock for its items will be restored.`)) return;

    this.orders.updateStatus(order.id, next).subscribe(updated => {
      this.notify.success(`${updated.orderNumber} is now ${updated.status}.`);
      this.rows.update(rows => rows.map(r => (r.id === updated.id ? updated : r)));
    });
  }
}
