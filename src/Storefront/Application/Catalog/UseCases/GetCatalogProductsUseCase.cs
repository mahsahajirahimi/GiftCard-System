using GiftCard.Storefront.Application.Catalog.Abstractions;
using GiftCard.Storefront.Application.Catalog.Contracts;
using GiftCard.Storefront.Domain.Catalog.Aggregates;

namespace GiftCard.Storefront.Application.Catalog.UseCases;

public sealed class GetCatalogProductsUseCase
{
    private readonly IGiftCardProductRepository _products;

    public GetCatalogProductsUseCase(
        IGiftCardProductRepository products)
    {
        _products = products
            ?? throw new ArgumentNullException(nameof(products));
    }

    public async Task<IReadOnlyList<CatalogProductDetails>> GetActiveAsync(
        CancellationToken cancellationToken = default)
    {
        var products = await _products.GetAllAsync(
            cancellationToken);

        return products
            .Where(product => product.IsActive)
            .OrderBy(product => product.Name)
            .ThenBy(product => product.Id)
            .Select(ToDetails)
            .ToArray();
    }

    public async Task<CatalogProductDetails?> GetByIdAsync(
        Guid productId,
        CancellationToken cancellationToken = default)
    {
        var product = await _products.GetByIdAsync(
            productId,
            cancellationToken);

        if (product is null || !product.IsActive)
            return null;

        return ToDetails(product);
    }

    private static CatalogProductDetails ToDetails(
        GiftCardProduct product)
    {
        return new CatalogProductDetails(
            product.Id,
            product.Name,
            product.PriceUsd,
            product.FaceValueUsd,
            product.IsActive);
    }
}