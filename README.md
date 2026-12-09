
# GiftCard System

A digital gift card platform built with .NET 10, Clean Architecture, Domain-Driven Design (DDD), and a Modular Monolith architecture.

The project includes **Puffi**, a React and TypeScript storefront with a Liquid Glass interface.

## Features

- JWT authentication and role-based authorization
- Gift card catalog and product management
- Shopping cart and order checkout
- Simulated payments with idempotency
- Digital gift card issuance and reveal
- Loyalty points, discounts, and transaction history
- Order cancellation and reward adjustments

## Tech Stack

**Backend:** C#, ASP.NET Core, .NET 10, EF Core, PostgreSQL  
**Frontend:** React, TypeScript, Vite, CSS  
**Testing:** xUnit

## Architecture

The backend is organized into three modules:

- **Storefront:** Authentication, users, and product catalog
- **Checkout:** Shopping cart, orders, payments, and gift card issuance
- **Rewards:** Loyalty accounts, points, and redemptions

Each module follows Clean Architecture principles with separate Domain, Application, and Infrastructure layers.

## Getting Started

### Prerequisites

- .NET 10 SDK
- PostgreSQL 16+
- Node.js 22+
- EF Core CLI tools (`dotnet ef`)

### 1. Configure the database

Start PostgreSQL and create a database named `giftcard`.

Set the database connection string and JWT signing key using environment variables:

```bash
export ConnectionStrings__GiftCard="Host=localhost;Port=5432;Database=giftcard;Username=myuser;Password=YOUR_PASSWORD"

export Jwt__SigningKey="replace-with-a-secure-key-at-least-32-characters"
```

Do not commit credentials or secrets to Git.

### 2. Apply migrations

Run from the repository root:

```bash
dotnet ef database update --project src/Storefront/Infrastructure --startup-project src/Api --context StorefrontDbContext

dotnet ef database update --project src/Checkout/Infrastructure --startup-project src/Api --context CheckoutDbContext

dotnet ef database update --project src/Rewards/Infrastructure --startup-project src/Api --context RewardsDbContext
```

### 3. Start the backend

```bash
dotnet run --project src/Api --launch-profile http
```

API: http://localhost:5289  
Health check: http://localhost:5289/health

In Development, the application seeds sample gift card products if they do not already exist.

### 4. Start the frontend

In another terminal:

```bash
cd frontend
npm install
npm run dev
```

Frontend: http://localhost:5173

For production builds and frontend details, see [Frontend Documentation](docs/frontend.md).

## Testing

```bash
dotnet build GiftCardSystem.sln
dotnet test GiftCardSystem.sln
```

PostgreSQL integration tests require a separately configured test database.

## Notes

Payments are simulated; no real financial transactions occur. The project is intended for educational and development purposes.
