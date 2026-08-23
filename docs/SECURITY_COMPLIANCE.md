# Security & Compliance Mapping

The binding framework for this product is Australian: the **Privacy Act 1988
and the Australian Privacy Principles** (esp. APP 11 — security of personal
information), state/territory health-records legislation, the My Health
Records Act for Track B connections, and ADHA/Services Australia conformance
requirements. HIPAA does not apply in Australia, but its technical-safeguard
categories are a useful cross-check — the table below maps both.

| Control area (HIPAA §164.312 equivalent) | APP / NFR anchor | Implementation (today) |
|---|---|---|
| Access control — unique user identification | APP 11 / FR-IAM-01,04 | Local accounts model with per-tenant unique email; deny-by-default authorization fallback policy; RBAC role set modelled (`PracticeRole`), permission enforcement lands Day 7 |
| Access control — automatic logoff | FR-IAM-07 | Session idle/absolute timeout arrives with the Day 5 auth module; JWT lifetime validation active now (30s clock skew) |
| Access control — encryption at rest | NFR-SEC-01 | Delegated to AWS RDS/S3 encryption (AES-256) in ap-southeast-2; local docker is synthetic-data-only |
| Audit controls | APP 11 / FR-IAM-11, NFR-AUD-01..06 | Hash-chained, append-only `audit.audit_events` written in-transaction for every write; DB trigger blocks UPDATE/DELETE; view auditing joins with patient screens |
| Integrity | NFR-AUD-03 | SHA-256 per-tenant hash chain; chain serialised via advisory locks; soft-delete-only for clinical records |
| Person/entity authentication | FR-IAM-01/02 | JWT validation scaffolded (issuer/audience/lifetime/signature); password + TOTP MFA module is Day 5–8 scope |
| Transmission security | NFR-SEC-01 | HSTS + HTTPS redirection outside Development; TLS 1.2+ terminated at the load balancer in AWS |
| Data residency | NFR-PRIV-01 (APP 8 cross-border) | All environments pinned to ap-southeast-2; subprocessor disclosure handled at contract level |
| Minimum necessary / no PHI leakage | NFR-OPS-01, NFR-SEC-12 | No-PHI-in-logs policy; EF sensitive-data logging off; `Cache-Control: no-store`; generic 500s; credential fields redacted in audit payloads |
| Secrets management | NFR-SEC-02 | No secrets in source; prod fails fast if `Jwt:SigningKey` isn't provided from the environment/secret store; dev keys are ephemeral per boot |
| Test data | NFR-SEC-11 | Synthetic Australian data only outside production — no exceptions |
| Vulnerability management | NFR-SEC-05, NFR-SEC-08 | Analyzers as errors + `dotnet list package --vulnerable` gate in CI; penetration testing scheduled for the go-live stage |

## Operational rules for contributors

1. Never log names, Medicare/IHI/DVA numbers, addresses or clinical content.
   Log ids and correlation ids.
2. Never add a query that bypasses the tenant filter without an explicit,
   reviewed `IgnoreQueryFilters()` and a platform-level justification comment.
3. Never call `SaveChanges` synchronously (it throws by design).
4. Any new sensitive field (credential, token, secret) must be added to the
   audit redaction list in `PlatformDbContext`.
5. Real patient data must never be imported into any non-production
   environment, including for "quick tests".
