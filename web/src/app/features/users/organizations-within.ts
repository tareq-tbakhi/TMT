import { Organization } from '../organizations/organization.models';

/** The organisation and every unit below it, in list order. Mirrors the scope the server enforces for an organisation admin. */
export function organizationsWithin(all: readonly Organization[], rootId: string | null): Organization[] {
  if (!rootId) return [];
  const inside = new Set([rootId]);
  // Parents can be listed after their children, so repeat until nothing new joins (the tree is a few levels deep).
  for (let grew = true; grew; ) {
    grew = false;
    for (const organization of all) {
      if (organization.parentId && inside.has(organization.parentId) && !inside.has(organization.id)) {
        inside.add(organization.id);
        grew = true;
      }
    }
  }
  return all.filter((organization) => inside.has(organization.id));
}
