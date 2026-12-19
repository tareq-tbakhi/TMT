interface AccessTokenPayload {
  preferred_username?: string;
  realm_access?: { roles?: string[] };
}

/** The claims the portal reads from the access token (Keycloak puts realm roles there, not in the ID token). */
export function readAccessToken(token: string | null | undefined): AccessTokenPayload | null {
  const part = token?.split('.')[1];
  if (!part) return null;
  try {
    const base64 = part.replace(/-/g, '+').replace(/_/g, '/').padEnd(Math.ceil(part.length / 4) * 4, '=');
    const bytes = Uint8Array.from(atob(base64), (c) => c.charCodeAt(0));
    const value: unknown = JSON.parse(new TextDecoder().decode(bytes));
    return value && typeof value === 'object' ? (value as AccessTokenPayload) : null;
  } catch {
    return null;
  }
}

/** The signed-in user. Hiding UI by role is a convenience; the API enforces access. */
export interface CurrentUser {
  isAuthenticated: boolean;
  name: string;
  roles: readonly string[];
  hasAnyRole(roles: readonly string[]): boolean;
  login(): void;
  logout(): void;
}

export function currentUser(token: string | null, actions: Pick<CurrentUser, 'login' | 'logout'>): CurrentUser {
  const payload = token ? readAccessToken(token) : null;
  const roles = payload?.realm_access?.roles ?? [];
  return {
    isAuthenticated: payload !== null,
    name: payload?.preferred_username ?? '',
    roles,
    hasAnyRole: (wanted) => wanted.some((role) => roles.includes(role)),
    ...actions,
  };
}
