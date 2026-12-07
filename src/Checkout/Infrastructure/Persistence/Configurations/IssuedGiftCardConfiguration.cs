using GiftCard.Checkout.Domain.GiftCards.Aggregates;
using GiftCard.Checkout.Domain.Ordering.Aggregates;
using GiftCard.Checkout.Domain.Ordering.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GiftCard.Checkout.Infrastructure.Persistence.Configurations;

public sealed class IssuedGiftCardConfiguration :
    IEntityTypeConfiguration<IssuedGiftCard>
{
    public void Configure(
        EntityTypeBuilder<IssuedGiftCard> builder)
    {
        builder.ToTable("issued_gift_cards");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id)
            .ValueGeneratedNever();

        builder.Property(x => x.OrderId)
            .IsRequired();

        builder.Property(x => x.OrderItemId)
            .IsRequired();

        builder.Property(x => x.UnitNumber)
            .IsRequired();

        builder.Property(x => x.Code)
            .HasMaxLength(32)
            .IsRequired();

        builder.Property(x => x.FaceValueUsd)
            .HasPrecision(18, 2)
            .IsRequired();

        builder.Property(x => x.Status)
            .HasConversion<int>()
            .IsRequired();

        builder.Property(x => x.IssuedAtUtc)
            .IsRequired();

        builder.Property(x => x.ExpiresAtUtc)
            .IsRequired();

        builder.Property(x => x.DeliveredAtUtc);

        builder.HasIndex(x => x.Code)
            .IsUnique();

        builder.HasIndex(x => x.OrderId);

        builder.HasIndex(x => new
            {
                x.OrderItemId,
                x.UnitNumber
            })
            .IsUnique();

        builder.HasOne<Order>()
            .WithMany()
            .HasForeignKey(x => x.OrderId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<OrderItem>()
            .WithMany()
            .HasForeignKey(x => x.OrderItemId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}