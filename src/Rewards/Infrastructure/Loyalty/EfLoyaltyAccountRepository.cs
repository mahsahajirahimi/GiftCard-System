using GiftCard.Rewards.Application.Loyalty.Abstractions;
using GiftCard.Rewards.Domain.Loyalty.Aggregates;
using GiftCard.Rewards.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GiftCard.Rewards.Infrastructure.Loyalty;

public sealed class EfLoyaltyAccountRepository :
    ILoyaltyAccountRepository
{
    private readonly RewardsDbContext _db;

    public EfLoyaltyAccountRepository(
        RewardsDbContext db)
    {
        _db = db
            ?? throw new ArgumentNullException(nameof(db));
    }

    public Task<LoyaltyAccount?> GetByCustomerIdAsync(
        Guid customerId,
        CancellationToken cancellationToken = default)
    {
        return _db.LoyaltyAccounts
            .Include(x => x.Entries)
            .SingleOrDefaultAsync(
                x => x.CustomerId == customerId,
                cancellationToken);
    }

    public async Task AddAsync(
        LoyaltyAccount account,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(account);

        await _db.LoyaltyAccounts.AddAsync(
            account,
            cancellationToken);

        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task SaveAsync(
        LoyaltyAccount account,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(account);

        if (_db.Entry(account).State == EntityState.Detached)
        {
            throw new InvalidOperationException(
                "Loyalty account must be tracked.");
        }

        await _db.SaveChangesAsync(cancellationToken);
    }
}