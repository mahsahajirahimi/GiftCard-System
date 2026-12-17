using System.Collections.Concurrent;
using GiftCard.Storefront.Application.Catalog.Abstractions;
using GiftCard.Storefront.Domain.Catalog.Aggregates;

namespace GiftCard.Storefront.Infrastructure.Catalog;

public sealed class InMemoryGiftCardProductRepository
    : IGiftCardProductRepository
{
    private readonly ConcurrentDictionary<Guid, GiftCardProduct>
        _products = new();

    public Task AddAsync(
        GiftCardProduct product,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(product);

        if (!_products.TryAdd(product.Id, product))
        {
            throw new InvalidOperationException(
                "Product already exists.");
        }

        return Task.CompletedTask;
    }

    public Task<GiftCardProduct?> GetByIdAsync(
        Guid productId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        _products.TryGetValue(productId, out var product);

        return Task.FromResult(product);
    }

    public Task<IReadOnlyList<GiftCardProduct>> GetAllAsync(
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        IReadOnlyList<GiftCardProduct> products =
            _products.Values.ToArray();

        return Task.FromResult(products);
    }

    public Task SaveAsync(
        GiftCardProduct product,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(product);

        if (!_products.ContainsKey(product.Id))
        {
            throw new KeyNotFoundException(
                "Product does not exist.");
        }

        return Task.CompletedTask;
    }
}