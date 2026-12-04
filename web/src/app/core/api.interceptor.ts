import { HttpInterceptorFn } from '@angular/common/http';

export const apiInterceptor: HttpInterceptorFn = (req, next) =>
  next(req.clone({ withCredentials: true, setHeaders: { 'X-Requested-With': 'CAR', 'Cache-Control': 'no-cache' } }));
