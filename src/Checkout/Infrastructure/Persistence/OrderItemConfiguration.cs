using GiftCard.Checkout.Domain.Ordering.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GiftCard.Checkout.Infrastructure.Persistence.Configurations;

public sealed class OrderItemConfiguration
    : IEntityTypeConfiguration<OrderItem>
{
    public void Configure(
        EntityTypeBuilder<OrderItem> builder)
    {
        builder.ToTable("order_items");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id)
            .ValueGeneratedNever();

        builder.Property<Guid>("OrderId")
            .IsRequired();

        builder.HasIndex("OrderId");

        builder.Property(x => x.ProductId)
            .IsRequired();

        builder.Property(x => x.ProductName)
            .HasMaxLength(200)
            .IsRequired();

        builder.Property(x => x.Quantity)
            .IsRequired();

        builder.Property(x => x.UnitPriceUsd)
            .HasPrecision(18, 2)
            .IsRequired();

        builder.Property(x => x.FaceValueUsd)
            .HasPrecision(18, 2)
            .IsRequired();

        builder.Ignore(x => x.LineTotalUsd);
    }
}