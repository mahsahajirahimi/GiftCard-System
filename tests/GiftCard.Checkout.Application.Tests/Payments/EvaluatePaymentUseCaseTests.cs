using GiftCard.Checkout.Application.Payments.Abstractions;
using GiftCard.Checkout.Application.Payments.Models;
using GiftCard.Checkout.Application.Payments.UseCases;
using GiftCard.Checkout.Domain.Exceptions;
using GiftCard.Checkout.Domain.Ordering.Aggregates;
using GiftCard.Checkout.Domain.Ordering.Entities;
using GiftCard.Checkout.Domain.Ordering.Enums;
using GiftCard.Checkout.Domain.Payments.Enums;
using Xunit;

namespace GiftCard.Checkout.Application.Tests.Payments;

public sealed class EvaluatePaymentUseCaseTests
{
    private static Order CreateOrder()
    {
        var item = new OrderItem(
            Guid.NewGuid(),
            "Gift Card",
            2,
            25m,
            25m);

        return Order.Place(
            Guid.NewGuid(),
            new[] { item });
    }

    [Fact]
    public async Task Success_ShouldMarkOrderPaid()
    {
        var order = CreateOrder();

        var gateway = new FakeGateway(
            _ => PaymentGatewayResult.Approved("txn-123"));

        var useCase = new EvaluatePaymentUseCase(gateway);

        var result = await useCase.ExecuteAsync(
            order,
            order.CustomerId);

        Assert.Equal(OrderStatus.Paid, result.Order.Status);
        Assert.Equal(
            PaymentStatus.Succeeded,
            result.Payment.Status);

        Assert.Equal("txn-123", result.Payment.GatewayTransactionId);
        Assert.Equal(order.Id, result.Payment.OrderId);
        Assert.Equal(50m, result.Payment.AmountUsd);
        Assert.Equal(1, gateway.CallCount);
    }

    [Fact]
    public async Task Failure_ShouldMarkOrderPaymentFailed()
    {
        var order = CreateOrder();

        var gateway = new FakeGateway(
            _ => PaymentGatewayResult.Declined(
                "Payment declined."));

        var useCase = new EvaluatePaymentUseCase(gateway);

        var result = await useCase.ExecuteAsync(
            order,
            order.CustomerId);

        Assert.Equal(
            OrderStatus.PaymentFailed,
            result.Order.Status);

        Assert.Equal(
            PaymentStatus.Failed,
            result.Payment.Status);

        Assert.Equal(
            "Payment declined.",
            result.Payment.FailureReason);
    }

    [Fact]
    public async Task RetryAfterFailure_ShouldSucceed()
    {
        var order = CreateOrder();
        order.MarkPaymentFailed();

        var gateway = new FakeGateway(
            _ => PaymentGatewayResult.Approved("txn-retry"));

        var useCase = new EvaluatePaymentUseCase(gateway);

        var result = await useCase.ExecuteAsync(
            order,
            order.CustomerId);

        Assert.Equal(OrderStatus.Paid, result.Order.Status);

        Assert.Equal(
            PaymentStatus.Succeeded,
            result.Payment.Status);
    }

    [Fact]
    public async Task DifferentCustomer_ShouldBeRejected()
    {
        var order = CreateOrder();

        var gateway = new FakeGateway(
            _ => PaymentGatewayResult.Approved("txn-123"));

        var useCase = new EvaluatePaymentUseCase(gateway);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => useCase.ExecuteAsync(
                order,
                Guid.NewGuid()));

        Assert.Equal(0, gateway.CallCount);

        Assert.Equal(
            OrderStatus.PendingPayment,
            order.Status);
    }

    [Fact]
    public async Task PaidOrder_ShouldNotBeChargedAgain()
    {
        var order = CreateOrder();
        order.MarkPaid();

        var gateway = new FakeGateway(
            _ => PaymentGatewayResult.Approved("txn-123"));

        var useCase = new EvaluatePaymentUseCase(gateway);

        await Assert.ThrowsAsync<DomainException>(
            () => useCase.ExecuteAsync(
                order,
                order.CustomerId));

        Assert.Equal(0, gateway.CallCount);
    }

    [Fact]
    public async Task CancelledOrder_ShouldNotBeCharged()
    {
        var order = CreateOrder();
        order.Cancel();

        var gateway = new FakeGateway(
            _ => PaymentGatewayResult.Approved("txn-123"));

        var useCase = new EvaluatePaymentUseCase(gateway);

        await Assert.ThrowsAsync<DomainException>(
            () => useCase.ExecuteAsync(
                order,
                order.CustomerId));

        Assert.Equal(0, gateway.CallCount);
    }

    [Fact]
    public async Task GatewayException_ShouldNotChangeOrder()
    {
        var order = CreateOrder();

        var gateway = new FakeGateway(
            _ => throw new InvalidOperationException(
                "Gateway unavailable."));

        var useCase = new EvaluatePaymentUseCase(gateway);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => useCase.ExecuteAsync(
                order,
                order.CustomerId));

        Assert.Equal(
            OrderStatus.PendingPayment,
            order.Status);
    }

    private sealed class FakeGateway : IPaymentGateway
    {
        private readonly Func<
            PaymentGatewayRequest,
            PaymentGatewayResult> _handler;

        public int CallCount { get; private set; }

        public FakeGateway(
            Func<PaymentGatewayRequest, PaymentGatewayResult> handler)
        {
            _handler = handler;
        }

        public Task<PaymentGatewayResult> ChargeAsync(
            PaymentGatewayRequest request,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            CallCount++;

            return Task.FromResult(_handler(request));
        }
    }
}