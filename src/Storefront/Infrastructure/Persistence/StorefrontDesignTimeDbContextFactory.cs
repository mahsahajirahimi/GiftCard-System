using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace GiftCard.Storefront.Infrastructure.Persistence;

public sealed class StorefrontDesignTimeDbContextFactory
    : IDesignTimeDbContextFactory<StorefrontDbContext>
{
    public StorefrontDbContext CreateDbContext(string[] args)
    {
        var connectionString =
            Environment.GetEnvironmentVariable(
                "ConnectionStrings__GiftCard");

        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                "Set ConnectionStrings__GiftCard before running EF CLI.");
        }

        var options =
            new DbContextOptionsBuilder<StorefrontDbContext>()
                .UseNpgsql(
                    connectionString,
                    npgsql => npgsql.MigrationsHistoryTable(
                        "__EFMigrationsHistory",
                        StorefrontDbContext.Schema))
                .Options;

        return new StorefrontDbContext(options);
    }
}