import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { settings } from '../../app.settings';
import { Decision, Organization, OrganizationStatus, OrganizationSummary, RegisterOrganization } from './organization.models';

/** Port to the Organizations service, so screens and tests do not depend on HTTP. */
export abstract class OrganizationsApi {
  abstract list(status?: OrganizationStatus): Observable<OrganizationSummary[]>;
  abstract get(id: string): Observable<Organization>;
  /** Pending registrations and waiting change requests (EOC Supervisor, System Administrator). */
  abstract review(): Observable<Organization[]>;
  abstract register(command: RegisterOrganization): Observable<Organization>;
  abstract update(id: string, command: RegisterOrganization): Observable<Organization>;
  /** An organisation admin's own organisation and the units below it. */
  abstract mine(): Observable<Organization[]>;
  abstract updateOwn(id: string, command: RegisterOrganization): Observable<Organization>;
  abstract decideChange(id: string, decision: 'approve' | 'reject', reason: string | null): Observable<void>;
  abstract decide(id: string, decision: Decision, reason: string | null): Observable<void>;
}

@Injectable()
export class HttpOrganizationsApi extends OrganizationsApi {
  private readonly http = inject(HttpClient);
  private readonly url = `${settings.apiBaseUrl}/organizations`;

  list(status?: OrganizationStatus): Observable<OrganizationSummary[]> {
    return this.http.get<OrganizationSummary[]>(this.url, { params: status ? { status } : {} });
  }

  get(id: string): Observable<Organization> {
    return this.http.get<Organization>(`${this.url}/${encodeURIComponent(id)}`);
  }

  review(): Observable<Organization[]> {
    return this.http.get<Organization[]>(`${this.url}/review`);
  }

  register(command: RegisterOrganization): Observable<Organization> {
    return this.http.post<Organization>(this.url, command);
  }

  update(id: string, command: RegisterOrganization): Observable<Organization> {
    return this.http.put<Organization>(`${this.url}/${encodeURIComponent(id)}`, command);
  }

  mine(): Observable<Organization[]> {
    return this.http.get<Organization[]>(`${this.url}/mine`);
  }

  updateOwn(id: string, command: RegisterOrganization): Observable<Organization> {
    return this.http.put<Organization>(`${this.url}/${encodeURIComponent(id)}/profile`, command);
  }

  decideChange(id: string, decision: 'approve' | 'reject', reason: string | null): Observable<void> {
    return this.http.post<void>(`${this.url}/${encodeURIComponent(id)}/changes/${decision}`, reason === null ? null : { reason });
  }

  decide(id: string, decision: Decision, reason: string | null): Observable<void> {
    return this.http.post<void>(`${this.url}/${encodeURIComponent(id)}/${decision}`, reason === null ? null : { reason });
  }
}
