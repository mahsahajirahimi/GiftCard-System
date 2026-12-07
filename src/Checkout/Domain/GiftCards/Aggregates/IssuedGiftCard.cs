using System.Security.Cryptography;
using GiftCard.Checkout.Domain.Exceptions;
using GiftCard.Checkout.Domain.GiftCards.Enums;
using GiftCard.Checkout.Domain.Ordering.Enums;

namespace GiftCard.Checkout.Domain.GiftCards.Aggregates;

public sealed class IssuedGiftCard
{
    private IssuedGiftCard()
    {
    }

    public Guid Id { get; private set; }

    public Guid OrderId { get; private set; }

    public Guid OrderItemId { get; private set; }

    public int UnitNumber { get; private set; }

    public string Code { get; private set; } = null!;

    public decimal FaceValueUsd { get; private set; }

    public GiftCardStatus Status { get; private set; }

    public DateTimeOffset IssuedAtUtc { get; private set; }

    public DateTimeOffset ExpiresAtUtc { get; private set; }

    public DateTimeOffset? DeliveredAtUtc { get; private set; }

    public static IssuedGiftCard Issue(
        Guid orderId,
        Guid orderItemId,
        int unitNumber,
        decimal faceValueUsd,
        OrderStatus orderStatus,
        DateTimeOffset issuedAtUtc,
        DateTimeOffset expiresAtUtc)
    {
        if (orderStatus != OrderStatus.Paid)
        {
            throw new DomainException(
                "Gift cards can only be issued for paid orders.");
        }

        if (orderId == Guid.Empty)
        {
            throw new DomainException(
                "Order ID is required.");
        }

        if (orderItemId == Guid.Empty)
        {
            throw new DomainException(
                "Order item ID is required.");
        }

        if (unitNumber <= 0)
        {
            throw new DomainException(
                "Unit number must be positive.");
        }

        if (faceValueUsd <= 0)
        {
            throw new DomainException(
                "Gift card face value must be positive.");
        }

        if (expiresAtUtc <= issuedAtUtc)
        {
            throw new DomainException(
                "Expiration must be after issuance.");
        }

        return new IssuedGiftCard
        {
            Id = Guid.NewGuid(),
            OrderId = orderId,
            OrderItemId = orderItemId,
            UnitNumber = unitNumber,
            Code = Convert.ToHexString(
                RandomNumberGenerator.GetBytes(16)),
            FaceValueUsd = faceValueUsd,
            Status = GiftCardStatus.Issued,
            IssuedAtUtc = issuedAtUtc,
            ExpiresAtUtc = expiresAtUtc
        };
    }

    public void MarkDelivered(DateTimeOffset deliveredAtUtc)
    {
        if (Status == GiftCardStatus.Expired ||
            deliveredAtUtc >= ExpiresAtUtc)
        {
            throw new DomainException(
                "Expired gift cards cannot be delivered.");
        }

        if (Status == GiftCardStatus.Delivered)
            return;

        if (deliveredAtUtc < IssuedAtUtc)
        {
            throw new DomainException(
                "Delivery cannot precede issuance.");
        }

        Status = GiftCardStatus.Delivered;
        DeliveredAtUtc = deliveredAtUtc;
    }

    public void Expire(DateTimeOffset nowUtc)
    {
        if (Status == GiftCardStatus.Expired)
            return;

        if (nowUtc < ExpiresAtUtc)
        {
            throw new DomainException(
                "Gift card has not reached its expiration date.");
        }

        Status = GiftCardStatus.Expired;
    }
}