using GiftCard.Storefront.Application.Catalog.Abstractions;
using GiftCard.Storefront.Application.Catalog.Contracts;

namespace GiftCard.Storefront.Infrastructure.Catalog;

public sealed class InMemoryCatalogProductQueries
    : ICatalogProductQueries
{
    private readonly IGiftCardProductRepository _products;

    public InMemoryCatalogProductQueries(
        IGiftCardProductRepository products)
    {
        _products = products
            ?? throw new ArgumentNullException(nameof(products));
    }

    public async Task<CatalogProductDetails?> GetByIdAsync(
        Guid productId,
        CancellationToken cancellationToken = default)
    {
        var product = await _products.GetByIdAsync(
            productId,
            cancellationToken);

        if (product is null)
            return null;

        return new CatalogProductDetails(
            product.Id,
            product.Name,
            product.PriceUsd,
            product.FaceValueUsd,
            product.IsActive);
    }
}