import { CanActivateFn, Router, Routes } from '@angular/router';
import { inject } from '@angular/core';
import { AuthService } from './core/auth.service';
import { LoginPage } from './pages/login';
import { PlaceholderPage } from './pages/placeholder';

const authGuard: CanActivateFn = () => {
  const auth = inject(AuthService);
  return auth.user() ? true : inject(Router).createUrlTree(['/login']);
};

export const routes: Routes = [
  { path: 'login', component: LoginPage },
  {
    path: 'dashboard',
    component: PlaceholderPage,
    canActivate: [authGuard],
    data: {
      title: 'Dashboard',
      note: 'Person 2 builds the status, severity, and overdue counts here.',
    },
  },
  {
    path: 'cars',
    component: PlaceholderPage,
    canActivate: [authGuard],
    data: { title: 'CARs', note: 'Person 2 builds the filterable list here.' },
  },
  {
    path: 'cars/new',
    component: PlaceholderPage,
    canActivate: [authGuard],
    data: { title: 'New CAR', note: 'Person 2 builds the draft form here.' },
  },
  {
    path: 'cars/:id',
    component: PlaceholderPage,
    canActivate: [authGuard],
    data: {
      title: 'CAR detail',
      note: 'Person 2 builds the step panel, history, and the buttons the current role is allowed to press.',
    },
  },
  { path: '', pathMatch: 'full', redirectTo: 'dashboard' },
];
