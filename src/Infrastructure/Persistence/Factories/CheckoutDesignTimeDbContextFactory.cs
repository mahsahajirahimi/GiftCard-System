using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace GiftCard.Checkout.Infrastructure.Persistence;

public sealed class CheckoutDesignTimeDbContextFactory
    : IDesignTimeDbContextFactory<CheckoutDbContext>
{
    public CheckoutDbContext CreateDbContext(string[] args)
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
            new DbContextOptionsBuilder<CheckoutDbContext>()
                .UseNpgsql(
                    connectionString,
                    npgsql => npgsql.MigrationsHistoryTable(
                        "__EFMigrationsHistory",
                        CheckoutDbContext.Schema))
                .Options;

        return new CheckoutDbContext(options);
    }
}