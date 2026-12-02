namespace GiftCard.Storefront.Application.Catalog.Contracts;

public interface ICatalogProductQueries
{
    Task<CatalogProductDetails?> GetByIdAsync(
        Guid productId,
        CancellationToken cancellationToken = default);
}
