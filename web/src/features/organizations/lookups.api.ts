import { http } from '../../core/api/http';
import { settings } from '../../settings';
import type { Capability } from './organization.models';

export const lookupKinds = ['ServiceKind', 'CapacityUnit', 'TeamType', 'Skill'] as const;
export type LookupKind = (typeof lookupKinds)[number];

/** Reference data both sides pick from, kept by the System Administrator. */
export interface Lookup {
  id: string;
  kind: LookupKind;
  code: string;
  nameEn: string;
  nameAr: string;
  category: Capability | null;
  isActive: boolean;
}

export interface NewLookup {
  kind: LookupKind;
  code: string;
  nameEn: string;
  nameAr: string;
  category: Capability | null;
}

/** A lookup's name from a list, matched by kind and code (codes repeat across kinds); the code itself if unknown here. */
export function lookupName(lookups: readonly Lookup[], kind: LookupKind, code: string | null, pick: (lookup: Lookup) => string): string {
  const lookup = code ? lookups.find((l) => l.kind === kind && l.code === code) : undefined;
  return lookup ? pick(lookup) : (code ?? '');
}

/** Port to the lookups. Active lookups are cached by the query layer until the administrator changes one (see useActiveLookups). */
export interface LookupsApi {
  /** Active lookups; `all` adds retired ones (System Administrator only). */
  list(all?: boolean): Promise<Lookup[]>;
  create(lookup: NewLookup): Promise<Lookup>;
  update(id: string, change: { nameEn: string; nameAr: string; isActive: boolean }): Promise<Lookup>;
}

const url = `${settings.apiBaseUrl}/lookups`;

export const httpLookupsApi: LookupsApi = {
  list: (all = false) => http.get(url, all ? { all: true } : undefined),
  create: (lookup) => http.post(url, lookup),
  update: (id, change) => http.put(`${url}/${encodeURIComponent(id)}`, change),
};
