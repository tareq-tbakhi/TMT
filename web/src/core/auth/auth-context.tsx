import type { User } from 'oidc-client-ts';
import { createContext, useContext, useEffect, useMemo, useState, type ReactNode } from 'react';
import { currentUser, type CurrentUser } from './current-user';
import { userManager } from './oidc';

const AuthContext = createContext<CurrentUser | null>(null);

let redirecting = false;

/** Starts sign-in, coming back to `returnTo` (a path in this app) afterwards. Only one redirect runs at a time. */
export function login(returnTo = window.location.pathname + window.location.search): void {
  if (redirecting) return;
  redirecting = true;
  userManager()
    .signinRedirect({ state: returnTo })
    .catch(() => {
      redirecting = false; // Keycloak unreachable: let the next attempt try again.
    });
}

function logout(): void {
  void userManager().signoutRedirect();
}

/** Keeps the signed-in user in step with the OIDC session: renewals, sign-out in this tab, a renewal that failed. */
export function AuthProvider({ initialUser, children }: { initialUser: User | null; children: ReactNode }) {
  const [user, setUser] = useState<User | null>(initialUser);

  useEffect(() => {
    const events = userManager().events;
    const loaded = (next: User) => setUser(next);
    const unloaded = () => setUser(null);
    // A renewal that failed or a token that ran out signs the tab out; the next guarded page starts a new sign-in.
    const drop = () => void userManager().removeUser();
    events.addUserLoaded(loaded);
    events.addUserUnloaded(unloaded);
    events.addSilentRenewError(drop);
    events.addAccessTokenExpired(drop);
    return () => {
      events.removeUserLoaded(loaded);
      events.removeUserUnloaded(unloaded);
      events.removeSilentRenewError(drop);
      events.removeAccessTokenExpired(drop);
    };
  }, []);

  const token = user && !user.expired ? user.access_token : null;
  const value = useMemo(() => currentUser(token, { login: () => login(), logout }), [token]);
  return <AuthContext value={value}>{children}</AuthContext>;
}

/** For tests and stories: a fixed user without an OIDC session. */
export function StaticAuthProvider({ user, children }: { user: CurrentUser; children: ReactNode }) {
  return <AuthContext value={user}>{children}</AuthContext>;
}

export function useCurrentUser(): CurrentUser {
  const user = useContext(AuthContext);
  if (!user) throw new Error('useCurrentUser needs an AuthProvider');
  return user;
}
