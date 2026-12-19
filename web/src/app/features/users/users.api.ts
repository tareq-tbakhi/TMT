import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { settings } from '../../app.settings';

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
export abstract class UsersApi {
  abstract list(organizationId: string): Observable<Member[]>;
  abstract assignableRoles(organizationId: string): Observable<string[]>;
  abstract add(command: AddMember): Observable<AddedMember>;
  abstract setDisabled(id: string, disabled: boolean): Observable<void>;
  abstract update(id: string, details: MemberDetails): Observable<Member>;
  /** A new one-time password; the old password and authenticator stop working. */
  abstract resetSignIn(id: string): Observable<{ temporaryPassword: string }>;
}

@Injectable()
export class HttpUsersApi extends UsersApi {
  private readonly http = inject(HttpClient);
  private readonly url = `${settings.apiBaseUrl}/users`;

  list(organizationId: string): Observable<Member[]> {
    return this.http.get<Member[]>(this.url, { params: { organizationId } });
  }

  assignableRoles(organizationId: string): Observable<string[]> {
    return this.http.get<string[]>(`${this.url}/roles`, { params: { organizationId } });
  }

  add(command: AddMember): Observable<AddedMember> {
    return this.http.post<AddedMember>(this.url, command);
  }

  setDisabled(id: string, disabled: boolean): Observable<void> {
    return this.http.post<void>(`${this.url}/${encodeURIComponent(id)}/${disabled ? 'disable' : 'enable'}`, null);
  }

  update(id: string, details: MemberDetails): Observable<Member> {
    return this.http.put<Member>(`${this.url}/${encodeURIComponent(id)}`, details);
  }

  resetSignIn(id: string): Observable<{ temporaryPassword: string }> {
    return this.http.post<{ temporaryPassword: string }>(`${this.url}/${encodeURIComponent(id)}/reset-sign-in`, null);
  }
}
