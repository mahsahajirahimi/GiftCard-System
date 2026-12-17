using GiftCard.Checkout.Infrastructure.Ordering;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GiftCard.Checkout.Infrastructure.Persistence.Configurations;

public sealed class RewardRedemptionReleaseOutboxMessageConfiguration :
    IEntityTypeConfiguration<RewardRedemptionReleaseOutboxMessage>
{
    public void Configure(
        EntityTypeBuilder<RewardRedemptionReleaseOutboxMessage> builder)
    {
        builder.ToTable(
            "reward_redemption_release_outbox",
            CheckoutDbContext.Schema);

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id)
            .ValueGeneratedNever();

        builder.Property(x => x.OrderId)
            .IsRequired();

        builder.Property(x => x.CustomerId)
            .IsRequired();

        builder.Property(x => x.Points)
            .IsRequired();

        builder.Property(x => x.CreatedAtUtc)
            .IsRequired();

        builder.Property(x => x.ProcessedAtUtc);

        builder.HasIndex(x => x.OrderId)
            .IsUnique();

        builder.HasIndex(x => x.ProcessedAtUtc);
    }
}