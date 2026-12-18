# MEDAIGENCY staff portal (Angular)

The web portal for stakeholders and the EOC. It talks only to the API gateway (`/api`) and signs users in with Keycloak.

## Run locally

1. Start Keycloak (`infra/keycloak`) and the back end (`server/`, gateway on port 5000).
2. `npm install`, then `npm start`. The portal runs on http://localhost:4200, and `/api` is proxied to the gateway (`proxy.conf.json`).

```bash
npm test        # unit tests (Vitest)
npm run build   # production build with size budgets
```

## Structure

- `src/app/core/auth`: Keycloak sign-in (authorisation code + PKCE), the current user and roles, and the role guard.
- `src/app/core/i18n`: Arabic and English at runtime, with right-to-left layout.
- `src/app/features/organizations`: the stakeholder module. It holds the organisation tree, the registration wizard and the approval queue.
- `src/app/features/profile`: "My profile" from the Identity service.

Every screen talks to the back end through an abstract API class (`OrganizationsApi`, `ProfileApi`), so tests can swap it.

## Notes

- Hiding things by role in the UI is only a convenience. The back end enforces every rule.
- Tokens are kept in session storage (cleared when the tab closes), never in local storage. Holding tokens only in memory needs a back-end-for-front-end; that is planned for production.
- Design tokens in `src/styles.scss` follow the team's mobile screens. The design system (TASK 5) will replace them.

## Situation map (demo)

`/dashboard` shows organisations and incidents on an OpenStreetMap street map (Leaflet, lazy-loaded). Reporters send a report with a map pick to the router; coordinators see the classification, the ranked organisations with their offers and reasons, request them, and close or cancel. The router's raw JSON is shown for transparency. Public OSM tiles are for the demo only; production uses our own tile server (D2.x GIS stack).

The demo container (`../deploy`) serves the build with nginx, proxies `/api` to the gateway and sets a Content-Security-Policy.
