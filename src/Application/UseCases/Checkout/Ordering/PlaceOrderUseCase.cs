using GiftCard.Checkout.Application.Ordering.Abstractions;
using GiftCard.Checkout.Application.Ordering.Models;
using GiftCard.Checkout.Domain.Exceptions;
using GiftCard.Checkout.Domain.Ordering.Aggregates;
using GiftCard.Checkout.Domain.Ordering.Entities;

namespace GiftCard.Checkout.Application.Ordering.UseCases;

public sealed class PlaceOrderUseCase
{
    private readonly ICatalogProductReader _catalog;
    private readonly IOrderRepository _orders;

    public PlaceOrderUseCase(
        ICatalogProductReader catalog,
        IOrderRepository orders)
    {
        _catalog = catalog
            ?? throw new ArgumentNullException(nameof(catalog));

        _orders = orders
            ?? throw new ArgumentNullException(nameof(orders));
    }

    public async Task<Order> ExecuteAsync(
        PlaceOrderCommand command,
        CancellationToken cancellationToken = default,
        Func<Order, CancellationToken, Task>? beforePersist = null)
    {
        ArgumentNullException.ThrowIfNull(command);

        if (command.CustomerId == Guid.Empty)
        {
            throw new DomainException(
                "Invalid customer ID.");
        }

        if (command.Items is null ||
            command.Items.Count == 0)
        {
            throw new DomainException(
                "An order must contain at least one item.");
        }

        var orderItems = new List<OrderItem>();

        foreach (var line in command.Items)
        {
            if (line.Quantity <= 0)
            {
                throw new DomainException(
                    "Quantity must be positive.");
            }

            var product = await _catalog.GetByIdAsync(
                line.ProductId,
                cancellationToken);

            if (product is null || !product.IsActive)
            {
                throw new DomainException(
                    "Product is unavailable.");
            }

            if (product.ProductId != line.ProductId)
            {
                throw new DomainException(
                    "Catalog returned an invalid product.");
            }

            orderItems.Add(new OrderItem(
                product.ProductId,
                product.Name,
                line.Quantity,
                product.PriceUsd,
                product.FaceValueUsd));
        }

        var order = Order.Place(
            command.CustomerId,
            orderItems);

        if (beforePersist is not null)
        {
            await beforePersist(
                order,
                cancellationToken);
        }

        await _orders.AddAsync(
            order,
            cancellationToken);

        return order;
    }
}