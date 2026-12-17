namespace GiftCard.Checkout.Application.Payments.Models;

public sealed record PaymentGatewayRequest(
    Guid PaymentId,
    Guid OrderId,
    decimal AmountUsd);