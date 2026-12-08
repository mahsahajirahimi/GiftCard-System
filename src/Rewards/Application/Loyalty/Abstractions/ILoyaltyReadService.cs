using GiftCard.Rewards.Application.Loyalty.Models;

namespace GiftCard.Rewards.Application.Loyalty.Abstractions;

public interface ILoyaltyReadService
{
    Task<LoyaltyBalance> GetBalanceAsync(
        Guid customerId,
        CancellationToken cancellationToken = default);

    Task<LoyaltyHistoryPage> GetHistoryAsync(
        Guid customerId,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);
}