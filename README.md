# Matrimony API

ASP.NET Core (.NET 10) modular monolith with PostgreSQL. This is the `rewrite/v2` production rewrite; the previous prototype lives on `main` until cut-over.

## Layout

| Project | Role |
|---|---|
| `src/Matrimony.Domain` | Entities and business rules, no dependencies |
| `src/Matrimony.Application` | Use-case services, DTOs, abstractions (`IFileStorage`, ...) |
| `src/Matrimony.Infrastructure` | EF Core / Npgsql, storage (local disk or Azure Blob), email/SMS/OTP providers |
| `src/Matrimony.Api` | HTTP layer: controllers, auth, rate limiting, OpenAPI |
| `tests/*` | xUnit unit tests and integration tests |

## Run locally

```powershell
docker compose up -d                       # PostgreSQL + Mailpit (mail UI on http://localhost:8025)
dotnet run --project src/Matrimony.Api     # http://localhost:5113, OpenAPI at /openapi/v1.json
dotnet test
```

## Configuration

Settings come from `appsettings*.json`, environment variables (`Section__Key`), user-secrets and, in Azure, Key Vault. Never commit secrets.

| Key | Purpose |
|---|---|
| `ConnectionStrings:Default` | PostgreSQL connection string |
| `Cors:AllowedOrigins` | Explicit list of web origins |
| `Storage:Provider` | `Local` (development) or `AzureBlob` (production) |
| `Storage:LocalRootPath` | Folder for the `Local` provider |
| `Storage:AzureConnectionString`, `Storage:AzureContainer` | Azure Blob settings (secret) |

## Conventions

- Database tables and columns are snake_case; public IDs are UUIDs.
- Schema changes are EF migrations, applied by the deployment pipeline, never at app start-up.
- Locked profile data is removed on the server before a response is built. The UI never decides access.

## Local setup (secrets are not in git)

```powershell
copy .env.example .env                                                                  # then set POSTGRES_PASSWORD
copy src\Matrimony.Api\appsettings.Development.example.json src\Matrimony.Api\appsettings.Development.json   # then replace every REPLACE-ME value
docker compose up -d                                                                    # PostgreSQL on 5433, Mailpit on 8025
dotnet run --project src/Matrimony.Api -c Release --urls http://localhost:5113
```

- `.env` and `appsettings.Development.json` are git-ignored. The database password in `.env` must match the one in the connection string.
- Signing keys must be long random strings (JWT and photo keys at least 32 characters, the OTP key at least 16). Production values come from Key Vault or environment variables, never from files in the repo.
- In Development the API creates the first admin from `Bootstrap` and, if `DemoData:Members` is set, 40 demo members that share `DemoData:Password`.
