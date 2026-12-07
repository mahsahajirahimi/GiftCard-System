using GiftCard.Checkout.Domain.Cart.Aggregates;
using GiftCard.Checkout.Infrastructure.Cart;
using GiftCard.Checkout.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GiftCard.Checkout.Infrastructure.Tests.Cart;

public sealed class EfShoppingCartRepositoryPostgresTests :
    IAsyncLifetime
{
    private readonly Guid _customerId = Guid.NewGuid();

    private DbContextOptions<CheckoutDbContext> _options = null!;

    public async Task InitializeAsync()
    {
        var connectionString = Environment.GetEnvironmentVariable(
            "GIFTCARD_CHECKOUT_TEST_DB");

        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                "GIFTCARD_CHECKOUT_TEST_DB is required.");
        }

        _options = new DbContextOptionsBuilder<CheckoutDbContext>()
            .UseNpgsql(
                connectionString,
                options => options.MigrationsHistoryTable(
                    "__EFMigrationsHistory",
                    CheckoutDbContext.Schema))
            .Options;

        await using var db = new CheckoutDbContext(_options);

        await db.Database.MigrateAsync();
    }

    public async Task DisposeAsync()
    {
        await using var db = new CheckoutDbContext(_options);

        var cart = await db.ShoppingCarts
            .SingleOrDefaultAsync(
                x => x.CustomerId == _customerId);

        if (cart is not null)
        {
            db.ShoppingCarts.Remove(cart);
            await db.SaveChangesAsync();
        }
    }

    [Fact]
    public async Task Cart_ShouldPersistAndLoadItems()
    {
        var productId = Guid.NewGuid();

        await using (var db = new CheckoutDbContext(_options))
        {
            var repository = new EfShoppingCartRepository(db);

            var cart = ShoppingCart.Create(_customerId);
            cart.AddItem(productId, 2);

            await repository.AddAsync(cart);
        }

        await using (var db = new CheckoutDbContext(_options))
        {
            var repository = new EfShoppingCartRepository(db);

            var loaded = await repository.GetByCustomerIdAsync(
                _customerId);

            Assert.NotNull(loaded);

            var item = Assert.Single(loaded.Items);

            Assert.Equal(productId, item.ProductId);
            Assert.Equal(2, item.Quantity);
        }
    }

    [Fact]
    public async Task Cart_ShouldPersistQuantityChanges()
    {
        var productId = Guid.NewGuid();

        await using (var db = new CheckoutDbContext(_options))
        {
            var repository = new EfShoppingCartRepository(db);

            var cart = ShoppingCart.Create(_customerId);
            cart.AddItem(productId, 2);

            await repository.AddAsync(cart);
        }

        await using (var db = new CheckoutDbContext(_options))
        {
            var repository = new EfShoppingCartRepository(db);

            var cart = await repository.GetByCustomerIdAsync(
                _customerId);

            Assert.NotNull(cart);

            cart.UpdateQuantity(productId, 5);

            await repository.SaveAsync(cart);
        }

        await using (var db = new CheckoutDbContext(_options))
        {
            var repository = new EfShoppingCartRepository(db);

            var cart = await repository.GetByCustomerIdAsync(
                _customerId);

            Assert.NotNull(cart);

            Assert.Equal(
                5,
                Assert.Single(cart.Items).Quantity);
        }
    }

    [Fact]
    public async Task Cart_ShouldPersistItemRemoval()
    {
        var firstProductId = Guid.NewGuid();
        var secondProductId = Guid.NewGuid();

        await using (var db = new CheckoutDbContext(_options))
        {
            var repository = new EfShoppingCartRepository(db);

            var cart = ShoppingCart.Create(_customerId);
            cart.AddItem(firstProductId, 1);
            cart.AddItem(secondProductId, 2);

            await repository.AddAsync(cart);
        }

        await using (var db = new CheckoutDbContext(_options))
        {
            var repository = new EfShoppingCartRepository(db);

            var cart = await repository.GetByCustomerIdAsync(
                _customerId);

            Assert.NotNull(cart);
            Assert.True(cart.RemoveItem(firstProductId));

            await repository.SaveAsync(cart);
        }

        await using (var db = new CheckoutDbContext(_options))
        {
            var repository = new EfShoppingCartRepository(db);

            var cart = await repository.GetByCustomerIdAsync(
                _customerId);

            Assert.NotNull(cart);

            var remaining = Assert.Single(cart.Items);

            Assert.Equal(
                secondProductId,
                remaining.ProductId);
        }
    }

    [Fact]
    public async Task Customer_CannotHaveTwoCarts()
    {
        await using (var db = new CheckoutDbContext(_options))
        {
            var repository = new EfShoppingCartRepository(db);

            await repository.AddAsync(
                ShoppingCart.Create(_customerId));
        }

        await using (var db = new CheckoutDbContext(_options))
        {
            var repository = new EfShoppingCartRepository(db);

            await Assert.ThrowsAsync<DbUpdateException>(
                () => repository.AddAsync(
                    ShoppingCart.Create(_customerId)));
        }
    }
}
