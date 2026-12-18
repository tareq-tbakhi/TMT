import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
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

  list(all = false): Observable<Lookup[]> {
    return this.http.get<Lookup[]>(this.url, { params: all ? { all: true } : {} });
  }

  create(lookup: NewLookup): Observable<Lookup> {
    return this.http.post<Lookup>(this.url, lookup);
  }

  update(id: string, change: { nameEn: string; nameAr: string; isActive: boolean }): Observable<Lookup> {
    return this.http.put<Lookup>(`${this.url}/${encodeURIComponent(id)}`, change);
  }
}
