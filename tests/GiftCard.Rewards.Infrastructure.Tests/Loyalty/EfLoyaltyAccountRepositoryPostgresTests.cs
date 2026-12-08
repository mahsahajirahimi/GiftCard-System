using GiftCard.Rewards.Domain.Loyalty.Aggregates;
using GiftCard.Rewards.Domain.Loyalty.Enums;
using GiftCard.Rewards.Infrastructure.Loyalty;
using GiftCard.Rewards.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;

namespace GiftCard.Rewards.Infrastructure.Tests.Loyalty;

public sealed class EfLoyaltyAccountRepositoryPostgresTests :
    IAsyncLifetime
{
    private readonly Guid _customerId = Guid.NewGuid();
    private readonly Guid _otherCustomerId = Guid.NewGuid();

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

        await using var db = CreateContext();

        await db.Database.MigrateAsync();
    }

    public async Task DisposeAsync()
    {
        if (string.IsNullOrWhiteSpace(_connectionString))
            return;

        await using var db = CreateContext();

        await db.LoyaltyAccounts
            .Where(x =>
                x.CustomerId == _customerId ||
                x.CustomerId == _otherCustomerId)
            .ExecuteDeleteAsync();
    }

    [Fact]
    public async Task NewAccount_ShouldPersistAndLoad()
    {
        await CreateAccountAsync();

        await using var db = CreateContext();

        var repository = new EfLoyaltyAccountRepository(db);

        var account = await repository.GetByCustomerIdAsync(
            _customerId);

        Assert.NotNull(account);
        Assert.Equal(_customerId, account.CustomerId);
        Assert.Equal(0, account.AvailablePoints);
        Assert.Equal(0, account.ReservedPoints);
        Assert.Empty(account.Entries);
    }

    [Fact]
    public async Task Earning_ShouldPersistAndRemainIdempotent()
    {
        await CreateAccountAsync();

        var orderId = Guid.NewGuid();

        await using (var db = CreateContext())
        {
            var repository = new EfLoyaltyAccountRepository(db);

            var account = await repository.GetByCustomerIdAsync(
                _customerId);

            Assert.NotNull(account);

            var earned = account.CreditPaidOrder(
                orderId,
                25.50m);

            Assert.Equal(25, earned);

            await repository.SaveAsync(account);
        }

        await using (var db = CreateContext())
        {
            var repository = new EfLoyaltyAccountRepository(db);

            var account = await repository.GetByCustomerIdAsync(
                _customerId);

            Assert.NotNull(account);

            var earned = account.CreditPaidOrder(
                orderId,
                25.50m);

            Assert.Equal(0, earned);

            await repository.SaveAsync(account);
        }

        await using var verificationDb = CreateContext();

        var saved = await verificationDb.LoyaltyAccounts
            .Include(x => x.Entries)
            .SingleAsync(x => x.CustomerId == _customerId);

        Assert.Equal(25, saved.AvailablePoints);
        Assert.Equal(25, saved.LifetimeEarnedPoints);

        var entry = Assert.Single(saved.Entries);

        Assert.Equal(orderId, entry.OrderId);
        Assert.Equal(25, entry.Points);
        Assert.Equal(25.50m, entry.PaidAmountUsd);
        Assert.Equal(LoyaltyEntryType.Earning, entry.Type);
        Assert.Equal(LoyaltyEntryStatus.Completed, entry.Status);
    }

    [Fact]
    public async Task Redemption_ShouldPersistReservationAndConfirmation()
    {
        await CreateAccountAsync();

        var earningOrderId = Guid.NewGuid();
        var redemptionOrderId = Guid.NewGuid();

        await using (var db = CreateContext())
        {
            var repository = new EfLoyaltyAccountRepository(db);

            var account = await repository.GetByCustomerIdAsync(
                _customerId);

            Assert.NotNull(account);

            account.CreditPaidOrder(earningOrderId, 100m);

            await repository.SaveAsync(account);
        }

        await using (var db = CreateContext())
        {
            var repository = new EfLoyaltyAccountRepository(db);

            var account = await repository.GetByCustomerIdAsync(
                _customerId);

            Assert.NotNull(account);

            var discount = account.ReserveRedemption(
                redemptionOrderId,
                50,
                100m);

            Assert.Equal(5m, discount);
            Assert.Equal(50, account.AvailablePoints);
            Assert.Equal(50, account.ReservedPoints);

            await repository.SaveAsync(account);
        }

        await using (var db = CreateContext())
        {
            var repository = new EfLoyaltyAccountRepository(db);

            var account = await repository.GetByCustomerIdAsync(
                _customerId);

            Assert.NotNull(account);

            account.ConfirmRedemption(redemptionOrderId);

            await repository.SaveAsync(account);
        }

        await using var verificationDb = CreateContext();

        var saved = await verificationDb.LoyaltyAccounts
            .Include(x => x.Entries)
            .SingleAsync(x => x.CustomerId == _customerId);

        Assert.Equal(50, saved.AvailablePoints);
        Assert.Equal(0, saved.ReservedPoints);
        Assert.Equal(50, saved.LifetimeRedeemedPoints);

        var redemption = Assert.Single(
            saved.Entries,
            x => x.Type == LoyaltyEntryType.Redemption);

        Assert.Equal(
            LoyaltyEntryStatus.Completed,
            redemption.Status);
    }

    [Fact]
    public async Task ReleasedRedemption_ShouldRestorePoints()
    {
        await CreateAccountAsync();

        var redemptionOrderId = Guid.NewGuid();

        await using (var db = CreateContext())
        {
            var repository = new EfLoyaltyAccountRepository(db);

            var account = await repository.GetByCustomerIdAsync(
                _customerId);

            Assert.NotNull(account);

            account.CreditPaidOrder(Guid.NewGuid(), 100m);

            account.ReserveRedemption(
                redemptionOrderId,
                50,
                100m);

            await repository.SaveAsync(account);
        }

        await using (var db = CreateContext())
        {
            var repository = new EfLoyaltyAccountRepository(db);

            var account = await repository.GetByCustomerIdAsync(
                _customerId);

            Assert.NotNull(account);

            account.ReleaseRedemption(redemptionOrderId);

            await repository.SaveAsync(account);
        }

        await using var verificationDb = CreateContext();

        var saved = await verificationDb.LoyaltyAccounts
            .Include(x => x.Entries)
            .SingleAsync(x => x.CustomerId == _customerId);

        Assert.Equal(100, saved.AvailablePoints);
        Assert.Equal(0, saved.ReservedPoints);
        Assert.Equal(0, saved.LifetimeRedeemedPoints);

        var redemption = Assert.Single(
            saved.Entries,
            x => x.Type == LoyaltyEntryType.Redemption);

        Assert.Equal(
            LoyaltyEntryStatus.Released,
            redemption.Status);
    }

    [Fact]
    public async Task DuplicateCustomerAccount_ShouldBeRejected()
    {
        await CreateAccountAsync();

        await using var db = CreateContext();

        var repository = new EfLoyaltyAccountRepository(db);

        var secondAccount = LoyaltyAccount.Create(
            _customerId);

        await Assert.ThrowsAsync<DbUpdateException>(
            () => repository.AddAsync(secondAccount));

        await using var verificationDb = CreateContext();

        Assert.Equal(
            1,
            await verificationDb.LoyaltyAccounts.CountAsync(
                x => x.CustomerId == _customerId));
    }

    [Fact]
    public async Task SameOrderCannotEarnPointsForTwoAccounts()
    {
        var orderId = Guid.NewGuid();

        var firstAccount = LoyaltyAccount.Create(
            _customerId);

        firstAccount.CreditPaidOrder(orderId, 100m);

        await using (var db = CreateContext())
        {
            var repository = new EfLoyaltyAccountRepository(db);

            await repository.AddAsync(firstAccount);
        }

        var secondAccount = LoyaltyAccount.Create(
            _otherCustomerId);

        secondAccount.CreditPaidOrder(orderId, 100m);

        await using (var db = CreateContext())
        {
            var repository = new EfLoyaltyAccountRepository(db);

            await Assert.ThrowsAsync<DbUpdateException>(
                () => repository.AddAsync(secondAccount));
        }

        await using var verificationDb = CreateContext();

        Assert.Equal(
            1,
            await verificationDb.LoyaltyEntries.CountAsync(
                x => x.OrderId == orderId &&
                     x.Type == LoyaltyEntryType.Earning));
    }

    private async Task CreateAccountAsync()
    {
        await using var db = CreateContext();

        var repository = new EfLoyaltyAccountRepository(db);

        await repository.AddAsync(
            LoyaltyAccount.Create(_customerId));
    }

    private RewardsDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<RewardsDbContext>()
            .UseNpgsql(
                _connectionString,
                npgsql => npgsql.MigrationsHistoryTable(
                    "__EFMigrationsHistory",
                    RewardsDbContext.Schema))
            .Options;

        return new RewardsDbContext(options);
    }
}