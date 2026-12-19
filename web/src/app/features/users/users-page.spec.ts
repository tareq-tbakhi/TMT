import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { computed } from '@angular/core';
import { of } from 'rxjs';
import { CurrentUser } from '../../core/auth/current-user';
import { Organization } from '../organizations/organization.models';
import { OrganizationsApi } from '../organizations/organizations.api';
import { ProfileApi } from '../profile/profile.api';
import { LookupsApi } from '../organizations/lookups.api';
import { TeamsApi } from './teams.api';
import { AddMember, Member, MemberDetails, UsersApi } from './users.api';
import { UsersPage } from './users-page';

describe('UsersPage', () => {
  const ministry = { id: 'moh', name: 'Ministry of Health', parentId: null, status: 'Approved' } as Organization;
  const hospital = { id: 'pmc', name: 'Palestine Medical Complex', parentId: 'moh', status: 'Approved' } as Organization;
  const police = { id: 'police', name: 'Palestinian Police', parentId: null, status: 'Approved' } as Organization;

  const setup = async (roles: string[], organizationId?: string) => {
    // jsdom has no modal dialogs.
    HTMLDialogElement.prototype.showModal ??= function (this: HTMLDialogElement) { this.open = true; };
    HTMLDialogElement.prototype.close ??= function (this: HTMLDialogElement) { this.open = false; this.dispatchEvent(new Event('close')); };
    const added: AddMember[] = [];
    const updated: MemberDetails[] = [];
    const existing: Member = {
      id: 'm0', organizationId: 'pmc', email: 'rana@pmc.ps', firstName: 'Rana', lastName: 'Saleh', role: 'hospital-coordinator', isDisabled: false,
      createdAt: '2026-12-18T00:00:00Z', teamId: null, skills: [], phone: null, accessUntil: null,
    };
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        { provide: CurrentUser, useValue: { hasAnyRole: (wanted: readonly string[]) => wanted.some((r) => roles.includes(r)), roles: computed(() => roles) } },
        {
          provide: OrganizationsApi,
          useValue: { list: () => of([ministry, hospital, police]), get: () => of({ ...hospital, coverage: ['nablus'], fieldWork: { inField: true, teamTypes: ['medical-team'] } }) },
        },
        { provide: LookupsApi, useValue: { list: () => of([{ id: 'l1', kind: 'Skill', code: 'paramedic', nameEn: 'Paramedic', nameAr: 'مسعف', category: null, isActive: true }]) } },
        { provide: TeamsApi, useValue: { list: () => of([{ id: 't1', organizationId: 'pmc', name: 'ER team', type: 'medical-team', area: 'nablus', leaderId: null, status: 'Available', members: 0, changedAt: '' }]) } },
        { provide: ProfileApi, useValue: { me: () => of({ subject: 's', roles, organizationId: 'moh', organizationName: 'Ministry of Health' }) } },
        {
          provide: UsersApi,
          useValue: {
            list: () => of([existing]),
            assignableRoles: () => of(['hospital-coordinator']),
            add: (command: AddMember) => {
              added.push(command);
              return of({ member: { ...existing, ...command, id: 'm1' }, temporaryPassword: 'One-Time-Pass-16' });
            },
            setDisabled: () => of(undefined),
            update: (_: string, details: MemberDetails) => (updated.push(details), of({ ...existing, ...details })),
            resetSignIn: () => of({ temporaryPassword: 'Reset-Pass-16xyz' }),
          },
        },
      ],
    });
    const fixture = TestBed.createComponent(UsersPage);
    if (organizationId) fixture.componentRef.setInput('organizationId', organizationId);
    await fixture.whenStable();
    return { fixture, element: fixture.nativeElement as HTMLElement, added, updated };
  };

  const type = (element: HTMLElement, id: string, value: string) => {
    const input = element.querySelector<HTMLInputElement>(`#${id}`)!;
    input.value = value;
    input.dispatchEvent(new Event('input'));
  };

  it('an organisation admin sees only their own organisation and its units', async () => {
    const { element } = await setup(['org-admin']);

    const names = Array.from(element.querySelectorAll('#organization option')).map((o) => o.textContent);
    expect(names.some((n) => n?.includes('Palestine Medical Complex'))).toBe(true);
    expect(names.some((n) => n?.includes('Palestinian Police'))).toBe(false);
  });

  it('opens on the organisation from the address and shows the one-time password once after adding', async () => {
    const { fixture, element, added } = await setup(['system-admin'], 'pmc');
    expect(element.querySelector<HTMLSelectElement>('#organization')!.value).toBe('pmc');

    type(element, 'first-name', 'Sami');
    type(element, 'last-name', 'Odeh');
    type(element, 'email', 'sami@pmc.ps');
    await fixture.whenStable();
    element.querySelector<HTMLButtonElement>('form.add button[type=submit]')!.click();
    await fixture.whenStable();

    expect(added).toEqual([{ organizationId: 'pmc', email: 'sami@pmc.ps', firstName: 'Sami', lastName: 'Odeh', role: 'hospital-coordinator', phone: null, accessUntil: null }]);
    expect(element.querySelector('.password')?.textContent).toBe('One-Time-Pass-16');
    expect(element.querySelector('.members tbody')?.textContent).toContain('sami@pmc.ps');

    element.querySelector<HTMLButtonElement>('dialog[open] .btn-primary')!.click();
    await fixture.whenStable();
    expect(element.querySelector('.password')).toBeNull();
  });

  it('an admin puts a member in a team with a skill, and a reset shows a new one-time password', async () => {
    const { fixture, element, updated } = await setup(['org-admin'], 'pmc');
    const button = (name: string) => Array.from(element.querySelectorAll<HTMLButtonElement>('.members button')).find((b) => b.textContent?.trim() === name)!;

    button('Edit').click();
    await fixture.whenStable();
    const team = element.querySelector<HTMLSelectElement>('#edit-team')!;
    team.value = 't1';
    team.dispatchEvent(new Event('change'));
    Array.from(element.querySelectorAll<HTMLButtonElement>('dialog[open] .chip')).find((b) => b.textContent?.includes('Paramedic'))!.click();
    await fixture.whenStable();
    element.querySelector<HTMLButtonElement>('dialog[open] button[type=submit]')!.click();
    await fixture.whenStable();

    expect(updated).toEqual([{ role: 'hospital-coordinator', teamId: 't1', skills: ['paramedic'], phone: null, accessUntil: null }]);
    expect(element.querySelector('.members tbody')?.textContent).toContain('ER team');

    button('Reset sign-in').click();
    await fixture.whenStable();
    element.querySelector<HTMLButtonElement>('dialog[open] .btn-danger')!.click();
    await fixture.whenStable();
    expect(element.querySelector('.password')?.textContent).toBe('Reset-Pass-16xyz');
  });

  it('the EOC supervisor can look but gets no add form', async () => {
    const { element } = await setup(['eoc-supervisor'], 'moh');

    expect(element.querySelector('form.add')).toBeNull();
  });
});
