
# Business Rules

## Currency
- All prices use USD.
- Monetary calculations use decimal values.
- Order prices remain unchanged after checkout.

## Order

States:
`PendingPayment`, `PaymentFailed`, `Paid`, `Fulfilled`, `Cancelled`

Rules:
- Orders must contain at least one item.
- Payment success: PendingPayment -> Paid.
- Payment failure: PendingPayment -> PaymentFailed.
- Failed orders may retry payment.
- Only Paid orders can become Fulfilled.
- Cancelled or Fulfilled orders cannot be modified.

## Payment

States: `Pending`, `Succeeded`, `Failed`

Rules:
- Payment amount must match the order total.
- Failed attempts cannot become successful.
- Retrying creates a new payment attempt.
- Duplicate callbacks must not cause duplicate effects.

## Gift Card

States: `Issued`, `Delivered`, `Expired`

Rules:
- Cards are issued only after successful payment.
- Each purchased unit receives one unique card.
- Only Issued cards can be delivered.
- Expired cards cannot be reactivated.
- Duplicate issuance is prohibited.

## Loyalty

States: `Available`, `Reserved`, `Redeemed`, `Cancelled`

Rules:
- Earn 1 point per $10 of completed purchases.
- Each point provides a $1 discount.
- Maximum discount: 20% of order subtotal.
- Points are earned from the net paid amount.
- New points cannot be used on the same order.
- Points are reserved before payment.
- Failed payments release reserved points.
- Successful payments confirm redemption.
- Points cannot be spent twice.

## Cross-Service Rules

- OrderPaid triggers gift card issuance.
- GiftCardsDelivered triggers order fulfillment.
- OrderFulfilled triggers loyalty rewards.
- Events must be processed idempotently.
- Transactional Outbox ensures reliable publishing.

## Required Tests

Test valid and invalid state transitions, failed payments, duplicate card issuance, expired cards, discount limits, and double redemption.
