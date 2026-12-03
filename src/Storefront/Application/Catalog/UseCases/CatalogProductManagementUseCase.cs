using GiftCard.Storefront.Application.Catalog.Abstractions;
using GiftCard.Storefront.Application.Catalog.Contracts;
using GiftCard.Storefront.Domain.Catalog.Aggregates;

namespace GiftCard.Storefront.Application.Catalog.UseCases;

public sealed class CatalogProductManagementUseCase
{
    private readonly IGiftCardProductRepository _products;

    public CatalogProductManagementUseCase(
        IGiftCardProductRepository products)
    {
        _products = products
            ?? throw new ArgumentNullException(nameof(products));
    }

    public async Task<CatalogProductDetails> CreateAsync(
        string name,
        decimal priceUsd,
        decimal faceValueUsd,
        CancellationToken cancellationToken = default)
    {
        var product = GiftCardProduct.Create(
            name,
            priceUsd,
            faceValueUsd);

        await _products.AddAsync(
            product,
            cancellationToken);

        return ToDetails(product);
    }

    public async Task<CatalogProductDetails?> GetByIdAsync(
        Guid productId,
        CancellationToken cancellationToken = default)
    {
        var product = await _products.GetByIdAsync(
            productId,
            cancellationToken);

        return product is null ? null : ToDetails(product);
    }

    public async Task<CatalogProductDetails> RenameAsync(
        Guid productId,
        string newName,
        CancellationToken cancellationToken = default)
    {
        var product = await GetRequiredAsync(
            productId,
            cancellationToken);

        product.Rename(newName);

        await _products.SaveAsync(
            product,
            cancellationToken);

        return ToDetails(product);
    }

    public async Task<CatalogProductDetails> ChangePriceAsync(
        Guid productId,
        decimal newPriceUsd,
        CancellationToken cancellationToken = default)
    {
        var product = await GetRequiredAsync(
            productId,
            cancellationToken);

        product.ChangePrice(newPriceUsd);

        await _products.SaveAsync(
            product,
            cancellationToken);

        return ToDetails(product);
    }

    public async Task<CatalogProductDetails> SetActiveAsync(
        Guid productId,
        bool isActive,
        CancellationToken cancellationToken = default)
    {
        var product = await GetRequiredAsync(
            productId,
            cancellationToken);

        if (isActive)
            product.Activate();
        else
            product.Deactivate();

        await _products.SaveAsync(
            product,
            cancellationToken);

        return ToDetails(product);
    }

    private async Task<GiftCardProduct> GetRequiredAsync(
        Guid productId,
        CancellationToken cancellationToken)
    {
        var product = await _products.GetByIdAsync(
            productId,
            cancellationToken);

        return product ?? throw new KeyNotFoundException(
            $"Product '{productId}' was not found.");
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