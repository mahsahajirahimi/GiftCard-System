using GiftCard.Checkout.Domain.Exceptions;
using GiftCard.Checkout.Domain.Ordering.Aggregates;
using GiftCard.Checkout.Domain.Ordering.Entities;
using Xunit;

namespace GiftCard.Checkout.Domain.Tests.Ordering;

public sealed class OrderLoyaltyDiscountTests
{
    [Fact]
    public void NewOrder_ShouldHaveNoLoyaltyDiscount()
    {
        var order = CreateOrder();

        Assert.Equal(0, order.LoyaltyPointsUsed);
        Assert.Equal(0m, order.LoyaltyDiscountUsd);
        Assert.Equal(0m, order.DiscountUsd);
        Assert.Equal(100m, order.SubtotalUsd);
        Assert.Equal(100m, order.TotalUsd);
    }

    [Fact]
    public void ApplyLoyaltyDiscount_ShouldReduceOrderTotal()
    {
        var order = CreateOrder();

        order.ApplyLoyaltyDiscount(50, 5m);

        Assert.Equal(50, order.LoyaltyPointsUsed);
        Assert.Equal(5m, order.LoyaltyDiscountUsd);
        Assert.Equal(5m, order.DiscountUsd);
        Assert.Equal(95m, order.TotalUsd);
    }

    [Fact]
    public void LoyaltyDiscount_ShouldPreserveExistingDiscount()
    {
        var order = CreateOrder(2m);

        order.ApplyLoyaltyDiscount(50, 5m);

        Assert.Equal(100m, order.SubtotalUsd);
        Assert.Equal(50, order.LoyaltyPointsUsed);
        Assert.Equal(5m, order.LoyaltyDiscountUsd);
        Assert.Equal(7m, order.DiscountUsd);
        Assert.Equal(93m, order.TotalUsd);
    }

    [Fact]
    public void ApplyingSameLoyaltyDiscountTwice_ShouldBeIdempotent()
    {
        var order = CreateOrder();

        order.ApplyLoyaltyDiscount(50, 5m);
        order.ApplyLoyaltyDiscount(50, 5m);

        Assert.Equal(50, order.LoyaltyPointsUsed);
        Assert.Equal(5m, order.LoyaltyDiscountUsd);
        Assert.Equal(5m, order.DiscountUsd);
        Assert.Equal(95m, order.TotalUsd);
    }

    [Fact]
    public void ApplyingDifferentDiscountTwice_ShouldThrow()
    {
        var order = CreateOrder();

        order.ApplyLoyaltyDiscount(50, 5m);

        Assert.Throws<DomainException>(
            () => order.ApplyLoyaltyDiscount(60, 6m));

        Assert.Equal(50, order.LoyaltyPointsUsed);
        Assert.Equal(95m, order.TotalUsd);
    }

    [Fact]
    public void ZeroPoints_ShouldBeRejected()
    {
        var order = CreateOrder();

        Assert.Throws<DomainException>(
            () => order.ApplyLoyaltyDiscount(0, 5m));

        Assert.Equal(100m, order.TotalUsd);
    }

    [Fact]
    public void InvalidCurrencyPrecision_ShouldBeRejected()
    {
        var order = CreateOrder();

        Assert.Throws<DomainException>(
            () => order.ApplyLoyaltyDiscount(50, 5.001m));

        Assert.Equal(0, order.LoyaltyPointsUsed);
    }

    [Fact]
    public void DiscountCoveringEntirePayment_ShouldBeRejected()
    {
        var order = CreateOrder();

        Assert.Throws<DomainException>(
            () => order.ApplyLoyaltyDiscount(1000, 100m));

        Assert.Equal(100m, order.TotalUsd);
    }

    [Fact]
    public void PaidOrder_ShouldRejectNewLoyaltyDiscount()
    {
        var order = CreateOrder();

        order.MarkPaid();

        Assert.Throws<DomainException>(
            () => order.ApplyLoyaltyDiscount(50, 5m));

        Assert.Equal(0, order.LoyaltyPointsUsed);
        Assert.Equal(100m, order.TotalUsd);
    }

    private static Order CreateOrder(
        decimal existingDiscount = 0m)
    {
        var item = new OrderItem(
            Guid.NewGuid(),
            "Digital Gift Card",
            2,
            50m,
            50m);

        return Order.Place(
            Guid.NewGuid(),
            new[] { item },
            existingDiscount);
    }
}