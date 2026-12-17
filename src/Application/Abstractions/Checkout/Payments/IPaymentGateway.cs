using GiftCard.Checkout.Application.Payments.Models;

namespace GiftCard.Checkout.Application.Payments.Abstractions;

public interface IPaymentGateway
{
    Task<PaymentGatewayResult> ChargeAsync(
        PaymentGatewayRequest request,
        CancellationToken cancellationToken = default);
}
