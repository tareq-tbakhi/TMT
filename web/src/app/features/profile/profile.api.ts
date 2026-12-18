import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { settings } from '../../app.settings';

export interface MyProfile {
  subject: string;
  roles: string[];
  organizationId: string | null;
  organizationName: string | null;
}

/** Port to the Identity service. */
export abstract class ProfileApi {
  abstract me(): Observable<MyProfile>;
}

@Injectable()
export class HttpProfileApi extends ProfileApi {
  private readonly http = inject(HttpClient);

  me(): Observable<MyProfile> {
    return this.http.get<MyProfile>(`${settings.apiBaseUrl}/me`);
  }
}
