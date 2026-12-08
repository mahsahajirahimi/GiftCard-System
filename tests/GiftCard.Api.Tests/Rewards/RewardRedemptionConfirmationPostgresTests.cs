using GiftCard.Api.BackgroundJobs;
using GiftCard.Checkout.Infrastructure.Payments;
using GiftCard.Checkout.Infrastructure.Persistence;
using GiftCard.Rewards.Domain.Loyalty.Aggregates;
using GiftCard.Rewards.Domain.Loyalty.Enums;
using GiftCard.Rewards.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;

namespace GiftCard.Api.Tests.Rewards;

public sealed class RewardRedemptionConfirmationPostgresTests :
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
    public async Task SuccessfulPayment_ShouldConfirmRedemptionAndEarnPoints()
    {
        await SeedAsync(reservePoints: true);

        Assert.True(await ProcessAsync());

        await using var rewards = CreateRewardsContext();

        var account = await rewards.LoyaltyAccounts
            .Include(x => x.Entries)
            .SingleAsync(x => x.CustomerId == _customerId);

        Assert.Equal(145, account.AvailablePoints);
        Assert.Equal(0, account.ReservedPoints);
        Assert.Equal(195, account.LifetimeEarnedPoints);
        Assert.Equal(50, account.LifetimeRedeemedPoints);

        var redemption = Assert.Single(
            account.Entries,
            x => x.OrderId == _orderId &&
                 x.Type == LoyaltyEntryType.Redemption);

        Assert.Equal(
            LoyaltyEntryStatus.Completed,
            redemption.Status);

        var earning = Assert.Single(
            account.Entries,
            x => x.OrderId == _orderId &&
                 x.Type == LoyaltyEntryType.Earning);

        Assert.Equal(95, earning.Points);

        await using var checkout = CreateCheckoutContext();

        var message = await checkout.RewardEarningOutboxMessages
            .SingleAsync(x => x.OrderId == _orderId);

        Assert.NotNull(message.ProcessedAtUtc);
    }

    [Fact]
    public async Task RepeatedDelivery_ShouldNotRedeemOrEarnTwice()
    {
        await SeedAsync(reservePoints: true);

        Assert.True(await ProcessAsync());

        await using (var checkout = CreateCheckoutContext())
        {
            await checkout.RewardEarningOutboxMessages
                .Where(x => x.OrderId == _orderId)
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(
                        x => x.ProcessedAtUtc,
                        (DateTimeOffset?)null));
        }

        Assert.True(await ProcessAsync());

        await using var rewards = CreateRewardsContext();

        var account = await rewards.LoyaltyAccounts
            .Include(x => x.Entries)
            .SingleAsync(x => x.CustomerId == _customerId);

        Assert.Equal(145, account.AvailablePoints);
        Assert.Equal(0, account.ReservedPoints);
        Assert.Equal(195, account.LifetimeEarnedPoints);
        Assert.Equal(50, account.LifetimeRedeemedPoints);

        Assert.Single(
            account.Entries,
            x => x.OrderId == _orderId &&
                 x.Type == LoyaltyEntryType.Earning);

        Assert.Single(
            account.Entries,
            x => x.OrderId == _orderId &&
                 x.Type == LoyaltyEntryType.Redemption);
    }

    [Fact]
    public async Task MissingReservation_ShouldRollbackEarning()
    {
        await SeedAsync(reservePoints: false);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => ProcessAsync());

        await using var rewards = CreateRewardsContext();

        var account = await rewards.LoyaltyAccounts
            .Include(x => x.Entries)
            .SingleAsync(x => x.CustomerId == _customerId);

        Assert.Equal(100, account.AvailablePoints);
        Assert.Equal(0, account.ReservedPoints);
        Assert.Equal(100, account.LifetimeEarnedPoints);
        Assert.Equal(0, account.LifetimeRedeemedPoints);

        Assert.DoesNotContain(
            account.Entries,
            x => x.OrderId == _orderId);

        await using var checkout = CreateCheckoutContext();

        var message = await checkout.RewardEarningOutboxMessages
            .SingleAsync(x => x.OrderId == _orderId);

        Assert.Null(message.ProcessedAtUtc);
    }

    private async Task SeedAsync(bool reservePoints)
    {
        await using (var rewards = CreateRewardsContext())
        {
            var account = LoyaltyAccount.Create(
                _customerId);

            account.CreditPaidOrder(
                Guid.NewGuid(),
                100m);

            if (reservePoints)
            {
                account.ReserveRedemption(
                    _orderId,
                    50,
                    100m);
            }

            rewards.LoyaltyAccounts.Add(account);

            await rewards.SaveChangesAsync();
        }

        await using (var checkout = CreateCheckoutContext())
        {
            checkout.RewardEarningOutboxMessages.Add(
                RewardEarningOutboxMessage.Create(
                    _orderId,
                    _customerId,
                    95m,
                    DateTimeOffset.UtcNow,
                    50));

            await checkout.SaveChangesAsync();
        }
    }

    private async Task<bool> ProcessAsync()
    {
        await using var checkout = CreateCheckoutContext();
        await using var rewards = CreateRewardsContext();

        var processor = new RewardEarningOutboxProcessor(
            checkout,
            rewards);

        return await processor.ProcessOrderAsync(
            _orderId);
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