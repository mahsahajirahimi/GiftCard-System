using Microsoft.EntityFrameworkCore;

namespace GiftCard.Storefront.Infrastructure.Persistence;

public sealed class StorefrontDbContext : DbContext
{
    public const string Schema = "storefront";

    public StorefrontDbContext(
        DbContextOptions<StorefrontDbContext> options)
        : base(options)
    {
    }

    protected override void OnModelCreating(
        ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.HasDefaultSchema(Schema);
    }
}