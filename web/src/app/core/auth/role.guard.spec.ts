import { TestBed } from '@angular/core/testing';
import { ActivatedRouteSnapshot, Router, RouterStateSnapshot, UrlTree, provideRouter } from '@angular/router';
import { CurrentUser } from './current-user';
import { roleGuard } from './role.guard';

describe('roleGuard', () => {
  const run = (userRoles: string[], required: string[]) => {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        { provide: CurrentUser, useValue: { hasAnyRole: (roles: readonly string[]) => roles.some((r) => userRoles.includes(r)) } },
      ],
    });
    return TestBed.runInInjectionContext(() =>
      roleGuard(required)({} as ActivatedRouteSnapshot, {} as RouterStateSnapshot),
    );
  };

  it('allows a user with one of the roles', () => {
    expect(run(['eoc-supervisor'], ['eoc-supervisor', 'system-admin'])).toBe(true);
  });

  it('sends a user without the roles to the forbidden page', () => {
    const result = run(['volunteer'], ['eoc-supervisor']);
    expect(result instanceof UrlTree).toBe(true);
    expect(TestBed.inject(Router).serializeUrl(result as UrlTree)).toBe('/forbidden');
  });
});
