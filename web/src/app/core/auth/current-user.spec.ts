import { TestBed } from '@angular/core/testing';
import { OidcSecurityService } from 'angular-auth-oidc-client';
import { BehaviorSubject, of } from 'rxjs';
import { authConfig } from './auth.config';
import { CurrentUser } from './current-user';

describe('CurrentUser', () => {
  const setup = (payload: object | null) => {
    const authenticated = new BehaviorSubject({ isAuthenticated: payload !== null });
    TestBed.configureTestingModule({
      providers: [
        {
          provide: OidcSecurityService,
          useValue: { isAuthenticated$: authenticated, getPayloadFromAccessToken: () => of(payload) },
        },
      ],
    });
    return TestBed.inject(CurrentUser);
  };

  it('reads the name and realm roles from the access token', () => {
    const user = setup({ preferred_username: 'rana', realm_access: { roles: ['eoc-supervisor', 'volunteer'] } });

    expect(user.isAuthenticated()).toBe(true);
    expect(user.name()).toBe('rana');
    expect(user.hasAnyRole(['system-admin', 'eoc-supervisor'])).toBe(true);
    expect(user.hasAnyRole(['system-admin'])).toBe(false);
  });

  it('has no roles when signed out', () => {
    const user = setup(null);

    expect(user.isAuthenticated()).toBe(false);
    expect(user.roles()).toEqual([]);
    expect(user.hasAnyRole(['volunteer'])).toBe(false);
  });

  it('has no roles when the token carries none', () => {
    expect(setup({ preferred_username: 'rana' }).roles()).toEqual([]);
  });
});

describe('authConfig', () => {
  it('sends the token only to calls under /api/', () => {
    const config = Array.isArray(authConfig.config) ? authConfig.config[0] : authConfig.config;
    expect(config?.secureRoutes).toEqual(['/api/']);
  });
});
