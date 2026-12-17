using GiftCard.Checkout.Domain.Exceptions;
using GiftCard.Checkout.Domain.GiftCards.Enums;
using GiftCard.Checkout.Domain.Ordering.Aggregates;
using GiftCard.Checkout.Domain.Ordering.Entities;
using GiftCard.Checkout.Domain.Ordering.Enums;
using GiftCard.Checkout.Infrastructure.GiftCards;
using GiftCard.Checkout.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GiftCard.Checkout.Infrastructure.Tests.GiftCards;

public sealed class EfGiftCardIssuanceRepositoryPostgresTests :
    IAsyncLifetime
{
    private readonly Guid _customerId = Guid.NewGuid();

    private string _connectionString = null!;

    public async Task InitializeAsync()
    {
        _connectionString =
            Environment.GetEnvironmentVariable(
                "GIFTCARD_CHECKOUT_TEST_DB")
            ?? throw new InvalidOperationException(
                "GIFTCARD_CHECKOUT_TEST_DB is required.");

        await using var db = CreateDb();

        await db.Database.MigrateAsync();
    }

    public async Task DisposeAsync()
    {
        if (string.IsNullOrWhiteSpace(_connectionString))
            return;

        await using var db = CreateDb();

        await db.IssuedGiftCards
            .Where(x => db.Orders
                .Where(o => o.CustomerId == _customerId)
                .Select(o => o.Id)
                .Contains(x.OrderId))
            .ExecuteDeleteAsync();

        var orders = await db.Orders
            .Include(x => x.Items)
            .Where(x => x.CustomerId == _customerId)
            .ToListAsync();

        db.Orders.RemoveRange(orders);

        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task PaidOrder_ShouldIssueOneCardPerUnit()
    {
        var orderId = await SeedOrderAsync(true);

        await using (var db = CreateDb())
        {
            var repository =
                new EfGiftCardIssuanceRepository(db);

            var cards = await repository.IssueAsync(
                orderId,
                DateTimeOffset.UtcNow);

            Assert.Equal(3, cards.Count);

            Assert.All(cards, card =>
                Assert.Equal(
                    GiftCardStatus.Issued,
                    card.Status));

            Assert.Equal(
                3,
                cards.Select(x => x.Code)
                    .Distinct()
                    .Count());

            Assert.Equal(
                3,
                cards.Select(x => x.Id)
                    .Distinct()
                    .Count());
        }

        await using (var db = CreateDb())
        {
            var saved = await db.IssuedGiftCards
                .Where(x => x.OrderId == orderId)
                .ToListAsync();

            Assert.Equal(3, saved.Count);
            Assert.Equal(
                OrderStatus.Fulfilled,
                (await db.Orders.SingleAsync(x => x.Id == orderId)).Status);
        }
    }

    [Fact]
    public async Task RepeatedIssuance_ShouldReturnSameCards()
    {
        var orderId = await SeedOrderAsync(true);

        Guid[] firstIds;

        await using (var db = CreateDb())
        {
            var repository =
                new EfGiftCardIssuanceRepository(db);

            var cards = await repository.IssueAsync(
                orderId,
                DateTimeOffset.UtcNow);

            firstIds = cards.Select(x => x.Id)
                .OrderBy(x => x)
                .ToArray();
        }

        await using (var db = CreateDb())
        {
            var repository =
                new EfGiftCardIssuanceRepository(db);

            var cards = await repository.IssueAsync(
                orderId,
                DateTimeOffset.UtcNow);

            var secondIds = cards.Select(x => x.Id)
                .OrderBy(x => x)
                .ToArray();

            Assert.Equal(firstIds, secondIds);
        }

        await using (var db = CreateDb())
        {
            Assert.Equal(
                3,
                await db.IssuedGiftCards.CountAsync(
                    x => x.OrderId == orderId));
        }
    }

    [Fact]
    public async Task PreviouslyIssuedPaidOrder_ShouldRecoverFulfilledStatus()
    {
        var orderId = await SeedOrderAsync(true);
        Guid[] firstIds;

        await using (var db = CreateDb())
        {
            var repository = new EfGiftCardIssuanceRepository(db);
            var cards = await repository.IssueAsync(
                orderId, DateTimeOffset.UtcNow);
            firstIds = cards.Select(x => x.Id).OrderBy(x => x).ToArray();
        }

        // Simulate an older payment that issued all cards but left the
        // order at Paid before the fulfillment transition was introduced.
        await using (var db = CreateDb())
        {
            await db.Orders
                .Where(x => x.Id == orderId)
                .ExecuteUpdateAsync(s => s.SetProperty(
                    x => x.Status, OrderStatus.Paid));
        }

        await using (var db = CreateDb())
        {
            var repository = new EfGiftCardIssuanceRepository(db);
            var cards = await repository.IssueAsync(
                orderId, DateTimeOffset.UtcNow);

            Assert.Equal(
                firstIds,
                cards.Select(x => x.Id).OrderBy(x => x).ToArray());
            Assert.Equal(
                OrderStatus.Fulfilled,
                (await db.Orders.SingleAsync(x => x.Id == orderId)).Status);
        }
    }

    [Fact]
    public async Task UnpaidOrder_ShouldNotIssueCards()
    {
        var orderId = await SeedOrderAsync(false);

        await using (var db = CreateDb())
        {
            var repository =
                new EfGiftCardIssuanceRepository(db);

            await Assert.ThrowsAsync<DomainException>(
                () => repository.IssueAsync(
                    orderId,
                    DateTimeOffset.UtcNow));
        }

        await using (var db = CreateDb())
        {
            Assert.False(
                await db.IssuedGiftCards.AnyAsync(
                    x => x.OrderId == orderId));
        }
    }

    [Fact]
    public async Task ConcurrentIssuance_ShouldNotDuplicateCards()
    {
        var orderId = await SeedOrderAsync(true);

        var results = await Task.WhenAll(
            IssueWithNewContextAsync(orderId),
            IssueWithNewContextAsync(orderId));

        var firstIds = results[0]
            .OrderBy(x => x)
            .ToArray();

        var secondIds = results[1]
            .OrderBy(x => x)
            .ToArray();

        Assert.Equal(firstIds, secondIds);
        Assert.Equal(3, firstIds.Length);

        await using var db = CreateDb();

        Assert.Equal(
            3,
            await db.IssuedGiftCards.CountAsync(
                x => x.OrderId == orderId));
    }

    private async Task<Guid[]> IssueWithNewContextAsync(
        Guid orderId)
    {
        await using var db = CreateDb();

        var repository =
            new EfGiftCardIssuanceRepository(db);

        var cards = await repository.IssueAsync(
            orderId,
            DateTimeOffset.UtcNow);

        return cards.Select(x => x.Id)
            .ToArray();
    }

    private async Task<Guid> SeedOrderAsync(bool paid)
    {
        var order = Order.Place(
            _customerId,
            new[]
            {
                new OrderItem(
                    Guid.NewGuid(),
                    "Gift Card A",
                    2,
                    25m,
                    25m),
                new OrderItem(
                    Guid.NewGuid(),
                    "Gift Card B",
                    1,
                    50m,
                    50m)
            });

        if (paid)
            order.MarkPaid();

        await using var db = CreateDb();

        await db.Orders.AddAsync(order);

        await db.SaveChangesAsync();

        return order.Id;
    }

    private CheckoutDbContext CreateDb()
    {
        var options = new DbContextOptionsBuilder<CheckoutDbContext>()
            .UseNpgsql(
                _connectionString,
                npgsql => npgsql.MigrationsHistoryTable(
                    "__EFMigrationsHistory",
                    CheckoutDbContext.Schema))
            .Options;

        return new CheckoutDbContext(options);
    }
}