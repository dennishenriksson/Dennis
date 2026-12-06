# Dennis — Copilot Instructions

## Product vision

Dennis is a private, invitation-only personal application portal.
It provides one authenticated entry point to multiple applications. The first application is
**Family AI** (AI personality and voice conversations powered by ElevenLabs). The platform must
remain easy to extend with new, unrelated applications for many years.

Branding: lowercase wordmark **dennis.** — modern, minimalist, premium, Scandinavian, calm.

## Architecture

Pragmatic **Modular Monolith** on **.NET 10 LTS** / **ASP.NET Core 10** Razor Pages:

- `src/Dennis.Core` — domain abstractions, module contracts (`IDennisModule`), entities, options. No EF/web dependencies.
- `src/Dennis.Infrastructure` — EF Core 10 + SQL Server (`DennisDbContext`), ASP.NET Core Identity stores, email services, ElevenLabs client, Data Protection persistence.
- `src/Dennis.Modules.FamilyAI` — Razor Class Library owning all Family AI UI, services and domain logic. Registers itself through the module contract.
- `src/Dennis.Web` — the portal host: layout, design system, auth UI, admin, dashboard, module composition, `Program.cs`.
- `tests/Dennis.UnitTests`, `tests/Dennis.IntegrationTests` (WebApplicationFactory + SQL LocalDB), `tests/Dennis.EndToEndTests` (Playwright).

Rules:

- No circular dependencies. Modules depend on Core, never on Web. Web composes everything.
- New applications are added as new `Dennis.Modules.*` projects implementing `IDennisModule` and registered in `Program.cs` — see `docs/ADD_NEW_APPLICATION.md`. Avoid portal changes beyond the single registration line.
- No runtime plugin loading. No microservices, Docker-dependent hosting, Redis or separate frontend SPA.
- Target hosting is **MonsterASP.NET** (IIS, Windows). The app must work as a conventional `dotnet publish` artifact.

## Technology and conventions

- C# with nullable reference types enabled; async APIs with `CancellationToken`s for I/O.
- EF Core migrations only (never `EnsureCreated` in production). SQL Server everywhere, LocalDB for development. Schemas: `identity`, `portal`, `familyai`.
- Razor Pages (+ Areas). JavaScript as vanilla ES modules under `wwwroot/js`. Modern hand-written CSS with design tokens under `wwwroot/css` — no Bootstrap/Tailwind.
- English for code, identifiers, commit messages and docs. **Swedish is the default UI language**; localization via `IStringLocalizer` (resx: sv default, en provided). Persist timestamps in UTC; display in the user's locale (default Europe/Stockholm).
- Conventional Commits (`feat(portal): …`, `fix(security): …`, `docs(deployment): …`).

## Security requirements (non-negotiable)

- ASP.NET Core Identity; never custom password hashing or auth protocols.
- Fallback authorization policy requires authentication; anonymous access only for login, password recovery, invitation acceptance, email confirmation and non-sensitive static assets.
- **Public registration is disabled entirely** (no endpoint, not merely hidden).
- Exactly one portal owner, bound server-side to the configured `Portal:OwnerEmail` and bootstrapped user ID. Ownership can never be gained via the UI or client data.
- Application access is enforced server-side per application (`AppAccess:<appKey>` policies). Hiding a card is not authorization.
- Secrets live only in user-secrets / environment variables / GitHub Secrets. Never commit API keys, connection strings with credentials, tokens or publish profiles. The ElevenLabs API key is strictly server-side.
- Cross-user data isolation enforced in queries (conversations are owned by users).
- Anti-forgery, account lockout, rate limiting of auth endpoints, security stamp validation, TOTP 2FA support, no account enumeration, no open redirects.
- Data Protection keys persisted outside wwwroot (configurable `DataProtection:KeyPath`), stable application discriminator `dennis-portal`.
- Audit log security-relevant events without sensitive payloads. Never log secrets, tokens or conversation content.

## UI/UX principles

- Distinctive premium Scandinavian design; never default Bootstrap/Identity UI.
- Design tokens in `wwwroot/css/tokens.css`; light + dark themes (`data-theme` attribute, system detection, persisted preference).
- Mobile-first responsive (test ~390 / 768 / 1024 / 1440 px), safe-area handling, no horizontal scroll, WCAG 2.2 AA, reduced motion respected.
- PWA: manifest + conservative service worker that never caches authenticated HTML or private API responses.

## Testing requirements

- xUnit. Security behavior must have integration tests against real endpoints (anonymous rejection, registration disabled, admin restricted to owner, app access enforced, cross-user isolation, credential endpoints protected).
- No paid external API calls in tests; ElevenLabs is always mocked in tests and development (clearly labeled).
- Run `dotnet build Dennis.slnx` and `dotnet test Dennis.slnx` before committing.

## Deployment constraints

- MonsterASP.NET: IIS in-process hosting, environment variables for configuration (`ConnectionStrings__DefaultConnection`, `Portal__OwnerEmail`, `Portal__PublicBaseUrl`, `Email__*`, `ElevenLabs__*`, `DataProtection__KeyPath`).
- Production fails fast when essential security configuration is missing; optional integrations (ElevenLabs, SMTP) degrade gracefully.
- CI builds and tests on GitHub Actions; production deployment is a separate manually triggered workflow, never automatic until the owner enables it.

## Autonomous implementation expectations

- Actually implement, build, test and commit — do not stop at plans or examples.
- Keep `docs/PROJECT_STATUS.md` accurate so any future session can resume without context loss.
- Never fabricate test results or integration status. Document blockers and continue with unrelated work.
- Push coherent milestones to `https://github.com/dennishenriksson/Dennis.git` (branch `main`); never force-push or rewrite shared history.
