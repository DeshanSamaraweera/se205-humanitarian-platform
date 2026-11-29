# Humanitarian Crisis Management Platform (SE205.3)

Affected people ask for help. An AI service (with a rule-based fallback) classifies and prioritises each request and flags possible duplicates. Coordinators approve or override, stock or a shelter place is allocated, people are notified, and every step is audited. Volunteers, donations, shelters, stock, crisis events, users and reports are managed in the same system.

**Architecture:** modular monolith in four layers (Domain, Application, Infrastructure, Api), SQL Server through EF Core, a React client in `client/`. AI assessment and notifications run asynchronously through a transactional outbox and a background worker. Details: `docs/architecture-decisions.md`, `docs/class-diagram.mermaid`, `docs/sequence-golden-workflow.mermaid`.

## Prerequisites
- .NET SDK 10 (the project targets `net10.0`, set once in `Directory.Build.props`)
- SQL Server: LocalDB (installed with Visual Studio), Express, or Docker
- Node 22 or newer for the client

## Set up and run
```powershell
dotnet restore
dotnet tool install --global dotnet-ef --version 10.*     # once

# 1. Create or update the database from the migrations in the repository
./scripts/setup-database.ps1          # same as: dotnet ef database update -p src/HumanitarianPlatform.Infrastructure -s src/HumanitarianPlatform.Api

# 2. Start the API (http://localhost:5080/swagger)
dotnet run --launch-profile http --project src/HumanitarianPlatform.Api

# 3. Start the client in a second terminal (http://localhost:5173)
cd client
npm install
npm run dev
```
The connection string in `src/HumanitarianPlatform.Api/appsettings.json` points at LocalDB (`(localdb)\MSSQLLocalDB`). For Docker or SQL authentication use, for example, `Server=localhost,1433;Database=HumanitarianPlatform;User Id=sa;Password=<your password>;TrustServerCertificate=True`.

The launch profile sets the Development environment. On first start in Development the API seeds roles, permissions, demo accounts and sample data (shelters, stock, requests, volunteers, a campaign and donations); nothing is added twice. The development JWT key lives in `appsettings.Development.json` so the project runs after cloning; any real deployment must set `Jwt:Key` through user-secrets or an environment variable.

Set `VITE_API_URL` in `client/.env.local` if the API runs somewhere else (see `client/.env.example`). In development the sign-in page has a drop-down that fills in a demo account.

## Database scripts
- `db/schema.sql`: every table, index and constraint, generated from the migrations. Regenerate it with `./scripts/export-schema.ps1` after any model change. Run it on an empty database to create the schema without .NET.
- Migrations are in `src/HumanitarianPlatform.Infrastructure/Migrations`. To change the model: edit an entity, then `dotnet ef migrations add <Name> -p src/HumanitarianPlatform.Infrastructure -s src/HumanitarianPlatform.Api`, then `./scripts/setup-database.ps1`.
- Roles, demo accounts and sample data are added by the API itself on first start in Development (`DbSeeder`).

## HTTPS
The `https` launch profile serves the API on `https://localhost:7080`.
```powershell
dotnet dev-certs https --trust                                            # once; confirm the prompt
dotnet run --launch-profile https --project src/HumanitarianPlatform.Api
```
Then set `VITE_API_URL=https://localhost:7080` in `client/.env.local` and restart the client. The API redirects plain HTTP to HTTPS when the HTTPS port is available.

## Test credentials (Development only)
Password for every demo account: `Demo@2026!`

| Email | Role | Can |
|---|---|---|
| `admin@demo.local` | System Administrator | everything: users, roles, organisations, crisis events, audit log |
| `coordinator@demo.local` | Emergency Coordinator | review requests, decide on AI recommendations including critical ones, allocate resources, reports, crisis events, audit log |
| `casemanager@demo.local` | Case Manager | review requests, decide on non-critical AI recommendations, reports |
| `logistics@demo.local` | Logistics Manager | manage stock, allocate resources, reports |
| `shelter@demo.local` | Shelter Administrator | manage shelters, reports |
| `volunteer@demo.local` | Volunteer Coordinator | manage volunteers and tasks, reports |
| `donor@demo.local` | Donor Officer | manage donations and campaigns, reports |
| `partner@demo.local` | Partner Officer | manage stock, reports |
| `affected@demo.local` | Affected Person | submit and follow requests, read messages, see open shelters |

The Administrator's "Users and roles" page shows exactly what each role may do.

## Features
| Area | What it does |
|---|---|
| Citizen portal | Ask for help (with address look-up on a map), follow requests, read messages, see open shelters |
| AI assessment | Suggested category and urgency, confidence, reason, duplicate flags; people approve, change (reason required) or reject; rules fallback if the AI service fails |
| Coordination | Review queue, decisions on AI output, allocation of stock or a shelter place, dispatch, delivery, closing |
| Resources | Multi-constraint allocation (urgency, waiting requests, quantity, distance), shortage handling, stock and shelter management |
| Notifications | In-app messages always; email when a mail server is configured; one message per event and channel, sent asynchronously |
| Map integration | OpenStreetMap geocoding and road distances, with timeouts, caching and a straight-line fallback |
| Volunteers | Registration, skills, availability, verification, ranked suggestions for a task, assignment, acceptance, hours worked |
| Donations | Money and goods, screening that flags unusual gifts for review, campaigns, spending that cannot exceed funds held, transparency report |
| Reports | Unresolved cases, response time, stock use, shelter occupancy, AI override rate |
| Administration | Crisis events and operational areas, staff accounts and roles, organisations |
| Audit | Sign-ins, decisions, allocations and all administrative changes |

## AI assessment
When a request is submitted it is saved straight away. A background worker then assesses it: a suggested category and urgency, a confidence, a plain-language reason, and a flag for possible duplicates. The request goes into the review queue. Nothing is applied until a person approves, modifies, rejects or defers the assessment, and an assessment can raise the urgency the person declared but never lower it.

By default the assessment uses built-in keyword rules, so the project runs without any account or key. To use an AI service instead (any OpenAI-compatible chat service), set these with user-secrets so the key never enters the repository:
```powershell
dotnet user-secrets set "Ai:Provider" "OpenAiCompatible" --project src/HumanitarianPlatform.Api
dotnet user-secrets set "Ai:BaseUrl" "https://api.openai.com/v1" --project src/HumanitarianPlatform.Api
dotnet user-secrets set "Ai:Model" "<model name>" --project src/HumanitarianPlatform.Api
dotnet user-secrets set "Ai:ApiKey" "<your key>" --project src/HumanitarianPlatform.Api
```
Only the request text and the declared category and urgency are sent: no names, contact details or exact location. Calls have a timeout, retries and a circuit breaker. If the service fails, the rules answer and the result is marked as a fallback.

## Map service
Addresses are looked up with Nominatim and road distances come from the public OSRM server (both OpenStreetMap services). Only the typed address or two coordinate pairs are sent. Calls time out after 4 seconds with one retry, answers are cached, and after a failure the service is skipped for a minute. If it cannot be reached, the form asks for the current location instead and allocation plans show straight-line distances and say so. To switch the service off, set `"Mapping": { "Provider": "None" }` in `appsettings.json`.

## Email
The person is told about each step: an in-app message always, and an email too when a mail server is configured. Set `Email:Host`, `Email:Port`, `Email:User`, `Email:Password`, `Email:From` and `Email:EnableSsl` with user-secrets. Without them email is recorded as skipped.

## Allocation
An approved request is allocated stock, or a shelter place for a shelter request. Planning assumptions (in `NeedsCalculator`): 1 food pack per person, 3 litres of water per person, 1 medical kit for every 4 people, 1 vehicle for transport. A shortage gives a partial allocation with the shortfall shown. Reserved stock becomes used when it is dispatched, and a shelter place is freed on closing. `scripts/demo-shortage.ps1` runs a repeatable shortage scenario on a fresh database with the API running.

## Tests
```powershell
dotnet test tests/HumanitarianPlatform.Tests                       # unit tests: fast, no database
dotnet test tests/HumanitarianPlatform.IntegrationTests            # real API and a real database (needs SQL Server LocalDB)
dotnet test                                                        # everything
```
- **Unit tests** cover domain rules, services with in-memory fakes, the matcher, the screening rules, the mapping fallback and the reports.
- **Integration tests** start the API in memory against a separate database (`HumanitarianPlatform_IntegrationTests`, rebuilt on each run) and exercise the whole workflow, role-based access, validation and error responses. They never touch the development database.
- **API checks:** import `postman/HumanitarianPlatform.postman_collection.json` into Postman and run the folders in order with the Collection Runner. Swagger is at `/swagger`.
- **UAT:** `docs/uat-script.md` lists 20 scenarios with expected results.

## API summary
Every endpoint is described in Swagger. The main groups:

| Group | Paths | Who |
|---|---|---|
| Auth | `POST /api/auth/login`, `POST /api/auth/register`, `GET /api/auth/me` | anyone (sign-in and registration: 10 attempts per minute per address); `me` needs sign-in |
| Requests | `POST /api/requests`, `GET /api/requests/mine`, `GET /api/requests/{id}`, `GET /api/requests/review-queue`, `GET /api/requests/active` | `requests.create`; the owner or staff; `requests.review`; staff |
| Decisions | `POST /api/recommendations/{id}/decision` | `ai.decide`; critical also needs `ai.decide.critical` |
| Allocation | `GET/POST /api/requests/{id}/allocation`, `POST /api/requests/{id}/advance` | `resources.allocate` |
| Messages | `GET /api/notifications/mine` | any signed-in user |
| Maps | `GET /api/maps/geocode`, `GET /api/maps/route` | any signed-in user (30 per minute) |
| Shelters | `GET/POST /api/shelters`, `PUT /api/shelters/{id}`, `GET /api/shelters/public` | `shelters.manage`; `public` needs sign-in |
| Stock | `GET/POST /api/stock`, `POST /api/stock/{id}/replenish`, `GET /api/stock/resource-types` | `resources.manage` |
| Volunteers | `/api/volunteers`, `/api/volunteers/tasks` and its `matches`, `assign`, `respond`, `complete`, `cancel` | `volunteers.manage` |
| Donations | `/api/donations`, `/api/donations/summary`, `/api/donations/campaigns` and `expenditures` | `donations.manage` |
| Reports | `GET /api/metrics` | `reports.view` |
| Crisis events | `/api/crises`, `/api/crises/{id}/status`, `/api/crises/{id}/areas` | `crises.manage` |
| Administration | `/api/admin/users`, `/api/admin/roles`, `/api/admin/organisations` | `users.manage` |
| Audit | `GET /api/audit` | `audit.read` |
| Health | `GET /api/health` | anyone |

Errors use one shape (ProblemDetails): 400 validation with field errors, 401 not signed in, 403 not allowed, 404 not found, 409 a rule or a concurrent change blocked the action.

## Layout
```
src/HumanitarianPlatform.Domain          entities, enums, business rules, roles and permissions
src/HumanitarianPlatform.Application     use cases and interfaces: repositories, strategies, events, channels
src/HumanitarianPlatform.Infrastructure  EF Core, repositories, password hashing, audit, seeding, AI, email, map, outbox worker
src/HumanitarianPlatform.Api             controllers, JWT, RBAC policies, rate limiting, Swagger, error handling
tests/HumanitarianPlatform.Tests         unit tests (xUnit)
tests/HumanitarianPlatform.IntegrationTests  API and database tests (xUnit, WebApplicationFactory)
client/                                  React client
db/                                      schema.sql generated from the migrations
docs/                                    architecture decisions, UML diagrams (sources and images), UAT script
postman/                                 Postman collection
scripts/                                 database setup and export, demo scenarios
```

## Diagrams
Sources are Mermaid text in `docs/`; ready-made images are in `docs/images/`.

| Diagram | Files |
|---|---|
| Class diagram (domain model) | `class-diagram.mermaid`, `class-diagram-volunteers-donations.mermaid` |
| Class diagram (design patterns) | `class-diagram-patterns.mermaid`, `class-diagram-integration.mermaid` |
| Use cases | `use-case-diagram.mermaid` (overview), `use-case-citizen.mermaid`, `use-case-coordination.mermaid`, `use-case-management.mermaid` |
| Components | `component-diagram.mermaid` |
| Sequence (main workflow) | `sequence-golden-workflow.mermaid` |

To change one, edit the `.mermaid` file and re-export it: `npx @mermaid-js/mermaid-cli -i docs/<name>.mermaid -o docs/images/<name>.png -s 2`, or paste it into https://mermaid.live.

## Git workflow
- `main` always builds and passes tests. Work on `feature/<area>-<short-name>`, open a pull request, merge after review.
- Commit messages: imperative, prefixed `feat:`, `fix:`, `test:` or `docs:`.
- Commit under your own name and email (`git config user.name` and `user.email`).

## Known limitations
- **Not built:** SMS and push notifications (email and in-app only), payment processing (donations are recorded, in US dollars), demand forecasting, anomaly detection, multilingual AI output, file uploads for supporting evidence.
- **Volunteers do not sign in.** None of the nine roles is "Volunteer", so a coordinator records each volunteer's acceptance, decline and hours.
- **Map service:** the public OpenStreetMap servers are shared and rate-limited, so results are cached and there is a straight-line fallback. Ranking of stock and shelters uses straight-line distance; road distance is shown.
- **Reports are computed live** from current data. There are no stored historical snapshots or trend charts.
- **Tokens:** the client keeps the access token in `sessionStorage` (cleared when the tab closes); an httpOnly cookie would be safer against XSS. Tokens last 60 minutes with no refresh, so a changed role applies at the next sign-in.
- **Sign-in protection:** no account lockout; sign-in and registration are limited to 10 attempts per minute per address instead.
- **Deployment:** runs locally only (LocalDB and a development HTTPS certificate). A real deployment needs a managed database, a real certificate, secrets in a vault and HSTS.
- **Integration tests need SQL Server LocalDB** and rebuild their own database on every run.
- Demo coordinates for sample shelters, stock and volunteers are placeholders (`DbSeeder`); set them to your demo area.
