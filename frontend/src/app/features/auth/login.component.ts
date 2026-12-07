import { ChangeDetectionStrategy, Component, inject, input, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { Router, RouterLink } from '@angular/router';
import { finalize } from 'rxjs';
import { AuthService } from '../../core/services/auth.service';
import { NotificationService } from '../../core/services/notification.service';

@Component({
  selector: 'app-login',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ReactiveFormsModule, RouterLink, MatCardModule, MatFormFieldModule, MatInputModule, MatButtonModule, MatIconModule, MatProgressBarModule],
  styleUrl: './auth-form.scss',
  template: `
    <mat-card appearance="outlined">
      @if (loading()) { <mat-progress-bar mode="indeterminate" /> }
      <mat-card-header>
        <mat-card-title>Sign in</mat-card-title>
        <mat-card-subtitle>Welcome back to ShopSphere</mat-card-subtitle>
      </mat-card-header>
      <mat-card-content>
        <form [formGroup]="form" (ngSubmit)="submit()">
          <mat-form-field appearance="outline">
            <mat-label>Email</mat-label>
            <input matInput type="email" formControlName="email" autocomplete="username" />
            <mat-icon matSuffix>mail</mat-icon>
            @if (form.controls.email.hasError('required')) { <mat-error>Email is required</mat-error> }
            @else if (form.controls.email.hasError('email')) { <mat-error>Enter a valid email</mat-error> }
          </mat-form-field>

          <mat-form-field appearance="outline">
            <mat-label>Password</mat-label>
            <input matInput [type]="hidePassword() ? 'password' : 'text'" formControlName="password" autocomplete="current-password" />
            <button mat-icon-button matSuffix type="button" (click)="hidePassword.set(!hidePassword())" aria-label="Toggle password visibility">
              <mat-icon>{{ hidePassword() ? 'visibility_off' : 'visibility' }}</mat-icon>
            </button>
            @if (form.controls.password.hasError('required')) { <mat-error>Password is required</mat-error> }
          </mat-form-field>

          <button mat-flat-button type="submit" [disabled]="loading()">Sign in</button>
        </form>

        <div class="demo-hint">
          <strong>Demo accounts</strong><br />
          Customer: <code>customer&#64;shopsphere.dev</code> / <code>Customer123!</code>
          <button mat-button type="button" (click)="fillDemo('customer')">Use</button><br />
          Admin: <code>admin&#64;shopsphere.dev</code> / <code>Admin123!</code>
          <button mat-button type="button" (click)="fillDemo('admin')">Use</button>
        </div>

        <p class="footer-link">New here? <a routerLink="/register">Create an account</a></p>
      </mat-card-content>
    </mat-card>
  `
})
export class LoginComponent {
  private readonly fb = inject(FormBuilder);
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  private readonly notify = inject(NotificationService);

  /** Bound from the query string via withComponentInputBinding(). */
  readonly returnUrl = input<string>();

  protected readonly loading = signal(false);
  protected readonly hidePassword = signal(true);

  protected readonly form = this.fb.nonNullable.group({
    email: ['', [Validators.required, Validators.email]],
    password: ['', Validators.required]
  });

  fillDemo(kind: 'customer' | 'admin'): void {
    this.form.setValue(kind === 'admin'
      ? { email: 'admin@shopsphere.dev', password: 'Admin123!' }
      : { email: 'customer@shopsphere.dev', password: 'Customer123!' });
  }

  submit(): void {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }
    this.loading.set(true);
    this.auth.login(this.form.getRawValue())
      .pipe(finalize(() => this.loading.set(false)))
      .subscribe(res => {
        this.notify.success(`Welcome back, ${res.user.fullName}!`);
        const fallback = res.user.role === 'Admin' ? '/admin' : '/products';
        void this.router.navigateByUrl(this.returnUrl() || fallback);
      });
  }
}
