import { ChangeDetectionStrategy, Component, computed, inject, signal, viewChild } from '@angular/core';
import { HttpErrorResponse } from '@angular/common/http';
import { rxResource } from '@angular/core/rxjs-interop';
import { of } from 'rxjs';
import { CurrentUser } from '../../core/auth/current-user';
import { incidentCoordinators, incidentReporters } from '../../core/auth/roles';
import { Language } from '../../core/i18n/language';
import { TranslationKey } from '../../core/i18n/translations';
import { inputValue } from '../../shared/input-value';
import { MapMarker, MapPoint, MapView } from '../../shared/map/map-view';
import { ReasonDialog } from '../../shared/reason-dialog';
import { Incident, IncidentDetail, parseRouterOutput, severityTones } from '../incidents/incident.models';
import { IncidentsApi } from '../incidents/incidents.api';
import { OrganizationsApi } from '../organizations/organizations.api';

type Panel = 'list' | 'report';

/** The console's slate for what is not an incident (--t-sev-undetermined). */
const organizationTone = '#4b5a72';

/** Common operating picture: organisations and incidents on a street map, reporting, the router's proposals and the coordinator's decisions. */
@Component({
  selector: 'app-dashboard-page',
  imports: [MapView, ReasonDialog],
  templateUrl: './dashboard-page.html',
  styleUrl: './dashboard-page.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class DashboardPage {
  private readonly incidentsApi = inject(IncidentsApi);
  private readonly organizationsApi = inject(OrganizationsApi);
  private readonly user = inject(CurrentUser);
  protected readonly language = inject(Language);
  protected readonly t = this.language.t;
  protected readonly inputValue = inputValue;

  protected readonly canReport = computed(() => this.user.hasAnyRole(incidentReporters));
  protected readonly canCoordinate = computed(() => this.user.hasAnyRole(incidentCoordinators));

  protected readonly organizations = rxResource({ stream: () => this.organizationsApi.list('Approved') });
  protected readonly incidents = rxResource({ stream: () => this.incidentsApi.list() });

  protected readonly panel = signal<Panel>('list');
  protected readonly selectedId = signal<string | null>(null);
  protected readonly selectedIncidentId = computed(() => {
    const id = this.selectedId();
    return id && this.incidents.value()?.some((i) => i.id === id) ? id : null;
  });
  protected readonly detail = rxResource({
    params: () => this.selectedIncidentId(),
    stream: ({ params }) => (params ? this.incidentsApi.get(params) : of(null)),
  });

  protected readonly selectedOrganization = computed(() => this.organizations.value()?.find((o) => o.id === this.selectedId()) ?? null);
  protected readonly router = computed(() => parseRouterOutput(this.detail.value()?.routingJson ?? '{}'));
  protected readonly routerJson = computed(() => JSON.stringify(this.router(), null, 2));
  protected readonly organizationIncidents = computed(() => {
    const id = this.selectedOrganization()?.id;
    return id ? (this.incidents.value() ?? []).filter((i) => i.assignments.some((a) => a.organizationId === id)) : [];
  });

  protected readonly markers = computed<MapMarker[]>(() => [
    ...(this.organizations.value() ?? [])
      .filter((o) => o.latitude !== null && o.longitude !== null)
      .map((o) => ({
        id: o.id,
        latitude: o.latitude!,
        longitude: o.longitude!,
        kind: 'organization' as const,
        tone: organizationTone,
        title: o.name,
        detail: this.language.list('capability', o.capabilities),
      })),
    ...(this.incidents.value() ?? [])
      .filter((i) => i.status === 'Open' || i.status === 'Active')
      .map((i) => ({
        id: i.id,
        latitude: i.latitude,
        longitude: i.longitude,
        kind: 'incident' as const,
        tone: severityTones[i.severity],
        title: `${i.number} · ${i.title}`,
        detail: `${this.language.label('severity', i.severity)} · ${this.incidentType(i.incidentType)}`,
      })),
  ]);

  // Report form
  protected readonly title = signal('');
  protected readonly description = signal('');
  protected readonly point = signal<MapPoint | null>(null);
  protected readonly submitting = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly busy = signal(false);
  protected readonly canSubmit = computed(() => this.title().trim().length > 0 && this.description().trim().length > 0 && this.point() !== null && !this.submitting());

  private readonly cancelDialog = viewChild.required(ReasonDialog);

  protected incidentType(type: string): string {
    const key = `incidentType.${type}` as TranslationKey;
    const text = this.t(key);
    return text ?? type;
  }

  protected reason(code: string, value: string): string {
    const text = this.t(`reason.${code}` as TranslationKey) ?? code;
    const shown = code === 'covers' || code === 'outside-coverage' ? this.language.label('gov', value) : value;
    return text.replace('{value}', shown);
  }

  protected assignmentFor(incident: Incident, organizationId: string, capability: string) {
    return incident.assignments.find((a) => a.organizationId === organizationId && a.capability === capability) ?? null;
  }

  protected select(id: string): void {
    this.selectedId.set(id);
    this.panel.set('list');
    this.error.set(null);
  }

  protected startReport(): void {
    this.panel.set('report');
    this.selectedId.set(null);
    this.error.set(null);
  }

  protected submit(): void {
    const point = this.point();
    if (!point) return;
    this.submitting.set(true);
    this.error.set(null);
    this.incidentsApi
      .report({ title: this.title().trim(), description: this.description().trim(), latitude: point.latitude, longitude: point.longitude })
      .subscribe({
        next: (detail: IncidentDetail) => {
          this.submitting.set(false);
          this.title.set('');
          this.description.set('');
          this.point.set(null);
          this.incidents.update((list) => [detail.incident, ...(list ?? [])]);
          this.panel.set('list');
          this.selectedId.set(detail.incident.id);
        },
        error: (response: HttpErrorResponse) => {
          this.submitting.set(false);
          this.error.set(this.language.error(response));
        },
      });
  }

  protected request(incident: Incident, assignmentId: string): void {
    this.run(this.incidentsApi.requestAssignment(incident.id, assignmentId));
  }

  protected close(incident: Incident): void {
    this.run(this.incidentsApi.close(incident.id));
  }

  protected askToCancel(): void {
    this.cancelDialog().open();
  }

  protected cancel(reason: string): void {
    const incident = this.detail.value()?.incident;
    if (incident) {
      this.run(this.incidentsApi.cancel(incident.id, reason));
    }
  }

  /** Sends one decision, then reloads the incident and the list so every panel shows the stored state. */
  private run(request: ReturnType<IncidentsApi['close']>): void {
    if (this.busy()) return;
    this.busy.set(true);
    this.error.set(null);
    request.subscribe({
      next: () => {
        this.busy.set(false);
        this.detail.reload();
        this.incidents.reload();
      },
      error: (response: HttpErrorResponse) => {
        this.busy.set(false);
        this.error.set(this.language.error(response));
      },
    });
  }
}
