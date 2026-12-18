# Business Rules

## Currency and Pricing

- Monetary values use USD with two decimal places.
- Checkout captures product name, unit price, face value, and quantity in `OrderItem` snapshots; subsequent catalog changes do not reprice an existing order.
- Orders must contain at least one item with a positive quantity. Discounts cannot exceed the subtotal, and a loyalty discount must leave a positive amount to pay.

## Order

States: `PendingPayment`, `PaymentFailed`, `Paid`, `Fulfilled`, `Cancelled`.

- A new order starts in `PendingPayment`.
- A failed payment changes the order to `PaymentFailed`; retrying changes it back to `PendingPayment` for a new attempt.
- A successful payment changes the order to `Paid`.
- Once every purchased gift card has been issued, the order changes from `Paid` to `Fulfilled`. This does not require the customer to reveal the card codes.
- Cancellation is allowed only from `PendingPayment` or `PaymentFailed`, provided no payment attempt is currently pending. Paid, fulfilled, and cancelled orders cannot enter the payment flow again.

## Payment

States: `Pending`, `Succeeded`, `Failed`.

- The payment amount is the order's net total (`TotalUsd`).
- Each payment attempt has an idempotency key. Reusing the same key returns the existing attempt instead of charging again; only one pending attempt is permitted per order.
- A failed attempt remains failed; a retry creates a separate attempt.
- Final payment results cannot be changed into a conflicting result, and replaying a successful operation must not issue duplicate cards.

## Issued Gift Card

States: `Issued`, `Delivered`, `Expired`.

- Cards are issued only for successfully paid orders; each purchased unit receives one distinct card.
- Issuance is idempotent for a given order, item, and unit; incomplete existing issuance is rejected rather than silently duplicated.
- The card belongs to the purchasing customer. Only that customer can reveal its code, and an expired card's code cannot be revealed.
- Revealing a valid code marks that card `Delivered`; order fulfillment is based on issuance, not revelation.
- Cards expire one year after issuance and cannot be reactivated.

## Loyalty

`LoyaltyEntry` types: `Earning`, `Redemption`. Entry states: `Reserved`, `Completed`, `Released`. The account separately tracks available and reserved point balances.

- Award `floor(net paid amount in USD / 1)` points for a successfully paid order (one point per whole USD). An order earns points at most once.
- Redeeming one point gives a USD 0.10 discount.
- The maximum loyalty discount is 20% of the order subtotal, and the final payable amount must remain positive.
- Redemption points are reserved before the order is persisted and cannot be spent by another order while reserved.
- A successful payment leads to redemption confirmation and new point earnings through the reward-earning Outbox processor. Newly earned points cannot be applied to the same order.
- **A failed payment does not itself release reserved points.** The customer may retry. Cancelling an eligible order schedules release through the redemption-release Outbox processor.
- Completed redemptions cannot be released; released reservations can be reserved again. Account operations prevent double spending.

## Consistency and Module Communication

- Successful payment, gift-card issuance, order fulfillment, and creation of the reward-earning Outbox message are coordinated in a Checkout database transaction. A failure rolls back that transaction.
- Loyalty reservations are coordinated with order creation using the shared PostgreSQL database transaction.
- Checkout-to-Rewards earning, confirmation, and cancellation release use persisted Outbox messages and background processors, so the Rewards balance may update after the Checkout transaction commits.
- Payment attempts, card issuance, point earnings, and redemption processing enforce idempotency.

## Testing

Tests cover order and payment state transitions, retries and idempotency, gift-card issuance and expiration, customer-only code revelation, discount limits, reward reservation and release, outbox processing, and transactional rollback.
