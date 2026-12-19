import { ApplicationConfig, inject, provideAppInitializer, provideBrowserGlobalErrorListeners } from '@angular/core';
import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { provideRouter, withComponentInputBinding } from '@angular/router';
import { authInterceptor, provideAuth, withAppInitializerAuthCheck } from 'angular-auth-oidc-client';
import { routes } from './app.routes';
import { authConfig } from './core/auth/auth.config';
import { Language } from './core/i18n/language';
import { HttpIncidentsApi, IncidentsApi } from './features/incidents/incidents.api';
import { HttpOrganizationsApi, OrganizationsApi } from './features/organizations/organizations.api';
import { HttpLookupsApi, LookupsApi } from './features/organizations/lookups.api';
import { HttpProfileApi, ProfileApi } from './features/profile/profile.api';
import { HttpUsersApi, UsersApi } from './features/users/users.api';
import { HttpTeamsApi, TeamsApi } from './features/users/teams.api';

export const appConfig: ApplicationConfig = {
  providers: [
    provideBrowserGlobalErrorListeners(),
    provideRouter(routes, withComponentInputBinding()),
    provideHttpClient(withInterceptors([authInterceptor()])),
    provideAuth(authConfig, withAppInitializerAuthCheck()),
    provideAppInitializer(() => inject(Language).ready),
    { provide: OrganizationsApi, useClass: HttpOrganizationsApi },
    { provide: ProfileApi, useClass: HttpProfileApi },
    { provide: IncidentsApi, useClass: HttpIncidentsApi },
    { provide: UsersApi, useClass: HttpUsersApi },
    { provide: LookupsApi, useClass: HttpLookupsApi },
    { provide: TeamsApi, useClass: HttpTeamsApi },
  ],
};
