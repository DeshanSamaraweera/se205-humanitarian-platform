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

# create the database
dotnet ef migrations add InitialCreate -p src/HumanitarianPlatform.Infrastructure -s src/HumanitarianPlatform.Api
dotnet ef database update -p src/HumanitarianPlatform.Infrastructure -s src/HumanitarianPlatform.Api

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
| GET | `/api/health` | anyone |

## Layout
```
src/HumanitarianPlatform.Domain          entities, enums, business rules, roles and permissions
src/HumanitarianPlatform.Application     use cases (auth, audit) and interfaces: repository, strategies, events, channels
src/HumanitarianPlatform.Infrastructure  EF Core, repositories, password hashing, audit, seeding (later: AI, email, map, outbox worker)
src/HumanitarianPlatform.Api             controllers, JWT, RBAC policies, rate limiting, Swagger, error handling
tests/HumanitarianPlatform.Tests         xUnit tests
client/                                  React client: sign-in, role-based menu, audit log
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
