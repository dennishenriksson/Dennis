# Dennis — MonsterASP.NET Deployment Guide

Target: [MonsterASP.NET](https://www.monsterasp.net/) (Windows / IIS, SQL Server, no Docker,
no SSH, no admin rights). Official help: <https://help.monsterasp.net/>.

## 1. Create the website

1. In the MonsterASP control panel, create a new website.
2. Set the .NET version to **.NET 10 (ASP.NET Core)**. If .NET 10 is not yet listed, open a
   support ticket — do not downgrade the application.
3. Note the website's root path and the assigned `*.monsterasp.net` domain (or bind your own
   domain and enable the free TLS certificate).

## 2. Create the SQL Server database

1. Create a database in the panel (Databases → MSSQL).
2. Note server, database name, user and password.
3. Build the connection string, e.g.:

   ```
   Server=<db-server>;Database=<db-name>;User Id=<user>;Password=<password>;TrustServerCertificate=True;MultipleActiveResultSets=true
   ```

## 3. Configure environment variables

In the panel (Website → Environment variables), set:

| Variable | Value |
| --- | --- |
| `ASPNETCORE_ENVIRONMENT` | `Production` |
| `ConnectionStrings__DefaultConnection` | the connection string above |
| `Portal__OwnerEmail` | `dennis.henriksson@outlook.com` |
| `Portal__PublicBaseUrl` | `https://<your-domain>` |
| `Email__Enabled` | `true` once SMTP is configured |
| `Email__Host`, `Email__Port`, `Email__Username`, `Email__Password` | SMTP settings (MonsterASP SMTP or external provider) |
| `Email__FromAddress` | sender address |
| `Email__UseTls` | `true` |
| `ElevenLabs__Enabled` | `false` until a key is configured |
| `ElevenLabs__ApiKey` | ElevenLabs API key (when enabling) |
| `ElevenLabs__LiveConversationsEnabled` | `false` (enable only after verifying agents) |
| `DataProtection__KeyPath` | optional: a private folder path outside wwwroot; omit to store keys in the database (default, recommended) |

Optional one-time bootstrap (remove after first login!):

| Variable | Value |
| --- | --- |
| `Portal__OwnerBootstrapPassword` | a strong password for the owner's first login |

Production **fails fast** if the connection string, owner email or public base URL is missing.

## 4. Apply database migrations

Startup never migrates automatically in production. Generate idempotent scripts locally and run
them against the production database (panel SQL console, SSMS or `sqlcmd`):

```powershell
dotnet ef migrations script --idempotent --project src/Dennis.Infrastructure --startup-project src/Dennis.Web --context DennisDbContext -o artifacts/migrate-portal.sql
dotnet ef migrations script --idempotent --project src/Dennis.Modules.FamilyAI --startup-project src/Dennis.Web --context FamilyAiDbContext -o artifacts/migrate-familyai.sql
```

Review both scripts, then execute them (portal first). Repeat for every release that contains
new migrations. Never run destructive scripts without a fresh backup.

## 5. Deploy the application

### Option A — GitHub Actions (recommended)

The repository contains `.github/workflows/deploy.yml` (manual `workflow_dispatch` trigger).
Configure these **GitHub Secrets** first (MonsterASP → Website → Deployment → WebDeploy):

| Secret | Value |
| --- | --- |
| `MONSTERASP_WEBDEPLOY_SERVER` | WebDeploy server, e.g. `site8550.siteasp.net` |
| `MONSTERASP_WEBDEPLOY_SITENAME` | site name, e.g. `site8550` |
| `MONSTERASP_WEBDEPLOY_USERNAME` | WebDeploy username |
| `MONSTERASP_WEBDEPLOY_PASSWORD` | WebDeploy password |

Then run the **Deploy** workflow from the Actions tab. It builds, tests, publishes and deploys
via WebDeploy. Deployment stays manual until you choose to automate it.

### Option B — manual publish

```powershell
dotnet publish src/Dennis.Web -c Release -o publish
```

Upload the contents of `publish/` to the site's `wwwroot` via the panel's file manager / FTP /
WebDeploy. Never upload `appsettings.Development.json` secrets (there are none committed).

## 6. First-run verification checklist

1. `https://<domain>/health` returns `Healthy`.
2. The login page renders with the dennis. design.
3. Log in as the owner (bootstrap password or emailed setup link).
4. **Remove `Portal__OwnerBootstrapPassword`** and restart the site.
5. `/admin/integrations` shows database Connected; verify email + ElevenLabs status.
6. Invite a test user and complete the invitation from the email link.
7. Confirm HTTPS is enforced and the PWA installs on a phone.

## 7. Updating

1. Push changes; CI must be green.
2. Generate + run migration scripts if the release includes schema changes (step 4).
3. Run the Deploy workflow (or publish manually).
4. Verify `/health` and `/admin/integrations`.

## 8. Rollback

1. Re-run the Deploy workflow from the last good commit (`Run workflow` → select the tag/branch),
   or redeploy the previous `publish/` folder you archived.
2. Database: restore the backup taken before the migration (MonsterASP provides backup/restore
   in the panel). Only needed when a migration was applied.
3. Verify `/health`.

## Notes and constraints

- IIS in-process hosting; no background worker infrastructure is assumed.
- Data Protection keys persist in the database by default, so cookies survive deployments,
  recycles and restarts without extra configuration.
- Static assets are fingerprinted (`asp-append-version`), so no CDN/cache purging is required.
