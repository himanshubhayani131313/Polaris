import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import { AuthService } from '../core/auth.service';
import { DEMO_PASSWORD } from '../core/demo-password';
import { USERS, roleLabel } from '../data/demo-data';

@Component({
  selector: 'app-login',
  imports: [FormsModule],
  template: `
    <section class="login">
      <div class="login-copy">
        <p class="eyebrow">Acme Rockets · sample plant</p>
        <h1>Corrective Action Requests</h1>
        <p>A defect is found on the line. Quality stops it spreading, finds the cause, and a manager checks the fix before it can close.</p>
        <div class="card credentials">
          <h2>Demo credentials</h2>
          <p>Every sample person uses the same password.</p>
          <p class="password"><span>Password</span> <strong>{{ demoPassword }}</strong></p>
          <ul>
            @for (user of people; track user.id) {
              <li>
                <span>{{ user.email }}</span>
                <span>{{ roleLabel(user.roles) }}</span>
              </li>
            }
          </ul>
        </div>
      </div>
      <div class="card login-card">
        <h2>Sign in</h2>
        <form class="login-form" (submit)="$event.preventDefault(); submit()">
          <label>
            Email
            <input [(ngModel)]="email" name="email" autocomplete="username" />
          </label>
          <label>
            Password
            <input [(ngModel)]="password" name="password" type="text" autocomplete="current-password" />
          </label>
          <button type="submit" class="primary">Sign in</button>
        </form>
        @if (error()) {
          <p class="error">{{ error() }}</p>
        }
        <h2>Or pick a person</h2>
        @for (user of people; track user.id) {
          <button type="button" class="person" (click)="choose(user.email)">
            <strong>{{ user.displayName }}</strong>
            <span>{{ roleLabel(user.roles) }}</span>
            <span>{{ user.email }}</span>
          </button>
        }
      </div>
    </section>
  `,
})
export class LoginPage {
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  readonly people = USERS;
  readonly roleLabel = roleLabel;
  readonly demoPassword = DEMO_PASSWORD;
  readonly error = signal('');
  email = 'himanshubhayani1313@gmail.com';
  password = DEMO_PASSWORD;

  submit(): void {
    this.error.set('');
    this.auth.signIn(this.email, this.password).subscribe({
      next: () => void this.router.navigateByUrl('/dashboard'),
      error: (error: Error) => this.error.set(error.message),
    });
  }

  choose(email: string): void {
    this.error.set('');
    this.auth.signIn(email).subscribe({
      next: () => void this.router.navigateByUrl('/dashboard'),
      error: (error: Error) => this.error.set(error.message),
    });
  }
}
