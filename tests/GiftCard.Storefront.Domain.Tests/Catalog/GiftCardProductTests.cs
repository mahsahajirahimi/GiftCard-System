
using GiftCard.Storefront.Domain.Catalog.Aggregates;
using GiftCard.Storefront.Domain.Catalog.Enums;
using GiftCard.Storefront.Domain.Exceptions;
using Xunit;

namespace GiftCard.Storefront.Domain.Tests.Catalog;

public sealed class GiftCardProductTests
{
    private static GiftCardProduct CreateProduct()
    {
        return GiftCardProduct.Create(
            "Amazon Gift Card",
            25m,
            25m);
    }

    [Fact]
    public void Create_ShouldCreateActiveProduct()
    {
        var product = CreateProduct();

        Assert.NotEqual(Guid.Empty, product.Id);
        Assert.Equal("Amazon Gift Card", product.Name);
        Assert.Equal(25m, product.PriceUsd);
        Assert.Equal(25m, product.FaceValueUsd);
        Assert.Equal(
            GiftCardProductStatus.Active,
            product.Status);
        Assert.True(product.IsActive);
    }

    [Fact]
    public void Create_ShouldRejectEmptyName()
    {
        Assert.Throws<DomainException>(() =>
            GiftCardProduct.Create(" ", 25m, 25m));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-10)]
    public void Create_ShouldRejectInvalidPrice(int price)
    {
        Assert.Throws<DomainException>(() =>
            GiftCardProduct.Create("Gift Card", price, 25m));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void Create_ShouldRejectInvalidFaceValue(
        int faceValue)
    {
        Assert.Throws<DomainException>(() =>
            GiftCardProduct.Create("Gift Card", 25m, faceValue));
    }

    [Fact]
    public void Create_ShouldRejectInvalidPricePrecision()
    {
        Assert.Throws<DomainException>(() =>
            GiftCardProduct.Create("Gift Card", 10.123m, 25m));
    }

    [Fact]
    public void Create_ShouldRejectInvalidFaceValuePrecision()
    {
        Assert.Throws<DomainException>(() =>
            GiftCardProduct.Create("Gift Card", 25m, 10.123m));
    }

    [Fact]
    public void ChangePrice_ShouldUpdatePrice()
    {
        var product = CreateProduct();

        product.ChangePrice(30m);

        Assert.Equal(30m, product.PriceUsd);
        Assert.Equal(25m, product.FaceValueUsd);
    }

    [Fact]
    public void ChangePrice_ShouldRejectInvalidPrice()
    {
        var product = CreateProduct();

        Assert.Throws<DomainException>(() =>
            product.ChangePrice(-5m));

        Assert.Equal(25m, product.PriceUsd);
    }

    [Fact]
    public void Rename_ShouldUpdateName()
    {
        var product = CreateProduct();

        product.Rename("Steam Gift Card");

        Assert.Equal("Steam Gift Card", product.Name);
    }

    [Fact]
    public void Rename_ShouldRejectEmptyName()
    {
        var product = CreateProduct();

        Assert.Throws<DomainException>(() =>
            product.Rename(" "));

        Assert.Equal("Amazon Gift Card", product.Name);
    }

    [Fact]
    public void Deactivate_ShouldDisableProduct()
    {
        var product = CreateProduct();

        product.Deactivate();

        Assert.False(product.IsActive);
        Assert.Equal(
            GiftCardProductStatus.Inactive,
            product.Status);
    }

    [Fact]
    public void Activate_ShouldEnableInactiveProduct()
    {
        var product = CreateProduct();

        product.Deactivate();
        product.Activate();

        Assert.True(product.IsActive);
        Assert.Equal(
            GiftCardProductStatus.Active,
            product.Status);
    }

    [Fact]
    public void StatusChanges_ShouldBeIdempotent()
    {
        var product = CreateProduct();

        product.Deactivate();
        product.Deactivate();

        Assert.False(product.IsActive);

        product.Activate();
        product.Activate();

        Assert.True(product.IsActive);
    }
}