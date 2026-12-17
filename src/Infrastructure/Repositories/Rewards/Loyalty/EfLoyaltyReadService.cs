using GiftCard.Rewards.Application.Loyalty.Abstractions;
using GiftCard.Rewards.Application.Loyalty.Models;
using GiftCard.Rewards.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GiftCard.Rewards.Infrastructure.Loyalty;

public sealed class EfLoyaltyReadService : ILoyaltyReadService
{
    private readonly RewardsDbContext _db;

    public EfLoyaltyReadService(RewardsDbContext db)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
    }

    public async Task<LoyaltyBalance> GetBalanceAsync(
        Guid customerId,
        CancellationToken cancellationToken = default)
    {
        ValidateCustomerId(customerId);

        var balance = await _db.LoyaltyAccounts
            .AsNoTracking()
            .Where(x => x.CustomerId == customerId)
            .Select(x => new LoyaltyBalance(
                x.AvailablePoints,
                x.ReservedPoints,
                x.LifetimeEarnedPoints,
                x.LifetimeRedeemedPoints))
            .FirstOrDefaultAsync(cancellationToken);

        return balance ?? new LoyaltyBalance(0, 0, 0, 0);
    }

    public async Task<LoyaltyHistoryPage> GetHistoryAsync(
        Guid customerId,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        ValidateCustomerId(customerId);

        if (page < 1 || page > 1_000_000)
        {
            throw new ArgumentOutOfRangeException(nameof(page));
        }

        if (pageSize < 1 || pageSize > 100)
        {
            throw new ArgumentOutOfRangeException(nameof(pageSize));
        }

        var query = _db.LoyaltyAccounts
            .AsNoTracking()
            .Where(x => x.CustomerId == customerId)
            .SelectMany(x => x.Entries);

        var totalCount = await query.CountAsync(
            cancellationToken);

        var rows = await query
            .OrderByDescending(x => x.CreatedAtUtc != null)
            .ThenByDescending(x => x.CreatedAtUtc)
            .ThenByDescending(x => x.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(x => new
            {
                x.Id,
                x.OrderId,
                x.Type,
                x.Status,
                x.Points,
                x.PaidAmountUsd,
                x.CreatedAtUtc
            })
            .ToListAsync(cancellationToken);

        var items = rows
            .Select(x => new LoyaltyHistoryEntry(
                x.Id,
                x.OrderId,
                x.Type.ToString(),
                x.Status.ToString(),
                x.Points,
                x.PaidAmountUsd,
                x.CreatedAtUtc))
            .ToArray();

        return new LoyaltyHistoryPage(
            page,
            pageSize,
            totalCount,
            items);
    }

    private static void ValidateCustomerId(Guid customerId)
    {
        if (customerId == Guid.Empty)
        {
            throw new ArgumentException(
                "Customer ID is required.",
                nameof(customerId));
        }
    }
}