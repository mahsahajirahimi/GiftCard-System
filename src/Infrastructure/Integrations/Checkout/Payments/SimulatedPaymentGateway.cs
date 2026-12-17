using System.Collections.Concurrent;
using GiftCard.Checkout.Application.Payments.Abstractions;
using GiftCard.Checkout.Application.Payments.Models;

namespace GiftCard.Checkout.Infrastructure.Payments;

public sealed class SimulatedPaymentGateway :
    IPaymentGateway,
    IPaymentGatewayResultReader
{
    private readonly ConcurrentDictionary<Guid, StoredPayment> _payments = new();

    public Task<PaymentGatewayResult> ChargeAsync(
        PaymentGatewayRequest request,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        ArgumentNullException.ThrowIfNull(request);

        if (request.PaymentId == Guid.Empty ||
            request.OrderId == Guid.Empty ||
            request.AmountUsd <= 0)
        {
            throw new ArgumentException(
                "Invalid payment request.",
                nameof(request));
        }

        var stored = _payments.GetOrAdd(
            request.PaymentId,
            _ => new StoredPayment(
                request.OrderId,
                request.AmountUsd,
                PaymentGatewayResult.Approved(
                    $"sim_{request.PaymentId:N}")));

        if (stored.OrderId != request.OrderId ||
            stored.AmountUsd != request.AmountUsd)
        {
            throw new InvalidOperationException(
                "Payment ID was previously used with different payment details.");
        }

        return Task.FromResult(stored.Result);
    }

    public Task<PaymentGatewayResult?> GetResultAsync(
        Guid paymentId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (paymentId == Guid.Empty)
        {
            throw new ArgumentException(
                "Payment ID is required.",
                nameof(paymentId));
        }

        var result = _payments.TryGetValue(
            paymentId,
            out var stored)
            ? stored.Result
            : null;

        return Task.FromResult(result);
    }

    private sealed record StoredPayment(
        Guid OrderId,
        decimal AmountUsd,
        PaymentGatewayResult Result);
}