using GiftCard.Checkout.Domain.Ordering.Aggregates;
using GiftCard.Checkout.Domain.Ordering.Entities;
using GiftCard.Checkout.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;

namespace GiftCard.Checkout.Infrastructure.Tests.Ordering;

public sealed class OrderLoyaltyPersistencePostgresTests :
    IAsyncLifetime
{
    private DbContextOptions<CheckoutDbContext> _options = null!;

    private Guid _orderId;

    public async Task InitializeAsync()
    {
        var connectionString =
            Environment.GetEnvironmentVariable(
                "GIFTCARD_CHECKOUT_TEST_DB")
            ?? throw new InvalidOperationException(
                "GIFTCARD_CHECKOUT_TEST_DB is required.");

        var parsed = new NpgsqlConnectionStringBuilder(
            connectionString);

        if (string.IsNullOrWhiteSpace(parsed.Database) ||
            !parsed.Database.EndsWith(
                "_test",
                StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "Use a dedicated database ending with _test.");
        }

        _options =
            new DbContextOptionsBuilder<CheckoutDbContext>()
                .UseNpgsql(
                    connectionString,
                    npgsql => npgsql.MigrationsHistoryTable(
                        "__EFMigrationsHistory",
                        CheckoutDbContext.Schema))
                .Options;

        await using var db = CreateContext();

        await db.Database.MigrateAsync();
    }

    public async Task DisposeAsync()
    {
        if (_options is null || _orderId == Guid.Empty)
        {
            return;
        }

        await using var db = CreateContext();

        var order = await db.Orders
            .Include(x => x.Items)
            .SingleOrDefaultAsync(x => x.Id == _orderId);

        if (order is not null)
        {
            db.Orders.Remove(order);
            await db.SaveChangesAsync();
        }
    }

    [Fact]
    public async Task LoyaltyDiscount_ShouldPersistAndReload()
    {
        var item = new OrderItem(
            Guid.NewGuid(),
            "Digital Gift Card",
            2,
            50m,
            50m);

        var order = Order.Place(
            Guid.NewGuid(),
            new[] { item });

        order.ApplyLoyaltyDiscount(50, 5m);

        _orderId = order.Id;

        await using (var db = CreateContext())
        {
            db.Orders.Add(order);

            await db.SaveChangesAsync();
        }

        await using var verificationDb = CreateContext();

        var saved = await verificationDb.Orders
            .AsNoTracking()
            .SingleAsync(x => x.Id == _orderId);

        Assert.Equal(100m, saved.SubtotalUsd);
        Assert.Equal(5m, saved.DiscountUsd);
        Assert.Equal(95m, saved.TotalUsd);
        Assert.Equal(50, saved.LoyaltyPointsUsed);
        Assert.Equal(5m, saved.LoyaltyDiscountUsd);
    }

    private CheckoutDbContext CreateContext()
    {
        return new CheckoutDbContext(_options);
    }
}