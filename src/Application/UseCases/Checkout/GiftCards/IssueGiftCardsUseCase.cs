using GiftCard.Checkout.Application.GiftCards.Abstractions;
using GiftCard.Checkout.Domain.Exceptions;
using GiftCard.Checkout.Domain.GiftCards.Aggregates;

namespace GiftCard.Checkout.Application.GiftCards.UseCases;

public sealed class IssueGiftCardsUseCase
{
    private readonly IGiftCardIssuanceRepository _repository;

    public IssueGiftCardsUseCase(
        IGiftCardIssuanceRepository repository)
    {
        _repository = repository
            ?? throw new ArgumentNullException(nameof(repository));
    }

    public Task<IReadOnlyList<IssuedGiftCard>> ExecuteAsync(
        Guid orderId,
        CancellationToken cancellationToken = default)
    {
        if (orderId == Guid.Empty)
        {
            throw new DomainException(
                "Order ID is required.");
        }

        return _repository.IssueAsync(
            orderId,
            DateTimeOffset.UtcNow,
            cancellationToken);
    }
}