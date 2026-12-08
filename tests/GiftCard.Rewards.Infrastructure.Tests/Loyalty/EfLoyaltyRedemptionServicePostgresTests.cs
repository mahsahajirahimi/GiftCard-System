using GiftCard.Rewards.Domain.Exceptions;
using GiftCard.Rewards.Domain.Loyalty.Aggregates;
using GiftCard.Rewards.Domain.Loyalty.Enums;
using GiftCard.Rewards.Infrastructure.Loyalty;
using GiftCard.Rewards.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;

namespace GiftCard.Rewards.Infrastructure.Tests.Loyalty;

public sealed class EfLoyaltyRedemptionServicePostgresTests :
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
                npgsql => npgsql.MigrationsHistoryTable(
                    "__EFMigrationsHistory",
                    RewardsDbContext.Schema))
            .Options;

        await using var db = CreateContext();

        await db.Database.MigrateAsync();

        var account = LoyaltyAccount.Create(_customerId);

        account.CreditPaidOrder(Guid.NewGuid(), 100m);

        db.LoyaltyAccounts.Add(account);

        await db.SaveChangesAsync();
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
    public async Task Reservation_ShouldPersistReservedPoints()
    {
        var orderId = Guid.NewGuid();

        await using (var db = CreateContext())
        {
            var service = new EfLoyaltyRedemptionService(db);

            var discount = await service.ReserveAsync(
                _customerId,
                orderId,
                50,
                100m);

            Assert.Equal(5m, discount);
        }

        await using var verificationDb = CreateContext();

        var account = await verificationDb.LoyaltyAccounts
            .Include(x => x.Entries)
            .SingleAsync(x => x.CustomerId == _customerId);

        Assert.Equal(50, account.AvailablePoints);
        Assert.Equal(50, account.ReservedPoints);
        Assert.Equal(100, account.LifetimeEarnedPoints);
        Assert.Equal(0, account.LifetimeRedeemedPoints);

        var redemption = Assert.Single(
            account.Entries,
            x => x.Type == LoyaltyEntryType.Redemption);

        Assert.Equal(orderId, redemption.OrderId);
        Assert.Equal(50, redemption.Points);
        Assert.Equal(
            LoyaltyEntryStatus.Reserved,
            redemption.Status);
    }

    [Fact]
    public async Task Confirm_ShouldCompleteRedemption()
    {
        var orderId = Guid.NewGuid();

        await using (var db = CreateContext())
        {
            var service = new EfLoyaltyRedemptionService(db);

            await service.ReserveAsync(
                _customerId,
                orderId,
                50,
                100m);
        }

        await using (var db = CreateContext())
        {
            var service = new EfLoyaltyRedemptionService(db);

            await service.ConfirmAsync(
                _customerId,
                orderId);
        }

        await using var verificationDb = CreateContext();

        var account = await verificationDb.LoyaltyAccounts
            .Include(x => x.Entries)
            .SingleAsync(x => x.CustomerId == _customerId);

        Assert.Equal(50, account.AvailablePoints);
        Assert.Equal(0, account.ReservedPoints);
        Assert.Equal(50, account.LifetimeRedeemedPoints);

        var redemption = Assert.Single(
            account.Entries,
            x => x.Type == LoyaltyEntryType.Redemption);

        Assert.Equal(
            LoyaltyEntryStatus.Completed,
            redemption.Status);
    }

    [Fact]
    public async Task Release_ShouldRestoreAvailablePoints()
    {
        var orderId = Guid.NewGuid();

        await using (var db = CreateContext())
        {
            var service = new EfLoyaltyRedemptionService(db);

            await service.ReserveAsync(
                _customerId,
                orderId,
                50,
                100m);
        }

        await using (var db = CreateContext())
        {
            var service = new EfLoyaltyRedemptionService(db);

            await service.ReleaseAsync(
                _customerId,
                orderId);
        }

        await using var verificationDb = CreateContext();

        var account = await verificationDb.LoyaltyAccounts
            .Include(x => x.Entries)
            .SingleAsync(x => x.CustomerId == _customerId);

        Assert.Equal(100, account.AvailablePoints);
        Assert.Equal(0, account.ReservedPoints);
        Assert.Equal(0, account.LifetimeRedeemedPoints);

        var redemption = Assert.Single(
            account.Entries,
            x => x.Type == LoyaltyEntryType.Redemption);

        Assert.Equal(
            LoyaltyEntryStatus.Released,
            redemption.Status);
    }

    [Fact]
    public async Task InsufficientPoints_ShouldNotChangeBalance()
    {
        var orderId = Guid.NewGuid();

        await using (var db = CreateContext())
        {
            var service = new EfLoyaltyRedemptionService(db);

            await Assert.ThrowsAsync<RewardsDomainException>(
                () => service.ReserveAsync(
                    _customerId,
                    orderId,
                    150,
                    1000m));
        }

        await using var verificationDb = CreateContext();

        var account = await verificationDb.LoyaltyAccounts
            .Include(x => x.Entries)
            .SingleAsync(x => x.CustomerId == _customerId);

        Assert.Equal(100, account.AvailablePoints);
        Assert.Equal(0, account.ReservedPoints);

        Assert.DoesNotContain(
            account.Entries,
            x => x.OrderId == orderId);
    }

    [Fact]
    public async Task RepeatedReservation_ShouldNotReserveTwice()
    {
        var orderId = Guid.NewGuid();

        await using (var db = CreateContext())
        {
            var service = new EfLoyaltyRedemptionService(db);

            await service.ReserveAsync(
                _customerId,
                orderId,
                50,
                100m);
        }

        await using (var db = CreateContext())
        {
            var service = new EfLoyaltyRedemptionService(db);

            await service.ReserveAsync(
                _customerId,
                orderId,
                50,
                100m);
        }

        await using var verificationDb = CreateContext();

        var account = await verificationDb.LoyaltyAccounts
            .Include(x => x.Entries)
            .SingleAsync(x => x.CustomerId == _customerId);

        Assert.Equal(50, account.AvailablePoints);
        Assert.Equal(50, account.ReservedPoints);

        Assert.Single(
            account.Entries,
            x => x.OrderId == orderId &&
                 x.Type == LoyaltyEntryType.Redemption);
    }

    [Fact]
    public async Task ConcurrentReservations_ShouldPreventDoubleSpending()
    {
        var firstOrderId = Guid.NewGuid();
        var secondOrderId = Guid.NewGuid();

        async Task<bool> TryReserveAsync(Guid orderId)
        {
            await using var db = CreateContext();

            var service = new EfLoyaltyRedemptionService(db);

            try
            {
                await service.ReserveAsync(
                    _customerId,
                    orderId,
                    80,
                    100m);

                return true;
            }
            catch (RewardsDomainException)
            {
                return false;
            }
        }

        var results = await Task.WhenAll(
            TryReserveAsync(firstOrderId),
            TryReserveAsync(secondOrderId));

        Assert.Single(
            results,
            succeeded => succeeded);

        await using var verificationDb = CreateContext();

        var account = await verificationDb.LoyaltyAccounts
            .Include(x => x.Entries)
            .SingleAsync(x => x.CustomerId == _customerId);

        Assert.Equal(20, account.AvailablePoints);
        Assert.Equal(80, account.ReservedPoints);

        Assert.Single(
            account.Entries,
            x => x.Type == LoyaltyEntryType.Redemption &&
                 x.Status == LoyaltyEntryStatus.Reserved);
    }

    private RewardsDbContext CreateContext()
    {
        return new RewardsDbContext(_options);
    }
}