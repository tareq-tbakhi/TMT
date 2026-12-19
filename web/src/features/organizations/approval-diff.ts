import type { Governorate, Offering, Organization } from './organization.models';

export interface ChangeDiff {
  added: string[];
  removed: string[];
  addedGov: Governorate[];
  removedGov: Governorate[];
}

/** What a waiting change request adds and removes, in words a supervisor can check. Services are told apart by capability and kind. */
export function changeDiff(organization: Organization, describe: (offering: Offering) => string): ChangeDiff {
  const change = organization.pendingChange!;
  const key = (o: Offering) => `${o.capability}/${o.kind ?? ''}`;
  const live = new Set(organization.offerings.map(key));
  const asked = new Set(change.offerings.map(key));
  return {
    added: change.offerings.filter((o) => !live.has(key(o))).map(describe),
    removed: organization.offerings.filter((o) => !asked.has(key(o))).map(describe),
    addedGov: change.coverage.filter((g) => !organization.coverage.includes(g)),
    removedGov: organization.coverage.filter((g) => !change.coverage.includes(g)),
  };
}

/** The organisation as the server stores it after the supervisor accepted or rejected its change request. */
export function settleChange(organization: Organization, decision: 'approve' | 'reject', reason: string | null): Organization {
  const change = organization.pendingChange;
  if (!change) return organization;
  return decision === 'approve'
    ? {
        ...organization,
        capabilities: change.capabilities,
        offerings: change.offerings,
        coverage: change.coverage,
        permissions: change.permissions ?? organization.permissions,
        pendingChange: null,
        changeRejectionReason: null,
      }
    : { ...organization, pendingChange: null, changeRejectionReason: reason };
}
