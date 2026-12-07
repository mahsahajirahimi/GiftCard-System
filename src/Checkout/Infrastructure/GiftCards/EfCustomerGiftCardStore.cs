using GiftCard.Checkout.Application.GiftCards.Abstractions;
using GiftCard.Checkout.Application.GiftCards.Models;
using GiftCard.Checkout.Domain.GiftCards.Aggregates;
using GiftCard.Checkout.Domain.GiftCards.Enums;
using GiftCard.Checkout.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GiftCard.Checkout.Infrastructure.GiftCards;

public sealed class EfCustomerGiftCardStore :
    ICustomerGiftCardStore
{
    private readonly CheckoutDbContext _db;

    public EfCustomerGiftCardStore(CheckoutDbContext db)
    {
        _db = db
            ?? throw new ArgumentNullException(nameof(db));
    }

    public async Task<IReadOnlyList<CustomerGiftCardView>> ListAsync(
        Guid customerId,
        DateTimeOffset nowUtc,
        CancellationToken cancellationToken = default)
    {
        var cards = await _db.IssuedGiftCards
            .Where(card => _db.Orders.Any(order =>
                order.Id == card.OrderId &&
                order.CustomerId == customerId))
            .OrderByDescending(card => card.IssuedAtUtc)
            .ThenBy(card => card.OrderItemId)
            .ThenBy(card => card.UnitNumber)
            .ToListAsync(cancellationToken);

        var hasChanges = false;

        foreach (var card in cards)
        {
            if (card.Status == GiftCardStatus.Expired ||
                nowUtc < card.ExpiresAtUtc)
            {
                continue;
            }

            card.Expire(nowUtc);
            hasChanges = true;
        }

        if (hasChanges)
        {
            await _db.SaveChangesAsync(cancellationToken);
        }

        return cards
            .Select(ToView)
            .ToArray();
    }

    public async Task<RevealedGiftCardView?> RevealAsync(
        Guid customerId,
        Guid giftCardId,
        DateTimeOffset nowUtc,
        CancellationToken cancellationToken = default)
    {
        await using var transaction =
            await _db.Database.BeginTransactionAsync(
                cancellationToken);

        var cards = await _db.IssuedGiftCards
            .FromSqlInterpolated(
                $"SELECT g.* FROM checkout.issued_gift_cards AS g INNER JOIN checkout.orders AS o ON o.\"Id\" = g.\"OrderId\" WHERE g.\"Id\" = {giftCardId} AND o.\"CustomerId\" = {customerId} FOR UPDATE OF g")
            .AsTracking()
            .ToListAsync(cancellationToken);

        var card = cards.SingleOrDefault();

        if (card is null)
        {
            return null;
        }

        if (card.Status == GiftCardStatus.Expired ||
            nowUtc >= card.ExpiresAtUtc)
        {
            if (card.Status != GiftCardStatus.Expired)
            {
                card.Expire(nowUtc);

                await _db.SaveChangesAsync(
                    cancellationToken);
            }

            await transaction.CommitAsync(
                cancellationToken);

            return new RevealedGiftCardView(
                ToView(card),
                null);
        }

        card.MarkDelivered(nowUtc);

        await _db.SaveChangesAsync(cancellationToken);

        await transaction.CommitAsync(cancellationToken);

        return new RevealedGiftCardView(
            ToView(card),
            card.Code);
    }

    private static CustomerGiftCardView ToView(
        IssuedGiftCard card)
    {
        return new CustomerGiftCardView(
            card.Id,
            card.OrderId,
            card.OrderItemId,
            card.UnitNumber,
            card.FaceValueUsd,
            card.Status,
            card.IssuedAtUtc,
            card.ExpiresAtUtc,
            card.DeliveredAtUtc);
    }
}