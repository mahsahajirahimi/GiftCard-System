using GiftCard.Checkout.Domain.Exceptions;
using GiftCard.Checkout.Domain.GiftCards.Aggregates;
using GiftCard.Checkout.Domain.GiftCards.Enums;
using GiftCard.Checkout.Domain.Ordering.Enums;

namespace GiftCard.Checkout.Domain.Tests.GiftCards;

public sealed class IssuedGiftCardTests
{
    private static readonly DateTimeOffset IssuedAt =
        new(2026, 12, 7, 10, 0, 0, TimeSpan.Zero);

    private static readonly DateTimeOffset ExpiresAt =
        IssuedAt.AddYears(1);

    [Fact]
    public void PaidOrder_ShouldAllowIssuance()
    {
        var card = CreateCard();

        Assert.NotEqual(Guid.Empty, card.Id);
        Assert.Equal(GiftCardStatus.Issued, card.Status);
        Assert.Equal(25m, card.FaceValueUsd);
        Assert.NotEmpty(card.Code);
        Assert.Null(card.DeliveredAtUtc);
    }

    [Theory]
    [InlineData(OrderStatus.PendingPayment)]
    [InlineData(OrderStatus.PaymentFailed)]
    [InlineData(OrderStatus.Cancelled)]
    public void UnpaidOrder_ShouldRejectIssuance(
        OrderStatus status)
    {
        Assert.Throws<DomainException>(() =>
            CreateCard(status));
    }

    [Fact]
    public void DifferentCards_ShouldHaveDifferentCodes()
    {
        var first = CreateCard();
        var second = CreateCard();

        Assert.NotEqual(first.Id, second.Id);
        Assert.NotEqual(first.Code, second.Code);
    }

    [Fact]
    public void Delivery_ShouldChangeStatus()
    {
        var card = CreateCard();
        var deliveredAt = IssuedAt.AddMinutes(5);

        card.MarkDelivered(deliveredAt);

        Assert.Equal(GiftCardStatus.Delivered, card.Status);
        Assert.Equal(deliveredAt, card.DeliveredAtUtc);
    }

    [Fact]
    public void RepeatedDelivery_ShouldKeepOriginalTimestamp()
    {
        var card = CreateCard();
        var firstDelivery = IssuedAt.AddMinutes(5);

        card.MarkDelivered(firstDelivery);
        card.MarkDelivered(IssuedAt.AddMinutes(10));

        Assert.Equal(firstDelivery, card.DeliveredAtUtc);
    }

    [Fact]
    public void DeliveryAfterExpiration_ShouldFail()
    {
        var card = CreateCard();

        Assert.Throws<DomainException>(() =>
            card.MarkDelivered(ExpiresAt.AddSeconds(1)));
    }

    [Fact]
    public void DeliveryBeforeIssuance_ShouldFail()
    {
        var card = CreateCard();

        Assert.Throws<DomainException>(() =>
            card.MarkDelivered(IssuedAt.AddMinutes(-1)));
    }

    [Fact]
    public void Expiration_ShouldChangeStatus()
    {
        var card = CreateCard();

        card.Expire(ExpiresAt);

        Assert.Equal(GiftCardStatus.Expired, card.Status);
    }

    [Fact]
    public void PrematureExpiration_ShouldFail()
    {
        var card = CreateCard();

        Assert.Throws<DomainException>(() =>
            card.Expire(ExpiresAt.AddMinutes(-1)));
    }

    [Fact]
    public void ExpiredCard_CannotBeDelivered()
    {
        var card = CreateCard();

        card.Expire(ExpiresAt);

        Assert.Throws<DomainException>(() =>
            card.MarkDelivered(ExpiresAt.AddDays(1)));
    }

    [Fact]
    public void InvalidFaceValue_ShouldFail()
    {
        Assert.Throws<DomainException>(() =>
            IssuedGiftCard.Issue(
                Guid.NewGuid(),
                Guid.NewGuid(),
                1,
                0,
                OrderStatus.Paid,
                IssuedAt,
                ExpiresAt));
    }

    private static IssuedGiftCard CreateCard(
        OrderStatus status = OrderStatus.Paid)
    {
        return IssuedGiftCard.Issue(
            Guid.NewGuid(),
            Guid.NewGuid(),
            1,
            25m,
            status,
            IssuedAt,
            ExpiresAt);
    }
}