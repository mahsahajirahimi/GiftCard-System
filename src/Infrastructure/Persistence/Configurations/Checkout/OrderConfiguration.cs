using GiftCard.Checkout.Domain.Ordering.Aggregates;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GiftCard.Checkout.Infrastructure.Persistence.Configurations;

public sealed class OrderConfiguration
    : IEntityTypeConfiguration<Order>
{
    public void Configure(EntityTypeBuilder<Order> builder)
    {
        builder.ToTable("orders");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id)
            .ValueGeneratedNever();

        builder.Property(x => x.CustomerId)
            .IsRequired();

        builder.Property(x => x.Status)
            .HasConversion<string>()
            .HasMaxLength(32)
            .IsRequired();

        builder.Property(x => x.SubtotalUsd)
            .HasPrecision(18, 2)
            .IsRequired();

        builder.Property(x => x.DiscountUsd)
            .HasPrecision(18, 2)
            .IsRequired();

        builder.Property(x => x.TotalUsd)
            .HasPrecision(18, 2)
            .IsRequired();

        builder.Property(x => x.LoyaltyPointsUsed)
            .HasDefaultValue(0)
            .IsRequired();

        builder.Property(x => x.LoyaltyDiscountUsd)
            .HasPrecision(18, 2)
            .HasDefaultValue(0m)
            .IsRequired();

        builder.HasMany(x => x.Items)
            .WithOne()
            .HasForeignKey("OrderId")
            .IsRequired()
            .OnDelete(DeleteBehavior.Cascade);

        builder.Navigation(x => x.Items)
            .HasField("_items")
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasIndex(x => x.CustomerId);
    }
}