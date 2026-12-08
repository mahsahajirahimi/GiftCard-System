using GiftCard.Checkout.Application.Ordering.Abstractions;
using GiftCard.Checkout.Domain.Exceptions;
using GiftCard.Checkout.Domain.Ordering.Aggregates;
using GiftCard.Checkout.Domain.Ordering.Enums;
using GiftCard.Checkout.Domain.Payments.Enums;
using GiftCard.Checkout.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GiftCard.Checkout.Infrastructure.Ordering;

public sealed class EfCancelOrderStore : ICancelOrderStore
{
    private readonly CheckoutDbContext _db;

    public EfCancelOrderStore(CheckoutDbContext db)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
    }

    public async Task<Order?> CancelAsync(
        Guid orderId,
        Guid customerId,
        CancellationToken cancellationToken = default)
    {
        if (orderId == Guid.Empty ||
            customerId == Guid.Empty)
        {
            return null;
        }

        await using var transaction =
            await _db.Database.BeginTransactionAsync(
                cancellationToken);

        var orders = await _db.Orders
            .FromSqlInterpolated(
                $"SELECT * FROM checkout.orders WHERE \"Id\" = {orderId} AND \"CustomerId\" = {customerId} FOR UPDATE")
            .ToListAsync(cancellationToken);

        var order = orders.SingleOrDefault();

        if (order is null)
        {
            return null;
        }

        await _db.Entry(order)
            .Collection(x => x.Items)
            .LoadAsync(cancellationToken);

        if (order.Status == OrderStatus.Cancelled)
        {
            return order;
        }

        var hasPendingPayment = await _db.Payments
            .AnyAsync(
                x => x.OrderId == order.Id &&
                     x.Status == PaymentStatus.Pending,
                cancellationToken);

        if (hasPendingPayment)
        {
            throw new DomainException(
                "Cannot cancel an order while payment is pending.");
        }

        order.Cancel();

        if (order.LoyaltyPointsUsed > 0)
        {
            _db.RewardRedemptionReleaseOutboxMessages.Add(
                RewardRedemptionReleaseOutboxMessage.Create(
                    order.Id,
                    order.CustomerId,
                    order.LoyaltyPointsUsed,
                    DateTimeOffset.UtcNow));
        }

        await _db.SaveChangesAsync(cancellationToken);

        await transaction.CommitAsync(cancellationToken);

        return order;
    }
}