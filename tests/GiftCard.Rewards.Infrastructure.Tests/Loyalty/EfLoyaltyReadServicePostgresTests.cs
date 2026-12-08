using GiftCard.Rewards.Domain.Loyalty.Aggregates;
using GiftCard.Rewards.Infrastructure.Loyalty;
using GiftCard.Rewards.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;

namespace GiftCard.Rewards.Infrastructure.Tests.Loyalty;

public sealed class EfLoyaltyReadServicePostgresTests :
    IAsyncLifetime
{
    private readonly Guid _customerId = Guid.NewGuid();

    private DbContextOptions<RewardsDbContext> _options = null!;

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

        _options = new DbContextOptionsBuilder<RewardsDbContext>()
            .UseNpgsql(
                connectionString,
                options => options.MigrationsHistoryTable(
                    "__EFMigrationsHistory",
                    RewardsDbContext.Schema))
            .Options;

        await using var db = CreateContext();

        await db.Database.MigrateAsync();
    }

    public async Task DisposeAsync()
    {
        if (_options is null)
        {
            return;
        }

        await using var db = CreateContext();

        await db.LoyaltyAccounts
            .Where(x => x.CustomerId == _customerId)
            .ExecuteDeleteAsync();
    }

    [Fact]
    public async Task MissingAccount_ShouldReturnZeroBalance()
    {
        await using var db = CreateContext();

        var service = new EfLoyaltyReadService(db);

        var result = await service.GetBalanceAsync(
            _customerId);

        Assert.Equal(0, result.AvailablePoints);
        Assert.Equal(0, result.ReservedPoints);
        Assert.Equal(0, result.LifetimeEarnedPoints);
        Assert.Equal(0, result.LifetimeRedeemedPoints);
    }

    [Fact]
    public async Task ExistingAccount_ShouldReturnCurrentBalance()
    {
        await using (var db = CreateContext())
        {
            var account = LoyaltyAccount.Create(
                _customerId);

            account.CreditPaidOrder(
                Guid.NewGuid(),
                100m);

            account.ReserveRedemption(
                Guid.NewGuid(),
                50,
                100m);

            db.LoyaltyAccounts.Add(account);

            await db.SaveChangesAsync();
        }

        await using var db2 = CreateContext();

        var service = new EfLoyaltyReadService(db2);

        var result = await service.GetBalanceAsync(
            _customerId);

        Assert.Equal(50, result.AvailablePoints);
        Assert.Equal(50, result.ReservedPoints);
        Assert.Equal(100, result.LifetimeEarnedPoints);
        Assert.Equal(0, result.LifetimeRedeemedPoints);
    }

    [Fact]
    public async Task History_ShouldPaginateEntries()
    {
        await using (var db = CreateContext())
        {
            var account = LoyaltyAccount.Create(
                _customerId);

            account.CreditPaidOrder(
                Guid.NewGuid(),
                100m);

            var orderId = Guid.NewGuid();

            account.ReserveRedemption(
                orderId,
                50,
                100m);

            account.ConfirmRedemption(orderId);

            db.LoyaltyAccounts.Add(account);

            await db.SaveChangesAsync();
        }

        await using var db2 = CreateContext();

        var service = new EfLoyaltyReadService(db2);

        var firstPage = await service.GetHistoryAsync(
            _customerId,
            1,
            1);

        var secondPage = await service.GetHistoryAsync(
            _customerId,
            2,
            1);

        Assert.Equal(2, firstPage.TotalCount);
        Assert.Equal(2, secondPage.TotalCount);

        var first = Assert.Single(firstPage.Items);
        var second = Assert.Single(secondPage.Items);

        Assert.NotEqual(first.EntryId, second.EntryId);

        Assert.Contains(
            new[] { first, second },
            x => x.Type == "Earning" &&
                 x.Status == "Completed" &&
                 x.Points == 100);

        Assert.Contains(
            new[] { first, second },
            x => x.Type == "Redemption" &&
                 x.Status == "Completed" &&
                 x.Points == 50);
    }

    [Fact]
    public async Task MissingAccount_ShouldReturnEmptyHistory()
    {
        await using var db = CreateContext();

        var service = new EfLoyaltyReadService(db);

        var result = await service.GetHistoryAsync(
            _customerId,
            1,
            20);

        Assert.Equal(0, result.TotalCount);
        Assert.Empty(result.Items);
    }

    private RewardsDbContext CreateContext()
    {
        return new RewardsDbContext(_options);
    }
}