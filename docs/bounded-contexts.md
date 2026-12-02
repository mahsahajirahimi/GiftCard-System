
# Bounded Contexts

The system follows Modular Monolith Architecture with DDD and Clean Architecture.

Six bounded contexts are organized into three logical modules within a single application.

## Storefront Module

### Identity
- User registration and authentication
- Aggregate: `User`
- Rule: Only active users can authenticate.

### Catalog
- Product listing, pricing, and availability
- Aggregate: `GiftCardProduct`
- Rule: Only active products can be purchased.

## Checkout Module

### Ordering
- Cart management and order lifecycle
- Aggregate: `Order`
- Rule: Order prices are fixed at checkout.

### Payment
- Payment processing and retries
- Aggregate: `Payment`
- Rule: Failed payments cannot trigger fulfillment.

## Rewards Module

### GiftCard
- Card issuance, delivery, and expiration
- Aggregate: `GiftCard`
- Rule: Only paid orders can receive gift cards.

### Loyalty
- Reward points and discounts
- Aggregate: `LoyaltyAccount`
- Rule: Points cannot be redeemed twice.

## Module Boundaries

- Each module owns its domain logic and data.
- Modules communicate through interfaces and in-process events.
- Modules must not directly modify each other's data.
- All modules run in one application and share a PostgreSQL database with separate data ownership.
