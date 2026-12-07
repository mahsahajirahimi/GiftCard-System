using GiftCard.Rewards.Domain.Exceptions;

namespace GiftCard.Rewards.Domain.Loyalty.Policies;

public static class LoyaltyPointsPolicy
{
    public const decimal DollarsPerEarnedPoint = 1m;
    public const decimal DollarsPerRedeemedPoint = 0.10m;
    public const decimal MaximumDiscountRate = 0.20m;

    public static int CalculateEarnedPoints(
        decimal paidAmountUsd)
    {
        ValidateAmount(paidAmountUsd, false);

        if (paidAmountUsd > int.MaxValue)
        {
            throw new RewardsDomainException(
                "Paid amount is too large.");
        }

        return (int)decimal.Floor(
            paidAmountUsd / DollarsPerEarnedPoint);
    }

    public static decimal CalculateDiscountUsd(
        int points)
    {
        if (points < 0)
        {
            throw new RewardsDomainException(
                "Points cannot be negative.");
        }

        return points * DollarsPerRedeemedPoint;
    }

    public static int CalculateMaximumRedeemablePoints(
        decimal orderSubtotalUsd)
    {
        ValidateAmount(orderSubtotalUsd, true);

        var maximumDiscount =
            orderSubtotalUsd * MaximumDiscountRate;

        var maximumPoints = decimal.Floor(
            maximumDiscount / DollarsPerRedeemedPoint);

        return maximumPoints > int.MaxValue
            ? int.MaxValue
            : (int)maximumPoints;
    }

    private static void ValidateAmount(
        decimal amountUsd,
        bool mustBePositive)
    {
        if (amountUsd < 0 ||
            (mustBePositive && amountUsd == 0) ||
            decimal.Round(amountUsd, 2) != amountUsd)
        {
            throw new RewardsDomainException(
                "Invalid USD amount.");
        }
    }
}