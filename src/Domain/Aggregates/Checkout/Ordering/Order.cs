using GiftCard.Checkout.Domain.Exceptions;
using GiftCard.Checkout.Domain.Ordering.Entities;
using GiftCard.Checkout.Domain.Ordering.Enums;

namespace GiftCard.Checkout.Domain.Ordering.Aggregates;

public sealed class Order
{
    private readonly List<OrderItem> _items = new();

    public Guid Id { get; private set; }
    public Guid CustomerId { get; private set; }
    public IReadOnlyList<OrderItem> Items =>
        _items.AsReadOnly();
    public OrderStatus Status { get; private set; }

    public decimal SubtotalUsd { get; private set; }
    public decimal DiscountUsd { get; private set; }
    public decimal TotalUsd { get; private set; }

    public int LoyaltyPointsUsed { get; private set; }
    public decimal LoyaltyDiscountUsd { get; private set; }
    private Order()
    {
    }

    private Order(
        Guid customerId,
        IReadOnlyList<OrderItem> items,
        decimal discountUsd)
    {
        Id = Guid.NewGuid();
        CustomerId = customerId;
        _items.AddRange(items);

        SubtotalUsd = items.Sum(x => x.LineTotalUsd);
        DiscountUsd = discountUsd;
        TotalUsd = SubtotalUsd - DiscountUsd;

        LoyaltyPointsUsed = 0;
        LoyaltyDiscountUsd = 0m;
        Status = OrderStatus.PendingPayment;
    }

    public static Order Place(
        Guid customerId,
        IEnumerable<OrderItem> items,
        decimal discountUsd = 0m)
    {
        if (customerId == Guid.Empty)
        {
            throw new DomainException(
                "Invalid customer ID.");
        }

        ArgumentNullException.ThrowIfNull(items);

        var snapshot = items.ToList();

        if (snapshot.Count == 0)
        {
            throw new DomainException(
                "An order must contain at least one item.");
        }

        var subtotal = snapshot.Sum(x => x.LineTotalUsd);

        if (discountUsd < 0 ||
            decimal.Round(discountUsd, 2) != discountUsd ||
            discountUsd > subtotal)
        {
            throw new DomainException(
                "Invalid discount.");
        }

        return new Order(
            customerId,
            snapshot.AsReadOnly(),
            discountUsd);
    }

    public void ApplyLoyaltyDiscount(
        int points,
        decimal discountUsd)
    {
        EnsureStatus(OrderStatus.PendingPayment);

        if (LoyaltyPointsUsed > 0)
        {
            if (LoyaltyPointsUsed == points &&
                LoyaltyDiscountUsd == discountUsd)
            {
                return;
            }

            throw new DomainException(
                "A different loyalty discount is already applied.");
        }

        if (points <= 0)
        {
            throw new DomainException(
                "Loyalty points must be positive.");
        }

        if (discountUsd <= 0 ||
            decimal.Round(discountUsd, 2) != discountUsd)
        {
            throw new DomainException(
                "Invalid loyalty discount.");
        }

        if (discountUsd >= TotalUsd)
        {
            throw new DomainException(
                "Loyalty discount must leave a positive payment amount.");
        }

        LoyaltyPointsUsed = points;
        LoyaltyDiscountUsd = discountUsd;

        DiscountUsd += discountUsd;
        TotalUsd -= discountUsd;
    }

    public void MarkPaid()
    {
        if (Status == OrderStatus.Paid)
        {
            return;
        }

        EnsureStatus(OrderStatus.PendingPayment);

        Status = OrderStatus.Paid;
    }

    public void MarkPaymentFailed()
    {
        if (Status == OrderStatus.PaymentFailed)
        {
            return;
        }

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
        {
            return;
        }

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
