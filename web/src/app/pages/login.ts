import { Component, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { AuthService } from '../core/auth.service';
import { USERS, roleLabel } from '../data/demo-data';

@Component({
  selector: 'app-login',
  template: `
    <section class="login">
      <div class="login-copy">
        <p class="eyebrow">Acme Rockets · sample plant</p>
        <h1>Corrective Action Requests</h1>
        <p>A defect is found on the line. Quality stops it spreading, finds the cause, and a manager checks the fix before it can close.</p>
        <p>This screen uses the sample people. Nothing is sent to a server.</p>
      </div>
      <div class="card login-card">
        <h2>Sign in as</h2>
        @for (user of people; track user.id) {
          <button type="button" class="person" (click)="choose(user.email)">
            <strong>{{ user.displayName }}</strong>
            <span>{{ roleLabel(user.roles) }}</span>
            <span>{{ user.email }}</span>
          </button>
        }
        @if (error()) {
          <p class="error">{{ error() }}</p>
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
  readonly error = signal('');

  choose(email: string): void {
    const user = this.auth.signIn(email);
    if (!user) {
      this.error.set('Email or password is incorrect.');
      return;
    }
    void this.router.navigateByUrl('/dashboard');
  }
}
