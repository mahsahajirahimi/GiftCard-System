using GiftCard.Storefront.Domain.Catalog.Aggregates;

namespace GiftCard.Storefront.Application.Catalog.Abstractions;

public interface IGiftCardProductRepository
{
    Task AddAsync(
        GiftCardProduct product,
        CancellationToken cancellationToken = default);

    Task<GiftCardProduct?> GetByIdAsync(
        Guid productId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<GiftCardProduct>> GetAllAsync(
        CancellationToken cancellationToken = default);

    Task SaveAsync(
        GiftCardProduct product,
        CancellationToken cancellationToken = default);
}