# Changelog

All notable changes to Dennis are documented here.
The format follows [Keep a Changelog](https://keepachangelog.com/) and the project uses Conventional Commits.

## [Unreleased]

### Added

- Initial solution structure: modular monolith with `Dennis.Core`, `Dennis.Infrastructure`, `Dennis.Modules.FamilyAI`, `Dennis.Web` and three test projects.
- Permanent GitHub Copilot instructions (`.github/copilot-instructions.md`).
- CI workflow (restore, build, test, publish verification) and manual MonsterASP deploy workflow.
- Project documentation set under `docs/` (architecture, development, security, deployment, module guide, Family AI, status).
- Custom Scandinavian design system with light/dark themes, responsive portal shell and dashboard.
- PWA support: manifest, icons, conservative service worker.
- Swedish-first localization architecture (English prepared).
- Invitation-only authentication on ASP.NET Core Identity: owner bootstrap, single-use invitations, password reset, lockout, rate limiting, TOTP 2FA with recovery codes, session revocation.
- Owner administration: user management, application access assignment, security audit log, integration status page.
- Per-application server-side authorization via dynamic `AppAccess:<key>` policies.
- Family AI module: personalities, four conversation modes (+ feature-flagged live voice), mock chat provider for development, strict per-user conversation isolation, server-side ElevenLabs integration (voice catalog, TTS with usage caps, signed live-session URLs).
- Test suites: 10 unit tests, 23 integration tests (WebApplicationFactory + SQL LocalDB), 5 Playwright end-to-end tests.
