# PhotoHub

[![CI](https://github.com/maXA1m/photohub-core/actions/workflows/ci.yml/badge.svg)](https://github.com/maXA1m/photohub-core/actions/workflows/ci.yml)
[![.NET 10](https://img.shields.io/badge/.NET-10.0-512BD4)](https://dotnet.microsoft.com/)
[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](LICENSE)

A photo-sharing web application built with **.NET 10**, **Clean Architecture**, pragmatic **Tactical DDD**, **EF Core 10**, **Vue 3**, and **Bulma 1**.

Originally created in 2018 as a pet project on ASP.NET Core 2 / Vue 2 and modernized to current `.NET 10` LTS, security, frontend, and testing standards.

## Features

- **Photo sharing & discovery** — Explore feed, following feed, tag browsing, full-text & EXIF camera metadata search (camera make/model, ISO, aperture, exposure, focal length).
- **14 CSS photo filters & EXIF extraction** — Client-side EXIF preview via `exifr` and server-side magic-byte validation + EXIF extraction via `MetadataExtractor`.
- **Social interactions** — Likes, comments, bookmarks, user profiles, follow/unfollow, mutual followers, user blocking, and content reporting.
- **Account & personalization** — ASP.NET Core Identity (password, optional Google/Facebook OAuth, 2FA authenticator & recovery codes), avatar uploads, and 3-state theme (`System` / `Light` / `Dark`) + 6 accent palettes persisted per user.
- **Admin moderation dashboard** — Platform statistics, user verification badges, and photo/user report resolution.

## Architecture

PhotoHub follows **Clean Architecture** with pragmatic **Tactical DDD** class modeling (rich aggregates, value objects, and encapsulated invariants without unnecessary event-driven or MediatR ceremony):

```text
PhotoHub.Web (MVC, REST APIs, CSRF, Resource Auth, Vue 3 + Bulma 1 UI)
      │
      ├──▶ PhotoHub.Application (Async Services, Result<T>, DTO Records, Interfaces)
      │          │
      │          ▼
      │    PhotoHub.Domain (Pure C# — Aggregate Roots, Entities, Value Objects, Invariants)
      │          ▲
      └──▶ PhotoHub.Infrastructure (EF Core 10, Identity, LocalFileStorage, EXIF, Async Seeder)
```

- **`PhotoHub.Domain`**: Zero NuGet dependencies. Encapsulates aggregate roots (`User`, `Photo`, `Tag`, `PhotoReport`, `UserReport`), entities (`Comment`, `Like`, `Bookmark`, `Following`, `UserBlock`, `Filter`), and EF Core 10 complex-type value objects (`CameraMetadata`, `UserProfile`, `ThemePreference`).
- **`PhotoHub.Application`**: Async-only services with `CancellationToken`, `Result`/`Result<T>` error modeling, and batched `.AsNoTracking()` EF Core projections (no lazy loading, no N+1 queries).
- **`PhotoHub.Infrastructure`**: EF Core 10 (`SQLite` default for zero-install local development, `SQL Server` selectable via configuration), ASP.NET Core Identity linked 1:1 to Domain `User`, path-safe `LocalFileStorage`, magic-byte + EXIF `MetadataExtractorImageInspector`, and an async idempotent `DatabaseSeeder`.
- **`PhotoHub.Web`**: `.NET 10` minimal hosting, global `IExceptionHandler` returning RFC 7807 `ProblemDetails`, resource-based authorization (`PhotoOwnerOrAdminHandler`), CSRF-protected MVC & REST APIs, and self-hosted **Bulma 1.0.4** + **Vue 3.5** ES modules via native `<script type="importmap">` (zero frontend build step required for `dotnet run`).

## Project Structure

| Path | Description |
| :--- | :--- |
| `PhotoHub.slnx` | Modern `.NET 10` XML solution file |
| `Directory.Build.props` | Shared `net10.0`, nullable, and analyzer settings (`Meziantou.Analyzer`) |
| `Directory.Packages.props` | Central Package Management (CPM) with transitive pinning |
| `src/PhotoHub.Domain/` | Pure DDD domain model (aggregates, entities, value objects, guards) |
| `src/PhotoHub.Application/` | Use-case services, DTO records, `Result<T>`, and port interfaces |
| `src/PhotoHub.Infrastructure/` | EF Core 10 `ApplicationDbContext`, 13 entity configs, Identity, storage, EXIF, seeder |
| `src/PhotoHub.Web/` | ASP.NET Core MVC + REST APIs, Razor views, Bulma 1 CSS, and Vue 3 ES modules |
| `tests/PhotoHub.Domain.Tests/` | xUnit v3 unit tests for domain invariants and value objects |
| `tests/PhotoHub.Application.Tests/` | xUnit v3 service tests backed by isolated in-memory SQLite |
| `tests/PhotoHub.Web.IntegrationTests/` | `WebApplicationFactory<Program>` tests for MVC/API contracts, CSRF, uploads, and IDOR protection |

## Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) (`10.0.100` or later)
- Optional: [Node.js](https://nodejs.org/) (only needed if updating vendored frontend assets in `src/PhotoHub.Web/wwwroot/lib/` via `npm run sync:libs`)

## Quick Start

SQLite is configured by default, so the app creates and seeds a local database with fictional demo accounts on first launch:

```bash
git clone https://github.com/maXA1m/photohub-core.git
cd photohub-core
dotnet run --project src/PhotoHub.Web
```

Then open `https://localhost:7180` (or `http://localhost:5180`).

### Development Seed Accounts

When `Seed:Enabled` is `true` in Development, demo accounts (`alice_lens`, `ben_frames`, `clara_light`, `david_street`, `elena_nature`) and the `photohub_admin` account are seeded automatically. You can override seed passwords via `dotnet user-secrets`:

```bash
dotnet user-secrets --project src/PhotoHub.Web set "Seed:AdminPassword" "<your-local-admin-password>"
dotnet user-secrets --project src/PhotoHub.Web set "Seed:DemoUserPassword" "<your-local-demo-password>"
```

### Optional: SQL Server & OAuth Providers

Switch to SQL Server or configure Google/Facebook OAuth using `dotnet user-secrets` or environment variables (never commit secrets to `appsettings.json`):

```bash
dotnet user-secrets --project src/PhotoHub.Web set "Database:Provider" "SqlServer"
dotnet user-secrets --project src/PhotoHub.Web set "ConnectionStrings:DefaultConnection" "Server=(localdb)\\mssqllocaldb;Database=PhotoHub;Trusted_Connection=True;MultipleActiveResultSets=true"

dotnet user-secrets --project src/PhotoHub.Web set "Authentication:Google:ClientId" "<client-id>"
dotnet user-secrets --project src/PhotoHub.Web set "Authentication:Google:ClientSecret" "<client-secret>"
```

## Build & Test

```bash
# Restore and build in Release with warnings treated as errors
dotnet build PhotoHub.slnx -c Release -warnaserror

# Run all 117 unit and integration tests (Microsoft.Testing.Platform)
dotnet test --solution PhotoHub.slnx --no-build -c Release
```

## License

This project is licensed under the [MIT License](LICENSE).
