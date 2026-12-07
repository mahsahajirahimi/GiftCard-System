using GiftCard.Checkout.Domain.Cart.Entities;
using GiftCard.Checkout.Domain.Exceptions;

namespace GiftCard.Checkout.Domain.Cart.Aggregates;

public sealed class ShoppingCart
{
    private readonly List<ShoppingCartItem> _items = new();

    private ShoppingCart()
    {
    }

    public Guid Id { get; private set; }

    public Guid CustomerId { get; private set; }

    public IReadOnlyCollection<ShoppingCartItem> Items =>
        _items.AsReadOnly();

    public bool IsEmpty => _items.Count == 0;

    public static ShoppingCart Create(Guid customerId)
    {
        if (customerId == Guid.Empty)
            throw new DomainException("Customer ID is required.");

        return new ShoppingCart
        {
            Id = Guid.NewGuid(),
            CustomerId = customerId
        };
    }

    public void AddItem(Guid productId, int quantity)
    {
        if (productId == Guid.Empty)
            throw new DomainException("Product ID is required.");

        if (quantity <= 0)
            throw new DomainException("Quantity must be positive.");

        var existing = _items.FirstOrDefault(
            item => item.ProductId == productId);

        if (existing is not null)
        {
            existing.IncreaseQuantity(quantity);
            return;
        }

        _items.Add(new ShoppingCartItem(productId, quantity));
    }

    public void UpdateQuantity(Guid productId, int quantity)
    {
        if (quantity <= 0)
            throw new DomainException("Quantity must be positive.");

        var item = _items.FirstOrDefault(
            item => item.ProductId == productId);

        if (item is null)
            throw new DomainException("Product is not in the cart.");

        item.ChangeQuantity(quantity);
    }

    public bool RemoveItem(Guid productId)
    {
        var item = _items.FirstOrDefault(
            item => item.ProductId == productId);

        if (item is null)
            return false;

        return _items.Remove(item);
    }

    public void Clear()
    {
        _items.Clear();
    }
}