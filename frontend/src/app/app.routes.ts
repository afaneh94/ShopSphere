import { Routes } from '@angular/router';
import { authGuard, guestGuard, roleGuard } from './core/guards/auth.guards';

export const routes: Routes = [
  { path: '', pathMatch: 'full', redirectTo: 'products' },
  {
    path: 'products',
    title: 'Shop | ShopSphere',
    loadComponent: () => import('./features/catalog/product-list.component').then(m => m.ProductListComponent)
  },
  {
    path: 'products/:id',
    title: 'Product | ShopSphere',
    loadComponent: () => import('./features/catalog/product-detail.component').then(m => m.ProductDetailComponent)
  },
  {
    path: 'login',
    title: 'Sign in | ShopSphere',
    canActivate: [guestGuard],
    loadComponent: () => import('./features/auth/login.component').then(m => m.LoginComponent)
  },
  {
    path: 'register',
    title: 'Create account | ShopSphere',
    canActivate: [guestGuard],
    loadComponent: () => import('./features/auth/register.component').then(m => m.RegisterComponent)
  },
  {
    path: 'cart',
    title: 'Cart | ShopSphere',
    canActivate: [authGuard],
    loadComponent: () => import('./features/cart/cart.component').then(m => m.CartComponent)
  },
  {
    path: 'checkout',
    title: 'Checkout | ShopSphere',
    canActivate: [authGuard],
    loadComponent: () => import('./features/checkout/checkout.component').then(m => m.CheckoutComponent)
  },
  {
    path: 'orders',
    title: 'My orders | ShopSphere',
    canActivate: [authGuard],
    loadComponent: () => import('./features/orders/order-history.component').then(m => m.OrderHistoryComponent)
  },
  {
    // The whole admin area is a separate lazy-loaded chunk, only fetched for admins.
    path: 'admin',
    canActivate: [roleGuard('Admin')],
    loadChildren: () => import('./features/admin/admin.routes').then(m => m.ADMIN_ROUTES)
  },
  { path: '**', redirectTo: 'products' }
];
