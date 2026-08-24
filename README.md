# Practice Platform — Australian GP PMS / CIS

Core Practice Platform for an Australian GP Practice Management & Clinical
Information System. This repository holds the backend (ASP.NET Core, .NET 10 LTS)
and its PostgreSQL schema, built to the 20-Day Baseline Release scope
(see [docs/requirements/](docs/requirements/)).

Target production topology: AWS **ap-southeast-2 (Sydney)** — Australian data
residency (NFR-PRIV-01) — with RDS PostgreSQL, encryption at rest, and secrets
in AWS Secrets Manager.

## Solution layout (clean architecture)

| Project | Role | May depend on |
|---|---|---|
| `PracticePlatform.Domain` | Entities, invariants, audit primitives | nothing |
| `PracticePlatform.Application` | Use cases, ports (repository/UoW/context interfaces), validation | Domain |
| `PracticePlatform.Infrastructure` | EF Core + Npgsql, tenant isolation, audit pipeline, repositories | Application |
| `PracticePlatform.Api` | HTTP surface, authnz, middleware, composition root | Application, Infrastructure |

The dependency rule is enforced by `PracticePlatform.ArchitectureTests` —
a breach fails the build.

Details: [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md).

## Getting started

Prerequisites: .NET SDK 10.0.4xx (pinned in [global.json](global.json)), Docker.

```bash
# 1. Local PostgreSQL 17 (synthetic dev credentials only)
docker compose up -d

# 2. Apply migrations
dotnet tool restore
dotnet ef database update --project src/PracticePlatform.Infrastructure --startup-project src/PracticePlatform.Api

# 3. Run the API
dotnet run --project src/PracticePlatform.Api

# 4. Verify
curl http://localhost:5490/health/ready        # port from ASPNETCORE_URLS / launchSettings
```

Sample requests: [PracticePlatform.Api.http](src/PracticePlatform.Api/PracticePlatform.Api.http).

Build, test, quality gate:

```bash
dotnet build     # warnings are errors; analyzers on
dotnet test      # unit + architecture tests
```

New migration:

```bash
dotnet ef migrations add <Name> --project src/PracticePlatform.Infrastructure --startup-project src/PracticePlatform.Api --output-dir Persistence/Migrations
```

## Non-negotiable platform rules

These are enforced in code — not by convention. Do not work around them.

1. **Tenant isolation lives in the data-access layer** (FR-PLAT-01).
   `PlatformDbContext` filters every tenant-scoped query to the current tenant
   (no tenant context ⇒ no rows) and rejects cross-tenant writes.
2. **Every write is audited** (FR-IAM-11). `SaveChangesAsync` emits hash-chained
   `audit.audit_events` rows in the same transaction as the change. The table is
   append-only at the database level — UPDATE/DELETE raise an exception.
3. **Deletes are soft** (FR-PLAT-10). `ISoftDeletable` deletes become stamped
   updates; hard deletion is a later privileged, audited path.
4. **No secrets in the repo** (NFR-SEC-02). Production configuration comes from
   the environment / AWS Secrets Manager. The only credentials in source are the
   throwaway local docker ones.
5. **No real patient data anywhere outside production** (NFR-SEC-11). Synthetic
   Australian test data only.
6. **No PHI in logs** (NFR-OPS-01). Log correlation ids and technical context,
   never names, identifiers or clinical content. EF sensitive-data logging stays off.

## Compliance context

The binding privacy framework for this product is the **Privacy Act 1988 (APPs)**
and Australian digital-health requirements (ADHA conformance, My Health Records
Act) — with controls equivalent to HIPAA technical safeguards (access control,
audit controls, integrity, transmission security). Mapping:
[docs/SECURITY_COMPLIANCE.md](docs/SECURITY_COMPLIANCE.md).

## Status

Delivered: solution architecture, multi-tenancy, hash-chained audit framework,
tenancy provisioning slice, and the authentication module
([DD-001](docs/design/DD-001-authentication-sessions.md)) — tenant-code login,
lockout, server-side sessions with rotation/reuse-detection, forced logout,
platform-operator provisioning (`dotnet run -- create-operator <email>`), and a
Testcontainers integration-test harness covering the full auth matrix.
Next per the 20-day plan: TOTP MFA (DD-002, Day 8), RBAC/permissions (Day 7),
audit viewer (Day 10), practice/provider configuration (Days 11–12), patient
registration (Days 13–15).
