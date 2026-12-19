import { http } from '../../core/api/http';
import { settings } from '../../settings';
import type { Decision, Organization, OrganizationStatus, OrganizationSummary, RegisterOrganization } from './organization.models';

/** Port to the Organizations service, so screens and tests do not depend on HTTP. */
export interface OrganizationsApi {
  list(status?: OrganizationStatus): Promise<OrganizationSummary[]>;
  get(id: string): Promise<Organization>;
  /** Pending registrations and waiting change requests (EOC Supervisor, System Administrator). */
  review(): Promise<Organization[]>;
  register(command: RegisterOrganization): Promise<Organization>;
  update(id: string, command: RegisterOrganization): Promise<Organization>;
  /** An organisation admin's own organisation and the units below it. */
  mine(): Promise<Organization[]>;
  updateOwn(id: string, command: RegisterOrganization): Promise<Organization>;
  decideChange(id: string, decision: 'approve' | 'reject', reason: string | null): Promise<void>;
  decide(id: string, decision: Decision, reason: string | null): Promise<void>;
}

const url = `${settings.apiBaseUrl}/organizations`;
const one = (id: string) => `${url}/${encodeURIComponent(id)}`;

export const httpOrganizationsApi: OrganizationsApi = {
  list: (status) => http.get(url, { status }),
  get: (id) => http.get(one(id)),
  review: () => http.get(`${url}/review`),
  register: (command) => http.post(url, command),
  update: (id, command) => http.put(one(id), command),
  mine: () => http.get(`${url}/mine`),
  updateOwn: (id, command) => http.put(`${one(id)}/profile`, command),
  decideChange: (id, decision, reason) => http.post(`${one(id)}/changes/${decision}`, reason === null ? null : { reason }),
  decide: (id, decision, reason) => http.post(`${one(id)}/${decision}`, reason === null ? null : { reason }),
};
