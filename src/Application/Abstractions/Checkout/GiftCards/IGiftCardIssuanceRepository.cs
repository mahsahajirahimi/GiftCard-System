using GiftCard.Checkout.Domain.GiftCards.Aggregates;

namespace GiftCard.Checkout.Application.GiftCards.Abstractions;

public interface IGiftCardIssuanceRepository
{
    Task<IReadOnlyList<IssuedGiftCard>> IssueAsync(
        Guid orderId,
        DateTimeOffset issuedAtUtc,
        CancellationToken cancellationToken = default);
}