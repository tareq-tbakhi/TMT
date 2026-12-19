import { http } from '../../core/api/http';
import { settings } from '../../settings';
import type { Incident, IncidentDetail, IncidentStatus, ReportIncident } from './incident.models';

export interface IncidentFilter {
  status?: IncidentStatus;
  organizationId?: string;
}

/** Port to the Incidents service, so screens and tests do not depend on HTTP. */
export interface IncidentsApi {
  list(filter?: IncidentFilter): Promise<Incident[]>;
  get(id: string): Promise<IncidentDetail>;
  report(command: ReportIncident): Promise<IncidentDetail>;
  requestAssignment(incidentId: string, assignmentId: string): Promise<void>;
  close(incidentId: string): Promise<void>;
  cancel(incidentId: string, reason: string): Promise<void>;
}

const url = `${settings.apiBaseUrl}/incidents`;
const one = (id: string) => `${url}/${encodeURIComponent(id)}`;

export const httpIncidentsApi: IncidentsApi = {
  list: (filter = {}) => http.get(url, { status: filter.status || undefined, organizationId: filter.organizationId || undefined }),
  get: (id) => http.get(one(id)),
  report: (command) => http.post(url, command),
  requestAssignment: (incidentId, assignmentId) => http.post(`${one(incidentId)}/assignments/${encodeURIComponent(assignmentId)}/request`),
  close: (incidentId) => http.post(`${one(incidentId)}/close`),
  cancel: (incidentId, reason) => http.post(`${one(incidentId)}/cancel`, { reason }),
};
