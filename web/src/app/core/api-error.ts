import { HttpErrorResponse } from '@angular/common/http';

export function apiError(error: unknown, fallback = 'The request failed.'): string {
  if (error instanceof HttpErrorResponse) {
    const body = error.error as { title?: string; detail?: string } | string | null;
    if (body && typeof body === 'object') return body.detail || body.title || fallback;
    if (typeof body === 'string' && body.trim()) return body;
    if (error.status === 401) return 'Sign in again.';
    if (error.status === 403) return 'You cannot do that.';
  }
  return fallback;
}
