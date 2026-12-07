using GiftCard.Checkout.Application.Cart.Abstractions;
using GiftCard.Checkout.Domain.Cart.Aggregates;
using GiftCard.Checkout.Domain.Exceptions;

namespace GiftCard.Checkout.Infrastructure.Cart;

public sealed class InMemoryCartCheckoutSession :
    ICartCheckoutSession
{
    private static readonly SemaphoreSlim Gate = new(1, 1);

    private readonly IShoppingCartRepository _carts;

    public InMemoryCartCheckoutSession(
        IShoppingCartRepository carts)
    {
        _carts = carts;
    }

    public async Task<TResult> ExecuteAsync<TResult>(
        Guid customerId,
        Func<ShoppingCart, CancellationToken, Task<TResult>> action,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(action);

        await Gate.WaitAsync(cancellationToken);

        try
        {
            var cart = await _carts.GetByCustomerIdAsync(
                customerId,
                cancellationToken);

            if (cart is null || cart.IsEmpty)
                throw new DomainException("Cart is empty.");

            var result = await action(
                cart,
                cancellationToken);

            await _carts.SaveAsync(
                cart,
                cancellationToken);

            return result;
        }
        finally
        {
            Gate.Release();
        }
    }
}