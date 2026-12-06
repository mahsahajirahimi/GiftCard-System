namespace GiftCard.Checkout.Application.Payments.Models;

public sealed record PaymentGatewayResult
{
    public bool IsSuccessful { get; }
    public string? TransactionId { get; }
    public string? FailureReason { get; }

    private PaymentGatewayResult(
        bool isSuccessful,
        string? transactionId,
        string? failureReason)
    {
        IsSuccessful = isSuccessful;
        TransactionId = transactionId;
        FailureReason = failureReason;
    }

    public static PaymentGatewayResult Approved(
        string transactionId)
    {
        if (string.IsNullOrWhiteSpace(transactionId))
        {
            throw new ArgumentException(
                "Transaction ID is required.",
                nameof(transactionId));
        }

        return new PaymentGatewayResult(
            true,
            transactionId.Trim(),
            null);
    }

    public static PaymentGatewayResult Declined(
        string reason)
    {
        if (string.IsNullOrWhiteSpace(reason))
        {
            throw new ArgumentException(
                "Failure reason is required.",
                nameof(reason));
        }

        return new PaymentGatewayResult(
            false,
            null,
            reason.Trim());
    }
}