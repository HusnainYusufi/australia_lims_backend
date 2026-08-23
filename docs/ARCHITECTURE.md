# Architecture

Modular monolith in ASP.NET Core (.NET 10 LTS) with PostgreSQL, per the
Baseline Release scope (NFR-ARC-01..07). This document describes the layering,
the cross-cutting mechanisms, and the decisions that are expensive to change.

## 1. Layering and the dependency rule

```
Api  ─────────────►  Application  ─────►  Domain
 │                        ▲
 └──►  Infrastructure ────┘
```

- **Domain** (`PracticePlatform.Domain`) — entities, enums, invariants and the
  audit primitives (`AuditEvent`, `AuditHasher`). No package references at all.
- **Application** (`PracticePlatform.Application`) — use-case services
  (e.g. `TenantService`), request/response DTOs, FluentValidation validators,
  and the **ports**: `ITenantContext`, `IRequestContext`, `IClock`,
  `IUnitOfWork`, repository interfaces. Knows nothing about EF, HTTP or Npgsql.
- **Infrastructure** (`PracticePlatform.Infrastructure`) — the EF Core
  `PlatformDbContext` (the single data-access chokepoint), entity
  configurations, migrations, repository implementations, `TenantContext`,
  `SystemClock`.
- **Api** (`PracticePlatform.Api`) — minimal-API endpoints grouped per module,
  middleware (correlation id, security headers, tenant resolution), JWT
  validation, rate limiting, problem-details mapping, composition root.

`PracticePlatform.ArchitectureTests` enforces the arrows above with
NetArchTest; a violation fails CI. Module boundaries inside a layer are by
folder/namespace per business module (Tenancy, Organisations, Providers,
Identity, Auditing …) — the pattern to follow for every new module is the
Tenancy vertical slice.

## 2. Multi-tenancy (FR-PLAT-01, NFR-ARC-07)

Single logical database, row-level isolation, enforced in the data-access
layer — not in application code:

- Tenant-scoped entities implement `ITenantScoped` (`TenantId`).
- `PlatformDbContext` applies a global query filter to every such entity:
  `CurrentTenantId != null && e.TenantId == CurrentTenantId`. **Deny by
  default** — with no tenant context, tenant-scoped queries return nothing.
  Platform-level operations must opt in explicitly with `IgnoreQueryFilters()`.
- On save: adds inherit the current tenant (or throw if there is none);
  a mismatched or modified `TenantId` throws. Every scoped table carries an
  FK to `tenants` plus an index on `tenant_id`.
- The tenant is resolved per request by `TenantResolutionMiddleware` from the
  authenticated principal's `tenant_id` claim (Development also accepts an
  `X-Tenant-Id` header until the auth module ships). `TenantContext` is
  write-once per request.

Cross-tenant negative testing is part of the Day 6+ plan and the Day 20
acceptance demonstration (A3).

## 3. Audit framework (FR-IAM-11..13, NFR-AUD-01..06)

- Store: `audit.audit_events` — separate schema, `jsonb` payload,
  identity bigint PK.
- Written by `PlatformDbContext.SaveChangesAsync` for every create / amend /
  soft delete / hard delete, **in the same transaction** as the change.
  Synchronous `SaveChanges` is disabled so nothing bypasses the pipeline.
- Each event carries user id, tenant, action, entity type/id, changed values
  (old/new for amendments), UTC timestamp, source IP and correlation id.
  Credential fields (`PasswordHash`, `MfaSecret`) are redacted by name.
- **Tamper evidence (NFR-AUD-03)**: events are hash-chained per tenant —
  `hash = SHA256(canonical fields + previous_hash)`. Chain writers serialise on
  a per-tenant Postgres advisory lock (`pg_advisory_xact_lock`) inside the save
  transaction, so the chain never forks under concurrency.
- **Immutability (NFR-AUD-05)**: a database trigger rejects UPDATE and DELETE
  on the audit table, so it is append-only for every application user
  including tenant administrators.
- Read/view auditing (NFR-AUD-02 for record views) is written by the
  application layer when patient-record screens arrive (Day 9–10 scope), using
  the same store via `AuditActions.View`.
- The in-application audit viewer (FR-IAM-13) is Day 10 scope.

## 4. Soft delete (FR-PLAT-10)

`ISoftDeletable` deletes are converted to updates stamping
`deleted_at_utc` / `deleted_by_user_id`; global filters hide soft-deleted rows.
Hard deletion is only ever a privileged, audited path (later stage) and is
recorded as `HardDelete` in the audit store.

## 5. Persistence conventions

- EF Core 10 + Npgsql, snake_case naming (`EFCore.NamingConventions`).
- UUIDv7 primary keys generated client-side (time-ordered ⇒ index-friendly;
  ids exist before save for audit references).
- All timestamps UTC (`timestamptz`); per-location display time zones are IANA
  ids on `practice_locations` (FR-PLAT-09).
- Enums persisted as text for legibility of the database and the audit trail.
- `DeleteBehavior.Restrict` everywhere — no cascade deletes in a clinical system.
- Migrations are versioned and reversible (NFR-QUAL-07); generated migration
  code is excluded from analyzers via `.editorconfig`.

## 6. Integration seam (FR-INT-01, NFR-ARC-04 — upcoming)

Track B services (HI Service, My Health Record, eRx, Medicare/AIR/DVA, RTPM,
secure messaging) will connect through adapter interfaces defined in
Application with mock implementations in Infrastructure, plus an integration
transaction log (FR-INT-03). The Day 19 scope establishes those contracts; the
clinical domain never talks to an external service directly.

## 7. API conventions

- Versioned routes: `/api/v1/...`; endpoints grouped per module in
  `Endpoints/*.cs`.
- Errors are RFC 9457 problem details carrying a `correlationId`; internal
  detail is never returned to clients.
- Deny-by-default authorization: the fallback policy requires an authenticated
  user; anonymous access is an explicit, documented opt-out (health, version,
  and the temporary pre-auth tenant-admin surface, which is closed by the Day 5
  auth module).
- Every request gets a correlation id (`X-Correlation-ID`), echoed on the
  response, pushed to logs and stamped on audit events.

## 8. Decisions log

| # | Decision | Why |
|---|---|---|
| 1 | Modular monolith, not microservices | Single team, 20-day baseline, one deployable; module boundaries enforced by namespace + tests (NFR-ARC-01) |
| 2 | Row-level tenancy in one database | NFR-ARC-07 requirement; simplest model that satisfies isolation with DAL enforcement |
| 3 | Audit written in the DbContext, not middleware/interceptors | One chokepoint, same-transaction guarantee, impossible to bypass from application code |
| 4 | Hash chain + DB trigger rather than WORM storage | Meets NFR-AUD-03/05 now; storage-level WORM (e.g. S3 Object Lock export) can be layered on in the production-hardening stage |
| 5 | UUIDv7 client-generated keys | Time-ordered index locality in Postgres; ids available pre-save for auditing |
| 6 | No MediatR | Commercial licensing since v13; plain application services keep the slice simple and dependency-light |
| 7 | JWT symmetric-key validation scaffolded before the auth module | Endpoints are secure by default from the first deployment; the Day 5 auth module only adds the issuer |
