import { TestBed } from '@angular/core/testing';
import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { csrfHeaderInterceptor } from './csrf.interceptor';

describe('csrfHeaderInterceptor', () => {
  let http: HttpClient;
  let backend: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withInterceptors([csrfHeaderInterceptor])),
        provideHttpClientTesting(),
      ],
    });
    http = TestBed.inject(HttpClient);
    backend = TestBed.inject(HttpTestingController);
  });

  afterEach(() => backend.verify());

  it('adds X-Requested-With to /api requests', () => {
    http.get('/api/me').subscribe();
    const req = backend.expectOne('/api/me');
    expect(req.request.headers.get('X-Requested-With')).toBe('XMLHttpRequest');
    req.flush({});
  });

  it('adds the header to unsafe /api requests too', () => {
    http.post('/api/logs', {}).subscribe();
    const req = backend.expectOne('/api/logs');
    expect(req.request.headers.get('X-Requested-With')).toBe('XMLHttpRequest');
    req.flush({});
  });

  it('does not add the header to static assets', () => {
    http.get('/assets/x').subscribe();
    const req = backend.expectOne('/assets/x');
    expect(req.request.headers.has('X-Requested-With')).toBe(false);
    req.flush({});
  });

  it('does not add the header to absolute external URLs', () => {
    http.get('https://example.com/x').subscribe();
    const req = backend.expectOne('https://example.com/x');
    expect(req.request.headers.has('X-Requested-With')).toBe(false);
    req.flush({});
  });
});
