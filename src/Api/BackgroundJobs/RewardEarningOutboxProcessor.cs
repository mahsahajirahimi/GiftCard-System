using GiftCard.Checkout.Infrastructure.Persistence;
using GiftCard.Rewards.Domain.Loyalty.Aggregates;
using GiftCard.Rewards.Domain.Loyalty.Enums;
using GiftCard.Rewards.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GiftCard.Api.BackgroundJobs;

public sealed class RewardEarningOutboxProcessor
{
    private readonly CheckoutDbContext _checkout;
    private readonly RewardsDbContext _rewards;

    public RewardEarningOutboxProcessor(
        CheckoutDbContext checkout,
        RewardsDbContext rewards)
    {
        _checkout = checkout
            ?? throw new ArgumentNullException(nameof(checkout));

        _rewards = rewards
            ?? throw new ArgumentNullException(nameof(rewards));
    }

    public async Task<int> ProcessBatchAsync(
        int maxMessages = 25,
        CancellationToken cancellationToken = default)
    {
        if (maxMessages <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(maxMessages));
        }

        var processed = 0;

        for (var i = 0; i < maxMessages; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var hasProcessed = await ProcessAsync(
                null,
                cancellationToken);

            if (!hasProcessed)
            {
                break;
            }

            processed++;
        }

        return processed;
    }

    public Task<bool> ProcessOrderAsync(
        Guid orderId,
        CancellationToken cancellationToken = default)
    {
        if (orderId == Guid.Empty)
        {
            throw new ArgumentException(
                "Order ID is required.",
                nameof(orderId));
        }

        return ProcessAsync(
            orderId,
            cancellationToken);
    }

    private async Task<bool> ProcessAsync(
        Guid? orderId,
        CancellationToken cancellationToken)
    {
        await using var checkoutTransaction =
            await _checkout.Database.BeginTransactionAsync(
                cancellationToken);

        var messages = orderId.HasValue
            ? await _checkout.RewardEarningOutboxMessages
                .FromSqlInterpolated(
                    $"SELECT * FROM checkout.reward_earning_outbox WHERE \"OrderId\" = {orderId.Value} AND \"ProcessedAtUtc\" IS NULL FOR UPDATE SKIP LOCKED")
                .ToListAsync(cancellationToken)
            : await _checkout.RewardEarningOutboxMessages
                .FromSqlRaw(
                    "SELECT * FROM checkout.reward_earning_outbox WHERE \"ProcessedAtUtc\" IS NULL ORDER BY \"CreatedAtUtc\", \"Id\" LIMIT 1 FOR UPDATE SKIP LOCKED")
                .ToListAsync(cancellationToken);

        var message = messages.FirstOrDefault();

        if (message is null)
        {
            return false;
        }

        await using var rewardsTransaction =
            await _rewards.Database.BeginTransactionAsync(
                cancellationToken);

        var newAccount = LoyaltyAccount.Create(
            message.CustomerId);

        await _rewards.Database.ExecuteSqlInterpolatedAsync(
            $"""
            INSERT INTO rewards.loyalty_accounts
                ("Id",
                 "CustomerId",
                 "AvailablePoints",
                 "ReservedPoints",
                 "LifetimeEarnedPoints",
                 "LifetimeRedeemedPoints")
            VALUES
                ({newAccount.Id},
                 {newAccount.CustomerId},
                 0,
                 0,
                 0,
                 0)
            ON CONFLICT ("CustomerId") DO NOTHING
            """,
            cancellationToken);

        var accounts = await _rewards.LoyaltyAccounts
            .FromSqlInterpolated(
                $"SELECT * FROM rewards.loyalty_accounts WHERE \"CustomerId\" = {message.CustomerId} FOR UPDATE")
            .ToListAsync(cancellationToken);

        var account = accounts.Single();

        await _rewards.Entry(account)
            .Collection(x => x.Entries)
            .LoadAsync(cancellationToken);

        account.CreditPaidOrder(
            message.OrderId,
            message.PaidAmountUsd);

        if (message.LoyaltyPointsUsed > 0)
        {
            var redemption = account.Entries
                .SingleOrDefault(x =>
                    x.OrderId == message.OrderId &&
                    x.Type == LoyaltyEntryType.Redemption);

            if (redemption is null ||
                redemption.Points != message.LoyaltyPointsUsed)
            {
                throw new InvalidOperationException(
                    "Payment loyalty redemption does not match the reservation.");
            }

            if (redemption.Status == LoyaltyEntryStatus.Reserved)
            {
                account.ConfirmRedemption(
                    message.OrderId);
            }
            else if (redemption.Status !=
                     LoyaltyEntryStatus.Completed)
            {
                throw new InvalidOperationException(
                    "Payment loyalty redemption is not eligible for confirmation.");
            }
        }

        await _rewards.SaveChangesAsync(
            cancellationToken);

        await rewardsTransaction.CommitAsync(
            cancellationToken);

        message.MarkProcessed(
            DateTimeOffset.UtcNow);

        await _checkout.SaveChangesAsync(
            cancellationToken);

        await checkoutTransaction.CommitAsync(
            cancellationToken);

        _rewards.ChangeTracker.Clear();
        _checkout.ChangeTracker.Clear();

        return true;
    }
}