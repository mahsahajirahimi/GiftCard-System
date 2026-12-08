using GiftCard.Rewards.Domain.Loyalty.Aggregates;

namespace GiftCard.Rewards.Application.Loyalty.Abstractions;

public interface ILoyaltyAccountRepository
{
    Task<LoyaltyAccount?> GetByCustomerIdAsync(
        Guid customerId,
        CancellationToken cancellationToken = default);

    Task AddAsync(
        LoyaltyAccount account,
        CancellationToken cancellationToken = default);

    Task SaveAsync(
        LoyaltyAccount account,
        CancellationToken cancellationToken = default);
}