# Bounded Contexts

The project applies DDD in a Modular Monolith. Six domain areas are grouped into three logical modules, while the physical codebase follows a layer-first Clean Architecture structure: `Domain`, `Application`, `Infrastructure`, and `Api`.

## Storefront Module

### Identity

- Responsibility: customer registration, login, and role-based identity.
- Aggregate: `UserAccount`.
- Rules: email addresses are validated and normalized; credentials are checked for authentication; customer and admin roles are distinct. The current model does **not** define an active/inactive user state.

### Catalog

- Responsibility: gift-card product listing, pricing, face value, and availability.
- Aggregate: `GiftCardProduct`.
- Rule: Checkout can purchase only active products and must capture their values in the order snapshot.

## Checkout Module

### Ordering and Shopping Cart

- Responsibility: cart items, checkout, immutable order-item price snapshots, cancellation, and the order lifecycle.
- Aggregates: `ShoppingCart` and `Order`; `OrderItem` is an entity within the Order aggregate.
- Rules: orders must contain at least one valid item; payment failure permits retries; only eligible unpaid orders can be cancelled; a paid order becomes `Fulfilled` when all cards have been issued.

### Payments

- Responsibility: simulated gateway processing, payment attempts, retries, and idempotency.
- Aggregate: `Payment`.
- Rules: only pending attempts can transition to a final outcome; each attempt pays the order's net total; repeated idempotency keys do not repeat payment effects.

### Issued Gift Cards

- Responsibility: creating purchased digital cards, unique codes, code reveal, delivery status, and expiration.
- Aggregate: `IssuedGiftCard`.
- Rules: issue one card per purchased unit after successful payment; only the purchasing customer may reveal an unexpired code; revealing changes the card's status to `Delivered` but does not control order fulfillment.

## Rewards Module

### Loyalty

- Responsibility: available/reserved point balances, earnings, discounts, reservations, confirmations, and releases.
- Aggregate: `LoyaltyAccount`, containing `LoyaltyEntry` entities.
- Rules: one point per whole USD paid; USD 0.10 discount per redeemed point; discount capped at 20% of the order subtotal; no double earning or spending. Points reserved for an order are confirmed after success or released after qualifying cancellation.

## Module Boundaries

- Storefront owns identity and catalog data (`storefront` schema).
- Checkout owns carts, orders, payment attempts, issued cards, and Outbox records (`checkout` schema).
- Rewards owns loyalty accounts and entries (`rewards` schema).
- Checkout reads catalog information through an interface and an in-process adapter rather than owning catalog records.
- Optional loyalty redemption is coordinated at checkout; successful payments and cancelled orders communicate rewards changes through persisted Outbox messages processed by background workers.
- All modules share one ASP.NET Core process and PostgreSQL database, with separate data ownership and no distributed service deployment.
