import { ChangeDetectionStrategy, Component, computed, effect, inject, input, signal } from '@angular/core';
import { HttpErrorResponse } from '@angular/common/http';
import { rxResource } from '@angular/core/rxjs-interop';
import { of } from 'rxjs';
import { NgTemplateOutlet } from '@angular/common';
import { Router, RouterLink } from '@angular/router';
import { Language } from '../../core/i18n/language';
import { TranslationKey } from '../../core/i18n/translations';
import { inputValue } from '../../shared/input-value';
import { MapMarker, MapPoint, MapView } from '../../shared/map/map-view';
import { Lookup, LookupKind, LookupsApi, lookupName } from './lookups.api';
import {
  Capability, Contact, DataSensitivity, Governorate, OperatingHours, Organization, OrganizationType, RegisterOrganization,
  capabilities, governorates, languages, modules, operatingHours, organizationTypes, sensitivities,
} from './organization.models';
import { OrganizationsApi } from './organizations.api';

interface OfferingRow { key: number; capability: Capability; kind: string; description: string; capacity: string; unit: string }
interface SiteRow { key: number; name: string; hours: string; point: MapPoint | null }
interface ContactForm { name: string; phone: string; email: string }

const emptyContact: ContactForm = { name: '', phone: '', email: '' };
const emailPattern = /^[^\s@"]+@[^\s@"]+\.[^\s@"]+$/;

const defaultMaxUsers = 25;

/** Arabic-Indic digits (٠-٩, ۰-۹) as ASCII, so numbers typed on an Arabic keyboard are accepted. */
function asciiDigits(value: string): string {
  return value.replace(/[\u0660-\u0669\u06F0-\u06F9]/g, (d) => String((d.charCodeAt(0) & 0xf) % 10));
}

/** A whole number up to `max`, or null when blank or not a number. */
function whole(value: string, max: number): number | null {
  const text = asciiDigits(value).trim();
  return /^\d{1,7}$/.test(text) && Number(text) <= max ? Number(text) : null;
}

/** Blank, or a whole number up to `max`. */
function blankOrWhole(value: string, max: number): boolean {
  return value.trim() === '' || whole(value, max) !== null;
}

function contactIsValid(c: ContactForm): boolean {
  return c.name.trim().length > 0 && (asciiDigits(c.phone).match(/\d/g)?.length ?? 0) >= 6 && emailPattern.test(c.email.trim());
}

function isBlank(c: ContactForm): boolean {
  return !c.name.trim() && !c.phone.trim() && !c.email.trim();
}

function toContact(c: ContactForm): Contact | null {
  return isBlank(c) ? null : { name: c.name.trim(), phone: asciiDigits(c.phone).trim(), email: c.email.trim() };
}

function fromContact(c: Contact | null): ContactForm {
  return c ? { ...c } : { ...emptyContact };
}

/**
 * Adding or editing a stakeholder (FR-ADMIN-09): what it is, how it works, its services, where it works, its field work,
 * contacts and what BZU allows it. A new organisation stays pending until the EOC Supervisor approves it.
 * Editing keeps the type and parent organisation: role templates and the tree depend on them.
 */
@Component({
  selector: 'app-register-organization-page',
  imports: [RouterLink, MapView, NgTemplateOutlet],
  templateUrl: './register-organization-page.html',
  styleUrl: './register-organization-page.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class RegisterOrganizationPage {
  private readonly api = inject(OrganizationsApi);
  private readonly router = inject(Router);
  protected readonly language = inject(Language);
  protected readonly t = this.language.t;
  protected readonly inputValue = inputValue;

  /** Set from the address (/organizations/:id/edit) when editing. */
  readonly id = input<string>();
  /** Route data: 'own' when an organisation admin edits its own profile from its workspace. */
  readonly mode = input<'platform' | 'own'>('platform');
  protected readonly editing = computed(() => !!this.id());
  protected readonly own = computed(() => this.mode() === 'own');

  protected readonly types = organizationTypes;
  protected readonly capabilityOptions = capabilities;
  protected readonly governorateOptions = governorates;
  protected readonly hourOptions = operatingHours;
  protected readonly languageOptions = languages;
  protected readonly moduleOptions = modules;
  protected readonly sensitivityOptions = sensitivities;
  /** BZU's permissions are not the stakeholder's to change, so its own edit skips that step. */
  protected readonly steps = computed<TranslationKey[]>(() => [
    'wizard.basics', 'wizard.howItWorks', 'wizard.services', 'wizard.coverage', 'wizard.fieldWork', 'wizard.contact',
    ...(this.own() ? [] : ['wizard.permissions' as const]), 'wizard.review',
  ]);
  protected readonly stepKey = computed(() => this.steps()[this.step()]);

  /** Parents to pick and their names; an organisation admin never picks one, so its workspace skips the list. */
  protected readonly organizations = rxResource({ params: () => !this.own(), stream: ({ params }) => (params ? this.api.list() : of([])) });
  protected readonly approvedParents = computed(() => (this.organizations.value() ?? []).filter((o) => o.status === 'Approved' && o.id !== this.id()));
  /** The stored profile when editing. */
  private readonly stored = rxResource({ params: () => this.id(), stream: ({ params }) => (params ? this.api.get(params) : of(null)) });
  /** The organisation the form holds; saving waits until it is the one in the address. */
  private readonly filledFor = signal<string | null>(null);
  protected readonly loadError = computed(() => !!this.stored.error());
  protected readonly ready = computed(() => !this.id() || this.filledFor() === this.id());
  protected readonly hasPendingChange = computed(() => !!(this.stored.hasValue() && this.stored.value()?.pendingChange));

  private readonly lookupsApi = inject(LookupsApi);
  private readonly lookups = rxResource({ stream: () => this.lookupsApi.list() });
  private readonly activeLookups = computed(() => (this.lookups.hasValue() ? this.lookups.value() : []));
  protected readonly units = computed(() => this.withRetired('CapacityUnit', this.offerings().map((o) => o.unit)));
  protected readonly teamTypeOptions = computed(() => this.withRetired('TeamType', [...this.teamTypes()]));
  /** Kinds per selected capability, as a map so the template does not filter on every check. */
  protected readonly kinds = computed(() => {
    const byCapability = new Map<Capability, Lookup[]>();
    for (const capability of this.selectedCapabilities()) {
      const active = this.activeLookups().filter((l) => l.kind === 'ServiceKind' && l.category === capability);
      byCapability.set(capability, this.addRetired(active, 'ServiceKind', this.offerings().filter((o) => o.capability === capability).map((o) => o.kind)));
    }
    return byCapability;
  });
  /** Rows per selected capability, for the same reason. */
  protected readonly rows = computed(() => {
    const byCapability = new Map<Capability, OfferingRow[]>();
    for (const row of this.offerings()) byCapability.set(row.capability, [...(byCapability.get(row.capability) ?? []), row]);
    return byCapability;
  });

  private withRetired(kind: LookupKind, used: string[]): Lookup[] {
    return this.addRetired(this.activeLookups().filter((l) => l.kind === kind), kind, used);
  }

  /** Codes the organisation already has but the administrator retired: still shown, so they can be kept or removed. */
  private addRetired(options: Lookup[], kind: LookupKind, used: string[]): Lookup[] {
    const known = new Set(options.map((l) => l.code));
    const retired = [...new Set(used.filter((code) => code && !known.has(code)))].map((code) => ({
      id: code, kind, code, nameEn: `${code} (${this.t('lookups.retired')})`, nameAr: `${code} (${this.t('lookups.retired')})`, category: null, isActive: false,
    }));
    return this.lookups.hasValue() ? [...options, ...retired] : options;
  }

  protected readonly step = signal(0);
  // Basics
  protected readonly name = signal('');
  protected readonly nameAr = signal('');
  /** No default: the type decides which roles the organisation can give, so someone has to choose it. */
  protected readonly type = signal<OrganizationType | null>(null);
  protected readonly parentId = signal<string | null>(null);
  protected readonly brief = signal('');
  protected readonly briefAr = signal('');
  protected readonly description = signal('');
  // How it works
  protected readonly hours = signal<OperatingHours>('OfficeHours');
  protected readonly activation = signal('');
  protected readonly responseMinutes = signal('');
  protected readonly spokenLanguages = signal<ReadonlySet<string>>(new Set(['ar']));
  // Services
  protected readonly selectedCapabilities = signal<ReadonlySet<Capability>>(new Set());
  protected readonly offerings = signal<OfferingRow[]>([]);
  // Where
  protected readonly coverage = signal<ReadonlySet<Governorate>>(new Set());
  protected readonly location = signal<MapPoint | null>(null);
  protected readonly sites = signal<SiteRow[]>([]);
  /** What a click on the map places: the base location or one site. */
  protected readonly mapTarget = signal<'base' | number>('base');
  // Field work
  protected readonly inField = signal(false);
  protected readonly teamTypes = signal<ReadonlySet<string>>(new Set());
  protected readonly staff = signal('');
  protected readonly mobileUnits = signal('');
  // Contacts
  protected readonly focal = signal<ContactForm>({ ...emptyContact });
  protected readonly adminContact = signal<ContactForm>({ ...emptyContact });
  protected readonly escalationContact = signal<ContactForm>({ ...emptyContact });
  protected readonly registrationNumber = signal('');
  // Permissions
  protected readonly permittedModules = signal<ReadonlySet<string>>(new Set(['incidents', 'map']));
  protected readonly regions = signal<ReadonlySet<Governorate> | null>(null);
  protected readonly sensitivity = signal<DataSensitivity>('Restricted');
  protected readonly maxUsers = signal(String(defaultMaxUsers));
  protected readonly partnerDays = signal('');

  protected readonly submitting = signal(false);
  protected readonly error = signal<string | null>(null);
  private nextKey = 1;

  /** Regions default to the coverage until someone changes them. */
  protected readonly permittedRegions = computed(() => this.regions() ?? this.coverage());

  /** Quick checks so people can't continue with an incomplete step; the server validates everything again. */
  protected readonly canContinue = computed(() => {
    switch (this.stepKey()) {
      case 'wizard.basics':
        return this.ready() && this.type() !== null && this.name().trim().length > 0 && this.nameAr().trim().length > 0
          && this.brief().trim().length > 0 && this.brief().trim().length <= 160;
      case 'wizard.howItWorks':
        return blankOrWhole(this.responseMinutes(), 1440);
      case 'wizard.services':
        return this.offerings().every((o) => o.description.trim().length > 0 && blankOrWhole(o.capacity, 1_000_000)) && !this.duplicateService();
      case 'wizard.coverage':
        return this.coverage().size > 0 && this.sites().every((s) => s.name.trim().length > 0 && s.point !== null);
      case 'wizard.fieldWork':
        return blankOrWhole(this.staff(), 100_000) && blankOrWhole(this.mobileUnits(), 10_000);
      case 'wizard.contact':
        return contactIsValid(this.focal()) && [this.adminContact(), this.escalationContact()].every((c) => isBlank(c) || contactIsValid(c));
      case 'wizard.permissions':
        return (whole(this.maxUsers(), 5000) ?? 0) > 0 && (this.partnerDays().trim() === '' || (whole(this.partnerDays(), 365) ?? 0) > 0);
      default:
        return true;
    }
  });

  /** Two services of one capability need different kinds: the router and the change review tell them apart by kind. */
  protected readonly duplicateService = computed(() => {
    const keys = this.offerings().map((o) => `${o.capability}|${o.kind}`);
    return new Set(keys).size !== keys.length;
  });

  protected readonly parentName = computed(
    () => this.organizations.value()?.find((o) => o.id === this.parentId())?.name ?? this.t('org.noParent'),
  );

  /** Places already set, shown on the map: the base and each site. */
  protected readonly placed = computed<MapMarker[]>(() => [
    ...(this.location() ? [{ id: 'base', ...this.location()!, kind: 'organization' as const, tone: '#0f1829', title: this.t('org.location'), detail: '' }] : []),
    ...this.sites()
      .filter((s) => s.point)
      .map((s) => ({ id: `site-${s.key}`, ...s.point!, kind: 'organization' as const, tone: '#4b5a72', title: s.name || this.t('org.site'), detail: s.hours })),
  ]);

  protected readonly mapPoint = computed(() => {
    const target = this.mapTarget();
    return target === 'base' ? this.location() : this.sites().find((s) => s.key === target)?.point ?? null;
  });

  constructor() {
    // Editing: fill the form once per organisation, so a reused page never saves one organisation's data to another.
    effect(() => {
      const organization = this.stored.hasValue() ? this.stored.value() : null;
      if (organization && organization.id === this.id() && organization.id !== this.filledFor()) {
        this.fill(organization);
        this.filledFor.set(organization.id);
      }
    });
  }

  protected toggle<T>(set: ReturnType<typeof signal<ReadonlySet<T>>>, value: T): void {
    set.update((current) => {
      const next = new Set(current);
      if (!next.delete(value)) {
        next.add(value);
      }
      return next;
    });
  }

  protected toggleCapability(capability: Capability): void {
    this.toggle(this.selectedCapabilities, capability);
    if (this.selectedCapabilities().has(capability)) {
      if (!this.offerings().some((o) => o.capability === capability)) this.addOffering(capability);
    } else {
      this.offerings.update((rows) => rows.filter((o) => o.capability !== capability));
    }
  }

  protected addOffering(capability: Capability): void {
    this.offerings.update((rows) => [...rows, { key: this.nextKey++, capability, kind: '', description: '', capacity: '', unit: '' }]);
  }

  protected setOffering(key: number, field: 'kind' | 'description' | 'capacity' | 'unit', event: Event): void {
    const value = inputValue(event);
    this.offerings.update((rows) => rows.map((o) => (o.key === key ? { ...o, [field]: value } : o)));
  }

  protected removeOffering(key: number): void {
    this.offerings.update((rows) => rows.filter((o) => o.key !== key));
  }

  protected addSite(): void {
    const key = this.nextKey++;
    this.sites.update((rows) => [...rows, { key, name: '', hours: '', point: null }]);
    this.mapTarget.set(key);
  }

  protected setSite(key: number, field: 'name' | 'hours', event: Event): void {
    const value = inputValue(event);
    this.sites.update((rows) => rows.map((s) => (s.key === key ? { ...s, [field]: value } : s)));
  }

  protected removeSite(key: number): void {
    this.sites.update((rows) => rows.filter((s) => s.key !== key));
    if (this.mapTarget() === key) this.mapTarget.set('base');
  }

  protected place(point: MapPoint): void {
    const target = this.mapTarget();
    if (target === 'base') {
      this.location.set(point);
    } else {
      this.sites.update((rows) => rows.map((s) => (s.key === target ? { ...s, point } : s)));
    }
  }

  protected targetName(): string {
    const target = this.mapTarget();
    return target === 'base' ? this.t('org.location') : this.sites().find((s) => s.key === target)?.name || this.t('org.site');
  }

  protected setContact(contact: ReturnType<typeof signal<ContactForm>>, field: keyof ContactForm, event: Event): void {
    const value = inputValue(event);
    contact.update((c) => ({ ...c, [field]: value }));
  }

  protected toggleRegion(code: Governorate): void {
    const next = new Set(this.permittedRegions());
    if (!next.delete(code)) next.add(code);
    this.regions.set(next);
  }

  protected selectAllGovernorates(): void {
    this.coverage.set(new Set(governorates));
  }

  protected lookupName(kind: LookupKind, code: string): string {
    return lookupName(this.activeLookups(), kind, code, (l) => this.language.pick(l));
  }

  private command(): RegisterOrganization {
    return {
      name: this.name().trim(),
      nameAr: this.nameAr().trim() || null,
      type: this.type()!,
      parentId: this.parentId(),
      briefDescription: this.brief().trim(),
      briefDescriptionAr: this.briefAr().trim() || null,
      description: this.description().trim() || null,
      hours: this.hours(),
      activation: this.activation().trim() || null,
      responseMinutes: whole(this.responseMinutes(), 1440),
      languages: [...this.spokenLanguages()],
      capabilities: [...this.selectedCapabilities()],
      offerings: this.offerings().map((o) => ({
        capability: o.capability,
        kind: o.kind || null,
        description: o.description.trim(),
        capacity: whole(o.capacity, 1_000_000),
        unit: o.unit || null,
      })),
      coverage: [...this.coverage()],
      latitude: this.location()?.latitude ?? null,
      longitude: this.location()?.longitude ?? null,
      sites: this.sites().map((s) => ({ name: s.name.trim(), hours: s.hours.trim() || null, latitude: s.point!.latitude, longitude: s.point!.longitude })),
      fieldWork: {
        inField: this.inField(),
        teamTypes: this.inField() ? [...this.teamTypes()] : [],
        staff: this.inField() ? whole(this.staff(), 100_000) : null,
        mobileUnits: this.inField() ? whole(this.mobileUnits(), 10_000) : null,
      },
      contactName: this.focal().name.trim(),
      contactPhone: this.focal().phone.trim(),
      contactEmail: this.focal().email.trim(),
      adminContact: toContact(this.adminContact()),
      escalationContact: toContact(this.escalationContact()),
      registrationNumber: this.registrationNumber().trim() || null,
      permissions: {
        modules: [...this.permittedModules()],
        regions: [...this.permittedRegions()],
        sensitivity: this.sensitivity(),
        maxUsers: whole(this.maxUsers(), 5000) ?? defaultMaxUsers,
        partnerAccountDays: whole(this.partnerDays(), 365),
      },
    };
  }

  private fill(o: Organization): void {
    // A waiting request is what the organisation asked for: show it, so a save does not withdraw it by accident.
    if (o.pendingChange) {
      o = { ...o, capabilities: o.pendingChange.capabilities, offerings: o.pendingChange.offerings, coverage: o.pendingChange.coverage };
    }
    this.name.set(o.name);
    this.nameAr.set(o.nameAr ?? '');
    this.type.set(o.type);
    this.parentId.set(o.parentId);
    this.brief.set(o.briefDescription);
    this.briefAr.set(o.briefDescriptionAr ?? '');
    this.description.set(o.description ?? '');
    this.hours.set(o.hours);
    this.activation.set(o.activation ?? '');
    this.responseMinutes.set(o.responseMinutes?.toString() ?? '');
    this.spokenLanguages.set(new Set(o.languages));
    this.selectedCapabilities.set(new Set(o.capabilities));
    this.offerings.set(o.offerings.map((f) => ({
      key: this.nextKey++, capability: f.capability, kind: f.kind ?? '', description: f.description, capacity: f.capacity?.toString() ?? '', unit: f.unit ?? '',
    })));
    this.coverage.set(new Set(o.coverage));
    this.location.set(o.latitude !== null && o.longitude !== null ? { latitude: o.latitude, longitude: o.longitude } : null);
    this.sites.set(o.sites.map((s) => ({ key: this.nextKey++, name: s.name, hours: s.hours ?? '', point: { latitude: s.latitude, longitude: s.longitude } })));
    this.inField.set(o.fieldWork.inField);
    this.teamTypes.set(new Set(o.fieldWork.teamTypes));
    this.staff.set(o.fieldWork.staff?.toString() ?? '');
    this.mobileUnits.set(o.fieldWork.mobileUnits?.toString() ?? '');
    this.focal.set({ name: o.contactName, phone: o.contactPhone, email: o.contactEmail });
    this.adminContact.set(fromContact(o.adminContact));
    this.escalationContact.set(fromContact(o.escalationContact));
    this.registrationNumber.set(o.registrationNumber ?? '');
    // A waiting permissions request is shown to the platform side, so saving keeps it rather than withdrawing it.
    const permissions = (!this.own() && o.pendingChange?.permissions) || o.permissions;
    if (permissions) {
      this.permittedModules.set(new Set(permissions.modules));
      this.regions.set(new Set(permissions.regions));
      this.sensitivity.set(permissions.sensitivity);
      this.maxUsers.set(permissions.maxUsers.toString());
      this.partnerDays.set(permissions.partnerAccountDays?.toString() ?? '');
    }
  }

  protected submit(): void {
    const id = this.id();
    if (!this.ready() || this.submitting()) return;
    this.submitting.set(true);
    this.error.set(null);
    const save = !id ? this.api.register(this.command()) : this.own() ? this.api.updateOwn(id, this.command()) : this.api.update(id, this.command());
    save.subscribe({
      next: () => void this.router.navigate([this.own() ? '/my-organization' : '/organizations']),
      error: (response: HttpErrorResponse) => {
        this.submitting.set(false);
        this.error.set(this.language.error(response));
      },
    });
  }
}
