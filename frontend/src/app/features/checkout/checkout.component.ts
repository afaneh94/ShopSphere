import { CurrencyPipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, OnInit, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatDividerModule } from '@angular/material/divider';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { RouterLink } from '@angular/router';
import { finalize } from 'rxjs';
import { Order } from '../../core/models/api.models';
import { AuthService } from '../../core/services/auth.service';
import { CartService } from '../../core/services/cart.service';
import { OrderService } from '../../core/services/order.service';

@Component({
  selector: 'app-checkout',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [CurrencyPipe, ReactiveFormsModule, RouterLink, MatCardModule, MatFormFieldModule, MatInputModule, MatButtonModule, MatIconModule, MatDividerModule, MatProgressBarModule],
  template: `
    @if (placedOrder(); as order) {
      <div class="center-state">
        <mat-icon class="success-icon">check_circle</mat-icon>
        <h1>Thank you for your order!</h1>
        <p>Order <strong>{{ order.orderNumber }}</strong> for {{ order.totalAmount | currency }} has been placed.</p>
        <p class="muted">This is a demo store: no payment was taken. An admin can mark the order as paid.</p>
        <div class="actions">
          <a mat-flat-button routerLink="/orders">View my orders</a>
          <a mat-button routerLink="/products">Continue shopping</a>
        </div>
      </div>
    } @else {
      <div class="page-header"><h1>Checkout</h1></div>

      @if (cart.isEmpty()) {
        <div class="center-state">
          <p>Your cart is empty.</p>
          <a mat-flat-button routerLink="/products">Browse products</a>
        </div>
      } @else {
        <div class="layout">
          <mat-card appearance="outlined">
            @if (submitting()) { <mat-progress-bar mode="indeterminate" /> }
            <mat-card-header><mat-card-title>Shipping address</mat-card-title></mat-card-header>
            <mat-card-content>
              <form [formGroup]="form" (ngSubmit)="placeOrder()" id="checkout-form">
                <mat-form-field appearance="outline" class="full-width">
                  <mat-label>Full name</mat-label>
                  <input matInput formControlName="fullName" autocomplete="name" />
                  @if (form.controls.fullName.invalid) { <mat-error>Full name is required</mat-error> }
                </mat-form-field>
                <mat-form-field appearance="outline" class="full-width">
                  <mat-label>Address</mat-label>
                  <input matInput formControlName="addressLine" autocomplete="street-address" />
                  @if (form.controls.addressLine.invalid) { <mat-error>Address is required</mat-error> }
                </mat-form-field>
                <div class="row">
                  <mat-form-field appearance="outline">
                    <mat-label>City</mat-label>
                    <input matInput formControlName="city" autocomplete="address-level2" />
                    @if (form.controls.city.invalid) { <mat-error>City is required</mat-error> }
                  </mat-form-field>
                  <mat-form-field appearance="outline">
                    <mat-label>Postal code</mat-label>
                    <input matInput formControlName="postalCode" autocomplete="postal-code" />
                    @if (form.controls.postalCode.hasError('pattern')) { <mat-error>3-10 letters, digits or dashes</mat-error> }
                    @else if (form.controls.postalCode.invalid) { <mat-error>Postal code is required</mat-error> }
                  </mat-form-field>
                </div>
                <mat-form-field appearance="outline" class="full-width">
                  <mat-label>Country</mat-label>
                  <input matInput formControlName="country" autocomplete="country-name" />
                  @if (form.controls.country.invalid) { <mat-error>Country is required</mat-error> }
                </mat-form-field>
              </form>
              <p class="muted notice"><mat-icon inline>info</mat-icon> Payment is simulated, no card details are collected.</p>
            </mat-card-content>
          </mat-card>

          <mat-card appearance="outlined">
            <mat-card-header><mat-card-title>Order summary</mat-card-title></mat-card-header>
            <mat-card-content>
              @for (item of cart.items(); track item.productId) {
                <div class="summary-line">
                  <span>{{ item.quantity }} × {{ item.productName }}</span>
                  <span>{{ item.lineTotal | currency }}</span>
                </div>
              }
              <mat-divider />
              <div class="summary-line total"><span>Total</span><span class="price">{{ cart.subtotal() | currency }}</span></div>
            </mat-card-content>
            <mat-card-actions>
              <button mat-flat-button type="submit" form="checkout-form" class="full-width" [disabled]="submitting()">
                Place order
              </button>
            </mat-card-actions>
          </mat-card>
        </div>
      }
    }
  `,
  styles: `
    .layout { display: grid; grid-template-columns: minmax(0, 3fr) minmax(280px, 2fr); gap: 24px; align-items: start; }
    form { margin-top: 16px; }
    .row { display: grid; grid-template-columns: 1fr 1fr; gap: 12px; }
    .summary-line { display: flex; justify-content: space-between; gap: 12px; margin: 10px 0; }
    .total { font-size: 18px; font-weight: 500; }
    .notice { display: flex; align-items: center; gap: 6px; font-size: 13px; }
    .success-icon { font-size: 64px; width: 64px; height: 64px; color: #11602b; }
    .actions { display: flex; gap: 12px; }
    @media (max-width: 800px) { .layout { grid-template-columns: 1fr; } }
  `
})
export class CheckoutComponent implements OnInit {
  private readonly fb = inject(FormBuilder);
  private readonly orders = inject(OrderService);
  private readonly auth = inject(AuthService);
  protected readonly cart = inject(CartService);

  protected readonly submitting = signal(false);
  protected readonly placedOrder = signal<Order | null>(null);

  /**
   * One key per checkout attempt. It survives retries of the same attempt (double click, timeout), so the
   * API can deduplicate them, and is only renewed once the server gave a definitive answer.
   */
  private idempotencyKey = crypto.randomUUID();

  protected readonly form = this.fb.nonNullable.group({
    fullName: ['', [Validators.required, Validators.maxLength(100)]],
    addressLine: ['', [Validators.required, Validators.maxLength(200)]],
    city: ['', [Validators.required, Validators.maxLength(100)]],
    postalCode: ['', [Validators.required, Validators.pattern(/^[A-Za-z0-9 -]{3,10}$/)]],
    country: ['', [Validators.required, Validators.maxLength(100)]]
  });

  ngOnInit(): void {
    this.form.patchValue({ fullName: this.auth.currentUser()?.fullName ?? '' });
    this.cart.load().subscribe(); // make sure prices/stock are fresh before placing the order
  }

  placeOrder(): void {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }
    this.submitting.set(true);
    this.orders.checkout(this.form.getRawValue(), this.idempotencyKey)
      .pipe(finalize(() => this.submitting.set(false)))
      .subscribe({
        next: order => {
          this.cart.reset();
          this.placedOrder.set(order);
        },
        error: (err: HttpErrorResponse) => {
          // Network failure (status 0): the order may or may not exist, so keep the key and let the user retry safely.
          if (err.status !== 0) this.idempotencyKey = crypto.randomUUID();
          // 409 = stock changed concurrently, 400 = insufficient stock: refresh the cart so the user sees current numbers.
          if (err.status === 409 || err.status === 400) this.cart.load().subscribe();
        }
      });
  }
}

