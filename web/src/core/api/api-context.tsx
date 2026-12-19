import { createContext, useContext, type ReactNode } from 'react';
import { httpIncidentsApi, type IncidentsApi } from '../../features/incidents/incidents.api';
import { httpLookupsApi, type LookupsApi } from '../../features/organizations/lookups.api';
import { httpOrganizationsApi, type OrganizationsApi } from '../../features/organizations/organizations.api';
import { httpProfileApi, type ProfileApi } from '../../features/profile/profile.api';
import { httpTeamsApi, type TeamsApi } from '../../features/users/teams.api';
import { httpUsersApi, type UsersApi } from '../../features/users/users.api';

/** Every port to the back end. Screens take them from context, so tests swap in fakes (as Angular's providers did). */
export interface Api {
  organizations: OrganizationsApi;
  incidents: IncidentsApi;
  lookups: LookupsApi;
  profile: ProfileApi;
  users: UsersApi;
  teams: TeamsApi;
}

export const httpApi: Api = {
  organizations: httpOrganizationsApi,
  incidents: httpIncidentsApi,
  lookups: httpLookupsApi,
  profile: httpProfileApi,
  users: httpUsersApi,
  teams: httpTeamsApi,
};

const ApiContext = createContext<Api>(httpApi);

export function ApiProvider({ api, children }: { api: Api; children: ReactNode }) {
  return <ApiContext value={api}>{children}</ApiContext>;
}

export function useApi(): Api {
  return useContext(ApiContext);
}
