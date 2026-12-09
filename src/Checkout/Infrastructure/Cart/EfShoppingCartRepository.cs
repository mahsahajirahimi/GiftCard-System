using GiftCard.Checkout.Application.Cart.Abstractions;
using GiftCard.Checkout.Domain.Cart.Aggregates;
using GiftCard.Checkout.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GiftCard.Checkout.Infrastructure.Cart;

public sealed class EfShoppingCartRepository :
    IShoppingCartRepository
{
    private readonly CheckoutDbContext _db;

    private readonly HashSet<Guid> _persistedItemIds = new();

    public EfShoppingCartRepository(
        CheckoutDbContext db)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
    }

    public async Task<ShoppingCart?> GetByCustomerIdAsync(
        Guid customerId,
        CancellationToken cancellationToken = default)
    {
        var cart = await _db.ShoppingCarts
            .Include(x => x.Items)
            .AsTracking()
            .SingleOrDefaultAsync(
                x => x.CustomerId == customerId,
                cancellationToken);

        _persistedItemIds.Clear();

        if (cart is not null)
        {
            foreach (var item in cart.Items)
            {
                _persistedItemIds.Add(item.Id);
            }
        }

        return cart;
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

        foreach (var item in cart.Items)
        {
            _persistedItemIds.Add(item.Id);
        }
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

        _db.ChangeTracker.DetectChanges();

        foreach (var item in cart.Items)
        {
            if (!_persistedItemIds.Contains(item.Id))
            {
                _db.Entry(item).State = EntityState.Added;
            }
        }

        await _db.SaveChangesAsync(cancellationToken);

        foreach (var item in cart.Items)
        {
            _persistedItemIds.Add(item.Id);
        }
    }
}