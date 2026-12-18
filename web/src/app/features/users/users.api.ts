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
}

export interface AddMember {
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
}
