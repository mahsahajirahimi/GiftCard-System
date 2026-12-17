namespace GiftCard.Rewards.Application.Loyalty.Abstractions;

public interface ILoyaltyRedemptionService
{
    Task<decimal> ReserveAsync(
        Guid customerId,
        Guid orderId,
        int points,
        decimal orderSubtotalUsd,
        CancellationToken cancellationToken = default);

    Task ConfirmAsync(
        Guid customerId,
        Guid orderId,
        CancellationToken cancellationToken = default);

    Task ReleaseAsync(
        Guid customerId,
        Guid orderId,
        CancellationToken cancellationToken = default);
}