import { HttpErrorResponse } from '@angular/common/http';
import { Injectable, WritableResource, inject, signal } from '@angular/core';
import { Language } from '../../core/i18n/language';
import { Decision, OrganizationStatus, applyDecision } from './organization.models';
import { OrganizationsApi } from './organizations.api';

/** Runs one status decision at a time for a screen: blocks double clicks, shows errors, and updates the list in place. */
@Injectable()
export class OrganizationDecisions {
  private readonly api = inject(OrganizationsApi);
  private readonly language = inject(Language);

  /** Id of the organisation whose decision is being sent. */
  readonly busy = signal<string | null>(null);
  readonly error = signal<string | null>(null);

  /** `done` runs after the server accepted the decision, for screens that also show the organisation elsewhere. */
  run<T extends { id: string; status: OrganizationStatus }>(
    list: WritableResource<T[] | undefined>, organization: { id: string }, decision: Decision, reason: string | null = null, done?: () => void,
  ): void {
    if (this.busy()) {
      return;
    }
    this.busy.set(organization.id);
    this.error.set(null);
    this.api.decide(organization.id, decision, reason).subscribe({
      next: () => {
        list.update((items) => items?.map((item) => (item.id === organization.id ? applyDecision(item, decision, reason) : item)));
        done?.();
        this.busy.set(null);
      },
      error: (response: HttpErrorResponse) => {
        this.error.set(this.language.error(response));
        this.busy.set(null);
      },
    });
  }
}
