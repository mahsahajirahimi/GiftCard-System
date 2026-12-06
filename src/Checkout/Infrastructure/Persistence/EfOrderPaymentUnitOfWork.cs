using GiftCard.Checkout.Application.Payments.Abstractions;
using GiftCard.Checkout.Application.Payments.Models;
using GiftCard.Checkout.Domain.Ordering.Enums;
using GiftCard.Checkout.Domain.Payments.Enums;
using Microsoft.EntityFrameworkCore;

namespace GiftCard.Checkout.Infrastructure.Persistence;

public sealed class EfOrderPaymentUnitOfWork
    : IOrderPaymentUnitOfWork
{
    private readonly CheckoutDbContext _db;

    public EfOrderPaymentUnitOfWork(CheckoutDbContext db)
    {
        _db = db
            ?? throw new ArgumentNullException(nameof(db));
    }

    public async Task CommitAsync(
        PaymentEvaluation evaluation,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(evaluation);
        ArgumentNullException.ThrowIfNull(evaluation.Order);
        ArgumentNullException.ThrowIfNull(evaluation.Payment);

        var order = evaluation.Order;
        var payment = evaluation.Payment;

        if (payment.OrderId != order.Id ||
            payment.AmountUsd != order.TotalUsd)
        {
            throw new InvalidOperationException(
                "Payment does not match the order.");
        }

        var validResult =
            (order.Status == OrderStatus.Paid &&
             payment.Status == PaymentStatus.Succeeded)
            ||
            (order.Status == OrderStatus.PaymentFailed &&
             payment.Status == PaymentStatus.Failed);

        if (!validResult)
        {
            throw new InvalidOperationException(
                "Inconsistent order and payment states.");
        }

        if (_db.Entry(order).State == EntityState.Detached)
        {
            throw new InvalidOperationException(
                "Order must be tracked by CheckoutDbContext.");
        }

        if (_db.Entry(payment).State != EntityState.Detached)
        {
            throw new InvalidOperationException(
                "Payment must be a new entity.");
        }

        await using var transaction =
            await _db.Database.BeginTransactionAsync(
                cancellationToken);

        try
        {
            await _db.Payments.AddAsync(
                payment,
                cancellationToken);

            await _db.SaveChangesAsync(cancellationToken);

            await transaction.CommitAsync(cancellationToken);
        }
        catch
        {
            await transaction.RollbackAsync(
                CancellationToken.None);

            throw;
        }
    }
}