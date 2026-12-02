using GiftCard.Checkout.Domain.Exceptions;
using GiftCard.Checkout.Domain.Payments.Aggregates;
using GiftCard.Checkout.Domain.Payments.Enums;
using Xunit;

namespace GiftCard.Checkout.Domain.Tests.Payments;

public class PaymentTests
{
    private static Payment CreatePayment()
    {
        return Payment.Start(Guid.NewGuid(), 50m);
    }

    [Fact]
    public void Start_ShouldCreatePendingPayment()
    {
        var orderId = Guid.NewGuid();

        var payment = Payment.Start(orderId, 50m);

        Assert.NotEqual(Guid.Empty, payment.Id);
        Assert.Equal(orderId, payment.OrderId);
        Assert.Equal(50m, payment.AmountUsd);
        Assert.Equal(PaymentStatus.Pending, payment.Status);
    }

    [Fact]
    public void Start_ShouldRejectInvalidOrderId()
    {
        Assert.Throws<DomainException>(() =>
            Payment.Start(Guid.Empty, 50m));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-10)]
    public void Start_ShouldRejectNonPositiveAmount(
        int amount)
    {
        Assert.Throws<DomainException>(() =>
            Payment.Start(Guid.NewGuid(), amount));
    }

    [Fact]
    public void Start_ShouldRejectInvalidPrecision()
    {
        Assert.Throws<DomainException>(() =>
            Payment.Start(Guid.NewGuid(), 10.123m));
    }

    [Fact]
    public void Succeed_ShouldUpdateStatus()
    {
        var payment = CreatePayment();

        payment.Succeed("txn-123");

        Assert.Equal(
            PaymentStatus.Succeeded,
            payment.Status);

        Assert.Equal(
            "txn-123",
            payment.GatewayTransactionId);
    }

    [Fact]
    public void Succeed_ShouldBeIdempotent()
    {
        var payment = CreatePayment();

        payment.Succeed("txn-123");
        payment.Succeed("txn-123");

        Assert.Equal(
            PaymentStatus.Succeeded,
            payment.Status);
    }

    [Fact]
    public void Succeed_ShouldRejectDifferentTransaction()
    {
        var payment = CreatePayment();

        payment.Succeed("txn-123");

        Assert.Throws<DomainException>(() =>
            payment.Succeed("txn-456"));
    }

    [Fact]
    public void Succeed_ShouldRejectEmptyTransactionId()
    {
        var payment = CreatePayment();

        Assert.Throws<DomainException>(() =>
            payment.Succeed(" "));

        Assert.Equal(
            PaymentStatus.Pending,
            payment.Status);
    }

    [Fact]
    public void Fail_ShouldUpdateStatus()
    {
        var payment = CreatePayment();

        payment.Fail("Insufficient funds");

        Assert.Equal(
            PaymentStatus.Failed,
            payment.Status);

        Assert.Equal(
            "Insufficient funds",
            payment.FailureReason);
    }

    [Fact]
    public void Fail_ShouldBeIdempotent()
    {
        var payment = CreatePayment();

        payment.Fail("Declined");
        payment.Fail("Declined");

        Assert.Equal(
            PaymentStatus.Failed,
            payment.Status);
    }

    [Fact]
    public void FailedPayment_CannotSucceed()
    {
        var payment = CreatePayment();

        payment.Fail("Declined");

        Assert.Throws<DomainException>(() =>
            payment.Succeed("txn-123"));
    }

    [Fact]
    public void SuccessfulPayment_CannotFail()
    {
        var payment = CreatePayment();

        payment.Succeed("txn-123");

        Assert.Throws<DomainException>(() =>
            payment.Fail("Declined"));
    }

    [Fact]
    public void Retry_ShouldCreateNewPaymentAttempt()
    {
        var orderId = Guid.NewGuid();

        var first = Payment.Start(orderId, 50m);
        first.Fail("Declined");

        var second = Payment.Start(orderId, 50m);

        Assert.NotEqual(first.Id, second.Id);
        Assert.Equal(first.OrderId, second.OrderId);
        Assert.Equal(
            PaymentStatus.Failed,
            first.Status);
        Assert.Equal(
            PaymentStatus.Pending,
            second.Status);
    }
}