namespace GiftCard.Checkout.Infrastructure.Ordering;

public sealed class RewardRedemptionReleaseOutboxMessage
{
    private RewardRedemptionReleaseOutboxMessage()
    {
    }

    public Guid Id { get; private set; }

    public Guid OrderId { get; private set; }

    public Guid CustomerId { get; private set; }

    public int Points { get; private set; }

    public DateTimeOffset CreatedAtUtc { get; private set; }

    public DateTimeOffset? ProcessedAtUtc { get; private set; }

    public static RewardRedemptionReleaseOutboxMessage Create(
        Guid orderId,
        Guid customerId,
        int points,
        DateTimeOffset createdAtUtc)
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

        if (points <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(points));
        }

        return new RewardRedemptionReleaseOutboxMessage
        {
            Id = Guid.NewGuid(),
            OrderId = orderId,
            CustomerId = customerId,
            Points = points,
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