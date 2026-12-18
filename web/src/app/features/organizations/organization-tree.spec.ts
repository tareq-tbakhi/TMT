import { Organization } from './organization.models';
import { buildTree } from './organization-tree';

const organization = (id: string, parentId: string | null): Organization => ({
  id,
  name: id,
  type: 'Ministry',
  parentId,
  status: 'Approved',
  capabilities: [],
  coverage: ['nablus'],
  contactName: 'Focal point',
  contactPhone: '+970 59 123 4567',
  contactEmail: 'focal@example.org',
  registrationNumber: null,
  latitude: null,
  longitude: null,
  offerings: [],
  registeredAt: '2026-12-18T00:00:00Z',
  decidedAt: null,
  statusReason: null,
});

describe('buildTree', () => {
  it('nests children under their parent', () => {
    const tree = buildTree([organization('moh', null), organization('hospital', 'moh'), organization('ward', 'hospital')]);

    expect(tree.map((n) => n.organization.id)).toEqual(['moh']);
    expect(tree[0].children[0].organization.id).toBe('hospital');
    expect(tree[0].children[0].children[0].organization.id).toBe('ward');
  });

  it('shows an organisation whose parent is not visible as a root', () => {
    const tree = buildTree([organization('field-team', 'hidden-parent')]);

    expect(tree.map((n) => n.organization.id)).toEqual(['field-team']);
  });
});
