# Dennis — Architecture

## Overview

Dennis is a pragmatic **Modular Monolith**: a single deployable ASP.NET Core 10 application in which
the portal (authentication, administration, navigation, design system) is cleanly separated from
individual applications ("modules") such as Family AI.

```
┌─────────────────────────────────────────────────────┐
│                     Dennis.Web                      │
│  Portal host: layout, auth UI, dashboard, admin,    │
│  module composition (Program.cs)                    │
├──────────────────────────────┬──────────────────────┤
│   Dennis.Modules.FamilyAI    │   (future modules)   │
│   Razor Class Library        │                      │
├──────────────────────────────┴──────────────────────┤
│                Dennis.Infrastructure                │
│  EF Core (SQL Server), Identity stores, email,      │
│  ElevenLabs client, Data Protection persistence     │
├─────────────────────────────────────────────────────┤
│                    Dennis.Core                      │
│  Entities, module contract, options, abstractions   │
└─────────────────────────────────────────────────────┘
```

Dependency direction is strictly downwards. Modules never reference `Dennis.Web`, and
`Dennis.Core` references nothing else in the solution.

## Projects

| Project | Responsibility |
| --- | --- |
| `Dennis.Core` | Domain entities, enums, the `IDennisModule` contract, option classes, service abstractions (`IEmailSender`, `IChatProvider`, …). |
| `Dennis.Infrastructure` | `DennisDbContext` (EF Core 10, SQL Server), migrations, Identity integration, SMTP + development email delivery, ElevenLabs HTTP client, audit logging. |
| `Dennis.Modules.FamilyAI` | All Family AI pages (Razor Class Library area `FamilyAI`), personality management, conversation orchestration, mock chat provider. |
| `Dennis.Web` | Portal host. Composes all modules, owns the design system, auth pages, dashboard, user administration and PWA assets. |

## Module system

A Dennis application implements `IDennisModule` (in `Dennis.Core`):

- **Metadata** — stable key, display name, description, icon, route, display order.
- **ConfigureServices** — registers the module's own services.
- Application catalog metadata is synchronized into the `portal.Applications` table at startup
  so the owner can enable/disable applications and assign per-user access.

Modules are registered explicitly in `Program.cs` (`AddDennisModule<FamilyAiModule>()`).
There is deliberately **no runtime plugin loading**.

Authorization: each application gets a policy `AppAccess:<key>` enforced on its pages and APIs.
The portal owner always has access; other users need an explicit assignment
(`portal.UserApplications`).

See [ADD_NEW_APPLICATION.md](ADD_NEW_APPLICATION.md) for the step-by-step guide.

## Data architecture

Single SQL Server database, separated by schema:

- `identity` — ASP.NET Core Identity tables (users, roles, claims, tokens).
- `portal` — application catalog, user-application assignments, invitations, audit events, data-protection keys.
- `familyai` — personalities, conversations, messages.

All timestamps are persisted as UTC. EF Core migrations are the only schema management mechanism.

## Request pipeline (Dennis.Web)

1. Forwarded headers (IIS) → HTTPS redirection / HSTS (production)
2. Security headers middleware (CSP, X-Content-Type-Options, Referrer-Policy, frame denial)
3. Static files
4. Routing → Rate limiter (auth + sensitive endpoints)
5. Request localization (sv default, en supported)
6. Authentication → Authorization (fallback policy: authenticated)
7. Razor Pages + module endpoints

## Key design decisions

| Decision | Rationale |
| --- | --- |
| Razor Pages instead of SPA | Simplicity, longevity, excellent fit for a server-rendered portal; no separate frontend build. |
| Razor Class Library per module | Real project boundary without microservice overhead; modules ship their own UI. |
| Explicit module registration | Predictable, debuggable, secure; avoids fragile assembly scanning or plugin loading. |
| Single DbContext with schemas | One database on MonsterASP; schemas keep ownership boundaries visible. |
| Policy-per-application | Server-side enforcement that cannot be bypassed by hiding/showing UI. |
| ElevenLabs behind server-side client + short-lived session tokens | API key never reaches the browser. |
