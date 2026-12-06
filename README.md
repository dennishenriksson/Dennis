# dennis.

A private, invitation-only personal application portal built on **.NET 10** / **ASP.NET Core 10** Razor Pages, designed for deployment to **MonsterASP.NET**.

The portal provides a single authenticated entry point to multiple applications. The first application is **Family AI** — a private AI personality and voice conversation application powered by ElevenLabs.

## Highlights

- 🔐 Invitation-only: public registration is completely disabled
- 👤 Single portal owner with centralized user and application administration
- 🧩 Modular monolith — new applications plug in via a simple module contract
- 🎨 Custom Scandinavian design system with light/dark themes
- 🇸🇪 Swedish-first UI with localization architecture (English prepared)
- 📱 Responsive, installable as a PWA
- 🗣️ Family AI: AI personalities with voice via ElevenLabs (server-side keys only)

## Repository layout

```
Dennis.slnx
src/
  Dennis.Core/              Domain abstractions and module contracts
  Dennis.Infrastructure/    EF Core, Identity, email, ElevenLabs client
  Dennis.Modules.FamilyAI/  Family AI application module
  Dennis.Web/               Portal host (Razor Pages)
tests/
  Dennis.UnitTests/
  Dennis.IntegrationTests/
  Dennis.EndToEndTests/
docs/                       Architecture, development, deployment, security
.github/                    CI workflows and Copilot instructions
```

## Getting started

See [docs/DEVELOPMENT.md](docs/DEVELOPMENT.md) for prerequisites and local setup, and
[docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) for the big picture.

```powershell
dotnet build Dennis.slnx
dotnet test Dennis.slnx
dotnet run --project src/Dennis.Web
```

## Documentation

| Document | Purpose |
| --- | --- |
| [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) | Solution architecture and module system |
| [docs/DEVELOPMENT.md](docs/DEVELOPMENT.md) | Local development setup |
| [docs/DEPLOYMENT.md](docs/DEPLOYMENT.md) | MonsterASP.NET deployment guide |
| [docs/SECURITY.md](docs/SECURITY.md) | Security model and requirements |
| [docs/ADD_NEW_APPLICATION.md](docs/ADD_NEW_APPLICATION.md) | How to add a new application |
| [docs/FAMILY_AI.md](docs/FAMILY_AI.md) | Family AI application documentation |
| [docs/PROJECT_STATUS.md](docs/PROJECT_STATUS.md) | Current implementation status |

## License

Private project. All rights reserved.
