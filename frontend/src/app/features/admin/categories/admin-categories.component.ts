import { ChangeDetectionStrategy, Component, OnInit, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatTableModule } from '@angular/material/table';
import { MatTooltipModule } from '@angular/material/tooltip';
import { Category } from '../../../core/models/api.models';
import { CatalogService } from '../../../core/services/catalog.service';
import { NotificationService } from '../../../core/services/notification.service';

@Component({
  selector: 'app-admin-categories',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ReactiveFormsModule, MatTableModule, MatCardModule, MatFormFieldModule, MatInputModule, MatButtonModule, MatIconModule, MatTooltipModule],
  template: `
    <div class="page-header"><h1>Categories</h1></div>

    <div class="layout">
      <div class="table-wrap mat-elevation-z1">
        <table mat-table [dataSource]="categories()">
          <ng-container matColumnDef="name">
            <th mat-header-cell *matHeaderCellDef>Name</th>
            <td mat-cell *matCellDef="let c">{{ c.name }} <span class="muted slug">/{{ c.slug }}</span></td>
          </ng-container>
          <ng-container matColumnDef="description">
            <th mat-header-cell *matHeaderCellDef>Description</th>
            <td mat-cell *matCellDef="let c">{{ c.description }}</td>
          </ng-container>
          <ng-container matColumnDef="products">
            <th mat-header-cell *matHeaderCellDef>Active products</th>
            <td mat-cell *matCellDef="let c">{{ c.productCount }}</td>
          </ng-container>
          <ng-container matColumnDef="actions">
            <th mat-header-cell *matHeaderCellDef></th>
            <td mat-cell *matCellDef="let c" class="actions">
              <button mat-icon-button (click)="edit(c)" matTooltip="Edit"><mat-icon>edit</mat-icon></button>
              <button mat-icon-button (click)="remove(c)" matTooltip="Delete (only when empty)"><mat-icon>delete</mat-icon></button>
            </td>
          </ng-container>
          <tr mat-header-row *matHeaderRowDef="columns"></tr>
          <tr mat-row *matRowDef="let row; columns: columns" [class.editing]="row.id === editingId()"></tr>
        </table>
      </div>

      <mat-card appearance="outlined">
        <mat-card-header><mat-card-title>{{ editingId() ? 'Edit category' : 'New category' }}</mat-card-title></mat-card-header>
        <mat-card-content>
          <form [formGroup]="form" (ngSubmit)="save()">
            <mat-form-field appearance="outline" class="full-width">
              <mat-label>Name</mat-label>
              <input matInput formControlName="name" />
              @if (form.controls.name.hasError('required')) { <mat-error>Name is required</mat-error> }
              @if (form.controls.name.hasError('maxlength')) { <mat-error>Max 100 characters</mat-error> }
            </mat-form-field>
            <mat-form-field appearance="outline" class="full-width">
              <mat-label>Description</mat-label>
              <textarea matInput rows="3" formControlName="description"></textarea>
              @if (form.controls.description.hasError('maxlength')) { <mat-error>Max 500 characters</mat-error> }
            </mat-form-field>
            <div class="form-actions">
              @if (editingId()) { <button mat-button type="button" (click)="cancel()">Cancel</button> }
              <button mat-flat-button type="submit">{{ editingId() ? 'Save' : 'Add category' }}</button>
            </div>
          </form>
        </mat-card-content>
      </mat-card>
    </div>
  `,
  styles: `
    .layout { display: grid; grid-template-columns: minmax(0, 2fr) minmax(280px, 1fr); gap: 24px; align-items: start; }
    .table-wrap { overflow-x: auto; border-radius: 8px; }
    table { width: 100%; }
    .slug { font-size: 12px; margin-left: 4px; }
    .actions { text-align: right; white-space: nowrap; }
    .editing { background: var(--mat-sys-surface-container-high); }
    form { margin-top: 16px; }
    .form-actions { display: flex; justify-content: flex-end; gap: 8px; }
    @media (max-width: 900px) { .layout { grid-template-columns: 1fr; } }
  `
})
export class AdminCategoriesComponent implements OnInit {
  private readonly catalog = inject(CatalogService);
  private readonly notify = inject(NotificationService);
  private readonly fb = inject(FormBuilder);

  protected readonly columns = ['name', 'description', 'products', 'actions'];
  protected readonly categories = signal<Category[]>([]);
  protected readonly editingId = signal<number | null>(null);

  protected readonly form = this.fb.nonNullable.group({
    name: ['', [Validators.required, Validators.maxLength(100)]],
    description: ['', Validators.maxLength(500)]
  });

  ngOnInit(): void {
    this.load();
  }

  edit(category: Category): void {
    this.editingId.set(category.id);
    this.form.setValue({ name: category.name, description: category.description ?? '' });
  }

  cancel(): void {
    this.editingId.set(null);
    this.form.reset();
  }

  save(): void {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }
    const { name, description } = this.form.getRawValue();
    const body = { name, description: description || null };
    const id = this.editingId();
    const request = id ? this.catalog.updateCategory(id, body) : this.catalog.createCategory(body);

    request.subscribe(saved => {
      this.notify.success(`Category "${saved.name}" saved.`);
      this.cancel();
      this.load();
    });
  }

  remove(category: Category): void {
    if (!confirm(`Delete category "${category.name}"?`)) return;
    this.catalog.deleteCategory(category.id).subscribe(() => {
      this.notify.success(`Category "${category.name}" deleted.`);
      this.load();
    });
  }

  private load(): void {
    this.catalog.getCategories().subscribe(c => this.categories.set(c));
  }
}
