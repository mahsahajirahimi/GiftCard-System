
# Context Map

## Architecture

The system is a Modular Monolith with three logical modules:

- Storefront: Identity, Catalog
- Checkout: Ordering, Payment
- Rewards: GiftCard, Loyalty

All modules run within one ASP.NET Core application.

## Context Relationships

| Source | Target | Communication |
|---|---|---|
| Identity | Ordering | Customer identity |
| Catalog | Ordering | Product information interface |
| Ordering | Payment | Application use case |
| Ordering | GiftCard | In-process event |
| GiftCard | Ordering | Fulfillment notification |
| Ordering | Loyalty | In-process event |
| Loyalty | Ordering | Point reservation interface |

## Purchase Flow

1. Customer selects products.
2. Checkout validates prices and creates an order.
3. Loyalty points are reserved if requested.
4. Payment is processed.
5. Successful payment marks the order as Paid.
6. Gift cards are issued and delivered.
7. Order becomes Fulfilled.
8. Loyalty points are awarded.

## Failure Handling

- Failed payment: No cards issued; reserved points released.
- Issuance failure: Retry without duplicate cards.
- Duplicate operations: Idempotent processing.
- Related data updates: Database transactions.

## Architecture Principles

- Single application and deployment
- Clean Architecture within each module
- Explicit module contracts
- Shared PostgreSQL database with module ownership
- No direct cross-module data modifications
- In-process communication
- No distributed transactions
