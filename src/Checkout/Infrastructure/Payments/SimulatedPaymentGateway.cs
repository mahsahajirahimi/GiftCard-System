using GiftCard.Checkout.Application.Payments.Abstractions;
using GiftCard.Checkout.Application.Payments.Models;

namespace GiftCard.Checkout.Infrastructure.Payments;

public sealed class SimulatedPaymentGateway : IPaymentGateway
{
    public Task<PaymentGatewayResult> ChargeAsync(
        PaymentGatewayRequest request,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        ArgumentNullException.ThrowIfNull(request);

        if (request.PaymentId == Guid.Empty ||
            request.OrderId == Guid.Empty ||
            request.AmountUsd <= 0)
        {
            throw new ArgumentException(
                "Invalid payment request.",
                nameof(request));
        }

        var transactionId =
            $"sim_{request.PaymentId:N}";

        var result = PaymentGatewayResult.Approved(
            transactionId);

        return Task.FromResult(result);
    }
}