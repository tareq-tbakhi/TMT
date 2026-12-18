/** Local development settings. `/api` is proxied to the gateway by `proxy.conf.json`; production serves both on one origin. */
export const settings = {
  apiBaseUrl: '/api',
  keycloakAuthority: 'http://localhost:8080/realms/medaigency',
  clientId: 'medaigency-portal',
} as const;
