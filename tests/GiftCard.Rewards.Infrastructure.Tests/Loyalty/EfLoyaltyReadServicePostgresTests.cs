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

        Assert.NotNull(first.CreatedAtUtc);
        Assert.NotNull(second.CreatedAtUtc);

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

    [Fact]
    public async Task History_ShouldSortNewestFirstAndPutLegacyLast()
    {
        var olderOrderId = Guid.NewGuid();
        var newerOrderId = Guid.NewGuid();
        var legacyOrderId = Guid.NewGuid();

        await using (var db = CreateContext())
        {
            var account = LoyaltyAccount.Create(
                _customerId);

            account.CreditPaidOrder(olderOrderId, 10m);
            account.CreditPaidOrder(newerOrderId, 20m);
            account.CreditPaidOrder(legacyOrderId, 30m);

            db.LoyaltyAccounts.Add(account);

            await db.SaveChangesAsync();
        }

        var olderTime = new DateTimeOffset(
            2024, 1, 1, 0, 0, 0, TimeSpan.Zero);

        var newerTime = new DateTimeOffset(
            2025, 1, 1, 0, 0, 0, TimeSpan.Zero);

        await using (var db = CreateContext())
        {
            await db.LoyaltyEntries
                .Where(x => x.OrderId == olderOrderId)
                .ExecuteUpdateAsync(setters =>
                    setters.SetProperty(
                        x => x.CreatedAtUtc,
                        (DateTimeOffset?)olderTime));

            await db.LoyaltyEntries
                .Where(x => x.OrderId == newerOrderId)
                .ExecuteUpdateAsync(setters =>
                    setters.SetProperty(
                        x => x.CreatedAtUtc,
                        (DateTimeOffset?)newerTime));

            await db.LoyaltyEntries
                .Where(x => x.OrderId == legacyOrderId)
                .ExecuteUpdateAsync(setters =>
                    setters.SetProperty(
                        x => x.CreatedAtUtc,
                        (DateTimeOffset?)null));
        }

        await using var verificationDb = CreateContext();

        var service = new EfLoyaltyReadService(
            verificationDb);

        var firstPage = await service.GetHistoryAsync(
            _customerId,
            1,
            2);

        var secondPage = await service.GetHistoryAsync(
            _customerId,
            2,
            2);

        Assert.Equal(3, firstPage.TotalCount);
        Assert.Equal(3, secondPage.TotalCount);

        Assert.Collection(
            firstPage.Items,
            entry =>
            {
                Assert.Equal(newerOrderId, entry.OrderId);
                Assert.Equal(newerTime, entry.CreatedAtUtc);
            },
            entry =>
            {
                Assert.Equal(olderOrderId, entry.OrderId);
                Assert.Equal(olderTime, entry.CreatedAtUtc);
            });

        var legacyEntry = Assert.Single(
            secondPage.Items);

        Assert.Equal(
            legacyOrderId,
            legacyEntry.OrderId);

        Assert.Null(legacyEntry.CreatedAtUtc);
    }

    [Fact]
    public async Task EqualTimestamps_ShouldKeepPaginationStable()
    {
        var firstOrderId = Guid.NewGuid();
        var secondOrderId = Guid.NewGuid();

        await using (var db = CreateContext())
        {
            var account = LoyaltyAccount.Create(
                _customerId);

            account.CreditPaidOrder(firstOrderId, 10m);
            account.CreditPaidOrder(secondOrderId, 20m);

            db.LoyaltyAccounts.Add(account);

            await db.SaveChangesAsync();
        }

        var sameTime = new DateTimeOffset(
            2025, 6, 1, 12, 0, 0, TimeSpan.Zero);

        await using (var db = CreateContext())
        {
            await db.LoyaltyEntries
                .Where(x =>
                    x.OrderId == firstOrderId ||
                    x.OrderId == secondOrderId)
                .ExecuteUpdateAsync(setters =>
                    setters.SetProperty(
                        x => x.CreatedAtUtc,
                        (DateTimeOffset?)sameTime));
        }

        await using var verificationDb = CreateContext();

        var service = new EfLoyaltyReadService(
            verificationDb);

        var all = await service.GetHistoryAsync(
            _customerId,
            1,
            20);

        var firstPage = await service.GetHistoryAsync(
            _customerId,
            1,
            1);

        var secondPage = await service.GetHistoryAsync(
            _customerId,
            2,
            1);

        Assert.Equal(2, all.TotalCount);
        Assert.Equal(2, all.Items.Count);

        var first = Assert.Single(firstPage.Items);
        var second = Assert.Single(secondPage.Items);

        Assert.NotEqual(first.EntryId, second.EntryId);

        Assert.Equal(all.Items[0].EntryId, first.EntryId);
        Assert.Equal(all.Items[1].EntryId, second.EntryId);

        Assert.Equal(sameTime, first.CreatedAtUtc);
        Assert.Equal(sameTime, second.CreatedAtUtc);
    }

    [Fact]
    public async Task ConfirmRedemption_ShouldPreserveCreationTime()
    {
        var redemptionOrderId = Guid.NewGuid();

        await using (var db = CreateContext())
        {
            var account = LoyaltyAccount.Create(
                _customerId);

            account.CreditPaidOrder(
                Guid.NewGuid(),
                100m);

            account.ReserveRedemption(
                redemptionOrderId,
                25,
                100m);

            db.LoyaltyAccounts.Add(account);

            await db.SaveChangesAsync();
        }

        DateTimeOffset? originalTime;

        await using (var db = CreateContext())
        {
            var entry = await db.LoyaltyEntries
                .AsNoTracking()
                .SingleAsync(
                    x => x.OrderId == redemptionOrderId);

            originalTime = entry.CreatedAtUtc;

            Assert.NotNull(originalTime);
        }

        await using (var db = CreateContext())
        {
            var account = await db.LoyaltyAccounts
                .Include(x => x.Entries)
                .SingleAsync(
                    x => x.CustomerId == _customerId);

            account.ConfirmRedemption(
                redemptionOrderId);

            await db.SaveChangesAsync();
        }

        await using var verificationDb = CreateContext();

        var service = new EfLoyaltyReadService(
            verificationDb);

        var history = await service.GetHistoryAsync(
            _customerId,
            1,
            20);

        var redemption = Assert.Single(
            history.Items,
            x => x.OrderId == redemptionOrderId);

        Assert.Equal("Completed", redemption.Status);

        Assert.Equal(
            originalTime,
            redemption.CreatedAtUtc);
    }

    private RewardsDbContext CreateContext()
    {
        return new RewardsDbContext(_options);
    }
}