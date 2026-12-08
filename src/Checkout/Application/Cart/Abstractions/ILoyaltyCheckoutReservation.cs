using GiftCard.Checkout.Domain.Ordering.Aggregates;

namespace GiftCard.Checkout.Application.Cart.Abstractions;

public interface ILoyaltyCheckoutReservation
{
    Task ReserveAsync(
        Order order,
        int requestedPoints,
        CancellationToken cancellationToken = default);
}