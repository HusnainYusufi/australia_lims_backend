# DD-001 — Authentication & Session Management

| | |
|---|---|
| Status | Implemented on this branch (see §10 for as-built deviations) |
| Branch | `feature/identity-authentication` |
| Requirements | FR-IAM-01 (accounts, password policy, lockout), FR-IAM-07 (sessions), FR-IAM-11 (audit of login events); prepares FR-IAM-02 (MFA), FR-IAM-04/05 (RBAC) |
| Out of scope | TOTP MFA (next branch, DD-002), RBAC/permissions (Day 7), SSO, password reset via email (needs an email channel — tracked) |

## 1. Decisions

| # | Decision | Rationale |
|---|---|---|
| 1 | **Login is `tenantCode + email + password`** | Email is unique per tenant, not globally: a locum/practice manager can hold accounts at two unrelated practices under one email. Tenant code is explicit today; a practice subdomain supplies it invisibly later. No cross-tenant enumeration surface. |
| 2 | **This branch is auth + sessions only; MFA is the immediate next branch** | Two properly reviewable PRs; a mergeable auth baseline exists sooner. The user store implements the TOTP interfaces now so DD-002 is additive. |
| 3 | **Tenant provisioning moves behind platform-operator accounts** | Provisioning practices is a SaaS-operator function, never a practice function. A tenant-scoped identity with cross-tenant power would contradict the isolation model. This branch closes the anonymous `/admin/tenants` TODO. |
| 4 | **ASP.NET Core Identity as a library, not a framework** | Use `UserManager<T>` + `PasswordHasher` (PBKDF2 v3, raised iterations, versioned format), lockout bookkeeping, security stamps, and (next branch) TOTP providers — via a **custom `IUserStore` backed by `PlatformDbContext`**, so every identity write flows through the audit chain and tenant guards. Skip `IdentityDbContext` (assumes globally-unique users), Identity roles (cannot express per-location roles or module/action/data-scope permissions), `SignInManager`/`MapIdentityApi` (cookie/opinionated-token flows with no server-side session model). |
| 5 | **Server-side sessions + short-lived JWT access tokens** | FR-IAM-07 requires idle timeout, absolute timeout, concurrent-session policy and forced logout. Stateless JWTs alone cannot revoke. Design: `sessions` table is the source of truth; the JWT (≤10 min) carries `sid`; a per-request check validates the session — forced logout is immediate, not "when the token expires". |
| 6 | **Rotating refresh tokens with reuse detection** | Refresh token (256-bit random, stored only as SHA-256 hash) rotates on every refresh. Presenting a superseded token is treated as theft: the session is revoked and a security audit event is written. |
| 7 | **No external IdP for now** | Data residency, IP/handover and lock-in clauses in the RFP favour in-app identity. Token issuance is isolated behind one service so an OIDC server (e.g. OpenIddict) can replace it when SSO (NFR.04) is scheduled. |

## 2. Components

```
Api
 ├─ AuthEndpoints        /api/v1/auth/{login,refresh,logout,me}
 ├─ SessionValidationMiddleware   (after UseAuthentication)
 └─ Bootstrap command    create-platform-operator
Application
 ├─ Auth/AuthService     login/refresh/logout orchestration
 ├─ Auth/ISessionStore, ITokenService, IAuditWriter (ports)
 └─ Options: AuthOptions (validated on start)
Infrastructure
 ├─ Identity/UserStore   IUserStore+IUserPasswordStore+IUserLockoutStore+
 │                        IUserSecurityStampStore+IUserEmailStore
 │                        (+IUserTwoFactorStore/IUserAuthenticatorKeyStore wired in DD-002)
 ├─ Identity/OperatorStore  same pattern for PlatformOperator
 ├─ Auth/SessionStore, JwtTokenService, AuditWriter
Domain
 ├─ Identity/User        (+NormalizedEmail, SecurityStamp; existing lockout fields reused)
 ├─ Identity/PlatformOperator
 └─ Identity/Session
```

## 3. Data model changes

**users** (additions): `normalized_email` (indexed with `tenant_id`, replaces the raw-email unique index), `security_stamp`, `password_changed_at_utc`, `must_change_password` (bool). Existing `password_hash`, `failed_login_attempts` → Identity `AccessFailedCount`, `lockout_end_utc` map through the store.

**platform_operators** (new, platform schema-level like `tenants`): `id`, `email` (globally unique), `normalized_email`, `given_name`, `family_name`, `password_hash`, `security_stamp`, lockout fields, `must_change_password`, `status`. Not tenant-scoped; audited like everything else (platform bucket).

**sessions** (new): `id` (uuid, becomes the JWT `sid`), `subject_type` (`TenantUser` | `PlatformOperator`), `subject_id`, `tenant_id` (null for operators), `refresh_token_hash` (sha-256), `created_at_utc`, `last_activity_at_utc`, `absolute_expiry_utc`, `revoked_at_utc`, `revoked_reason` (`Logout` | `Rotation-reuse` | `SecurityStamp` | `Admin`), `ip`, `user_agent` (truncated 256). Indexes: PK, `refresh_token_hash` unique, `(subject_type, subject_id, revoked_at_utc)`.

## 4. Flows

### Login — `POST /api/v1/auth/login {tenantCode, email, password}`
1. Resolve active tenant by code. Unknown/suspended tenant → **uniform 401** (same body/timing as bad password).
2. Set `TenantContext` to the resolved tenant for this request scope — from here on, normal tenant-filtered queries apply (no `IgnoreQueryFilters` anywhere in the login path).
3. Find user by normalized email. If absent → verify password against a **dummy hash** (constant-time behaviour), return uniform 401.
4. `UserManager.IsLockedOutAsync` → locked → uniform 401 + `Lockout`-context audit (no lockout disclosure to the caller).
5. `CheckPasswordAsync`: failure → `AccessFailedAsync` (5th failure triggers 15-min lockout + `Lockout` audit) → uniform 401 + `LoginFailed` audit.
6. Success on a disabled/soft-deleted account → uniform 401.
7. Success: reset failure count; create session (fresh id — no fixation), issue access JWT (`sub`, `sid`, `tenant_id`, `scope: tenant`, 10 min) + refresh token (returned once, stored hashed); `Login` audit; response includes `mustChangePassword`.

Platform-operator login: same endpoint, no `tenantCode`, `scope: platform`; may not access tenant-scoped APIs (no `tenant_id` claim).

### Per-request session check (middleware, after `UseAuthentication`)
Load session by `sid` claim (indexed PK): revoked → 401; `last_activity + idle(30 min) < now` → expire + 401; `absolute_expiry (10 h) < now` → expire + 401. Touch `last_activity` at most once per 60 s (write throttling). Credential changes are enforced not by comparing security stamps per request but by revoking every session for the subject at the moment of change — same guarantee, one DB lookup per request instead of two.

### Refresh — `POST /api/v1/auth/refresh {refreshToken}`
Hash lookup → session must be live and inside idle/absolute windows → **rotate** (new refresh token, new hash) → new access JWT. A presented token that doesn't match the current hash but matches a session's history semantics (i.e. any non-current token) → revoke session, `SecurityAlert` audit, 401.

### Logout — `POST /api/v1/auth/logout`
Revoke session, `Logout` audit. Subsequent calls with a still-unexpired JWT fail at the session check (proves forced logout works).

## 5. Threat model (summary)

| Threat | Mitigation |
|---|---|
| Credential stuffing / brute force | Per-IP rate limit on `/auth/*` (10/min) + per-account lockout (5 → 15 min) + `LoginFailed`/`Lockout` audit trail |
| Account/tenant enumeration | Uniform 401 body and timing for every failure class; dummy-hash verification on unknown user |
| Token theft (access) | ≤10-min lifetime + per-request session validation |
| Token theft (refresh) | 256-bit entropy, stored hashed, rotation + reuse detection revokes the session |
| Session fixation | New session id issued at every login |
| Stolen-token use after password change | Security stamp in claims checked against store per request |
| Forced-logout gap | Server-side session is authoritative; revocation is immediate |
| Credential material in audit/logs | Password/secret fields already redacted by name in the audit pipeline; no PHI/credentials in logs |

## 6. Password & lockout policy (configurable via `AuthOptions`, validated at startup)

Aligned to ASVS L2 / NIST 800-63B: minimum length **12** (max 128), **no composition rules**, no truncation; PBKDF2-HMAC-SHA512 (Identity v3 format) at **210 000** iterations — OWASP's current figure for SHA512 (600k applies to SHA256) — with the versioned hash format enabling silent rehash-on-login at future upgrades; lockout **5 attempts / 15 minutes**; idle timeout **30 min**; absolute **10 h**; access token **10 min**. A breached-password check (offline top-100k list) is a tracked fast-follow.

## 7. Audit events (all through the existing hash chain)

`Login`, `LoginFailed`, `Lockout`, `Logout`, `SessionExpired` (idle/absolute, written on detection), `SecurityAlert` (refresh reuse), `PasswordChanged`. Plus the automatic entity-change audit rows the DbContext already writes for user/session mutations.

## 8. Test plan

New project `tests/PracticePlatform.IntegrationTests`: **Testcontainers (PostgreSQL 17) + WebApplicationFactory** — real database, real HTTP pipeline, real audit chain. This also becomes the platform's standing integration harness (a known gap until now).

Unit: password options mapping; JWT claims/lifetime; refresh hashing/entropy; uniform-response invariants of `AuthService`; session state machine (idle/absolute/revoked transitions); tenant-code validation.

Integration/API matrix:
1. Happy login → 200, tokens, `Login` audit row, session row
2. Wrong password → uniform 401, `AccessFailedCount` incremented, `LoginFailed` audit
3. 5th failure → lockout; **correct** password while locked → uniform 401
4. Lockout window elapses → login succeeds, counters reset
5. Unknown tenant code / suspended tenant / unknown email / disabled user / soft-deleted user → byte-identical 401 body
6. Same email in two tenants → each logs into its own tenant only (isolation)
7. Refresh rotates: old token invalid, new token works
8. Refresh **reuse** → session revoked, `SecurityAlert` audit, subsequent access-token use → 401
9. Idle timeout → API call 401 and refresh 401
10. Absolute timeout → 401 regardless of activity
11. Logout → still-valid JWT rejected by session check (forced logout proof)
12. Operator login → can create tenants; tenant user → 403 on `/admin/tenants`; anonymous → 401 (closes the TODO with a test)
13. Cross-tenant negative check with authenticated users (acceptance criterion A3)
14. Audit chain integrity verified after the full mixed scenario (recompute hashes)

CI: integration tests run in the existing workflow (GitHub Actions runners have Docker).

## 9. Delivery estimate & sequencing

~2–3 working days including the integration harness. Sequence: user-store + password policy → sessions + token service → endpoints + middleware → operator bootstrap + endpoint policies → test matrix → docs. Maps to Day 5 of the baseline plan; the store work pre-builds Day 8's MFA seam.

## 10. As-built notes

- **`POST /auth/change-password` was added to this branch** (not originally listed): the operator bootstrap flow (generated must-change password) is meaningless without it. While `pwd_change` is set, the session middleware gates everything except the auth surface; a successful change revokes **all** sessions including the current one.
- **Session entities are excluded from automatic entity audit.** The security trail is the explicit `Login` / `Logout` / `SessionExpired` / `SecurityAlert` / `Lockout` / `PasswordChanged` events — without them, the 60-second activity touch would put a noise floor under the audit store. Explicit events written through `IAuditWriter` join the same per-tenant hash chain as entity audit (the save pipeline chains un-hashed `AuditEvent` rows it finds in the change tracker).
- **Hash canonicalisation findings (caught by integration test #14):** the audit hash now truncates the attested timestamp to microseconds (PostgreSQL precision — .NET's 100ns ticks don't survive the round trip), and `payload_json` is stored as `text` rather than `jsonb`, because jsonb normalises key order and whitespace and would break recomputation over stored bytes. Query-side code casts to jsonb where needed.
- **Rate limits are configuration-driven** (`RateLimiting:GlobalPerMinute` = 300, `RateLimiting:AuthPerMinute` = 10) so the test harness — and later, per-environment tuning — doesn't require code changes.
- Lockout-window expiry is exercised in tests by direct DB manipulation of `lockout_end_utc` rather than a fake `TimeProvider` inside Identity; session idle/absolute windows use the injectable `IClock` with a test offset.
