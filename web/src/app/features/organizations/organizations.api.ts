import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { settings } from '../../app.settings';
import { Decision, Organization, OrganizationStatus, RegisterOrganization } from './organization.models';

/** Port to the Organizations service, so screens and tests do not depend on HTTP. */
export abstract class OrganizationsApi {
  abstract list(status?: OrganizationStatus): Observable<Organization[]>;
  abstract register(command: RegisterOrganization): Observable<Organization>;
  abstract update(id: string, command: RegisterOrganization): Observable<Organization>;
  abstract decide(id: string, decision: Decision, reason: string | null): Observable<void>;
}

@Injectable()
export class HttpOrganizationsApi extends OrganizationsApi {
  private readonly http = inject(HttpClient);
  private readonly url = `${settings.apiBaseUrl}/organizations`;

  list(status?: OrganizationStatus): Observable<Organization[]> {
    return this.http.get<Organization[]>(this.url, { params: status ? { status } : {} });
  }

  register(command: RegisterOrganization): Observable<Organization> {
    return this.http.post<Organization>(this.url, command);
  }

  update(id: string, command: RegisterOrganization): Observable<Organization> {
    return this.http.put<Organization>(`${this.url}/${encodeURIComponent(id)}`, command);
  }

  decide(id: string, decision: Decision, reason: string | null): Observable<void> {
    return this.http.post<void>(`${this.url}/${encodeURIComponent(id)}/${decision}`, reason === null ? null : { reason });
  }
}
