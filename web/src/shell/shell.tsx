import { Suspense, useEffect, type ReactNode } from 'react';
import { Link, NavLink } from 'react-router';
import { useCurrentUser } from '../core/auth/auth-context';
import type { CurrentUser } from '../core/auth/current-user';
import { Roles, lookupKeepers, userViewers } from '../core/auth/roles';
import { useLanguage } from '../core/i18n/use-language';

/** The TMT console colours primary actions by the user's service (its role accents); the shell stays navy. */
export function accentFor(user: Pick<CurrentUser, 'hasAnyRole'>): string | null {
  if (user.hasAnyRole([Roles.hospitalCoordinator, Roles.bloodBankOfficer])) return 'hospital';
  if (user.hasAnyRole([Roles.policeOfficer])) return 'police';
  if (user.hasAnyRole([Roles.civilDefenceOfficer])) return 'civil_defense';
  if (user.hasAnyRole([Roles.systemAdmin])) return 'admin';
  return null;
}

/** Navy top bar (MEDAIGENCY | Birzeit University, language, user) and the side navigation, filtered by role. */
export function Shell({ children }: { children: ReactNode }) {
  const user = useCurrentUser();
  const language = useLanguage();
  const { t } = language;
  const accent = accentFor(user);

  useEffect(() => {
    const root = document.documentElement;
    if (accent) root.dataset['accent'] = accent;
    else delete root.dataset['accent'];
  }, [accent]);

  return (
    <>
      <header className="topbar">
        <Link className="brand" to="/">
          <img src="/brand/medaigency-mark.svg" alt="" width={32} height={32} />
          <span className="brand-name">{t('app.name')}</span>
        </Link>
        <span className="org">
          <img src="/brand/bzu-logo-placeholder.svg" alt="" width={32} height={32} />
          <span className="org-name">{t('shell.university')}</span>
        </span>
        <span className="spacer" />
        <button type="button" className="btn" onClick={() => void language.toggle()}>
          {t('shell.switchLanguage')}
        </button>
        {user.isAuthenticated ? (
          <>
            <NavLink className="user" to="/profile">
              {user.name}
            </NavLink>
            <button type="button" className="btn btn-link" onClick={user.logout}>
              {t('shell.logout')}
            </button>
          </>
        ) : (
          <button type="button" className="btn btn-primary" onClick={user.login}>
            {t('shell.login')}
          </button>
        )}
      </header>
      <div className={user.isAuthenticated ? 'layout' : 'layout signed-out'}>
        {user.isAuthenticated && (
          <nav className="sidenav" aria-label={t('shell.navigation')}>
            <NavLink to="/dashboard">{t('nav.dashboard')}</NavLink>
            <NavLink to="/organizations">{t('nav.organizations')}</NavLink>
            {user.hasAnyRole([Roles.orgAdmin]) && <NavLink to="/my-organization">{t('nav.mine')}</NavLink>}
            {user.hasAnyRole([Roles.eocSupervisor]) && <NavLink to="/approvals">{t('nav.approvals')}</NavLink>}
            {user.hasAnyRole(userViewers) && <NavLink to="/users">{t('nav.users')}</NavLink>}
            {user.hasAnyRole(lookupKeepers) && <NavLink to="/lookups">{t('nav.lookups')}</NavLink>}
          </nav>
        )}
        <main className="content">
          <Suspense fallback={<p className="muted" role="status">{t('common.loading')}</p>}>{children}</Suspense>
        </main>
      </div>
    </>
  );
}
