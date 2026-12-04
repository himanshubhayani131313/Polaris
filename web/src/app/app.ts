import { Component, inject } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink, RouterOutlet } from '@angular/router';
import { AuthService } from './core/auth.service';
import { USERS, roleLabel } from './data/demo-data';

@Component({
  selector: 'app-root',
  imports: [RouterOutlet, RouterLink, FormsModule],
  templateUrl: './app.html',
  styleUrl: './app.scss',
})
export class App {
  readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  readonly roleLabel = roleLabel;

  get people() {
    const current = this.auth.user();
    if (current && !USERS.some((person) => person.email === current.email))
      return [current, ...USERS];
    return USERS;
  }

  switchPerson(email: string): void {
    if (email === this.auth.user()?.email) return;
    this.auth.signIn(email).subscribe({
      error: () => this.logout(),
    });
  }

  refresh(): void {
    window.location.reload();
  }

  logout(): void {
    this.auth.logout().subscribe(() => void this.router.navigateByUrl('/login'));
  }
}
