using GiftCard.Checkout.Application.GiftCards.Abstractions;
using GiftCard.Checkout.Application.GiftCards.Models;
using GiftCard.Checkout.Domain.Exceptions;

namespace GiftCard.Checkout.Application.GiftCards.UseCases;

public sealed class CustomerGiftCardsUseCase
{
    private readonly ICustomerGiftCardStore _store;

    public CustomerGiftCardsUseCase(
        ICustomerGiftCardStore store)
    {
        _store = store
            ?? throw new ArgumentNullException(nameof(store));
    }

    public Task<IReadOnlyList<CustomerGiftCardView>> ListAsync(
        Guid customerId,
        CancellationToken cancellationToken = default)
    {
        if (customerId == Guid.Empty)
        {
            throw new DomainException(
                "Customer ID is required.");
        }

        return _store.ListAsync(
            customerId,
            DateTimeOffset.UtcNow,
            cancellationToken);
    }

    public Task<RevealedGiftCardView?> RevealAsync(
        Guid customerId,
        Guid giftCardId,
        CancellationToken cancellationToken = default)
    {
        if (customerId == Guid.Empty)
        {
            throw new DomainException(
                "Customer ID is required.");
        }

        if (giftCardId == Guid.Empty)
        {
            throw new DomainException(
                "Gift card ID is required.");
        }

        return _store.RevealAsync(
            customerId,
            giftCardId,
            DateTimeOffset.UtcNow,
            cancellationToken);
    }
}