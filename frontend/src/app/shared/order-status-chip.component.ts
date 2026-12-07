import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { OrderStatus } from '../core/models/api.models';

@Component({
  selector: 'app-order-status-chip',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `<span class="status-chip" [class]="'status-chip status-' + status().toLowerCase()">{{ status() }}</span>`
})
export class OrderStatusChipComponent {
  readonly status = input.required<OrderStatus>();
}
