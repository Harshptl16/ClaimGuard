# ClaimGuard

A secure insurance-claims REST API with a guardrailed Gen AI assistant, built on ASP.NET Core (.NET 10) and PostgreSQL.
Every security control is mapped to the [OWASP API Security Top 10 (2023)](https://owasp.org/API-Security/editions/2023/en/0x11-t10/) and backed by an automated test or scan.

> **Status:** Sprint 2 (authentication and authorization). All data is synthetic. This is a personal learning project, not affiliated with any employer.

## Run it

**Prerequisites:** .NET 10 SDK, Docker Desktop.

### With Docker (API + PostgreSQL)

```bash
cp .env.example .env          # then fill in all three values (the file explains how)
docker compose up --build
```

On startup the API applies migrations and seeds synthetic demo data and demo accounts. Then open:

- Swagger UI: http://localhost:8080/swagger
- Health: http://localhost:8080/health

### Without Docker (API on your machine, database in Docker)

```bash
docker compose up -d db
dotnet user-secrets set "ConnectionStrings:ClaimGuard" \
  "Host=localhost;Port=5432;Database=claimguard;Username=claimguard;Password=<your .env password>" \
  --project src/ClaimGuard.Api
dotnet user-secrets set "Jwt:SigningKey" "<base64 key, see .env.example>" --project src/ClaimGuard.Api
dotnet user-secrets set "Seed:DemoPassword" "<at least 12 characters>" --project src/ClaimGuard.Api
dotnet run --project src/ClaimGuard.Api
# Swagger UI: http://localhost:5262/swagger
```

Secrets live in .NET user-secrets or `.env`, both outside Git. The API refuses to start without a signing key of at least 256 bits.

### Demo accounts

In Development, the API creates these accounts, all with the `DEMO_PASSWORD` / `Seed:DemoPassword` you set:

| Email | Role | Can see |
|---|---|---|
| `avery.sample@example.com` | Customer | Avery's 2 policies and 3 claims |
| `jordan.placeholder@example.com` | Customer | Jordan's policy and 2 claims |
| `priya.example@example.com` | Customer | Priya's policy and claim |
| `adjuster@example.com` | Adjuster | Every policy and claim, the queue, status changes |
| `admin@example.com` | Admin | Nothing yet (reports arrive in Sprint 4) |

In Swagger UI: call `POST /api/v1/auth/token` with an email and password, copy the `accessToken`, click **Authorize**, and paste it.

## API (v1)

Every endpoint requires a bearer token except sign-in, health and API info. Customers only ever see their own data: anything else returns 404, exactly like data that doesn't exist.

| Method and path | Who can call it | What it does |
|---|---|---|
| `POST /api/v1/auth/token` | Anyone | Exchanges email + password for a 15-minute JWT. Rate-limited to 10/min per IP; 5 failures lock the account for 15 minutes. |
| `POST /api/v1/claims` | Customer, own policy only | Files a claim. Status is always set to `Submitted` by the server. |
| `GET /api/v1/claims/{id}` | Owner, adjuster | Returns a claim with its notes and allowed next statuses. |
| `GET /api/v1/claims?status=&page=&pageSize=` | Adjuster | Claim queue, oldest first. Page size is capped at 50. |
| `PATCH /api/v1/claims/{id}/status` | Adjuster | Moves a claim Submitted → InReview → Approved/Denied. Anything else returns 409. |
| `POST /api/v1/claims/{id}/notes` | Owner, adjuster | Adds a plain-text note (max 2,000 characters). |
| `GET /api/v1/policies/{id}` | Owner, adjuster | Returns policy details, never the policyholder's personal data. |
| `GET /health` | Anyone | Liveness check. |

## Database migrations

Migrations live in `src/ClaimGuard.Api/Data/Migrations`. After changing an entity or the DbContext:

```bash
dotnet tool restore
dotnet ef migrations add <DescriptiveName> --project src/ClaimGuard.Api --output-dir Data/Migrations
```

A test fails the build if the model has changes that no migration covers.

## Test it

```bash
dotnet test
```

Docker must be running: integration tests start a throwaway PostgreSQL 17 container with Testcontainers and boot the real API in memory against it. They cover the endpoints, the status state machine, the audit log, the security baseline, and every authentication and authorization attack in the table below: forged, expired, tampered and `alg: none` tokens, brute force, and one customer reaching for another's data.

## Security features

| Control | OWASP | Status | Proven by |
|---|---|---|---|
| Security headers, no server banner | API8 | ✅ Sprint 0 | `BaselineSecurityTests`, `SecurityHeadersMiddlewareTests` |
| ProblemDetails errors, no stack traces | API8 | ✅ Sprint 0 | `BaselineSecurityTests` |
| Per-caller rate limiting (100/min) | API4 | ✅ Sprint 0 | `BaselineSecurityTests` |
| Non-root, chiseled container image | API8 | ✅ Sprint 0 | Trivy scan in CI |
| Secret, SAST and image scanning in CI | — | ✅ Sprint 0 | `.github/workflows/ci.yml` |
| Object-level authorization: customers see only their own data, others get 404 | API1 | ✅ Sprint 2 | `AuthorizationTests`, `OwnershipTests` |
| JWT auth: 15-min tokens, HS256 only, rejects expired/tampered/`alg: none` tokens | API2 | ✅ Sprint 2 | `TokenValidationTests`, `JwtTokenServiceTests` |
| PBKDF2 password hashing, lockout after 5 failures, no user enumeration | API2 | ✅ Sprint 2 | `AuthenticationTests` |
| Sign-in rate limit (10/min per IP) | API2, API4 | ✅ Sprint 2 | `AuthenticationTests` |
| DTOs only, no mass assignment or data leaks | API3 | ✅ Sprint 1 | `ClaimsEndpointsTests`, `MappingTests`, `RequestValidationTests` |
| Page-size cap and input length limits | API4 | ✅ Sprint 1 | `PagingTests`, `ClaimsEndpointsTests` |
| Parameterized queries only (EF Core) | Injection | ✅ Sprint 1 | Semgrep in CI, `ClaimsEndpointsTests` |
| Audit log of every claim change, no personal data | Logging | ✅ Sprint 1 | `ClaimsEndpointsTests` |
| Optimistic concurrency on status changes | Business logic | ✅ Sprint 1 | `ClaimService` (xmin row version) |
| Role policies on every action, deny by default | API5 | ✅ Sprint 2 | `AuthorizationTests` |
| Endpoint inventory: no accidental anonymous endpoints | API9 | ✅ Sprint 2 | `AuthorizationTests` |
| LLM output treated as untrusted | API10 | ⏳ Sprint 4 | |

The full threat model is in [`docs/threat-model.md`](docs/threat-model.md).

## Project layout

```
src/ClaimGuard.Api/
  Controllers/   thin: routing + auth attributes only
  Services/      business rules + ownership checks
  Data/          DbContext, entities, migrations
  Dtos/          request/response models (never entities)
  Security/      headers, rate limits, JWT, policies
  Ai/            redactor, prompt, schema validation
tests/           unit + integration (Testcontainers, negative security tests)
etl/             nightly reporting job
docs/            architecture, threat model, SSDF mapping, vuln register, ADRs
```

## Docs

- [Architecture](docs/architecture.md)
- [Threat model](docs/threat-model.md)
- [NIST SSDF mapping](docs/ssdf-mapping.md)
- [Vulnerability register](docs/vuln-register.md)
- [Architecture decision records](docs/adr/)
- [User stories](docs/user-stories.md)
- [Security policy](SECURITY.md)
