using GiftCard.Rewards.Application.Loyalty.Abstractions;
using GiftCard.Rewards.Domain.Exceptions;
using GiftCard.Rewards.Domain.Loyalty.Aggregates;
using GiftCard.Rewards.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GiftCard.Rewards.Infrastructure.Loyalty;

public sealed class EfLoyaltyRedemptionService :
    ILoyaltyRedemptionService
{
    private readonly RewardsDbContext _db;

    public EfLoyaltyRedemptionService(RewardsDbContext db)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
    }

    public Task<decimal> ReserveAsync(
        Guid customerId,
        Guid orderId,
        int points,
        decimal orderSubtotalUsd,
        CancellationToken cancellationToken = default)
    {
        return ExecuteAsync(
            customerId,
            orderId,
            account => account.ReserveRedemption(
                orderId,
                points,
                orderSubtotalUsd),
            cancellationToken);
    }

    public async Task ConfirmAsync(
        Guid customerId,
        Guid orderId,
        CancellationToken cancellationToken = default)
    {
        await ExecuteAsync(
            customerId,
            orderId,
            account =>
            {
                account.ConfirmRedemption(orderId);
                return true;
            },
            cancellationToken);
    }

    public async Task ReleaseAsync(
        Guid customerId,
        Guid orderId,
        CancellationToken cancellationToken = default)
    {
        await ExecuteAsync(
            customerId,
            orderId,
            account =>
            {
                account.ReleaseRedemption(orderId);
                return true;
            },
            cancellationToken);
    }

    private async Task<TResult> ExecuteAsync<TResult>(
        Guid customerId,
        Guid orderId,
        Func<LoyaltyAccount, TResult> operation,
        CancellationToken cancellationToken)
    {
        if (customerId == Guid.Empty)
        {
            throw new ArgumentException(
                "Customer ID is required.",
                nameof(customerId));
        }

        if (orderId == Guid.Empty)
        {
            throw new ArgumentException(
                "Order ID is required.",
                nameof(orderId));
        }

        await using var transaction =
            await _db.Database.BeginTransactionAsync(
                cancellationToken);

        var accounts = await _db.LoyaltyAccounts
            .FromSqlInterpolated(
                $"SELECT * FROM rewards.loyalty_accounts WHERE \"CustomerId\" = {customerId} FOR UPDATE")
            .ToListAsync(cancellationToken);

        var account = accounts.SingleOrDefault();

        if (account is null)
        {
            throw new RewardsDomainException(
                "Loyalty account not found.");
        }

        await _db.Entry(account)
            .Collection(x => x.Entries)
            .LoadAsync(cancellationToken);

        var result = operation(account);

        await _db.SaveChangesAsync(cancellationToken);

        await transaction.CommitAsync(cancellationToken);

        _db.ChangeTracker.Clear();

        return result;
    }
}