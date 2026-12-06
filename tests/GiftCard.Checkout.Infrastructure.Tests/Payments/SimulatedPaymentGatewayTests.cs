using GiftCard.Checkout.Application.Payments.Models;
using GiftCard.Checkout.Infrastructure.Payments;
using Xunit;

namespace GiftCard.Checkout.Infrastructure.Tests.Payments;

public sealed class SimulatedPaymentGatewayTests
{
    [Fact]
    public async Task ValidRequest_ShouldBeApproved()
    {
        var gateway = new SimulatedPaymentGateway();

        var request = new PaymentGatewayRequest(
            Guid.NewGuid(),
            Guid.NewGuid(),
            50m);

        var result = await gateway.ChargeAsync(request);

        Assert.True(result.IsSuccessful);
        Assert.NotNull(result.TransactionId);
        Assert.Null(result.FailureReason);
    }

    [Fact]
    public async Task SamePaymentAttempt_ShouldReturnSameTransactionId()
    {
        var gateway = new SimulatedPaymentGateway();

        var request = new PaymentGatewayRequest(
            Guid.NewGuid(),
            Guid.NewGuid(),
            25m);

        var first = await gateway.ChargeAsync(request);
        var second = await gateway.ChargeAsync(request);

        Assert.Equal(
            first.TransactionId,
            second.TransactionId);
    }

    [Fact]
    public async Task InvalidAmount_ShouldBeRejected()
    {
        var gateway = new SimulatedPaymentGateway();

        var request = new PaymentGatewayRequest(
            Guid.NewGuid(),
            Guid.NewGuid(),
            -10m);

        await Assert.ThrowsAsync<ArgumentException>(
            () => gateway.ChargeAsync(request));
    }
}