import { Organization } from '../organizations/organization.models';
import { organizationsWithin } from './organizations-within';

const org = (id: string, parentId: string | null) => ({ id, parentId }) as Organization;

describe('organizationsWithin', () => {
  it('keeps the organisation and all units below it, wherever they are listed', () => {
    const all = [org('unit', 'directorate'), org('ministry', null), org('directorate', 'ministry'), org('other', null)];

    expect(organizationsWithin(all, 'ministry').map((o) => o.id)).toEqual(['unit', 'ministry', 'directorate']);
  });

  it('gives nothing without a root', () => {
    expect(organizationsWithin([org('a', null)], null)).toEqual([]);
  });
});
