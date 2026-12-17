using GiftCard.Checkout.Domain.Cart.Aggregates;

namespace GiftCard.Checkout.Application.Cart.Abstractions;

public interface ICartCheckoutSession
{
    Task<TResult> ExecuteAsync<TResult>(
        Guid customerId,
        Func<ShoppingCart, CancellationToken, Task<TResult>> action,
        CancellationToken cancellationToken = default);
}