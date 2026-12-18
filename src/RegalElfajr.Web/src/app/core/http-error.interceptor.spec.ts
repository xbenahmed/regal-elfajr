import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { authErrorText } from './auth-errors';
import { httpErrorInterceptor, silentHttpContext } from './http-error.interceptor';
import { ToastService } from './toast.service';

describe('httpErrorInterceptor', () => {
  let http: HttpClient;
  let backend: HttpTestingController;
  let toast: ToastService;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(withInterceptors([httpErrorInterceptor])), provideHttpClientTesting()],
    });
    http = TestBed.inject(HttpClient);
    backend = TestBed.inject(HttpTestingController);
    toast = TestBed.inject(ToastService);
  });

  afterEach(() => backend.verify());

  it('toasts on 5xx errors for /api requests', () => {
    http.get('/api/groups/mine').subscribe({ error: () => undefined });
    backend.expectOne('/api/groups/mine').flush(null, { status: 500, statusText: 'Server Error' });
    expect(toast.message()).toBe(authErrorText('error'));
  });

  it('toasts offline message on status 0 network failures', () => {
    http.get('/api/groups/mine').subscribe({ error: () => undefined });
    backend.expectOne('/api/groups/mine').error(new ProgressEvent('error'));
    expect(toast.message()).toBe(authErrorText('offline'));
  });

  it('does not toast when the request opts out with silentHttpContext', () => {
    http.post('/api/sync', {}, { context: silentHttpContext() }).subscribe({ error: () => undefined });
    backend.expectOne('/api/sync').flush(null, { status: 503, statusText: 'Unavailable' });
    expect(toast.message()).toBeNull();
  });

  it('does not toast on 4xx client errors', () => {
    http.post('/api/auth/login', {}).subscribe({ error: () => undefined });
    backend.expectOne('/api/auth/login').flush({ code: 'invalid_credentials' }, { status: 401, statusText: 'Unauthorized' });
    expect(toast.message()).toBeNull();
  });
});
