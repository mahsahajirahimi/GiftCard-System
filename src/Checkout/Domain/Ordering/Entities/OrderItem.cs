using GiftCard.Checkout.Domain.Exceptions;

namespace GiftCard.Checkout.Domain.Ordering.Entities;

public sealed class OrderItem
{
    public Guid Id { get; }
    public Guid ProductId { get; }
    public string ProductName { get; }
    public int Quantity { get; }
    public decimal UnitPriceUsd { get; }
    public decimal FaceValueUsd { get; }

    public decimal LineTotalUsd => Quantity * UnitPriceUsd;

    public OrderItem(
        Guid productId,
        string productName,
        int quantity,
        decimal unitPriceUsd,
        decimal faceValueUsd)
    {
        if (productId == Guid.Empty)
            throw new DomainException("Invalid product ID.");

        if (string.IsNullOrWhiteSpace(productName))
            throw new DomainException(
                "Product name is required.");

        if (quantity <= 0)
            throw new DomainException(
                "Quantity must be positive.");

        if (unitPriceUsd <= 0 ||
            decimal.Round(unitPriceUsd, 2) != unitPriceUsd)
            throw new DomainException(
                "Invalid unit price.");

        if (faceValueUsd <= 0 ||
            decimal.Round(faceValueUsd, 2) != faceValueUsd)
            throw new DomainException(
                "Invalid face value.");

        Id = Guid.NewGuid();
        ProductId = productId;
        ProductName = productName.Trim();
        Quantity = quantity;
        UnitPriceUsd = unitPriceUsd;
        FaceValueUsd = faceValueUsd;
    }
}
