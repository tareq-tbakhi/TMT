import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { CurrentUser } from './current-user';

/** Lets the route open only for users holding at least one of the roles; others go to the forbidden page. */
export const roleGuard = (roles: readonly string[]): CanActivateFn => () =>
  inject(CurrentUser).hasAnyRole(roles) || inject(Router).createUrlTree(['/forbidden']);
