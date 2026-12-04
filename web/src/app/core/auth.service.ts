import { Injectable, signal } from '@angular/core';
import { Observable, of } from 'rxjs';
import { DemoUser, USERS } from '../data/demo-data';

const USER_KEY = 'car.static.user';

@Injectable({ providedIn: 'root' })
export class AuthService {
  readonly user = signal<DemoUser | null>(null);

  load(): Observable<DemoUser | null> {
    const raw = sessionStorage.getItem(USER_KEY);
    const user = raw ? USERS.find((item) => item.email === raw) ?? null : null;
    this.user.set(user);
    return of(user);
  }

  signIn(email: string): DemoUser | null {
    const user = USERS.find((item) => item.email.toLowerCase() === email.trim().toLowerCase()) ?? null;
    this.user.set(user);
    if (user) sessionStorage.setItem(USER_KEY, user.email);
    else sessionStorage.removeItem(USER_KEY);
    return user;
  }

  logout(): void {
    this.user.set(null);
    sessionStorage.removeItem(USER_KEY);
  }
}
