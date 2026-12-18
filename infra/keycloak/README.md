# Keycloak for MEDAIGENCY

Keycloak is the single login for the portal, the mobile app and the APIs. This folder runs it locally with its own PostgreSQL and imports the `medaigency` realm on first start.

## Realm plan

| Area | Setting |
| --- | --- |
| Version | Keycloak 26.8.3, pinned by digest. Patch every month |
| Roles | 14 realm roles, R01–R14 (`citizen` … `service-provider-focal-point`), plus the bundles `org-admin` and `information-officer` |
| Clients | `medaigency-portal` (public, code + PKCE S256, `http://localhost:4200`), `medaigency-mobile` (public, PKCE), `medaigency-api` (the audience the services check) |
| Token audience | An audience mapper puts `medaigency-api` into the portal and mobile access tokens |
| MFA | Every user must set up an authenticator app (TOTP) at first login. Passkeys (WebAuthn) can be registered as well |
| Sessions | 10-minute access tokens, 30-minute idle timeout, 12-hour maximum session, refresh tokens rotate and are single-use |
| Passwords | At least 12 characters, not the username or email, last 5 not reusable, no composition rules |
| Brute force | Locks after 5 failures, wait grows to 15 minutes |
| Organisations | Keycloak Organizations turned on, with two dev samples |
| Events | Login and admin events stored for 30 days |
| Sign-up | Self-registration off. Organisation admins add users |

## Run locally

```bash
cd infra/keycloak
cp .env.example .env      # then fill in the values
docker compose -f docker-compose.keycloak.yml up -d
```

- Admin console: http://localhost:8080 (this machine only)
- Realm discovery: http://localhost:8080/realms/medaigency/.well-known/openid-configuration
- Health: http://localhost:9000/health/ready

Dev test users are `dev-<role>`, for example `dev-crisis-coordinator`. They use the temporary password from `.env`, then must change it and set up OTP.

The realm is imported only when it does not exist yet. To change it, edit it in the admin console and export it again:

```bash
docker compose -f docker-compose.keycloak.yml exec keycloak /opt/keycloak/bin/kc.sh export --realm medaigency --dir /tmp/export --users skip
```

## Production checklist

- [ ] Run `start --optimized` with HTTPS and a fixed hostname, never `start-dev`
- [ ] Keep the admin console off the internet, and use a separate admin realm
- [ ] Do not mount `dev/medaigency-users-0.json`
- [ ] Keep secrets in Vault, not in `.env`
- [ ] Run two or more nodes with a backed-up database
- [ ] Patch Keycloak every month and watch its security advisories
- [ ] Ship login and admin events to central logging

## Open decisions

- The `medaigency-mobile` redirect URI (`medaigency://auth/callback`) is a placeholder until the mobile app's scheme is fixed.
- How citizens sign in (phone + SMS code, or anonymous SOS) needs its own flow and is not set up here.
- Single sign-on with Birzeit University's own accounts (R-21).
- The idle timeout for privileged users: 30 minutes as set here, or 15.
