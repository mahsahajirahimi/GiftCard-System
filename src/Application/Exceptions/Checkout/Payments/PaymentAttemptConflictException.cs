namespace GiftCard.Checkout.Application.Payments.Exceptions;

public sealed class PaymentAttemptConflictException
    : Exception
{
    public PaymentAttemptConflictException(string message)
        : base(message)
    {
    }
}