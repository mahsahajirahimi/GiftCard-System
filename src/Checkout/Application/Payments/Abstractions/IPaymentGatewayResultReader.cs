using GiftCard.Checkout.Application.Payments.Models;

namespace GiftCard.Checkout.Application.Payments.Abstractions;

public interface IPaymentGatewayResultReader
{
    Task<PaymentGatewayResult?> GetResultAsync(
        Guid paymentId,
        CancellationToken cancellationToken = default);
}