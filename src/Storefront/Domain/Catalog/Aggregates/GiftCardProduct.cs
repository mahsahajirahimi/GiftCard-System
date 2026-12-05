using GiftCard.Storefront.Domain.Catalog.Enums;
using GiftCard.Storefront.Domain.Exceptions;

namespace GiftCard.Storefront.Domain.Catalog.Aggregates;

public sealed class GiftCardProduct
{
    public Guid Id { get; private set; }
    public string Name { get; private set; }
    public decimal PriceUsd { get; private set; }
    public decimal FaceValueUsd { get; private set; }

    public GiftCardProductStatus Status { get; private set; }

    public bool IsActive =>
        Status == GiftCardProductStatus.Active;

    private GiftCardProduct(
        string name,
        decimal priceUsd,
        decimal faceValueUsd)
    {
        Id = Guid.NewGuid();
        Name = name.Trim();
        PriceUsd = priceUsd;
        FaceValueUsd = faceValueUsd;
        Status = GiftCardProductStatus.Active;
    }

    public static GiftCardProduct Create(
        string name,
        decimal priceUsd,
        decimal faceValueUsd)
    {
        ValidateName(name);
        ValidateAmount(priceUsd, "Price");
        ValidateAmount(faceValueUsd, "Face value");

        return new GiftCardProduct(
            name,
            priceUsd,
            faceValueUsd);
    }

    public void Rename(string newName)
    {
        ValidateName(newName);
        Name = newName.Trim();
    }

    public void ChangePrice(decimal newPriceUsd)
    {
        ValidateAmount(newPriceUsd, "Price");
        PriceUsd = newPriceUsd;
    }

    public void Activate()
    {
        Status = GiftCardProductStatus.Active;
    }

    public void Deactivate()
    {
        Status = GiftCardProductStatus.Inactive;
    }

    private static void ValidateName(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new DomainException(
                "Product name is required.");
        }
    }

    private static void ValidateAmount(
        decimal amount,
        string field)
    {
        if (amount <= 0 ||
            decimal.Round(amount, 2) != amount)
        {
            throw new DomainException(
                $"{field} must be positive " +
                "and have at most two decimal places.");
        }
    }
}