import { LogLevel, PassedInitialConfig } from 'angular-auth-oidc-client';
import { settings } from '../../app.settings';

/** Authorisation code flow with PKCE against Keycloak. The library adds the token only to calls under `/api/`. */
export const authConfig: PassedInitialConfig = {
  config: {
    authority: settings.keycloakAuthority,
    clientId: settings.clientId,
    redirectUrl: window.location.origin,
    postLogoutRedirectUri: window.location.origin,
    scope: 'openid profile',
    responseType: 'code',
    silentRenew: true,
    useRefreshToken: true,
    renewTimeBeforeTokenExpiresInSeconds: 30,
    secureRoutes: [`${settings.apiBaseUrl}/`],
    logLevel: LogLevel.Warn,
  },
};
