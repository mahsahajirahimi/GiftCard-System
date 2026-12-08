using GiftCard.Checkout.Application.Cart.Abstractions;
using GiftCard.Checkout.Domain.Ordering.Aggregates;
using GiftCard.Checkout.Infrastructure.Persistence;
using GiftCard.Rewards.Domain.Exceptions;
using GiftCard.Rewards.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace GiftCard.Api.Workflows;

public sealed class EfCheckoutLoyaltyReservation :
    ILoyaltyCheckoutReservation
{
    private readonly CheckoutDbContext _checkout;

    public EfCheckoutLoyaltyReservation(
        CheckoutDbContext checkout)
    {
        _checkout = checkout
            ?? throw new ArgumentNullException(nameof(checkout));
    }

    public async Task ReserveAsync(
        Order order,
        int requestedPoints,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(order);

        if (requestedPoints <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(requestedPoints));
        }

        var transaction = _checkout.Database.CurrentTransaction;

        if (transaction is null)
        {
            throw new InvalidOperationException(
                "Loyalty checkout requires an active transaction.");
        }

        var connection = _checkout.Database.GetDbConnection();

        var options =
            new DbContextOptionsBuilder<RewardsDbContext>()
                .UseNpgsql(
                    connection,
                    npgsql => npgsql.MigrationsHistoryTable(
                        "__EFMigrationsHistory",
                        RewardsDbContext.Schema))
                .Options;

        await using var rewards =
            new RewardsDbContext(options);

        await rewards.Database.UseTransactionAsync(
            transaction.GetDbTransaction(),
            cancellationToken);

        var accounts = await rewards.LoyaltyAccounts
            .FromSqlInterpolated(
                $"SELECT * FROM rewards.loyalty_accounts WHERE \"CustomerId\" = {order.CustomerId} FOR UPDATE")
            .ToListAsync(cancellationToken);

        var account = accounts.SingleOrDefault();

        if (account is null)
        {
            throw new RewardsDomainException(
                "Loyalty account not found.");
        }

        await rewards.Entry(account)
            .Collection(x => x.Entries)
            .LoadAsync(cancellationToken);

        var discountUsd = account.ReserveRedemption(
            order.Id,
            requestedPoints,
            order.SubtotalUsd);

        order.ApplyLoyaltyDiscount(
            requestedPoints,
            discountUsd);

        await rewards.SaveChangesAsync(
            cancellationToken);
    }
}