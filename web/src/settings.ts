/** Local development settings. `/api` is proxied to the gateway by the Vite dev server; production serves both on one origin. */
export const settings = {
  apiBaseUrl: '/api',
  keycloakAuthority: 'http://localhost:8080/realms/medaigency',
  clientId: 'medaigency-portal',
} as const;
