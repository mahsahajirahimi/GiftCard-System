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
    private readonly ILoyaltyCheckoutReservation? _loyaltyReservation;

    public CheckoutCartUseCase(
        ICartCheckoutSession session,
        PlaceOrderUseCase placeOrder,
        ILoyaltyCheckoutReservation? loyaltyReservation = null)
    {
        _session = session
            ?? throw new ArgumentNullException(nameof(session));

        _placeOrder = placeOrder
            ?? throw new ArgumentNullException(nameof(placeOrder));

        _loyaltyReservation = loyaltyReservation;
    }

    public Task<Order> ExecuteAsync(
        Guid customerId,
        CancellationToken cancellationToken = default)
    {
        return ExecuteAsync(
            customerId,
            0,
            cancellationToken);
    }

    public Task<Order> ExecuteAsync(
        Guid customerId,
        int requestedPoints,
        CancellationToken cancellationToken = default)
    {
        if (customerId == Guid.Empty)
        {
            throw new DomainException(
                "Customer ID is required.");
        }

        if (requestedPoints < 0)
        {
            throw new DomainException(
                "Requested points cannot be negative.");
        }

        if (requestedPoints > 0 &&
            _loyaltyReservation is null)
        {
            throw new DomainException(
                "Loyalty redemption is unavailable.");
        }

        return _session.ExecuteAsync(
            customerId,
            async (cart, token) =>
            {
                if (cart.IsEmpty)
                {
                    throw new DomainException(
                        "Cart is empty.");
                }

                var lines = cart.Items
                    .Select(item => new PlaceOrderLine(
                        item.ProductId,
                        item.Quantity))
                    .ToArray();

                var command = new PlaceOrderCommand(
                    customerId,
                    lines);

                Func<Order, CancellationToken, Task>? beforePersist =
                    null;

                if (requestedPoints > 0)
                {
                    beforePersist = (order, ct) =>
                        _loyaltyReservation!.ReserveAsync(
                            order,
                            requestedPoints,
                            ct);
                }

                var order = await _placeOrder.ExecuteAsync(
                    command,
                    token,
                    beforePersist);

                cart.Clear();

                return order;
            },
            cancellationToken);
    }
}