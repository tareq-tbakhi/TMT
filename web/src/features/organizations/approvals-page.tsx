import { useQuery, useQueryClient } from '@tanstack/react-query';
import { useMemo, useState } from 'react';
import { useApi } from '../../core/api/api-context';
import { keys, useActiveLookups } from '../../core/api/queries';
import { useLanguage } from '../../core/i18n/use-language';
import { ReasonDialog } from '../../shared/reason-dialog';
import { changeDiff, settleChange } from './approval-diff';
import { lookupName } from './lookups.api';
import { useOrganizationDecisions } from './organization-decisions';
import type { Offering, Organization } from './organization.models';

/** EOC Supervisor's queue: vet each pending organisation, then approve or reject it; and accept or reject change requests. */
export default function ApprovalsPage() {
  const api = useApi();
  const queryClient = useQueryClient();
  const language = useLanguage();
  const { t } = language;
  const lookups = useActiveLookups();

  /** The queue in full: pending registrations and waiting change requests. */
  const organizations = useQuery({ queryKey: keys.review, queryFn: () => api.organizations.review() });
  /** Parents' names come from the light list. */
  const all = useQuery({ queryKey: keys.organizations(), queryFn: () => api.organizations.list() });
  const names = useMemo(() => new Map((all.data ?? []).map((o) => [o.id, o.name])), [all.data]);
  const decisions = useOrganizationDecisions<Organization>(keys.review);

  const pending = (organizations.data ?? []).filter((o) => o.status === 'Pending');
  const changes = (organizations.data ?? []).filter((o) => o.pendingChange);

  const service = (offering: Offering) => {
    const kind = offering.kind ? lookupName(lookups, 'ServiceKind', offering.kind, (l) => language.pick(l)) : '';
    return `${language.label('capability', offering.capability)}${kind ? ' · ' + kind : ''}: ${offering.description}`;
  };

  const [changeBusy, setChangeBusy] = useState(false);
  const [rejecting, setRejecting] = useState<Organization | null>(null);
  const [rejectingChange, setRejectingChange] = useState<Organization | null>(null);

  const sendChange = (organization: Organization, decision: 'approve' | 'reject', reason: string | null) => {
    if (changeBusy) return;
    setChangeBusy(true);
    decisions.setError(null);
    api.organizations.decideChange(organization.id, decision, reason).then(
      () => {
        setChangeBusy(false);
        queryClient.setQueryData<Organization[]>(keys.review, (items) => items?.map((o) => (o.id === organization.id ? settleChange(o, decision, reason) : o)));
      },
      (failure: unknown) => {
        setChangeBusy(false);
        decisions.setError(language.error(failure));
      },
    );
  };

  const parentName = (organization: Organization) => (organization.parentId && names.get(organization.parentId)) || t('org.noParent');

  return (
    <div className="page">
      <header className="page-header">
        <div>
          <h1>{t('approvals.title')}</h1>
          <p>{t('approvals.subtitle')}</p>
        </div>
      </header>

      {decisions.error && (
        <p className="error" role="alert">
          {decisions.error}
        </p>
      )}

      {organizations.isError ? (
        <p className="error" role="alert">{t('common.loadError')}</p>
      ) : organizations.data ? (
        <>
          <div className="stack">
            {pending.map((organization) => (
              <article key={organization.id} className="card">
                <h2>
                  {organization.name}
                  {organization.nameAr && (
                    <>
                      {' '}
                      · <span dir="rtl">{organization.nameAr}</span>
                    </>
                  )}
                </h2>
                <p>{organization.briefDescription}</p>
                <dl>
                  <dt className="label">{t('org.type')}</dt>
                  <dd>{language.label('type', organization.type)}</dd>
                  <dt className="label">{t('org.parent')}</dt>
                  <dd>{parentName(organization)}</dd>
                  <dt className="label">{t('org.capabilities')}</dt>
                  <dd>{language.list('capability', organization.capabilities) || t('org.notGiven')}</dd>
                  <dt className="label">{t('org.coverage')}</dt>
                  <dd>{language.list('gov', organization.coverage)}</dd>
                  <dt className="label">{t('org.contact')}</dt>
                  <dd>
                    {organization.contactName}
                    <br />
                    <span dir="ltr">{organization.contactPhone}</span> · <span dir="ltr">{organization.contactEmail}</span>
                  </dd>
                  <dt className="label">{t('org.registrationNumber')}</dt>
                  <dd>{organization.registrationNumber ?? t('org.notGiven')}</dd>
                  <dt className="label">{t('org.registeredAt')}</dt>
                  <dd>{language.date(organization.registeredAt)}</dd>
                </dl>
                <footer className="buttons">
                  <button className="btn btn-danger" type="button" disabled={!!decisions.busy} onClick={() => setRejecting(organization)}>
                    {t('org.reject')}
                  </button>
                  <button className="btn btn-primary" type="button" disabled={!!decisions.busy} onClick={() => decisions.run(organization, 'approve')}>
                    {t('org.approve')}
                  </button>
                </footer>
              </article>
            ))}
            {pending.length === 0 && <p className="muted">{t('approvals.empty')}</p>}
          </div>

          <h2 className="section-title">{t('approvals.changes')}</h2>
          <div className="stack">
            {changes.map((organization) => {
              const d = changeDiff(organization, service);
              const asked = organization.pendingChange!;
              return (
                <article key={organization.id} className="card">
                  <h2>{organization.name}</h2>
                  <p className="muted">
                    {t('approvals.requestedAt')} {language.date(asked.requestedAt)}
                  </p>
                  <dl>
                    {d.added.length > 0 && (
                      <>
                        <dt className="label">{t('approvals.servicesAdded')}</dt>
                        <dd>
                          {d.added.map((s, i) => (
                            <div key={i}>{s}</div>
                          ))}
                        </dd>
                      </>
                    )}
                    {d.removed.length > 0 && (
                      <>
                        <dt className="label">{t('approvals.servicesRemoved')}</dt>
                        <dd>
                          {d.removed.map((s, i) => (
                            <div key={i}>{s}</div>
                          ))}
                        </dd>
                      </>
                    )}
                    {d.addedGov.length > 0 && (
                      <>
                        <dt className="label">{t('approvals.coverageAdded')}</dt>
                        <dd>{language.list('gov', d.addedGov)}</dd>
                      </>
                    )}
                    {d.removedGov.length > 0 && (
                      <>
                        <dt className="label">{t('approvals.coverageRemoved')}</dt>
                        <dd>{language.list('gov', d.removedGov)}</dd>
                      </>
                    )}
                    {asked.permissions && (
                      <>
                        <dt className="label">{t('approvals.permissionsAsked')}</dt>
                        <dd>
                          {language.list('module', asked.permissions.modules)} · {language.label('sensitivity', asked.permissions.sensitivity)} · {asked.permissions.maxUsers}{' '}
                          {t('org.userAccounts')}
                          <br />
                          {language.list('gov', asked.permissions.regions)}
                        </dd>
                      </>
                    )}
                  </dl>
                  <footer className="buttons">
                    <button className="btn btn-danger" type="button" disabled={changeBusy} onClick={() => setRejectingChange(organization)}>
                      {t('org.reject')}
                    </button>
                    <button className="btn btn-primary" type="button" disabled={changeBusy} onClick={() => sendChange(organization, 'approve', null)}>
                      {t('approvals.approveChange')}
                    </button>
                  </footer>
                </article>
              );
            })}
            {changes.length === 0 && <p className="muted">{t('approvals.noChanges')}</p>}
          </div>
        </>
      ) : (
        <p className="muted">{t('common.loading')}</p>
      )}

      <ReasonDialog
        open={rejecting !== null}
        title={t('org.rejectTitle')}
        confirmLabel={t('org.reject')}
        onConfirm={(reason) => rejecting && decisions.run(rejecting, 'reject', reason)}
        onClose={() => setRejecting(null)}
      />
      <ReasonDialog
        open={rejectingChange !== null}
        title={t('approvals.rejectChangeTitle')}
        confirmLabel={t('org.reject')}
        onConfirm={(reason) => rejectingChange && sendChange(rejectingChange, 'reject', reason)}
        onClose={() => setRejectingChange(null)}
      />
    </div>
  );
}
