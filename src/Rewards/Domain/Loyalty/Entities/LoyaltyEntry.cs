using GiftCard.Rewards.Domain.Exceptions;
using GiftCard.Rewards.Domain.Loyalty.Enums;

namespace GiftCard.Rewards.Domain.Loyalty.Entities;

public sealed class LoyaltyEntry
{
    private LoyaltyEntry()
    {
    }

    public Guid Id { get; private set; }

    public Guid OrderId { get; private set; }

    public LoyaltyEntryType Type { get; private set; }

    public LoyaltyEntryStatus Status { get; private set; }

    public int Points { get; private set; }

    public decimal? PaidAmountUsd { get; private set; }

    public DateTimeOffset? CreatedAtUtc { get; private set; }

    internal static LoyaltyEntry CreateEarning(
        Guid orderId,
        int points,
        decimal paidAmountUsd)
    {
        return new LoyaltyEntry
        {
            Id = Guid.NewGuid(),
            OrderId = orderId,
            Type = LoyaltyEntryType.Earning,
            Status = LoyaltyEntryStatus.Completed,
            Points = points,
            PaidAmountUsd = paidAmountUsd,
            CreatedAtUtc = DateTimeOffset.UtcNow
        };
    }

    internal static LoyaltyEntry CreateReservation(
        Guid orderId,
        int points)
    {
        return new LoyaltyEntry
        {
            Id = Guid.NewGuid(),
            OrderId = orderId,
            Type = LoyaltyEntryType.Redemption,
            Status = LoyaltyEntryStatus.Reserved,
            Points = points,
            CreatedAtUtc = DateTimeOffset.UtcNow
        };
    }

    internal void Confirm()
    {
        if (Type != LoyaltyEntryType.Redemption ||
            Status == LoyaltyEntryStatus.Released)
        {
            throw new RewardsDomainException(
                "Redemption cannot be confirmed.");
        }

        Status = LoyaltyEntryStatus.Completed;
    }

    internal void Release()
    {
        if (Type != LoyaltyEntryType.Redemption ||
            Status == LoyaltyEntryStatus.Completed)
        {
            throw new RewardsDomainException(
                "Redemption cannot be released.");
        }

        Status = LoyaltyEntryStatus.Released;
    }

    internal void ReserveAgain()
    {
        if (Type != LoyaltyEntryType.Redemption ||
            Status != LoyaltyEntryStatus.Released)
        {
            throw new RewardsDomainException(
                "Redemption cannot be reserved again.");
        }

        Status = LoyaltyEntryStatus.Reserved;
    }
}