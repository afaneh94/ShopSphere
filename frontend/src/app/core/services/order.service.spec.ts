import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { API, order } from '../../../testing/fixtures';
import { OrderService } from './order.service';

describe('OrderService', () => {
  it('sends the Idempotency-Key header with checkout', () => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    const http = TestBed.inject(HttpTestingController);
    const body = { fullName: 'A', addressLine: 'B', city: 'C', postalCode: '123', country: 'D' };

    TestBed.inject(OrderService).checkout(body, 'key-123').subscribe();

    const request = http.expectOne(`${API}/orders/checkout`);
    expect(request.request.method).toBe('POST');
    expect(request.request.headers.get('Idempotency-Key')).toBe('key-123');
    expect(request.request.body).toEqual(body);
    request.flush(order());
    http.verify();
  });
});
