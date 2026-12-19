import { ChangeDetectionStrategy, Component, computed, inject, signal, viewChild } from '@angular/core';
import { NgTemplateOutlet } from '@angular/common';
import { rxResource } from '@angular/core/rxjs-interop';
import { of } from 'rxjs';
import { RouterLink } from '@angular/router';
import { CurrentUser } from '../../core/auth/current-user';
import { Roles, organizationManagers, userViewers } from '../../core/auth/roles';
import { Language } from '../../core/i18n/language';
import { ReasonDialog } from '../../shared/reason-dialog';
import { IncidentsApi } from '../incidents/incidents.api';
import { OrganizationDecisions } from './organization-decisions';
import { OrganizationsApi } from './organizations.api';
import { LookupKind, LookupsApi, lookupName } from './lookups.api';
import { buildTree } from './organization-tree';
import { applyDecision } from './organization.models';

@Component({
  selector: 'app-organizations-page',
  imports: [RouterLink, NgTemplateOutlet, ReasonDialog],
  providers: [OrganizationDecisions],
  templateUrl: './organizations-page.html',
  styleUrl: './organizations-page.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class OrganizationsPage {
  private readonly api = inject(OrganizationsApi);
  private readonly user = inject(CurrentUser);
  protected readonly language = inject(Language);
  protected readonly t = this.language.t;
  protected readonly decisions = inject(OrganizationDecisions);

  private readonly incidentsApi = inject(IncidentsApi);
  private readonly lookupsApi = inject(LookupsApi);
  private readonly lookups = rxResource({ stream: () => this.lookupsApi.list() });
  protected readonly organizations = rxResource({ stream: () => this.api.list() });
  protected readonly tree = computed(() => buildTree(this.organizations.value() ?? []));
  protected readonly selectedId = signal<string | null>(null);
  /** The full profile of the selected organisation; the list carries only what the tree needs. */
  private readonly details = rxResource({
    params: () => this.selectedId(),
    stream: ({ params }) => (params ? this.api.get(params) : of(null)),
  });
  protected readonly selected = computed(() => {
    const organization = this.details.hasValue() ? this.details.value() : null;
    return organization?.id === this.selectedId() ? organization : null;
  });
  protected readonly detailsError = computed(() => !!this.details.error());
  /** Incidents this organisation was proposed or requested for. */
  protected readonly organizationIncidents = rxResource({
    params: () => this.selectedId(),
    stream: ({ params }) => (params ? this.incidentsApi.list({ organizationId: params }) : of([])),
  });
  protected readonly parentName = computed(() => {
    const parentId = this.selected()?.parentId;
    return this.organizations.value()?.find((o) => o.id === parentId)?.name ?? null;
  });
  protected readonly canManage = computed(() => this.user.hasAnyRole(organizationManagers));
  protected readonly canDecide = computed(() => this.user.hasAnyRole([Roles.eocSupervisor]));
  protected readonly canSeeUsers = computed(() => this.user.hasAnyRole(userViewers));

  /** A lookup code's name in the current language. */
  protected lookupName(kind: LookupKind, code: string | null): string {
    return lookupName(this.lookups.hasValue() ? this.lookups.value() : [], kind, code, (l) => this.language.pick(l));
  }

  private readonly suspendDialog = viewChild.required(ReasonDialog);

  protected askToSuspend(): void {
    this.suspendDialog().open();
  }

  protected decide(decision: 'approve' | 'suspend' | 'reinstate', reason: string | null = null): void {
    const organization = this.selected();
    if (organization) {
      this.decisions.run(this.organizations, organization, decision, reason, () =>
        this.details.update((current) => (current ? applyDecision(current, decision, reason) : current)));
    }
  }
}
