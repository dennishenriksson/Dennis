# Dennis — Development Guide

## Prerequisites

- **.NET SDK 10.0.3xx** (pinned via `global.json`)
- **SQL Server LocalDB** (ships with Visual Studio; verify with `sqllocaldb info`)
- Git
- Optional: Playwright browsers for E2E tests (`pwsh tests/Dennis.EndToEndTests/bin/Debug/net10.0/playwright.ps1 install chromium` after building)

## First run

```powershell
# 1. Build
dotnet build Dennis.slnx

# 2. Create/update the development database (LocalDB)
dotnet ef database update --project src/Dennis.Infrastructure --startup-project src/Dennis.Web

# 3. Configure the owner bootstrap (choose a strong password; stored only in user-secrets)
dotnet user-secrets --project src/Dennis.Web set "Portal:OwnerEmail" "dennis.henriksson@outlook.com"
dotnet user-secrets --project src/Dennis.Web set "Portal:OwnerBootstrapPassword" "<your strong password>"

# 4. Run
dotnet run --project src/Dennis.Web
```

The development database is `(localdb)\MSSQLLocalDB`, database name `Dennis.Dev`
(see `appsettings.Development.json`).

### Owner bootstrap

On startup the app ensures the owner account exists:

- If `Portal:OwnerBootstrapPassword` is configured **and** the owner has no password yet,
  the account is created/completed with that password and a confirmed email. Remove the
  secret after first login.
- Without a bootstrap password the owner account is created in pending state and an
  invitation email is sent (in development: written to `App_Data/dev-emails`).

### Development email

In the Development environment emails are written as `.html` files to
`src/Dennis.Web/App_Data/dev-emails/` instead of being sent. The development sink refuses
to run outside Development. Configure real SMTP via `Email:*` settings for production.

### ElevenLabs (optional in development)

The portal works without ElevenLabs. To enable it locally:

```powershell
dotnet user-secrets --project src/Dennis.Web set "ElevenLabs:ApiKey" "<key>"
dotnet user-secrets --project src/Dennis.Web set "ElevenLabs:Enabled" "true"
```

Never put the API key in appsettings files.

## Tests

```powershell
dotnet test tests/Dennis.UnitTests
dotnet test tests/Dennis.IntegrationTests   # requires LocalDB
dotnet test tests/Dennis.EndToEndTests      # requires Playwright browsers; skipped otherwise
```

Integration tests create a disposable LocalDB database per run and drop it afterwards.

## EF Core migrations

```powershell
dotnet ef migrations add <Name> --project src/Dennis.Infrastructure --startup-project src/Dennis.Web
dotnet ef database update --project src/Dennis.Infrastructure --startup-project src/Dennis.Web

# Generate idempotent script for production deployment:
dotnet ef migrations script --idempotent --project src/Dennis.Infrastructure --startup-project src/Dennis.Web -o artifacts/migrate.sql
```

## Coding conventions

- See `.github/copilot-instructions.md` — it is the authoritative convention document.
- Swedish UI strings via `IStringLocalizer<SharedResource>`; English translations in `.en.resx`.
- Conventional Commits.
