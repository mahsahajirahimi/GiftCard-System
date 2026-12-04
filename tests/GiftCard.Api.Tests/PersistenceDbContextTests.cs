using GiftCard.Checkout.Infrastructure.Persistence;
using GiftCard.Storefront.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace GiftCard.Api.Tests;

public sealed class PersistenceDbContextTests
{
    [Fact]
    public void StorefrontDbContext_ShouldUseStorefrontSchema()
    {
        var options =
            new DbContextOptionsBuilder<StorefrontDbContext>()
                .UseNpgsql(
                    "Host=localhost;Database=giftcard_test")
                .Options;

        using var context = new StorefrontDbContext(options);

        Assert.Equal(
            "storefront",
            context.Model.GetDefaultSchema());
    }

    [Fact]
    public void CheckoutDbContext_ShouldUseCheckoutSchema()
    {
        var options =
            new DbContextOptionsBuilder<CheckoutDbContext>()
                .UseNpgsql(
                    "Host=localhost;Database=giftcard_test")
                .Options;

        using var context = new CheckoutDbContext(options);

        Assert.Equal(
            "checkout",
            context.Model.GetDefaultSchema());
    }
}