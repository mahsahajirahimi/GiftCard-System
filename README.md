# GiftCard System

A .NET 10 gift-card backend built with Clean Architecture and Domain-Driven Design (DDD). The application supports customer accounts, a gift-card catalog, shopping carts, orders, simulated payments, issued gift cards, and loyalty rewards.

The codebase uses a **layer-first project structure** while retaining the **Storefront**, **Checkout**, and **Rewards** business boundaries within each layer.

## Features

- **Identity and access:** customer registration/login, JWT bearer authentication, and administrator-only catalog operations.
- **Catalog and cart:** gift-card products, customer shopping carts, and checkout.
- **Orders and payments:** order placement, idempotent payment processing, and a simulated payment gateway.
- **Gift cards:** issue gift cards for paid orders and let customers view and reveal their own cards.
- **Loyalty:** loyalty balances, redemption during checkout, and reward earning/release processing.
- **Reliability:** EF Core persistence, PostgreSQL transactions, and background workers for reward-related outbox messages.
- **Developer tooling:** OpenAPI/Swagger in Development, a health endpoint, and automated tests.

> The payment gateway is simulated. This repository is not integrated with a live payment processor.

## Architecture

The solution has four production projects:

```text
GiftCardSystem.sln
├── src/
│   ├── Api/                       # HTTP endpoints, DI, auth, background workers, workflows
│   ├── Application/               # Use cases, contracts, DTOs, abstractions
│   ├── Domain/                    # Aggregates, entities, policies, enums, domain exceptions
│   └── Infrastructure/            # EF Core, repositories, integrations, outbox, sessions
├── tests/                         # Eight test projects
└── docs/                          # Domain and architecture documentation
```

The allowed project-reference directions are:

```text
Api ───────────────> Application ───> Domain
 │                       ^              ^
 └──────> Infrastructure ┘──────────────┘
```

`Domain` has no project dependencies. `Application` depends on `Domain`. `Infrastructure` depends on `Application` and `Domain`. `Api` is the composition root and depends on `Application` and `Infrastructure`.

### Business boundaries

Business boundaries remain visible through namespaces such as `GiftCard.Storefront.*`, `GiftCard.Checkout.*`, and `GiftCard.Rewards.*` and module-specific subdirectories within the layers. They are **not** separate `.csproj` assemblies anymore.

- **Storefront:** identity and product catalog.
- **Checkout:** carts, orders, payments, and issued gift cards.
- **Rewards:** loyalty accounts, points, and redemptions.

### Persistence and migrations

All EF Core implementations and migrations live in `src/Infrastructure/Infrastructure.csproj`, but the application still uses **three separate DbContext models**:

| DbContext | PostgreSQL schema | Migration directory |
| --- | --- | --- |
| `StorefrontDbContext` | `storefront` | `src/Infrastructure/Persistence/Migrations/Storefront` |
| `CheckoutDbContext` | `checkout` | `src/Infrastructure/Persistence/Migrations/Checkout` |
| `RewardsDbContext` | `rewards` | `src/Infrastructure/Persistence/Migrations/Rewards` |

Each context has its own `__EFMigrationsHistory` table in its schema. The contexts filter assembly-scanned entity configurations by business namespace so that combining infrastructure into one assembly does not mix their models.

## Prerequisites

- **.NET SDK 10**
- **PostgreSQL** (the development setup below uses PostgreSQL 16 in Docker)
- **Docker** (optional if PostgreSQL is already available)
- **`dotnet-ef` CLI** compatible with EF Core 10 for database commands
- **Node.js 20.19+ or 22.12+ and npm** for running or rebuilding the Puffi React frontend

Check the installed tools:

```bash
dotnet --version
dotnet ef --version
```

If the EF Core CLI is missing, install a compatible 10.x version of `dotnet-ef`.

## Local development

Run commands from the repository root.

### 1. Start PostgreSQL

Use an existing local PostgreSQL database, **or** create an isolated development instance:

```bash
docker run -d \
  --name giftcard_dev_pg \
  -e POSTGRES_DB=giftcard \
  -e POSTGRES_USER=giftcard_app \
  -e POSTGRES_PASSWORD=local_dev_only \
  -p 55433:5432 \
  postgres:16-alpine
```

This is a **development-only example**. Do not reuse the sample password in a shared or production environment. If you already have a database/container, use its actual host, port, database, and credentials instead.

### 2. Configure the API

The API reads configuration through standard ASP.NET Core configuration providers. For a local terminal session:

```bash
export ASPNETCORE_ENVIRONMENT=Development
export ConnectionStrings__GiftCard='Host=127.0.0.1;Port=55433;Database=giftcard;Username=giftcard_app;Password=local_dev_only'
export Jwt__SigningKey="$(openssl rand -hex 32)"
export Jwt__Issuer='GiftCardSystem'
export Jwt__Audience='GiftCardApi'
```

**Important:** Run these `export` commands in the **same terminal** that you use for `dotnet ef` and `dotnet run`. ASP.NET Core launch settings may be read by the API but are not a substitute for exporting `ConnectionStrings__GiftCard` for the EF Core design-time CLI.

`ConnectionStrings__GiftCard` and `Jwt__SigningKey` are required for normal API operation. The JWT signing key must contain **at least 32 UTF-8 bytes**. Keep secrets out of Git and avoid adding real credentials to tracked configuration files.

To provision an initial administrator in Development, you can additionally set **both** `BootstrapAdmin__Email` and `BootstrapAdmin__Password`. If only one is supplied, application startup fails intentionally. Do not use a shared/demo administrator password.

The application can also seed sample catalog products when running in Development. It does not do this in other environments.

### 3. Restore and build

```bash
dotnet restore GiftCardSystem.sln
dotnet build GiftCardSystem.sln --no-restore
```

### 4. Apply database migrations

Apply migrations separately for each DbContext, in the following order:

```bash
dotnet ef database update \
  --project src/Infrastructure/Infrastructure.csproj \
  --startup-project src/Api/GiftCard.Api.csproj \
  --context StorefrontDbContext

dotnet ef database update \
  --project src/Infrastructure/Infrastructure.csproj \
  --startup-project src/Api/GiftCard.Api.csproj \
  --context CheckoutDbContext

dotnet ef database update \
  --project src/Infrastructure/Infrastructure.csproj \
  --startup-project src/Api/GiftCard.Api.csproj \
  --context RewardsDbContext
```

**Do not add new migrations merely because the folder/assembly layout changed.** The existing migration histories and model snapshots are preserved.

To check whether any current model differs from its latest snapshot:

```bash
for context in StorefrontDbContext CheckoutDbContext RewardsDbContext; do
  dotnet ef migrations has-pending-model-changes \
    --project src/Infrastructure/Infrastructure.csproj \
    --startup-project src/Api/GiftCard.Api.csproj \
    --context "$context" || break
done
```

### 5. Start the API

```bash
dotnet run --project src/Api/GiftCard.Api.csproj
```

Use the local HTTP/HTTPS address printed by ASP.NET Core. In **Development**, Swagger UI is available at `/swagger`. The health endpoint is `GET /health`. When the application has static frontend assets in `src/Api/wwwroot`, ASP.NET Core serves them from the same host.

### 6. Run the Puffi frontend (optional development server)

The repository includes a React + TypeScript frontend in `frontend/`. On a **fresh clone/download**, install its npm dependencies first. `dotnet restore` does not install JavaScript packages.

Keep the API running on `http://localhost:5289` in the first terminal. In a **second terminal**, from the repository root:

```bash
cd frontend
npm ci
npm run dev
```

Open `http://127.0.0.1:5173`. Vite proxies `/api` and `/health` to `http://localhost:5289`.

You **do not need Node.js or Vite to view the committed production frontend**: simply start the API and open `http://localhost:5289`. The built Puffi assets are already committed under `src/Api/wwwroot`.

If you modify the frontend, rebuild the static assets before committing the change:

```bash
cd frontend
npm ci  # only needed once per fresh checkout
npm run build
cd ..
```

The build writes to `src/Api/wwwroot`. Review and commit the regenerated assets when publishing frontend changes.

## Tests

The repository contains eight test projects. Test project names remain module-specific even though production code now uses four layer-first projects.

| Test project | Tests in the validated refactor run |
| --- | ---: |
| `GiftCard.Storefront.Domain.Tests` | 22 |
| `GiftCard.Checkout.Domain.Tests` | 61 |
| `GiftCard.Rewards.Domain.Tests` | 17 |
| `GiftCard.Storefront.Application.Tests` | 31 |
| `GiftCard.Checkout.Application.Tests` | 24 |
| `GiftCard.Checkout.Infrastructure.Tests` | 54 |
| `GiftCard.Rewards.Infrastructure.Tests` | 19 |
| `GiftCard.Api.Tests` | 83 |
| **Total** | **311** |

### Domain and application tests

These suites do not require a dedicated PostgreSQL database:

```bash
for project in \
  GiftCard.Storefront.Domain.Tests \
  GiftCard.Checkout.Domain.Tests \
  GiftCard.Rewards.Domain.Tests \
  GiftCard.Storefront.Application.Tests \
  GiftCard.Checkout.Application.Tests
do
  dotnet test "tests/$project/$project.csproj" \
    --no-restore --nologo \
    -- xUnit.ParallelizeTestCollections=false || break
done
```

### PostgreSQL-backed integration tests

Integration test fixtures read `GIFTCARD_CHECKOUT_TEST_DB`. **Use disposable test databases, never a development or production database.** Create a distinct database for each suite to prevent fixtures from interfering with each other. The following example uses the local Docker container configured above:

```bash
for entry in \
  'checkout:GiftCard.Checkout.Infrastructure.Tests' \
  'rewards:GiftCard.Rewards.Infrastructure.Tests' \
  'api:GiftCard.Api.Tests'
do
  kind="${entry%%:*}"
  project="${entry#*:}"
  database="giftcard_${kind}_test_$(date +%Y%m%d%H%M%S)_$$"

  docker exec giftcard_dev_pg createdb -U giftcard_app "$database" || break

  GIFTCARD_CHECKOUT_TEST_DB="Host=127.0.0.1;Port=55433;Database=$database;Username=giftcard_app;Password=local_dev_only" \
    dotnet test "tests/$project/$project.csproj" \
      --no-restore --nologo \
      -- xUnit.ParallelizeTestCollections=false || break
done
```

These examples assume the sample Docker configuration. If your PostgreSQL container or credentials differ, adjust the connection string and database-creation command accordingly.

## API and security notes

- Authentication uses **JWT Bearer** tokens.
- The JWT signing key is validated on startup and must be configured securely.
- Authentication endpoints use a rate-limiting policy (10 requests per minute per remote IP in the current configuration).
- Swagger UI and development account/catalog seeding are available only in **Development**.
- Outbox workers run outside the **Testing** environment.
- Payment processing uses a **simulated** gateway; replace it and review operational/security controls before any real-money deployment.

## Project documentation

- [Bounded contexts](docs/bounded-contexts.md)
- [Context map](docs/context-map.md)
- [Ubiquitous language](docs/ubiquitous-language.md)
- [Business rules](docs/business-rules.md)
- [Frontend](docs/frontend.md)

## Development guidance

Keep commits focused on one logical change, run relevant tests before committing, and keep database migrations scoped to the intended DbContext. Do not commit secrets or generated `bin/` and `obj/` output.
