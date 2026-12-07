import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import { CheckoutRequest, Order, OrderQuery, OrderStatus, PagedResult, SalesReport } from '../models/api.models';
import { toHttpParams } from './http-params';

@Injectable({ providedIn: 'root' })
export class OrderService {
  private readonly http = inject(HttpClient);
  private readonly ordersUrl = `${environment.apiUrl}/orders`;
  private readonly adminUrl = `${environment.apiUrl}/admin`;

  /**
   * The Idempotency-Key makes the POST safe to retry: the API returns the original order for a repeated
   * key instead of placing a second one.
   */
  checkout(request: CheckoutRequest, idempotencyKey: string): Observable<Order> {
    return this.http.post<Order>(`${this.ordersUrl}/checkout`, request, { headers: { 'Idempotency-Key': idempotencyKey } });
  }

  getMyOrders(query: OrderQuery): Observable<PagedResult<Order>> {
    return this.http.get<PagedResult<Order>>(this.ordersUrl, { params: toHttpParams(query) });
  }

  getOrder(id: number): Observable<Order> {
    return this.http.get<Order>(`${this.ordersUrl}/${id}`);
  }

  getAllOrders(query: OrderQuery): Observable<PagedResult<Order>> {
    return this.http.get<PagedResult<Order>>(`${this.adminUrl}/orders`, { params: toHttpParams(query) });
  }

  updateStatus(id: number, status: OrderStatus): Observable<Order> {
    return this.http.patch<Order>(`${this.adminUrl}/orders/${id}/status`, { status });
  }

  getSalesReport(from: string | null, to: string | null, top = 5): Observable<SalesReport> {
    return this.http.get<SalesReport>(`${this.adminUrl}/reports/sales`, { params: toHttpParams({ from, to, top }) });
  }
}
