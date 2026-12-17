using GiftCard.Checkout.Application.Ordering.Abstractions;
using GiftCard.Checkout.Domain.Ordering.Aggregates;
using GiftCard.Checkout.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GiftCard.Checkout.Infrastructure.Ordering;

public sealed class EfOrderRepository : IOrderRepository
{
    private readonly CheckoutDbContext _db;

    public EfOrderRepository(CheckoutDbContext db)
    {
        _db = db;
    }

    public Task<Order?> GetByIdAsync(
        Guid orderId,
        CancellationToken cancellationToken = default)
    {
        return _db.Orders
            .Include(x => x.Items)
            .FirstOrDefaultAsync(
                x => x.Id == orderId,
                cancellationToken);
    }

    public async Task AddAsync(
        Order order,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(order);

        await _db.Orders.AddAsync(
            order,
            cancellationToken);

        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task SaveAsync(
        Order order,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(order);

        var entry = _db.Entry(order);

        if (entry.State == EntityState.Detached)
        {
            var exists = await _db.Orders
                .AsNoTracking()
                .AnyAsync(
                    x => x.Id == order.Id,
                    cancellationToken);

            if (!exists)
            {
                throw new KeyNotFoundException(
                    "Order does not exist.");
            }

            _db.Orders.Update(order);
        }

        await _db.SaveChangesAsync(cancellationToken);
    }
}