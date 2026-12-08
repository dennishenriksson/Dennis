# Dennis — Project Status

> Keep this file accurate. It is the resume point for future development sessions.

Last updated: 2026-12-08

## Current state: deployed and running on MonsterASP (`https://dennis.runasp.net`)

The solution builds, all automated tests pass (22 unit, 26 integration, 5 Playwright E2E),
and `dotnet publish` produces a deployable artifact. Known gaps (not yet production-ready):
owner binding relies on `Portal:OwnerEmail` + `IsOwner` rather than a persisted immutable owner
ID; per-user live session concurrency is not enforced in the app (managed agents carry
ElevenLabs-side duration/concurrency/daily limits); real AI providers (OpenAI chat, managed
ElevenLabs agents) are unit-tested against fakes but not yet verified against live accounts;
English localization is incomplete.

**Deployment (2026-12-06):** deployed via WebDeploy to `dennis.runasp.net` (site114882) with
environment variables set in the MonsterASP panel and database migrations applied from the
idempotent scripts. `/health` returns 200 over HTTPS. Releases containing new migrations
(e.g. `AddManagedElevenLabsAgent`, `AddUserAvatars`) require running the regenerated scripts
**before** deploying. Pending for the next deploy: `migrate-familyai.sql`, `migrate-portal.sql`,
then the local-only `artifacts/seed-avatar-dennis.sql` (owner's profile picture).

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
- Profile pictures (`portal.UserAvatars`): self-service on the profile page and by the owner in
  user admin; uploads are decoded with SkiaSharp, EXIF-orientated, center-cropped to 512×512 and
  re-encoded as WebP (metadata stripped). Served from `/account/avatar/{userId}` to the user
  and the owner only; the topbar uses a `dennis:avatar` version claim for cache busting.
  Personal photos are never committed (public repo) — keep originals in `artifacts/avatars/`.
- Dynamic `AppAccess:<key>` policies enforced server-side on pages and APIs
- Security headers + CSP; Data Protection keys persisted in DB (`dennis-portal` discriminator)

**Family AI**
- Personalities (owner-administered, consent requirements for real-person voices)
- Conversation modes: individual, family chat, discussion, random; live mode feature-flagged
- Strict per-user conversation isolation (query-level, integration-tested)
- Real text chat via an OpenAI-compatible provider (`FamilyAI:Chat:*`), preferred when configured
- Shared personality system prompt (`PersonalityPromptBuilder`) for chat and live agents
- App-managed private ElevenLabs agents: created/updated on personality save (prompt, voice,
  language, LLM, max duration, signed-URL auth, call limits, no voice recording)
- Clearly labeled mock chat provider (Development/tests only, never in Production);
  informative unavailable state otherwise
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
2. **MonsterASP** (running): configure WebDeploy secrets + `PORTAL_PUBLIC_BASE_URL` variable
   for the GitHub deploy workflow (docs/DEPLOYMENT.md).
3. **SMTP**: configure `Email__*` to enable invitations/password reset emails in production.
4. **AI providers**: set `FamilyAI__Chat__ApiKey` for text chat; set `ElevenLabs__ApiKey` +
   `ElevenLabs__Enabled=true`, create voices in ElevenLabs, save personalities with a voice so
   the app creates their agents, then enable `ElevenLabs__LiveConversationsEnabled`.
5. **Owner bootstrap in production**: set `Portal__OwnerBootstrapPassword` once, log in,
   remove it (or configure SMTP first and use the emailed setup link).

## Known limitations

- OpenAI chat and managed ElevenLabs agents are verified only against fake HTTP handlers; the
  first live use should be checked (model names are configurable if an account lacks access).
  ElevenLabs agents have no built-in web search, so answers rely on the LLM's own knowledge.
- Deleting a personality does not delete its managed agent in ElevenLabs.
- Live voice mode is implemented but unverified against a live ElevenLabs agent (requires a
  configured account); it stays feature-flagged off by default.
- UI string extraction to .resx is partial: the localization infrastructure is in place
  (sv-SE default, en-US registered) but most strings are Swedish inline.
- `MaxConcurrentSessionsPerUser` is configured but not enforced in the app; managed agents get
  `MaxLiveSessionSeconds` as their ElevenLabs max duration.
- E2E tests require Playwright Chromium (`playwright.ps1 install chromium`); they are not run
  in CI by default.

## Resume hints for future sessions

- Dev run: `dotnet run --project src/Dennis.Web --launch-profile https` (LocalDB `Dennis.Dev`).
- Dev owner bootstrap: set `Portal:OwnerBootstrapPassword` via user-secrets or env var.
- Dev emails land in `src/Dennis.Web/App_Data/dev-emails/`.
- Tests: `dotnet test Dennis.slnx` (integration + E2E need LocalDB; E2E needs Chromium).
- Migrations: see docs/DEVELOPMENT.md (two DbContexts: `DennisDbContext`, `FamilyAiDbContext`).
