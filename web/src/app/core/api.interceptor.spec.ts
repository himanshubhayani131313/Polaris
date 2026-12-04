import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { HttpClient } from '@angular/common/http';
import { TOKEN_KEY } from './auth.service';
import { apiInterceptor } from './api.interceptor';

describe('apiInterceptor', () => {
  let http: HttpClient;
  let backend: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(withInterceptors([apiInterceptor])), provideHttpClientTesting()],
    });
    http = TestBed.inject(HttpClient);
    backend = TestBed.inject(HttpTestingController);
    sessionStorage.removeItem(TOKEN_KEY);
  });

  afterEach(() => {
    backend.verify();
    sessionStorage.removeItem(TOKEN_KEY);
  });

  it('sends the bearer token and the CAR header', () => {
    sessionStorage.setItem(TOKEN_KEY, 'demo-token');

    http.get('/api/v1/cars').subscribe();

    const request = backend.expectOne('/api/v1/cars');
    expect(request.request.headers.get('Authorization')).toBe('Bearer demo-token');
    expect(request.request.headers.get('X-Requested-With')).toBe('CAR');
    expect(request.request.headers.get('Cache-Control')).toBe('no-cache');
    request.flush([]);
  });

  it('omits the bearer token when nobody is signed in', () => {
    http.get('/auth/me').subscribe();

    const request = backend.expectOne('/auth/me');
    expect(request.request.headers.has('Authorization')).toBeFalse();
    request.flush({});
  });
});
