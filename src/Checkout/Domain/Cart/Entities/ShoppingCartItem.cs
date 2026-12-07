using GiftCard.Checkout.Domain.Exceptions;

namespace GiftCard.Checkout.Domain.Cart.Entities;

public sealed class ShoppingCartItem
{
    private ShoppingCartItem()
    {
    }

    internal ShoppingCartItem(Guid productId, int quantity)
    {
        if (productId == Guid.Empty)
            throw new DomainException("Product ID is required.");

        if (quantity <= 0)
            throw new DomainException("Quantity must be positive.");

        Id = Guid.NewGuid();
        ProductId = productId;
        Quantity = quantity;
    }

    public Guid Id { get; private set; }

    public Guid ProductId { get; private set; }

    public int Quantity { get; private set; }

    internal void IncreaseQuantity(int quantity)
    {
        if (quantity <= 0)
            throw new DomainException("Quantity must be positive.");

        if (Quantity > int.MaxValue - quantity)
            throw new DomainException("Quantity is too large.");

        Quantity += quantity;
    }

    internal void ChangeQuantity(int quantity)
    {
        if (quantity <= 0)
            throw new DomainException("Quantity must be positive.");

        Quantity = quantity;
    }
}