using GiftCard.Api.Workflows;
using GiftCard.Checkout.Domain.Exceptions;
using GiftCard.Checkout.Domain.Ordering.Aggregates;
using GiftCard.Checkout.Domain.Ordering.Entities;
using GiftCard.Checkout.Infrastructure.Persistence;
using GiftCard.Rewards.Domain.Exceptions;
using GiftCard.Rewards.Domain.Loyalty.Aggregates;
using GiftCard.Rewards.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;

namespace GiftCard.Api.Tests.Workflows;

public sealed class EfCheckoutLoyaltyReservationPostgresTests :
    IAsyncLifetime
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

        var parsed = new NpgsqlConnectionStringBuilder(
            _connectionString);

        if (string.IsNullOrWhiteSpace(parsed.Database) ||
            !parsed.Database.EndsWith(
                "_test",
                StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "Use a dedicated database ending with _test.");
        }

        await using (var checkout = CreateCheckoutContext())
        {
            await checkout.Database.MigrateAsync();
        }

        await using (var rewards = CreateRewardsContext())
        {
            await rewards.Database.MigrateAsync();

            var account = LoyaltyAccount.Create(
                _customerId);

            account.CreditPaidOrder(
                Guid.NewGuid(),
                100m);

            rewards.LoyaltyAccounts.Add(account);

            await rewards.SaveChangesAsync();
        }
    }

    public async Task DisposeAsync()
    {
        if (string.IsNullOrWhiteSpace(_connectionString))
        {
            return;
        }

        await using (var checkout = CreateCheckoutContext())
        {
            var orders = await checkout.Orders
                .Include(x => x.Items)
                .Where(x => x.CustomerId == _customerId)
                .ToListAsync();

            checkout.Orders.RemoveRange(orders);

            await checkout.SaveChangesAsync();
        }

        await using (var rewards = CreateRewardsContext())
        {
            await rewards.LoyaltyAccounts
                .Where(x => x.CustomerId == _customerId)
                .ExecuteDeleteAsync();
        }
    }

    [Fact]
    public async Task SharedTransaction_ShouldCommitOrderAndReservation()
    {
        var order = CreateOrder();

        await using (var checkout = CreateCheckoutContext())
        {
            await using var transaction =
                await checkout.Database.BeginTransactionAsync();

            var reservation =
                new EfCheckoutLoyaltyReservation(checkout);

            await reservation.ReserveAsync(order, 50);

            checkout.Orders.Add(order);

            await checkout.SaveChangesAsync();

            await transaction.CommitAsync();
        }

        await using var verificationCheckout =
            CreateCheckoutContext();

        var savedOrder = await verificationCheckout.Orders
            .AsNoTracking()
            .SingleAsync(x => x.Id == order.Id);

        Assert.Equal(50, savedOrder.LoyaltyPointsUsed);
        Assert.Equal(5m, savedOrder.LoyaltyDiscountUsd);
        Assert.Equal(95m, savedOrder.TotalUsd);

        await using var verificationRewards =
            CreateRewardsContext();

        var account = await verificationRewards.LoyaltyAccounts
            .Include(x => x.Entries)
            .SingleAsync(x => x.CustomerId == _customerId);

        Assert.Equal(50, account.AvailablePoints);
        Assert.Equal(50, account.ReservedPoints);

        Assert.Contains(
            account.Entries,
            x => x.OrderId == order.Id);
    }

    [Fact]
    public async Task WithoutCommit_ShouldRollbackBothChanges()
    {
        var order = CreateOrder();

        await using (var checkout = CreateCheckoutContext())
        {
            await using var transaction =
                await checkout.Database.BeginTransactionAsync();

            var reservation =
                new EfCheckoutLoyaltyReservation(checkout);

            await reservation.ReserveAsync(order, 50);

            checkout.Orders.Add(order);

            await checkout.SaveChangesAsync();
        }

        await using var verificationCheckout =
            CreateCheckoutContext();

        Assert.False(
            await verificationCheckout.Orders
                .AnyAsync(x => x.Id == order.Id));

        await using var verificationRewards =
            CreateRewardsContext();

        var account = await verificationRewards.LoyaltyAccounts
            .SingleAsync(x => x.CustomerId == _customerId);

        Assert.Equal(100, account.AvailablePoints);
        Assert.Equal(0, account.ReservedPoints);
    }

    [Fact]
    public async Task InvalidOrderDiscount_ShouldNotReservePoints()
    {
        var order = CreateOrder(
            existingDiscount: 98m);

        await using (var checkout = CreateCheckoutContext())
        {
            await using var transaction =
                await checkout.Database.BeginTransactionAsync();

            var reservation =
                new EfCheckoutLoyaltyReservation(checkout);

            await Assert.ThrowsAsync<DomainException>(
                () => reservation.ReserveAsync(order, 50));
        }

        await using var verificationRewards =
            CreateRewardsContext();

        var account = await verificationRewards.LoyaltyAccounts
            .SingleAsync(x => x.CustomerId == _customerId);

        Assert.Equal(100, account.AvailablePoints);
        Assert.Equal(0, account.ReservedPoints);
    }

    [Fact]
    public async Task InsufficientPoints_ShouldRejectReservation()
    {
        var order = CreateOrder(
            subtotalUsd: 1000m);

        await using (var checkout = CreateCheckoutContext())
        {
            await using var transaction =
                await checkout.Database.BeginTransactionAsync();

            var reservation =
                new EfCheckoutLoyaltyReservation(checkout);

            await Assert.ThrowsAsync<RewardsDomainException>(
                () => reservation.ReserveAsync(order, 150));
        }

        await using var verificationRewards =
            CreateRewardsContext();

        var account = await verificationRewards.LoyaltyAccounts
            .SingleAsync(x => x.CustomerId == _customerId);

        Assert.Equal(100, account.AvailablePoints);
        Assert.Equal(0, account.ReservedPoints);
    }

    [Fact]
    public async Task WithoutTransaction_ShouldRejectReservation()
    {
        var order = CreateOrder();

        await using var checkout = CreateCheckoutContext();

        var reservation =
            new EfCheckoutLoyaltyReservation(checkout);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => reservation.ReserveAsync(order, 50));
    }

    private Order CreateOrder(
        decimal subtotalUsd = 100m,
        decimal existingDiscount = 0m)
    {
        var item = new OrderItem(
            Guid.NewGuid(),
            "Digital Gift Card",
            1,
            subtotalUsd,
            subtotalUsd);

        return Order.Place(
            _customerId,
            new[] { item },
            existingDiscount);
    }

    private CheckoutDbContext CreateCheckoutContext()
    {
        var options =
            new DbContextOptionsBuilder<CheckoutDbContext>()
                .UseNpgsql(
                    _connectionString,
                    npgsql => npgsql.MigrationsHistoryTable(
                        "__EFMigrationsHistory",
                        CheckoutDbContext.Schema))
                .Options;

        return new CheckoutDbContext(options);
    }

    private RewardsDbContext CreateRewardsContext()
    {
        var options =
            new DbContextOptionsBuilder<RewardsDbContext>()
                .UseNpgsql(
                    _connectionString,
                    npgsql => npgsql.MigrationsHistoryTable(
                        "__EFMigrationsHistory",
                        RewardsDbContext.Schema))
                .Options;

        return new RewardsDbContext(options);
    }
}