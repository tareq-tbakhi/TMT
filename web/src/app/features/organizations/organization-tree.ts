import { Organization } from './organization.models';

export interface TreeNode {
  organization: Organization;
  children: TreeNode[];
}

/** Builds the stakeholder tree from the flat list. An organisation whose parent is not visible becomes a root. */
export function buildTree(organizations: readonly Organization[]): TreeNode[] {
  const nodes = new Map(organizations.map((organization) => [organization.id, { organization, children: [] as TreeNode[] }]));
  const roots: TreeNode[] = [];
  for (const node of nodes.values()) {
    const parent = node.organization.parentId ? nodes.get(node.organization.parentId) : undefined;
    (parent ? parent.children : roots).push(node);
  }
  return roots;
}
