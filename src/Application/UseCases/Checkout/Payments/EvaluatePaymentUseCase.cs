using GiftCard.Checkout.Application.Payments.Abstractions;
using GiftCard.Checkout.Application.Payments.Models;
using GiftCard.Checkout.Domain.Exceptions;
using GiftCard.Checkout.Domain.Ordering.Aggregates;
using GiftCard.Checkout.Domain.Ordering.Enums;
using GiftCard.Checkout.Domain.Payments.Aggregates;

namespace GiftCard.Checkout.Application.Payments.UseCases;

public sealed class EvaluatePaymentUseCase
{
    private readonly IPaymentGateway _gateway;

    public EvaluatePaymentUseCase(IPaymentGateway gateway)
    {
        _gateway = gateway
            ?? throw new ArgumentNullException(nameof(gateway));
    }

    public async Task<PaymentEvaluation> ExecuteAsync(
        Order order,
        Guid customerId,
        CancellationToken cancellationToken = default,
        string? idempotencyKey = null)
    {
        ArgumentNullException.ThrowIfNull(order);

        if (customerId == Guid.Empty ||
            order.CustomerId != customerId)
        {
            throw new UnauthorizedAccessException(
                "Order does not belong to this customer.");
        }

        if (order.Status != OrderStatus.PendingPayment &&
            order.Status != OrderStatus.PaymentFailed)
        {
            throw new DomainException(
                "Order is not eligible for payment.");
        }

        if (order.TotalUsd <= 0)
        {
            throw new DomainException(
                "Order total must be positive for payment.");
        }

        var payment = Payment.Start(
            order.Id,
            order.TotalUsd,
            idempotencyKey);

        var request = new PaymentGatewayRequest(
            payment.Id,
            order.Id,
            payment.AmountUsd);

        var result = await _gateway.ChargeAsync(
            request,
            cancellationToken);

        if (result is null)
        {
            throw new InvalidOperationException(
                "Payment gateway returned no result.");
        }

        if (result.IsSuccessful)
        {
            payment.Succeed(result.TransactionId!);
        }
        else
        {
            payment.Fail(result.FailureReason!);
        }

        if (order.Status == OrderStatus.PaymentFailed)
        {
            order.RetryPayment();
        }

        if (result.IsSuccessful)
        {
            order.MarkPaid();
        }
        else
        {
            order.MarkPaymentFailed();
        }

        return new PaymentEvaluation(
            order,
            payment);
    }
}