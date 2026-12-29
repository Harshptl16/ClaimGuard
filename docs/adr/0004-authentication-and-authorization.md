# ADR 0004: Authentication and authorization

**Status:** Accepted · 2026-12-21

## Context
Sprint 2 adds sign-in and access control. Claims hold personal data, and the two most common API breaches (OWASP API1, broken object-level authorization, and API2, broken authentication) both happen here. The design has to be simple enough to test exhaustively.

## Decisions

### Authentication (OWASP API2)
1. **Short-lived JWT access tokens, signed with HMAC-SHA256.** 15-minute lifetime and a 30-second clock skew (the default is 5 minutes). There are no refresh tokens yet: users sign in again, which keeps the attack surface small for an MVP.
2. **Only HS256 is accepted** (`ValidAlgorithms`). This blocks `alg: none` tokens and algorithm-confusion attacks. Issuer, audience, lifetime, expiry and signature are all validated.
3. **The signing key is at least 256 bits and never in source code.** It comes from user-secrets locally, `.env` for docker compose, and Key Vault in Azure (Sprint 3). The app refuses to start with a missing, non-Base64 or short key.
4. **Tokens carry identifiers only:** `sub` (user ID), `role`, `policyholder_id` and `jti`. No email or name, because tokens end up in logs, proxies and browser storage.
5. **Error details stay hidden.** `IncludeErrorDetails = false`, so a rejected token gets a bare `WWW-Authenticate: Bearer`, not a reason an attacker could use.
6. **Passwords are hashed with ASP.NET Core's `PasswordHasher`** (PBKDF2-HMAC-SHA512 with a per-user salt). Hashes are upgraded automatically if the algorithm changes. Passwords are capped at 256 characters so one request can't burn excessive CPU.
7. **Lockout:** 5 consecutive failures lock an account for 15 minutes. Every attempt is audited (`LoginFailed`, `AccountLocked`, `LoginRejectedLocked`, `LoginSucceeded`).
8. **No user enumeration.** Unknown emails, wrong passwords and locked accounts all return the same 401 and message. Unknown emails are still checked against a dummy hash, so response timing doesn't reveal which emails exist.
9. **Sign-in has its own rate limit** (10 per minute per IP), on top of the global per-user limit.

A custom `UserAccount` table was chosen over ASP.NET Core Identity's full schema. Identity brings about seven tables and many features (2FA, external logins) that this API doesn't use. The security-critical part, password hashing, is still Identity's `PasswordHasher`.

### Authorization (OWASP API1, API5, API9)
1. **Deny by default.** A fallback policy requires an authenticated user on every endpoint. Only sign-in, health and API info opt out with `[AllowAnonymous]`.
2. **Every controller action names an explicit role policy** (`Customer`, `Adjuster`, `CustomerOrAdjuster`, `Admin`). Wrong role → 403.
3. **Ownership is enforced in one place.** The `Ownership.VisibleTo()` query filters apply in every service query that loads a policy or claim: adjusters see everything, customers see only their own policyholder's data, and anyone else sees nothing.
4. **Someone else's data returns 404, never 403.** A 403 would confirm that the ID exists.
5. **Tests guard the inventory.** One test fails if any endpoint outside the allowlist accepts anonymous callers. Another fails if a controller action lacks an explicit role policy.

## Consequences
- A stolen token is useful for at most 15 minutes, but there's no way to revoke one sooner. Refresh tokens with revocation, or Entra ID sign-in (a stretch goal), would address that.
- A symmetric key means the API both issues and validates tokens. If another service ever needs to validate them, switch to an asymmetric key (RS256/ES256) or Entra ID.
- Locking accounts after 5 failures lets an attacker lock out a known user on purpose. The per-IP sign-in limit slows this down; a production system would add CAPTCHA or risk-based checks.
