import { ChangeDetectionStrategy, Component, ElementRef, computed, inject, input, linkedSignal, signal, viewChild } from '@angular/core';
import { HttpErrorResponse } from '@angular/common/http';
import { rxResource } from '@angular/core/rxjs-interop';
import { Router } from '@angular/router';
import { Observable, of } from 'rxjs';
import { CurrentUser } from '../../core/auth/current-user';
import { Roles } from '../../core/auth/roles';
import { Language } from '../../core/i18n/language';
import { inputValue } from '../../shared/input-value';
import { LookupsApi, lookupName } from '../organizations/lookups.api';
import { OrganizationsApi } from '../organizations/organizations.api';
import { ProfileApi } from '../profile/profile.api';
import { FieldTeams } from './field-teams';
import { organizationsWithin } from './organizations-within';
import { Team, TeamsApi } from './teams.api';
import { Member, MemberDetails, UsersApi } from './users.api';

/** The member being edited: the details form, kept apart from the list until it is saved. */
interface EditForm extends MemberDetails {
  member: Member;
}

/** Volunteers need an end date: at most a year ahead. Mirrors UserProfile on the server. */
const volunteerRole = 'volunteer';
const maxAccessDays = 366;

function isoDate(days: number): string {
  return new Date(Date.now() + days * 86_400_000).toISOString().slice(0, 10);
}

/**
 * Organisation users and field teams (FR-ADMIN-10). The system admin appoints each organisation's first admin; that
 * admin adds the organisation's staff and volunteers, puts them in field teams, changes their role, resets a lost
 * sign-in and disables accounts. Every new or reset account gets a one-time password and must set up an authenticator.
 */
@Component({
  selector: 'app-users-page',
  imports: [FieldTeams],
  templateUrl: './users-page.html',
  styleUrl: './users-page.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class UsersPage {
  private readonly api = inject(UsersApi);
  private readonly teamsApi = inject(TeamsApi);
  private readonly router = inject(Router);
  private readonly user = inject(CurrentUser);
  protected readonly language = inject(Language);
  protected readonly t = this.language.t;
  protected readonly inputValue = inputValue;
  protected readonly today = isoDate(0);
  protected readonly lastDay = isoDate(maxAccessDays);

  /** From the address (?organizationId=…), so the organisations page can link here. */
  readonly organizationId = input<string>();

  protected readonly isSystemAdmin = computed(() => this.user.hasAnyRole([Roles.systemAdmin]));
  protected readonly canManage = computed(() => this.user.hasAnyRole([Roles.systemAdmin, Roles.orgAdmin]));
  private readonly seesAll = computed(() => this.user.hasAnyRole([Roles.systemAdmin, Roles.eocSupervisor]));

  private readonly organizationsApi = inject(OrganizationsApi);
  private readonly profileApi = inject(ProfileApi);
  private readonly lookupsApi = inject(LookupsApi);
  private readonly allOrganizations = rxResource({ stream: () => this.organizationsApi.list() });
  private readonly myProfile = rxResource({
    params: () => !this.seesAll(),
    stream: ({ params }) => (params ? this.profileApi.me() : of(null)),
  });
  private readonly lookupsResource = rxResource({ stream: () => this.lookupsApi.list() });
  protected readonly lookups = computed(() => (this.lookupsResource.hasValue() ? this.lookupsResource.value() : []));
  protected readonly skillOptions = computed(() => this.lookups().filter((l) => l.kind === 'Skill'));

  protected readonly organizations = computed(() => {
    const all = this.allOrganizations.hasValue() ? this.allOrganizations.value() : [];
    const me = this.myProfile.hasValue() ? this.myProfile.value() : null;
    return this.seesAll() ? all : organizationsWithin(all, me?.organizationId ?? null);
  });

  protected readonly selectedId = linkedSignal(() => this.organizationId() ?? '');
  protected readonly selected = computed(() => this.organizations().find((o) => o.id === this.selectedId()) ?? null);

  /** The selected organisation's profile: the governorates and team types its field teams may have. */
  private readonly profile = rxResource({
    params: () => this.selectedId(),
    stream: ({ params }) => (params ? this.organizationsApi.get(params) : of(null)),
  });
  protected readonly coverage = computed(() => (this.profile.hasValue() ? this.profile.value()?.coverage : null) ?? []);
  protected readonly teamTypes = computed(() => {
    const fieldWork = this.profile.hasValue() ? this.profile.value()?.fieldWork : null;
    return fieldWork?.inField ? fieldWork.teamTypes : [];
  });

  protected readonly members = rxResource({
    params: () => this.selectedId(),
    stream: ({ params }) => (params ? this.api.list(params) : of([])),
  });
  protected readonly memberList = computed(() => (this.members.hasValue() ? this.members.value() : []));

  protected readonly teams = rxResource({
    params: () => this.selectedId(),
    stream: ({ params }) => (params ? this.teamsApi.list(params) : of([])),
  });
  protected readonly teamList = computed(() => (this.teams.hasValue() ? this.teams.value() : []));
  private readonly teamNames = computed(() => new Map(this.teamList().map((t) => [t.id, t.name])));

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
  protected readonly phone = signal('');
  protected readonly role = linkedSignal(() => this.assignableRoles()[0] ?? '');
  protected readonly accessUntil = signal('');
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);

  /** Held only while the dialog is open, then dropped. */
  protected readonly oneTimePassword = signal<{ title: 'users.created' | 'users.resetDone'; name: string; email: string; password: string } | null>(null);
  protected readonly copied = signal(false);
  private readonly passwordDialog = viewChild.required<ElementRef<HTMLDialogElement>>('passwordDialog');

  protected readonly editing = signal<EditForm | null>(null);
  private readonly editDialog = viewChild.required<ElementRef<HTMLDialogElement>>('editDialog');
  protected readonly resetting = signal<Member | null>(null);
  private readonly resetDialog = viewChild.required<ElementRef<HTMLDialogElement>>('resetDialog');

  protected readonly canAdd = computed(
    () =>
      !this.busy() &&
      this.firstName().trim().length > 0 &&
      this.lastName().trim().length > 0 &&
      /^\S+@\S+\.\S+$/.test(this.email().trim()) &&
      this.role().length > 0 &&
      (this.role() !== volunteerRole || this.accessUntil() !== ''),
  );

  /** Roles to choose from when editing: those the caller may give, plus the member's current one. */
  protected readonly editRoles = computed(() => {
    const current = this.editing()?.member.role;
    const roles = this.assignableRoles();
    return current && !roles.includes(current) ? [current, ...roles] : roles;
  });

  /** Skills to pick: the active ones, plus any retired one the member still holds. */
  protected readonly editSkills = computed(() => {
    const held = this.editing()?.member.skills ?? [];
    const active = this.skillOptions().map((l) => l.code);
    return [...active, ...held.filter((code) => !active.includes(code))];
  });

  protected readonly canSaveEdit = computed(() => {
    const form = this.editing();
    return !!form && !this.busy() && (form.role !== volunteerRole || !!form.accessUntil);
  });

  protected isVolunteer(role: string): boolean {
    return role === volunteerRole;
  }

  protected teamName(id: string | null): string {
    return (id && this.teamNames().get(id)) || '';
  }

  protected skills(member: Member): string {
    return member.skills.map((code) => this.skillName(code)).join(this.language.current() === 'ar' ? '، ' : ', ');
  }

  protected skillName(code: string): string {
    return lookupName(this.lookups(), 'Skill', code, (l) => this.language.pick(l));
  }

  protected choose(organizationId: string): void {
    this.selectedId.set(organizationId);
    this.error.set(null);
    void this.router.navigate([], { queryParams: { organizationId: organizationId || null }, replaceUrl: true });
  }

  /** Only the system admin changes an organisation admin, so one admin cannot lock out another. */
  protected canChange(member: Member): boolean {
    return this.canManage() && (member.role !== Roles.orgAdmin || this.isSystemAdmin());
  }

  protected add(event: Event): void {
    event.preventDefault();
    const organizationId = this.selectedId();
    if (!this.canAdd() || !organizationId) return;
    const command = {
      organizationId,
      email: this.email().trim(),
      firstName: this.firstName().trim(),
      lastName: this.lastName().trim(),
      role: this.role(),
      phone: this.phone().trim() || null,
      accessUntil: this.accessUntil() || null,
    };
    this.run(this.api.add(command), ({ member, temporaryPassword }) => {
      this.members.update((list) => [...(list ?? []), member]);
      this.firstName.set('');
      this.lastName.set('');
      this.email.set('');
      this.phone.set('');
      this.accessUntil.set('');
      this.showPassword('users.created', member, temporaryPassword);
    });
  }

  protected toggle(member: Member): void {
    this.run(this.api.setDisabled(member.id, !member.isDisabled), () =>
      this.members.update((list) => list?.map((m) => (m.id === member.id ? { ...m, isDisabled: !m.isDisabled } : m))));
  }

  protected startEdit(member: Member): void {
    this.error.set(null);
    this.editing.set({ member, role: member.role, teamId: member.teamId, skills: [...member.skills], phone: member.phone, accessUntil: member.accessUntil });
    this.editDialog().nativeElement.showModal();
  }

  protected setEdit<K extends keyof MemberDetails>(field: K, value: MemberDetails[K]): void {
    this.editing.update((form) => (form ? { ...form, [field]: value } : form));
  }

  protected toggleSkill(code: string): void {
    const form = this.editing();
    if (form) this.setEdit('skills', form.skills.includes(code) ? form.skills.filter((s) => s !== code) : [...form.skills, code]);
  }

  protected saveEdit(event: Event): void {
    event.preventDefault();
    const form = this.editing();
    if (!form || !this.canSaveEdit()) return;
    const { member, ...details } = form;
    this.run(this.api.update(member.id, { ...details, phone: details.phone?.trim() || null, accessUntil: details.accessUntil || null }), (saved) => {
      this.members.update((list) => list?.map((m) => (m.id === saved.id ? saved : m)));
      this.teams.reload();
      this.editDialog().nativeElement.close();
    });
  }

  protected askReset(member: Member): void {
    this.error.set(null);
    this.resetting.set(member);
    this.resetDialog().nativeElement.showModal();
  }

  protected reset(): void {
    const member = this.resetting();
    if (!member) return;
    this.resetDialog().nativeElement.close();
    this.run(this.api.resetSignIn(member.id), ({ temporaryPassword }) => this.showPassword('users.resetDone', member, temporaryPassword));
  }

  protected teamSaved(team: Team): void {
    this.teams.update((list) => (list?.some((t) => t.id === team.id) ? list.map((t) => (t.id === team.id ? team : t)) : [...(list ?? []), team]));
  }

  protected teamRemoved(id: string): void {
    this.teams.update((list) => list?.filter((t) => t.id !== id));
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

  private showPassword(title: 'users.created' | 'users.resetDone', member: Member, password: string): void {
    this.copied.set(false);
    this.oneTimePassword.set({ title, name: `${member.firstName} ${member.lastName}`, email: member.email, password });
    this.passwordDialog().nativeElement.showModal();
  }

  /** One request at a time; errors show under the list. */
  private run<T>(request: Observable<T>, done: (value: T) => void): void {
    this.busy.set(true);
    this.error.set(null);
    request.subscribe({
      next: (value) => {
        this.busy.set(false);
        done(value);
      },
      error: (response: HttpErrorResponse) => {
        this.busy.set(false);
        this.error.set(this.language.error(response));
      },
    });
  }
}
