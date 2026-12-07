import { ChangeDetectionStrategy, Component, DestroyRef, OnInit, inject, signal } from '@angular/core';
import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import { FormBuilder, ReactiveFormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatPaginatorModule, PageEvent } from '@angular/material/paginator';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSelectModule } from '@angular/material/select';
import { debounceTime, distinctUntilChanged } from 'rxjs';
import { PagedResult, Product, ProductQuery, ProductSortBy } from '../../core/models/api.models';
import { CatalogService } from '../../core/services/catalog.service';
import { injectAddToCart } from './add-to-cart';
import { ProductCardComponent } from './product-card.component';

interface SortOption {
  label: string;
  sortBy: ProductSortBy;
  descending: boolean;
}

@Component({
  selector: 'app-product-list',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ReactiveFormsModule, MatFormFieldModule, MatInputModule, MatSelectModule, MatButtonModule, MatIconModule, MatPaginatorModule, MatProgressBarModule, ProductCardComponent],
  templateUrl: './product-list.component.html',
  styleUrl: './product-list.component.scss'
})
export class ProductListComponent implements OnInit {
  private readonly catalog = inject(CatalogService);
  private readonly fb = inject(FormBuilder);
  private readonly destroyRef = inject(DestroyRef);
  protected readonly addToCart = injectAddToCart();

  protected readonly sortOptions: SortOption[] = [
    { label: 'Newest', sortBy: 'Newest', descending: false },
    { label: 'Price: low to high', sortBy: 'Price', descending: false },
    { label: 'Price: high to low', sortBy: 'Price', descending: true },
    { label: 'Name: A to Z', sortBy: 'Name', descending: false }
  ];

  protected readonly categories = toSignal(this.catalog.getCategories(), { initialValue: [] });
  protected readonly result = signal<PagedResult<Product> | null>(null);
  protected readonly loading = signal(false);
  protected readonly page = signal(1);
  protected readonly pageSize = signal(12);

  protected readonly filters = this.fb.group({
    search: [''],
    categoryId: [null as number | null],
    minPrice: [null as number | null],
    maxPrice: [null as number | null],
    sort: [0]
  });

  ngOnInit(): void {
    this.filters.valueChanges
      .pipe(
        debounceTime(350),
        distinctUntilChanged((a, b) => JSON.stringify(a) === JSON.stringify(b)),
        takeUntilDestroyed(this.destroyRef)
      )
      .subscribe(() => {
        this.page.set(1);
        this.load();
      });
    this.load();
  }

  onPage(event: PageEvent): void {
    this.page.set(event.pageIndex + 1);
    this.pageSize.set(event.pageSize);
    this.load();
  }

  resetFilters(): void {
    this.filters.reset({ search: '', categoryId: null, minPrice: null, maxPrice: null, sort: 0 });
  }

  private load(): void {
    const f = this.filters.getRawValue();
    const sort = this.sortOptions[f.sort ?? 0] ?? this.sortOptions[0]!;
    const query: ProductQuery = {
      search: f.search?.trim() || null,
      categoryId: f.categoryId,
      minPrice: f.minPrice,
      maxPrice: f.maxPrice,
      sortBy: sort.sortBy,
      descending: sort.descending,
      page: this.page(),
      pageSize: this.pageSize()
    };

    this.loading.set(true);
    this.catalog.searchProducts(query).subscribe({
      next: result => {
        this.result.set(result);
        this.loading.set(false);
      },
      error: () => this.loading.set(false)
    });
  }
}
