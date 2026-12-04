import { Component, inject } from '@angular/core';
import { Router, RouterLink, RouterOutlet } from '@angular/router';
import { AuthService } from './core/auth.service';
import { CarStore } from './data/car-store';
import { USERS, roleLabel } from './data/demo-data';

@Component({
  selector: 'app-root',
  imports: [RouterOutlet, RouterLink],
  templateUrl: './app.html',
  styleUrl: './app.scss',
})
export class App {
  readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  private readonly store = inject(CarStore);
  readonly people = USERS;
  readonly roleLabel = roleLabel;

  switchPerson(email: string): void {
    this.auth.signIn(email);
  }

  reset(): void {
    this.store.reset();
    void this.router.navigateByUrl('/dashboard');
  }

  logout(): void {
    this.auth.logout();
    void this.router.navigateByUrl('/login');
  }
}
