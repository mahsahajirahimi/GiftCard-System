using System.Data;
using GiftCard.Checkout.Application.Cart.Abstractions;
using GiftCard.Checkout.Domain.Cart.Aggregates;
using GiftCard.Checkout.Domain.Exceptions;
using GiftCard.Checkout.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GiftCard.Checkout.Infrastructure.Cart;

public sealed class EfCartCheckoutSession : ICartCheckoutSession
{
    private readonly CheckoutDbContext _db;

    public EfCartCheckoutSession(CheckoutDbContext db)
    {
        _db = db;
    }

    public async Task<TResult> ExecuteAsync<TResult>(
        Guid customerId,
        Func<ShoppingCart, CancellationToken, Task<TResult>> action,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(action);

        await using var transaction =
            await _db.Database.BeginTransactionAsync(
                IsolationLevel.ReadCommitted,
                cancellationToken);

        var cart = await _db.ShoppingCarts
            .FromSqlInterpolated(
                $"SELECT * FROM checkout.carts WHERE \"CustomerId\" = {customerId} FOR UPDATE")
            .AsTracking()
            .SingleOrDefaultAsync(cancellationToken);

        if (cart is null)
            throw new DomainException("Cart is empty.");

        await _db.Entry(cart)
            .Collection(x => x.Items)
            .LoadAsync(cancellationToken);

        if (cart.IsEmpty)
            throw new DomainException("Cart is empty.");

        var result = await action(
            cart,
            cancellationToken);

        await _db.SaveChangesAsync(cancellationToken);

        await transaction.CommitAsync(cancellationToken);

        return result;
    }
}