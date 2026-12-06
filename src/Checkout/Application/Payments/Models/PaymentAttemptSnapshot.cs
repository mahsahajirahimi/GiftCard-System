using GiftCard.Checkout.Domain.Ordering.Enums;
using GiftCard.Checkout.Domain.Payments.Enums;

namespace GiftCard.Checkout.Application.Payments.Models;

public sealed record PaymentAttemptSnapshot(
    Guid PaymentId,
    Guid OrderId,
    decimal AmountUsd,
    PaymentStatus PaymentStatus,
    OrderStatus OrderStatus,
    string? GatewayTransactionId,
    string? FailureReason,
    bool IsNewAttempt);