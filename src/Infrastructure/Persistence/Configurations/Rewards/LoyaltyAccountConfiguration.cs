using GiftCard.Rewards.Domain.Loyalty.Aggregates;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GiftCard.Rewards.Infrastructure.Persistence.Configurations;

public sealed class LoyaltyAccountConfiguration :
    IEntityTypeConfiguration<LoyaltyAccount>
{
    public void Configure(
        EntityTypeBuilder<LoyaltyAccount> builder)
    {
        builder.ToTable("loyalty_accounts");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id)
            .ValueGeneratedNever();

        builder.Property(x => x.CustomerId)
            .IsRequired();

        builder.HasIndex(x => x.CustomerId)
            .IsUnique();

        builder.Property(x => x.AvailablePoints)
            .IsRequired();

        builder.Property(x => x.ReservedPoints)
            .IsRequired();

        builder.Property(x => x.LifetimeEarnedPoints)
            .IsRequired();

        builder.Property(x => x.LifetimeRedeemedPoints)
            .IsRequired();

        builder.HasMany(x => x.Entries)
            .WithOne()
            .HasForeignKey("LoyaltyAccountId")
            .IsRequired()
            .OnDelete(DeleteBehavior.Cascade);

        builder.Navigation(x => x.Entries)
            .HasField("_entries")
            .UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}