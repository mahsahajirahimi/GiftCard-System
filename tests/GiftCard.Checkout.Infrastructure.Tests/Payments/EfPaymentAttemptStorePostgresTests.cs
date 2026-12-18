using GiftCard.Checkout.Application.Payments.Abstractions;
using GiftCard.Checkout.Application.Payments.Models;
using GiftCard.Checkout.Application.Payments.UseCases;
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

public sealed class EfPaymentAttemptStorePostgresTests : IAsyncLifetime
{
    private DbContextOptions<CheckoutDbContext> _options = null!;
    private Order _order = null!;

    public async Task InitializeAsync()
    {
        var connectionString = Environment.GetEnvironmentVariable(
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
                    "Steam Gift Card",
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
            return;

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
    public async Task FirstReservation_ShouldPersistPendingPayment()
    {
        await using var db = CreateContext();

        var store = new EfPaymentAttemptStore(db);

        var result = await store.ReserveAsync(
            _order.Id,
            _order.CustomerId,
            Guid.NewGuid());

        Assert.True(result.IsNewAttempt);
        Assert.Equal(PaymentStatus.Pending, result.PaymentStatus);
        Assert.Equal(OrderStatus.PendingPayment, result.OrderStatus);

        await using var verificationDb = CreateContext();

        var payment = await verificationDb.Payments
            .SingleAsync(x => x.OrderId == _order.Id);

        Assert.Equal(result.PaymentId, payment.Id);
        Assert.Equal(PaymentStatus.Pending, payment.Status);
    }

    [Fact]
    public async Task SameKey_ShouldReturnExistingPayment()
    {
        var key = Guid.NewGuid();

        PaymentAttemptSnapshot first;

        await using (var db = CreateContext())
        {
            first = await new EfPaymentAttemptStore(db)
                .ReserveAsync(
                    _order.Id,
                    _order.CustomerId,
                    key);
        }

        await using (var db = CreateContext())
        {
            var second = await new EfPaymentAttemptStore(db)
                .ReserveAsync(
                    _order.Id,
                    _order.CustomerId,
                    key);

            Assert.Equal(first.PaymentId, second.PaymentId);
            Assert.False(second.IsNewAttempt);
        }

        await using var verificationDb = CreateContext();

        Assert.Equal(
            1,
            await verificationDb.Payments.CountAsync(
                x => x.OrderId == _order.Id));
    }

    [Fact]
    public async Task DifferentKeyWhilePending_ShouldBeRejected()
    {
        await using (var db = CreateContext())
        {
            await new EfPaymentAttemptStore(db)
                .ReserveAsync(
                    _order.Id,
                    _order.CustomerId,
                    Guid.NewGuid());
        }

        await using (var db = CreateContext())
        {
            await Assert.ThrowsAsync<InvalidOperationException>(
                () => new EfPaymentAttemptStore(db)
                    .ReserveAsync(
                        _order.Id,
                        _order.CustomerId,
                        Guid.NewGuid()));
        }

        await using var verificationDb = CreateContext();

        Assert.Equal(
            1,
            await verificationDb.Payments.CountAsync(
                x => x.OrderId == _order.Id));
    }

    [Fact]
    public async Task SuccessfulPayment_ShouldUpdateBothStates()
    {
        PaymentAttemptSnapshot reserved;

        await using (var db = CreateContext())
        {
            reserved = await new EfPaymentAttemptStore(db)
                .ReserveAsync(
                    _order.Id,
                    _order.CustomerId,
                    Guid.NewGuid());
        }

        await using (var db = CreateContext())
        {
            var result = await new EfPaymentAttemptStore(db)
                .CompleteAsync(
                    _order.Id,
                    reserved.PaymentId,
                    PaymentGatewayResult.Approved("tx-postgres"));

            Assert.Equal(PaymentStatus.Succeeded, result.PaymentStatus);
            Assert.Equal(OrderStatus.Fulfilled, result.OrderStatus);
        }

        await using var verificationDb = CreateContext();

        var order = await verificationDb.Orders
            .SingleAsync(x => x.Id == _order.Id);

        var payment = await verificationDb.Payments
            .SingleAsync(x => x.Id == reserved.PaymentId);

        Assert.Equal(OrderStatus.Fulfilled, order.Status);
        Assert.Equal(PaymentStatus.Succeeded, payment.Status);
        Assert.Equal("tx-postgres", payment.GatewayTransactionId);
    }

    [Fact]
    public async Task FailedPayment_ShouldAllowNewKeyRetry()
    {
        PaymentAttemptSnapshot first;

        await using (var db = CreateContext())
        {
            var store = new EfPaymentAttemptStore(db);

            first = await store.ReserveAsync(
                _order.Id,
                _order.CustomerId,
                Guid.NewGuid());

            await store.CompleteAsync(
                _order.Id,
                first.PaymentId,
                PaymentGatewayResult.Declined("Card declined"));
        }

        await using (var db = CreateContext())
        {
            var store = new EfPaymentAttemptStore(db);

            var retry = await store.ReserveAsync(
                _order.Id,
                _order.CustomerId,
                Guid.NewGuid());

            Assert.NotEqual(first.PaymentId, retry.PaymentId);
            Assert.True(retry.IsNewAttempt);

            await store.CompleteAsync(
                _order.Id,
                retry.PaymentId,
                PaymentGatewayResult.Approved("tx-retry"));
        }

        await using var verificationDb = CreateContext();

        var order = await verificationDb.Orders
            .SingleAsync(x => x.Id == _order.Id);

        var payments = await verificationDb.Payments
            .Where(x => x.OrderId == _order.Id)
            .ToListAsync();

        Assert.Equal(OrderStatus.Fulfilled, order.Status);
        Assert.Equal(2, payments.Count);

        Assert.Single(
            payments,
            x => x.Status == PaymentStatus.Failed);

        Assert.Single(
            payments,
            x => x.Status == PaymentStatus.Succeeded);
    }

    [Fact]
    public async Task RepeatedUseCaseRequest_ShouldChargeOnlyOnce()
    {
        var gateway = new CountingPaymentGateway();
        var key = Guid.NewGuid();

        PaymentAttemptSnapshot first;

        await using (var db = CreateContext())
        {
            var useCase = new ProcessIdempotentPaymentUseCase(
                new EfPaymentAttemptStore(db),
                gateway);

            first = await useCase.ExecuteAsync(
                _order.Id,
                _order.CustomerId,
                key);
        }

        await using (var db = CreateContext())
        {
            var useCase = new ProcessIdempotentPaymentUseCase(
                new EfPaymentAttemptStore(db),
                gateway);

            var second = await useCase.ExecuteAsync(
                _order.Id,
                _order.CustomerId,
                key);

            Assert.Equal(first.PaymentId, second.PaymentId);
            Assert.Equal(PaymentStatus.Succeeded, second.PaymentStatus);
            Assert.False(second.IsNewAttempt);
        }

        Assert.Equal(1, gateway.CallCount);
    }

    [Fact]
    public async Task ConcurrentSameKey_ShouldCreateOnePayment()
    {
        var key = Guid.NewGuid();

        var gate = new TaskCompletionSource<bool>(
            TaskCreationOptions.RunContinuationsAsynchronously);

        var ready = new TaskCompletionSource<bool>(
            TaskCreationOptions.RunContinuationsAsynchronously);

        var readyCount = 0;

        async Task<PaymentAttemptSnapshot> Reserve()
        {
            if (Interlocked.Increment(ref readyCount) == 2)
                ready.TrySetResult(true);

            await gate.Task;

            await using var db = CreateContext();

            return await new EfPaymentAttemptStore(db)
                .ReserveAsync(
                    _order.Id,
                    _order.CustomerId,
                    key);
        }

        var firstTask = Task.Run(Reserve);
        var secondTask = Task.Run(Reserve);

        await ready.Task.WaitAsync(TimeSpan.FromSeconds(10));
        gate.TrySetResult(true);

        var results = await Task.WhenAll(firstTask, secondTask);

        Assert.Equal(results[0].PaymentId, results[1].PaymentId);
        Assert.Single(results, x => x.IsNewAttempt);

        await using var verificationDb = CreateContext();

        Assert.Equal(
            1,
            await verificationDb.Payments.CountAsync(
                x => x.OrderId == _order.Id));
    }

    [Fact]
    public async Task ConcurrentDifferentKeys_ShouldAllowOnlyOnePending()
    {
        var gate = new TaskCompletionSource<bool>(
            TaskCreationOptions.RunContinuationsAsynchronously);

        var ready = new TaskCompletionSource<bool>(
            TaskCreationOptions.RunContinuationsAsynchronously);

        var readyCount = 0;

        async Task<bool> TryReserve(Guid key)
        {
            if (Interlocked.Increment(ref readyCount) == 2)
                ready.TrySetResult(true);

            await gate.Task;

            await using var db = CreateContext();

            try
            {
                await new EfPaymentAttemptStore(db)
                    .ReserveAsync(
                        _order.Id,
                        _order.CustomerId,
                        key);

                return true;
            }
            catch (InvalidOperationException)
            {
                return false;
            }
        }

        var firstTask = Task.Run(
            () => TryReserve(Guid.NewGuid()));

        var secondTask = Task.Run(
            () => TryReserve(Guid.NewGuid()));

        await ready.Task.WaitAsync(TimeSpan.FromSeconds(10));
        gate.TrySetResult(true);

        var results = await Task.WhenAll(firstTask, secondTask);

        Assert.Single(results, x => x);

        await using var verificationDb = CreateContext();

        Assert.Equal(
            1,
            await verificationDb.Payments.CountAsync(
                x => x.OrderId == _order.Id &&
                     x.Status == PaymentStatus.Pending));
    }

    [Fact]
    public async Task GetAsync_ShouldNotExposeAnotherCustomersPayment()
    {
        await using var db = CreateContext();

        var store = new EfPaymentAttemptStore(db);

        var reserved = await store.ReserveAsync(
            _order.Id,
            _order.CustomerId,
            Guid.NewGuid());

        var result = await store.GetAsync(
            _order.Id,
            Guid.NewGuid(),
            reserved.PaymentId);

        Assert.Null(result);
    }

    [Fact]
    public async Task ConcurrentCompletion_ShouldKeepConsistentFinalState()
    {
        PaymentAttemptSnapshot reserved;

        await using (var db = CreateContext())
        {
            reserved = await new EfPaymentAttemptStore(db)
                .ReserveAsync(
                    _order.Id,
                    _order.CustomerId,
                    Guid.NewGuid());
        }

        var ready = new TaskCompletionSource<bool>(
            TaskCreationOptions.RunContinuationsAsynchronously);

        var release = new TaskCompletionSource<bool>(
            TaskCreationOptions.RunContinuationsAsynchronously);

        var readyCount = 0;

        async Task<PaymentAttemptSnapshot> Complete(
            PaymentGatewayResult result)
        {
            await using var db = CreateContext();

            if (Interlocked.Increment(ref readyCount) == 2)
            {
                ready.TrySetResult(true);
            }

            await release.Task;

            return await new EfPaymentAttemptStore(db)
                .CompleteAsync(
                    _order.Id,
                    reserved.PaymentId,
                    result);
        }

        var firstTask = Task.Run(() =>
            Complete(PaymentGatewayResult.Approved("tx-first")));

        var secondTask = Task.Run(() =>
            Complete(PaymentGatewayResult.Declined("Card declined")));

        await ready.Task.WaitAsync(TimeSpan.FromSeconds(10));

        release.TrySetResult(true);

        var results = await Task.WhenAll(
            firstTask,
            secondTask);

        Assert.Equal(
            results[0].PaymentStatus,
            results[1].PaymentStatus);

        Assert.Equal(
            results[0].OrderStatus,
            results[1].OrderStatus);

        await using var verificationDb = CreateContext();

        var savedOrder = await verificationDb.Orders
            .SingleAsync(x => x.Id == _order.Id);

        var savedPayment = await verificationDb.Payments
            .SingleAsync(x => x.Id == reserved.PaymentId);

        Assert.Equal(
            savedPayment.Status,
            results[0].PaymentStatus);

        Assert.Equal(
            savedOrder.Status,
            results[0].OrderStatus);

        Assert.True(
            (savedPayment.Status == PaymentStatus.Succeeded &&
             savedOrder.Status == OrderStatus.Fulfilled)
            ||
            (savedPayment.Status == PaymentStatus.Failed &&
             savedOrder.Status == OrderStatus.PaymentFailed));
    }

    private CheckoutDbContext CreateContext()
    {
        return new CheckoutDbContext(_options);
    }

    private sealed class CountingPaymentGateway : IPaymentGateway
    {
        private int _callCount;

        public int CallCount => Volatile.Read(ref _callCount);

        public Task<PaymentGatewayResult> ChargeAsync(
            PaymentGatewayRequest request,
            CancellationToken cancellationToken = default)
        {
            Interlocked.Increment(ref _callCount);

            return Task.FromResult(
                PaymentGatewayResult.Approved("tx-counted"));
        }
    }
}