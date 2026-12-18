using GiftCard.Checkout.Application.GiftCards.Abstractions;
using GiftCard.Checkout.Domain.Exceptions;
using GiftCard.Checkout.Domain.GiftCards.Aggregates;
using GiftCard.Checkout.Domain.Ordering.Enums;
using GiftCard.Checkout.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GiftCard.Checkout.Infrastructure.GiftCards;

public sealed class EfGiftCardIssuanceRepository :
    IGiftCardIssuanceRepository
{
    private readonly CheckoutDbContext _db;

    public EfGiftCardIssuanceRepository(
        CheckoutDbContext db)
    {
        _db = db
            ?? throw new ArgumentNullException(nameof(db));
    }

    public async Task<IReadOnlyList<IssuedGiftCard>> IssueAsync(
        Guid orderId,
        DateTimeOffset issuedAtUtc,
        CancellationToken cancellationToken = default)
    {
        if (orderId == Guid.Empty)
        {
            throw new DomainException(
                "Order ID is required.");
        }

        var ownsTransaction =
            _db.Database.CurrentTransaction is null;

        await using var transaction = ownsTransaction
            ? await _db.Database.BeginTransactionAsync(
                cancellationToken)
            : null;

        var orders = await _db.Orders
            .FromSqlInterpolated(
                $"SELECT * FROM checkout.orders WHERE \"Id\" = {orderId} FOR UPDATE")
            .AsTracking()
            .ToListAsync(cancellationToken);

        var order = orders.SingleOrDefault();

        if (order is null)
        {
            throw new KeyNotFoundException(
                "Order not found.");
        }

        await _db.Entry(order)
            .Collection(x => x.Items)
            .LoadAsync(cancellationToken);

        if (order.Status != OrderStatus.Paid &&
            order.Status != OrderStatus.Fulfilled)
        {
            throw new DomainException(
                "Gift cards can only be issued for paid orders.");
        }

        var existing = await _db.IssuedGiftCards
            .Where(x => x.OrderId == orderId)
            .OrderBy(x => x.OrderItemId)
            .ThenBy(x => x.UnitNumber)
            .ToListAsync(cancellationToken);

        var expectedCount = order.Items
            .Sum(x => x.Quantity);

        if (existing.Count > 0)
        {
            if (existing.Count != expectedCount)
            {
                throw new InvalidOperationException(
                    "Gift card issuance is incomplete.");
            }

            // Older paid orders may already have cards without being marked
            // fulfilled. Repair that state without issuing duplicate cards.
            if (order.Status == OrderStatus.Paid)
            {
                order.Fulfill();
                await _db.SaveChangesAsync(cancellationToken);
            }

            if (transaction is not null)
            {
                await transaction.CommitAsync(cancellationToken);
            }

            return existing;
        }

        if (order.Status == OrderStatus.Fulfilled)
        {
            throw new InvalidOperationException(
                "Fulfilled order has no issued gift cards.");
        }

        var expiresAtUtc = issuedAtUtc.AddYears(1);

        var cards = new List<IssuedGiftCard>();

        foreach (var item in order.Items)
        {
            for (var unitNumber = 1;
                 unitNumber <= item.Quantity;
                 unitNumber++)
            {
                cards.Add(IssuedGiftCard.Issue(
                    order.Id,
                    item.Id,
                    unitNumber,
                    item.FaceValueUsd,
                    order.Status,
                    issuedAtUtc,
                    expiresAtUtc));
            }
        }

        await _db.IssuedGiftCards.AddRangeAsync(
            cards,
            cancellationToken);

        // Fulfilled means all purchased cards have been issued, not that
        // the customer has opened their codes. Delivery is tracked per card.
        order.Fulfill();

        await _db.SaveChangesAsync(cancellationToken);

        if (transaction is not null)
        {
            await transaction.CommitAsync(
                cancellationToken);
        }

        return cards;
    }
}