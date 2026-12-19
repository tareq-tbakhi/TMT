import { useQuery, useQueryClient } from '@tanstack/react-query';
import { useMemo, useState } from 'react';
import { useApi } from '../../core/api/api-context';
import { keys } from '../../core/api/queries';
import { useCurrentUser } from '../../core/auth/auth-context';
import { incidentCoordinators, incidentReporters } from '../../core/auth/roles';
import { useLanguage, type Language } from '../../core/i18n/use-language';
import { LazyMap } from '../../shared/map/lazy-map';
import type { MapMarker, MapPoint } from '../../shared/map/map-types';
import { ReasonDialog } from '../../shared/reason-dialog';
import { parseRouterOutput, severityTones, type Incident, type IncidentDetail, type Severity } from '../incidents/incident.models';
import './dashboard-page.css';

type Panel = 'list' | 'report';

/** The console's slate for what is not an incident (--t-sev-undetermined). */
const organizationTone = '#4b5a72';
const severities: Severity[] = ['Critical', 'High', 'Medium', 'Low'];

/** A router reason in words: `{value}` is the governorate for coverage reasons, the raw value otherwise. */
export function reasonText(language: Language, code: string, value: string): string {
  const text = language.tOr(`reason.${code}`, code);
  const shown = code === 'covers' || code === 'outside-coverage' ? language.label('gov', value) : value;
  return text.replace('{value}', shown);
}

function assignmentFor(incident: Incident, organizationId: string, capability: string) {
  return incident.assignments.find((a) => a.organizationId === organizationId && a.capability === capability) ?? null;
}

const isLive = (incident: Incident) => incident.status === 'Open' || incident.status === 'Active';

/** Common operating picture: organisations and incidents on a street map, reporting, the router's proposals and the coordinator's decisions. */
export default function DashboardPage() {
  const api = useApi();
  const queryClient = useQueryClient();
  const user = useCurrentUser();
  const language = useLanguage();
  const { t } = language;

  const canReport = user.hasAnyRole(incidentReporters);
  const canCoordinate = user.hasAnyRole(incidentCoordinators);

  const organizations = useQuery({ queryKey: keys.organizations('Approved'), queryFn: () => api.organizations.list('Approved') });
  const incidentsKey = keys.incidents();
  const incidents = useQuery({ queryKey: incidentsKey, queryFn: () => api.incidents.list() });

  const [panel, setPanel] = useState<Panel>('list');
  const [selectedId, setSelectedId] = useState<string | null>(null);
  const selectedIncidentId = selectedId && incidents.data?.some((i) => i.id === selectedId) ? selectedId : null;
  const detail = useQuery({
    queryKey: keys.incident(selectedIncidentId ?? ''),
    queryFn: () => api.incidents.get(selectedIncidentId!),
    enabled: !!selectedIncidentId,
  });
  const shown = selectedIncidentId && detail.data?.incident.id === selectedIncidentId ? detail.data : null;

  const selectedOrganization = organizations.data?.find((o) => o.id === selectedId) ?? null;
  const router = useMemo(() => parseRouterOutput(shown?.routingJson ?? '{}'), [shown?.routingJson]);
  const routerJson = useMemo(() => JSON.stringify(router, null, 2), [router]);
  const organizationIncidents = selectedOrganization ? (incidents.data ?? []).filter((i) => i.assignments.some((a) => a.organizationId === selectedOrganization.id)) : [];

  const markers = useMemo<MapMarker[]>(
    () => [
      ...(organizations.data ?? [])
        .filter((o) => o.latitude !== null && o.longitude !== null)
        .map((o) => ({
          id: o.id,
          latitude: o.latitude!,
          longitude: o.longitude!,
          kind: 'organization' as const,
          tone: organizationTone,
          title: o.name,
          detail: language.list('capability', o.capabilities),
        })),
      ...(incidents.data ?? []).filter(isLive).map((i) => ({
        id: i.id,
        latitude: i.latitude,
        longitude: i.longitude,
        kind: 'incident' as const,
        tone: severityTones[i.severity],
        title: `${i.number} · ${i.title}`,
        detail: `${language.label('severity', i.severity)} · ${language.label('incidentType', i.incidentType)}`,
      })),
    ],
    [organizations.data, incidents.data, language],
  );

  // Report form
  const [title, setTitle] = useState('');
  const [description, setDescription] = useState('');
  const [point, setPoint] = useState<MapPoint | null>(null);
  const [submitting, setSubmitting] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);
  const [cancelling, setCancelling] = useState(false);
  const canSubmit = title.trim().length > 0 && description.trim().length > 0 && point !== null && !submitting;

  const select = (id: string) => {
    setSelectedId(id);
    setPanel('list');
    setError(null);
  };

  const startReport = () => {
    setPanel('report');
    setSelectedId(null);
    setError(null);
  };

  const submit = () => {
    if (!point) return;
    setSubmitting(true);
    setError(null);
    api.incidents.report({ title: title.trim(), description: description.trim(), latitude: point.latitude, longitude: point.longitude }).then(
      (created: IncidentDetail) => {
        setSubmitting(false);
        setTitle('');
        setDescription('');
        setPoint(null);
        queryClient.setQueryData<Incident[]>(incidentsKey, (list) => [created.incident, ...(list ?? [])]);
        queryClient.setQueryData(keys.incident(created.incident.id), created);
        setPanel('list');
        setSelectedId(created.incident.id);
      },
      (failure: unknown) => {
        setSubmitting(false);
        setError(language.error(failure));
      },
    );
  };

  /** Sends one decision, then reloads the incident and the list so every panel shows the stored state. */
  const run = (call: () => Promise<void>) => {
    if (busy) return;
    setBusy(true);
    setError(null);
    call().then(
      () => {
        setBusy(false);
        void queryClient.invalidateQueries({ queryKey: ['incident'] });
        void queryClient.invalidateQueries({ queryKey: ['incidents'] });
      },
      (failure: unknown) => {
        setBusy(false);
        setError(language.error(failure));
      },
    );
  };

  const incidentRow = (incident: Incident) => (
    <button key={incident.id} type="button" className="incident-row" onClick={() => select(incident.id)}>
      <span className={`dot ${incident.severity}`} />
      <span>
        {incident.number} · {incident.title}
      </span>
      <span className={`badge badge-${incident.status}`}>{language.label('incidentStatus', incident.status)}</span>
    </button>
  );

  const renderIncident = (d: IncidentDetail) => {
    const incident = d.incident;
    const live = isLive(incident);
    const matched = router.classification?.matchedTerms ?? [];
    return (
      <>
        <p>
          <button type="button" className="btn btn-link" onClick={() => setSelectedId(null)}>
            {t('dash.backToList')}
          </button>
        </p>
        <h2>
          {incident.number} · {incident.title}
        </h2>
        <p className="chips">
          <span className={`badge sev-${incident.severity}`}>{language.label('severity', incident.severity)}</span>
          <span className={`badge badge-${incident.status}`}>{language.label('incidentStatus', incident.status)}</span>
          <span className="badge badge-Pending">{language.label('incidentType', incident.incidentType)}</span>
          {incident.needsReview && <span className="badge badge-Rejected">{t('dash.needsReview')}</span>}
        </p>
        <p>{incident.description}</p>
        <dl>
          <dt className="label">{t('dash.governorate')}</dt>
          <dd>{language.label('gov', incident.governorate)}</dd>
          <dt className="label">{t('dash.reportedAt')}</dt>
          <dd>{language.date(incident.reportedAt)}</dd>
          <dt className="label">{t('dash.classifier')}</dt>
          <dd>
            {t('dash.simulatedAi')} ({incident.model}) · {t('dash.confidence')} {(incident.confidence * 100).toFixed(0)}%
            {matched.length > 0 && (
              <>
                <br />
                <span className="muted">
                  {t('dash.evidence')}: {matched.join(', ')}
                </span>
              </>
            )}
          </dd>
        </dl>

        <h3>{t('dash.proposals')}</h3>
        {(router.routes ?? []).map((route) => (
          <div key={route.capability} className="route">
            <p className="label">{language.label('capability', route.capability)}</p>
            {route.candidates.map((candidate) => {
              const assignment = assignmentFor(incident, candidate.organizationId, route.capability);
              return (
                <article key={candidate.organizationId} className={assignment?.status === 'Requested' ? 'candidate requested' : 'candidate'}>
                  <div className="row">
                    <strong>{candidate.name}</strong>
                    <span className="score">{candidate.score}</span>
                  </div>
                  {candidate.offering && (
                    <p className="muted">
                      {candidate.offering}
                      {candidate.capacity !== undefined && <> · {candidate.capacity}</>}
                    </p>
                  )}
                  <p className="reasons">
                    {candidate.reasons.map((r) => (
                      <span key={r.code} className="chip-text">
                        {reasonText(language, r.code, r.value)}
                      </span>
                    ))}
                  </p>
                  <p className="muted">
                    <span>{candidate.contactName}</span> · <span dir="ltr">{candidate.contactPhone}</span>
                  </p>
                  {assignment?.status === 'Requested' ? (
                    <span className="badge badge-Approved">{t('assignment.Requested')}</span>
                  ) : assignment && canCoordinate && live ? (
                    <button type="button" className="btn btn-primary" disabled={busy} onClick={() => run(() => api.incidents.requestAssignment(incident.id, assignment.id))}>
                      {t('dash.request')}
                    </button>
                  ) : null}
                </article>
              );
            })}
            {route.candidates.length === 0 && <p className="muted">{t('dash.noCandidates')}</p>}
          </div>
        ))}
        {(router.routes ?? []).length === 0 && <p className="muted">{t('dash.noRoutes')}</p>}

        {canCoordinate && live && (
          <footer className="buttons">
            <button type="button" className="btn btn-danger" disabled={busy} onClick={() => setCancelling(true)}>
              {t('dash.cancelIncident')}
            </button>
            <button type="button" className="btn" disabled={busy} onClick={() => run(() => api.incidents.close(incident.id))}>
              {t('dash.closeIncident')}
            </button>
          </footer>
        )}

        <details className="json">
          <summary>{t('dash.routerJson')}</summary>
          <pre dir="ltr">{routerJson}</pre>
        </details>
      </>
    );
  };

  const renderPanel = () => {
    if (panel === 'report') {
      return (
        <>
          <h2>{t('dash.report')}</h2>
          <div className="field">
            <label htmlFor="incident-title">{t('dash.reportTitle')}</label>
            <input id="incident-title" maxLength={200} required value={title} onChange={(e) => setTitle(e.target.value)} />
          </div>
          <div className="field">
            <label htmlFor="incident-description">{t('dash.reportDescription')}</label>
            <textarea id="incident-description" rows={4} maxLength={2000} required value={description} onChange={(e) => setDescription(e.target.value)} />
          </div>
          <p className="label">{t('dash.location')}</p>
          <p>
            {point ? (
              <span dir="ltr">
                {point.latitude}, {point.longitude}
              </span>
            ) : (
              <span className="muted">{t('dash.pickHint')}</span>
            )}
          </p>
          <footer className="buttons">
            <button type="button" className="btn" onClick={() => setPanel('list')}>
              {t('common.cancel')}
            </button>
            <button type="button" className="btn btn-primary" disabled={!canSubmit} onClick={submit}>
              {submitting ? t('dash.routing') : t('dash.sendToRouter')}
            </button>
          </footer>
        </>
      );
    }
    if (shown) return renderIncident(shown);
    if (selectedIncidentId) {
      return detail.isError ? <p className="error" role="alert">{t('common.loadError')}</p> : <p className="muted">{t('common.loading')}</p>;
    }
    if (selectedOrganization) {
      const o = selectedOrganization;
      return (
        <>
          <p>
            <button type="button" className="btn btn-link" onClick={() => setSelectedId(null)}>
              {t('dash.backToList')}
            </button>
          </p>
          <h2>{o.name}</h2>
          <p className="muted">
            {language.label('type', o.type)} · {language.list('gov', o.coverage)}
          </p>
          <h3>{t('dash.offers')}</h3>
          {o.offerings.map((offering, index) => (
            <p key={index}>
              <strong>{language.label('capability', offering.capability)}:</strong> {offering.description}
              {offering.capacity !== null && <> · {offering.capacity}</>}
            </p>
          ))}
          {o.offerings.length === 0 && <p className="muted">{language.list('capability', o.capabilities)}</p>}
          <p className="muted">
            <span>{o.contactName}</span> · <span dir="ltr">{o.contactPhone}</span> · <span dir="ltr">{o.contactEmail}</span>
          </p>
          <h3>{t('dash.organizationIncidents')}</h3>
          {organizationIncidents.map(incidentRow)}
          {organizationIncidents.length === 0 && <p className="muted">{t('dash.noIncidents')}</p>}
        </>
      );
    }
    return (
      <>
        <h2>{t('dash.latest')}</h2>
        {incidents.isError ? (
          <p className="error" role="alert">{t('common.loadError')}</p>
        ) : incidents.data ? (
          <>
            {incidents.data.map(incidentRow)}
            {incidents.data.length === 0 && <p className="muted">{t('dash.noIncidents')}</p>}
          </>
        ) : (
          <p className="muted">{t('common.loading')}</p>
        )}
      </>
    );
  };

  return (
    <div className="page dashboard-page">
      <header className="page-header">
        <div>
          <h1>{t('dash.title')}</h1>
          <p>{t('dash.subtitle')}</p>
        </div>
        {canReport && (
          <button type="button" className="btn btn-primary actions" onClick={startReport}>
            {t('dash.report')}
          </button>
        )}
      </header>

      <div className="cop">
        <section className="card map-card">
          <LazyMap
            className="situation-map"
            markers={markers}
            selectedId={selectedId}
            pickable={panel === 'report'}
            picked={point}
            label={t('dash.mapLabel')}
            onMarkerSelected={select}
            onPointPicked={setPoint}
          />
          <p className="legend muted">
            <span className="dot org" /> {t('dash.legendOrganization')}
            {severities.map((severity) => (
              <span key={severity} className="legend-item">
                <span className={`dot ${severity}`} /> {t(`severity.${severity}`)}
              </span>
            ))}
          </p>
        </section>

        <section className="card side" aria-live="polite">
          {error && (
            <p className="error" role="alert">
              {error}
            </p>
          )}
          {renderPanel()}
        </section>
      </div>

      <ReasonDialog
        open={cancelling}
        title={t('dash.cancelTitle')}
        confirmLabel={t('dash.cancelIncident')}
        onConfirm={(reason) => {
          const incident = shown?.incident;
          if (incident) run(() => api.incidents.cancel(incident.id, reason));
        }}
        onClose={() => setCancelling(false)}
      />
    </div>
  );
}
