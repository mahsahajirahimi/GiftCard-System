using GiftCard.Checkout.Domain.Exceptions;
using GiftCard.Checkout.Domain.Ordering.Entities;
using GiftCard.Checkout.Domain.Ordering.Enums;

namespace GiftCard.Checkout.Domain.Ordering.Aggregates;

public sealed class Order
{
    public Guid Id { get; }
    public Guid CustomerId { get; }
    public IReadOnlyList<OrderItem> Items { get; }

    public OrderStatus Status { get; private set; }

    public decimal SubtotalUsd { get; }
    public decimal DiscountUsd { get; }
    public decimal TotalUsd { get; }

    private Order(
        Guid customerId,
        IReadOnlyList<OrderItem> items,
        decimal discountUsd)
    {
        Id = Guid.NewGuid();
        CustomerId = customerId;
        Items = items;

        SubtotalUsd = items.Sum(x => x.LineTotalUsd);
        DiscountUsd = discountUsd;
        TotalUsd = SubtotalUsd - DiscountUsd;

        Status = OrderStatus.PendingPayment;
    }

    public static Order Place(
        Guid customerId,
        IEnumerable<OrderItem> items,
        decimal discountUsd = 0m)
    {
        if (customerId == Guid.Empty)
            throw new DomainException(
                "Invalid customer ID.");

        ArgumentNullException.ThrowIfNull(items);

        var snapshot = items.ToList();

        if (snapshot.Count == 0)
            throw new DomainException(
                "An order must contain at least one item.");

        decimal subtotal = snapshot.Sum(
            x => x.LineTotalUsd);

        if (discountUsd < 0 ||
            decimal.Round(discountUsd, 2) != discountUsd ||
            discountUsd > subtotal)
            throw new DomainException(
                "Invalid discount.");

        return new Order(
            customerId,
            snapshot.AsReadOnly(),
            discountUsd);
    }

    public void MarkPaid()
    {
        if (Status == OrderStatus.Paid)
            return;

        EnsureStatus(OrderStatus.PendingPayment);

        Status = OrderStatus.Paid;
    }

    public void MarkPaymentFailed()
    {
        if (Status == OrderStatus.PaymentFailed)
            return;

        EnsureStatus(OrderStatus.PendingPayment);

        Status = OrderStatus.PaymentFailed;
    }

    public void RetryPayment()
    {
        EnsureStatus(OrderStatus.PaymentFailed);

        Status = OrderStatus.PendingPayment;
    }

    public void Fulfill()
    {
        if (Status == OrderStatus.Fulfilled)
            return;

        EnsureStatus(OrderStatus.Paid);

        Status = OrderStatus.Fulfilled;
    }

    public void Cancel()
    {
        if (Status != OrderStatus.PendingPayment &&
            Status != OrderStatus.PaymentFailed)
        {
            throw new DomainException(
                "This order cannot be cancelled.");
        }

        Status = OrderStatus.Cancelled;
    }

    private void EnsureStatus(OrderStatus expected)
    {
        if (Status != expected)
        {
            throw new DomainException(
                $"Invalid transition from {Status}. " +
                $"Expected {expected}.");
        }
    }
}
