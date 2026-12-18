import { ChangeDetectionStrategy, Component, ElementRef, computed, inject, input, linkedSignal, signal, viewChild } from '@angular/core';
import { HttpErrorResponse } from '@angular/common/http';
import { rxResource } from '@angular/core/rxjs-interop';
import { Router } from '@angular/router';
import { of } from 'rxjs';
import { CurrentUser } from '../../core/auth/current-user';
import { Roles } from '../../core/auth/roles';
import { Language } from '../../core/i18n/language';
import { inputValue } from '../../shared/input-value';
import { OrganizationsApi } from '../organizations/organizations.api';
import { ProfileApi } from '../profile/profile.api';
import { organizationsWithin } from './organizations-within';
import { Member, UsersApi } from './users.api';

/**
 * Organisation users (FR-ADMIN-10). The system admin appoints each organisation's first admin; that admin adds the
 * organisation's staff. Every new account gets a one-time password and must set up an authenticator at first sign-in.
 */
@Component({
  selector: 'app-users-page',
  templateUrl: './users-page.html',
  styleUrl: './users-page.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class UsersPage {
  private readonly api = inject(UsersApi);
  private readonly router = inject(Router);
  private readonly user = inject(CurrentUser);
  protected readonly language = inject(Language);
  protected readonly t = this.language.t;
  protected readonly inputValue = inputValue;

  /** From the address (?organizationId=…), so the organisations page can link here. */
  readonly organizationId = input<string>();

  protected readonly isSystemAdmin = computed(() => this.user.hasAnyRole([Roles.systemAdmin]));
  protected readonly canManage = computed(() => this.user.hasAnyRole([Roles.systemAdmin, Roles.orgAdmin]));
  private readonly seesAll = computed(() => this.user.hasAnyRole([Roles.systemAdmin, Roles.eocSupervisor]));

  private readonly organizationsApi = inject(OrganizationsApi);
  private readonly profileApi = inject(ProfileApi);
  private readonly allOrganizations = rxResource({ stream: () => this.organizationsApi.list() });
  private readonly myProfile = rxResource({
    params: () => !this.seesAll(),
    stream: ({ params }) => (params ? this.profileApi.me() : of(null)),
  });

  protected readonly organizations = computed(() => {
    const all = this.allOrganizations.hasValue() ? this.allOrganizations.value() : [];
    const me = this.myProfile.hasValue() ? this.myProfile.value() : null;
    return this.seesAll() ? all : organizationsWithin(all, me?.organizationId ?? null);
  });

  protected readonly selectedId = linkedSignal(() => this.organizationId() ?? '');
  protected readonly selected = computed(() => this.organizations().find((o) => o.id === this.selectedId()) ?? null);

  protected readonly members = rxResource({
    params: () => this.selectedId(),
    stream: ({ params }) => (params ? this.api.list(params) : of([])),
  });

  protected readonly membersError = computed(() => {
    const error = this.members.error();
    if (!error) return null;
    return error instanceof HttpErrorResponse ? this.language.error(error) : this.t('common.loadError');
  });

  protected readonly roles = rxResource({
    params: () => (this.canManage() ? this.selectedId() : ''),
    stream: ({ params }) => (params ? this.api.assignableRoles(params) : of([])),
  });

  /** Empty when the organisation takes no new users or is out of reach; the server checks again on add. */
  protected readonly assignableRoles = computed(() => (this.roles.hasValue() ? this.roles.value() : []));

  protected readonly firstName = signal('');
  protected readonly lastName = signal('');
  protected readonly email = signal('');
  protected readonly role = linkedSignal(() => this.assignableRoles()[0] ?? '');
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);

  /** Held only while the dialog is open, then dropped. */
  protected readonly oneTimePassword = signal<{ name: string; email: string; password: string } | null>(null);
  protected readonly copied = signal(false);
  private readonly passwordDialog = viewChild.required<ElementRef<HTMLDialogElement>>('passwordDialog');

  protected readonly canAdd = computed(
    () =>
      !this.busy() &&
      this.firstName().trim().length > 0 &&
      this.lastName().trim().length > 0 &&
      /^\S+@\S+\.\S+$/.test(this.email().trim()) &&
      this.role().length > 0,
  );

  protected choose(organizationId: string): void {
    this.selectedId.set(organizationId);
    this.error.set(null);
    void this.router.navigate([], { queryParams: { organizationId: organizationId || null }, replaceUrl: true });
  }

  /** Only the system admin changes an organisation admin, so one admin cannot lock out another. */
  protected canToggle(member: Member): boolean {
    return this.canManage() && (member.role !== Roles.orgAdmin || this.isSystemAdmin());
  }

  protected add(event: Event): void {
    event.preventDefault();
    const organizationId = this.selectedId();
    if (!this.canAdd() || !organizationId) return;
    this.busy.set(true);
    this.error.set(null);
    this.api
      .add({ organizationId, email: this.email().trim(), firstName: this.firstName().trim(), lastName: this.lastName().trim(), role: this.role() })
      .subscribe({
        next: ({ member, temporaryPassword }) => {
          this.busy.set(false);
          this.members.update((list) => [...(list ?? []), member]);
          this.firstName.set('');
          this.lastName.set('');
          this.email.set('');
          this.copied.set(false);
          this.oneTimePassword.set({ name: `${member.firstName} ${member.lastName}`, email: member.email, password: temporaryPassword });
          this.passwordDialog().nativeElement.showModal();
        },
        error: (response: HttpErrorResponse) => {
          this.busy.set(false);
          this.error.set(this.language.error(response));
        },
      });
  }

  protected toggle(member: Member): void {
    this.busy.set(true);
    this.error.set(null);
    this.api.setDisabled(member.id, !member.isDisabled).subscribe({
      next: () => {
        this.busy.set(false);
        this.members.update((list) => list?.map((m) => (m.id === member.id ? { ...m, isDisabled: !m.isDisabled } : m)));
      },
      error: (response: HttpErrorResponse) => {
        this.busy.set(false);
        this.error.set(this.language.error(response));
      },
    });
  }

  protected async copyPassword(): Promise<void> {
    const shown = this.oneTimePassword();
    if (!shown) return;
    try {
      await navigator.clipboard.writeText(shown.password);
      this.copied.set(true);
    } catch {
      // Clipboard blocked: the password stays on screen to read out or type.
    }
  }

  protected closePassword(): void {
    this.passwordDialog().nativeElement.close();
  }
}
