import { useEffect, type ReactNode } from 'react';
import { Navigate, useLocation } from 'react-router';
import { useLanguage } from '../i18n/use-language';
import { login as startLogin, useCurrentUser } from './auth-context';

/**
 * Route guard: a signed-out visitor is sent to sign in and brought back to this page; a signed-in user without one of
 * the roles goes to the forbidden page. The page's code is fetched only once the guard lets the user through.
 */
export function RequireRoles({ roles, children, login = startLogin }: { roles: readonly string[]; children: ReactNode; login?: (returnTo: string) => void }) {
  const user = useCurrentUser();
  const location = useLocation();
  const { t } = useLanguage();
  const returnTo = location.pathname + location.search;

  useEffect(() => {
    if (!user.isAuthenticated) login(returnTo);
  }, [user.isAuthenticated, login, returnTo]);

  if (!user.isAuthenticated) return <p className="muted" role="status">{t('common.loading')}</p>;
  if (!user.hasAnyRole(roles)) return <Navigate to="/forbidden" replace />;
  return children;
}
