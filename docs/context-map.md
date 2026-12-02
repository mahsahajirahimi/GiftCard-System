
# Context Map

## Architecture

Three independently deployable microservices:

1. Storefront: Identity, Catalog
2. Checkout: Ordering, Payment
3. Rewards: GiftCard, Loyalty

Each service owns its database.

## Context Relationships

| Source | Target | Communication |
|---|---|---|
| Identity | Ordering | Authenticated user identity |
| Catalog | Ordering | HTTP: Product information |
| Ordering | Payment | Internal payment request |
| Ordering | GiftCard | Event: OrderPaid |
| GiftCard | Ordering | Event: GiftCardsDelivered |
| Ordering | Loyalty | Event: OrderFulfilled |
| Ordering | Loyalty | HTTP: Point reservation |

## Purchase Flow

1. Customer selects a product.
2. Checkout validates prices and creates an order.
3. Loyalty points are reserved if requested.
4. Payment is processed.
5. On success, Checkout publishes `OrderPaid`.
6. Rewards issues and delivers gift cards.
7. Rewards publishes `GiftCardsDelivered`.
8. Checkout marks the order as Fulfilled.
9. `OrderFulfilled` triggers loyalty rewards.

## Failure Handling

- Failed payment: No cards issued; reserved points released.
- Issuance failure: Retry without creating duplicate cards.
- Duplicate events: Idempotent consumers.
- Service failure: Outbox and retry mechanisms.

## Technology Stack

- C# / ASP.NET Core / .NET 10
- PostgreSQL + Entity Framework Core
- RabbitMQ
- Docker Compose
- xUnit
- JWT Authentication
- Fake Payment Gateway

## Principles

- Database per service
- Clean Architecture within each service
- Explicit API and event contracts
- Eventual consistency
- No distributed database transactions
