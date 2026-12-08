using GiftCard.Api.BackgroundJobs;
using GiftCard.Checkout.Infrastructure.Payments;
using GiftCard.Checkout.Infrastructure.Persistence;
using GiftCard.Rewards.Domain.Exceptions;
using GiftCard.Rewards.Domain.Loyalty.Enums;
using GiftCard.Rewards.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;

namespace GiftCard.Api.Tests.Rewards;

public sealed class RewardEarningOutboxProcessorPostgresTests :
    IAsyncLifetime
{
    private readonly Guid _customerId = Guid.NewGuid();
    private readonly Guid _orderId = Guid.NewGuid();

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
            await checkout.RewardEarningOutboxMessages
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
    public async Task SuccessfulProcessing_ShouldCreditPoints()
    {
        await SeedMessageAsync(_orderId, 50m);

        var processed = await ProcessOrderAsync(_orderId);

        Assert.True(processed);

        await using var rewards = CreateRewardsContext();

        var account = await rewards.LoyaltyAccounts
            .Include(x => x.Entries)
            .SingleAsync(x => x.CustomerId == _customerId);

        Assert.Equal(50, account.AvailablePoints);
        Assert.Equal(50, account.LifetimeEarnedPoints);
        Assert.Equal(0, account.ReservedPoints);

        var entry = Assert.Single(account.Entries);

        Assert.Equal(_orderId, entry.OrderId);
        Assert.Equal(50, entry.Points);
        Assert.Equal(
            LoyaltyEntryType.Earning,
            entry.Type);
        Assert.Equal(
            LoyaltyEntryStatus.Completed,
            entry.Status);

        await using var checkout = CreateCheckoutContext();

        var message = await checkout.RewardEarningOutboxMessages
            .SingleAsync(x => x.OrderId == _orderId);

        Assert.NotNull(message.ProcessedAtUtc);
    }

    [Fact]
    public async Task RepeatedDelivery_ShouldNotCreditTwice()
    {
        await SeedMessageAsync(_orderId, 75m);

        Assert.True(await ProcessOrderAsync(_orderId));

        await using (var checkout = CreateCheckoutContext())
        {
            await checkout.RewardEarningOutboxMessages
                .Where(x => x.OrderId == _orderId)
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(
                        x => x.ProcessedAtUtc,
                        (DateTimeOffset?)null));
        }

        Assert.True(await ProcessOrderAsync(_orderId));

        await using var rewards = CreateRewardsContext();

        var account = await rewards.LoyaltyAccounts
            .Include(x => x.Entries)
            .SingleAsync(x => x.CustomerId == _customerId);

        Assert.Equal(75, account.AvailablePoints);
        Assert.Equal(75, account.LifetimeEarnedPoints);

        Assert.Single(
            account.Entries,
            x => x.OrderId == _orderId &&
                 x.Type == LoyaltyEntryType.Earning);
    }

    [Fact]
    public async Task ConcurrentOrders_ShouldPreserveTotalBalance()
    {
        var secondOrderId = Guid.NewGuid();

        await SeedMessageAsync(_orderId, 50m);
        await SeedMessageAsync(secondOrderId, 25m);

        var results = await Task.WhenAll(
            ProcessOrderAsync(_orderId),
            ProcessOrderAsync(secondOrderId));

        Assert.All(results, Assert.True);

        await using var rewards = CreateRewardsContext();

        var account = await rewards.LoyaltyAccounts
            .Include(x => x.Entries)
            .SingleAsync(x => x.CustomerId == _customerId);

        Assert.Equal(75, account.AvailablePoints);
        Assert.Equal(75, account.LifetimeEarnedPoints);

        Assert.Equal(
            2,
            account.Entries.Count);
    }

    [Fact]
    public async Task InvalidRewardAmount_ShouldRemainUnprocessed()
    {
        await SeedMessageAsync(
            _orderId,
            3_000_000_000m);

        await Assert.ThrowsAsync<RewardsDomainException>(
            () => ProcessOrderAsync(_orderId));

        await using var checkout = CreateCheckoutContext();

        var message = await checkout.RewardEarningOutboxMessages
            .SingleAsync(x => x.OrderId == _orderId);

        Assert.Null(message.ProcessedAtUtc);

        await using var rewards = CreateRewardsContext();

        var accountExists = await rewards.LoyaltyAccounts
            .AnyAsync(x => x.CustomerId == _customerId);

        Assert.False(accountExists);
    }

    private async Task SeedMessageAsync(
        Guid orderId,
        decimal amountUsd)
    {
        await using var checkout = CreateCheckoutContext();

        checkout.RewardEarningOutboxMessages.Add(
            RewardEarningOutboxMessage.Create(
                orderId,
                _customerId,
                amountUsd,
                DateTimeOffset.UtcNow));

        await checkout.SaveChangesAsync();
    }

    private async Task<bool> ProcessOrderAsync(
        Guid orderId)
    {
        await using var checkout = CreateCheckoutContext();
        await using var rewards = CreateRewardsContext();

        var processor = new RewardEarningOutboxProcessor(
            checkout,
            rewards);

        return await processor.ProcessOrderAsync(orderId);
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