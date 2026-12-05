using GiftCard.Storefront.Domain.Catalog.Aggregates;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GiftCard.Storefront.Infrastructure.Persistence.Configurations;

public sealed class GiftCardProductConfiguration
    : IEntityTypeConfiguration<GiftCardProduct>
{
    public void Configure(
        EntityTypeBuilder<GiftCardProduct> builder)
    {
        builder.ToTable("gift_card_products");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id)
            .ValueGeneratedNever();

        builder.Property(x => x.Name)
            .HasMaxLength(200)
            .IsRequired();

        builder.Property(x => x.PriceUsd)
            .HasPrecision(18, 2)
            .IsRequired();

        builder.Property(x => x.FaceValueUsd)
            .HasPrecision(18, 2)
            .IsRequired();

        builder.Property(x => x.Status)
            .HasConversion<string>()
            .HasMaxLength(20)
            .IsRequired();

        builder.Ignore(x => x.IsActive);
    }
}