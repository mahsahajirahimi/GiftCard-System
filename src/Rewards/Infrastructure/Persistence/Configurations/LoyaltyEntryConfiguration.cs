using GiftCard.Rewards.Domain.Loyalty.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GiftCard.Rewards.Infrastructure.Persistence.Configurations;

public sealed class LoyaltyEntryConfiguration :
    IEntityTypeConfiguration<LoyaltyEntry>
{
    public void Configure(
        EntityTypeBuilder<LoyaltyEntry> builder)
    {
        builder.ToTable("loyalty_entries");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id)
            .ValueGeneratedNever();

        builder.Property<Guid>("LoyaltyAccountId")
            .IsRequired();

        builder.Property(x => x.OrderId)
            .IsRequired();

        builder.Property(x => x.Type)
            .HasConversion<int>()
            .IsRequired();

        builder.Property(x => x.Status)
            .HasConversion<int>()
            .IsRequired();

        builder.Property(x => x.Points)
            .IsRequired();

        builder.Property(x => x.PaidAmountUsd)
            .HasPrecision(18, 2);

        builder.Property(x => x.CreatedAtUtc)
            .HasColumnType("timestamp with time zone")
            .IsRequired(false);

        builder.HasIndex(x => new
            {
                x.OrderId,
                x.Type
            })
            .IsUnique();

        builder.HasIndex(
            "LoyaltyAccountId",
            nameof(LoyaltyEntry.CreatedAtUtc),
            nameof(LoyaltyEntry.Id));
    }
}