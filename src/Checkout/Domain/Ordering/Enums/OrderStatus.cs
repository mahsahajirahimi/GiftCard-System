namespace GiftCard.Checkout.Domain.Ordering.Enums;

public enum OrderStatus
{
    PendingPayment,
    PaymentFailed,
    Paid,
    Fulfilled,
    Cancelled
}
