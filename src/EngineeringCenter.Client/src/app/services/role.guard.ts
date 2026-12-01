import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { session } from './session';

// Usage in routes: canActivate: [roleGuard], data: { roles: ['Admin', 'Engineer'] }
export const roleGuard: CanActivateFn = (route) => {
  const router = inject(Router);
  if (!localStorage.getItem('token')) return router.createUrlTree(['/login']);
  const roles: string[] = route.data?.['roles'] ?? [];
  if (roles.length === 0 || roles.includes(session.role)) return true;
  return router.createUrlTree([session.home]);
};
