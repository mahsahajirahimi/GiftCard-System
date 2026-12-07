using GiftCard.Checkout.Application.Cart.Abstractions;
using GiftCard.Checkout.Domain.Cart.Aggregates;
using GiftCard.Checkout.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GiftCard.Checkout.Infrastructure.Cart;

public sealed class EfShoppingCartRepository :
    IShoppingCartRepository
{
    private readonly CheckoutDbContext _db;

    public EfShoppingCartRepository(
        CheckoutDbContext db)
    {
        _db = db;
    }

    public Task<ShoppingCart?> GetByCustomerIdAsync(
        Guid customerId,
        CancellationToken cancellationToken = default)
    {
        return _db.ShoppingCarts
            .Include(x => x.Items)
            .SingleOrDefaultAsync(
                x => x.CustomerId == customerId,
                cancellationToken);
    }

    public async Task AddAsync(
        ShoppingCart cart,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(cart);

        await _db.ShoppingCarts.AddAsync(
            cart,
            cancellationToken);

        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task SaveAsync(
        ShoppingCart cart,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(cart);

        if (_db.Entry(cart).State == EntityState.Detached)
        {
            throw new InvalidOperationException(
                "Cart must be loaded by the repository before saving.");
        }

        await _db.SaveChangesAsync(cancellationToken);
    }
}