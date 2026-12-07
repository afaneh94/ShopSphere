import { ChangeDetectionStrategy, Component } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';
import { MatTabsModule } from '@angular/material/tabs';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';

@Component({
  selector: 'app-admin-layout',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterOutlet, RouterLink, RouterLinkActive, MatTabsModule, MatIconModule],
  template: `
    <nav mat-tab-nav-bar [tabPanel]="panel" class="admin-nav">
      @for (link of links; track link.path) {
        <a mat-tab-link [routerLink]="link.path" routerLinkActive #rla="routerLinkActive" [active]="rla.isActive">
          <mat-icon>{{ link.icon }}</mat-icon>&nbsp;{{ link.label }}
        </a>
      }
    </nav>
    <mat-tab-nav-panel #panel>
      <router-outlet />
    </mat-tab-nav-panel>
  `,
  styles: `.admin-nav { margin-bottom: 24px; }`
})
export class AdminLayoutComponent {
  protected readonly links = [
    { path: 'dashboard', label: 'Dashboard', icon: 'insights' },
    { path: 'products', label: 'Products', icon: 'inventory_2' },
    { path: 'categories', label: 'Categories', icon: 'category' },
    { path: 'orders', label: 'Orders', icon: 'local_shipping' }
  ];
}
