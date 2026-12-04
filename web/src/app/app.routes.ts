import { CanActivateFn, Router, Routes } from '@angular/router';
import { inject } from '@angular/core';
import { AuthService } from './core/auth.service';
import { LoginPage } from './pages/login';
import { DashboardPage } from './pages/dashboard';
import { CarListPage } from './pages/car-list';
import { CarDetailPage } from './pages/car-detail';

const authGuard: CanActivateFn = () => {
  const auth = inject(AuthService);
  return auth.user() ? true : inject(Router).createUrlTree(['/login']);
};

export const routes: Routes = [
  { path: 'login', component: LoginPage },
  { path: 'dashboard', component: DashboardPage, canActivate: [authGuard] },
  { path: 'cars', component: CarListPage, canActivate: [authGuard] },
  {
    path: 'cars/new',
    pathMatch: 'full',
    redirectTo: () => inject(Router).createUrlTree(['/cars'], { queryParams: { new: '1' } }),
  },
  { path: 'cars/:id', component: CarDetailPage, canActivate: [authGuard] },
  { path: '', pathMatch: 'full', redirectTo: 'dashboard' },
];
