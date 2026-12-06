using GiftCard.Checkout.Application.Payments.Abstractions;
using GiftCard.Checkout.Application.Payments.Models;
using GiftCard.Checkout.Application.Payments.UseCases;
using GiftCard.Checkout.Domain.Ordering.Aggregates;
using GiftCard.Checkout.Domain.Ordering.Entities;
using GiftCard.Checkout.Domain.Ordering.Enums;
using GiftCard.Checkout.Domain.Payments.Enums;
using GiftCard.Checkout.Infrastructure.Ordering;
using GiftCard.Checkout.Infrastructure.Payments;
using GiftCard.Checkout.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace GiftCard.Checkout.Infrastructure.Tests.Persistence;

public sealed class OrderPaymentUnitOfWorkTests
{
    private static Order CreateOrder()
    {
        var item = new OrderItem(
            Guid.NewGuid(),
            "Steam Gift Card",
            2,
            25m,
            25m);

        return Order.Place(
            Guid.NewGuid(),
            new[] { item });
    }

    private static DbContextOptions<CheckoutDbContext> CreateOptions(
        SqliteConnection connection)
    {
        return new DbContextOptionsBuilder<CheckoutDbContext>()
            .UseSqlite(connection)
            .Options;
    }

    private static ProcessOrderPaymentUseCase CreateUseCase(
        CheckoutDbContext db,
        PaymentGatewayResult gatewayResult)
    {
        var orders = new EfOrderRepository(db);

        var gateway = new FakePaymentGateway(gatewayResult);

        var evaluate = new EvaluatePaymentUseCase(gateway);

        var unitOfWork = new EfOrderPaymentUnitOfWork(db);

        return new ProcessOrderPaymentUseCase(
            orders,
            evaluate,
            unitOfWork);
    }

    [Fact]
    public async Task SuccessfulPayment_ShouldPersistOrderAndPayment()
    {
        await using var connection =
            new SqliteConnection("Data Source=:memory:");

        await connection.OpenAsync();

        var options = CreateOptions(connection);
        var order = CreateOrder();

        await using (var db = new CheckoutDbContext(options))
        {
            await db.Database.EnsureCreatedAsync();

            await new EfOrderRepository(db)
                .AddAsync(order);
        }

        await using (var db = new CheckoutDbContext(options))
        {
            var useCase = CreateUseCase(
                db,
                PaymentGatewayResult.Approved("txn-success"));

            var result = await useCase.ExecuteAsync(
                order.Id,
                order.CustomerId);

            Assert.Equal(
                OrderStatus.Paid,
                result.Order.Status);

            Assert.Equal(
                PaymentStatus.Succeeded,
                result.Payment.Status);
        }

        await using (var db = new CheckoutDbContext(options))
        {
            var savedOrder = await db.Orders
                .SingleAsync(x => x.Id == order.Id);

            var savedPayment = await db.Payments
                .SingleAsync(x => x.OrderId == order.Id);

            Assert.Equal(
                OrderStatus.Paid,
                savedOrder.Status);

            Assert.Equal(
                PaymentStatus.Succeeded,
                savedPayment.Status);

            Assert.Equal(
                "txn-success",
                savedPayment.GatewayTransactionId);
        }
    }

    [Fact]
    public async Task FailedPayment_ShouldPersistBothFailedStates()
    {
        await using var connection =
            new SqliteConnection("Data Source=:memory:");

        await connection.OpenAsync();

        var options = CreateOptions(connection);
        var order = CreateOrder();

        await using (var db = new CheckoutDbContext(options))
        {
            await db.Database.EnsureCreatedAsync();

            await new EfOrderRepository(db)
                .AddAsync(order);
        }

        await using (var db = new CheckoutDbContext(options))
        {
            var useCase = CreateUseCase(
                db,
                PaymentGatewayResult.Declined("Card declined"));

            await useCase.ExecuteAsync(
                order.Id,
                order.CustomerId);
        }

        await using (var db = new CheckoutDbContext(options))
        {
            var savedOrder = await db.Orders
                .SingleAsync(x => x.Id == order.Id);

            var savedPayment = await db.Payments
                .SingleAsync(x => x.OrderId == order.Id);

            Assert.Equal(
                OrderStatus.PaymentFailed,
                savedOrder.Status);

            Assert.Equal(
                PaymentStatus.Failed,
                savedPayment.Status);

            Assert.Equal(
                "Card declined",
                savedPayment.FailureReason);
        }
    }

    [Fact]
    public async Task DatabaseFailure_ShouldRollbackOrderAndPayment()
    {
        await using var connection =
            new SqliteConnection("Data Source=:memory:");

        await connection.OpenAsync();

        var options = CreateOptions(connection);
        var order = CreateOrder();

        await using (var db = new CheckoutDbContext(options))
        {
            await db.Database.EnsureCreatedAsync();

            await new EfOrderRepository(db)
                .AddAsync(order);

            await db.Database.ExecuteSqlRawAsync(
                """
                CREATE TRIGGER reject_payments
                BEFORE INSERT ON "payments"
                BEGIN
                    SELECT RAISE(
                        ABORT,
                        'Simulated payment insert failure'
                    );
                END;
                """);
        }

        await using (var db = new CheckoutDbContext(options))
        {
            var useCase = CreateUseCase(
                db,
                PaymentGatewayResult.Approved("txn-rollback"));

            await Assert.ThrowsAsync<DbUpdateException>(
                () => useCase.ExecuteAsync(
                    order.Id,
                    order.CustomerId));
        }

        await using (var db = new CheckoutDbContext(options))
        {
            var savedOrder = await db.Orders
                .SingleAsync(x => x.Id == order.Id);

            var paymentsCount = await db.Payments
                .CountAsync(x => x.OrderId == order.Id);

            Assert.Equal(
                OrderStatus.PendingPayment,
                savedOrder.Status);

            Assert.Equal(0, paymentsCount);
        }
    }

    private sealed class FakePaymentGateway : IPaymentGateway
    {
        private readonly PaymentGatewayResult _result;

        public FakePaymentGateway(
            PaymentGatewayResult result)
        {
            _result = result;
        }

        public Task<PaymentGatewayResult> ChargeAsync(
            PaymentGatewayRequest request,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            return Task.FromResult(_result);
        }
    }
}