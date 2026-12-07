import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, OnInit, inject, input, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSelectModule } from '@angular/material/select';
import { MatSlideToggleModule } from '@angular/material/slide-toggle';
import { Router, RouterLink } from '@angular/router';
import { finalize } from 'rxjs';
import { ProductUpsert } from '../../../core/models/api.models';
import { CatalogService } from '../../../core/services/catalog.service';
import { NotificationService } from '../../../core/services/notification.service';

@Component({
  selector: 'app-product-form',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ReactiveFormsModule, RouterLink, MatCardModule, MatFormFieldModule, MatInputModule, MatSelectModule, MatSlideToggleModule, MatButtonModule, MatIconModule, MatProgressBarModule],
  template: `
    <a mat-button routerLink="/admin/products"><mat-icon>arrow_back</mat-icon> Back to products</a>

    <mat-card appearance="outlined" class="form-card">
      @if (saving()) { <mat-progress-bar mode="indeterminate" /> }
      <mat-card-header>
        <mat-card-title>{{ isEdit() ? 'Edit product' : 'New product' }}</mat-card-title>
      </mat-card-header>
      <mat-card-content>
        <form [formGroup]="form" (ngSubmit)="save()">
          <div class="grid">
            <mat-form-field appearance="outline" class="span-2">
              <mat-label>Name</mat-label>
              <input matInput formControlName="name" />
              @if (form.controls.name.hasError('required')) { <mat-error>Name is required</mat-error> }
              @if (form.controls.name.hasError('maxlength')) { <mat-error>Max 150 characters</mat-error> }
            </mat-form-field>

            <mat-form-field appearance="outline" class="span-2">
              <mat-label>Description</mat-label>
              <textarea matInput rows="4" formControlName="description"></textarea>
              <mat-hint align="end">{{ form.controls.description.value.length }} / 2000</mat-hint>
              @if (form.controls.description.hasError('required')) { <mat-error>Description is required</mat-error> }
              @if (form.controls.description.hasError('maxlength')) { <mat-error>Max 2000 characters</mat-error> }
            </mat-form-field>

            <mat-form-field appearance="outline">
              <mat-label>Price</mat-label>
              <span matTextPrefix>$&nbsp;</span>
              <input matInput type="number" step="0.01" formControlName="price" />
              @if (form.controls.price.hasError('required')) { <mat-error>Price is required</mat-error> }
              @if (form.controls.price.hasError('min')) { <mat-error>Must be at least 0.01</mat-error> }
              @if (form.controls.price.hasError('pattern')) { <mat-error>At most 2 decimal places</mat-error> }
            </mat-form-field>

            <mat-form-field appearance="outline">
              <mat-label>Stock</mat-label>
              <input matInput type="number" step="1" formControlName="stock" />
              @if (form.controls.stock.hasError('required')) { <mat-error>Stock is required</mat-error> }
              @if (form.controls.stock.hasError('min')) { <mat-error>Cannot be negative</mat-error> }
              @if (form.controls.stock.hasError('pattern')) { <mat-error>Whole numbers only</mat-error> }
            </mat-form-field>

            <mat-form-field appearance="outline">
              <mat-label>Category</mat-label>
              <mat-select formControlName="categoryId">
                @for (c of categories(); track c.id) {
                  <mat-option [value]="c.id">{{ c.name }}</mat-option>
                }
              </mat-select>
              @if (form.controls.categoryId.hasError('required')) { <mat-error>Choose a category</mat-error> }
            </mat-form-field>

            <div class="toggle">
              <mat-slide-toggle formControlName="isActive">Visible in shop</mat-slide-toggle>
            </div>

            <mat-form-field appearance="outline" class="span-2">
              <mat-label>Image URL</mat-label>
              <input matInput formControlName="imageUrl" placeholder="https://picsum.photos/seed/my-product/400/300" />
              @if (form.controls.imageUrl.hasError('required')) { <mat-error>Image URL is required</mat-error> }
              @if (form.controls.imageUrl.hasError('pattern')) { <mat-error>Must be an http(s) URL</mat-error> }
            </mat-form-field>
          </div>

          @if (form.controls.imageUrl.valid) {
            <img class="preview" [src]="form.controls.imageUrl.value" alt="Preview" width="200" height="150" />
          }

          <div class="actions">
            <a mat-button routerLink="/admin/products">Cancel</a>
            <button mat-flat-button type="submit" [disabled]="saving()">{{ isEdit() ? 'Save changes' : 'Create product' }}</button>
          </div>
        </form>
      </mat-card-content>
    </mat-card>
  `,
  styles: `
    .form-card { max-width: 820px; margin-top: 12px; }
    form { margin-top: 16px; }
    .grid { display: grid; grid-template-columns: 1fr 1fr; gap: 4px 16px; }
    .span-2 { grid-column: span 2; }
    .toggle { display: flex; align-items: center; padding-bottom: 20px; }
    .preview { border-radius: 8px; object-fit: cover; margin: 8px 0 16px; }
    .actions { display: flex; justify-content: flex-end; gap: 8px; }
    @media (max-width: 700px) { .grid { grid-template-columns: 1fr; } .span-2 { grid-column: auto; } }
  `
})
export class ProductFormComponent implements OnInit {
  private readonly fb = inject(FormBuilder);
  private readonly catalog = inject(CatalogService);
  private readonly router = inject(Router);
  private readonly notify = inject(NotificationService);

  /** Route param (undefined on /admin/products/new). */
  readonly id = input<string>();

  protected readonly categories = toSignal(this.catalog.getCategories(), { initialValue: [] });
  protected readonly saving = signal(false);
  protected readonly isEdit = signal(false);
  private rowVersion: string | null = null;

  protected readonly form = this.fb.nonNullable.group({
    name: ['', [Validators.required, Validators.maxLength(150)]],
    description: ['', [Validators.required, Validators.maxLength(2000)]],
    price: [0, [Validators.required, Validators.min(0.01), Validators.pattern(/^\d+(\.\d{1,2})?$/)]],
    stock: [0, [Validators.required, Validators.min(0), Validators.pattern(/^\d+$/)]],
    categoryId: [null as number | null, Validators.required],
    imageUrl: ['', [Validators.required, Validators.pattern(/^https?:\/\/\S+$/)]],
    isActive: [true]
  });

  ngOnInit(): void {
    const id = Number(this.id());
    if (!id) return;

    this.isEdit.set(true);
    this.catalog.getProduct(id).subscribe(p => {
      this.rowVersion = p.rowVersion;
      this.form.setValue({
        name: p.name,
        description: p.description,
        price: p.price,
        stock: p.stock,
        categoryId: p.categoryId,
        imageUrl: p.imageUrl,
        isActive: p.isActive
      });
    });
  }

  save(): void {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }
    const value = this.form.getRawValue();
    const body: ProductUpsert = { ...value, categoryId: value.categoryId! };
    const request = this.isEdit() && this.rowVersion
      ? this.catalog.updateProduct(Number(this.id()), body, this.rowVersion)
      : this.catalog.createProduct(body);

    this.saving.set(true);
    request.pipe(finalize(() => this.saving.set(false))).subscribe({
      next: p => {
        this.notify.success(`${p.name} saved.`);
        void this.router.navigate(['/admin/products']);
      },
      error: (err: HttpErrorResponse) => {
        // 412: someone else edited the product since we loaded it (If-Match/ETag mismatch). Reload fresh data.
        if (err.status === 412) this.ngOnInit();
      }
    });
  }
}
