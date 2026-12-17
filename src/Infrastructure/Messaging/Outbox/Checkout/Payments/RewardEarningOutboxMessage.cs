namespace GiftCard.Checkout.Infrastructure.Payments;

public sealed class RewardEarningOutboxMessage
{
    private RewardEarningOutboxMessage()
    {
    }

    public Guid Id { get; private set; }

    public Guid OrderId { get; private set; }

    public Guid CustomerId { get; private set; }

    public decimal PaidAmountUsd { get; private set; }

    public int LoyaltyPointsUsed { get; private set; }

    public DateTimeOffset CreatedAtUtc { get; private set; }

    public DateTimeOffset? ProcessedAtUtc { get; private set; }

    public static RewardEarningOutboxMessage Create(
        Guid orderId,
        Guid customerId,
        decimal paidAmountUsd,
        DateTimeOffset createdAtUtc,
        int loyaltyPointsUsed = 0)
    {
        if (orderId == Guid.Empty)
        {
            throw new ArgumentException(
                "Order ID is required.",
                nameof(orderId));
        }

        if (customerId == Guid.Empty)
        {
            throw new ArgumentException(
                "Customer ID is required.",
                nameof(customerId));
        }

        if (paidAmountUsd < 0 ||
            decimal.Round(paidAmountUsd, 2) != paidAmountUsd)
        {
            throw new ArgumentOutOfRangeException(
                nameof(paidAmountUsd));
        }

        if (loyaltyPointsUsed < 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(loyaltyPointsUsed));
        }

        return new RewardEarningOutboxMessage
        {
            Id = Guid.NewGuid(),
            OrderId = orderId,
            CustomerId = customerId,
            PaidAmountUsd = paidAmountUsd,
            LoyaltyPointsUsed = loyaltyPointsUsed,
            CreatedAtUtc = createdAtUtc
        };
    }

    public void MarkProcessed(DateTimeOffset processedAtUtc)
    {
        if (ProcessedAtUtc is not null)
        {
            return;
        }

        if (processedAtUtc < CreatedAtUtc)
        {
            throw new ArgumentOutOfRangeException(
                nameof(processedAtUtc));
        }

        ProcessedAtUtc = processedAtUtc;
    }
}