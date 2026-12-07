using GiftCard.Rewards.Domain.Exceptions;
using GiftCard.Rewards.Domain.Loyalty.Entities;
using GiftCard.Rewards.Domain.Loyalty.Enums;
using GiftCard.Rewards.Domain.Loyalty.Policies;

namespace GiftCard.Rewards.Domain.Loyalty.Aggregates;

public sealed class LoyaltyAccount
{
    private readonly List<LoyaltyEntry> _entries = new();

    private LoyaltyAccount()
    {
    }

    public Guid Id { get; private set; }

    public Guid CustomerId { get; private set; }

    public int AvailablePoints { get; private set; }

    public int ReservedPoints { get; private set; }

    public int LifetimeEarnedPoints { get; private set; }

    public int LifetimeRedeemedPoints { get; private set; }

    public IReadOnlyCollection<LoyaltyEntry> Entries =>
        _entries.AsReadOnly();

    public static LoyaltyAccount Create(Guid customerId)
    {
        if (customerId == Guid.Empty)
        {
            throw new RewardsDomainException(
                "Customer ID is required.");
        }

        return new LoyaltyAccount
        {
            Id = Guid.NewGuid(),
            CustomerId = customerId
        };
    }

    public int CreditPaidOrder(
        Guid orderId,
        decimal paidAmountUsd)
    {
        ValidateOrderId(orderId);

        var points = LoyaltyPointsPolicy
            .CalculateEarnedPoints(paidAmountUsd);

        var existing = FindEntry(
            orderId,
            LoyaltyEntryType.Earning);

        if (existing is not null)
        {
            if (existing.Points != points ||
                existing.PaidAmountUsd != paidAmountUsd)
            {
                throw new RewardsDomainException(
                    "Order has conflicting earning details.");
            }

            return 0;
        }

        if (AvailablePoints > int.MaxValue - points ||
            LifetimeEarnedPoints > int.MaxValue - points)
        {
            throw new RewardsDomainException(
                "Loyalty points limit exceeded.");
        }

        _entries.Add(LoyaltyEntry.CreateEarning(
            orderId,
            points,
            paidAmountUsd));

        AvailablePoints += points;
        LifetimeEarnedPoints += points;

        return points;
    }

    public decimal ReserveRedemption(
        Guid orderId,
        int points,
        decimal orderSubtotalUsd)
    {
        ValidateOrderId(orderId);

        if (points <= 0)
        {
            throw new RewardsDomainException(
                "Redemption points must be positive.");
        }

        var maximumPoints = LoyaltyPointsPolicy
            .CalculateMaximumRedeemablePoints(
                orderSubtotalUsd);

        if (points > maximumPoints)
        {
            throw new RewardsDomainException(
                "Redemption exceeds the maximum discount.");
        }

        var existing = FindEntry(
            orderId,
            LoyaltyEntryType.Redemption);

        if (existing is not null)
        {
            if (existing.Points != points)
            {
                throw new RewardsDomainException(
                    "Order has conflicting redemption details.");
            }

            if (existing.Status != LoyaltyEntryStatus.Released)
            {
                return LoyaltyPointsPolicy.CalculateDiscountUsd(
                    points);
            }
        }

        if (AvailablePoints < points)
        {
            throw new RewardsDomainException(
                "Insufficient loyalty points.");
        }

        if (ReservedPoints > int.MaxValue - points)
        {
            throw new RewardsDomainException(
                "Loyalty points limit exceeded.");
        }

        if (existing is null)
        {
            _entries.Add(LoyaltyEntry.CreateReservation(
                orderId,
                points));
        }
        else
        {
            existing.ReserveAgain();
        }

        AvailablePoints -= points;
        ReservedPoints += points;

        return LoyaltyPointsPolicy.CalculateDiscountUsd(
            points);
    }

    public void ConfirmRedemption(Guid orderId)
    {
        ValidateOrderId(orderId);

        var redemption = FindEntry(
            orderId,
            LoyaltyEntryType.Redemption);

        if (redemption is null)
        {
            throw new RewardsDomainException(
                "Redemption does not exist.");
        }

        if (redemption.Status == LoyaltyEntryStatus.Completed)
        {
            return;
        }

        if (redemption.Status != LoyaltyEntryStatus.Reserved)
        {
            throw new RewardsDomainException(
                "Redemption is not reserved.");
        }

        if (LifetimeRedeemedPoints >
            int.MaxValue - redemption.Points)
        {
            throw new RewardsDomainException(
                "Loyalty points limit exceeded.");
        }

        redemption.Confirm();

        ReservedPoints -= redemption.Points;
        LifetimeRedeemedPoints += redemption.Points;
    }

    public void ReleaseRedemption(Guid orderId)
    {
        ValidateOrderId(orderId);

        var redemption = FindEntry(
            orderId,
            LoyaltyEntryType.Redemption);

        if (redemption is null ||
            redemption.Status == LoyaltyEntryStatus.Released)
        {
            return;
        }

        if (redemption.Status == LoyaltyEntryStatus.Completed)
        {
            throw new RewardsDomainException(
                "Completed redemption cannot be released.");
        }

        redemption.Release();

        ReservedPoints -= redemption.Points;
        AvailablePoints += redemption.Points;
    }

    private LoyaltyEntry? FindEntry(
        Guid orderId,
        LoyaltyEntryType type)
    {
        return _entries.FirstOrDefault(x =>
            x.OrderId == orderId &&
            x.Type == type);
    }

    private static void ValidateOrderId(Guid orderId)
    {
        if (orderId == Guid.Empty)
        {
            throw new RewardsDomainException(
                "Order ID is required.");
        }
    }
}