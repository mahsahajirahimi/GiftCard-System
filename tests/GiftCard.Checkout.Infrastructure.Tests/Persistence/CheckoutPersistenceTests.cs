
using GiftCard.Checkout.Domain.Ordering.Aggregates;
using GiftCard.Checkout.Domain.Ordering.Entities;
using GiftCard.Checkout.Domain.Ordering.Enums;
using GiftCard.Checkout.Domain.Payments.Aggregates;
using GiftCard.Checkout.Domain.Payments.Enums;
using GiftCard.Checkout.Infrastructure.Ordering;
using GiftCard.Checkout.Infrastructure.Payments;
using GiftCard.Checkout.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace GiftCard.Checkout.Infrastructure.Tests.Persistence;

public sealed class CheckoutPersistenceTests
{
    private static Order CreateOrder()
    {
        var item = new OrderItem(
            Guid.NewGuid(),
            "Steam Gift Card",
            2,
            20m,
            25m);

        return Order.Place(
            Guid.NewGuid(),
            new[] { item },
            discountUsd: 5m);
    }

    [Fact]
    public async Task Order_ShouldSurviveDbContextRecreation()
    {
        await using var connection =
            new SqliteConnection("Data Source=:memory:");

        await connection.OpenAsync();

        var options =
            new DbContextOptionsBuilder<CheckoutDbContext>()
                .UseSqlite(connection)
                .Options;

        var order = CreateOrder();

        await using (var db = new CheckoutDbContext(options))
        {
            await db.Database.EnsureCreatedAsync();

            await new EfOrderRepository(db).AddAsync(order);
        }

        await using (var db = new CheckoutDbContext(options))
        {
            var repository = new EfOrderRepository(db);

            var restored = await repository.GetByIdAsync(
                order.Id);

            Assert.NotNull(restored);
            Assert.Single(restored.Items);
            Assert.Equal(40m, restored.SubtotalUsd);
            Assert.Equal(5m, restored.DiscountUsd);
            Assert.Equal(35m, restored.TotalUsd);
            Assert.Equal(
                OrderStatus.PendingPayment,
                restored.Status);
            Assert.Equal(2, restored.Items[0].Quantity);

            restored.MarkPaid();

            await repository.SaveAsync(restored);
        }

        await using (var db = new CheckoutDbContext(options))
        {
            var restored = await new EfOrderRepository(db)
                .GetByIdAsync(order.Id);

            Assert.NotNull(restored);
            Assert.Equal(OrderStatus.Paid, restored.Status);
            Assert.Single(restored.Items);
        }
    }

    [Fact]
    public async Task Payment_ShouldSurviveDbContextRecreation()
    {
        await using var connection =
            new SqliteConnection("Data Source=:memory:");

        await connection.OpenAsync();

        var options =
            new DbContextOptionsBuilder<CheckoutDbContext>()
                .UseSqlite(connection)
                .Options;

        var order = CreateOrder();

        var payment = Payment.Start(
            order.Id,
            order.TotalUsd);

        await using (var db = new CheckoutDbContext(options))
        {
            await db.Database.EnsureCreatedAsync();

            await new EfOrderRepository(db).AddAsync(order);

            await new EfPaymentRepository(db).AddAsync(payment);
        }

        await using (var db = new CheckoutDbContext(options))
        {
            var repository = new EfPaymentRepository(db);

            var restored =
                await repository.GetLatestByOrderIdAsync(
                    order.Id);

            Assert.NotNull(restored);
            Assert.Equal(PaymentStatus.Pending, restored.Status);

            restored.Succeed("txn-test-123");

            await repository.SaveAsync(restored);
        }

        await using (var db = new CheckoutDbContext(options))
        {
            var restored = await new EfPaymentRepository(db)
                .GetLatestByOrderIdAsync(order.Id);

            Assert.NotNull(restored);

            Assert.Equal(
                PaymentStatus.Succeeded,
                restored.Status);

            Assert.Equal(
                "txn-test-123",
                restored.GatewayTransactionId);
        }
    }
}