using GiftCard.Storefront.Application.Catalog.Abstractions;
using GiftCard.Storefront.Domain.Catalog.Aggregates;
using GiftCard.Storefront.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GiftCard.Storefront.Infrastructure.Catalog;

public sealed class EfGiftCardProductRepository
    : IGiftCardProductRepository
{
    private readonly StorefrontDbContext _db;

    public EfGiftCardProductRepository(StorefrontDbContext db)
    {
        _db = db;
    }

    public async Task AddAsync(
        GiftCardProduct product,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(product);

        await _db.GiftCardProducts.AddAsync(
            product,
            cancellationToken);

        await _db.SaveChangesAsync(cancellationToken);
    }

    public Task<GiftCardProduct?> GetByIdAsync(
        Guid productId,
        CancellationToken cancellationToken = default)
    {
        return _db.GiftCardProducts
            .FirstOrDefaultAsync(
                x => x.Id == productId,
                cancellationToken);
    }

    public async Task<IReadOnlyList<GiftCardProduct>> GetAllAsync(
        CancellationToken cancellationToken = default)
    {
        return await _db.GiftCardProducts
            .AsNoTracking()
            .OrderBy(x => x.Name)
            .ThenBy(x => x.Id)
            .ToListAsync(cancellationToken);
    }

    public async Task SaveAsync(
        GiftCardProduct product,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(product);

        var entry = _db.Entry(product);

        if (entry.State == EntityState.Detached)
        {
            var exists = await _db.GiftCardProducts
                .AsNoTracking()
                .AnyAsync(
                    x => x.Id == product.Id,
                    cancellationToken);

            if (!exists)
            {
                throw new KeyNotFoundException(
                    "Product does not exist.");
            }

            _db.GiftCardProducts.Update(product);
        }

        await _db.SaveChangesAsync(cancellationToken);
    }
}