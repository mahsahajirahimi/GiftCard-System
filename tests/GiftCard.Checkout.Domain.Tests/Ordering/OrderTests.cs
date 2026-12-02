
using GiftCard.Checkout.Domain.Exceptions;
using GiftCard.Checkout.Domain.Ordering.Aggregates;
using GiftCard.Checkout.Domain.Ordering.Entities;
using GiftCard.Checkout.Domain.Ordering.Enums;
using Xunit;

namespace GiftCard.Checkout.Domain.Tests.Ordering;

public class OrderTests
{
    private static OrderItem CreateItem(
        int quantity = 1,
        decimal price = 25m)
    {
        return new OrderItem(
            Guid.NewGuid(),
            "Gift Card",
            quantity,
            price,
            25m);
    }

    private static Order CreateOrder()
    {
        return Order.Place(
            Guid.NewGuid(),
            new[] { CreateItem() });
    }

    [Fact]
    public void Place_ShouldCreatePendingOrder()
    {
        var order = CreateOrder();

        Assert.Equal(
            OrderStatus.PendingPayment,
            order.Status);

        Assert.Equal(25m, order.TotalUsd);
    }

    [Fact]
    public void Place_ShouldRejectEmptyOrder()
    {
        Assert.Throws<DomainException>(() =>
            Order.Place(
                Guid.NewGuid(),
                Array.Empty<OrderItem>()));
    }

    [Fact]
    public void Place_ShouldCalculateTotalCorrectly()
    {
        var order = Order.Place(
            Guid.NewGuid(),
            new[] { CreateItem(2, 25m) },
            discountUsd: 10m);

        Assert.Equal(50m, order.SubtotalUsd);
        Assert.Equal(10m, order.DiscountUsd);
        Assert.Equal(40m, order.TotalUsd);
    }

    [Fact]
    public void Place_ShouldRejectExcessiveDiscount()
    {
        Assert.Throws<DomainException>(() =>
            Order.Place(
                Guid.NewGuid(),
                new[] { CreateItem() },
                discountUsd: 30m));
    }

    [Fact]
    public void Place_ShouldPreserveItemSnapshot()
    {
        var items = new List<OrderItem>
        {
            CreateItem(2, 15m)
        };

        var order = Order.Place(
            Guid.NewGuid(),
            items);

        items.Clear();

        Assert.Single(order.Items);
        Assert.Equal(30m, order.SubtotalUsd);
        Assert.Equal(30m, order.TotalUsd);
    }

    [Fact]
    public void MarkPaid_ShouldChangeStatus()
    {
        var order = CreateOrder();

        order.MarkPaid();

        Assert.Equal(
            OrderStatus.Paid,
            order.Status);
    }

    [Fact]
    public void Fulfill_ShouldRejectUnpaidOrder()
    {
        var order = CreateOrder();

        Assert.Throws<DomainException>(() =>
            order.Fulfill());
    }

    [Fact]
    public void Fulfill_ShouldSucceedAfterPayment()
    {
        var order = CreateOrder();

        order.MarkPaid();
        order.Fulfill();

        Assert.Equal(
            OrderStatus.Fulfilled,
            order.Status);
    }

    [Fact]
    public void FailedPayment_ShouldAllowRetry()
    {
        var order = CreateOrder();

        order.MarkPaymentFailed();

        Assert.Equal(
            OrderStatus.PaymentFailed,
            order.Status);

        order.RetryPayment();
        order.MarkPaid();

        Assert.Equal(
            OrderStatus.Paid,
            order.Status);
    }

    [Fact]
    public void CancelledOrder_CannotBePaid()
    {
        var order = CreateOrder();

        order.Cancel();

        Assert.Throws<DomainException>(() =>
            order.MarkPaid());
    }

    [Fact]
    public void DuplicateFulfillment_ShouldBeSafe()
    {
        var order = CreateOrder();

        order.MarkPaid();
        order.Fulfill();
        order.Fulfill();

        Assert.Equal(
            OrderStatus.Fulfilled,
            order.Status);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void OrderItem_ShouldRejectInvalidQuantity(
        int quantity)
    {
        Assert.Throws<DomainException>(() =>
            CreateItem(quantity));
    }

    [Fact]
    public void PaidOrder_CannotBeCancelled()
    {
        var order = CreateOrder();

        order.MarkPaid();

        Assert.Throws<DomainException>(() =>
            order.Cancel());
    }

    [Fact]
    public void OrderItem_ShouldRejectInvalidPrice()
    {
        Assert.Throws<DomainException>(() =>
            CreateItem(price: -5m));
    }

    [Fact]
    public void MarkPaid_ShouldBeIdempotent()
    {
        var order = CreateOrder();

        order.MarkPaid();
        order.MarkPaid();

        Assert.Equal(OrderStatus.Paid, order.Status);
    }
}
