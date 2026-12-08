using GiftCard.Checkout.Application.GiftCards.Abstractions;
using GiftCard.Checkout.Application.Payments.Abstractions;
using GiftCard.Checkout.Application.Payments.Models;
using GiftCard.Checkout.Domain.Ordering.Enums;
using GiftCard.Checkout.Domain.Payments.Aggregates;
using GiftCard.Checkout.Domain.Payments.Enums;
using GiftCard.Checkout.Infrastructure.GiftCards;
using GiftCard.Checkout.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace GiftCard.Checkout.Infrastructure.Payments;

public sealed class EfPaymentAttemptStore : IPaymentAttemptStore
{
    private readonly CheckoutDbContext _db;
    private readonly IGiftCardIssuanceRepository _giftCards;

    public EfPaymentAttemptStore(CheckoutDbContext db)
        : this(db, new EfGiftCardIssuanceRepository(db))
    {
    }

    public EfPaymentAttemptStore(
        CheckoutDbContext db,
        IGiftCardIssuanceRepository giftCards)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));

        _giftCards = giftCards
            ?? throw new ArgumentNullException(nameof(giftCards));
    }

    public async Task<PaymentAttemptSnapshot> ReserveAsync(
        Guid orderId,
        Guid customerId,
        Guid idempotencyKey,
        CancellationToken cancellationToken = default)
    {
        if (orderId == Guid.Empty ||
            customerId == Guid.Empty)
        {
            throw new KeyNotFoundException(
                "Order not found.");
        }

        if (idempotencyKey == Guid.Empty)
        {
            throw new ArgumentException(
                "Idempotency key is required.",
                nameof(idempotencyKey));
        }

        var key = idempotencyKey.ToString("N");

        var order = await _db.Orders
            .AsNoTracking()
            .SingleOrDefaultAsync(
                x => x.Id == orderId &&
                     x.CustomerId == customerId,
                cancellationToken);

        if (order is null)
        {
            throw new KeyNotFoundException(
                "Order not found.");
        }

        var existingPayment = await _db.Payments
            .AsNoTracking()
            .SingleOrDefaultAsync(
                x => x.OrderId == orderId &&
                     x.IdempotencyKey == key,
                cancellationToken);

        if (existingPayment is not null)
        {
            return ToSnapshot(
                existingPayment,
                order.Status,
                false);
        }

        if (order.Status != OrderStatus.PendingPayment &&
            order.Status != OrderStatus.PaymentFailed)
        {
            throw new InvalidOperationException(
                "Order is not eligible for payment.");
        }

        var hasPendingPayment = await _db.Payments
            .AnyAsync(
                x => x.OrderId == orderId &&
                     x.Status == PaymentStatus.Pending,
                cancellationToken);

        if (hasPendingPayment)
        {
            throw new InvalidOperationException(
                "Another payment attempt is still pending.");
        }

        var payment = Payment.Start(
            order.Id,
            order.TotalUsd,
            key);

        await _db.Payments.AddAsync(
            payment,
            cancellationToken);

        try
        {
            await _db.SaveChangesAsync(cancellationToken);

            return ToSnapshot(
                payment,
                order.Status,
                true);
        }
        catch (DbUpdateException ex)
            when (ex.InnerException is PostgresException
            {
                SqlState: PostgresErrorCodes.UniqueViolation
            })
        {
            _db.Entry(payment).State = EntityState.Detached;

            var savedPayment = await _db.Payments
                .AsNoTracking()
                .SingleOrDefaultAsync(
                    x => x.OrderId == orderId &&
                         x.IdempotencyKey == key,
                    cancellationToken);

            if (savedPayment is not null)
            {
                var currentStatus = await _db.Orders
                    .AsNoTracking()
                    .Where(x => x.Id == orderId)
                    .Select(x => x.Status)
                    .SingleAsync(cancellationToken);

                return ToSnapshot(
                    savedPayment,
                    currentStatus,
                    false);
            }

            throw new InvalidOperationException(
                "Another payment attempt already exists.",
                ex);
        }
    }

    public async Task<PaymentAttemptSnapshot> CompleteAsync(
        Guid orderId,
        Guid paymentId,
        PaymentGatewayResult gatewayResult,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(gatewayResult);

        await using var transaction =
            await _db.Database.BeginTransactionAsync(
                cancellationToken);

        var orders = await _db.Orders
            .FromSqlInterpolated(
                $"SELECT * FROM checkout.orders WHERE \"Id\" = {orderId} FOR UPDATE")
            .ToListAsync(cancellationToken);

        var order = orders.SingleOrDefault();

        if (order is null)
        {
            throw new KeyNotFoundException(
                "Order not found.");
        }

        var payments = await _db.Payments
            .FromSqlInterpolated(
                $"SELECT * FROM checkout.payments WHERE \"Id\" = {paymentId} AND \"OrderId\" = {orderId} FOR UPDATE")
            .ToListAsync(cancellationToken);

        var payment = payments.SingleOrDefault();

        if (payment is null)
        {
            throw new KeyNotFoundException(
                "Payment attempt not found.");
        }

        if (payment.Status != PaymentStatus.Pending)
        {
            if (payment.Status == PaymentStatus.Succeeded &&
                order.Status == OrderStatus.Paid)
            {
                await _giftCards.IssueAsync(
                    order.Id,
                    DateTimeOffset.UtcNow,
                    cancellationToken);
            }

            await transaction.CommitAsync(cancellationToken);

            return ToSnapshot(
                payment,
                order.Status,
                false);
        }

        if (order.Status == OrderStatus.PaymentFailed)
        {
            order.RetryPayment();
        }

        if (order.Status != OrderStatus.PendingPayment)
        {
            throw new InvalidOperationException(
                "Order is not eligible for payment.");
        }

        if (gatewayResult.IsSuccessful)
        {
            payment.Succeed(gatewayResult.TransactionId!);

            order.MarkPaid();

            _db.RewardEarningOutboxMessages.Add(
                RewardEarningOutboxMessage.Create(
                    order.Id,
                    order.CustomerId,
                    order.TotalUsd,
                    DateTimeOffset.UtcNow));
        }
        else
        {
            payment.Fail(gatewayResult.FailureReason!);

            order.MarkPaymentFailed();
        }

        await _db.SaveChangesAsync(cancellationToken);

        if (gatewayResult.IsSuccessful)
        {
            await _giftCards.IssueAsync(
                order.Id,
                DateTimeOffset.UtcNow,
                cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);

        return ToSnapshot(
            payment,
            order.Status,
            false);
    }

    public async Task<PaymentAttemptSnapshot?> GetAsync(
        Guid orderId,
        Guid customerId,
        Guid paymentId,
        CancellationToken cancellationToken = default)
    {
        var order = await _db.Orders
            .AsNoTracking()
            .SingleOrDefaultAsync(
                x => x.Id == orderId &&
                     x.CustomerId == customerId,
                cancellationToken);

        if (order is null)
        {
            return null;
        }

        var payment = await _db.Payments
            .AsNoTracking()
            .SingleOrDefaultAsync(
                x => x.Id == paymentId &&
                     x.OrderId == orderId,
                cancellationToken);

        return payment is null
            ? null
            : ToSnapshot(
                payment,
                order.Status,
                false);
    }

    private static PaymentAttemptSnapshot ToSnapshot(
        Payment payment,
        OrderStatus orderStatus,
        bool isNewAttempt)
    {
        return new PaymentAttemptSnapshot(
            payment.Id,
            payment.OrderId,
            payment.AmountUsd,
            payment.Status,
            orderStatus,
            payment.GatewayTransactionId,
            payment.FailureReason,
            isNewAttempt);
    }
}