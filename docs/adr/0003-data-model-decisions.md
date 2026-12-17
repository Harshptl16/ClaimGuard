# ADR 0003: Data model and persistence decisions

**Status:** Accepted · 2026-12-17

## Context
Sprint 1 adds PostgreSQL persistence for policyholders, policies, claims, notes and an audit log. Several choices affect security, not just design.

## Decisions

1. **UUIDv7 primary keys (`Guid.CreateVersion7()`).** IDs can't be enumerated by counting up from 1, which makes ID-guessing attacks (OWASP API1) harder. Version 7 UUIDs are time-ordered, so B-tree indexes stay compact, unlike random v4 UUIDs. Unguessable IDs are defence in depth only: Sprint 2's ownership checks are the real control.

2. **Explicit request and response DTOs, mapped by hand.** Entities are never bound from or serialized to HTTP. A request can't set `Status`, `Id` or `ClaimNumber` (OWASP API3), and responses can't leak the concurrency token or policyholder data. No mapping library, so every exposed field is a visible, reviewed line of code.

3. **Enums stored as strings.** `Status` and `Type` columns hold `"InReview"`, not `1`. The database stays readable, and reordering the enum can't silently corrupt data.

4. **Status changes go through a state machine** (`ClaimStatusMachine`). Submitted → InReview → Approved/Denied, with Approved and Denied final. Illegal transitions return 409.

5. **Optimistic concurrency on claims** using PostgreSQL's `xmin` system column. If two adjusters change the same claim at once, the second gets 409 instead of silently overwriting the first decision.

6. **Audit log holds identifiers and actions only.** Descriptions and note text never go into it, so the log can be retained and shared for investigations without exposing personal data.

7. **Migrations run automatically only in Development and Testing.** In production, applying migrations will be a separate, reviewed pipeline step (Sprint 3), so the running app doesn't need rights to change the schema (least privilege).

8. **Check constraints in the database** (`AmountClaimed > 0`, `EndDate >= StartDate`) back up API validation, so even a bug or a direct SQL write can't store an impossible claim.

## Consequences
- Every entity change needs a migration. `MigrationTests` fails the build if one is missing.
- Integration tests need Docker (Testcontainers), which GitHub's Ubuntu runners provide.
