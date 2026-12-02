import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { session } from './session';

// Usage in routes: canActivate: [roleGuard], data: { roles: ['Admin', 'Engineer'] }
export const roleGuard: CanActivateFn = (route) => {
  const router = inject(Router);
  if (!localStorage.getItem('token')) return router.createUrlTree(['/login']);
  const roles: string[] = route.data?.['roles'] ?? [];
  const module: string | undefined = route.data?.['module'];
  const roleOk = roles.length === 0 || roles.includes(session.role);
  const moduleOk = !module || session.hasModule(module);          // a feature the owner switched off is closed even by typing its address
  if (roleOk && moduleOk) return true;
  return router.createUrlTree([session.home]);
};
