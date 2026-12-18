# Context Map

## Architecture

The system is a **Modular Monolith** deployed as one ASP.NET Core application. Code is organized by Clean Architecture layers (`Domain`, `Application`, `Infrastructure`, `Api`), while domain ownership is divided into three logical modules:

- **Storefront:** Identity and Catalog.
- **Checkout:** Shopping Cart, Ordering, Payments, and Issued Gift Cards.
- **Rewards:** Loyalty accounts, earnings, and redemptions.

Data is stored in one PostgreSQL database with separate `storefront`, `checkout`, and `rewards` schemas.

## Context Relationships

| Source | Target | Contract / communication |
|---|---|---|
| Identity (Storefront) | Checkout | Authenticated customer identity supplied through JWT claims at the API boundary. |
| Catalog (Storefront) | Ordering (Checkout) | `ICatalogProductReader` with the in-process catalog adapter; Checkout snapshots product data. |
| Shopping Cart / Ordering (Checkout) | Payments (Checkout) | Application use cases and payment persistence services. |
| Payments (Checkout) | Issued Gift Cards (Checkout) | `IGiftCardIssuanceRepository` within the Checkout payment transaction. |
| Checkout | Loyalty (Rewards) | `ILoyaltyCheckoutReservation` coordinates optional point reservation when creating an order. |
| Checkout | Loyalty (Rewards) | Persisted reward-earning Outbox messages; a background processor awards points and confirms used reservations. |
| Checkout | Loyalty (Rewards) | Persisted redemption-release Outbox messages; a background processor releases points after order cancellation. |

## Purchase Flow

1. An authenticated customer selects active catalog products and adds them to the cart.
2. Checkout validates product availability and creates an order with fixed `OrderItem` snapshots.
3. If points are requested, Checkout coordinates a Loyalty reservation before persisting the order.
4. Checkout creates a payment attempt with an idempotency key and evaluates it through the simulated gateway.
5. On successful payment, the order becomes `Paid`; Checkout issues one card per purchased unit, then marks the order `Fulfilled` in the same transaction.
6. A reward-earning Outbox message is stored with the payment. A background processor subsequently awards points and confirms any redeemed points.
7. When the customer reveals an unexpired card code, that particular card changes from `Issued` to `Delivered`.

## Failure Handling

- **Payment failure:** The order becomes `PaymentFailed`, no cards are issued, and a new payment attempt is allowed. Reserved loyalty points remain reserved until a qualifying cancellation.
- **Order cancellation:** For an eligible order with no pending payment, Checkout records a redemption-release Outbox message; Rewards releases the reservation when the message is processed.
- **Issuance failure:** The payment/issuance transaction rolls back; retries must not create duplicate cards.
- **Repeated operations:** Idempotency keys, domain checks, and database constraints protect against duplicate payment effects, card issuance, and reward crediting.

## Architecture Principles

- One deployment, with explicit contracts between logical modules.
- Domain rules in aggregates and policies; orchestration in application and API workflows; persistence and integrations in Infrastructure.
- Module-owned database schemas inside PostgreSQL; no independently deployed microservices or distributed transactions.
- Transactional consistency for Checkout changes and eventual processing of cross-module reward Outbox messages.
