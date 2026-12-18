import { HttpInterceptorFn } from '@angular/common/http';

/**
 * Every API call carries a custom header. Browsers never add it to a cross-site form post or image request,
 * so the server can require it on unsafe methods as CSRF protection (see Features/Security).
 */
export const csrfHeaderInterceptor: HttpInterceptorFn = (req, next) =>
  req.url.startsWith('/api/') ? next(req.clone({ setHeaders: { 'X-Requested-With': 'XMLHttpRequest' } })) : next(req);
