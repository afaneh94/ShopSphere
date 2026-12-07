import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import { Category, PagedResult, Product, ProductQuery, ProductUpsert } from '../models/api.models';
import { toHttpParams } from './http-params';

@Injectable({ providedIn: 'root' })
export class CatalogService {
  private readonly http = inject(HttpClient);
  private readonly productsUrl = `${environment.apiUrl}/products`;
  private readonly categoriesUrl = `${environment.apiUrl}/categories`;

  searchProducts(query: ProductQuery): Observable<PagedResult<Product>> {
    return this.http.get<PagedResult<Product>>(this.productsUrl, { params: toHttpParams(query) });
  }

  getProduct(id: number): Observable<Product> {
    return this.http.get<Product>(`${this.productsUrl}/${id}`);
  }

  createProduct(body: ProductUpsert): Observable<Product> {
    return this.http.post<Product>(this.productsUrl, body);
  }

  /** Optimistic concurrency: the update only applies if the product still has the version we read. */
  updateProduct(id: number, body: ProductUpsert, rowVersion: string): Observable<Product> {
    return this.http.put<Product>(`${this.productsUrl}/${id}`, body, { headers: { 'If-Match': `"${rowVersion}"` } });
  }

  deleteProduct(id: number): Observable<void> {
    return this.http.delete<void>(`${this.productsUrl}/${id}`);
  }

  getCategories(): Observable<Category[]> {
    return this.http.get<Category[]>(this.categoriesUrl);
  }

  createCategory(body: { name: string; description: string | null }): Observable<Category> {
    return this.http.post<Category>(this.categoriesUrl, body);
  }

  updateCategory(id: number, body: { name: string; description: string | null }): Observable<Category> {
    return this.http.put<Category>(`${this.categoriesUrl}/${id}`, body);
  }

  deleteCategory(id: number): Observable<void> {
    return this.http.delete<void>(`${this.categoriesUrl}/${id}`);
  }
}
