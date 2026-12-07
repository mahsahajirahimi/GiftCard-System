using GiftCard.Rewards.Domain.Exceptions;
using GiftCard.Rewards.Domain.Loyalty.Aggregates;
using GiftCard.Rewards.Domain.Loyalty.Enums;
using GiftCard.Rewards.Domain.Loyalty.Policies;
using Xunit;

namespace GiftCard.Rewards.Domain.Tests.Loyalty;

public sealed class LoyaltyAccountTests
{
    [Fact]
    public void Create_ShouldInitializeEmptyAccount()
    {
        var account = CreateAccount();

        Assert.NotEqual(Guid.Empty, account.Id);
        Assert.Equal(0, account.AvailablePoints);
        Assert.Equal(0, account.ReservedPoints);
        Assert.Equal(0, account.LifetimeEarnedPoints);
        Assert.Empty(account.Entries);
    }

    [Fact]
    public void Create_WithInvalidCustomer_ShouldFail()
    {
        Assert.Throws<RewardsDomainException>(
            () => LoyaltyAccount.Create(Guid.Empty));
    }

    [Fact]
    public void CreditPaidOrder_ShouldEarnWholeDollarPoints()
    {
        var account = CreateAccount();

        var earned = account.CreditPaidOrder(
            Guid.NewGuid(),
            25.99m);

        Assert.Equal(25, earned);
        Assert.Equal(25, account.AvailablePoints);
        Assert.Equal(25, account.LifetimeEarnedPoints);

        var entry = Assert.Single(account.Entries);

        Assert.Equal(LoyaltyEntryType.Earning, entry.Type);
        Assert.Equal(LoyaltyEntryStatus.Completed, entry.Status);
        Assert.Equal(25.99m, entry.PaidAmountUsd);
        Assert.Equal(25, entry.Points);
    }

    [Fact]
    public void RepeatedEarning_ShouldNotDuplicatePoints()
    {
        var account = CreateAccount();
        var orderId = Guid.NewGuid();

        var first = account.CreditPaidOrder(
            orderId,
            100m);

        var second = account.CreditPaidOrder(
            orderId,
            100m);

        Assert.Equal(100, first);
        Assert.Equal(0, second);
        Assert.Equal(100, account.AvailablePoints);
        Assert.Single(account.Entries);
    }

    [Fact]
    public void ConflictingRepeatedEarning_ShouldFail()
    {
        var account = CreateAccount();
        var orderId = Guid.NewGuid();

        account.CreditPaidOrder(orderId, 100m);

        Assert.Throws<RewardsDomainException>(
            () => account.CreditPaidOrder(
                orderId,
                200m));

        Assert.Equal(100, account.AvailablePoints);
    }

    [Fact]
    public void ZeroPaidAmount_ShouldEarnZeroPoints()
    {
        var account = CreateAccount();

        var earned = account.CreditPaidOrder(
            Guid.NewGuid(),
            0m);

        Assert.Equal(0, earned);
        Assert.Equal(0, account.AvailablePoints);
        Assert.Single(account.Entries);
    }

    [Fact]
    public void InvalidPaidAmount_ShouldFail()
    {
        var account = CreateAccount();

        Assert.Throws<RewardsDomainException>(
            () => account.CreditPaidOrder(
                Guid.NewGuid(),
                -10m));

        Assert.Throws<RewardsDomainException>(
            () => account.CreditPaidOrder(
                Guid.NewGuid(),
                10.123m));
    }

    [Fact]
    public void ReserveRedemption_ShouldMovePointsToReserved()
    {
        var account = CreateAccount();

        account.CreditPaidOrder(
            Guid.NewGuid(),
            100m);

        var orderId = Guid.NewGuid();

        var discount = account.ReserveRedemption(
            orderId,
            50,
            100m);

        Assert.Equal(5m, discount);
        Assert.Equal(50, account.AvailablePoints);
        Assert.Equal(50, account.ReservedPoints);

        var redemption = Assert.Single(
            account.Entries,
            x => x.Type == LoyaltyEntryType.Redemption);

        Assert.Equal(
            LoyaltyEntryStatus.Reserved,
            redemption.Status);
    }

    [Fact]
    public void RepeatedReservation_ShouldBeIdempotent()
    {
        var account = CreateAccount();

        account.CreditPaidOrder(
            Guid.NewGuid(),
            100m);

        var orderId = Guid.NewGuid();

        account.ReserveRedemption(
            orderId,
            50,
            100m);

        var discount = account.ReserveRedemption(
            orderId,
            50,
            100m);

        Assert.Equal(5m, discount);
        Assert.Equal(50, account.AvailablePoints);
        Assert.Equal(50, account.ReservedPoints);

        Assert.Single(
            account.Entries,
            x => x.Type == LoyaltyEntryType.Redemption);
    }

    [Fact]
    public void InsufficientPoints_ShouldRejectRedemption()
    {
        var account = CreateAccount();

        account.CreditPaidOrder(
            Guid.NewGuid(),
            20m);

        Assert.Throws<RewardsDomainException>(
            () => account.ReserveRedemption(
                Guid.NewGuid(),
                30,
                100m));

        Assert.Equal(20, account.AvailablePoints);
        Assert.Equal(0, account.ReservedPoints);
    }

    [Fact]
    public void DiscountAboveTwentyPercent_ShouldFail()
    {
        var account = CreateAccount();

        account.CreditPaidOrder(
            Guid.NewGuid(),
            100m);

        Assert.Throws<RewardsDomainException>(
            () => account.ReserveRedemption(
                Guid.NewGuid(),
                50,
                20m));

        Assert.Equal(100, account.AvailablePoints);
    }

    [Fact]
    public void ConfirmRedemption_ShouldConsumeReservedPoints()
    {
        var account = CreateAccount();

        account.CreditPaidOrder(
            Guid.NewGuid(),
            100m);

        var orderId = Guid.NewGuid();

        account.ReserveRedemption(
            orderId,
            50,
            100m);

        account.ConfirmRedemption(orderId);
        account.ConfirmRedemption(orderId);

        Assert.Equal(50, account.AvailablePoints);
        Assert.Equal(0, account.ReservedPoints);
        Assert.Equal(50, account.LifetimeRedeemedPoints);

        var redemption = Assert.Single(
            account.Entries,
            x => x.Type == LoyaltyEntryType.Redemption);

        Assert.Equal(
            LoyaltyEntryStatus.Completed,
            redemption.Status);
    }

    [Fact]
    public void ReleaseRedemption_ShouldRestoreAvailablePoints()
    {
        var account = CreateAccount();

        account.CreditPaidOrder(
            Guid.NewGuid(),
            100m);

        var orderId = Guid.NewGuid();

        account.ReserveRedemption(
            orderId,
            50,
            100m);

        account.ReleaseRedemption(orderId);
        account.ReleaseRedemption(orderId);

        Assert.Equal(100, account.AvailablePoints);
        Assert.Equal(0, account.ReservedPoints);
        Assert.Equal(0, account.LifetimeRedeemedPoints);
    }

    [Fact]
    public void ReleasedRedemption_CanBeReservedAgain()
    {
        var account = CreateAccount();

        account.CreditPaidOrder(
            Guid.NewGuid(),
            100m);

        var orderId = Guid.NewGuid();

        account.ReserveRedemption(
            orderId,
            50,
            100m);

        account.ReleaseRedemption(orderId);

        var discount = account.ReserveRedemption(
            orderId,
            50,
            100m);

        Assert.Equal(5m, discount);
        Assert.Equal(50, account.AvailablePoints);
        Assert.Equal(50, account.ReservedPoints);

        Assert.Single(
            account.Entries,
            x => x.Type == LoyaltyEntryType.Redemption);
    }

    [Fact]
    public void ReleasedRedemption_CannotBeConfirmed()
    {
        var account = CreateAccount();

        account.CreditPaidOrder(
            Guid.NewGuid(),
            100m);

        var orderId = Guid.NewGuid();

        account.ReserveRedemption(
            orderId,
            50,
            100m);

        account.ReleaseRedemption(orderId);

        Assert.Throws<RewardsDomainException>(
            () => account.ConfirmRedemption(orderId));
    }

    [Fact]
    public void CompletedRedemption_CannotBeReleased()
    {
        var account = CreateAccount();

        account.CreditPaidOrder(
            Guid.NewGuid(),
            100m);

        var orderId = Guid.NewGuid();

        account.ReserveRedemption(
            orderId,
            50,
            100m);

        account.ConfirmRedemption(orderId);

        Assert.Throws<RewardsDomainException>(
            () => account.ReleaseRedemption(orderId));
    }

    [Fact]
    public void MaximumDiscount_ShouldUseTwentyPercentCap()
    {
        var maximum = LoyaltyPointsPolicy
            .CalculateMaximumRedeemablePoints(25m);

        Assert.Equal(50, maximum);

        Assert.Equal(
            5m,
            LoyaltyPointsPolicy.CalculateDiscountUsd(maximum));
    }

    private static LoyaltyAccount CreateAccount()
    {
        return LoyaltyAccount.Create(Guid.NewGuid());
    }
}