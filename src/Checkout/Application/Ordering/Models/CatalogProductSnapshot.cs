namespace GiftCard.Checkout.Application.Ordering.Models;

public sealed record CatalogProductSnapshot(
    Guid ProductId,
    string Name,
    decimal PriceUsd,
    decimal FaceValueUsd,
    bool IsActive);
