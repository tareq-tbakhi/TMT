import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { settings } from '../../app.settings';
import { Incident, IncidentDetail, IncidentStatus, ReportIncident } from './incident.models';

/** Port to the Incidents service, so screens and tests do not depend on HTTP. */
export abstract class IncidentsApi {
  abstract list(filter?: { status?: IncidentStatus; organizationId?: string }): Observable<Incident[]>;
  abstract get(id: string): Observable<IncidentDetail>;
  abstract report(command: ReportIncident): Observable<IncidentDetail>;
  abstract requestAssignment(incidentId: string, assignmentId: string): Observable<void>;
  abstract close(incidentId: string): Observable<void>;
  abstract cancel(incidentId: string, reason: string): Observable<void>;
}

@Injectable()
export class HttpIncidentsApi extends IncidentsApi {
  private readonly http = inject(HttpClient);
  private readonly url = `${settings.apiBaseUrl}/incidents`;

  list(filter: { status?: IncidentStatus; organizationId?: string } = {}): Observable<Incident[]> {
    const params: Record<string, string> = {};
    if (filter.status) params['status'] = filter.status;
    if (filter.organizationId) params['organizationId'] = filter.organizationId;
    return this.http.get<Incident[]>(this.url, { params });
  }

  get(id: string): Observable<IncidentDetail> {
    return this.http.get<IncidentDetail>(`${this.url}/${encodeURIComponent(id)}`);
  }

  report(command: ReportIncident): Observable<IncidentDetail> {
    return this.http.post<IncidentDetail>(this.url, command);
  }

  requestAssignment(incidentId: string, assignmentId: string): Observable<void> {
    return this.http.post<void>(`${this.url}/${encodeURIComponent(incidentId)}/assignments/${encodeURIComponent(assignmentId)}/request`, null);
  }

  close(incidentId: string): Observable<void> {
    return this.http.post<void>(`${this.url}/${encodeURIComponent(incidentId)}/close`, null);
  }

  cancel(incidentId: string, reason: string): Observable<void> {
    return this.http.post<void>(`${this.url}/${encodeURIComponent(incidentId)}/cancel`, { reason });
  }
}
