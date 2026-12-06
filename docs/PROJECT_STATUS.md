# Dennis — Project Status

> Keep this file accurate. It is the resume point for future development sessions.

Last updated: 2026-12-06

## Current state

**Milestone 1 (Foundation) — in progress**

- [x] Environment inspected (.NET SDK 10.0.300, SQL LocalDB available, gh authenticated)
- [x] Git initialized on `main`; remote `dennishenriksson/Dennis` exists and was empty
- [x] Solution scaffolded (`Dennis.slnx`, Core/Infrastructure/FamilyAI/Web + 3 test projects)
- [x] Copilot instructions, README, CI workflow, documentation skeleton
- [x] Baseline build succeeds

## Remaining milestones

2. Portal shell + design system + themes + localization + PWA
3. Identity, owner bootstrap, invitations, user administration, app permissions, security tests
4. Family AI module (personalities, conversation UI, mock provider)
5. ElevenLabs integration (server-side, feature-flagged)
6. Production readiness (deployment workflow + docs, final verification)

## External dependencies / blockers

- **Repository visibility**: `dennishenriksson/Dennis` is currently **PUBLIC**; the spec prefers private. Not changed — requires owner authorization. ⚠️
- **ElevenLabs API key**: not configured; integration will be feature-flagged and mocked until supplied.
- **SMTP credentials**: not configured; development uses a file-based email sink.
- **MonsterASP account/site**: deployment prepared but not executed.

## Known limitations

- None yet beyond the blockers above.
