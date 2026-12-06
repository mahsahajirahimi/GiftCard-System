using GiftCard.Checkout.Application.Payments.Abstractions;
using GiftCard.Checkout.Application.Payments.Models;
using GiftCard.Checkout.Application.Payments.UseCases;
using GiftCard.Checkout.Domain.Ordering.Enums;
using GiftCard.Checkout.Domain.Payments.Enums;
using Xunit;

namespace GiftCard.Checkout.Application.Tests.Payments;

public sealed class ProcessIdempotentPaymentUseCaseTests
{
    [Fact]
    public async Task FirstRequest_ChargesOnceAndCompletesPayment()
    {
        var store = new FakePaymentAttemptStore();

        var gateway = new RecordingPaymentGateway(
            _ => Task.FromResult(
                PaymentGatewayResult.Approved("tx-123")));

        var useCase = new ProcessIdempotentPaymentUseCase(
            store,
            gateway);

        var result = await useCase.ExecuteAsync(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid());

        Assert.Equal(PaymentStatus.Succeeded, result.PaymentStatus);
        Assert.Equal(OrderStatus.Paid, result.OrderStatus);
        Assert.Equal("tx-123", result.GatewayTransactionId);
        Assert.Equal(1, gateway.CallCount);
        Assert.Single(store.Attempts);
    }

    [Fact]
    public async Task RepeatedKey_DoesNotChargeAgain()
    {
        var store = new FakePaymentAttemptStore();

        var gateway = new RecordingPaymentGateway(
            _ => Task.FromResult(
                PaymentGatewayResult.Approved("tx-456")));

        var useCase = new ProcessIdempotentPaymentUseCase(
            store,
            gateway);

        var orderId = Guid.NewGuid();
        var customerId = Guid.NewGuid();
        var key = Guid.NewGuid();

        var first = await useCase.ExecuteAsync(
            orderId,
            customerId,
            key);

        var second = await useCase.ExecuteAsync(
            orderId,
            customerId,
            key);

        Assert.Equal(first.PaymentId, second.PaymentId);
        Assert.Equal(PaymentStatus.Succeeded, second.PaymentStatus);
        Assert.False(second.IsNewAttempt);
        Assert.Equal(1, gateway.CallCount);
        Assert.Single(store.Attempts);
    }

    [Fact]
    public async Task GatewayException_KeepsPaymentPending()
    {
        var store = new FakePaymentAttemptStore();

        var gateway = new RecordingPaymentGateway(
            _ => Task.FromException<PaymentGatewayResult>(
                new TimeoutException("Gateway timed out.")));

        var useCase = new ProcessIdempotentPaymentUseCase(
            store,
            gateway);

        var orderId = Guid.NewGuid();
        var customerId = Guid.NewGuid();
        var key = Guid.NewGuid();

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => useCase.ExecuteAsync(
                orderId,
                customerId,
                key));

        var attempt = Assert.Single(store.Attempts);

        Assert.Equal(PaymentStatus.Pending, attempt.PaymentStatus);
        Assert.Equal(OrderStatus.PendingPayment, attempt.OrderStatus);

        var repeated = await useCase.ExecuteAsync(
            orderId,
            customerId,
            key);

        Assert.Equal(attempt.PaymentId, repeated.PaymentId);
        Assert.Equal(PaymentStatus.Pending, repeated.PaymentStatus);
        Assert.Equal(1, gateway.CallCount);
    }

    [Fact]
    public async Task ConcurrentRequestsWithSameKey_ChargeOnlyOnce()
    {
        var store = new FakePaymentAttemptStore();

        var started = new TaskCompletionSource<bool>(
            TaskCreationOptions.RunContinuationsAsynchronously);

        var release = new TaskCompletionSource<bool>(
            TaskCreationOptions.RunContinuationsAsynchronously);

        var gateway = new RecordingPaymentGateway(
            async _ =>
            {
                started.TrySetResult(true);

                await release.Task;

                return PaymentGatewayResult.Approved("tx-789");
            });

        var useCase = new ProcessIdempotentPaymentUseCase(
            store,
            gateway);

        var orderId = Guid.NewGuid();
        var customerId = Guid.NewGuid();
        var key = Guid.NewGuid();

        var firstTask = useCase.ExecuteAsync(
            orderId,
            customerId,
            key);

        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));

        try
        {
            var second = await useCase.ExecuteAsync(
                orderId,
                customerId,
                key);

            Assert.Equal(PaymentStatus.Pending, second.PaymentStatus);
            Assert.False(second.IsNewAttempt);
            Assert.Equal(1, gateway.CallCount);
            Assert.Single(store.Attempts);
        }
        finally
        {
            release.TrySetResult(true);
        }

        var first = await firstTask.WaitAsync(
            TimeSpan.FromSeconds(5));

        Assert.Equal(PaymentStatus.Succeeded, first.PaymentStatus);
        Assert.Equal(1, gateway.CallCount);
    }

    private sealed class RecordingPaymentGateway : IPaymentGateway
    {
        private readonly Func<
            PaymentGatewayRequest,
            Task<PaymentGatewayResult>> _handler;

        private int _callCount;

        public int CallCount => Volatile.Read(ref _callCount);

        public RecordingPaymentGateway(
            Func<PaymentGatewayRequest,
                Task<PaymentGatewayResult>> handler)
        {
            _handler = handler;
        }

        public Task<PaymentGatewayResult> ChargeAsync(
            PaymentGatewayRequest request,
            CancellationToken cancellationToken = default)
        {
            Interlocked.Increment(ref _callCount);

            return _handler(request);
        }
    }

    private sealed class FakePaymentAttemptStore : IPaymentAttemptStore
    {
        private readonly object _sync = new();

        private readonly Dictionary<
            (Guid OrderId, Guid CustomerId, Guid Key),
            PaymentAttemptSnapshot> _attempts = new();

        public PaymentAttemptSnapshot[] Attempts
        {
            get
            {
                lock (_sync)
                {
                    return _attempts.Values.ToArray();
                }
            }
        }

        public Task<PaymentAttemptSnapshot> ReserveAsync(
            Guid orderId,
            Guid customerId,
            Guid idempotencyKey,
            CancellationToken cancellationToken = default)
        {
            lock (_sync)
            {
                var key = (orderId, customerId, idempotencyKey);

                if (_attempts.TryGetValue(key, out var existing))
                {
                    return Task.FromResult(
                        existing with { IsNewAttempt = false });
                }

                if (_attempts.Values.Any(x =>
                    x.OrderId == orderId &&
                    x.PaymentStatus == PaymentStatus.Pending))
                {
                    throw new InvalidOperationException(
                        "Another payment attempt is still pending.");
                }

                var attempt = new PaymentAttemptSnapshot(
                    Guid.NewGuid(),
                    orderId,
                    25m,
                    PaymentStatus.Pending,
                    OrderStatus.PendingPayment,
                    null,
                    null,
                    true);

                _attempts.Add(key, attempt);

                return Task.FromResult(attempt);
            }
        }

        public Task<PaymentAttemptSnapshot> CompleteAsync(
            Guid orderId,
            Guid paymentId,
            PaymentGatewayResult gatewayResult,
            CancellationToken cancellationToken = default)
        {
            lock (_sync)
            {
                var entry = _attempts.Single(x =>
                    x.Value.OrderId == orderId &&
                    x.Value.PaymentId == paymentId);

                var updated = entry.Value with
                {
                    PaymentStatus = gatewayResult.IsSuccessful
                        ? PaymentStatus.Succeeded
                        : PaymentStatus.Failed,

                    OrderStatus = gatewayResult.IsSuccessful
                        ? OrderStatus.Paid
                        : OrderStatus.PaymentFailed,

                    GatewayTransactionId = gatewayResult.TransactionId,
                    FailureReason = gatewayResult.FailureReason,
                    IsNewAttempt = false
                };

                _attempts[entry.Key] = updated;

                return Task.FromResult(updated);
            }
        }

        public Task<PaymentAttemptSnapshot?> GetAsync(
            Guid orderId,
            Guid customerId,
            Guid paymentId,
            CancellationToken cancellationToken = default)
        {
            lock (_sync)
            {
                var attempt = _attempts
                    .Where(x =>
                        x.Key.OrderId == orderId &&
                        x.Key.CustomerId == customerId)
                    .Select(x => x.Value)
                    .FirstOrDefault(x => x.PaymentId == paymentId);

                return Task.FromResult<PaymentAttemptSnapshot?>(
                    attempt is null
                        ? null
                        : attempt with { IsNewAttempt = false });
            }
        }
    }
}