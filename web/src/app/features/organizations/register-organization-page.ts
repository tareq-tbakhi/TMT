import { ChangeDetectionStrategy, Component, computed, effect, inject, input, signal } from '@angular/core';
import { HttpErrorResponse } from '@angular/common/http';
import { rxResource } from '@angular/core/rxjs-interop';
import { NgTemplateOutlet } from '@angular/common';
import { Router, RouterLink } from '@angular/router';
import { Language } from '../../core/i18n/language';
import { TranslationKey } from '../../core/i18n/translations';
import { inputValue } from '../../shared/input-value';
import { MapMarker, MapPoint, MapView } from '../../shared/map/map-view';
import { LookupsApi } from './lookups.api';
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

/** A whole number up to `max`, or null when blank or not a number. */
function whole(value: string, max: number): number | null {
  const text = value.trim();
  return /^\d{1,7}$/.test(text) && Number(text) <= max ? Number(text) : null;
}

/** Blank, or a whole number up to `max`. */
function blankOrWhole(value: string, max: number): boolean {
  return value.trim() === '' || whole(value, max) !== null;
}

function contactIsValid(c: ContactForm): boolean {
  return c.name.trim().length > 0 && (c.phone.match(/\d/g)?.length ?? 0) >= 6 && emailPattern.test(c.email.trim());
}

function isBlank(c: ContactForm): boolean {
  return !c.name.trim() && !c.phone.trim() && !c.email.trim();
}

function toContact(c: ContactForm): Contact | null {
  return isBlank(c) ? null : { name: c.name.trim(), phone: c.phone.trim(), email: c.email.trim() };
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
  protected readonly editing = computed(() => !!this.id());

  protected readonly types = organizationTypes;
  protected readonly capabilityOptions = capabilities;
  protected readonly governorateOptions = governorates;
  protected readonly hourOptions = operatingHours;
  protected readonly languageOptions = languages;
  protected readonly moduleOptions = modules;
  protected readonly sensitivityOptions = sensitivities;
  protected readonly steps: TranslationKey[] = [
    'wizard.basics', 'wizard.howItWorks', 'wizard.capabilities', 'wizard.coverage', 'wizard.fieldWork', 'wizard.contact', 'wizard.permissions', 'wizard.review',
  ];

  protected readonly organizations = rxResource({ stream: () => this.api.list() });
  protected readonly approvedParents = computed(() => (this.organizations.value() ?? []).filter((o) => o.status === 'Approved' && o.id !== this.id()));
  private readonly lookupsApi = inject(LookupsApi);
  private readonly lookups = rxResource({ stream: () => this.lookupsApi.list() });
  private readonly activeLookups = computed(() => (this.lookups.hasValue() ? this.lookups.value() : []));
  protected readonly units = computed(() => this.activeLookups().filter((l) => l.kind === 'CapacityUnit'));
  protected readonly teamTypeOptions = computed(() => this.activeLookups().filter((l) => l.kind === 'TeamType'));
  protected kindsOf(capability: Capability) {
    return this.activeLookups().filter((l) => l.kind === 'ServiceKind' && l.category === capability);
  }

  protected readonly step = signal(0);
  // Basics
  protected readonly name = signal('');
  protected readonly nameAr = signal('');
  protected readonly type = signal<OrganizationType>('Ministry');
  protected readonly parentId = signal<string | null>(null);
  protected readonly brief = signal('');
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
  protected readonly maxUsers = signal('25');
  protected readonly partnerDays = signal('');

  protected readonly submitting = signal(false);
  protected readonly error = signal<string | null>(null);
  private nextKey = 1;

  /** Regions default to the coverage until someone changes them. */
  protected readonly permittedRegions = computed(() => this.regions() ?? this.coverage());

  /** Quick checks so people can't continue with an incomplete step; the server validates everything again. */
  protected readonly canContinue = computed(() =>
    [
      this.name().trim().length > 0 && this.brief().trim().length > 0 && this.brief().trim().length <= 160,
      blankOrWhole(this.responseMinutes(), 1440),
      this.offerings().every((o) => o.description.trim().length > 0 && blankOrWhole(o.capacity, 1_000_000)),
      this.coverage().size > 0 && this.sites().every((s) => s.name.trim().length > 0 && s.point !== null),
      blankOrWhole(this.staff(), 100_000) && blankOrWhole(this.mobileUnits(), 10_000),
      contactIsValid(this.focal()) && [this.adminContact(), this.escalationContact()].every((c) => isBlank(c) || contactIsValid(c)),
      whole(this.maxUsers(), 5000) !== null && whole(this.maxUsers(), 5000)! > 0 && (this.partnerDays().trim() === '' || (whole(this.partnerDays(), 365) ?? 0) > 0),
      true,
    ][this.step()],
  );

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
    // Editing: fill the form once from the stored organisation.
    let filled = false;
    effect(() => {
      const id = this.id();
      const organization = id ? this.organizations.value()?.find((o) => o.id === id) : undefined;
      if (organization && !filled) {
        filled = true;
        this.fill(organization);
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

  protected rowsOf(capability: Capability): OfferingRow[] {
    return this.offerings().filter((o) => o.capability === capability);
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

  protected lookupName(code: string): string {
    const lookup = this.activeLookups().find((l) => l.code === code);
    return lookup ? this.language.pick(lookup) : code;
  }

  private command(): RegisterOrganization {
    return {
      name: this.name().trim(),
      nameAr: this.nameAr().trim() || null,
      type: this.type(),
      parentId: this.parentId(),
      briefDescription: this.brief().trim(),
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
        maxUsers: whole(this.maxUsers(), 5000) ?? 25,
        partnerAccountDays: whole(this.partnerDays(), 365),
      },
    };
  }

  private fill(o: Organization): void {
    this.name.set(o.name);
    this.nameAr.set(o.nameAr ?? '');
    this.type.set(o.type);
    this.parentId.set(o.parentId);
    this.brief.set(o.briefDescription);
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
    this.permittedModules.set(new Set(o.permissions.modules));
    this.regions.set(new Set(o.permissions.regions));
    this.sensitivity.set(o.permissions.sensitivity);
    this.maxUsers.set(o.permissions.maxUsers.toString());
    this.partnerDays.set(o.permissions.partnerAccountDays?.toString() ?? '');
  }

  protected submit(): void {
    const id = this.id();
    this.submitting.set(true);
    this.error.set(null);
    (id ? this.api.update(id, this.command()) : this.api.register(this.command())).subscribe({
      next: () => void this.router.navigate(['/organizations']),
      error: (response: HttpErrorResponse) => {
        this.submitting.set(false);
        this.error.set(this.language.error(response));
      },
    });
  }
}
