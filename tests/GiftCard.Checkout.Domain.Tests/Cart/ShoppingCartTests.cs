using GiftCard.Checkout.Domain.Cart.Aggregates;
using GiftCard.Checkout.Domain.Exceptions;

namespace GiftCard.Checkout.Domain.Tests.Cart;

public sealed class ShoppingCartTests
{
    [Fact]
    public void NewCart_ShouldBeEmpty()
    {
        var customerId = Guid.NewGuid();

        var cart = ShoppingCart.Create(customerId);

        Assert.Equal(customerId, cart.CustomerId);
        Assert.NotEqual(Guid.Empty, cart.Id);
        Assert.True(cart.IsEmpty);
    }

    [Fact]
    public void AddItem_ShouldIncreaseQuantityForSameProduct()
    {
        var cart = ShoppingCart.Create(Guid.NewGuid());
        var productId = Guid.NewGuid();

        cart.AddItem(productId, 2);
        cart.AddItem(productId, 3);

        var item = Assert.Single(cart.Items);

        Assert.Equal(productId, item.ProductId);
        Assert.Equal(5, item.Quantity);
    }

    [Fact]
    public void UpdateQuantity_ShouldReplaceQuantity()
    {
        var cart = ShoppingCart.Create(Guid.NewGuid());
        var productId = Guid.NewGuid();

        cart.AddItem(productId, 2);
        cart.UpdateQuantity(productId, 7);

        Assert.Equal(7, Assert.Single(cart.Items).Quantity);
    }

    [Fact]
    public void RemoveItem_ShouldRemoveProduct()
    {
        var cart = ShoppingCart.Create(Guid.NewGuid());
        var productId = Guid.NewGuid();

        cart.AddItem(productId, 1);

        Assert.True(cart.RemoveItem(productId));
        Assert.True(cart.IsEmpty);
        Assert.False(cart.RemoveItem(productId));
    }

    [Fact]
    public void Clear_ShouldRemoveAllItems()
    {
        var cart = ShoppingCart.Create(Guid.NewGuid());

        cart.AddItem(Guid.NewGuid(), 1);
        cart.AddItem(Guid.NewGuid(), 2);

        cart.Clear();

        Assert.True(cart.IsEmpty);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void AddItem_WithInvalidQuantity_ShouldFail(int quantity)
    {
        var cart = ShoppingCart.Create(Guid.NewGuid());

        Assert.Throws<DomainException>(
            () => cart.AddItem(Guid.NewGuid(), quantity));
    }

    [Fact]
    public void UpdateQuantity_ForMissingProduct_ShouldFail()
    {
        var cart = ShoppingCart.Create(Guid.NewGuid());

        Assert.Throws<DomainException>(
            () => cart.UpdateQuantity(Guid.NewGuid(), 2));
    }

    [Fact]
    public void Create_WithEmptyCustomerId_ShouldFail()
    {
        Assert.Throws<DomainException>(
            () => ShoppingCart.Create(Guid.Empty));
    }
}