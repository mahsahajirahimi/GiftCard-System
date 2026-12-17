using GiftCard.Checkout.Application.Ordering.Models;

namespace GiftCard.Checkout.Application.Ordering.Abstractions;

public interface ICatalogProductReader
{
    Task<CatalogProductSnapshot?> GetByIdAsync(
        Guid productId,
        CancellationToken cancellationToken = default);
}