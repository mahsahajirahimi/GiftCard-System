using GiftCard.Checkout.Application.Payments.Abstractions;
using GiftCard.Checkout.Application.Payments.Models;

namespace GiftCard.Checkout.Application.Payments.UseCases;

public sealed class ProcessIdempotentPaymentUseCase
{
    private readonly IPaymentAttemptStore _store;
    private readonly IPaymentGateway _gateway;

    public ProcessIdempotentPaymentUseCase(
        IPaymentAttemptStore store,
        IPaymentGateway gateway)
    {
        _store = store
            ?? throw new ArgumentNullException(nameof(store));

        _gateway = gateway
            ?? throw new ArgumentNullException(nameof(gateway));
    }

    public async Task<PaymentAttemptSnapshot> ExecuteAsync(
        Guid orderId,
        Guid customerId,
        Guid idempotencyKey,
        CancellationToken cancellationToken = default)
    {
        if (orderId == Guid.Empty ||
            customerId == Guid.Empty)
        {
            throw new KeyNotFoundException("Order not found.");
        }

        if (idempotencyKey == Guid.Empty)
        {
            throw new ArgumentException(
                "Idempotency key is required.",
                nameof(idempotencyKey));
        }

        var attempt = await _store.ReserveAsync(
            orderId,
            customerId,
            idempotencyKey,
            cancellationToken);

        if (!attempt.IsNewAttempt)
            return attempt;

        var request = new PaymentGatewayRequest(
            attempt.PaymentId,
            attempt.OrderId,
            attempt.AmountUsd);

        PaymentGatewayResult gatewayResult;

        try
        {
            gatewayResult = await _gateway.ChargeAsync(
                request,
                cancellationToken);
        }
        catch (OperationCanceledException)
            when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException(
                "Payment gateway outcome is unknown. " +
                "The payment attempt remains pending.",
                ex);
        }

        if (gatewayResult is null)
        {
            throw new InvalidOperationException(
                "Payment gateway returned no result. " +
                "The payment attempt remains pending.");
        }

        return await _store.CompleteAsync(
            attempt.OrderId,
            attempt.PaymentId,
            gatewayResult,
            cancellationToken);
    }
}