using GiftCard.Checkout.Application.Payments.Abstractions;
using GiftCard.Checkout.Application.Payments.Models;
using GiftCard.Checkout.Domain.Payments.Enums;

namespace GiftCard.Checkout.Application.Payments.UseCases;

public sealed class ReconcilePendingPaymentUseCase
{
    private readonly IPaymentAttemptStore _paymentStore;
    private readonly IPaymentGatewayResultReader _gatewayResultReader;

    public ReconcilePendingPaymentUseCase(
        IPaymentAttemptStore paymentStore,
        IPaymentGatewayResultReader gatewayResultReader)
    {
        _paymentStore = paymentStore;
        _gatewayResultReader = gatewayResultReader;
    }

    public async Task<PaymentAttemptSnapshot?> ExecuteAsync(
        Guid orderId,
        Guid customerId,
        Guid paymentId,
        CancellationToken cancellationToken = default)
    {
        if (orderId == Guid.Empty)
            throw new ArgumentException(
                "Order ID is required.",
                nameof(orderId));

        if (customerId == Guid.Empty)
            throw new ArgumentException(
                "Customer ID is required.",
                nameof(customerId));

        if (paymentId == Guid.Empty)
            throw new ArgumentException(
                "Payment ID is required.",
                nameof(paymentId));

        var payment = await _paymentStore.GetAsync(
            orderId,
            customerId,
            paymentId,
            cancellationToken);

        if (payment is null)
            return null;

        if (payment.PaymentStatus != PaymentStatus.Pending)
            return payment;

        var gatewayResult = await _gatewayResultReader.GetResultAsync(
            payment.PaymentId,
            cancellationToken);

        if (gatewayResult is null)
            return payment;

        return await _paymentStore.CompleteAsync(
            orderId,
            paymentId,
            gatewayResult,
            cancellationToken);
    }
}