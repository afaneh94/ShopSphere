import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideNoopAnimations } from '@angular/platform-browser/animations';
import { Router, provideRouter } from '@angular/router';
import { of } from 'rxjs';
import { AuthService } from '../../core/services/auth.service';
import { NotificationService } from '../../core/services/notification.service';
import { admin, authResponse, customer } from '../../../testing/fixtures';
import { LoginComponent } from './login.component';

describe('LoginComponent', () => {
  let fixture: ComponentFixture<LoginComponent>;
  let auth: jasmine.SpyObj<AuthService>;
  let navigate: jasmine.Spy;

  beforeEach(() => {
    auth = jasmine.createSpyObj<AuthService>('AuthService', ['login']);
    TestBed.configureTestingModule({
      imports: [LoginComponent],
      providers: [
        provideRouter([]),
        provideNoopAnimations(),
        { provide: AuthService, useValue: auth },
        { provide: NotificationService, useValue: jasmine.createSpyObj('NotificationService', ['success', 'error']) }
      ]
    });
    navigate = spyOn(TestBed.inject(Router), 'navigateByUrl').and.resolveTo(true);
    fixture = TestBed.createComponent(LoginComponent);
    fixture.detectChanges();
  });

  const submit = () => (fixture.nativeElement as HTMLElement).querySelector<HTMLButtonElement>('button[type="submit"]')!.click();

  it('does not call the API while the form is invalid', () => {
    submit();
    expect(auth.login).not.toHaveBeenCalled();
  });

  it('signs in and goes to the return URL', () => {
    auth.login.and.returnValue(of(authResponse({ user: customer })));
    fixture.componentRef.setInput('returnUrl', '/checkout');
    fixture.componentInstance.fillDemo('customer');

    submit();

    expect(auth.login).toHaveBeenCalledWith({ email: 'customer@shopsphere.dev', password: 'Customer123!' });
    expect(navigate).toHaveBeenCalledWith('/checkout');
  });

  it('sends admins to the dashboard when there is no return URL', () => {
    auth.login.and.returnValue(of(authResponse({ user: admin })));
    fixture.componentInstance.fillDemo('admin');

    submit();

    expect(navigate).toHaveBeenCalledWith('/admin');
  });
});
