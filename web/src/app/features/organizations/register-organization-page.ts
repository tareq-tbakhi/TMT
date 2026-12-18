import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { HttpErrorResponse } from '@angular/common/http';
import { rxResource } from '@angular/core/rxjs-interop';
import { Router, RouterLink } from '@angular/router';
import { Language } from '../../core/i18n/language';
import { TranslationKey } from '../../core/i18n/translations';
import { inputValue } from '../../shared/input-value';
import { MapPoint, MapView } from '../../shared/map/map-view';
import { Capability, Governorate, Offering, OrganizationType, capabilities, governorates, organizationTypes } from './organization.models';
import { OrganizationsApi } from './organizations.api';

/** Organization.MaxOfferingCapacity on the server. */
const maxCapacity = 1_000_000;

/** Five-step registration (FR-ADMIN-09). The new organisation stays pending until the EOC Supervisor vets and approves it. */
@Component({
  selector: 'app-register-organization-page',
  imports: [RouterLink, MapView],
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

  protected readonly types = organizationTypes;
  protected readonly capabilityOptions = capabilities;
  protected readonly governorateOptions = governorates;
  protected readonly steps: TranslationKey[] = ['wizard.basics', 'wizard.capabilities', 'wizard.coverage', 'wizard.contact', 'wizard.review'];

  protected readonly approvedParents = rxResource({ stream: () => this.api.list('Approved') });

  protected readonly step = signal(0);
  protected readonly name = signal('');
  protected readonly type = signal<OrganizationType>('Ministry');
  protected readonly parentId = signal<string | null>(null);
  protected readonly selectedCapabilities = signal<ReadonlySet<Capability>>(new Set());
  protected readonly location = signal<MapPoint | null>(null);
  /** What the organisation offers per selected capability; capacity is optional. */
  protected readonly offerings = signal<Partial<Record<Capability, { description: string; capacity: string }>>>({});
  protected readonly coverage = signal<ReadonlySet<Governorate>>(new Set());
  protected readonly contactName = signal('');
  protected readonly contactPhone = signal('');
  protected readonly contactEmail = signal('');
  protected readonly registrationNumber = signal('');
  protected readonly submitting = signal(false);
  protected readonly error = signal<string | null>(null);

  /** Quick checks so people can't continue with an empty step; the server validates everything again. */
  protected readonly canContinue = computed(() =>
    [
      this.name().trim().length > 0,
      true,
      this.coverage().size > 0,
      this.contactName().trim().length > 0 && (this.contactPhone().match(/\d/g)?.length ?? 0) >= 6 && /^\S+@\S+\.\S+$/.test(this.contactEmail().trim()),
      true,
    ][this.step()],
  );
  protected readonly parentName = computed(
    () => this.approvedParents.value()?.find((o) => o.id === this.parentId())?.name ?? this.t('org.noParent'),
  );

  protected toggle<T>(set: ReturnType<typeof signal<ReadonlySet<T>>>, value: T): void {
    set.update((current) => {
      const next = new Set(current);
      if (!next.delete(value)) {
        next.add(value);
      }
      return next;
    });
  }

  protected offering(capability: Capability): { description: string; capacity: string } {
    return this.offerings()[capability] ?? { description: '', capacity: '' };
  }

  protected setOffering(capability: Capability, field: 'description' | 'capacity', event: Event): void {
    const value = inputValue(event);
    this.offerings.update((current) => ({ ...current, [capability]: { ...this.offering(capability), [field]: value } }));
  }

  /** Offerings for the selected capabilities that have a description; a capacity that is not a whole number up to the server maximum is left out. */
  private offeringsToSend(): Offering[] {
    return [...this.selectedCapabilities()]
      .map((capability) => ({ capability, ...this.offering(capability) }))
      .filter((o) => o.description.trim().length > 0)
      .map((o) => ({
        capability: o.capability,
        description: o.description.trim(),
        capacity: /^\d{1,7}$/.test(o.capacity.trim()) && Number(o.capacity.trim()) <= maxCapacity ? Number(o.capacity.trim()) : null,
      }));
  }

  protected setType(event: Event): void {
    this.type.set(inputValue(event) as OrganizationType);
  }

  protected selectAllGovernorates(): void {
    this.coverage.set(new Set(governorates));
  }

  protected submit(): void {
    this.submitting.set(true);
    this.error.set(null);
    this.api
      .register({
        name: this.name().trim(),
        type: this.type(),
        parentId: this.parentId(),
        capabilities: [...this.selectedCapabilities()],
        coverage: [...this.coverage()],
        contactName: this.contactName().trim(),
        contactPhone: this.contactPhone().trim(),
        contactEmail: this.contactEmail().trim(),
        registrationNumber: this.registrationNumber().trim() || null,
        latitude: this.location()?.latitude ?? null,
        longitude: this.location()?.longitude ?? null,
        offerings: this.offeringsToSend(),
      })
      .subscribe({
        next: () => void this.router.navigate(['/organizations']),
        error: (response: HttpErrorResponse) => {
          this.submitting.set(false);
          this.error.set(this.language.error(response));
        },
      });
  }
}
