
# Business Rules

## Currency
- All prices use USD with decimal precision.
- Order prices remain unchanged after checkout.

## Order

States: `PendingPayment`, `PaymentFailed`, `Paid`, `Fulfilled`, `Cancelled`

Rules:
- Orders must contain at least one item.
- Successful payment marks the order as Paid.
- Failed payment allows a new payment attempt.
- Only Paid orders can become Fulfilled.
- Cancelled orders cannot be paid or fulfilled.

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
- Failed payments release reserved points.
- Points cannot be spent twice.

## Consistency

- Successful payment enables gift card issuance.
- Gift card delivery completes the order.
- Completed orders earn loyalty points.
- Critical operations must be idempotent.
- Related database changes must use appropriate transactions.

## Testing

Tests must cover state transitions, failed payments, duplicate issuance, expired cards, discount limits, and double redemption.
