using GiftCard.Checkout.Domain.Ordering.Aggregates;

namespace GiftCard.Checkout.Application.Ordering.Abstractions;

public interface ICancelOrderStore
{
    Task<Order?> CancelAsync(
        Guid orderId,
        Guid customerId,
        CancellationToken cancellationToken = default);
}