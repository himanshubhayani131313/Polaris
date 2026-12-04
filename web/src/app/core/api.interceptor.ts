import { HttpInterceptorFn } from '@angular/common/http';

import { TOKEN_KEY } from './auth.service';

export const apiInterceptor: HttpInterceptorFn = (req, next) => {
  const headers: Record<string, string> = { 'X-Requested-With': 'CAR', 'Cache-Control': 'no-cache' };
  const token = sessionStorage.getItem(TOKEN_KEY);
  if (token) headers['Authorization'] = `Bearer ${token}`;
  return next(req.clone({ setHeaders: headers }));
};
