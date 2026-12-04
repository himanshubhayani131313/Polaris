import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';
import { of, throwError } from 'rxjs';
import { AuthService } from '../core/auth.service';
import { DEMO_PASSWORD } from '../core/demo-password';
import { LoginPage } from './login';

describe('LoginPage', () => {
  let fixture: ComponentFixture<LoginPage>;
  let signIn: jasmine.Spy;
  let navigateByUrl: jasmine.Spy;

  beforeEach(async () => {
    signIn = jasmine.createSpy('signIn').and.returnValue(of({ id: '1', email: 'a@x', displayName: 'A', roles: ['Car.Initiator'] }));
    navigateByUrl = jasmine.createSpy('navigateByUrl').and.resolveTo(true);
    await TestBed.configureTestingModule({
      imports: [LoginPage],
      providers: [
        { provide: AuthService, useValue: { signIn } },
        { provide: Router, useValue: { navigateByUrl } },
      ],
    }).compileComponents();
    fixture = TestBed.createComponent(LoginPage);
    fixture.detectChanges();
  });

  it('shows the sample emails and the shared password', () => {
    const text = fixture.nativeElement.textContent as string;
    expect(text).toContain('himanshubhayani1313@gmail.com');
    expect(text).toContain('skraamkumar@gmail.com');
    expect(text).toContain('janarthananmanick93@gmail.com');
    expect(text).toContain(DEMO_PASSWORD);
    expect(fixture.componentInstance.email).toBe('himanshubhayani1313@gmail.com');
  });

  it('signs in with the typed email and password', () => {
    fixture.componentInstance.email = 'owner-a@acme.test';
    fixture.componentInstance.password = 'typed-password';

    fixture.componentInstance.submit();

    expect(signIn).toHaveBeenCalledWith('owner-a@acme.test', 'typed-password');
    expect(navigateByUrl).toHaveBeenCalledWith('/dashboard');
  });

  it('a person button uses the shared password', () => {
    fixture.componentInstance.choose('skraamkumar@gmail.com');

    expect(signIn).toHaveBeenCalledWith('skraamkumar@gmail.com');
  });

  it('shows the sign-in error', () => {
    signIn.and.returnValue(throwError(() => new Error('Email or password is incorrect.')));

    fixture.componentInstance.submit();
    fixture.detectChanges();

    expect(fixture.nativeElement.textContent).toContain('Email or password is incorrect.');
  });
});
