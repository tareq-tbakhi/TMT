import { HttpErrorResponse } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { WritableResource, signal } from '@angular/core';
import { Observable, Subject, throwError } from 'rxjs';
import { Language } from '../../core/i18n/language';
import { Organization } from './organization.models';
import { OrganizationDecisions } from './organization-decisions';
import { OrganizationsApi } from './organizations.api';

describe('OrganizationDecisions', () => {
  const organization = { id: 'a', name: 'Civil Defence', status: 'Pending', statusReason: null } as Organization;

  const setup = (decide: () => Observable<void>) => {
    TestBed.configureTestingModule({
      providers: [OrganizationDecisions, { provide: OrganizationsApi, useValue: { decide } }],
    });
    const items = signal<Organization[] | undefined>([organization]);
    const list = { update: (fn: (value: Organization[] | undefined) => Organization[] | undefined) => items.update(fn) } as WritableResource<Organization[] | undefined>;
    return { decisions: TestBed.inject(OrganizationDecisions), items, list };
  };

  it('updates the organisation in place and blocks a second click while sending', () => {
    const response = new Subject<void>();
    let calls = 0;
    const { decisions, items, list } = setup(() => {
      calls++;
      return response;
    });

    decisions.run(list, organization, 'reject', 'Unknown provider');
    decisions.run(list, organization, 'reject', 'Unknown provider');
    expect(calls).toBe(1);
    expect(decisions.busy()).toBe('a');

    response.next();
    expect(items()?.[0].status).toBe('Rejected');
    expect(items()?.[0].statusReason).toBe('Unknown provider');
    expect(decisions.busy()).toBeNull();
  });

  it('shows a translated error and keeps the list as it was', () => {
    const { decisions, items, list } = setup(() => throwError(() => new HttpErrorResponse({ status: 409 })));

    decisions.run(list, organization, 'approve');

    expect(decisions.error()).toBe(TestBed.inject(Language).t('errors.conflict'));
    expect(items()?.[0].status).toBe('Pending');
  });
});
