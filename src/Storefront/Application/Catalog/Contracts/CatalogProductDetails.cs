namespace GiftCard.Storefront.Application.Catalog.Contracts;

public sealed record CatalogProductDetails(
    Guid ProductId,
    string Name,
    decimal PriceUsd,
    decimal FaceValueUsd,
    bool IsActive);