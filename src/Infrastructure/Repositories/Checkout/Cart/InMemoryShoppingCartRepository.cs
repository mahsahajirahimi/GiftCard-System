using System.Collections.Concurrent;
using GiftCard.Checkout.Application.Cart.Abstractions;
using GiftCard.Checkout.Domain.Cart.Aggregates;

namespace GiftCard.Checkout.Infrastructure.Cart;

public sealed class InMemoryShoppingCartRepository :
    IShoppingCartRepository
{
    private readonly ConcurrentDictionary<Guid, ShoppingCart>
        _carts = new();

    public Task<ShoppingCart?> GetByCustomerIdAsync(
        Guid customerId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        _carts.TryGetValue(customerId, out var cart);

        return Task.FromResult(cart);
    }

    public Task AddAsync(
        ShoppingCart cart,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        ArgumentNullException.ThrowIfNull(cart);

        if (!_carts.TryAdd(cart.CustomerId, cart))
        {
            throw new InvalidOperationException(
                "Customer already has a shopping cart.");
        }

        return Task.CompletedTask;
    }

    public Task SaveAsync(
        ShoppingCart cart,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        ArgumentNullException.ThrowIfNull(cart);

        if (!_carts.TryGetValue(
                cart.CustomerId,
                out var existing) ||
            !ReferenceEquals(existing, cart))
        {
            throw new InvalidOperationException(
                "Cart must be loaded by the repository before saving.");
        }

        return Task.CompletedTask;
    }
}