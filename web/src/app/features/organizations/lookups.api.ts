import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable, shareReplay } from 'rxjs';
import { settings } from '../../app.settings';
import { Capability } from './organization.models';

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

export abstract class LookupsApi {
  /** Active lookups; `all` adds retired ones (System Administrator only). */
  abstract list(all?: boolean): Observable<Lookup[]>;
  abstract create(lookup: NewLookup): Observable<Lookup>;
  abstract update(id: string, change: { nameEn: string; nameAr: string; isActive: boolean }): Observable<Lookup>;
}

@Injectable()
export class HttpLookupsApi extends LookupsApi {
  private readonly http = inject(HttpClient);
  private readonly url = `${settings.apiBaseUrl}/lookups`;
  /** Active lookups change rarely: one request serves every screen until the administrator changes one. */
  private active?: Observable<Lookup[]>;

  list(all = false): Observable<Lookup[]> {
    if (all) {
      return this.http.get<Lookup[]>(this.url, { params: { all: true } });
    }
    return (this.active ??= this.http.get<Lookup[]>(this.url).pipe(shareReplay({ bufferSize: 1, refCount: false })));
  }

  create(lookup: NewLookup): Observable<Lookup> {
    this.active = undefined;
    return this.http.post<Lookup>(this.url, lookup);
  }

  update(id: string, change: { nameEn: string; nameAr: string; isActive: boolean }): Observable<Lookup> {
    this.active = undefined;
    return this.http.put<Lookup>(`${this.url}/${encodeURIComponent(id)}`, change);
  }
}
