import { AuthResponse, Cart, Order, Product, User } from '../app/core/models/api.models';

export const API = 'http://localhost:5102/api/v1';

export const customer: User = { id: 2, email: 'customer@test.local', fullName: 'Test Customer', role: 'Customer' };
export const admin: User = { id: 1, email: 'admin@test.local', fullName: 'Admin', role: 'Admin' };

const inOneWeek = () => new Date(Date.now() + 7 * 24 * 3600 * 1000).toISOString();

export function authResponse(overrides: Partial<AuthResponse> = {}): AuthResponse {
  return {
    accessToken: 'access-1',
    accessTokenExpiresAt: new Date(Date.now() + 15 * 60 * 1000).toISOString(),
    refreshToken: 'refresh-1',
    refreshTokenExpiresAt: inOneWeek(),
    user: customer,
    ...overrides
  };
}

/** Puts a session into localStorage the way AuthService persists it. */
export function storeSession(user: User = customer, accessToken = 'access-1', refreshToken = 'refresh-1'): void {
  localStorage.setItem('shopsphere.auth', JSON.stringify({ accessToken, refreshToken, refreshTokenExpiresAt: inOneWeek(), user }));
}

export function product(overrides: Partial<Product> = {}): Product {
  return {
    id: 7, name: 'Mechanical Keyboard', slug: 'mechanical-keyboard', description: 'Clicky', price: 89.5, stock: 12,
    imageUrl: 'https://img.test/k.png', isActive: true, categoryId: 1, categoryName: 'Electronics',
    createdAt: '2026-01-01T00:00:00Z', rowVersion: 'AAAAAAAAB9E=', ...overrides
  };
}

export function cart(overrides: Partial<Cart> = {}): Cart {
  return {
    items: [{ productId: 7, productName: 'Mechanical Keyboard', imageUrl: 'x', unitPrice: 89.5, quantity: 2, availableStock: 12, lineTotal: 179 }],
    totalQuantity: 2,
    subtotal: 179,
    ...overrides
  };
}

export function order(overrides: Partial<Order> = {}): Order {
  return {
    id: 42, orderNumber: 'SS-20261207-ABCD1234', status: 'Pending', totalAmount: 179, createdAt: '2026-12-07T10:00:00Z',
    updatedAt: null, customerEmail: customer.email,
    shippingAddress: { fullName: 'Test Customer', addressLine: '1 Main St', city: 'Town', postalCode: '12345', country: 'Land' },
    items: [], allowedNextStatuses: ['Paid', 'Cancelled'], ...overrides
  };
}
