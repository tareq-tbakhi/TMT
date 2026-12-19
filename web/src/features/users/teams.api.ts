import { http } from '../../core/api/http';
import { settings } from '../../settings';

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
export interface TeamsApi {
  list(organizationId: string): Promise<Team[]>;
  create(command: TeamCommand): Promise<Team>;
  update(id: string, command: TeamCommand): Promise<Team>;
  remove(id: string): Promise<void>;
}

const url = `${settings.apiBaseUrl}/teams`;
const one = (id: string) => `${url}/${encodeURIComponent(id)}`;

export const httpTeamsApi: TeamsApi = {
  list: (organizationId) => http.get(url, { organizationId }),
  create: (command) => http.post(url, command),
  update: (id, command) => http.put(one(id), command),
  remove: (id) => http.delete(one(id)),
};
