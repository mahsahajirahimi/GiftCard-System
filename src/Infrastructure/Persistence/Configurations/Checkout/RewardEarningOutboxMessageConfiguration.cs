using GiftCard.Checkout.Infrastructure.Payments;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GiftCard.Checkout.Infrastructure.Persistence.Configurations;

public sealed class RewardEarningOutboxMessageConfiguration :
    IEntityTypeConfiguration<RewardEarningOutboxMessage>
{
    public void Configure(
        EntityTypeBuilder<RewardEarningOutboxMessage> builder)
    {
        builder.ToTable(
            "reward_earning_outbox",
            CheckoutDbContext.Schema);

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id)
            .ValueGeneratedNever();

        builder.Property(x => x.OrderId)
            .IsRequired();

        builder.Property(x => x.CustomerId)
            .IsRequired();

        builder.Property(x => x.PaidAmountUsd)
            .HasPrecision(18, 2)
            .IsRequired();

        builder.Property(x => x.LoyaltyPointsUsed)
            .HasDefaultValue(0)
            .IsRequired();

        builder.Property(x => x.CreatedAtUtc)
            .IsRequired();

        builder.Property(x => x.ProcessedAtUtc);

        builder.HasIndex(x => x.OrderId)
            .IsUnique();

        builder.HasIndex(x => x.ProcessedAtUtc);
    }
}