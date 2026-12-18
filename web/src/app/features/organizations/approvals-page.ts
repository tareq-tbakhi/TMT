import { ChangeDetectionStrategy, Component, computed, inject, signal, viewChild } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { Language } from '../../core/i18n/language';
import { ReasonDialog } from '../../shared/reason-dialog';
import { Organization } from './organization.models';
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

  /** All organisations in one request: the queue needs the parents' names too. */
  protected readonly organizations = rxResource({ stream: () => this.api.list() });
  protected readonly pending = computed(() => (this.organizations.value() ?? []).filter((o) => o.status === 'Pending'));
  private readonly names = computed(() => new Map((this.organizations.value() ?? []).map((o) => [o.id, o.name])));

  private readonly rejectDialog = viewChild.required(ReasonDialog);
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
