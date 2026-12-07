using GiftCard.Checkout.Application.Cart.UseCases;
using GiftCard.Checkout.Application.Ordering.Abstractions;
using GiftCard.Checkout.Application.Ordering.Models;
using GiftCard.Checkout.Application.Ordering.UseCases;
using GiftCard.Checkout.Domain.Cart.Aggregates;
using GiftCard.Checkout.Domain.Exceptions;
using GiftCard.Checkout.Domain.Ordering.Enums;
using GiftCard.Checkout.Infrastructure.Cart;
using GiftCard.Checkout.Infrastructure.Ordering;
using GiftCard.Checkout.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace GiftCard.Checkout.Infrastructure.Tests.Cart;

public sealed class EfCartCheckoutSessionPostgresTests : IAsyncLifetime
{
    private readonly Guid _customerId = Guid.NewGuid();

    private string _connectionString = null!;

    public async Task InitializeAsync()
    {
        _connectionString =
            Environment.GetEnvironmentVariable(
                "GIFTCARD_CHECKOUT_TEST_DB")
            ?? throw new InvalidOperationException(
                "GIFTCARD_CHECKOUT_TEST_DB is required.");

        await using var db = CreateDb();

        await db.Database.MigrateAsync();
    }

    public async Task DisposeAsync()
    {
        if (string.IsNullOrWhiteSpace(_connectionString))
            return;

        await using var db = CreateDb();

        var orders = await db.Orders
            .Where(x => x.CustomerId == _customerId)
            .ToListAsync();

        db.Orders.RemoveRange(orders);

        var cart = await db.ShoppingCarts
            .SingleOrDefaultAsync(
                x => x.CustomerId == _customerId);

        if (cart is not null)
            db.ShoppingCarts.Remove(cart);

        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task Checkout_ShouldCreateOrderAndClearCart()
    {
        var productId = Guid.NewGuid();

        await SeedCartAsync(productId, 2);

        Guid orderId;

        await using (var db = CreateDb())
        {
            var useCase = CreateUseCase(
                db,
                new FakeCatalog(productId));

            var order = await useCase.ExecuteAsync(_customerId);

            orderId = order.Id;

            Assert.Equal(OrderStatus.PendingPayment, order.Status);
            Assert.Equal(50m, order.TotalUsd);
            Assert.Equal(2, Assert.Single(order.Items).Quantity);
        }

        await using (var db = CreateDb())
        {
            var order = await db.Orders
                .Include(x => x.Items)
                .SingleAsync(x => x.Id == orderId);

            var cart = await db.ShoppingCarts
                .Include(x => x.Items)
                .SingleAsync(x => x.CustomerId == _customerId);

            Assert.Equal(_customerId, order.CustomerId);
            Assert.Equal(50m, order.TotalUsd);
            Assert.Equal(25m, Assert.Single(order.Items).UnitPriceUsd);
            Assert.True(cart.IsEmpty);
        }
    }

    [Fact]
    public async Task Checkout_WhenCartIsEmpty_ShouldNotCreateOrder()
    {
        await using var db = CreateDb();

        var useCase = CreateUseCase(
            db,
            new FakeCatalog(Guid.NewGuid()));

        var exception = await Assert.ThrowsAsync<DomainException>(
            () => useCase.ExecuteAsync(_customerId));

        Assert.Equal("Cart is empty.", exception.Message);

        Assert.False(await db.Orders.AnyAsync(
            x => x.CustomerId == _customerId));
    }

    [Fact]
    public async Task Checkout_WhenProductIsUnavailable_ShouldKeepCart()
    {
        var productId = Guid.NewGuid();

        await SeedCartAsync(productId, 2);

        await using (var db = CreateDb())
        {
            var useCase = CreateUseCase(
                db,
                new FakeCatalog(productId, isActive: false));

            await Assert.ThrowsAsync<DomainException>(
                () => useCase.ExecuteAsync(_customerId));
        }

        await using (var db = CreateDb())
        {
            var cart = await db.ShoppingCarts
                .Include(x => x.Items)
                .SingleAsync(x => x.CustomerId == _customerId);

            Assert.Equal(2, Assert.Single(cart.Items).Quantity);

            Assert.False(await db.Orders.AnyAsync(
                x => x.CustomerId == _customerId));
        }
    }

    [Fact]
    public async Task Checkout_ShouldSnapshotCatalogPrice()
    {
        var productId = Guid.NewGuid();

        await SeedCartAsync(productId, 2);

        var catalog = new FakeCatalog(productId);

        catalog.PriceUsd = 35m;

        Guid orderId;

        await using (var db = CreateDb())
        {
            var useCase = CreateUseCase(db, catalog);

            var order = await useCase.ExecuteAsync(_customerId);

            orderId = order.Id;

            Assert.Equal(70m, order.TotalUsd);
        }

        catalog.PriceUsd = 99m;

        await using (var db = CreateDb())
        {
            var order = await db.Orders
                .Include(x => x.Items)
                .SingleAsync(x => x.Id == orderId);

            Assert.Equal(
                35m,
                Assert.Single(order.Items).UnitPriceUsd);

            Assert.Equal(70m, order.TotalUsd);
        }
    }

    [Fact]
    public async Task Checkout_WhenCartSaveFails_ShouldRollbackOrder()
    {
        var productId = Guid.NewGuid();

        await SeedCartAsync(productId, 2);

        var interceptor = new FailOnSecondSaveInterceptor();

        await using (var db = CreateDb(interceptor))
        {
            var useCase = CreateUseCase(
                db,
                new FakeCatalog(productId));

            var exception = await Assert.ThrowsAsync<
                InvalidOperationException>(
                () => useCase.ExecuteAsync(_customerId));

            Assert.Equal(
                "Simulated persistence failure.",
                exception.Message);
        }

        await using (var db = CreateDb())
        {
            Assert.False(await db.Orders.AnyAsync(
                x => x.CustomerId == _customerId));

            var cart = await db.ShoppingCarts
                .Include(x => x.Items)
                .SingleAsync(x => x.CustomerId == _customerId);

            Assert.Equal(2, Assert.Single(cart.Items).Quantity);
        }
    }

    [Fact]
    public async Task ConcurrentCheckout_ShouldCreateOnlyOneOrder()
    {
        var productId = Guid.NewGuid();

        await SeedCartAsync(productId, 1);

        var results = await Task.WhenAll(
            TryCheckoutAsync(productId),
            TryCheckoutAsync(productId));

        var successful = Assert.Single(
            results,
            x => x.OrderId.HasValue);

        var failed = Assert.Single(
            results,
            x => x.Error is not null);

        Assert.NotEqual(Guid.Empty, successful.OrderId);
        Assert.IsType<DomainException>(failed.Error);
        Assert.Equal("Cart is empty.", failed.Error!.Message);

        await using var db = CreateDb();

        var orders = await db.Orders
            .Where(x => x.CustomerId == _customerId)
            .ToListAsync();

        Assert.Single(orders);

        var cart = await db.ShoppingCarts
            .Include(x => x.Items)
            .SingleAsync(x => x.CustomerId == _customerId);

        Assert.True(cart.IsEmpty);
    }

    private async Task SeedCartAsync(
        Guid productId,
        int quantity)
    {
        await using var db = CreateDb();

        var cart = ShoppingCart.Create(_customerId);

        cart.AddItem(productId, quantity);

        var repository = new EfShoppingCartRepository(db);

        await repository.AddAsync(cart);
    }

    private CheckoutCartUseCase CreateUseCase(
        CheckoutDbContext db,
        ICatalogProductReader catalog)
    {
        var placeOrder = new PlaceOrderUseCase(
            catalog,
            new EfOrderRepository(db));

        return new CheckoutCartUseCase(
            new EfCartCheckoutSession(db),
            placeOrder);
    }

    private async Task<(Guid? OrderId, Exception? Error)>
        TryCheckoutAsync(Guid productId)
    {
        await using var db = CreateDb();

        var useCase = CreateUseCase(
            db,
            new FakeCatalog(productId));

        try
        {
            var order = await useCase.ExecuteAsync(_customerId);

            return (order.Id, null);
        }
        catch (Exception ex)
        {
            return (null, ex);
        }
    }

    private CheckoutDbContext CreateDb(
        SaveChangesInterceptor? interceptor = null)
    {
        var options = new DbContextOptionsBuilder<CheckoutDbContext>()
            .UseNpgsql(
                _connectionString,
                npgsql => npgsql.MigrationsHistoryTable(
                    "__EFMigrationsHistory",
                    CheckoutDbContext.Schema));

        if (interceptor is not null)
            options.AddInterceptors(interceptor);

        return new CheckoutDbContext(options.Options);
    }

    private sealed class FakeCatalog : ICatalogProductReader
    {
        private readonly Guid _productId;
        private readonly bool _isActive;

        public FakeCatalog(
            Guid productId,
            bool isActive = true)
        {
            _productId = productId;
            _isActive = isActive;
        }

        public decimal PriceUsd { get; set; } = 25m;

        public Task<CatalogProductSnapshot?> GetByIdAsync(
            Guid productId,
            CancellationToken cancellationToken = default)
        {
            if (productId != _productId)
            {
                return Task.FromResult<CatalogProductSnapshot?>(
                    null);
            }

            return Task.FromResult<CatalogProductSnapshot?>(
                new CatalogProductSnapshot(
                    productId,
                    "Digital Gift Card",
                    PriceUsd,
                    25m,
                    _isActive));
        }
    }

    private sealed class FailOnSecondSaveInterceptor :
        SaveChangesInterceptor
    {
        private int _saveCount;

        public override ValueTask<InterceptionResult<int>>
            SavingChangesAsync(
                DbContextEventData eventData,
                InterceptionResult<int> result,
                CancellationToken cancellationToken = default)
        {
            if (Interlocked.Increment(ref _saveCount) == 2)
            {
                throw new InvalidOperationException(
                    "Simulated persistence failure.");
            }

            return ValueTask.FromResult(result);
        }
    }
}