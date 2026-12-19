import { useQuery, useQueryClient } from '@tanstack/react-query';
import { Fragment, useEffect, useMemo, useRef, useState } from 'react';
import { Link, useNavigate } from 'react-router';
import { useApi } from '../../core/api/api-context';
import { keys, noLookups, useActiveLookupsQuery } from '../../core/api/queries';
import { useLanguage } from '../../core/i18n/use-language';
import type { TranslationKey } from '../../core/i18n/translations';
import { LazyMap } from '../../shared/map/lazy-map';
import type { MapMarker, MapPoint } from '../../shared/map/map-types';
import { lookupName, type Lookup, type LookupKind } from './lookups.api';
import {
  capabilities,
  governorates,
  languages,
  modules,
  operatingHours,
  organizationTypes,
  sensitivities,
  type Capability,
  type DataSensitivity,
  type Governorate,
  type OperatingHours,
  type Organization,
  type OrganizationType,
  type RegisterOrganization,
} from './organization.models';
import { blankOrWhole, contactIsValid, emptyContact, fromContact, isBlank, toContact, toggled, whole, type ContactForm } from './wizard-form';
import './register-organization-page.css';

interface OfferingRow {
  key: number;
  capability: Capability;
  kind: string;
  description: string;
  capacity: string;
  unit: string;
}
interface SiteRow {
  key: number;
  name: string;
  hours: string;
  point: MapPoint | null;
}

const defaultMaxUsers = 25;

/**
 * Adding or editing a stakeholder (FR-ADMIN-09): what it is, how it works, its services, where it works, its field work,
 * contacts and what BZU allows it. A new organisation stays pending until the EOC Supervisor approves it.
 * Editing keeps the type and parent organisation: role templates and the tree depend on them.
 * The route mounts a new page per organisation (keyed by id), so one organisation's form is never saved to another.
 */
export default function RegisterOrganizationPage({ id, mode = 'platform' }: { id?: string; mode?: 'platform' | 'own' }) {
  const api = useApi();
  const queryClient = useQueryClient();
  const navigate = useNavigate();
  const language = useLanguage();
  const { t } = language;
  const editing = !!id;
  const own = mode === 'own';

  /** BZU's permissions are not the stakeholder's to change, so its own edit skips that step. */
  const steps: TranslationKey[] = [
    'wizard.basics',
    'wizard.howItWorks',
    'wizard.services',
    'wizard.coverage',
    'wizard.fieldWork',
    'wizard.contact',
    ...(own ? [] : (['wizard.permissions'] as const)),
    'wizard.review',
  ];
  const [step, setStep] = useState(0);
  const stepKey = steps[step]!;

  /** Parents to pick and their names; an organisation admin never picks one, so its workspace skips the list. */
  const organizations = useQuery({ queryKey: keys.organizations(), queryFn: () => api.organizations.list(), enabled: !own });
  const approvedParents = (organizations.data ?? []).filter((o) => o.status === 'Approved' && o.id !== id);
  /** The stored profile when editing, always read fresh (never from another screen's cache). */
  const stored = useQuery({ queryKey: [...keys.organization(id ?? ''), 'edit'], queryFn: () => api.organizations.get(id!), enabled: editing, gcTime: 0 });
  const [filled, setFilled] = useState(false);
  const ready = !editing || filled;
  const hasPendingChange = !!stored.data?.pendingChange;

  const lookupsQuery = useActiveLookupsQuery();
  const lookupsLoaded = lookupsQuery.data !== undefined;
  const activeLookups = lookupsQuery.data ?? noLookups;

  // Basics
  const [name, setName] = useState('');
  const [nameAr, setNameAr] = useState('');
  /** No default: the type decides which roles the organisation can give, so someone has to choose it. */
  const [type, setType] = useState<OrganizationType | null>(null);
  const [parentId, setParentId] = useState<string | null>(null);
  const [brief, setBrief] = useState('');
  const [briefAr, setBriefAr] = useState('');
  const [description, setDescription] = useState('');
  // How it works
  const [hours, setHours] = useState<OperatingHours>('OfficeHours');
  const [activation, setActivation] = useState('');
  const [responseMinutes, setResponseMinutes] = useState('');
  const [spokenLanguages, setSpokenLanguages] = useState<ReadonlySet<string>>(new Set(['ar']));
  // Services
  const [selectedCapabilities, setSelectedCapabilities] = useState<ReadonlySet<Capability>>(new Set());
  const [offerings, setOfferings] = useState<OfferingRow[]>([]);
  // Where
  const [coverage, setCoverage] = useState<ReadonlySet<Governorate>>(new Set());
  const [location, setLocation] = useState<MapPoint | null>(null);
  const [sites, setSites] = useState<SiteRow[]>([]);
  /** What a click on the map places: the base location or one site. */
  const [mapTarget, setMapTarget] = useState<'base' | number>('base');
  // Field work
  const [inField, setInField] = useState(false);
  const [teamTypes, setTeamTypes] = useState<ReadonlySet<string>>(new Set());
  const [staff, setStaff] = useState('');
  const [mobileUnits, setMobileUnits] = useState('');
  // Contacts
  const [focal, setFocal] = useState<ContactForm>({ ...emptyContact });
  const [adminContact, setAdminContact] = useState<ContactForm>({ ...emptyContact });
  const [escalationContact, setEscalationContact] = useState<ContactForm>({ ...emptyContact });
  const [registrationNumber, setRegistrationNumber] = useState('');
  // Permissions
  const [permittedModules, setPermittedModules] = useState<ReadonlySet<string>>(new Set(['incidents', 'map']));
  const [regions, setRegions] = useState<ReadonlySet<Governorate> | null>(null);
  const [sensitivity, setSensitivity] = useState<DataSensitivity>('Restricted');
  const [maxUsers, setMaxUsers] = useState(String(defaultMaxUsers));
  const [partnerDays, setPartnerDays] = useState('');

  const [submitting, setSubmitting] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const nextKey = useRef(1);
  const newKey = () => nextKey.current++;

  /** Regions default to the coverage until someone changes them. */
  const permittedRegions = regions ?? coverage;

  /** Codes the organisation already has but the administrator retired: still shown, so they can be kept or removed. */
  const addRetired = (options: Lookup[], kind: LookupKind, used: string[]): Lookup[] => {
    const known = new Set(options.map((l) => l.code));
    const retired = [...new Set(used.filter((code) => code && !known.has(code)))].map((code) => ({
      id: code,
      kind,
      code,
      nameEn: `${code} (${t('lookups.retired')})`,
      nameAr: `${code} (${t('lookups.retired')})`,
      category: null,
      isActive: false,
    }));
    return lookupsLoaded ? [...options, ...retired] : options;
  };
  const withRetired = (kind: LookupKind, used: string[]) => addRetired(activeLookups.filter((l) => l.kind === kind), kind, used);
  const units = withRetired('CapacityUnit', offerings.map((o) => o.unit));
  const teamTypeOptions = withRetired('TeamType', [...teamTypes]);
  const kindsFor = (capability: Capability) =>
    addRetired(
      activeLookups.filter((l) => l.kind === 'ServiceKind' && l.category === capability),
      'ServiceKind',
      offerings.filter((o) => o.capability === capability).map((o) => o.kind),
    );

  /** Two services of one capability need different kinds: the router and the change review tell them apart by kind. */
  const duplicateService = useMemo(() => {
    const serviceKeys = offerings.map((o) => `${o.capability}|${o.kind}`);
    return new Set(serviceKeys).size !== serviceKeys.length;
  }, [offerings]);

  /** Quick checks so people can't continue with an incomplete step; the server validates everything again. */
  const canContinue = (() => {
    switch (stepKey) {
      case 'wizard.basics':
        return ready && type !== null && name.trim().length > 0 && nameAr.trim().length > 0 && brief.trim().length > 0 && brief.trim().length <= 160;
      case 'wizard.howItWorks':
        return blankOrWhole(responseMinutes, 1440);
      case 'wizard.services':
        return offerings.every((o) => o.description.trim().length > 0 && blankOrWhole(o.capacity, 1_000_000)) && !duplicateService;
      case 'wizard.coverage':
        return coverage.size > 0 && sites.every((s) => s.name.trim().length > 0 && s.point !== null);
      case 'wizard.fieldWork':
        return blankOrWhole(staff, 100_000) && blankOrWhole(mobileUnits, 10_000);
      case 'wizard.contact':
        return contactIsValid(focal) && [adminContact, escalationContact].every((c) => isBlank(c) || contactIsValid(c));
      case 'wizard.permissions':
        return (whole(maxUsers, 5000) ?? 0) > 0 && (partnerDays.trim() === '' || (whole(partnerDays, 365) ?? 0) > 0);
      default:
        return true;
    }
  })();

  const parentName = organizations.data?.find((o) => o.id === parentId)?.name ?? t('org.noParent');

  /** Places already set, shown on the map: the base and each site. */
  const placed: MapMarker[] = [
    ...(location ? [{ id: 'base', ...location, kind: 'organization' as const, tone: '#0f1829', title: t('org.location'), detail: '' }] : []),
    ...sites
      .filter((s) => s.point)
      .map((s) => ({ id: `site-${s.key}`, ...s.point!, kind: 'organization' as const, tone: '#4b5a72', title: s.name || t('org.site'), detail: s.hours })),
  ];
  const mapPoint = mapTarget === 'base' ? location : (sites.find((s) => s.key === mapTarget)?.point ?? null);
  const targetName = mapTarget === 'base' ? t('org.location') : sites.find((s) => s.key === mapTarget)?.name || t('org.site');

  const fill = (stored: Organization) => {
    let o = stored;
    // A waiting request is what the organisation asked for: show it, so a save does not withdraw it by accident.
    if (o.pendingChange) {
      o = { ...o, capabilities: o.pendingChange.capabilities, offerings: o.pendingChange.offerings, coverage: o.pendingChange.coverage };
    }
    setName(o.name);
    setNameAr(o.nameAr ?? '');
    setType(o.type);
    setParentId(o.parentId);
    setBrief(o.briefDescription);
    setBriefAr(o.briefDescriptionAr ?? '');
    setDescription(o.description ?? '');
    setHours(o.hours);
    setActivation(o.activation ?? '');
    setResponseMinutes(o.responseMinutes?.toString() ?? '');
    setSpokenLanguages(new Set(o.languages));
    setSelectedCapabilities(new Set(o.capabilities));
    setOfferings(
      o.offerings.map((f) => ({ key: newKey(), capability: f.capability, kind: f.kind ?? '', description: f.description, capacity: f.capacity?.toString() ?? '', unit: f.unit ?? '' })),
    );
    setCoverage(new Set(o.coverage));
    setLocation(o.latitude !== null && o.longitude !== null ? { latitude: o.latitude, longitude: o.longitude } : null);
    setSites(o.sites.map((s) => ({ key: newKey(), name: s.name, hours: s.hours ?? '', point: { latitude: s.latitude, longitude: s.longitude } })));
    setInField(o.fieldWork.inField);
    setTeamTypes(new Set(o.fieldWork.teamTypes));
    setStaff(o.fieldWork.staff?.toString() ?? '');
    setMobileUnits(o.fieldWork.mobileUnits?.toString() ?? '');
    setFocal({ name: o.contactName, phone: o.contactPhone, email: o.contactEmail });
    setAdminContact(fromContact(o.adminContact));
    setEscalationContact(fromContact(o.escalationContact));
    setRegistrationNumber(o.registrationNumber ?? '');
    // A waiting permissions request is shown to the platform side, so saving keeps it rather than withdrawing it.
    const permissions = (!own && o.pendingChange?.permissions) || o.permissions;
    if (permissions) {
      setPermittedModules(new Set(permissions.modules));
      setRegions(new Set(permissions.regions));
      setSensitivity(permissions.sensitivity);
      setMaxUsers(permissions.maxUsers.toString());
      setPartnerDays(permissions.partnerAccountDays?.toString() ?? '');
    }
  };

  // Editing: fill the form once, from the profile as stored now.
  useEffect(() => {
    if (!filled && stored.data && stored.data.id === id) {
      fill(stored.data);
      setFilled(true);
    }
  }, [stored.data, id, filled]);

  const toggleCapability = (capability: Capability) => {
    const next = toggled(selectedCapabilities, capability);
    setSelectedCapabilities(next);
    if (next.has(capability)) {
      if (!offerings.some((o) => o.capability === capability)) addOffering(capability);
    } else {
      setOfferings((rows) => rows.filter((o) => o.capability !== capability));
    }
  };
  const addOffering = (capability: Capability) =>
    setOfferings((rows) => [...rows, { key: newKey(), capability, kind: '', description: '', capacity: '', unit: '' }]);
  const setOffering = (key: number, field: 'kind' | 'description' | 'capacity' | 'unit', value: string) =>
    setOfferings((rows) => rows.map((o) => (o.key === key ? { ...o, [field]: value } : o)));
  const removeOffering = (key: number) => setOfferings((rows) => rows.filter((o) => o.key !== key));

  const addSite = () => {
    const key = newKey();
    setSites((rows) => [...rows, { key, name: '', hours: '', point: null }]);
    setMapTarget(key);
  };
  const setSite = (key: number, field: 'name' | 'hours', value: string) => setSites((rows) => rows.map((s) => (s.key === key ? { ...s, [field]: value } : s)));
  const removeSite = (key: number) => {
    setSites((rows) => rows.filter((s) => s.key !== key));
    if (mapTarget === key) setMapTarget('base');
  };
  const place = (point: MapPoint) => {
    if (mapTarget === 'base') setLocation(point);
    else setSites((rows) => rows.map((s) => (s.key === mapTarget ? { ...s, point } : s)));
  };

  const lookupLabel = (kind: LookupKind, code: string) => lookupName(activeLookups, kind, code, (l) => language.pick(l));

  const command = (): RegisterOrganization => ({
    name: name.trim(),
    nameAr: nameAr.trim() || null,
    type: type!,
    parentId,
    briefDescription: brief.trim(),
    briefDescriptionAr: briefAr.trim() || null,
    description: description.trim() || null,
    hours,
    activation: activation.trim() || null,
    responseMinutes: whole(responseMinutes, 1440),
    languages: [...spokenLanguages],
    capabilities: [...selectedCapabilities],
    offerings: offerings.map((o) => ({
      capability: o.capability,
      kind: o.kind || null,
      description: o.description.trim(),
      capacity: whole(o.capacity, 1_000_000),
      unit: o.unit || null,
    })),
    coverage: [...coverage],
    latitude: location?.latitude ?? null,
    longitude: location?.longitude ?? null,
    sites: sites.map((s) => ({ name: s.name.trim(), hours: s.hours.trim() || null, latitude: s.point!.latitude, longitude: s.point!.longitude })),
    fieldWork: {
      inField,
      teamTypes: inField ? [...teamTypes] : [],
      staff: inField ? whole(staff, 100_000) : null,
      mobileUnits: inField ? whole(mobileUnits, 10_000) : null,
    },
    contactName: focal.name.trim(),
    contactPhone: focal.phone.trim(),
    contactEmail: focal.email.trim(),
    adminContact: toContact(adminContact),
    escalationContact: toContact(escalationContact),
    registrationNumber: registrationNumber.trim() || null,
    permissions: {
      modules: [...permittedModules],
      regions: [...permittedRegions],
      sensitivity,
      maxUsers: whole(maxUsers, 5000) ?? defaultMaxUsers,
      partnerAccountDays: whole(partnerDays, 365),
    },
  });

  const submit = () => {
    if (!ready || submitting) return;
    setSubmitting(true);
    setError(null);
    const body = command();
    const save = !id ? api.organizations.register(body) : own ? api.organizations.updateOwn(id, body) : api.organizations.update(id, body);
    save.then(
      () => {
        void queryClient.invalidateQueries({ queryKey: ['organizations'] });
        void queryClient.invalidateQueries({ queryKey: ['organization'] });
        void navigate(own ? '/my-organization' : '/organizations');
      },
      (failure: unknown) => {
        setSubmitting(false);
        setError(language.error(failure));
      },
    );
  };

  const contactFields = (contact: ContactForm, set: (next: ContactForm) => void, prefix: string, required: boolean) => (
    <div className="contact">
      <div className="field">
        <label htmlFor={`${prefix}-name`}>{t('org.personName')}</label>
        <input id={`${prefix}-name`} maxLength={200} autoComplete="off" required={required} value={contact.name} onChange={(e) => set({ ...contact, name: e.target.value })} />
      </div>
      <div className="field">
        <label htmlFor={`${prefix}-phone`}>{t('org.contactPhone')}</label>
        <input id={`${prefix}-phone`} type="tel" dir="ltr" maxLength={32} autoComplete="off" required={required} value={contact.phone} onChange={(e) => set({ ...contact, phone: e.target.value })} />
      </div>
      <div className="field">
        <label htmlFor={`${prefix}-email`}>{t('org.contactEmail')}</label>
        <input id={`${prefix}-email`} type="email" dir="ltr" maxLength={254} autoComplete="off" required={required} value={contact.email} onChange={(e) => set({ ...contact, email: e.target.value })} />
      </div>
    </div>
  );

  const chip = (pressed: boolean, onClick: () => void, text: string, key: string) => (
    <button key={key} type="button" className="chip" aria-pressed={pressed} onClick={onClick}>
      {text}
    </button>
  );

  const renderStep = () => {
    switch (stepKey) {
      case 'wizard.basics':
        return (
          <>
            <div className="pair">
              <div className="field">
                <label htmlFor="name">{t('org.name')}</label>
                <input id="name" maxLength={200} readOnly={own} required value={name} onChange={(e) => setName(e.target.value)} />
              </div>
              <div className="field">
                <label htmlFor="name-ar">{t('org.nameAr')}</label>
                <input id="name-ar" dir="rtl" maxLength={200} readOnly={own} required value={nameAr} onChange={(e) => setNameAr(e.target.value)} />
              </div>
            </div>
            <div className="pair">
              <div className="field">
                <label htmlFor="type">{t('org.type')}</label>
                <select id="type" disabled={editing} required value={type ?? ''} onChange={(e) => setType((e.target.value || null) as OrganizationType | null)}>
                  <option value="">{t('org.chooseType')}</option>
                  {organizationTypes.map((option) => (
                    <option key={option} value={option}>
                      {language.label('type', option)}
                    </option>
                  ))}
                </select>
              </div>
              <div className="field">
                <label htmlFor="parent">{t('org.parent')}</label>
                <select id="parent" disabled={editing} value={parentId ?? ''} onChange={(e) => setParentId(e.target.value || null)}>
                  <option value="">{t('org.noParent')}</option>
                  {approvedParents.map((parent) => (
                    <option key={parent.id} value={parent.id}>
                      {parent.name}
                    </option>
                  ))}
                </select>
              </div>
            </div>
            {editing && <p className="muted">{t(own ? 'wizard.ownFixedNote' : 'wizard.fixedNote')}</p>}
            <div className="field">
              <label htmlFor="brief">{t('org.brief')}</label>
              <input id="brief" maxLength={160} aria-describedby="brief-hint" required value={brief} onChange={(e) => setBrief(e.target.value)} />
              <span id="brief-hint" className="muted">
                {t('wizard.briefHint')} ({brief.length}/160)
              </span>
            </div>
            <div className="field">
              <label htmlFor="brief-ar">
                {t('org.briefAr')} ({t('common.optional')})
              </label>
              <input id="brief-ar" dir="rtl" maxLength={160} value={briefAr} onChange={(e) => setBriefAr(e.target.value)} />
            </div>
            <div className="field">
              <label htmlFor="description">{t('org.description')}</label>
              <textarea id="description" rows={4} maxLength={2000} value={description} onChange={(e) => setDescription(e.target.value)} />
            </div>
          </>
        );
      case 'wizard.howItWorks':
        return (
          <>
            <fieldset className="group">
              <legend>{t('org.hours')}</legend>
              <div className="chips">{operatingHours.map((option) => chip(hours === option, () => setHours(option), language.label('hours', option), option))}</div>
            </fieldset>
            <div className="field">
              <label htmlFor="activation">{t('org.activation')}</label>
              <input id="activation" maxLength={200} aria-describedby="activation-hint" value={activation} onChange={(e) => setActivation(e.target.value)} />
              <span id="activation-hint" className="muted">
                {t('wizard.activationHint')}
              </span>
            </div>
            <div className="field narrow">
              <label htmlFor="response">{t('org.responseMinutes')}</label>
              <input id="response" inputMode="numeric" dir="ltr" maxLength={4} value={responseMinutes} onChange={(e) => setResponseMinutes(e.target.value)} />
            </div>
            <fieldset className="group">
              <legend>{t('org.languages')}</legend>
              <div className="chips">
                {languages.map((option) => chip(spokenLanguages.has(option), () => setSpokenLanguages(toggled(spokenLanguages, option)), language.label('lang', option), option))}
              </div>
            </fieldset>
          </>
        );
      case 'wizard.services':
        return (
          <>
            <p className="muted">{t('wizard.servicesHint')}</p>
            {own && (
              <p className="warning" role="note">
                {t('wizard.reviewedNote')}
              </p>
            )}
            <div className="chips">
              {capabilities.map((capability) =>
                chip(selectedCapabilities.has(capability), () => toggleCapability(capability), language.label('capability', capability), capability),
              )}
            </div>
            {[...selectedCapabilities].map((capability) => (
              <fieldset key={capability} className="offering">
                <legend>{language.label('capability', capability)}</legend>
                {offerings
                  .filter((row) => row.capability === capability)
                  .map((row) => (
                    <div key={row.key} className="service-row">
                      <div className="field">
                        <label htmlFor={`kind-${row.key}`}>{t('org.serviceKind')}</label>
                        <select id={`kind-${row.key}`} value={row.kind} onChange={(e) => setOffering(row.key, 'kind', e.target.value)}>
                          <option value="">{t('org.notGiven')}</option>
                          {kindsFor(capability).map((kind) => (
                            <option key={kind.code} value={kind.code}>
                              {language.pick(kind)}
                            </option>
                          ))}
                        </select>
                      </div>
                      <div className="field grow">
                        <label htmlFor={`offer-${row.key}`}>{t('org.offeringDescription')}</label>
                        <input id={`offer-${row.key}`} maxLength={200} required value={row.description} onChange={(e) => setOffering(row.key, 'description', e.target.value)} />
                      </div>
                      <div className="field narrow">
                        <label htmlFor={`capacity-${row.key}`}>{t('org.capacity')}</label>
                        <input id={`capacity-${row.key}`} inputMode="numeric" dir="ltr" maxLength={7} value={row.capacity} onChange={(e) => setOffering(row.key, 'capacity', e.target.value)} />
                      </div>
                      <div className="field">
                        <label htmlFor={`unit-${row.key}`}>{t('org.unit')}</label>
                        <select id={`unit-${row.key}`} value={row.unit} onChange={(e) => setOffering(row.key, 'unit', e.target.value)}>
                          <option value="">{t('org.notGiven')}</option>
                          {units.map((unit) => (
                            <option key={unit.code} value={unit.code}>
                              {language.pick(unit)}
                            </option>
                          ))}
                        </select>
                      </div>
                      <button type="button" className="btn btn-link remove" aria-label={t('wizard.removeService')} onClick={() => removeOffering(row.key)}>
                        {t('wizard.remove')}
                      </button>
                    </div>
                  ))}
                <button type="button" className="btn" onClick={() => addOffering(capability)}>
                  {t('wizard.addService')}
                </button>
              </fieldset>
            ))}
            {duplicateService && (
              <p className="error" role="alert">
                {t('wizard.duplicateService')}
              </p>
            )}
          </>
        );
      case 'wizard.coverage':
        return (
          <>
            <fieldset className="group">
              <legend>{t('org.coverage')}</legend>
              <div className="chips">
                <button type="button" className="chip" onClick={() => setCoverage(new Set(governorates))}>
                  {t('wizard.selectAll')}
                </button>
                {governorates.map((code) => chip(coverage.has(code), () => setCoverage(toggled(coverage, code)), language.label('gov', code), code))}
              </div>
            </fieldset>
            <fieldset className="group">
              <legend>{t('org.sites')}</legend>
              <div className="site-row">
                <button type="button" className="chip" aria-pressed={mapTarget === 'base'} onClick={() => setMapTarget('base')}>
                  {t('org.location')}
                </button>
                <span className="muted" dir="ltr">
                  {location ? `${location.latitude}, ${location.longitude}` : t('org.notGiven')}
                </span>
              </div>
              {sites.map((site) => (
                <div key={site.key} className="site-row">
                  <button type="button" className="chip" aria-pressed={mapTarget === site.key} onClick={() => setMapTarget(site.key)}>
                    {t('wizard.placeOnMap')}
                  </button>
                  <input aria-label={t('org.siteName')} placeholder={t('org.siteName')} maxLength={200} required value={site.name} onChange={(e) => setSite(site.key, 'name', e.target.value)} />
                  <input aria-label={t('org.siteHours')} placeholder={t('org.siteHours')} maxLength={200} value={site.hours} onChange={(e) => setSite(site.key, 'hours', e.target.value)} />
                  <span className="muted" dir="ltr">
                    {site.point ? `${site.point.latitude}, ${site.point.longitude}` : t('wizard.notPlaced')}
                  </span>
                  <button type="button" className="btn btn-link" onClick={() => removeSite(site.key)}>
                    {t('wizard.remove')}
                  </button>
                </div>
              ))}
              <button type="button" className="btn" onClick={addSite}>
                {t('wizard.addSite')}
              </button>
            </fieldset>
            <p className="muted">
              {t('wizard.placing')}: <strong>{targetName}</strong>
            </p>
            <LazyMap className="pick-map" pickable picked={mapPoint} markers={placed} label={targetName} onPointPicked={place} />
          </>
        );
      case 'wizard.fieldWork':
        return (
          <>
            <label className="check">
              <input type="checkbox" checked={inField} onChange={() => setInField(!inField)} />
              {t('org.inField')}
            </label>
            {inField && (
              <>
                <fieldset className="group">
                  <legend>{t('org.teamTypes')}</legend>
                  <div className="chips">
                    {teamTypeOptions.map((option) => chip(teamTypes.has(option.code), () => setTeamTypes(toggled(teamTypes, option.code)), language.pick(option), option.code))}
                  </div>
                </fieldset>
                <div className="pair">
                  <div className="field">
                    <label htmlFor="staff">{t('org.fieldStaff')}</label>
                    <input id="staff" inputMode="numeric" dir="ltr" maxLength={6} value={staff} onChange={(e) => setStaff(e.target.value)} />
                  </div>
                  <div className="field">
                    <label htmlFor="mobile-units">{t('org.mobileUnits')}</label>
                    <input id="mobile-units" inputMode="numeric" dir="ltr" maxLength={5} value={mobileUnits} onChange={(e) => setMobileUnits(e.target.value)} />
                  </div>
                </div>
                <p className="muted">{t('wizard.fieldNote')}</p>
              </>
            )}
          </>
        );
      case 'wizard.contact':
        return (
          <>
            <fieldset className="group">
              <legend>{t('org.contact')}</legend>
              {contactFields(focal, setFocal, 'focal', true)}
            </fieldset>
            <fieldset className="group">
              <legend>
                {t('org.adminContact')} ({t('common.optional')})
              </legend>
              {contactFields(adminContact, setAdminContact, 'admin', false)}
            </fieldset>
            <fieldset className="group">
              <legend>
                {t('org.escalationContact')} ({t('common.optional')})
              </legend>
              {contactFields(escalationContact, setEscalationContact, 'escalation', false)}
            </fieldset>
            <div className="field">
              <label htmlFor="registration-number">{t('org.registrationNumber')}</label>
              <input
                id="registration-number"
                maxLength={64}
                aria-describedby="registration-hint"
                readOnly={own}
                value={registrationNumber}
                onChange={(e) => setRegistrationNumber(e.target.value)}
              />
              <span id="registration-hint" className="muted">
                {t('wizard.registrationHint')}
              </span>
            </div>
          </>
        );
      case 'wizard.permissions':
        return (
          <>
            <p className="muted">{t('wizard.permissionsHint')}</p>
            <fieldset className="group">
              <legend>{t('org.modules')}</legend>
              <div className="chips">
                {modules.map((option) => chip(permittedModules.has(option), () => setPermittedModules(toggled(permittedModules, option)), language.label('module', option), option))}
              </div>
            </fieldset>
            <fieldset className="group">
              <legend>{t('org.regions')}</legend>
              <div className="chips">
                {governorates.map((code) => chip(permittedRegions.has(code), () => setRegions(toggled(permittedRegions, code)), language.label('gov', code), code))}
              </div>
            </fieldset>
            <fieldset className="group">
              <legend>{t('org.sensitivity')}</legend>
              <div className="chips">{sensitivities.map((option) => chip(sensitivity === option, () => setSensitivity(option), language.label('sensitivity', option), option))}</div>
              <p className="muted">{language.label('sensitivityHint', sensitivity)}</p>
            </fieldset>
            <div className="pair">
              <div className="field">
                <label htmlFor="max-users">{t('org.maxUsers')}</label>
                <input id="max-users" inputMode="numeric" dir="ltr" maxLength={4} required value={maxUsers} onChange={(e) => setMaxUsers(e.target.value)} />
              </div>
              <div className="field">
                <label htmlFor="partner-days">{t('org.partnerDays')}</label>
                <input id="partner-days" inputMode="numeric" dir="ltr" maxLength={3} value={partnerDays} onChange={(e) => setPartnerDays(e.target.value)} />
              </div>
            </div>
            <p className="warning" role="note">
              {t('wizard.notEnforced')}
            </p>
          </>
        );
      default:
        return renderReview();
    }
  };

  const renderReview = () => (
    <>
      <dl>
        <dt className="label">{t('org.name')}</dt>
        <dd>
          {name} · <span dir="rtl">{nameAr}</span>
        </dd>
        <dt className="label">{t('org.type')}</dt>
        <dd>
          {type ? language.label('type', type) : ''} · {parentName}
        </dd>
        <dt className="label">{t('org.brief')}</dt>
        <dd>
          {brief}
          {briefAr && (
            <>
              <br />
              <span dir="rtl">{briefAr}</span>
            </>
          )}
        </dd>
        {description && (
          <>
            <dt className="label">{t('org.description')}</dt>
            <dd className="prewrap">{description}</dd>
          </>
        )}
        <dt className="label">{t('org.hours')}</dt>
        <dd>
          {language.label('hours', hours)}
          {activation && <> · {activation}</>}
          {responseMinutes && (
            <>
              {' '}
              · {responseMinutes} {t('org.minutes')}
            </>
          )}
        </dd>
        <dt className="label">{t('org.languages')}</dt>
        <dd>{language.list('lang', spokenLanguages)}</dd>
        <dt className="label">{t('wizard.services')}</dt>
        <dd>
          {offerings.map((row) => (
            <div key={row.key}>
              {language.label('capability', row.capability)}
              {row.kind && <> · {lookupLabel('ServiceKind', row.kind)}</>}: {row.description}
              {row.capacity && (
                <>
                  {' '}
                  · {row.capacity}
                  {row.unit && <> {lookupLabel('CapacityUnit', row.unit)}</>}
                </>
              )}
            </div>
          ))}
          {offerings.length === 0 && t('org.notGiven')}
        </dd>
        <dt className="label">{t('org.coverage')}</dt>
        <dd>{language.list('gov', coverage)}</dd>
        {sites.length > 0 && (
          <>
            <dt className="label">{t('org.sites')}</dt>
            <dd>
              {sites.map((site) => (
                <div key={site.key}>
                  {site.name}
                  {site.hours && <> · {site.hours}</>}
                </div>
              ))}
            </dd>
          </>
        )}
        <dt className="label">{t('wizard.fieldWork')}</dt>
        <dd>
          {t(inField ? 'org.inFieldYes' : 'org.inFieldNo')}
          {inField && (
            <>
              {[...teamTypes].map((code) => (
                <Fragment key={code}> · {lookupLabel('TeamType', code)}</Fragment>
              ))}
              {staff && (
                <>
                  {' '}
                  · {staff} {t('org.people')}
                </>
              )}
              {mobileUnits && (
                <>
                  {' '}
                  · {mobileUnits} {t('org.mobileUnits')}
                </>
              )}
            </>
          )}
        </dd>
        {(
          [
            ['org.contact', focal],
            ['org.adminContact', adminContact],
            ['org.escalationContact', escalationContact],
          ] as [TranslationKey, ContactForm][]
        ).map(([key, contact]) =>
          contact.name ? (
            <Fragment key={key}>
              <dt className="label">{t(key)}</dt>
              <dd>
                {contact.name}
                <br />
                <span dir="ltr">{contact.phone}</span> · <span dir="ltr">{contact.email}</span>
              </dd>
            </Fragment>
          ) : null,
        )}
        {registrationNumber && (
          <>
            <dt className="label">{t('org.registrationNumber')}</dt>
            <dd dir="ltr">{registrationNumber}</dd>
          </>
        )}
        {!own && (
          <>
            <dt className="label">{t('wizard.permissions')}</dt>
            <dd>
              {language.list('module', permittedModules)} · {language.label('sensitivity', sensitivity)} · {maxUsers} {t('org.userAccounts')}
              <br />
              {language.list('gov', permittedRegions)}
            </dd>
          </>
        )}
      </dl>
      {selectedCapabilities.size === 0 && (
        <p className="warning" role="note">
          {t('wizard.noCapabilities')}
        </p>
      )}
    </>
  );

  return (
    <div className="page wizard-page">
      <header className="page-header">
        <div>
          <h1>{t(editing ? 'org.edit' : 'org.register')}</h1>
          <p>{t(own ? 'wizard.ownNote' : editing ? 'wizard.editNote' : 'wizard.pendingNote')}</p>
        </div>
      </header>

      <section className="card wizard">
        <p className="label">
          {t('wizard.step')} {step + 1} {t('wizard.of')} {steps.length}
        </p>
        <div className="progress" role="progressbar" aria-valuenow={step + 1} aria-valuemin={1} aria-valuemax={steps.length}>
          <span style={{ inlineSize: `${((step + 1) / steps.length) * 100}%` }} />
        </div>
        <h2>{t(stepKey)}</h2>
        {stored.isError ? (
          <p className="error" role="alert">{t('common.loadError')}</p>
        ) : !ready ? (
          <p className="muted" role="status">
            {t('wizard.loadingProfile')}
          </p>
        ) : editing && !own && hasPendingChange ? (
          <p className="warning" role="note">
            {t('wizard.pendingShownNote')}
          </p>
        ) : null}

        {renderStep()}

        {error && (
          <p className="error" role="alert">
            {error}
          </p>
        )}

        <footer className="buttons">
          {step === 0 ? (
            <Link className="btn" to={own ? '/my-organization' : '/organizations'}>
              {t('common.cancel')}
            </Link>
          ) : (
            <button type="button" className="btn" onClick={() => setStep(step - 1)}>
              {t('common.back')}
            </button>
          )}
          {step < steps.length - 1 ? (
            <button type="button" className="btn btn-primary" disabled={!canContinue} onClick={() => setStep(step + 1)}>
              {t('common.next')}
            </button>
          ) : (
            <button type="button" className="btn btn-primary" disabled={submitting || !ready} onClick={submit}>
              {t(editing ? 'wizard.save' : 'wizard.submit')}
            </button>
          )}
        </footer>
      </section>
    </div>
  );
}
