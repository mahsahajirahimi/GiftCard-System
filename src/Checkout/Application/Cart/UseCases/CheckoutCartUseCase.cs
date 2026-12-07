using GiftCard.Checkout.Application.Cart.Abstractions;
using GiftCard.Checkout.Application.Ordering.Models;
using GiftCard.Checkout.Application.Ordering.UseCases;
using GiftCard.Checkout.Domain.Exceptions;
using GiftCard.Checkout.Domain.Ordering.Aggregates;

namespace GiftCard.Checkout.Application.Cart.UseCases;

public sealed class CheckoutCartUseCase
{
    private readonly ICartCheckoutSession _session;
    private readonly PlaceOrderUseCase _placeOrder;

    public CheckoutCartUseCase(
        ICartCheckoutSession session,
        PlaceOrderUseCase placeOrder)
    {
        _session = session;
        _placeOrder = placeOrder;
    }

    public Task<Order> ExecuteAsync(
        Guid customerId,
        CancellationToken cancellationToken = default)
    {
        if (customerId == Guid.Empty)
            throw new DomainException("Customer ID is required.");

        return _session.ExecuteAsync(
            customerId,
            async (cart, token) =>
            {
                if (cart.IsEmpty)
                    throw new DomainException("Cart is empty.");

                var lines = cart.Items
                    .Select(item => new PlaceOrderLine(
                        item.ProductId,
                        item.Quantity))
                    .ToArray();

                var command = new PlaceOrderCommand(
                    customerId,
                    lines);

                var order = await _placeOrder.ExecuteAsync(
                    command,
                    token);

                cart.Clear();

                return order;
            },
            cancellationToken);
    }
}