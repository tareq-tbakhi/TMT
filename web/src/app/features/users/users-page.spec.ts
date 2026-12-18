import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { computed } from '@angular/core';
import { of } from 'rxjs';
import { CurrentUser } from '../../core/auth/current-user';
import { Organization } from '../organizations/organization.models';
import { OrganizationsApi } from '../organizations/organizations.api';
import { ProfileApi } from '../profile/profile.api';
import { AddMember, Member, UsersApi } from './users.api';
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
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        { provide: CurrentUser, useValue: { hasAnyRole: (wanted: readonly string[]) => wanted.some((r) => roles.includes(r)), roles: computed(() => roles) } },
        { provide: OrganizationsApi, useValue: { list: () => of([ministry, hospital, police]) } },
        { provide: ProfileApi, useValue: { me: () => of({ subject: 's', roles, organizationId: 'moh', organizationName: 'Ministry of Health' }) } },
        {
          provide: UsersApi,
          useValue: {
            list: () => of([] as Member[]),
            assignableRoles: () => of(['hospital-coordinator']),
            add: (command: AddMember) => {
              added.push(command);
              return of({ member: { ...command, id: 'm1', isDisabled: false, createdAt: '2026-12-18T00:00:00Z' }, temporaryPassword: 'One-Time-Pass-16' });
            },
            setDisabled: () => of(undefined),
          },
        },
      ],
    });
    const fixture = TestBed.createComponent(UsersPage);
    if (organizationId) fixture.componentRef.setInput('organizationId', organizationId);
    await fixture.whenStable();
    return { fixture, element: fixture.nativeElement as HTMLElement, added };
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

    expect(added).toEqual([{ organizationId: 'pmc', email: 'sami@pmc.ps', firstName: 'Sami', lastName: 'Odeh', role: 'hospital-coordinator' }]);
    expect(element.querySelector('.password')?.textContent).toBe('One-Time-Pass-16');
    expect(element.querySelector('.members tbody')?.textContent).toContain('sami@pmc.ps');

    element.querySelector<HTMLButtonElement>('dialog .btn-primary')!.click();
    await fixture.whenStable();
    expect(element.querySelector('.password')).toBeNull();
  });

  it('the EOC supervisor can look but gets no add form', async () => {
    const { element } = await setup(['eoc-supervisor'], 'moh');

    expect(element.querySelector('form.add')).toBeNull();
  });
});
