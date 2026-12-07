import { CurrencyPipe } from '@angular/common';
import { AfterViewInit, ChangeDetectionStrategy, Component, DestroyRef, inject, signal, viewChild } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatPaginator, MatPaginatorModule } from '@angular/material/paginator';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSort, MatSortModule } from '@angular/material/sort';
import { MatTableModule } from '@angular/material/table';
import { MatTooltipModule } from '@angular/material/tooltip';
import { RouterLink } from '@angular/router';
import { Subject, catchError, debounceTime, map, merge, of, startWith, switchMap } from 'rxjs';
import { Product, ProductSortBy } from '../../../core/models/api.models';
import { CatalogService } from '../../../core/services/catalog.service';
import { NotificationService } from '../../../core/services/notification.service';

/** Maps MatSort column ids to the API's sort keys (paging and sorting are done server-side). */
const SORT_MAP: Record<string, ProductSortBy> = { name: 'Name', price: 'Price', createdAt: 'Newest' };

@Component({
  selector: 'app-admin-products',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [CurrencyPipe, ReactiveFormsModule, RouterLink, MatTableModule, MatPaginatorModule, MatSortModule, MatFormFieldModule, MatInputModule, MatButtonModule, MatIconModule, MatCheckboxModule, MatProgressBarModule, MatTooltipModule],
  template: `
    <div class="page-header">
      <h1>Products</h1>
      <a mat-flat-button routerLink="new"><mat-icon>add</mat-icon> New product</a>
    </div>

    <div class="toolbar">
      <mat-form-field appearance="outline" subscriptSizing="dynamic" class="search">
        <mat-label>Search products</mat-label>
        <input matInput [formControl]="search" />
        <mat-icon matSuffix>search</mat-icon>
      </mat-form-field>
      <mat-checkbox [formControl]="showInactive">Show inactive</mat-checkbox>
    </div>

    <div class="table-wrap mat-elevation-z1">
      @if (loading()) { <mat-progress-bar mode="indeterminate" /> }
      <table mat-table [dataSource]="rows()" matSort matSortActive="createdAt" matSortDirection="desc" matSortDisableClear>
        <ng-container matColumnDef="image">
          <th mat-header-cell *matHeaderCellDef></th>
          <td mat-cell *matCellDef="let p"><img [src]="p.imageUrl" alt="" width="56" height="42" /></td>
        </ng-container>
        <ng-container matColumnDef="name">
          <th mat-header-cell *matHeaderCellDef mat-sort-header>Name</th>
          <td mat-cell *matCellDef="let p">
            {{ p.name }}
            @if (!p.isActive) { <span class="inactive">inactive</span> }
          </td>
        </ng-container>
        <ng-container matColumnDef="category">
          <th mat-header-cell *matHeaderCellDef>Category</th>
          <td mat-cell *matCellDef="let p">{{ p.categoryName }}</td>
        </ng-container>
        <ng-container matColumnDef="price">
          <th mat-header-cell *matHeaderCellDef mat-sort-header class="num">Price</th>
          <td mat-cell *matCellDef="let p" class="num">{{ p.price | currency }}</td>
        </ng-container>
        <ng-container matColumnDef="stock">
          <th mat-header-cell *matHeaderCellDef class="num">Stock</th>
          <td mat-cell *matCellDef="let p" class="num" [class.low]="p.stock <= 5">{{ p.stock }}</td>
        </ng-container>
        <ng-container matColumnDef="createdAt">
          <th mat-header-cell *matHeaderCellDef mat-sort-header>Added</th>
          <td mat-cell *matCellDef="let p">{{ p.createdAt.slice(0, 10) }}</td>
        </ng-container>
        <ng-container matColumnDef="actions">
          <th mat-header-cell *matHeaderCellDef></th>
          <td mat-cell *matCellDef="let p" class="actions">
            <a mat-icon-button [routerLink]="[p.id]" matTooltip="Edit"><mat-icon>edit</mat-icon></a>
            @if (p.isActive) {
              <button mat-icon-button (click)="deactivate(p)" matTooltip="Deactivate"><mat-icon>visibility_off</mat-icon></button>
            }
          </td>
        </ng-container>

        <tr mat-header-row *matHeaderRowDef="columns"></tr>
        <tr mat-row *matRowDef="let row; columns: columns"></tr>
        <tr class="mat-row" *matNoDataRow><td class="mat-cell empty" [attr.colspan]="columns.length">No products found.</td></tr>
      </table>
      <mat-paginator [length]="total()" [pageSize]="10" [pageSizeOptions]="[10, 25, 50]" showFirstLastButtons />
    </div>
  `,
  styles: `
    .toolbar { display: flex; align-items: center; gap: 16px; margin-bottom: 16px; }
    .search { flex: 0 1 360px; }
    .table-wrap { overflow-x: auto; border-radius: 8px; }
    table { width: 100%; }
    img { border-radius: 4px; object-fit: cover; display: block; }
    .num { text-align: right; }
    .low { color: #b3261e; font-weight: 500; }
    .inactive { margin-left: 8px; font-size: 11px; padding: 1px 6px; border-radius: 8px; background: #eee; color: #555; }
    .actions { white-space: nowrap; text-align: right; }
    .empty { padding: 24px; text-align: center; }
  `
})
export class AdminProductsComponent implements AfterViewInit {
  private readonly catalog = inject(CatalogService);
  private readonly notify = inject(NotificationService);
  private readonly destroyRef = inject(DestroyRef);

  private readonly paginator = viewChild.required(MatPaginator);
  private readonly sort = viewChild.required(MatSort);

  protected readonly columns = ['image', 'name', 'category', 'price', 'stock', 'createdAt', 'actions'];
  protected readonly search = new FormControl('', { nonNullable: true });
  protected readonly showInactive = new FormControl(true, { nonNullable: true });

  protected readonly rows = signal<Product[]>([]);
  protected readonly total = signal(0);
  protected readonly loading = signal(false);
  private readonly reload$ = new Subject<void>();

  ngAfterViewInit(): void {
    const paginator = this.paginator();
    const sort = this.sort();
    const filterChanges = merge(this.search.valueChanges.pipe(debounceTime(300)), this.showInactive.valueChanges);

    // Any filter or sort change goes back to the first page.
    merge(filterChanges, sort.sortChange)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe(() => (paginator.pageIndex = 0));

    merge(filterChanges, sort.sortChange, paginator.page, this.reload$)
      .pipe(
        startWith(null),
        switchMap(() => {
          this.loading.set(true);
          const sortBy = SORT_MAP[sort.active] ?? 'Newest';
          // "Newest" is newest-first by default on the API, so invert the flag for that column.
          const descending = sortBy === 'Newest' ? sort.direction === 'asc' : sort.direction === 'desc';
          return this.catalog.searchProducts({
            search: this.search.value || null,
            includeInactive: this.showInactive.value,
            sortBy,
            descending,
            page: paginator.pageIndex + 1,
            pageSize: paginator.pageSize
          }).pipe(catchError(() => of(null)));
        }),
        map(result => {
          this.loading.set(false);
          return result;
        }),
        takeUntilDestroyed(this.destroyRef)
      )
      .subscribe(result => {
        if (!result) return;
        this.rows.set(result.items);
        this.total.set(result.totalCount);
      });
  }

  deactivate(product: Product): void {
    if (!confirm(`Deactivate "${product.name}"? It will be hidden from the shop but kept for order history.`)) return;
    this.catalog.deleteProduct(product.id).subscribe(() => {
      this.notify.success(`${product.name} deactivated.`);
      this.reload$.next();
    });
  }
}
