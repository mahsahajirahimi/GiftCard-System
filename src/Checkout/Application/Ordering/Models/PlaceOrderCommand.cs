namespace GiftCard.Checkout.Application.Ordering.Models;

public readonly record struct PlaceOrderLine(
    Guid ProductId,
    int Quantity);

public sealed record PlaceOrderCommand(
    Guid CustomerId,
    IReadOnlyList<PlaceOrderLine> Items);