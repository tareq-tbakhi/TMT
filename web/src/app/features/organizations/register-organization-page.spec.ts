import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { of } from 'rxjs';
import { LookupsApi } from './lookups.api';
import { Organization, RegisterOrganization } from './organization.models';
import { OrganizationsApi } from './organizations.api';
import { RegisterOrganizationPage } from './register-organization-page';

describe('RegisterOrganizationPage', () => {
  const stored = {
    id: 'pcd', name: 'Palestinian Civil Defence', nameAr: 'الدفاع المدني الفلسطيني', type: 'Agency', parentId: null, status: 'Approved',
    briefDescription: 'Fire and rescue.', briefDescriptionAr: null, description: null, hours: 'Always', activation: 'Call 102', responseMinutes: 15, languages: ['ar'],
    capabilities: ['FireAndRescue'], coverage: ['nablus'], contactName: 'Duty officer', contactPhone: '+970 9 000 0000', contactEmail: 'ops@pcd.ps',
    adminContact: null, escalationContact: null, registrationNumber: null, latitude: 32.22, longitude: 35.26,
    offerings: [{ capability: 'FireAndRescue', kind: 'fire-engine', description: 'Engines', capacity: 5, unit: 'vehicles' }],
    sites: [{ name: 'Station 1', latitude: 32.2, longitude: 35.2, hours: null }],
    fieldWork: { inField: true, teamTypes: ['rescue-team'], staff: 40, mobileUnits: 6 },
    permissions: { modules: ['incidents'], regions: ['nablus'], sensitivity: 'Restricted', maxUsers: 30, partnerAccountDays: null },
    registeredAt: '2026-12-18T00:00:00Z', decidedAt: null, statusReason: null, changedAt: null,
  } as unknown as Organization;

  it('editing fills every step from the stored profile and saves it back unchanged', async () => {
    const sent: RegisterOrganization[] = [];
    TestBed.configureTestingModule({
      providers: [
        provideRouter([{ path: 'organizations', children: [] }]),
        { provide: LookupsApi, useValue: { list: () => of([]) } },
        { provide: OrganizationsApi, useValue: { list: () => of([stored]), get: () => of(stored), update: (_: string, c: RegisterOrganization) => (sent.push(c), of(stored)) } },
      ],
    });
    const fixture = TestBed.createComponent(RegisterOrganizationPage);
    fixture.componentRef.setInput('id', 'pcd');
    await fixture.whenStable();

    (fixture.componentInstance as unknown as { submit(): void }).submit();

    const { type: _type, parentId: _parent, ...profile } = sent[0];
    const { id: _id, status: _status, registeredAt: _r, decidedAt: _d, statusReason: _s, changedAt: _c, type: _t, parentId: _p, ...expected } = stored;
    expect(profile).toEqual(expected);
  });
});
