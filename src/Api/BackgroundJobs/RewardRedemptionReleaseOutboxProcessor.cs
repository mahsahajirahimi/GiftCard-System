using GiftCard.Checkout.Infrastructure.Persistence;
using GiftCard.Rewards.Domain.Loyalty.Enums;
using GiftCard.Rewards.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GiftCard.Api.BackgroundJobs;

public sealed class RewardRedemptionReleaseOutboxProcessor
{
    private readonly CheckoutDbContext _checkout;
    private readonly RewardsDbContext _rewards;

    public RewardRedemptionReleaseOutboxProcessor(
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

            if (!await ProcessAsync(null, cancellationToken))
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

        return ProcessAsync(orderId, cancellationToken);
    }

    private async Task<bool> ProcessAsync(
        Guid? orderId,
        CancellationToken cancellationToken)
    {
        await using var checkoutTransaction =
            await _checkout.Database.BeginTransactionAsync(
                cancellationToken);

        var messages = orderId.HasValue
            ? await _checkout.RewardRedemptionReleaseOutboxMessages
                .FromSqlInterpolated(
                    $"SELECT * FROM checkout.reward_redemption_release_outbox WHERE \"OrderId\" = {orderId.Value} AND \"ProcessedAtUtc\" IS NULL FOR UPDATE SKIP LOCKED")
                .ToListAsync(cancellationToken)
            : await _checkout.RewardRedemptionReleaseOutboxMessages
                .FromSqlRaw(
                    "SELECT * FROM checkout.reward_redemption_release_outbox WHERE \"ProcessedAtUtc\" IS NULL ORDER BY \"CreatedAtUtc\", \"Id\" LIMIT 1 FOR UPDATE SKIP LOCKED")
                .ToListAsync(cancellationToken);

        var message = messages.FirstOrDefault();

        if (message is null)
        {
            return false;
        }

        await using var rewardsTransaction =
            await _rewards.Database.BeginTransactionAsync(
                cancellationToken);

        var accounts = await _rewards.LoyaltyAccounts
            .FromSqlInterpolated(
                $"SELECT * FROM rewards.loyalty_accounts WHERE \"CustomerId\" = {message.CustomerId} FOR UPDATE")
            .ToListAsync(cancellationToken);

        var account = accounts.SingleOrDefault();

        if (account is null)
        {
            throw new InvalidOperationException(
                "Loyalty account for cancellation was not found.");
        }

        await _rewards.Entry(account)
            .Collection(x => x.Entries)
            .LoadAsync(cancellationToken);

        var redemption = account.Entries
            .SingleOrDefault(x =>
                x.OrderId == message.OrderId &&
                x.Type == LoyaltyEntryType.Redemption);

        if (redemption is null ||
            redemption.Points != message.Points)
        {
            throw new InvalidOperationException(
                "Cancellation does not match the loyalty reservation.");
        }

        if (redemption.Status == LoyaltyEntryStatus.Reserved)
        {
            account.ReleaseRedemption(message.OrderId);
        }
        else if (redemption.Status != LoyaltyEntryStatus.Released)
        {
            throw new InvalidOperationException(
                "Completed redemption cannot be released.");
        }

        await _rewards.SaveChangesAsync(cancellationToken);

        await rewardsTransaction.CommitAsync(cancellationToken);

        message.MarkProcessed(DateTimeOffset.UtcNow);

        await _checkout.SaveChangesAsync(cancellationToken);

        await checkoutTransaction.CommitAsync(cancellationToken);

        _rewards.ChangeTracker.Clear();
        _checkout.ChangeTracker.Clear();

        return true;
    }
}