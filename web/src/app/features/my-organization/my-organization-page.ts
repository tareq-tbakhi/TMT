import { ChangeDetectionStrategy, Component, computed, inject, linkedSignal } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { Language } from '../../core/i18n/language';
import { inputValue } from '../../shared/input-value';
import { OrganizationsApi } from '../organizations/organizations.api';

/**
 * The stakeholder's own workspace: an organisation admin keeps its organisation (and the units below it) up to date,
 * manages its users, and sees which requested changes wait for the EOC Supervisor.
 */
@Component({
  selector: 'app-my-organization-page',
  imports: [RouterLink],
  templateUrl: './my-organization-page.html',
  styleUrl: './my-organization-page.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class MyOrganizationPage {
  private readonly api = inject(OrganizationsApi);
  protected readonly language = inject(Language);
  protected readonly t = this.language.t;
  protected readonly inputValue = inputValue;

  protected readonly organizations = rxResource({ stream: () => this.api.mine() });
  private readonly list = computed(() => (this.organizations.hasValue() ? this.organizations.value() : []));
  /** The admin's own organisation is the one whose parent is outside the list. */
  protected readonly ordered = computed(() => {
    const ids = new Set(this.list().map((o) => o.id));
    return [...this.list()].sort((a, b) => Number(!!a.parentId && ids.has(a.parentId)) - Number(!!b.parentId && ids.has(b.parentId)));
  });
  protected readonly selectedId = linkedSignal(() => this.ordered()[0]?.id ?? '');
  protected readonly selected = computed(() => this.list().find((o) => o.id === this.selectedId()) ?? null);
}
