import { UserManager, WebStorageStateStore, type User, type UserManagerSettings } from 'oidc-client-ts';
import { settings } from '../../settings';

/**
 * Authorisation code flow with PKCE against Keycloak. Tokens and the sign-in state live in session storage, as with the
 * Angular portal: they go when the tab closes and never sit in local storage. The refresh token renews the access token
 * 30 seconds before it expires (no iframe). Holding tokens only in memory needs a back end for the front end (planned).
 */
export const oidcSettings: UserManagerSettings = {
  authority: settings.keycloakAuthority,
  client_id: settings.clientId,
  redirect_uri: window.location.origin,
  post_logout_redirect_uri: window.location.origin,
  response_type: 'code',
  scope: 'openid profile',
  automaticSilentRenew: true,
  accessTokenExpiringNotificationTimeInSeconds: 30,
  userStore: new WebStorageStateStore({ store: window.sessionStorage }),
  stateStore: new WebStorageStateStore({ store: window.sessionStorage }),
};

let manager: UserManager | null = null;

export function userManager(): UserManager {
  return (manager ??= new UserManager(oidcSettings));
}

/** A path inside this app to return to after sign-in; anything else (another origin, `//host`, junk) goes to the start page. */
export function safeReturnTo(state: unknown): string {
  if (typeof state !== 'string' || state.length > 2048) return '/';
  if (!state.startsWith('/') || state.startsWith('//') || state.startsWith('/\\')) return '/';
  return state;
}

function isSignInCallback(url: URL): boolean {
  return url.searchParams.has('state') && (url.searchParams.has('code') || url.searchParams.has('error'));
}

/**
 * Runs before the first render, so no screen flashes signed out: finishes a sign-in that just came back from Keycloak
 * (removing the code from the address) or restores the session of this tab, renewing an expired access token once.
 */
export async function restoreSession(): Promise<User | null> {
  const users = userManager();
  const url = new URL(window.location.href);
  if (isSignInCallback(url)) {
    try {
      const user = await users.signinRedirectCallback();
      window.history.replaceState(null, '', safeReturnTo(user.state));
      return user;
    } catch {
      window.history.replaceState(null, '', '/');
      return null;
    }
  }
  const user = await users.getUser();
  if (user && !user.expired) return user;
  if (user?.refresh_token) {
    try {
      return await users.signinSilent();
    } catch {
      await users.removeUser();
    }
  }
  return null;
}

/** The current access token for API calls, or null when signed out or expired. */
export async function accessToken(): Promise<string | null> {
  const user = await userManager().getUser();
  return user && !user.expired ? user.access_token : null;
}
