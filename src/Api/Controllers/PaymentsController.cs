using System.IdentityModel.Tokens.Jwt;
using GiftCard.Checkout.Application.Payments.Abstractions;
using GiftCard.Checkout.Application.Payments.Exceptions;
using GiftCard.Checkout.Application.Payments.Models;
using GiftCard.Checkout.Application.Payments.UseCases;
using GiftCard.Checkout.Domain.Exceptions;
using GiftCard.Checkout.Domain.Payments.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GiftCard.Api.Controllers;

public sealed record PaymentResponse(
    Guid PaymentId,
    Guid OrderId,
    decimal AmountUsd,
    string PaymentStatus,
    string OrderStatus,
    string? GatewayTransactionId,
    string? FailureReason);

[ApiController]
[Authorize(Roles = "Customer")]
[Route("api/orders/{orderId:guid}/payments")]
public sealed class PaymentsController : ControllerBase
{
    private readonly ProcessIdempotentPaymentUseCase _processPayment;
    private readonly ReconcilePendingPaymentUseCase _reconcilePayment;
    private readonly IPaymentAttemptStore _paymentStore;

    public PaymentsController(
        ProcessIdempotentPaymentUseCase processPayment,
        ReconcilePendingPaymentUseCase reconcilePayment,
        IPaymentAttemptStore paymentStore)
    {
        _processPayment = processPayment;
        _reconcilePayment = reconcilePayment;
        _paymentStore = paymentStore;
    }

    [HttpPost]
    public async Task<ActionResult<PaymentResponse>> Create(
        Guid orderId,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
        CancellationToken cancellationToken)
    {
        if (!TryGetCustomerId(out var customerId))
            return Unauthorized();

        if (!Guid.TryParse(idempotencyKey, out var key) ||
            key == Guid.Empty)
        {
            return BadRequest(new
            {
                Error = "A valid Idempotency-Key header is required."
            });
        }

        try
        {
            var payment = await _processPayment.ExecuteAsync(
                orderId,
                customerId,
                key,
                cancellationToken);

            var response = ToResponse(payment);

            if (payment.PaymentStatus == PaymentStatus.Pending)
            {
                return AcceptedAtAction(
                    nameof(GetById),
                    new { orderId, paymentId = payment.PaymentId },
                    response);
            }

            return Ok(response);
        }
        catch (KeyNotFoundException)
        {
            return NotFound(new { Error = "Order not found." });
        }
        catch (PaymentAttemptConflictException ex)
        {
            return Conflict(new { Error = ex.Message });
        }
        catch (InvalidOperationException ex) when (
            ex.Message is
                "Another payment attempt is still pending." or
                "Another payment attempt already exists." or
                "Order is not eligible for payment.")
        {
            return Conflict(new { Error = ex.Message });
        }
        catch (DomainException ex)
        {
            return Conflict(new { Error = ex.Message });
        }
        catch (InvalidOperationException ex) when (
            ex.Message.StartsWith(
                "Payment gateway outcome is unknown.",
                StringComparison.Ordinal) ||
            ex.Message.StartsWith(
                "Payment gateway returned no result.",
                StringComparison.Ordinal))
        {
            return StatusCode(
                StatusCodes.Status503ServiceUnavailable,
                new
                {
                    Error = "Payment outcome is unknown.",
                    Message = "Retry with the same Idempotency-Key."
                });
        }
    }

    [HttpGet("{paymentId:guid}")]
    public async Task<ActionResult<PaymentResponse>> GetById(
        Guid orderId,
        Guid paymentId,
        CancellationToken cancellationToken)
    {
        if (!TryGetCustomerId(out var customerId))
            return Unauthorized();

        var payment = await _paymentStore.GetAsync(
            orderId,
            customerId,
            paymentId,
            cancellationToken);

        if (payment is null)
            return NotFound(new { Error = "Payment not found." });

        return Ok(ToResponse(payment));
    }

    [HttpPost("{paymentId:guid}/reconcile")]
    public async Task<ActionResult<PaymentResponse>> Reconcile(
        Guid orderId,
        Guid paymentId,
        CancellationToken cancellationToken)
    {
        if (!TryGetCustomerId(out var customerId))
            return Unauthorized();

        try
        {
            var payment = await _reconcilePayment.ExecuteAsync(
                orderId,
                customerId,
                paymentId,
                cancellationToken);

            if (payment is null)
            {
                return NotFound(new
                {
                    Error = "Payment not found."
                });
            }

            var response = ToResponse(payment);

            if (payment.PaymentStatus == PaymentStatus.Pending)
            {
                return AcceptedAtAction(
                    nameof(GetById),
                    new { orderId, paymentId },
                    response);
            }

            return Ok(response);
        }
        catch (TimeoutException)
        {
            return StatusCode(
                StatusCodes.Status503ServiceUnavailable,
                new { Error = "Gateway result is temporarily unavailable." });
        }
        catch (HttpRequestException)
        {
            return StatusCode(
                StatusCodes.Status503ServiceUnavailable,
                new { Error = "Gateway result is temporarily unavailable." });
        }
    }

    private bool TryGetCustomerId(out Guid customerId)
    {
        var subject = User.FindFirst(
            JwtRegisteredClaimNames.Sub)?.Value;

        return Guid.TryParse(subject, out customerId) &&
               customerId != Guid.Empty;
    }

    private static PaymentResponse ToResponse(
        PaymentAttemptSnapshot payment)
    {
        return new PaymentResponse(
            payment.PaymentId,
            payment.OrderId,
            payment.AmountUsd,
            payment.PaymentStatus.ToString(),
            payment.OrderStatus.ToString(),
            payment.GatewayTransactionId,
            payment.FailureReason);
    }
}