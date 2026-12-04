import { HttpClient } from '@angular/common/http';
import { Injectable, inject, signal } from '@angular/core';
import { Observable, catchError, map, of, switchMap, tap, throwError } from 'rxjs';
import { DemoUser, hasRole } from '../data/demo-data';
import { apiError } from './api-error';
import { DEMO_PASSWORD } from './demo-password';

@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly http = inject(HttpClient);
  readonly user = signal<DemoUser | null>(null);
  readonly people = signal<DemoUser[]>([]);

  load(): Observable<DemoUser | null> {
    return this.http.get<DemoUser>('/auth/me').pipe(
      switchMap((user) => this.remember(user)),
      catchError(() => {
        this.user.set(null);
        this.people.set([]);
        return of(null);
      }),
    );
  }

  signIn(email: string, password = DEMO_PASSWORD): Observable<DemoUser> {
    return this.http.post<DemoUser>('/auth/login', { email, password }).pipe(
      switchMap((user) => this.remember(user)),
      catchError((error) => throwError(() => new Error(apiError(error, 'Email or password is incorrect.')))),
    );
  }

  logout(): Observable<void> {
    return this.http.post('/auth/logout', {}).pipe(
      catchError(() => of(null)),
      tap(() => {
        this.user.set(null);
        this.people.set([]);
      }),
      map(() => undefined),
    );
  }

  private remember(user: DemoUser): Observable<DemoUser> {
    this.user.set(user);
    if (!hasRole(user)) {
      this.people.set([]);
      return of(user);
    }
    return this.http.get<DemoUser[]>('/api/v1/users').pipe(
      tap((people) => this.people.set(people)),
      map(() => user),
      catchError(() => of(user)),
    );
  }
}
