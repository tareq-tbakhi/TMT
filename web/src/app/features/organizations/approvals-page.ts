import { ChangeDetectionStrategy, Component, computed, inject, signal, viewChild } from '@angular/core';
import { HttpErrorResponse } from '@angular/common/http';
import { rxResource } from '@angular/core/rxjs-interop';
import { Language } from '../../core/i18n/language';
import { ReasonDialog } from '../../shared/reason-dialog';
import { Governorate, Offering, Organization } from './organization.models';
import { LookupsApi, lookupName } from './lookups.api';
import { OrganizationDecisions } from './organization-decisions';
import { OrganizationsApi } from './organizations.api';

/** EOC Supervisor's queue: vet each pending organisation, then approve or reject it. */
@Component({
  selector: 'app-approvals-page',
  imports: [ReasonDialog],
  providers: [OrganizationDecisions],
  templateUrl: './approvals-page.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ApprovalsPage {
  private readonly api = inject(OrganizationsApi);
  protected readonly language = inject(Language);
  protected readonly t = this.language.t;
  protected readonly decisions = inject(OrganizationDecisions);

  /** The queue in full: pending registrations and waiting change requests. */
  protected readonly organizations = rxResource({ stream: () => this.api.review() });
  protected readonly pending = computed(() => (this.organizations.value() ?? []).filter((o) => o.status === 'Pending'));
  /** Parents' names come from the light list. */
  private readonly all = rxResource({ stream: () => this.api.list() });
  private readonly names = computed(() => new Map((this.all.value() ?? []).map((o) => [o.id, o.name])));

  private readonly lookupsApi = inject(LookupsApi);
  private readonly lookups = rxResource({ stream: () => this.lookupsApi.list() });

  /** Organisations with a waiting change to their services, governorates or permissions. */
  protected readonly changes = computed(() => (this.organizations.value() ?? []).filter((o) => o.pendingChange));
  protected readonly diffs = computed(() => new Map(this.changes().map((o) => [o.id, this.diff(o)])));
  protected readonly changeBusy = signal(false);
  private readonly rejectChangeDialog = viewChild.required<ReasonDialog>('rejectChangeDialog');
  private readonly changing = signal<Organization | null>(null);

  /** What the request adds and removes, in words a supervisor can check. */
  private diff(organization: Organization): { added: string[]; removed: string[]; addedGov: Governorate[]; removedGov: Governorate[] } {
    const change = organization.pendingChange!;
    const key = (o: Offering) => `${o.capability}/${o.kind ?? ''}`;
    const live = new Set(organization.offerings.map(key));
    const asked = new Set(change.offerings.map(key));
    return {
      added: change.offerings.filter((o) => !live.has(key(o))).map((o) => this.service(o)),
      removed: organization.offerings.filter((o) => !asked.has(key(o))).map((o) => this.service(o)),
      addedGov: change.coverage.filter((g) => !organization.coverage.includes(g)),
      removedGov: organization.coverage.filter((g) => !change.coverage.includes(g)),
    };
  }

  private service(offering: Offering): string {
    const kind = offering.kind ? lookupName(this.lookups.hasValue() ? this.lookups.value() : [], 'ServiceKind', offering.kind, (l) => this.language.pick(l)) : '';
    return `${this.language.label('capability', offering.capability)}${kind ? ' · ' + kind : ''}: ${offering.description}`;
  }

  protected approveChange(organization: Organization): void {
    this.sendChange(organization, 'approve', null);
  }

  protected askToRejectChange(organization: Organization): void {
    this.changing.set(organization);
    this.rejectChangeDialog().open();
  }

  protected rejectChange(reason: string): void {
    const organization = this.changing();
    if (organization) this.sendChange(organization, 'reject', reason);
  }

  private sendChange(organization: Organization, decision: 'approve' | 'reject', reason: string | null): void {
    if (this.changeBusy()) return;
    this.changeBusy.set(true);
    this.decisions.error.set(null);
    this.api.decideChange(organization.id, decision, reason).subscribe({
      next: () => {
        this.changeBusy.set(false);
        const change = organization.pendingChange!;
        this.organizations.update((items) => items?.map((o) => (o.id !== organization.id ? o : decision === 'approve'
          ? { ...o, capabilities: change.capabilities, offerings: change.offerings, coverage: change.coverage, permissions: change.permissions ?? o.permissions, pendingChange: null, changeRejectionReason: null }
          : { ...o, pendingChange: null, changeRejectionReason: reason })));
      },
      error: (response: HttpErrorResponse) => {
        this.changeBusy.set(false);
        this.decisions.error.set(this.language.error(response));
      },
    });
  }

  private readonly rejectDialog = viewChild.required<ReasonDialog>('rejectDialog');
  private readonly rejecting = signal<Organization | null>(null);

  protected parentName(organization: Organization): string {
    return (organization.parentId && this.names().get(organization.parentId)) || this.t('org.noParent');
  }

  protected approve(organization: Organization): void {
    this.decisions.run(this.organizations, organization, 'approve');
  }

  protected askToReject(organization: Organization): void {
    this.rejecting.set(organization);
    this.rejectDialog().open();
  }

  protected reject(reason: string): void {
    const organization = this.rejecting();
    if (organization) {
      this.decisions.run(this.organizations, organization, 'reject', reason);
    }
  }
}
