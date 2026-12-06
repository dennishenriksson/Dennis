# Dennis — Project Status

> Keep this file accurate. It is the resume point for future development sessions.

Last updated: 2026-12-06

## Current state: implemented locally; first MonsterASP deploy uploaded, not yet running

The solution builds, all automated tests pass (10 unit, 23 integration, 5 Playwright E2E),
and `dotnet publish` produces a deployable artifact. Known gaps (not yet production-ready):
owner binding relies on `Portal:OwnerEmail` + `IsOwner` rather than a persisted immutable owner
ID; the mock chat provider can be enabled by configuration outside Development; live voice
duration/concurrency limits are not enforced; no real text-generation provider; English
localization is incomplete.

**Deployment (2026-12-06):** the Release build was uploaded via WebDeploy to
`dennis.runasp.net` (site114882). Startup fails with HTTP 500.30, as intended, because the
required production configuration is not set yet (confirmed via stdout log). The site has no
SQL database yet, and HTTPS on `dennis.runasp.net` did not respond at the time.

### Implemented

**Foundation**
- Modular monolith on .NET 10 LTS (`Dennis.Core` / `Infrastructure` / `Modules.FamilyAI` / `Web`)
- CI workflow (build + unit/integration tests + publish verification on windows-latest)
- Manual deploy workflow (`deploy.yml`, WebDeploy, workflow_dispatch only)
- Permanent Copilot instructions and complete documentation set under `docs/`

**Portal & design system**
- Custom Scandinavian design system (tokens/base/components CSS, no CSS frameworks)
- Light/dark/system themes with persistence; Swedish-first localization architecture (en prepared)
- Responsive shell + dashboard with per-user application cards, empty states
- PWA: manifest, generated icons, conservative service worker (static assets only)

**Authentication & administration**
- Invitation-only ASP.NET Core Identity; public registration has no endpoint at all
- Idempotent owner bootstrap (`Portal:OwnerEmail` + optional one-time bootstrap password)
- Single-use hashed invitations with application preselection and 72h expiry
- Password reset, lockout, per-IP auth rate limiting, TOTP 2FA + recovery codes
- Session revocation (self-service and admin), disabled accounts lose access within minutes
- Owner-only admin: users, invitations, app access, audit log, integration status page
- Dynamic `AppAccess:<key>` policies enforced server-side on pages and APIs
- Security headers + CSP; Data Protection keys persisted in DB (`dennis-portal` discriminator)

**Family AI**
- Personalities (owner-administered, consent requirements for real-person voices)
- Conversation modes: individual, family chat, discussion, random; live mode feature-flagged
- Strict per-user conversation isolation (query-level, integration-tested)
- Clearly labeled mock chat provider (dev/tests only); informative unavailable state otherwise
- Server-side ElevenLabs client — voices (v2), TTS with daily per-user cap, signed live-session
  URLs issued only after authorization; endpoints verified against official docs 2026-12-06
- Polished chat UI: avatars, AI badges, typing indicator, cancellation, TTS playback,
  mobile-first layout with safe-area handling

### Verified

- Full visual verification in a real browser (desktop 1280/1440, mobile 390; light + dark)
- Owner login, personality creation, conversation + mock reply, admin pages — all exercised live
- E2E (Chromium): desktop/mobile login, dashboard, theme persistence, mocked conversation flow,
  anonymous redirect

## External dependencies / remaining work for the owner

1. **Repository visibility**: `dennishenriksson/Dennis` is currently **PUBLIC**; the spec
   prefers private. Change under Settings → General → Danger Zone (not done without authorization). ⚠️
2. **MonsterASP** (site created, files uploaded): create the MSSQL database, set environment
   variables (Scripting → Environment variables), run the migration scripts, enable HTTPS,
   configure WebDeploy secrets + `PORTAL_PUBLIC_BASE_URL` variable (docs/DEPLOYMENT.md).
3. **SMTP**: configure `Email__*` to enable invitations/password reset emails in production.
4. **ElevenLabs**: set `ElevenLabs__ApiKey` + `ElevenLabs__Enabled=true`; optionally create
   private agents and enable `ElevenLabs__LiveConversationsEnabled` for live voice.
5. **Owner bootstrap in production**: set `Portal__OwnerBootstrapPassword` once, log in,
   remove it (or configure SMTP first and use the emailed setup link).

## Known limitations

- Text-chat AI replies currently come from the mock provider only; a real text-generation
  provider is a documented future seam behind `IChatProvider` (docs/FAMILY_AI.md).
- Live voice mode is implemented but unverified against a live ElevenLabs agent (requires a
  configured account); it stays feature-flagged off by default.
- UI string extraction to .resx is partial: the localization infrastructure is in place
  (sv-SE default, en-US registered) but most strings are Swedish inline.
- `MaxLiveSessionSeconds` / `MaxConcurrentSessionsPerUser` are configured but enforcement
  depends on the live-mode integration being verified.
- E2E tests require Playwright Chromium (`playwright.ps1 install chromium`); they are not run
  in CI by default.

## Resume hints for future sessions

- Dev run: `dotnet run --project src/Dennis.Web --launch-profile https` (LocalDB `Dennis.Dev`).
- Dev owner bootstrap: set `Portal:OwnerBootstrapPassword` via user-secrets or env var.
- Dev emails land in `src/Dennis.Web/App_Data/dev-emails/`.
- Tests: `dotnet test Dennis.slnx` (integration + E2E need LocalDB; E2E needs Chromium).
- Migrations: see docs/DEVELOPMENT.md (two DbContexts: `DennisDbContext`, `FamilyAiDbContext`).
