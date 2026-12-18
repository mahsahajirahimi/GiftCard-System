using GiftCard.Checkout.Application.Payments.Models;
using GiftCard.Checkout.Domain.GiftCards.Enums;
using GiftCard.Checkout.Domain.Ordering.Aggregates;
using GiftCard.Checkout.Domain.Ordering.Entities;
using GiftCard.Checkout.Domain.Ordering.Enums;
using GiftCard.Checkout.Domain.Payments.Enums;
using GiftCard.Checkout.Infrastructure.Payments;
using GiftCard.Checkout.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Npgsql;
using Xunit;

namespace GiftCard.Checkout.Infrastructure.Tests.Payments;

public sealed class PaymentGiftCardIssuancePostgresTests :
    IAsyncLifetime
{
    private string _connectionString = null!;
    private Order _order = null!;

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

        _order = Order.Place(
            Guid.NewGuid(),
            new[]
            {
                new OrderItem(
                    Guid.NewGuid(),
                    "Steam Gift Card",
                    2,
                    25m,
                    25m),
                new OrderItem(
                    Guid.NewGuid(),
                    "Amazon Gift Card",
                    1,
                    50m,
                    50m)
            });

        await db.Orders.AddAsync(_order);
        await db.SaveChangesAsync();
    }

    public async Task DisposeAsync()
    {
        if (string.IsNullOrWhiteSpace(_connectionString) ||
            _order is null)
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
    public async Task SuccessfulPayment_ShouldIssueCardsForEveryUnit()
    {
        var paymentId = await ReservePaymentAsync();

        await using (var db = CreateContext())
        {
            var store = new EfPaymentAttemptStore(db);

            var result = await store.CompleteAsync(
                _order.Id,
                paymentId,
                PaymentGatewayResult.Approved("tx-gift-success"));

            Assert.Equal(
                PaymentStatus.Succeeded,
                result.PaymentStatus);

            Assert.Equal(
                OrderStatus.Fulfilled,
                result.OrderStatus);
        }

        await using var verificationDb = CreateContext();

        var cards = await verificationDb.IssuedGiftCards
            .Where(x => x.OrderId == _order.Id)
            .ToListAsync();

        Assert.Equal(3, cards.Count);

        Assert.All(cards, card =>
        {
            Assert.Equal(_order.Id, card.OrderId);
            Assert.Equal(GiftCardStatus.Issued, card.Status);
            Assert.NotEqual(Guid.Empty, card.Id);
            Assert.NotEmpty(card.Code);
            Assert.True(
                card.ExpiresAtUtc > card.IssuedAtUtc);
        });

        Assert.Equal(
            3,
            cards.Select(x => x.Code).Distinct().Count());

        Assert.Equal(
            3,
            cards.Select(x => x.Id).Distinct().Count());

        var firstItem = _order.Items[0];
        var secondItem = _order.Items[1];

        var firstItemCards = cards
            .Where(x => x.OrderItemId == firstItem.Id)
            .OrderBy(x => x.UnitNumber)
            .ToArray();

        var secondItemCards = cards
            .Where(x => x.OrderItemId == secondItem.Id)
            .ToArray();

        Assert.Equal(2, firstItemCards.Length);
        Assert.Single(secondItemCards);

        Assert.Equal(1, firstItemCards[0].UnitNumber);
        Assert.Equal(2, firstItemCards[1].UnitNumber);

        Assert.All(firstItemCards, card =>
            Assert.Equal(25m, card.FaceValueUsd));

        Assert.Equal(
            50m,
            secondItemCards[0].FaceValueUsd);
    }

    [Fact]
    public async Task FailedPayment_ShouldNotIssueCards()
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

        var order = await verificationDb.Orders
            .SingleAsync(x => x.Id == _order.Id);

        var payment = await verificationDb.Payments
            .SingleAsync(x => x.Id == paymentId);

        var cardCount = await verificationDb.IssuedGiftCards
            .CountAsync(x => x.OrderId == _order.Id);

        Assert.Equal(OrderStatus.PaymentFailed, order.Status);
        Assert.Equal(PaymentStatus.Failed, payment.Status);
        Assert.Equal(0, cardCount);
    }

    [Fact]
    public async Task RepeatedCompletion_ShouldNotDuplicateCards()
    {
        var paymentId = await ReservePaymentAsync();

        Guid[] firstCardIds;

        await using (var db = CreateContext())
        {
            var store = new EfPaymentAttemptStore(db);

            await store.CompleteAsync(
                _order.Id,
                paymentId,
                PaymentGatewayResult.Approved("tx-repeat"));

            firstCardIds = await db.IssuedGiftCards
                .Where(x => x.OrderId == _order.Id)
                .Select(x => x.Id)
                .OrderBy(x => x)
                .ToArrayAsync();
        }

        await using (var db = CreateContext())
        {
            var store = new EfPaymentAttemptStore(db);

            var second = await store.CompleteAsync(
                _order.Id,
                paymentId,
                PaymentGatewayResult.Approved("tx-repeat"));

            Assert.Equal(
                PaymentStatus.Succeeded,
                second.PaymentStatus);

            Assert.Equal(
                OrderStatus.Fulfilled,
                second.OrderStatus);
        }

        await using var verificationDb = CreateContext();

        var secondCardIds = await verificationDb.IssuedGiftCards
            .Where(x => x.OrderId == _order.Id)
            .Select(x => x.Id)
            .OrderBy(x => x)
            .ToArrayAsync();

        Assert.Equal(3, firstCardIds.Length);
        Assert.Equal(firstCardIds, secondCardIds);
    }

    [Fact]
    public async Task IssuanceFailure_ShouldRollbackPaymentAndOrder()
    {
        var paymentId = await ReservePaymentAsync();

        var interceptor = new FailOnSecondSaveInterceptor();

        await using (var db = CreateContext(interceptor))
        {
            var store = new EfPaymentAttemptStore(db);

            var exception =
                await Assert.ThrowsAsync<InvalidOperationException>(
                    () => store.CompleteAsync(
                        _order.Id,
                        paymentId,
                        PaymentGatewayResult.Approved(
                            "tx-rollback")));

            Assert.Equal(
                "Simulated gift card persistence failure.",
                exception.Message);
        }

        await using var verificationDb = CreateContext();

        var order = await verificationDb.Orders
            .SingleAsync(x => x.Id == _order.Id);

        var payment = await verificationDb.Payments
            .SingleAsync(x => x.Id == paymentId);

        var cards = await verificationDb.IssuedGiftCards
            .Where(x => x.OrderId == _order.Id)
            .ToListAsync();

        Assert.Equal(
            OrderStatus.PendingPayment,
            order.Status);

        Assert.Equal(
            PaymentStatus.Pending,
            payment.Status);

        Assert.Null(payment.GatewayTransactionId);
        Assert.Empty(cards);
    }

    [Fact]
    public async Task ConcurrentCompletion_ShouldNotDuplicateCards()
    {
        var paymentId = await ReservePaymentAsync();

        var results = await Task.WhenAll(
            CompleteWithNewContextAsync(
                paymentId,
                "tx-concurrent-first"),
            CompleteWithNewContextAsync(
                paymentId,
                "tx-concurrent-second"));

        Assert.All(results, result =>
        {
            Assert.Equal(
                PaymentStatus.Succeeded,
                result.PaymentStatus);

            Assert.Equal(
                OrderStatus.Fulfilled,
                result.OrderStatus);
        });

        await using var verificationDb = CreateContext();

        var order = await verificationDb.Orders
            .SingleAsync(x => x.Id == _order.Id);

        var payment = await verificationDb.Payments
            .SingleAsync(x => x.Id == paymentId);

        var cards = await verificationDb.IssuedGiftCards
            .Where(x => x.OrderId == _order.Id)
            .ToListAsync();

        Assert.Equal(OrderStatus.Fulfilled, order.Status);

        Assert.Equal(
            PaymentStatus.Succeeded,
            payment.Status);

        Assert.Equal(3, cards.Count);

        Assert.Equal(
            3,
            cards.Select(x => x.Code).Distinct().Count());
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

    private async Task<PaymentAttemptSnapshot>
        CompleteWithNewContextAsync(
            Guid paymentId,
            string transactionId)
    {
        await using var db = CreateContext();

        var store = new EfPaymentAttemptStore(db);

        return await store.CompleteAsync(
            _order.Id,
            paymentId,
            PaymentGatewayResult.Approved(transactionId));
    }

    private CheckoutDbContext CreateContext(
        SaveChangesInterceptor? interceptor = null)
    {
        var builder =
            new DbContextOptionsBuilder<CheckoutDbContext>()
                .UseNpgsql(
                    _connectionString,
                    options => options.MigrationsHistoryTable(
                        "__EFMigrationsHistory",
                        CheckoutDbContext.Schema));

        if (interceptor is not null)
        {
            builder.AddInterceptors(interceptor);
        }

        return new CheckoutDbContext(builder.Options);
    }

    private sealed class FailOnSecondSaveInterceptor :
        SaveChangesInterceptor
    {
        private int _saveCount;

        public override ValueTask<InterceptionResult<int>>
            SavingChangesAsync(
                DbContextEventData eventData,
                InterceptionResult<int> result,
                CancellationToken cancellationToken = default)
        {
            if (Interlocked.Increment(ref _saveCount) == 2)
            {
                throw new InvalidOperationException(
                    "Simulated gift card persistence failure.");
            }

            return ValueTask.FromResult(result);
        }
    }
}