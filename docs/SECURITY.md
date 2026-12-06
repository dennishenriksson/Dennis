# Dennis — Security Model

## Threat model summary

Dennis is a private family portal exposed on the public internet (MonsterASP.NET). The primary
risks are account compromise, unauthorized access to private conversations, abuse of the paid
ElevenLabs integration, and leakage of secrets. There is no anonymous functionality beyond
authentication flows.

## Authentication

- **ASP.NET Core Identity** with EF Core stores (SQL Server, `identity` schema). No custom
  password hashing or protocols.
- **Public registration is completely disabled** — no registration endpoint exists. Accounts
  are created only through owner invitations or the owner bootstrap.
- Email + password sign-in with confirmed email required.
- **Account lockout**: 5 failed attempts → 15 minutes.
- **Rate limiting** (`auth` policy, per-IP fixed window, configurable via
  `RateLimits:AuthPermitLimit`) on login, forgot/reset password, invitation acceptance and
  user invitation endpoints.
- **TOTP two-factor authentication** with one-time recovery codes (user-enabled in the profile).
- **Persistent login** ("Kom ihåg mig", default on): sliding expiration, configurable
  `Portal:PersistentLoginDays` (default 90). Cookie: `HttpOnly`, `SameSite=Lax`, secure in
  production (HTTPS + HSTS enforced).
- **Security stamp validation every 5 minutes**: disabling a user, resetting a password,
  revoking sessions or changing security data invalidates existing cookies quickly, so a
  revoked account never retains access just because a persistent cookie exists.
- Generic error messages and identical forgot-password responses prevent **account enumeration**.
- `LocalRedirect`/`Url.IsLocalUrl` guards against **open redirects**.

## The portal owner

- Exactly one owner, configured via `Portal:OwnerEmail` and bootstrapped idempotently at startup:
  the `IsOwner` flag is forced onto the configured account and stripped from any other account.
- The owner policy requires **both** the server-issued `dennis:owner` claim **and** a claims
  email matching the configured owner email. Ownership can never be obtained by editing a
  request, changing one's email or manipulating client data.
- The owner cannot be disabled or deleted through the UI (server-side guards).
- Bootstrap never creates default passwords and never logs secrets. Options:
  1. `Portal:OwnerBootstrapPassword` (user-secrets/env var, applied only when the account has
     no password, removed afterwards), or
  2. a password-setup link emailed to the owner address.

## Authorization

- **Fallback policy**: every endpoint requires authentication unless explicitly `AllowAnonymous`
  (login, forgot/reset password, invitation acceptance, lockout/denied pages, `/health`,
  static assets).
- **Per-application policies** `AppAccess:<key>` are evaluated against the database on every
  check (`ApplicationAccessService`): the user must be active, the application enabled, and the
  user either the owner or explicitly assigned. These policies protect Razor Pages *and* all
  module API endpoints — hiding a card in the UI is never the security boundary.
- Family AI personality administration additionally requires the owner policy.

## Data isolation

- Conversations carry the owning `UserId`; **every query filters on it**
  (`ConversationService`). Cross-user reads, writes and deletes return 404/400 and are covered
  by integration tests.
- TTS audio can only be generated for messages inside the caller's own conversations, with
  voice ids resolved exclusively from the server-side personality record (no client-supplied
  voice or agent identifiers — prevents IDOR).

## CSRF, headers and CSP

- Anti-forgery tokens on all forms; JSON APIs validate the `X-CSRF-TOKEN` header through an
  endpoint filter.
- `SecurityHeadersMiddleware` sets: `X-Content-Type-Options: nosniff`, `X-Frame-Options: DENY`,
  `Referrer-Policy`, a restrictive `Permissions-Policy` (microphone self-only) and a CSP with
  `default-src 'self'`, `object-src 'none'`, `frame-ancestors 'none'`, `form-action 'self'`.
  ElevenLabs websocket/CDN sources are added **only** when live conversations are enabled.
- EF Core parameterizes all SQL (no raw SQL in the codebase); Razor encodes output (XSS).

## Secrets

- No secrets in the repository. Local development uses **user-secrets**; production uses
  MonsterASP environment variables; CI/CD uses GitHub Secrets.
- The ElevenLabs API key exists only server-side (typed `HttpClient` header). Browsers receive
  only short-lived signed conversation URLs, issued after portal + application authorization.
- SMTP credentials are server-side only. The development file email sink refuses to run outside
  the Development environment.
- Logs never contain tokens, passwords, email bodies or conversation content.

## Data Protection keys

- Persisted via EF Core (`portal.DataProtectionKeys`) by default, or to a private directory via
  `DataProtection:KeyPath` (never under `wwwroot`). Application discriminator: `dennis-portal`.
  This keeps auth cookies and tokens valid across restarts, recycles and deployments.
- **Backup note**: the key ring lives in the database — the regular database backup covers it.

## Audit log

`portal.AuditEvents` records security-relevant actions (logins, lockouts, password changes,
2FA changes, invitations, access grants/revocations, session revocations, conversation
deletions, live session issuance) with user ids only — never message content or secrets.
Owners can review the latest events at `/admin/audit`.

## Production fail-safe

Production refuses to start without `ConnectionStrings:DefaultConnection`, `Portal:OwnerEmail`
and `Portal:PublicBaseUrl`. Optional integrations (ElevenLabs, SMTP) degrade gracefully with
clear owner-facing status at `/admin/integrations`.
