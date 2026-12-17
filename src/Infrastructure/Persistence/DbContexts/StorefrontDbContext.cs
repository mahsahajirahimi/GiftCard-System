using GiftCard.Storefront.Domain.Catalog.Aggregates;
using GiftCard.Storefront.Domain.Identity.Aggregates;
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

    public DbSet<UserAccount> Users => Set<UserAccount>();

    public DbSet<GiftCardProduct> GiftCardProducts =>
        Set<GiftCardProduct>();

    protected override void OnModelCreating(
        ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.HasDefaultSchema(Schema);

        modelBuilder.ApplyConfigurationsFromAssembly(
            typeof(StorefrontDbContext).Assembly,
            type => type.Namespace?.StartsWith(
                "GiftCard.Storefront.Infrastructure.",
                StringComparison.Ordinal) == true);
    }
}