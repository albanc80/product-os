import { HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { IdentityService } from './identity.service';

/**
 * Attaches the dev-auth headers the API's DevAuthenticationHandler understands
 * (X-Dev-User / X-Dev-Roles) so the SPA can exercise RBAC without a real tenant.
 * Only applied to same-origin API calls.
 */
export const devAuthInterceptor: HttpInterceptorFn = (req, next) => {
  if (!req.url.startsWith('/api')) {
    return next(req);
  }
  const identity = inject(IdentityService).identity();
  return next(
    req.clone({
      setHeaders: {
        'X-Dev-User': identity.user,
        'X-Dev-Roles': identity.role
      }
    })
  );
};
