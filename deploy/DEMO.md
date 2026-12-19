# MEDAIGENCY demo: how to run it

The whole stack starts with one command: PostgreSQL, Keycloak, Redis, the six services, the gateway and the portal. The portal, gateway and Keycloak bind to `127.0.0.1`; PostgreSQL and Redis are not published at all (use `docker compose exec`).

## 1. Start (first time about 10 minutes, then under a minute)

1. Make sure Docker is running (Colima: `colima start --cpu 4 --memory 6`).
2. In this folder:

   ```bash
   cp .env.example .env
   # Fill every value. For example: openssl rand -base64 24
   docker compose up --build -d
   docker compose ps          # all services "running"; a service may restart once while PostgreSQL initialises
   ```

3. Open the portal: http://localhost:4200

**Already ran the stack before 18 Dec evening?** Add `KC_IDENTITY_CLIENT_SECRET` to `.env` (`openssl rand -hex 24`), then run `docker compose down -v` once and start again. Keycloak imports the realm only into an empty database, and the identity service needs its new service account to add users. This also resets the dev users' MFA, so do step 2 again.

## 2. Before the audience arrives

Each dev user has the temporary password from `KC_DEV_USER_PASSWORD`. At first sign-in Keycloak asks for a new password and an authenticator app (MFA for every stakeholder user). Do this once, beforehand, for the users you will show:

| User | Shows |
| --- | --- |
| `dev-crisis-coordinator` | Report incidents, request organisations, close and cancel |
| `dev-eoc-supervisor` | Approvals, suspend and reinstate, everything a coordinator does |
| `dev-system-admin` | Register a new organisation (the supervisor approves it: nobody approves their own) |
| `dev-civil-defence-officer` | Report an incident from an agency |

For the users step you also need a phone with an authenticator app and a private browser window. Use an email you have not used before: emails are unique and accounts cannot be deleted yet.

Demo mode loads 20 approved organisations (real names, fictional contacts and capacities) and creates every schema automatically.

**Dry run tonight, not tomorrow.** Run the whole script below once: both reports, a request, the onboarding and approval, Arabic, and the Redis step. Check that the map tiles load (the street map comes from openstreetmap.org, so the laptop needs internet). Take a screenshot of each step as a fallback.

## 3. Demo script (10 minutes)

1. **Situation map.** Sign in as `dev-crisis-coordinator`. Grey dots are organisations: hover for what they offer.
2. **Report in Arabic.** Select *Report incident*, zoom in to Nablus city and click a point in it, then enter:
   - Title: `حريق في عمارة سكنية`
   - Description: `حريق في الطابق الثالث ودخان كثيف، يوجد أطفال عالقين ومصابين`

   Select *Send to router*. The simulated AI classifies it as a fire, raises it to **Critical** (children, trapped), and proposes, per capability, the three best organisations with their reasons: covers Nablus, distance, capacity, local unit.
3. **Coordinator decides.** Select *Request this organisation* for Civil Defence Nablus and PRCS EMS Nablus. The incident becomes **Active**. Open *Router output (JSON)* to show exactly what the router returned.
4. **Report in English.** Zoom in to Ramallah city and click a point in it, then enter exactly `Car accident` / `Car accident with a bus, 6 injured`. Five or more casualties make it Critical and add hospital beds: PRCS EMS Ramallah, Palestine Medical Complex and the Palestinian Police come first.
5. **Organisation view.** Select an organisation dot (or the *Organisations* page): what it offers, its contact, and the incidents it was proposed or requested for.
6. **Onboarding.** As `dev-system-admin`, register an organisation in 5 steps, with its base location picked on the map and what it offers. As `dev-eoc-supervisor`, approve it in *Approvals* (vetting details shown). It appears on the map and in routing within a minute.
7. **Organisation users (60 s).**
   - As `dev-system-admin`: *Organisations* → Ministry of Health → *Users*. Add an admin with the role *Organisation user admin*. The one-time password shows once: select *Copy* before *Done*. "BZU only appoints each organisation's user admin."
   - In the private window, sign in with that email and password: Keycloak asks for a new password and the authenticator (its sign-in screens are English only). "Every stakeholder account has MFA from the first sign-in."
   - As the new admin: *Users* → Palestine Medical Complex (under the Ministry) → add a *Hospital coordinator*. Only the Ministry's own units are listed, and only the roles that fit each organisation are offered: an ambulance service cannot create police accounts.
   - Select *Disable* on that coordinator: the account is locked and signed out. The admin cannot disable themselves or another admin; only BZU can.
8. **Arabic.** Switch to عربي: the whole portal turns right-to-left. Organisation names and offerings stay as registered (English in the demo data).

Click only inside the West Bank cities: the demo data and the governorate lookup are not meant for points elsewhere.

### Say this aloud

- The router is a simulation: keyword rules in Arabic and English, not AI. The AI service replaces it later without other changes.
- "Confidence" comes from a rule formula, not a probability.
- Scores are points: covers the governorate 50, distance up to 40, spare capacity 10, local unit 5.
- Distance is a straight line, and the governorate is the nearest centre point, not the real border.
- The organisation names are real; contacts and capacities are invented, and there is no agreement with these organisations yet.
- *Request* records the decision; it does not notify the organisation yet.
- New users still see the national map: limiting what each organisation sees (region, assignment, sensitivity) is the next step. Don't sign in as the new staff member on screen.

## 4. Show Redis caching

Run it within a minute of sending a report:

```bash
set -a; . ./.env; set +a
docker compose exec redis redis-cli -a "$REDIS_PASSWORD" --no-auth-warning keys '*'
```

The key `medaigency:routing:responders:approved:v2` is the organisation directory the router keeps for 60 seconds (in memory first, Redis second).

## 5. Stop or reset

```bash
docker compose down        # stop, keep data
docker compose down -v     # stop and delete all data (fresh demo next time)
```

## Troubleshooting

- `docker compose logs -f organizations routing incidents` shows the back end.
- Port already in use: the demo uses 4200, 5000 and 8080 on this machine.
- Grey map with no streets: the laptop has no internet, or the tile server refused the request. Use the screenshots.
- Plain Keycloak sign-in page instead of the MEDAIGENCY one: Keycloak imports the realm only once, so a stack started before the theme was added keeps the old realm. Run `docker compose down -v` and start again, or in the admin console set Realm settings → Themes → Login theme to `medaigency` and turn on Arabic under Localization.
- If you sign in and see "You don't have access": the user has no staff role (for example `dev-citizen`).
