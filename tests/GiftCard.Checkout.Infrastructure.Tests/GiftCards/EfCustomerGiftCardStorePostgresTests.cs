using GiftCard.Checkout.Domain.GiftCards.Aggregates;
using GiftCard.Checkout.Domain.GiftCards.Enums;
using GiftCard.Checkout.Domain.Ordering.Aggregates;
using GiftCard.Checkout.Domain.Ordering.Entities;
using GiftCard.Checkout.Infrastructure.GiftCards;
using GiftCard.Checkout.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;

namespace GiftCard.Checkout.Infrastructure.Tests.GiftCards;

public sealed class EfCustomerGiftCardStorePostgresTests :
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
                    "Digital Gift Card",
                    2,
                    25m,
                    25m)
            });

        _order.MarkPaid();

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

        await db.IssuedGiftCards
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
    public async Task List_ShouldReturnOnlyCustomersCards()
    {
        await IssueAsync(DateTimeOffset.UtcNow.AddMinutes(-5));

        await using var db = CreateContext();

        var store = new EfCustomerGiftCardStore(db);

        var ownCards = await store.ListAsync(
            _order.CustomerId,
            DateTimeOffset.UtcNow);

        var otherCards = await store.ListAsync(
            Guid.NewGuid(),
            DateTimeOffset.UtcNow);

        Assert.Equal(2, ownCards.Count);
        Assert.Empty(otherCards);

        Assert.All(ownCards, card =>
        {
            Assert.Equal(_order.Id, card.OrderId);
            Assert.Equal(GiftCardStatus.Issued, card.Status);
            Assert.Null(card.DeliveredAtUtc);
        });
    }

    [Fact]
    public async Task Reveal_ShouldDeliverAndReturnSameCodeOnRetry()
    {
        var cards = await IssueAsync(
            DateTimeOffset.UtcNow.AddMinutes(-5));

        var cardId = cards[0].Id;

        var firstTime = DateTimeOffset.UtcNow;
        var secondTime = firstTime.AddMinutes(2);

        await using (var db = CreateContext())
        {
            var store = new EfCustomerGiftCardStore(db);

            var first = await store.RevealAsync(
                _order.CustomerId,
                cardId,
                firstTime);

            Assert.NotNull(first);
            Assert.NotNull(first.Code);
            Assert.Equal(
                GiftCardStatus.Delivered,
                first.GiftCard.Status);
        }

        await using (var db = CreateContext())
        {
            var store = new EfCustomerGiftCardStore(db);

            var second = await store.RevealAsync(
                _order.CustomerId,
                cardId,
                secondTime);

            Assert.NotNull(second);
            Assert.Equal(cards[0].Code, second.Code);
            Assert.Equal(
                GiftCardStatus.Delivered,
                second.GiftCard.Status);

            Assert.NotNull(second.GiftCard.DeliveredAtUtc);

            Assert.True(
                second.GiftCard.DeliveredAtUtc.Value
                    < secondTime);
        }

        await using (var db = CreateContext())
        {
            var saved = await db.IssuedGiftCards
                .SingleAsync(x => x.Id == cardId);

            Assert.Equal(
                GiftCardStatus.Delivered,
                saved.Status);

            Assert.NotNull(saved.DeliveredAtUtc);

            Assert.Equal(
                firstTime.ToUnixTimeMilliseconds(),
                saved.DeliveredAtUtc.Value
                    .ToUnixTimeMilliseconds());
        }
    }

    [Fact]
    public async Task ExpiredCards_ShouldHideCodeAndPersistExpiration()
    {
        var cards = await IssueAsync(
            DateTimeOffset.UtcNow.AddYears(-2));

        await using (var db = CreateContext())
        {
            var store = new EfCustomerGiftCardStore(db);

            var result = await store.RevealAsync(
                _order.CustomerId,
                cards[0].Id,
                DateTimeOffset.UtcNow);

            Assert.NotNull(result);
            Assert.Null(result.Code);

            Assert.Equal(
                GiftCardStatus.Expired,
                result.GiftCard.Status);
        }

        await using (var db = CreateContext())
        {
            var store = new EfCustomerGiftCardStore(db);

            var ownCards = await store.ListAsync(
                _order.CustomerId,
                DateTimeOffset.UtcNow);

            Assert.Equal(2, ownCards.Count);

            Assert.All(ownCards, card =>
                Assert.Equal(
                    GiftCardStatus.Expired,
                    card.Status));
        }

        await using var verificationDb = CreateContext();

        var persistedCards = await verificationDb.IssuedGiftCards
            .Where(x => x.OrderId == _order.Id)
            .ToListAsync();

        Assert.Equal(2, persistedCards.Count);

        Assert.All(persistedCards, card =>
            Assert.Equal(
                GiftCardStatus.Expired,
                card.Status));
    }

    [Fact]
    public async Task OtherCustomer_ShouldNotRevealCode()
    {
        var cards = await IssueAsync(
            DateTimeOffset.UtcNow.AddMinutes(-5));

        await using var db = CreateContext();

        var store = new EfCustomerGiftCardStore(db);

        var result = await store.RevealAsync(
            Guid.NewGuid(),
            cards[0].Id,
            DateTimeOffset.UtcNow);

        Assert.Null(result);

        var saved = await db.IssuedGiftCards
            .SingleAsync(x => x.Id == cards[0].Id);

        Assert.Equal(GiftCardStatus.Issued, saved.Status);
        Assert.Null(saved.DeliveredAtUtc);
    }

    [Fact]
    public async Task ConcurrentReveal_ShouldKeepConsistentDelivery()
    {
        var cards = await IssueAsync(
            DateTimeOffset.UtcNow.AddMinutes(-5));

        var cardId = cards[0].Id;
        var now = DateTimeOffset.UtcNow;

        var results = await Task.WhenAll(
            RevealWithNewContextAsync(cardId, now),
            RevealWithNewContextAsync(cardId, now));

        Assert.All(results, result =>
        {
            Assert.NotNull(result);
            Assert.Equal(
                GiftCardStatus.Delivered,
                result.Status);
            Assert.NotNull(result.DeliveredAtUtc);
            Assert.Equal(cards[0].Code, result.Code);
        });

        await using var db = CreateContext();

        var saved = await db.IssuedGiftCards
            .SingleAsync(x => x.Id == cardId);

        Assert.Equal(GiftCardStatus.Delivered, saved.Status);
        Assert.NotNull(saved.DeliveredAtUtc);
    }

    private async Task<IReadOnlyList<IssuedGiftCard>> IssueAsync(
        DateTimeOffset issuedAtUtc)
    {
        await using var db = CreateContext();

        var repository = new EfGiftCardIssuanceRepository(db);

        return await repository.IssueAsync(
            _order.Id,
            issuedAtUtc);
    }

    private async Task<(
        string? Code,
        GiftCardStatus Status,
        DateTimeOffset? DeliveredAtUtc)>
        RevealWithNewContextAsync(
            Guid cardId,
            DateTimeOffset nowUtc)
    {
        await using var db = CreateContext();

        var store = new EfCustomerGiftCardStore(db);

        var result = await store.RevealAsync(
            _order.CustomerId,
            cardId,
            nowUtc);

        Assert.NotNull(result);

        return (
            result.Code,
            result.GiftCard.Status,
            result.GiftCard.DeliveredAtUtc);
    }

    private CheckoutDbContext CreateContext()
    {
        var options =
            new DbContextOptionsBuilder<CheckoutDbContext>()
                .UseNpgsql(
                    _connectionString,
                    options => options.MigrationsHistoryTable(
                        "__EFMigrationsHistory",
                        CheckoutDbContext.Schema))
                .Options;

        return new CheckoutDbContext(options);
    }
}