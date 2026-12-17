using GiftCard.Checkout.Application.Cart.Abstractions;
using GiftCard.Checkout.Application.Ordering.Abstractions;
using GiftCard.Checkout.Domain.Cart.Aggregates;
using GiftCard.Checkout.Domain.Exceptions;

namespace GiftCard.Checkout.Application.Cart.UseCases;

public sealed class ShoppingCartManagementUseCase
{
    private readonly IShoppingCartRepository _carts;
    private readonly ICatalogProductReader _catalog;

    public ShoppingCartManagementUseCase(
        IShoppingCartRepository carts,
        ICatalogProductReader catalog)
    {
        _carts = carts ?? throw new ArgumentNullException(nameof(carts));
        _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
    }

    public Task<ShoppingCart?> GetAsync(
        Guid customerId,
        CancellationToken cancellationToken = default)
    {
        ValidateCustomer(customerId);

        return _carts.GetByCustomerIdAsync(
            customerId,
            cancellationToken);
    }

    public async Task<ShoppingCart> AddItemAsync(
        Guid customerId,
        Guid productId,
        int quantity,
        CancellationToken cancellationToken = default)
    {
        ValidateCustomer(customerId);

        if (productId == Guid.Empty)
            throw new DomainException("Product ID is required.");

        if (quantity <= 0)
            throw new DomainException("Quantity must be positive.");

        var product = await _catalog.GetByIdAsync(
            productId,
            cancellationToken);

        if (product is null ||
            !product.IsActive ||
            product.ProductId != productId)
        {
            throw new DomainException("Product is unavailable.");
        }

        var cart = await _carts.GetByCustomerIdAsync(
            customerId,
            cancellationToken);

        if (cart is null)
        {
            cart = ShoppingCart.Create(customerId);
            cart.AddItem(productId, quantity);

            await _carts.AddAsync(cart, cancellationToken);
        }
        else
        {
            cart.AddItem(productId, quantity);

            await _carts.SaveAsync(cart, cancellationToken);
        }

        return cart;
    }

    public async Task<ShoppingCart> UpdateQuantityAsync(
        Guid customerId,
        Guid productId,
        int quantity,
        CancellationToken cancellationToken = default)
    {
        ValidateCustomer(customerId);

        if (productId == Guid.Empty)
            throw new DomainException("Product ID is required.");

        var cart = await _carts.GetByCustomerIdAsync(
            customerId,
            cancellationToken);

        if (cart is null)
            throw new DomainException("Cart does not exist.");

        cart.UpdateQuantity(productId, quantity);

        await _carts.SaveAsync(cart, cancellationToken);

        return cart;
    }

    public async Task<bool> RemoveItemAsync(
        Guid customerId,
        Guid productId,
        CancellationToken cancellationToken = default)
    {
        ValidateCustomer(customerId);

        if (productId == Guid.Empty)
            throw new DomainException("Product ID is required.");

        var cart = await _carts.GetByCustomerIdAsync(
            customerId,
            cancellationToken);

        if (cart is null)
            return false;

        var removed = cart.RemoveItem(productId);

        if (removed)
            await _carts.SaveAsync(cart, cancellationToken);

        return removed;
    }

    private static void ValidateCustomer(Guid customerId)
    {
        if (customerId == Guid.Empty)
            throw new DomainException("Customer ID is required.");
    }
}