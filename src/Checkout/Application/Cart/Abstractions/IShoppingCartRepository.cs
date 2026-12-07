using GiftCard.Checkout.Domain.Cart.Aggregates;

namespace GiftCard.Checkout.Application.Cart.Abstractions;

public interface IShoppingCartRepository
{
    Task<ShoppingCart?> GetByCustomerIdAsync(
        Guid customerId,
        CancellationToken cancellationToken = default);

    Task AddAsync(
        ShoppingCart cart,
        CancellationToken cancellationToken = default);

    Task SaveAsync(
        ShoppingCart cart,
        CancellationToken cancellationToken = default);
}