using GiftCard.Checkout.Application.Payments.Models;
using GiftCard.Checkout.Domain.Ordering.Aggregates;
using GiftCard.Checkout.Domain.Ordering.Entities;
using GiftCard.Checkout.Domain.Ordering.Enums;
using GiftCard.Checkout.Domain.Payments.Enums;
using GiftCard.Checkout.Infrastructure.Payments;
using GiftCard.Checkout.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;

namespace GiftCard.Checkout.Infrastructure.Tests.Payments;

public sealed class RewardEarningOutboxPostgresTests : IAsyncLifetime
{
    private DbContextOptions<CheckoutDbContext> _options = null!;
    private Order _order = null!;

    public async Task InitializeAsync()
    {
        var connectionString =
            Environment.GetEnvironmentVariable(
                "GIFTCARD_CHECKOUT_TEST_DB");

        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                "GIFTCARD_CHECKOUT_TEST_DB is required.");
        }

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

        _options = new DbContextOptionsBuilder<CheckoutDbContext>()
            .UseNpgsql(
                connectionString,
                options => options.MigrationsHistoryTable(
                    "__EFMigrationsHistory",
                    CheckoutDbContext.Schema))
            .Options;

        await using var db = CreateContext();

        await db.Database.MigrateAsync();

        _order = Order.Place(
            Guid.NewGuid(),
            new[]
            {
                new OrderItem(
                    Guid.NewGuid(),
                    "Digital Gift Card",
                    2,
                    25m,
                    25m)
            });

        await db.Orders.AddAsync(_order);
        await db.SaveChangesAsync();
    }

    public async Task DisposeAsync()
    {
        if (_options is null || _order is null)
        {
            return;
        }

        await using var db = CreateContext();

        await db.RewardEarningOutboxMessages
            .Where(x => x.OrderId == _order.Id)
            .ExecuteDeleteAsync();

        await db.IssuedGiftCards
            .Where(x => x.OrderId == _order.Id)
            .ExecuteDeleteAsync();

        await db.Payments
            .Where(x => x.OrderId == _order.Id)
            .ExecuteDeleteAsync();

        var order = await db.Orders
            .Include(x => x.Items)
            .SingleOrDefaultAsync(x => x.Id == _order.Id);

        if (order is not null)
        {
            db.Orders.Remove(order);
            await db.SaveChangesAsync();
        }
    }

    [Fact]
    public async Task SuccessfulPayment_ShouldCreateOneRewardMessage()
    {
        var paymentId = await ReservePaymentAsync();

        await using (var db = CreateContext())
        {
            var store = new EfPaymentAttemptStore(db);

            var result = await store.CompleteAsync(
                _order.Id,
                paymentId,
                PaymentGatewayResult.Approved("tx-reward-success"));

            Assert.Equal(
                PaymentStatus.Succeeded,
                result.PaymentStatus);

            Assert.Equal(
                OrderStatus.Fulfilled,
                result.OrderStatus);
        }

        await using var verificationDb = CreateContext();

        var message = await verificationDb
            .RewardEarningOutboxMessages
            .SingleAsync(x => x.OrderId == _order.Id);

        Assert.NotEqual(Guid.Empty, message.Id);
        Assert.Equal(_order.Id, message.OrderId);
        Assert.Equal(_order.CustomerId, message.CustomerId);
        Assert.Equal(_order.TotalUsd, message.PaidAmountUsd);
        Assert.Null(message.ProcessedAtUtc);

        Assert.Equal(
            2,
            await verificationDb.IssuedGiftCards
                .CountAsync(x => x.OrderId == _order.Id));
    }

    [Fact]
    public async Task FailedPayment_ShouldNotCreateRewardMessage()
    {
        var paymentId = await ReservePaymentAsync();

        await using (var db = CreateContext())
        {
            var store = new EfPaymentAttemptStore(db);

            var result = await store.CompleteAsync(
                _order.Id,
                paymentId,
                PaymentGatewayResult.Declined("Card declined"));

            Assert.Equal(
                PaymentStatus.Failed,
                result.PaymentStatus);

            Assert.Equal(
                OrderStatus.PaymentFailed,
                result.OrderStatus);
        }

        await using var verificationDb = CreateContext();

        var count = await verificationDb
            .RewardEarningOutboxMessages
            .CountAsync(x => x.OrderId == _order.Id);

        Assert.Equal(0, count);
    }

    [Fact]
    public async Task RepeatedCompletion_ShouldNotDuplicateRewardMessage()
    {
        var paymentId = await ReservePaymentAsync();

        await using (var db = CreateContext())
        {
            var store = new EfPaymentAttemptStore(db);

            await store.CompleteAsync(
                _order.Id,
                paymentId,
                PaymentGatewayResult.Approved("tx-reward-repeat"));
        }

        await using (var db = CreateContext())
        {
            var store = new EfPaymentAttemptStore(db);

            var result = await store.CompleteAsync(
                _order.Id,
                paymentId,
                PaymentGatewayResult.Approved("tx-reward-repeat"));

            Assert.Equal(
                PaymentStatus.Succeeded,
                result.PaymentStatus);
        }

        await using var verificationDb = CreateContext();

        var message = await verificationDb
            .RewardEarningOutboxMessages
            .SingleAsync(x => x.OrderId == _order.Id);

        Assert.Null(message.ProcessedAtUtc);
    }

    [Fact]
    public async Task FailedPaymentThenSuccessfulRetry_ShouldCreateOneMessage()
    {
        var firstPaymentId = await ReservePaymentAsync();

        await using (var db = CreateContext())
        {
            var store = new EfPaymentAttemptStore(db);

            await store.CompleteAsync(
                _order.Id,
                firstPaymentId,
                PaymentGatewayResult.Declined("Card declined"));
        }

        Guid secondPaymentId;

        await using (var db = CreateContext())
        {
            var store = new EfPaymentAttemptStore(db);

            var reserved = await store.ReserveAsync(
                _order.Id,
                _order.CustomerId,
                Guid.NewGuid());

            secondPaymentId = reserved.PaymentId;

            Assert.NotEqual(firstPaymentId, secondPaymentId);

            await store.CompleteAsync(
                _order.Id,
                secondPaymentId,
                PaymentGatewayResult.Approved("tx-reward-retry"));
        }

        await using var verificationDb = CreateContext();

        var message = await verificationDb
            .RewardEarningOutboxMessages
            .SingleAsync(x => x.OrderId == _order.Id);

        Assert.Equal(_order.CustomerId, message.CustomerId);
        Assert.Equal(_order.TotalUsd, message.PaidAmountUsd);

        Assert.Equal(
            2,
            await verificationDb.Payments
                .CountAsync(x => x.OrderId == _order.Id));
    }

    private async Task<Guid> ReservePaymentAsync()
    {
        await using var db = CreateContext();

        var store = new EfPaymentAttemptStore(db);

        var reserved = await store.ReserveAsync(
            _order.Id,
            _order.CustomerId,
            Guid.NewGuid());

        Assert.True(reserved.IsNewAttempt);

        Assert.Equal(
            PaymentStatus.Pending,
            reserved.PaymentStatus);

        return reserved.PaymentId;
    }

    private CheckoutDbContext CreateContext()
    {
        return new CheckoutDbContext(_options);
    }
}