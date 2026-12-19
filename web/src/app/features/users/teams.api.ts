import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { settings } from '../../app.settings';

export const teamStatuses = ['Available', 'Deployed', 'OffDuty'] as const;
export type TeamStatus = (typeof teamStatuses)[number];

/** A field team: type and area come from what BZU approved in the organisation's profile. */
export interface Team {
  id: string;
  organizationId: string;
  name: string;
  /** TeamType lookup code. */
  type: string;
  /** Governorate code. */
  area: string;
  leaderId: string | null;
  status: TeamStatus;
  members: number;
  changedAt: string;
}

export interface TeamCommand {
  organizationId: string;
  name: string;
  type: string;
  area: string;
  leaderId: string | null;
  status: TeamStatus;
}

/** Port to the Identity service's field teams. */
export abstract class TeamsApi {
  abstract list(organizationId: string): Observable<Team[]>;
  abstract create(command: TeamCommand): Observable<Team>;
  abstract update(id: string, command: TeamCommand): Observable<Team>;
  abstract remove(id: string): Observable<void>;
}

@Injectable()
export class HttpTeamsApi extends TeamsApi {
  private readonly http = inject(HttpClient);
  private readonly url = `${settings.apiBaseUrl}/teams`;

  list(organizationId: string): Observable<Team[]> {
    return this.http.get<Team[]>(this.url, { params: { organizationId } });
  }

  create(command: TeamCommand): Observable<Team> {
    return this.http.post<Team>(this.url, command);
  }

  update(id: string, command: TeamCommand): Observable<Team> {
    return this.http.put<Team>(`${this.url}/${encodeURIComponent(id)}`, command);
  }

  remove(id: string): Observable<void> {
    return this.http.delete<void>(`${this.url}/${encodeURIComponent(id)}`);
  }
}
