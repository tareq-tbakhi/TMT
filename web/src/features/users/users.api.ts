import { http } from '../../core/api/http';
import { settings } from '../../settings';

export interface Member {
  id: string;
  organizationId: string;
  email: string;
  firstName: string;
  lastName: string;
  role: string;
  isDisabled: boolean;
  createdAt: string;
  teamId: string | null;
  /** Skill lookup codes. */
  skills: string[];
  phone: string | null;
  /** Last day the account may be used (yyyy-mm-dd); required for volunteers. */
  accessUntil: string | null;
}

/** What an admin sets on a member: role, field team, skills, phone and end date. */
export interface MemberDetails {
  role: string;
  teamId: string | null;
  skills: string[];
  phone: string | null;
  accessUntil: string | null;
}

export interface AddMember extends Partial<MemberDetails> {
  organizationId: string;
  email: string;
  firstName: string;
  lastName: string;
  role: string;
}

/** The new member and the one-time password, which the server returns only this once. */
export interface AddedMember {
  member: Member;
  temporaryPassword: string;
}

/** Port to the Identity service's organisation users. The server decides who may see or change which organisation. */
export interface UsersApi {
  list(organizationId: string): Promise<Member[]>;
  assignableRoles(organizationId: string): Promise<string[]>;
  add(command: AddMember): Promise<AddedMember>;
  setDisabled(id: string, disabled: boolean): Promise<void>;
  update(id: string, details: MemberDetails): Promise<Member>;
  /** A new one-time password; the old password and authenticator stop working. */
  resetSignIn(id: string): Promise<{ temporaryPassword: string }>;
}

const url = `${settings.apiBaseUrl}/users`;
const one = (id: string) => `${url}/${encodeURIComponent(id)}`;

export const httpUsersApi: UsersApi = {
  list: (organizationId) => http.get(url, { organizationId }),
  assignableRoles: (organizationId) => http.get(`${url}/roles`, { organizationId }),
  add: (command) => http.post(url, command),
  setDisabled: (id, disabled) => http.post(`${one(id)}/${disabled ? 'disable' : 'enable'}`),
  update: (id, details) => http.put(one(id), details),
  resetSignIn: (id) => http.post(`${one(id)}/reset-sign-in`),
};
