using GiftCard.Rewards.Domain.Loyalty.Aggregates;
using GiftCard.Rewards.Domain.Loyalty.Entities;
using Microsoft.EntityFrameworkCore;

namespace GiftCard.Rewards.Infrastructure.Persistence;

public sealed class RewardsDbContext : DbContext
{
    public const string Schema = "rewards";

    public RewardsDbContext(
        DbContextOptions<RewardsDbContext> options)
        : base(options)
    {
    }

    public DbSet<LoyaltyAccount> LoyaltyAccounts =>
        Set<LoyaltyAccount>();

    public DbSet<LoyaltyEntry> LoyaltyEntries =>
        Set<LoyaltyEntry>();

    protected override void OnModelCreating(
        ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.HasDefaultSchema(Schema);

        modelBuilder.ApplyConfigurationsFromAssembly(
            typeof(RewardsDbContext).Assembly,
            type => type.Namespace?.StartsWith(
                "GiftCard.Rewards.Infrastructure.",
                StringComparison.Ordinal) == true);
    }
}