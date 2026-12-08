using GiftCard.Api.Workflows;
using GiftCard.Checkout.Domain.Exceptions;
using GiftCard.Checkout.Domain.Ordering.Aggregates;
using GiftCard.Checkout.Domain.Ordering.Entities;
using GiftCard.Checkout.Infrastructure.Persistence;
using GiftCard.Rewards.Domain.Exceptions;
using GiftCard.Rewards.Domain.Loyalty.Aggregates;
using GiftCard.Rewards.Domain.Loyalty.Enums;
using GiftCard.Rewards.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;

namespace GiftCard.Api.Tests.Workflows;

public sealed class LoyaltyOrderCreationPostgresTests :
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

            var account = LoyaltyAccount.Create(_customerId);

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
            await checkout.Orders
                .Where(x => x.CustomerId == _customerId)
                .ExecuteDeleteAsync();
        }

        await using (var rewards = CreateRewardsContext())
        {
            await rewards.LoyaltyAccounts
                .Where(x => x.CustomerId == _customerId)
                .ExecuteDeleteAsync();
        }
    }

    [Fact]
    public async Task SuccessfulCheckout_ShouldPersistOrderAndReservation()
    {
        var order = CreateOrder(100m);

        var service =
            new LoyaltyOrderCreationService(_connectionString);

        var result = await service.CreateAsync(order, 50);

        Assert.Equal(order.Id, result.Id);
        Assert.Equal(50, result.LoyaltyPointsUsed);
        Assert.Equal(5m, result.LoyaltyDiscountUsd);
        Assert.Equal(95m, result.TotalUsd);

        await using var checkout = CreateCheckoutContext();

        var savedOrder = await checkout.Orders
            .AsNoTracking()
            .SingleAsync(x => x.Id == order.Id);

        Assert.Equal(100m, savedOrder.SubtotalUsd);
        Assert.Equal(5m, savedOrder.DiscountUsd);
        Assert.Equal(95m, savedOrder.TotalUsd);
        Assert.Equal(50, savedOrder.LoyaltyPointsUsed);

        await using var rewards = CreateRewardsContext();

        var account = await rewards.LoyaltyAccounts
            .Include(x => x.Entries)
            .SingleAsync(x => x.CustomerId == _customerId);

        Assert.Equal(50, account.AvailablePoints);
        Assert.Equal(50, account.ReservedPoints);

        var redemption = Assert.Single(
            account.Entries,
            x => x.OrderId == order.Id &&
                 x.Type == LoyaltyEntryType.Redemption);

        Assert.Equal(
            LoyaltyEntryStatus.Reserved,
            redemption.Status);
    }

    [Fact]
    public async Task InsufficientPoints_ShouldNotCreateOrder()
    {
        var order = CreateOrder(1000m);

        var service =
            new LoyaltyOrderCreationService(_connectionString);

        await Assert.ThrowsAsync<RewardsDomainException>(
            () => service.CreateAsync(order, 150));

        await using var checkout = CreateCheckoutContext();

        Assert.False(
            await checkout.Orders
                .AnyAsync(x => x.Id == order.Id));

        await using var rewards = CreateRewardsContext();

        var account = await rewards.LoyaltyAccounts
            .SingleAsync(x => x.CustomerId == _customerId);

        Assert.Equal(100, account.AvailablePoints);
        Assert.Equal(0, account.ReservedPoints);
    }

    [Fact]
    public async Task InvalidOrderDiscount_ShouldRollbackReservation()
    {
        var order = CreateOrder(
            100m,
            existingDiscount: 98m);

        var service =
            new LoyaltyOrderCreationService(_connectionString);

        await Assert.ThrowsAsync<DomainException>(
            () => service.CreateAsync(order, 50));

        await using var checkout = CreateCheckoutContext();

        Assert.False(
            await checkout.Orders
                .AnyAsync(x => x.Id == order.Id));

        await using var rewards = CreateRewardsContext();

        var account = await rewards.LoyaltyAccounts
            .Include(x => x.Entries)
            .SingleAsync(x => x.CustomerId == _customerId);

        Assert.Equal(100, account.AvailablePoints);
        Assert.Equal(0, account.ReservedPoints);

        Assert.DoesNotContain(
            account.Entries,
            x => x.OrderId == order.Id);
    }

    [Fact]
    public async Task ConcurrentCheckouts_ShouldPreventDoubleSpending()
    {
        var firstOrder = CreateOrder(500m);
        var secondOrder = CreateOrder(500m);

        async Task<bool> TryCheckoutAsync(Order order)
        {
            var service =
                new LoyaltyOrderCreationService(_connectionString);

            try
            {
                await service.CreateAsync(order, 80);
                return true;
            }
            catch (RewardsDomainException)
            {
                return false;
            }
        }

        var results = await Task.WhenAll(
            TryCheckoutAsync(firstOrder),
            TryCheckoutAsync(secondOrder));

        Assert.Single(results, x => x);

        await using var checkout = CreateCheckoutContext();

        Assert.Equal(
            1,
            await checkout.Orders.CountAsync(
                x => x.CustomerId == _customerId));

        await using var rewards = CreateRewardsContext();

        var account = await rewards.LoyaltyAccounts
            .Include(x => x.Entries)
            .SingleAsync(x => x.CustomerId == _customerId);

        Assert.Equal(20, account.AvailablePoints);
        Assert.Equal(80, account.ReservedPoints);

        Assert.Single(
            account.Entries,
            x => x.Type == LoyaltyEntryType.Redemption &&
                 x.Status == LoyaltyEntryStatus.Reserved);
    }

    private Order CreateOrder(
        decimal subtotalUsd,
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