import { Injectable, computed, inject } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { OidcSecurityService } from 'angular-auth-oidc-client';
import { of, switchMap } from 'rxjs';

interface AccessTokenPayload {
  preferred_username?: string;
  realm_access?: { roles?: string[] };
}

/** The signed-in user, read from the access token. Hiding UI by role is a convenience; the API enforces access. */
@Injectable({ providedIn: 'root' })
export class CurrentUser {
  private readonly oidc = inject(OidcSecurityService);

  private readonly payload = toSignal(
    this.oidc.isAuthenticated$.pipe(
      switchMap(({ isAuthenticated }) =>
        isAuthenticated ? this.oidc.getPayloadFromAccessToken() : of(null),
      ),
    ),
    { initialValue: null },
  );

  readonly isAuthenticated = computed(() => this.payload() !== null);
  readonly name = computed(() => (this.payload() as AccessTokenPayload | null)?.preferred_username ?? '');
  readonly roles = computed<readonly string[]>(() => (this.payload() as AccessTokenPayload | null)?.realm_access?.roles ?? []);

  hasAnyRole(roles: readonly string[]): boolean {
    return roles.some((role) => this.roles().includes(role));
  }

  login(): void {
    this.oidc.authorize();
  }

  logout(): void {
    this.oidc.logoff().subscribe();
  }
}
