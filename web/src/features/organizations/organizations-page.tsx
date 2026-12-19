import { useQuery, useQueryClient } from '@tanstack/react-query';
import { Fragment, useMemo, useState } from 'react';
import { Link } from 'react-router';
import { useApi } from '../../core/api/api-context';
import { keys, useActiveLookups } from '../../core/api/queries';
import { useCurrentUser } from '../../core/auth/auth-context';
import { Roles, organizationManagers, userViewers } from '../../core/auth/roles';
import { useLanguage, type Language } from '../../core/i18n/use-language';
import type { TranslationKey } from '../../core/i18n/translations';
import { ReasonDialog } from '../../shared/reason-dialog';
import { lookupName, type LookupKind } from './lookups.api';
import { useOrganizationDecisions } from './organization-decisions';
import { buildTree, type TreeNode } from './organization-tree';
import { applyDecision, type Contact, type Organization, type OrganizationSummary } from './organization.models';
import './organizations-page.css';

export default function OrganizationsPage() {
  const api = useApi();
  const queryClient = useQueryClient();
  const user = useCurrentUser();
  const language = useLanguage();
  const { t } = language;
  const lookups = useActiveLookups();

  const listKey = keys.organizations();
  const organizations = useQuery({ queryKey: listKey, queryFn: () => api.organizations.list() });
  const tree = useMemo(() => buildTree(organizations.data ?? []), [organizations.data]);
  const [selectedId, setSelectedId] = useState<string | null>(null);
  const decisions = useOrganizationDecisions<OrganizationSummary>(listKey);

  /** The full profile of the selected organisation; the list carries only what the tree needs. */
  const details = useQuery({
    queryKey: keys.organization(selectedId ?? ''),
    queryFn: () => api.organizations.get(selectedId!),
    enabled: !!selectedId,
  });
  const selected = details.data?.id === selectedId ? details.data : null;
  /** Incidents this organisation was proposed or requested for. */
  const organizationIncidents = useQuery({
    queryKey: keys.incidents({ organizationId: selectedId ?? '' }),
    queryFn: () => api.incidents.list({ organizationId: selectedId! }),
    enabled: !!selectedId,
  });
  const parentName = organizations.data?.find((o) => o.id === selected?.parentId)?.name ?? null;

  const canManage = user.hasAnyRole(organizationManagers);
  const canDecide = user.hasAnyRole([Roles.eocSupervisor]);
  const canSeeUsers = user.hasAnyRole(userViewers);
  const [suspending, setSuspending] = useState(false);

  const name = (kind: LookupKind, code: string | null) => lookupName(lookups, kind, code, (l) => language.pick(l));

  const decide = (decision: 'approve' | 'suspend' | 'reinstate', reason: string | null = null) => {
    if (!selected) return;
    decisions.run(selected, decision, reason, () =>
      queryClient.setQueryData<Organization>(keys.organization(selected.id), (current) => (current ? applyDecision(current, decision, reason) : current)),
    );
  };

  const choose = (id: string) => {
    setSelectedId(id);
    decisions.setError(null);
  };

  return (
    <div className="page organizations-page">
      <header className="page-header">
        <div>
          <h1>{t('org.title')}</h1>
          <p>{t('org.subtitle')}</p>
        </div>
        {canManage && (
          <Link className="btn btn-primary actions" to="/organizations/new">
            {t('org.register')}
          </Link>
        )}
      </header>

      {organizations.isError ? (
        <p className="error" role="alert">{t('common.loadError')}</p>
      ) : organizations.data ? (
        <div className="split">
          <section className="card" aria-label={t('org.title')}>
            {tree.length === 0 ? (
              <p className="muted">{t('org.empty')}</p>
            ) : (
              <Branch nodes={tree} root selectedId={selectedId} onSelect={choose} language={language} />
            )}
          </section>

          <section className="card" aria-live="polite">
            {selected ? (
              <>
                <h2>{selected.name}</h2>
                {selected.nameAr && (
                  <p className="name-ar" dir="rtl">
                    {selected.nameAr}
                  </p>
                )}
                {selected.briefDescription && <p className="brief">{selected.briefDescription}</p>}
                {selected.briefDescriptionAr && (
                  <p className="brief" dir="rtl">
                    {selected.briefDescriptionAr}
                  </p>
                )}
                <dl>
                  <dt className="label">{t('org.type')}</dt>
                  <dd>{language.label('type', selected.type)}</dd>
                  <dt className="label">{t('org.status')}</dt>
                  <dd>
                    <span className={`badge badge-${selected.status}`}>{language.label('status', selected.status)}</span>
                  </dd>
                  {selected.statusReason && (
                    <>
                      <dt className="label">{t('org.statusReason')}</dt>
                      <dd>{selected.statusReason}</dd>
                    </>
                  )}
                  <dt className="label">{t('org.parent')}</dt>
                  <dd>{parentName ?? t('org.noParent')}</dd>
                  {selected.description && (
                    <>
                      <dt className="label">{t('org.description')}</dt>
                      <dd className="prewrap">{selected.description}</dd>
                    </>
                  )}
                  <dt className="label">{t('org.hours')}</dt>
                  <dd>
                    {language.label('hours', selected.hours)}
                    {selected.activation && <> · {selected.activation}</>}
                    {selected.responseMinutes !== null && (
                      <>
                        {' '}
                        · {selected.responseMinutes} {t('org.minutes')}
                      </>
                    )}
                  </dd>
                  {selected.languages.length > 0 && (
                    <>
                      <dt className="label">{t('org.languages')}</dt>
                      <dd>{language.list('lang', selected.languages)}</dd>
                    </>
                  )}
                  <dt className="label">{t('org.capabilities')}</dt>
                  <dd className="chips">
                    {selected.capabilities.map((capability) => (
                      <span key={capability} className="badge badge-Approved">
                        {language.label('capability', capability)}
                      </span>
                    ))}
                  </dd>
                  <dt className="label">{t('org.coverage')}</dt>
                  <dd>{language.list('gov', selected.coverage)}</dd>
                  <dt className="label">{t('org.contact')}</dt>
                  <dd>
                    <ContactLines contact={{ name: selected.contactName, phone: selected.contactPhone, email: selected.contactEmail }} />
                  </dd>
                  <dt className="label">{t('org.location')}</dt>
                  <dd>
                    {selected.latitude !== null && selected.longitude !== null ? (
                      <span dir="ltr">
                        {selected.latitude}, {selected.longitude}
                      </span>
                    ) : (
                      <span className="muted">{t('reason.no-location')}</span>
                    )}
                  </dd>
                  {selected.offerings.length > 0 && (
                    <>
                      <dt className="label">{t('dash.offers')}</dt>
                      <dd>
                        {selected.offerings.map((offering, index) => (
                          <div key={index}>
                            <strong>{offering.kind ? name('ServiceKind', offering.kind) : language.label('capability', offering.capability)}</strong>: {offering.description}
                            {offering.capacity !== null && (
                              <>
                                {' '}
                                · {offering.capacity} {name('CapacityUnit', offering.unit)}
                              </>
                            )}
                          </div>
                        ))}
                      </dd>
                    </>
                  )}
                  {selected.sites.length > 0 && (
                    <>
                      <dt className="label">{t('org.sites')}</dt>
                      <dd>
                        {selected.sites.map((site, index) => (
                          <div key={index}>
                            {site.name}
                            {site.hours && <> · {site.hours}</>}
                          </div>
                        ))}
                      </dd>
                    </>
                  )}
                  <dt className="label">{t('wizard.fieldWork')}</dt>
                  <dd>
                    {selected.fieldWork.inField ? (
                      <>
                        {t('org.inFieldYes')}
                        {selected.fieldWork.teamTypes.map((code) => (
                          <Fragment key={code}> · {name('TeamType', code)}</Fragment>
                        ))}
                        {selected.fieldWork.staff !== null && (
                          <>
                            {' '}
                            · {selected.fieldWork.staff} {t('org.people')}
                          </>
                        )}
                        {selected.fieldWork.mobileUnits !== null && (
                          <>
                            {' '}
                            · {selected.fieldWork.mobileUnits} {t('org.mobileUnits')}
                          </>
                        )}
                      </>
                    ) : (
                      t('org.inFieldNo')
                    )}
                  </dd>
                  {(
                    [
                      ['org.adminContact', selected.adminContact],
                      ['org.escalationContact', selected.escalationContact],
                    ] as [TranslationKey, Contact | null][]
                  ).map(([key, contact]) =>
                    contact ? (
                      <Fragment key={key}>
                        <dt className="label">{t(key)}</dt>
                        <dd>
                          <ContactLines contact={contact} />
                        </dd>
                      </Fragment>
                    ) : null,
                  )}
                  {selected.permissions && (
                    <>
                      <dt className="label">{t('wizard.permissions')}</dt>
                      <dd>
                        {language.list('module', selected.permissions.modules)} · {language.label('sensitivity', selected.permissions.sensitivity)} ·{' '}
                        {selected.permissions.maxUsers} {t('org.userAccounts')}
                        <br />
                        {language.list('gov', selected.permissions.regions)}
                        <br />
                        <span className="muted">{t('wizard.notEnforced')}</span>
                      </dd>
                    </>
                  )}
                  <dt className="label">{t('org.registeredAt')}</dt>
                  <dd>{language.date(selected.registeredAt)}</dd>
                  <dt className="label">{t('org.incidents')}</dt>
                  <dd>
                    {(organizationIncidents.data ?? []).map((incident) => (
                      <div key={incident.id}>
                        <Link to="/dashboard">{incident.number}</Link> · {incident.title} · {language.label('incidentStatus', incident.status)}
                      </div>
                    ))}
                    {(organizationIncidents.data ?? []).length === 0 && <span className="muted">{t('dash.noIncidents')}</span>}
                  </dd>
                </dl>
                <div className="row-actions start">
                  {canManage && (
                    <Link className="btn" to={`/organizations/${encodeURIComponent(selected.id)}/edit`}>
                      {t('org.edit')}
                    </Link>
                  )}
                  {canSeeUsers && (
                    <Link className="btn" to={`/users?organizationId=${encodeURIComponent(selected.id)}`}>
                      {t('org.users')}
                    </Link>
                  )}
                </div>
                {canDecide && selected.status === 'Pending' && (
                  <button className="btn btn-primary" type="button" disabled={!!decisions.busy} onClick={() => decide('approve')}>
                    {t('org.approve')}
                  </button>
                )}
                {canDecide && selected.status === 'Approved' && (
                  <button className="btn btn-danger" type="button" disabled={!!decisions.busy} onClick={() => setSuspending(true)}>
                    {t('org.suspend')}
                  </button>
                )}
                {canDecide && selected.status === 'Suspended' && (
                  <button className="btn btn-primary" type="button" disabled={!!decisions.busy} onClick={() => decide('reinstate')}>
                    {t('org.reinstate')}
                  </button>
                )}
                {decisions.error && (
                  <p className="error" role="alert">
                    {decisions.error}
                  </p>
                )}
              </>
            ) : details.isError ? (
              <p className="error" role="alert">{t('common.loadError')}</p>
            ) : selectedId ? (
              <p className="muted">{t('common.loading')}</p>
            ) : (
              <p className="muted">{t('org.selectHint')}</p>
            )}
          </section>
        </div>
      ) : (
        <p className="muted">{t('common.loading')}</p>
      )}

      <ReasonDialog
        open={suspending}
        title={t('org.suspendTitle')}
        confirmLabel={t('org.suspend')}
        onConfirm={(reason) => decide('suspend', reason)}
        onClose={() => setSuspending(false)}
      />
    </div>
  );
}

function ContactLines({ contact }: { contact: Contact }) {
  return (
    <>
      {contact.name}
      <br />
      <span dir="ltr">{contact.phone}</span> · <span dir="ltr">{contact.email}</span>
    </>
  );
}

function Branch({ nodes, root = false, selectedId, onSelect, language }: { nodes: TreeNode[]; root?: boolean; selectedId: string | null; onSelect: (id: string) => void; language: Language }) {
  return (
    <ul className={root ? 'tree root' : 'tree'}>
      {nodes.map((node) => (
        <li key={node.organization.id}>
          <button type="button" className={selectedId === node.organization.id ? 'node active' : 'node'} aria-current={selectedId === node.organization.id || undefined} onClick={() => onSelect(node.organization.id)}>
            <span>{node.organization.name}</span>
            <span className="muted">{language.label('type', node.organization.type)}</span>
            <span className={`badge badge-${node.organization.status}`}>{language.label('status', node.organization.status)}</span>
          </button>
          {node.children.length > 0 && <Branch nodes={node.children} selectedId={selectedId} onSelect={onSelect} language={language} />}
        </li>
      ))}
    </ul>
  );
}
