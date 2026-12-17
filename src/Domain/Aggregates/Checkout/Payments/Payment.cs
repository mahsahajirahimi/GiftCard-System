
using GiftCard.Checkout.Domain.Exceptions;
using GiftCard.Checkout.Domain.Payments.Enums;

namespace GiftCard.Checkout.Domain.Payments.Aggregates;

public sealed class Payment
{
    public Guid Id { get; private set; }
    public Guid OrderId { get; private set; }
    public decimal AmountUsd { get; private set; }

    public PaymentStatus Status { get; private set; }
    public string? GatewayTransactionId { get; private set; }
    public string? FailureReason { get; private set; }
    public string? IdempotencyKey { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }

    private Payment()
    {
    }

    private Payment(
        Guid orderId,
        decimal amountUsd,
        string? idempotencyKey)
    {
        Id = Guid.NewGuid();
        OrderId = orderId;
        AmountUsd = amountUsd;
        IdempotencyKey = idempotencyKey;
        Status = PaymentStatus.Pending;
        CreatedAtUtc = DateTime.UtcNow;
    }

    public static Payment Start(
        Guid orderId,
        decimal amountUsd,
        string? idempotencyKey = null)
    {
        if (orderId == Guid.Empty)
            throw new DomainException("Invalid order ID.");

        if (amountUsd <= 0 ||
            decimal.Round(amountUsd, 2) != amountUsd)
        {
            throw new DomainException("Invalid payment amount.");
        }

        if (idempotencyKey is not null)
        {
            idempotencyKey = idempotencyKey.Trim();

            if (idempotencyKey.Length == 0 ||
                idempotencyKey.Length > 128)
            {
                throw new DomainException(
                    "Invalid idempotency key.");
            }
        }

        return new Payment(
            orderId,
            amountUsd,
            idempotencyKey);
    }

    public void Succeed(string transactionId)
    {
        if (string.IsNullOrWhiteSpace(transactionId))
            throw new DomainException(
                "Transaction ID is required.");

        transactionId = transactionId.Trim();

        if (Status == PaymentStatus.Succeeded)
        {
            if (GatewayTransactionId == transactionId)
                return;

            throw new DomainException(
                "Payment already has a different transaction ID.");
        }

        if (Status != PaymentStatus.Pending)
            throw new DomainException(
                "Only pending payments can succeed.");

        GatewayTransactionId = transactionId;
        Status = PaymentStatus.Succeeded;
    }

    public void Fail(string reason)
    {
        if (string.IsNullOrWhiteSpace(reason))
            throw new DomainException(
                "Failure reason is required.");

        if (Status == PaymentStatus.Failed)
            return;

        if (Status != PaymentStatus.Pending)
            throw new DomainException(
                "Only pending payments can fail.");

        FailureReason = reason.Trim();
        Status = PaymentStatus.Failed;
    }
}