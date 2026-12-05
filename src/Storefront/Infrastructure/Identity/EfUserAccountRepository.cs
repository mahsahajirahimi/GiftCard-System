using GiftCard.Storefront.Application.Identity.Abstractions;
using GiftCard.Storefront.Domain.Identity.Aggregates;
using GiftCard.Storefront.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace GiftCard.Storefront.Infrastructure.Identity;

public sealed class EfUserAccountRepository
    : IUserAccountRepository
{
    private readonly StorefrontDbContext _db;

    public EfUserAccountRepository(StorefrontDbContext db)
    {
        _db = db;
    }

    public Task<UserAccount?> GetByEmailAsync(
        string normalizedEmail,
        CancellationToken cancellationToken = default)
    {
        return _db.Users
            .AsNoTracking()
            .SingleOrDefaultAsync(
                x => x.Email == normalizedEmail,
                cancellationToken);
    }

    public async Task AddAsync(
        UserAccount user,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(user);

        await _db.Users.AddAsync(
            user,
            cancellationToken);

        try
        {
            await _db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex)
            when (
                ex.InnerException is PostgresException postgres &&
                postgres.SqlState ==
                    PostgresErrorCodes.UniqueViolation &&
                postgres.ConstraintName ==
                    "ux_storefront_users_email")
        {
            _db.Entry(user).State = EntityState.Detached;

            throw new InvalidOperationException(
                "Email already registered.",
                ex);
        }
    }
}