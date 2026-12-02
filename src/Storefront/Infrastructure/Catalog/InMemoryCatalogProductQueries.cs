using GiftCard.Storefront.Application.Catalog.Contracts;

namespace GiftCard.Storefront.Infrastructure.Catalog;

public sealed class InMemoryCatalogProductQueries
    : ICatalogProductQueries
{
    public static readonly Guid DemoProductId =
        Guid.Parse("00000000-0000-0000-0000-000000000025");

    private readonly IReadOnlyDictionary<Guid, CatalogProductDetails>
        _products;

    public InMemoryCatalogProductQueries()
    {
        var product = new CatalogProductDetails(
            DemoProductId,
            "Digital Gift Card",
            25m,
            25m,
            true);

        _products = new Dictionary<Guid, CatalogProductDetails>
        {
            [product.ProductId] = product
        };
    }

    public Task<CatalogProductDetails?> GetByIdAsync(
        Guid productId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        _products.TryGetValue(productId, out var product);

        return Task.FromResult(product);
    }
}