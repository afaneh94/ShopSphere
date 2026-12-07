import { CurrencyPipe, DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, OnInit, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatButtonToggleModule } from '@angular/material/button-toggle';
import { MatCardModule } from '@angular/material/card';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatTableModule } from '@angular/material/table';
import { ChartConfiguration } from 'chart.js';
import { BaseChartDirective } from 'ng2-charts';
import { SalesReport } from '../../../core/models/api.models';
import { OrderService } from '../../../core/services/order.service';
import { OrderStatusChipComponent } from '../../../shared/order-status-chip.component';

@Component({
  selector: 'app-dashboard',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [CurrencyPipe, DatePipe, FormsModule, MatCardModule, MatButtonModule, MatButtonToggleModule, MatIconModule, MatProgressBarModule, MatTableModule, BaseChartDirective, OrderStatusChipComponent],
  templateUrl: './dashboard.component.html',
  styleUrl: './dashboard.component.scss'
})
export class DashboardComponent implements OnInit {
  private readonly orders = inject(OrderService);

  protected readonly rangeDays = signal(30);
  protected readonly report = signal<SalesReport | null>(null);
  protected readonly loading = signal(false);

  protected readonly revenueChart = computed<ChartConfiguration<'bar'>['data']>(() => {
    const daily = this.report()?.dailySales ?? [];
    return {
      labels: daily.map(d => d.date.slice(5)), // MM-DD
      datasets: [{ data: daily.map(d => d.revenue), label: 'Revenue', backgroundColor: '#3f7fd6', borderRadius: 4 }]
    };
  });

  protected readonly topProductsChart = computed<ChartConfiguration<'bar'>['data']>(() => {
    const top = this.report()?.topProducts ?? [];
    return {
      labels: top.map(p => p.productName),
      datasets: [{ data: top.map(p => p.revenue), label: 'Revenue', backgroundColor: '#6a4fc7', borderRadius: 4 }]
    };
  });

  protected readonly revenueOptions: ChartConfiguration<'bar'>['options'] = {
    responsive: true,
    maintainAspectRatio: false,
    plugins: { legend: { display: false } },
    scales: { y: { beginAtZero: true, ticks: { callback: value => `$${value}` } } }
  };

  protected readonly topOptions: ChartConfiguration<'bar'>['options'] = {
    indexAxis: 'y',
    responsive: true,
    maintainAspectRatio: false,
    plugins: { legend: { display: false } },
    scales: { x: { beginAtZero: true } }
  };

  protected readonly recentColumns = ['orderNumber', 'createdAt', 'customerEmail', 'itemCount', 'status', 'totalAmount'];

  ngOnInit(): void {
    this.load();
  }

  setRange(days: number): void {
    this.rangeDays.set(days);
    this.load();
  }

  private load(): void {
    const to = new Date();
    const from = new Date(to);
    from.setUTCDate(to.getUTCDate() - (this.rangeDays() - 1));

    this.loading.set(true);
    this.orders.getSalesReport(isoDate(from), isoDate(to), 5).subscribe({
      next: report => { this.report.set(report); this.loading.set(false); },
      error: () => this.loading.set(false)
    });
  }
}

function isoDate(d: Date): string {
  return d.toISOString().slice(0, 10);
}
