# PhotoHub

[![CI](https://github.com/maXA1m/photohub-core/actions/workflows/ci.yml/badge.svg)](https://github.com/maXA1m/photohub-core/actions/workflows/ci.yml)
[![.NET 10](https://img.shields.io/badge/.NET-10.0-512BD4?logo=dotnet)](https://dotnet.microsoft.com/)
[![Vue 3](https://img.shields.io/badge/Vue-3.5-4FC08D?logo=vuedotjs&logoColor=white)](https://vuejs.org/)
[![Bulma 1](https://img.shields.io/badge/Bulma-1.0-00D1B2?logo=bulma&logoColor=white)](https://bulma.io/)
[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](LICENSE)

A modern photo-sharing web application built with **.NET 10**, **Clean Architecture**, pragmatic **Tactical DDD**, **EF Core 10**, **Vue 3**, and **Bulma 1**.

## Highlights

- **Discovery & EXIF search** — Explore feed, personalized following feed, tag pages, and full-text + camera metadata search (manufacturer, model, ISO, aperture, exposure, focal length).
- **14 CSS photo filters & EXIF extraction** — Instant client-side EXIF preview via `exifr` plus server-side magic-byte validation and EXIF extraction via `MetadataExtractor`.
- **Social features** — Likes, comments, bookmarks, user profiles, follow/unfollow, mutual followers, user blocking, and moderation reports.
- **Security & personalization** — ASP.NET Core Identity (password, optional Google/Facebook OAuth, 2FA authenticator & recovery codes), resource-based ownership authorization, CSRF-protected APIs, avatar uploads, and 3-state theme (`System` / `Light` / `Dark`) + 6 accent palettes.
- **Admin moderation panel** — Live platform metrics, user verification badges, and photo/user report resolution.

## Clean Architecture

PhotoHub follows **Clean Architecture** with pragmatic **Tactical DDD** class modeling (rich aggregates, immutable value objects, and encapsulated invariants—without unnecessary event-bus or MediatR overhead). All source-code dependencies point strictly inward toward `PhotoHub.Domain`:

```mermaid
flowchart TB
    subgraph Web["Presentation - PhotoHub.Web"]
        MVC["MVC Controllers and Razor Views"]
        API["REST APIs (System.Text.Json, ProblemDetails)"]
        UI["Vue 3 ES Modules + Bulma 1.0 UI"]
        Auth["CSRF, Cookie Auth and Resource Authorization"]
    end

    subgraph Infra["Infrastructure - PhotoHub.Infrastructure"]
        EF["EF Core 10 (SQLite / SQL Server)"]
        ID["ASP.NET Core Identity (1:1 FK)"]
        Storage["Path-Safe LocalFileStorage"]
        EXIF["MetadataExtractor Image Inspector"]
        Seed["Async Idempotent Seeder"]
    end

    subgraph App["Application - PhotoHub.Application"]
        Svc["Async Use-Case Services and Result Pattern"]
        Proj["Batched AsNoTracking SQL Projections"]
        Ports["Ports (IApplicationDbContext, IFileStorage, IImageInspector, ICurrentUser)"]
    end

    subgraph Domain["Core - PhotoHub.Domain (0 NuGet dependencies)"]
        AR["Aggregate Roots: User, Photo, Tag, PhotoReport, UserReport"]
        VO["Value Objects: CameraMetadata, UserProfile, ThemePreference"]
        Inv["Encapsulated Invariants and DomainException"]
    end

    Web --> App
    Web -. "DI Composition Root" .-> Infra
    Infra --> App
    Infra --> Domain
    App --> Domain
```

### Layer Responsibilities

| Layer | Dependencies | Responsibilities |
| :--- | :--- | :--- |
| **`PhotoHub.Domain`** | None (pure C#) | Aggregate roots, entities, EF Core 10 complex-type value objects, domain guards, and authorization/invariant rules |
| **`PhotoHub.Application`** | `Domain` | Async services with `CancellationToken`, `Result<T>` error modeling, DTO records, `TagParser`, and N+1-free SQL projections |
| **`PhotoHub.Infrastructure`** | `Application`, `Domain` | `ApplicationDbContext` + 13 `IEntityTypeConfiguration<T>` configs, Identity integration, file storage, EXIF/magic-byte inspection, async seeder |
| **`PhotoHub.Web`** | `Application`, `Infrastructure` | `.NET 10` minimal hosting, global `IExceptionHandler` (`ProblemDetails`), resource authorization, MVC + REST APIs, self-hosted Vue 3 & Bulma 1 UI |

## Tech Stack

| Area | Technology |
| :--- | :--- |
| **Backend** | `.NET 10` (LTS), ASP.NET Core MVC & Web API, `System.Text.Json`, ASP.NET Core Identity |
| **Data & Imaging** | EF Core `10.0` (SQLite default for dev, SQL Server ready), `MetadataExtractor` |
| **Frontend** | `Bulma 1.0.4`, `Vue 3.5` (native ES modules + import map, zero build step), `exifr`, `Font Awesome 7`, native `<dialog>` & `fetch` |
| **Quality & Testing** | `xUnit v3` + Microsoft Testing Platform, `WebApplicationFactory`, `AwesomeAssertions`, `NSubstitute`, `Meziantou.Analyzer`, GitHub Actions CI |

## Project Structure

| Path | Description |
| :--- | :--- |
| `PhotoHub.slnx` | Modern `.NET 10` XML solution file |
| `Directory.Build.props` | Shared `net10.0`, nullable, and analyzer config (`AnalysisLevel=latest-recommended`) |
| `Directory.Packages.props` | Central Package Management (CPM) with transitive pinning |
| `src/PhotoHub.Domain/` | Pure DDD domain model |
| `src/PhotoHub.Application/` | Application services, DTO records, `Result<T>`, and port interfaces |
| `src/PhotoHub.Infrastructure/` | EF Core 10 persistence, Identity, storage, EXIF inspector, and seeder |
| `src/PhotoHub.Web/` | Web host, MVC/API controllers, Razor views, Bulma 1 CSS, and Vue 3 ES modules |
| `tests/PhotoHub.Domain.Tests/` | Domain aggregate & value object unit tests (83 tests) |
| `tests/PhotoHub.Application.Tests/` | Service tests backed by isolated in-memory SQLite (19 tests) |
| `tests/PhotoHub.Web.IntegrationTests/` | End-to-end tests for MVC/API contracts, CSRF, uploads, and IDOR defense (15 tests) |

## Quick Start

### Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) (`10.0.100` or later)
- Optional: [Node.js](https://nodejs.org/) (only if refreshing vendored assets in `src/PhotoHub.Web/wwwroot/lib/` via `npm run sync:libs`)

### Run Locally

SQLite is enabled by default, so the app creates and seeds a local database with fictional demo accounts on first run:

```bash
git clone https://github.com/maXA1m/photohub-core.git
cd photohub-core
dotnet run --project src/PhotoHub.Web
```

Open `https://localhost:7180` (or `http://localhost:5180`).

### Configuration & Secrets (Optional)

Override development seed passwords, switch to SQL Server, or enable Google/Facebook OAuth with `dotnet user-secrets` or environment variables:

```bash
# Optional: custom local seed passwords
dotnet user-secrets --project src/PhotoHub.Web set "Seed:AdminPassword" "<admin-password>"
dotnet user-secrets --project src/PhotoHub.Web set "Seed:DemoUserPassword" "<demo-password>"

# Optional: switch database provider to SQL Server
dotnet user-secrets --project src/PhotoHub.Web set "Database:Provider" "SqlServer"
dotnet user-secrets --project src/PhotoHub.Web set "ConnectionStrings:DefaultConnection" "Server=(localdb)\\mssqllocaldb;Database=PhotoHub;Trusted_Connection=True;MultipleActiveResultSets=true"

# Optional: enable OAuth providers
dotnet user-secrets --project src/PhotoHub.Web set "Authentication:Google:ClientId" "<client-id>"
dotnet user-secrets --project src/PhotoHub.Web set "Authentication:Google:ClientSecret" "<client-secret>"
```

## Build & Test

```bash
# Build in Release with warnings treated as errors
dotnet build PhotoHub.slnx -c Release -warnaserror

# Run all 117 unit and integration tests (~5s)
dotnet test --solution PhotoHub.slnx --no-build -c Release
```

## License

MIT — see [LICENSE](LICENSE).
