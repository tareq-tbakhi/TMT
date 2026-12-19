import { useQuery } from '@tanstack/react-query';
import type { Lookup } from '../../features/organizations/lookups.api';
import { useApi } from './api-context';

/** Query keys in one place, so screens that change data refresh the right lists. */
export const keys = {
  organizations: (status?: string) => ['organizations', status ?? 'all'] as const,
  organization: (id: string) => ['organization', id] as const,
  review: ['organizations', 'review'] as const,
  mine: ['organizations', 'mine'] as const,
  incidents: (filter: { status?: string; organizationId?: string } = {}) => ['incidents', filter] as const,
  incident: (id: string) => ['incident', id] as const,
  lookups: (all: boolean) => ['lookups', all ? 'all' : 'active'] as const,
  me: ['me'] as const,
  members: (organizationId: string) => ['members', organizationId] as const,
  roles: (organizationId: string) => ['roles', organizationId] as const,
  teams: (organizationId: string) => ['teams', organizationId] as const,
};

export const noLookups: Lookup[] = [];

/** Active lookups change rarely: one request serves every screen until the administrator changes one (which invalidates them). */
export function useActiveLookupsQuery() {
  const api = useApi();
  return useQuery({ queryKey: keys.lookups(false), queryFn: () => api.lookups.list(), staleTime: Infinity });
}

export function useActiveLookups(): Lookup[] {
  return useActiveLookupsQuery().data ?? noLookups;
}
