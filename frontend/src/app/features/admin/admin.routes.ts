import { Routes } from '@angular/router';
import { provideCharts, withDefaultRegisterables } from 'ng2-charts';
import { AdminLayoutComponent } from './admin-layout.component';

export const ADMIN_ROUTES: Routes = [
  {
    path: '',
    component: AdminLayoutComponent,
    // Chart.js is registered here so it ships only in the admin chunk.
    providers: [provideCharts(withDefaultRegisterables())],
    children: [
      { path: '', pathMatch: 'full', redirectTo: 'dashboard' },
      {
        path: 'dashboard',
        title: 'Dashboard | ShopSphere Admin',
        loadComponent: () => import('./dashboard/dashboard.component').then(m => m.DashboardComponent)
      },
      {
        path: 'products',
        title: 'Products | ShopSphere Admin',
        loadComponent: () => import('./products/admin-products.component').then(m => m.AdminProductsComponent)
      },
      {
        path: 'products/new',
        title: 'New product | ShopSphere Admin',
        loadComponent: () => import('./products/product-form.component').then(m => m.ProductFormComponent)
      },
      {
        path: 'products/:id',
        title: 'Edit product | ShopSphere Admin',
        loadComponent: () => import('./products/product-form.component').then(m => m.ProductFormComponent)
      },
      {
        path: 'categories',
        title: 'Categories | ShopSphere Admin',
        loadComponent: () => import('./categories/admin-categories.component').then(m => m.AdminCategoriesComponent)
      },
      {
        path: 'orders',
        title: 'Orders | ShopSphere Admin',
        loadComponent: () => import('./orders/admin-orders.component').then(m => m.AdminOrdersComponent)
      }
    ]
  }
];
