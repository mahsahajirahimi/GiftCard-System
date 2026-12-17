
using System.Collections.Concurrent;
using GiftCard.Checkout.Application.Ordering.Abstractions;
using GiftCard.Checkout.Domain.Ordering.Aggregates;

namespace GiftCard.Checkout.Infrastructure.Ordering;

public sealed class InMemoryOrderRepository : IOrderRepository
{
    private readonly ConcurrentDictionary<Guid, Order> _orders = new();

    public Task AddAsync(
        Order order,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(order);

        if (!_orders.TryAdd(order.Id, order))
            throw new InvalidOperationException(
                "Order already exists.");

        return Task.CompletedTask;
    }

    public Task<Order?> GetByIdAsync(
        Guid orderId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        _orders.TryGetValue(orderId, out var order);

        return Task.FromResult(order);
    }

    public Task SaveAsync(
        Order order,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(order);

        if (!_orders.ContainsKey(order.Id))
            throw new InvalidOperationException(
                "Order does not exist.");

        return Task.CompletedTask;
    }
}
