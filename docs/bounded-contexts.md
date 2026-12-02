
# Bounded Contexts

The system uses DDD and Clean Architecture with six bounded contexts grouped into three microservices.

## Storefront Service

### Identity
- User registration and JWT authentication
- Aggregate Root: `User`
- Rule: Only active users can authenticate.

### Catalog
- Product listing, pricing, and availability
- Aggregate Root: `GiftCardProduct`
- Rule: Only active products can be purchased.

## Checkout Service

### Ordering
- Cart management, order creation, and lifecycle
- Aggregate Root: `Order`
- Rule: Order prices are fixed at checkout.

### Payment
- Payment processing, retries, and verification
- Aggregate Root: `Payment`
- Rule: Failed payments cannot trigger fulfillment.

## Rewards Service

### GiftCard
- Card issuance, delivery, and expiration
- Aggregate Root: `GiftCard`
- Rule: Cards are issued only for paid orders.

### Loyalty
- Earning and redeeming reward points
- Aggregate Root: `LoyaltyAccount`
- Rule: Points cannot be redeemed twice.

## Data Ownership

Each microservice owns its database. Services communicate through APIs and integration events, without direct access to other services' databases.
