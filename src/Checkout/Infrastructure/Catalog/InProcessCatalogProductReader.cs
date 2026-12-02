using GiftCard.Checkout.Application.Ordering.Abstractions;
using GiftCard.Checkout.Application.Ordering.Models;
using GiftCard.Storefront.Application.Catalog.Contracts;

namespace GiftCard.Checkout.Infrastructure.Catalog;

public sealed class InProcessCatalogProductReader
    : ICatalogProductReader
{
    private readonly ICatalogProductQueries _catalog;

    public InProcessCatalogProductReader(
        ICatalogProductQueries catalog)
    {
        _catalog = catalog
            ?? throw new ArgumentNullException(nameof(catalog));
    }

    public async Task<CatalogProductSnapshot?> GetByIdAsync(
        Guid productId,
        CancellationToken cancellationToken = default)
    {
        var product = await _catalog.GetByIdAsync(
            productId,
            cancellationToken);

        if (product is null)
            return null;

        return new CatalogProductSnapshot(
            product.ProductId,
            product.Name,
            product.PriceUsd,
            product.FaceValueUsd,
            product.IsActive);
    }
}