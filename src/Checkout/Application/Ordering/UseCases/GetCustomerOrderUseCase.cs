using GiftCard.Checkout.Application.Ordering.Abstractions;
using GiftCard.Checkout.Domain.Ordering.Aggregates;

namespace GiftCard.Checkout.Application.Ordering.UseCases;

public sealed class GetCustomerOrderUseCase
{
    private readonly IOrderRepository _orders;

    public GetCustomerOrderUseCase(
        IOrderRepository orders)
    {
        _orders = orders
            ?? throw new ArgumentNullException(nameof(orders));
    }

    public async Task<Order?> ExecuteAsync(
        Guid orderId,
        Guid customerId,
        CancellationToken cancellationToken = default)
    {
        if (orderId == Guid.Empty ||
            customerId == Guid.Empty)
        {
            return null;
        }

        var order = await _orders.GetByIdAsync(
            orderId,
            cancellationToken);

        if (order is null ||
            order.CustomerId != customerId)
        {
            return null;
        }

        return order;
    }
}