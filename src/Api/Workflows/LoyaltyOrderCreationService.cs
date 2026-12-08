using GiftCard.Checkout.Domain.Ordering.Aggregates;
using GiftCard.Checkout.Domain.Ordering.Enums;
using GiftCard.Checkout.Infrastructure.Persistence;
using GiftCard.Rewards.Domain.Exceptions;
using GiftCard.Rewards.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;

namespace GiftCard.Api.Workflows;

public sealed class LoyaltyOrderCreationService
{
    private readonly string _connectionString;

    public LoyaltyOrderCreationService(string connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new ArgumentException(
                "Database connection string is required.",
                nameof(connectionString));
        }

        _connectionString = connectionString;
    }

    public async Task<Order> CreateAsync(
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

        if (order.Status != OrderStatus.PendingPayment ||
            order.LoyaltyPointsUsed != 0)
        {
            throw new InvalidOperationException(
                "Order is not eligible for loyalty redemption.");
        }

        await using var connection =
            new NpgsqlConnection(_connectionString);

        await connection.OpenAsync(cancellationToken);

        var checkoutOptions =
            new DbContextOptionsBuilder<CheckoutDbContext>()
                .UseNpgsql(
                    connection,
                    npgsql => npgsql.MigrationsHistoryTable(
                        "__EFMigrationsHistory",
                        CheckoutDbContext.Schema))
                .Options;

        var rewardsOptions =
            new DbContextOptionsBuilder<RewardsDbContext>()
                .UseNpgsql(
                    connection,
                    npgsql => npgsql.MigrationsHistoryTable(
                        "__EFMigrationsHistory",
                        RewardsDbContext.Schema))
                .Options;

        await using var checkout =
            new CheckoutDbContext(checkoutOptions);

        await using var rewards =
            new RewardsDbContext(rewardsOptions);

        await using var transaction =
            await checkout.Database.BeginTransactionAsync(
                cancellationToken);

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

        var loyaltyDiscount =
            account.ReserveRedemption(
                order.Id,
                requestedPoints,
                order.SubtotalUsd);

        order.ApplyLoyaltyDiscount(
            requestedPoints,
            loyaltyDiscount);

        await rewards.SaveChangesAsync(
            cancellationToken);

        await checkout.Orders.AddAsync(
            order,
            cancellationToken);

        await checkout.SaveChangesAsync(
            cancellationToken);

        await transaction.CommitAsync(
            cancellationToken);

        return order;
    }
}