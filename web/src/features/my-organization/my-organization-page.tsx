import { useQuery } from '@tanstack/react-query';
import { useMemo, useState } from 'react';
import { Link } from 'react-router';
import { useApi } from '../../core/api/api-context';
import { keys } from '../../core/api/queries';
import { useLanguage } from '../../core/i18n/use-language';
import type { Organization } from '../organizations/organization.models';
import './my-organization-page.css';

/** The admin's own organisation is the one whose parent is outside the list; it comes first. */
export function ownFirst(list: readonly Organization[]): Organization[] {
  const ids = new Set(list.map((o) => o.id));
  const inside = (o: Organization) => Number(!!o.parentId && ids.has(o.parentId));
  return [...list].sort((a, b) => inside(a) - inside(b));
}

/**
 * The stakeholder's own workspace: an organisation admin keeps its organisation (and the units below it) up to date,
 * manages its users, and sees which requested changes wait for the EOC Supervisor.
 */
export default function MyOrganizationPage() {
  const api = useApi();
  const language = useLanguage();
  const { t } = language;
  const organizations = useQuery({ queryKey: keys.mine, queryFn: () => api.organizations.mine() });
  const ordered = useMemo(() => ownFirst(organizations.data ?? []), [organizations.data]);
  const [chosenId, setChosenId] = useState<string | null>(null);
  const selected = ordered.find((o) => o.id === chosenId) ?? ordered[0] ?? null;

  return (
    <div className="page mine-page">
      <header className="page-header">
        <div>
          <h1>{t('mine.title')}</h1>
          <p>{t('mine.subtitle')}</p>
        </div>
      </header>

      {organizations.isError ? (
        <p className="error" role="alert">{t('common.loadError')}</p>
      ) : organizations.isPending ? (
        <p className="muted">{t('common.loading')}</p>
      ) : ordered.length === 0 ? (
        <p className="muted">{t('mine.none')}</p>
      ) : (
        <>
          {ordered.length > 1 && (
            <section className="card">
              <div className="field">
                <label htmlFor="unit">{t('users.organization')}</label>
                <select id="unit" value={selected?.id ?? ''} onChange={(e) => setChosenId(e.target.value)}>
                  {ordered.map((organization) => (
                    <option key={organization.id} value={organization.id}>
                      {organization.name}
                    </option>
                  ))}
                </select>
              </div>
            </section>
          )}

          {selected && (
            <>
              {selected.pendingChange ? (
                <p className="notice" role="status">
                  {t('mine.pending')} {language.date(selected.pendingChange.requestedAt)}.
                </p>
              ) : selected.changeRejectionReason ? (
                <p className="notice warning" role="status">
                  {t('mine.rejected')} {selected.changeRejectionReason}
                </p>
              ) : null}
              {selected.status !== 'Approved' && (
                <p className="notice warning" role="status">
                  {t('mine.notApproved')}
                </p>
              )}

              <section className="card">
                <h2>{selected.name}</h2>
                {selected.nameAr && (
                  <p className="muted" dir="rtl">
                    {selected.nameAr}
                  </p>
                )}
                <p className="brief">{selected.briefDescription || t('mine.noBrief')}</p>
                <div className="facts">
                  <div>
                    <span className="label">{t('org.hours')}</span>
                    <strong>{language.label('hours', selected.hours)}</strong>
                  </div>
                  <div>
                    <span className="label">{t('dash.offers')}</span>
                    <strong>{selected.offerings.length}</strong>
                  </div>
                  <div>
                    <span className="label">{t('org.coverage')}</span>
                    <strong>{selected.coverage.length}</strong>
                  </div>
                  <div>
                    <span className="label">{t('org.sites')}</span>
                    <strong>{selected.sites.length + (selected.latitude !== null ? 1 : 0)}</strong>
                  </div>
                  <div>
                    <span className="label">{t('org.userAccounts')}</span>
                    <strong>{selected.permissions?.maxUsers}</strong>
                  </div>
                </div>
                <dl>
                  <dt className="label">{t('org.contact')}</dt>
                  <dd>
                    {selected.contactName} · <span dir="ltr">{selected.contactPhone}</span>
                  </dd>
                  {selected.changedAt && (
                    <>
                      <dt className="label">{t('mine.updated')}</dt>
                      <dd>{language.date(selected.changedAt)}</dd>
                    </>
                  )}
                </dl>
                <div className="row-actions start">
                  {selected.status === 'Approved' ? (
                    <Link className="btn btn-primary" to={`/my-organization/${encodeURIComponent(selected.id)}/edit`}>
                      {t('org.edit')}
                    </Link>
                  ) : (
                    <a className="btn btn-primary" aria-disabled="true">
                      {t('org.edit')}
                    </a>
                  )}
                  <Link className="btn" to={`/users?organizationId=${encodeURIComponent(selected.id)}`}>
                    {t('nav.users')}
                  </Link>
                </div>
              </section>
            </>
          )}
        </>
      )}
    </div>
  );
}
