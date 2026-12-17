using GiftCard.Checkout.Application.Payments.Models;

namespace GiftCard.Checkout.Application.Payments.Abstractions;

public interface IPaymentAttemptStore
{
    Task<PaymentAttemptSnapshot> ReserveAsync(
        Guid orderId,
        Guid customerId,
        Guid idempotencyKey,
        CancellationToken cancellationToken = default);

    Task<PaymentAttemptSnapshot> CompleteAsync(
        Guid orderId,
        Guid paymentId,
        PaymentGatewayResult gatewayResult,
        CancellationToken cancellationToken = default);

    Task<PaymentAttemptSnapshot?> GetAsync(
        Guid orderId,
        Guid customerId,
        Guid paymentId,
        CancellationToken cancellationToken = default);
}