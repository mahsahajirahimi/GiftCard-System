using GiftCard.Checkout.Domain.GiftCards.Enums;

namespace GiftCard.Checkout.Application.GiftCards.Models;

public sealed record CustomerGiftCardView(
    Guid Id,
    Guid OrderId,
    Guid OrderItemId,
    int UnitNumber,
    decimal FaceValueUsd,
    GiftCardStatus Status,
    DateTimeOffset IssuedAtUtc,
    DateTimeOffset ExpiresAtUtc,
    DateTimeOffset? DeliveredAtUtc);

public sealed record RevealedGiftCardView(
    CustomerGiftCardView GiftCard,
    string? Code);