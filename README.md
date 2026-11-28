# Humanitarian Crisis Management Platform (SE205.3)

Affected people submit requests for help. An AI service (with a rule-based fallback) classifies and prioritises them, coordinators approve or override, resources and shelters are allocated, people are notified, and every step is audited.

**Architecture:** modular monolith in four layers (Domain, Application, Infrastructure, Api), SQL Server through EF Core, React client in `client/` (added later). AI assessment and notifications run asynchronously through a transactional outbox and a background worker. Details: `docs/architecture-decisions.md`, `docs/class-diagram.mermaid`, `docs/sequence-golden-workflow.mermaid`.

## Prerequisites
- .NET SDK 10 (the project targets `net10.0`, set once in `Directory.Build.props`)
- SQL Server: LocalDB (installed with Visual Studio), Express, or Docker
- Node 22 or newer for the client

## Run
```bash
dotnet restore
dotnet tool install --global dotnet-ef --version 10.*     # once

# create or update the database (the migrations are in the repository)
dotnet ef database update -p src/HumanitarianPlatform.Infrastructure -s src/HumanitarianPlatform.Api

# after changing an entity: add a migration, then update again
dotnet ef migrations add <Name> -p src/HumanitarianPlatform.Infrastructure -s src/HumanitarianPlatform.Api

# SQL script for submission
dotnet ef migrations script -p src/HumanitarianPlatform.Infrastructure -s src/HumanitarianPlatform.Api -o db/schema.sql

dotnet run --launch-profile http --project src/HumanitarianPlatform.Api   # http://localhost:5080/swagger
dotnet test
```
The connection string in `src/HumanitarianPlatform.Api/appsettings.json` points at LocalDB (`(localdb)\MSSQLLocalDB`). For Docker or SQL authentication use, for example, `Server=localhost,1433;Database=HumanitarianPlatform;User Id=sa;Password=<your password>;TrustServerCertificate=True`.

The launch profile sets the Development environment. On first start in Development the API seeds roles, permissions, demo accounts and sample shelters and stock (nothing is added twice). The development JWT key lives in `appsettings.Development.json` so the project runs after cloning; any real deployment must set `Jwt:Key` through user-secrets or an environment variable.

## Run the client
```bash
cd client
npm install
npm run dev      # http://localhost:5173, the API must be running on http://localhost:5080
```
Set `VITE_API_URL` in `client/.env.local` if the API runs somewhere else (see `client/.env.example`). In development the sign-in page has a drop-down that fills in a demo account.

## AI assessment
When a request is submitted it is saved straight away. A background worker then assesses it: a suggested category and urgency, a confidence, a plain-language reason, and a flag for possible duplicates. The request goes into the review queue. Nothing is applied until a person approves, modifies, rejects or defers the assessment, and an assessment can raise the urgency the person declared but never lower it.

By default the assessment uses built-in keyword rules, so the project runs without any account or key. To use an AI service instead (any OpenAI-compatible chat service), set these with user-secrets so the key never enters the repository:
```bash
dotnet user-secrets set "Ai:Provider" "OpenAiCompatible" --project src/HumanitarianPlatform.Api
dotnet user-secrets set "Ai:BaseUrl" "https://api.openai.com/v1" --project src/HumanitarianPlatform.Api
dotnet user-secrets set "Ai:Model" "<model name>" --project src/HumanitarianPlatform.Api
dotnet user-secrets set "Ai:ApiKey" "<your key>" --project src/HumanitarianPlatform.Api
```
Only the request text and the declared category and urgency are sent: no names, contact details or exact location. Calls have a timeout, retries and a circuit breaker. If the service fails, the rules answer and the result is marked as a fallback.

## Test credentials (Development only)
Password for every demo account: `Demo@2026!`

| Email | Role | Can |
|---|---|---|
| `admin@demo.local` | System Administrator | everything, including the audit log |
| `coordinator@demo.local` | Emergency Coordinator | review requests, decide on AI recommendations including critical ones, allocate resources, read the audit log |
| `casemanager@demo.local` | Case Manager | review requests, decide on non-critical AI recommendations |
| `logistics@demo.local` | Logistics Manager | manage and allocate resources |
| `shelter@demo.local` | Shelter Administrator | manage shelters |
| `volunteer@demo.local` | Volunteer Coordinator | manage volunteers |
| `donor@demo.local` | Donor Officer | manage donations |
| `partner@demo.local` | Partner Officer | manage resources, view reports |
| `affected@demo.local` | Affected Person | submit requests |

## Try authentication in Swagger
1. Open `http://localhost:5080/swagger`, run **POST /api/auth/login** with `{"email":"coordinator@demo.local","password":"Demo@2026!"}` and copy `accessToken` from the response.
2. Click **Authorize**, paste the token, then call **GET /api/auth/me** (shows your roles and permissions) and **GET /api/audit** (shows the sign-in you just made).
3. Log in as `affected@demo.local` and call **GET /api/audit**: the answer is 403, because that role has no `audit.read` permission.

| Method | Path | Who |
|---|---|---|
| POST | `/api/auth/login` | anyone (10 attempts per minute per address) |
| POST | `/api/auth/register` | anyone; creates an affected-person account |
| GET | `/api/auth/me` | any signed-in user |
| GET | `/api/audit` | `audit.read` (Emergency Coordinator, System Administrator) |
| POST | `/api/requests` | `requests.create` (Affected Person) |
| GET | `/api/requests/mine` | `requests.create` |
| GET | `/api/requests/{id}` | the person who asked, or `requests.review` |
| GET | `/api/requests/review-queue` | `requests.review`, most urgent first |
| POST | `/api/recommendations/{id}/decision` | `ai.decide`; critical requests also need `ai.decide.critical` |
| GET | `/api/requests/{id}/allocation` | `resources.allocate`: what is needed, proposed and short |
| POST | `/api/requests/{id}/allocation` | `resources.allocate`: confirm stock lines, or a shelter |
| POST | `/api/requests/{id}/advance` | `resources.allocate`: `Dispatch`, `Deliver`, then `Close` |
| GET | `/api/notifications/mine` | any signed-in user: their messages |
| GET | `/api/health` | anyone |

## Try the request workflow in Swagger
1. Sign in as `affected@demo.local` and call **POST /api/requests** with `{"category":"Medicine","declaredUrgency":"Medium","description":"My mother needs her asthma inhaler and we cannot reach the pharmacy.","peopleAffected":2}`. The answer is 201 with the status `Submitted`.
2. After a few seconds, **GET /api/requests/{id}** shows `AwaitingReview`: the background assessment has run.
3. Sign in as `coordinator@demo.local` and call **GET /api/requests/review-queue**. Copy a `recommendationId`.
4. Call **POST /api/recommendations/{id}/decision** with `{"action":"Approved"}`. The request becomes `Approved`. Try `{"action":"Modified","reason":"...","urgency":"High"}` too.
5. Sign in as `casemanager@demo.local` and try to approve a Critical request: the answer is 403, because only the emergency coordinator holds `ai.decide.critical`.

## Allocation and notifications
An approved request is allocated stock, or a shelter place for a shelter request. The proposal weighs urgency, other waiting requests, quantity and distance, and a shortage gives a partial allocation with the shortfall shown. Planning assumptions (in `NeedsCalculator`): 1 food pack per person, 3 litres of water per person, 1 medical kit for every 4 people, 1 vehicle for transport. Reserved stock becomes used when it is dispatched. Then the request is delivered and closed, and a shelter place is freed on closing.

The person is told about each step: an in-app message always, and an email too when a mail server is configured. Set these with user-secrets (`Email:Host`, `Email:Port`, `Email:User`, `Email:Password`, `Email:From`, `Email:EnableSsl`). Without them email is recorded as skipped.

`scripts/demo-shortage.ps1` runs a repeatable shortage scenario: three requests need more medical kits than exist, and the proposal keeps stock for the more urgent ones. Run it once on a fresh database with the API running.

## Layout
```
src/HumanitarianPlatform.Domain          entities, enums, business rules, roles and permissions
src/HumanitarianPlatform.Application     use cases (auth, audit) and interfaces: repository, strategies, events, channels
src/HumanitarianPlatform.Infrastructure  EF Core, repositories, password hashing, audit, seeding (later: AI, email, map, outbox worker)
src/HumanitarianPlatform.Api             controllers, JWT, RBAC policies, rate limiting, Swagger, error handling
scripts/                                 repeatable demo scenarios
tests/HumanitarianPlatform.Tests         xUnit tests
client/                                  React client: sign-in, asking for help, review queue and decisions, audit log
db/                                      schema.sql generated from migrations
docs/                                    architecture decisions and UML diagrams
```

## Git workflow
- `main` always builds and passes tests. Work on `feature/<area>-<short-name>`, open a pull request, merge after review.
- Commit messages: imperative, prefixed `feat:`, `fix:`, `test:` or `docs:`.
- Commit under your own name and email (`git config user.name` and `user.email`).

## Known limitations
- The client keeps the access token in `sessionStorage` (cleared when the tab closes); an httpOnly cookie would be safer against XSS.
- Access tokens last 60 minutes and there are no refresh tokens; a removed permission applies when the token expires.
- No account lockout yet; login and registration are limited to 10 attempts per minute per address instead.
- Demo coordinates for the sample shelters and stock are placeholders (`DbSeeder`); set them to your demo area.
