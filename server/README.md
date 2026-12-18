# MEDAIGENCY back end (.NET 10 microservices)

Started as an initial structure. The **Organizations** service now holds the first real feature, the stakeholder module (organisation tree, capabilities, coverage, approval). The other services still have one sample endpoint each.

## Structure

```
server/
  gateway/Medaigency.Gateway            YARP: the single entry point (REST), JWT check, rate limit
  services/<Service>/
    Medaigency.<Service>.Domain         entities only, no framework references
    Medaigency.<Service>.Application    use cases + interfaces (ports)
    Medaigency.<Service>.Infrastructure EF Core / PostgreSQL repositories, gRPC clients
    Medaigency.<Service>.Api            thin minimal-API endpoints + gRPC server
  building-blocks/
    Medaigency.SharedKernel             Entity, Result, IReadRepository<T> / IWriteRepository<T>, IUnitOfWork
    Medaigency.ServiceDefaults          logging, health, OpenAPI, Keycloak auth, staff-only default policy, roles, Result → HTTP
  protos/                               gRPC contracts, the only thing services share
  tests/                                unit tests + architecture tests that enforce the rules below
```

Services: **Organizations** (port 5101, gRPC 5111), **Identity** (5102), **Audit** (5103), **SosIntake** (5104), **Incidents** (5105), **Routing** (5106, gRPC 5116). Gateway: 5000.
Later tasks add RabbitMQ for events between services and the separate AI service, which replaces the Routing simulation.

## Incident routing (demo, 19 Dec 2026)

1. The portal posts a report to `POST /api/incidents` (title, description, point).
2. **Incidents** calls **Routing** over gRPC with the reporter's token.
3. **Routing** classifies the text with the simulated AI (`classification-rules.json`: Arabic and English keywords → type, severity, needed capabilities, confidence, evidence, model `simulation-v1`). It finds the governorate (nearest centre, approximate) and ranks approved organisations per capability: covers the governorate, distance, spare capacity, local unit. It returns the top 3 with reasons.
4. The organisation directory comes from **Organizations** (`ListApproved` gRPC) and is cached with HybridCache: memory first, then Redis (`ConnectionStrings:Redis`), for 60 seconds.
5. **Incidents** stores the incident, the proposals and the router's full output as JSON. If the router is down, the incident is still stored, unscored and flagged for review.
6. A coordinator requests a proposed organisation (`/assignments/{id}/request`), which makes the incident Active; close and cancel end it.

The router has no REST endpoint: only Incidents calls it. The stored JSON is shown in the portal's incident detail and returned by `GET /api/incidents/{id}`.
Service-to-service calls forward the caller's token. They go over plain HTTP only to localhost or, with `Grpc:AllowInsecurePrivateNames=true` (the compose demo), to a single-label service name; everything else must use https.

To swap in the AI service later, replace `IIncidentClassifier` in Routing; nothing else changes.

## Demo stack

`../deploy/DEMO.md`: one `docker compose up --build` runs PostgreSQL, Keycloak, Redis, every service and the portal. Demo mode (`Demo:Enabled`) applies migrations at startup and loads `seed/demo-organizations.json`.

## Rules (enforced by `tests/Medaigency.ArchitectureTests`)

1. Each service owns its own PostgreSQL database. There is no shared database.
2. Services call each other only through gRPC contracts in `protos/`, never through project references.
3. Dependencies point inwards: Api → Application → Domain. Infrastructure implements Application's interfaces.
4. Data access goes only through repositories and Unit of Work. No DbContext outside Infrastructure.
5. SOLID. Services, repositories, clients and factories sit behind interfaces and are injected. Data types don't need interfaces.
6. Add a design pattern only when it is needed, and no code that isn't needed yet.
7. Every endpoint requires a valid Keycloak token with a staff role. Only `/health` (and OpenAPI in Development) is open. SOS intake is the one endpoint any signed-in user may call.

Unit tests cover each service's domain and use cases, plus the Keycloak role mapping and the result-to-HTTP mapping. What the architecture tests check today: Domain depends only on System and SharedKernel; Application has no outer-layer or framework references; Api has no EF Core or Npgsql; no service references another service; SharedKernel depends only on System. A self-test proves the checker catches a known dependency.

## Stakeholder module (Organizations)

| Endpoint (through the gateway) | Who |
| --- | --- |
| `GET /api/organizations?status=` | any staff role; only managers see Pending, Rejected and Suspended |
| `POST /api/organizations` (registers as Pending, with focal point and vetting data) | eoc-supervisor, system-admin |
| `POST /api/organizations/{id}/approve`, `/reinstate` | eoc-supervisor |
| `POST /api/organizations/{id}/reject`, `/suspend` with `{ "reason": "…" }` | eoc-supervisor |
| `GET /api/incidents?status=&organizationId=`, `GET /api/incidents/{id}` | any staff role |
| `POST /api/incidents` | crisis-coordinator, eoc-supervisor, civil-defence-officer, police-officer, hospital-coordinator, response-crew |
| `POST /api/incidents/{id}/assignments/{assignmentId}/request`, `/close`, `/cancel` | crisis-coordinator, eoc-supervisor |

Rules in the domain:

- A child needs an approved parent, at registration, at approval and at reinstatement.
- Capabilities come from a fixed catalogue; coverage must be one or more of the 16 governorate codes.
- Pending → Approved or Rejected; Approved → Suspended → Approved (reinstate).
- Reject and suspend need a reason. Every decision stores who and when.
- The person who registered an organisation cannot approve it.

Create the database (dotnet-ef is a local tool):

```bash
dotnet tool restore
dotnet ef database update --project services/Organizations/Medaigency.Organizations.Infrastructure --startup-project services/Organizations/Medaigency.Organizations.Api
```

The Angular portal that uses this module is in `../web`.

## Run locally

Prerequisites: .NET 10 SDK, PostgreSQL (the repo's docker-compose Postgres on port 5433 works), and Keycloak (see `infra/keycloak`).

Passwords are never stored in the repo. Pass each connection string's password through an environment variable, for example:

```bash
export ConnectionStrings__Organizations="Host=localhost;Port=5433;Database=medaigency_organizations;Username=medaigency_organizations;Password=<your password>;Maximum Pool Size=20"
dotnet run --project services/Organizations/Medaigency.Organizations.Api
dotnet run --project gateway/Medaigency.Gateway
```

Build and test everything:

```bash
dotnet build
dotnet test
```

Container image for a service (from this folder):

```bash
docker build --build-arg PROJECT=services/Organizations/Medaigency.Organizations.Api -t medaigency/organizations .
```

Each service has its own database user (`medaigency_<service>`) with rights on its own database only.

## Deviations from the task text

- The solution file is `Medaigency.slnx` (the .NET 10 default format).
- `Medaigency.ServiceDefaults` holds the shared hosting setup, so each `Program.cs` stays a few lines.
- One shared `Dockerfile` for all services; it renames the published apphost to `/app/entrypoint`.

## Not in this step (on purpose)

- Integration tests with Testcontainers.
- RabbitMQ, the AI service and anonymous SOS (which needs abuse controls first).
- Renames waiting for delete permission: `IAuditRepository` → `IAuditEntryRepository`, `IdentityServiceDbContext` → `IdentityDbContext`, `IOrganizationService` → `IOrganizationQueries`, one shared `ICurrentUser`.
- Editing an organisation's profile: removed until it has a screen and a re-approval rule (routing depends on capabilities and coverage).
- Integration tests against real PostgreSQL, Keycloak and Redis (run the demo stack; the in-memory API tests cover the role policies).
- Later: forwarded headers behind the proxy, PostGIS for SOS location, deciding whether Keycloak Organizations or this service is the source of truth, limiting each user to their own organisation subtree (including who sees focal-point contacts), audit events and a concurrency token on Organization, paging the list, a gRPC `FindResponders(capability, governorate)` call for routing.
