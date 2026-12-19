import { http } from '../../core/api/http';
import { settings } from '../../settings';

export interface MyProfile {
  subject: string;
  roles: string[];
  organizationId: string | null;
  organizationName: string | null;
}

/** Port to the Identity service. */
export interface ProfileApi {
  me(): Promise<MyProfile>;
}

export const httpProfileApi: ProfileApi = {
  me: () => http.get(`${settings.apiBaseUrl}/me`),
};
