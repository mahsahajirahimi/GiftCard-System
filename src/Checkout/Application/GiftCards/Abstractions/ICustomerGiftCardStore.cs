using GiftCard.Checkout.Application.GiftCards.Models;

namespace GiftCard.Checkout.Application.GiftCards.Abstractions;

public interface ICustomerGiftCardStore
{
    Task<IReadOnlyList<CustomerGiftCardView>> ListAsync(
        Guid customerId,
        DateTimeOffset nowUtc,
        CancellationToken cancellationToken = default);

    Task<RevealedGiftCardView?> RevealAsync(
        Guid customerId,
        Guid giftCardId,
        DateTimeOffset nowUtc,
        CancellationToken cancellationToken = default);
}