using GiftCard.Checkout.Application.Payments.Abstractions;
using GiftCard.Checkout.Domain.Payments.Aggregates;
using GiftCard.Checkout.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GiftCard.Checkout.Infrastructure.Payments;

public sealed class EfPaymentRepository : IPaymentRepository
{
    private readonly CheckoutDbContext _db;

    public EfPaymentRepository(CheckoutDbContext db)
    {
        _db = db;
    }

    public Task<Payment?> GetLatestByOrderIdAsync(
        Guid orderId,
        CancellationToken cancellationToken = default)
    {
        return _db.Payments
            .Where(x => x.OrderId == orderId)
            .OrderByDescending(x => x.CreatedAtUtc)
            .ThenByDescending(x => x.Id)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task AddAsync(
        Payment payment,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(payment);

        await _db.Payments.AddAsync(
            payment,
            cancellationToken);

        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task SaveAsync(
        Payment payment,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(payment);

        var entry = _db.Entry(payment);

        if (entry.State == EntityState.Detached)
        {
            var exists = await _db.Payments
                .AsNoTracking()
                .AnyAsync(
                    x => x.Id == payment.Id,
                    cancellationToken);

            if (!exists)
            {
                throw new KeyNotFoundException(
                    "Payment does not exist.");
            }

            _db.Payments.Update(payment);
        }

        await _db.SaveChangesAsync(cancellationToken);
    }
}