using System.Collections.Concurrent;
using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using GiftCard.Api.Controllers;
using GiftCard.Checkout.Application.Payments.Abstractions;
using GiftCard.Checkout.Application.Payments.Exceptions;
using GiftCard.Checkout.Application.Payments.Models;
using GiftCard.Checkout.Domain.Ordering.Enums;
using GiftCard.Checkout.Domain.Payments.Enums;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.IdentityModel.Tokens;

namespace GiftCard.Api.Tests;

public sealed class PaymentsEndpointsTests
{
    private const string SigningKey =
        "GiftCardPaymentApiIntegrationTestSigningKey2026";

    [Fact]
    public async Task PostWithoutToken_ReturnsUnauthorized()
    {
        using var factory = new PaymentApiFactory();
        using var client = factory.CreateClient();

        using var response = await PostPayment(
            client,
            Guid.NewGuid(),
            null,
            Guid.NewGuid().ToString());

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            response.StatusCode);
    }

    [Fact]
    public async Task PostWithAdminRole_ReturnsForbidden()
    {
        using var factory = new PaymentApiFactory();
        using var client = factory.CreateClient();

        var token = CreateToken(
            Guid.NewGuid(),
            "Admin");

        using var response = await PostPayment(
            client,
            Guid.NewGuid(),
            token,
            Guid.NewGuid().ToString());

        Assert.Equal(
            HttpStatusCode.Forbidden,
            response.StatusCode);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("invalid-key")]
    public async Task PostWithInvalidKey_ReturnsBadRequest(
        string? key)
    {
        using var factory = new PaymentApiFactory();
        using var client = factory.CreateClient();

        var token = CreateToken(
            Guid.NewGuid(),
            "Customer");

        using var response = await PostPayment(
            client,
            Guid.NewGuid(),
            token,
            key);

        Assert.Equal(
            HttpStatusCode.BadRequest,
            response.StatusCode);
    }

    [Fact]
    public async Task PostForUnknownOrder_ReturnsNotFound()
    {
        using var factory = new PaymentApiFactory();
        using var client = factory.CreateClient();

        var token = CreateToken(
            Guid.NewGuid(),
            "Customer");

        using var response = await PostPayment(
            client,
            Guid.NewGuid(),
            token,
            Guid.NewGuid().ToString());

        Assert.Equal(
            HttpStatusCode.NotFound,
            response.StatusCode);
    }

    [Fact]
    public async Task RepeatedKey_ReturnsSamePayment()
    {
        using var factory = new PaymentApiFactory();
        using var client = factory.CreateClient();

        var customerId = Guid.NewGuid();
        var orderId = Guid.NewGuid();
        var key = Guid.NewGuid().ToString();

        factory.Store.SeedOrder(orderId, customerId);

        var token = CreateToken(customerId, "Customer");

        using var firstResponse = await PostPayment(
            client,
            orderId,
            token,
            key);

        using var secondResponse = await PostPayment(
            client,
            orderId,
            token,
            key);

        Assert.Equal(
            HttpStatusCode.OK,
            firstResponse.StatusCode);

        Assert.Equal(
            HttpStatusCode.OK,
            secondResponse.StatusCode);

        var first = await firstResponse.Content
            .ReadFromJsonAsync<PaymentResponse>();

        var second = await secondResponse.Content
            .ReadFromJsonAsync<PaymentResponse>();

        Assert.NotNull(first);
        Assert.NotNull(second);

        Assert.Equal(first.PaymentId, second.PaymentId);
        Assert.Equal("Succeeded", first.PaymentStatus);
        Assert.Equal("Paid", first.OrderStatus);
        Assert.Equal(1, factory.Gateway.CallCount);

        using var getRequest = new HttpRequestMessage(
            HttpMethod.Get,
            $"/api/orders/{orderId}/payments/{first.PaymentId}");

        getRequest.Headers.Authorization =
            new AuthenticationHeaderValue("Bearer", token);

        using var getResponse =
            await client.SendAsync(getRequest);

        Assert.Equal(
            HttpStatusCode.OK,
            getResponse.StatusCode);

        var saved = await getResponse.Content
            .ReadFromJsonAsync<PaymentResponse>();

        Assert.NotNull(saved);
        Assert.Equal(first.PaymentId, saved.PaymentId);
        Assert.Equal("Succeeded", saved.PaymentStatus);
    }

    [Fact]
    public async Task OtherCustomer_CannotAccessPayment()
    {
        using var factory = new PaymentApiFactory();
        using var client = factory.CreateClient();

        var ownerId = Guid.NewGuid();
        var otherCustomerId = Guid.NewGuid();
        var orderId = Guid.NewGuid();

        factory.Store.SeedOrder(orderId, ownerId);

        var ownerToken = CreateToken(ownerId, "Customer");

        using var createResponse = await PostPayment(
            client,
            orderId,
            ownerToken,
            Guid.NewGuid().ToString());

        Assert.Equal(
            HttpStatusCode.OK,
            createResponse.StatusCode);

        var payment = await createResponse.Content
            .ReadFromJsonAsync<PaymentResponse>();

        Assert.NotNull(payment);

        var otherToken = CreateToken(
            otherCustomerId,
            "Customer");

        using var getRequest = new HttpRequestMessage(
            HttpMethod.Get,
            $"/api/orders/{orderId}/payments/{payment.PaymentId}");

        getRequest.Headers.Authorization =
            new AuthenticationHeaderValue("Bearer", otherToken);

        using var getResponse =
            await client.SendAsync(getRequest);

        Assert.Equal(
            HttpStatusCode.NotFound,
            getResponse.StatusCode);

        using var postResponse = await PostPayment(
            client,
            orderId,
            otherToken,
            Guid.NewGuid().ToString());

        Assert.Equal(
            HttpStatusCode.NotFound,
            postResponse.StatusCode);
    }

    [Fact]
    public async Task UnknownGatewayResult_ReturnsServiceUnavailable()
    {
        using var factory = new PaymentApiFactory();
        using var client = factory.CreateClient();

        var customerId = Guid.NewGuid();
        var orderId = Guid.NewGuid();
        var key = Guid.NewGuid().ToString();

        factory.Store.SeedOrder(orderId, customerId);
        factory.Gateway.ThrowTimeout = true;

        var token = CreateToken(customerId, "Customer");

        using var firstResponse = await PostPayment(
            client,
            orderId,
            token,
            key);

        Assert.Equal(
            HttpStatusCode.ServiceUnavailable,
            firstResponse.StatusCode);

        using var repeatedResponse = await PostPayment(
            client,
            orderId,
            token,
            key);

        Assert.Equal(
            HttpStatusCode.Accepted,
            repeatedResponse.StatusCode);

        var pending = await repeatedResponse.Content
            .ReadFromJsonAsync<PaymentResponse>();

        Assert.NotNull(pending);
        Assert.Equal("Pending", pending.PaymentStatus);
        Assert.Equal(1, factory.Gateway.CallCount);
    }

    [Fact]
    public async Task DifferentKeyWhilePending_ReturnsConflict()
    {
        using var factory = new PaymentApiFactory();
        using var client = factory.CreateClient();

        var customerId = Guid.NewGuid();
        var orderId = Guid.NewGuid();

        factory.Store.SeedOrder(orderId, customerId);
        factory.Gateway.ThrowTimeout = true;

        var token = CreateToken(customerId, "Customer");

        using var firstResponse = await PostPayment(
            client,
            orderId,
            token,
            Guid.NewGuid().ToString());

        Assert.Equal(
            HttpStatusCode.ServiceUnavailable,
            firstResponse.StatusCode);

        using var secondResponse = await PostPayment(
            client,
            orderId,
            token,
            Guid.NewGuid().ToString());

        Assert.Equal(
            HttpStatusCode.Conflict,
            secondResponse.StatusCode);

        Assert.Equal(1, factory.Gateway.CallCount);
    }

    [Fact]
    public async Task ReconcilePendingPayment_ShouldCompleteWithoutAnotherCharge()
    {
        using var factory = new PaymentApiFactory();
        using var client = factory.CreateClient();

        var customerId = Guid.NewGuid();
        var orderId = Guid.NewGuid();
        var key = Guid.NewGuid().ToString();

        factory.Store.SeedOrder(orderId, customerId);
        factory.Gateway.ThrowTimeout = true;

        var token = CreateToken(customerId, "Customer");

        using var firstResponse = await PostPayment(
            client,
            orderId,
            token,
            key);

        Assert.Equal(
            HttpStatusCode.ServiceUnavailable,
            firstResponse.StatusCode);

        using var repeatedResponse = await PostPayment(
            client,
            orderId,
            token,
            key);

        Assert.Equal(
            HttpStatusCode.Accepted,
            repeatedResponse.StatusCode);

        var pending = await repeatedResponse.Content
            .ReadFromJsonAsync<PaymentResponse>();

        Assert.NotNull(pending);
        Assert.Equal("Pending", pending.PaymentStatus);

        var paymentId = pending.PaymentId;

        using var pendingResponse = await PostReconcile(
            client,
            orderId,
            paymentId,
            token);

        Assert.Equal(
            HttpStatusCode.Accepted,
            pendingResponse.StatusCode);

        var stillPending = await pendingResponse.Content
            .ReadFromJsonAsync<PaymentResponse>();

        Assert.NotNull(stillPending);
        Assert.Equal("Pending", stillPending.PaymentStatus);

        factory.Gateway.SetResult(
            paymentId,
            PaymentGatewayResult.Approved("tx-recovered"));

        using var completeResponse = await PostReconcile(
            client,
            orderId,
            paymentId,
            token);

        Assert.Equal(
            HttpStatusCode.OK,
            completeResponse.StatusCode);

        var completed = await completeResponse.Content
            .ReadFromJsonAsync<PaymentResponse>();

        Assert.NotNull(completed);
        Assert.Equal(paymentId, completed.PaymentId);
        Assert.Equal("Succeeded", completed.PaymentStatus);
        Assert.Equal("Paid", completed.OrderStatus);
        Assert.Equal(
            "tx-recovered",
            completed.GatewayTransactionId);

        Assert.Equal(1, factory.Gateway.CallCount);
        Assert.Equal(2, factory.Gateway.LookupCount);

        using var getRequest = new HttpRequestMessage(
            HttpMethod.Get,
            $"/api/orders/{orderId}/payments/{paymentId}");

        getRequest.Headers.Authorization =
            new AuthenticationHeaderValue("Bearer", token);

        using var getResponse = await client.SendAsync(getRequest);

        Assert.Equal(
            HttpStatusCode.OK,
            getResponse.StatusCode);

        var saved = await getResponse.Content
            .ReadFromJsonAsync<PaymentResponse>();

        Assert.NotNull(saved);
        Assert.Equal("Succeeded", saved.PaymentStatus);
        Assert.Equal("Paid", saved.OrderStatus);
    }

    [Fact]
    public async Task ReconcileDeclinedPayment_ShouldMarkOrderFailed()
    {
        using var factory = new PaymentApiFactory();
        using var client = factory.CreateClient();

        var customerId = Guid.NewGuid();
        var orderId = Guid.NewGuid();
        var key = Guid.NewGuid().ToString();

        factory.Store.SeedOrder(orderId, customerId);
        factory.Gateway.ThrowTimeout = true;

        var token = CreateToken(customerId, "Customer");

        using var firstResponse = await PostPayment(
            client,
            orderId,
            token,
            key);

        Assert.Equal(
            HttpStatusCode.ServiceUnavailable,
            firstResponse.StatusCode);

        using var repeatedResponse = await PostPayment(
            client,
            orderId,
            token,
            key);

        Assert.Equal(
            HttpStatusCode.Accepted,
            repeatedResponse.StatusCode);

        var pending = await repeatedResponse.Content
            .ReadFromJsonAsync<PaymentResponse>();

        Assert.NotNull(pending);

        factory.Gateway.SetResult(
            pending.PaymentId,
            PaymentGatewayResult.Declined("Insufficient funds"));

        using var reconcileResponse = await PostReconcile(
            client,
            orderId,
            pending.PaymentId,
            token);

        Assert.Equal(
            HttpStatusCode.OK,
            reconcileResponse.StatusCode);

        var completed = await reconcileResponse.Content
            .ReadFromJsonAsync<PaymentResponse>();

        Assert.NotNull(completed);
        Assert.Equal("Failed", completed.PaymentStatus);
        Assert.Equal("PaymentFailed", completed.OrderStatus);
        Assert.Equal("Insufficient funds", completed.FailureReason);
        Assert.Null(completed.GatewayTransactionId);

        Assert.Equal(1, factory.Gateway.CallCount);
    }

    [Fact]
    public async Task ReconcileAlreadyCompletedPayment_ReturnsExistingResult()
    {
        using var factory = new PaymentApiFactory();
        using var client = factory.CreateClient();

        var customerId = Guid.NewGuid();
        var orderId = Guid.NewGuid();

        factory.Store.SeedOrder(orderId, customerId);

        var token = CreateToken(customerId, "Customer");

        using var createResponse = await PostPayment(
            client,
            orderId,
            token,
            Guid.NewGuid().ToString());

        Assert.Equal(
            HttpStatusCode.OK,
            createResponse.StatusCode);

        var original = await createResponse.Content
            .ReadFromJsonAsync<PaymentResponse>();

        Assert.NotNull(original);
        Assert.Equal("Succeeded", original.PaymentStatus);

        using var reconcileResponse = await PostReconcile(
            client,
            orderId,
            original.PaymentId,
            token);

        Assert.Equal(
            HttpStatusCode.OK,
            reconcileResponse.StatusCode);

        var reconciled = await reconcileResponse.Content
            .ReadFromJsonAsync<PaymentResponse>();

        Assert.NotNull(reconciled);
        Assert.Equal(original.PaymentId, reconciled.PaymentId);
        Assert.Equal("Succeeded", reconciled.PaymentStatus);
        Assert.Equal("Paid", reconciled.OrderStatus);
        Assert.Equal(
            original.GatewayTransactionId,
            reconciled.GatewayTransactionId);

        Assert.Equal(1, factory.Gateway.CallCount);
        Assert.Equal(0, factory.Gateway.LookupCount);
    }

    [Fact]
    public async Task OtherCustomer_CannotReconcilePayment()
    {
        using var factory = new PaymentApiFactory();
        using var client = factory.CreateClient();

        var ownerId = Guid.NewGuid();
        var otherCustomerId = Guid.NewGuid();
        var orderId = Guid.NewGuid();
        var key = Guid.NewGuid().ToString();

        factory.Store.SeedOrder(orderId, ownerId);
        factory.Gateway.ThrowTimeout = true;

        var ownerToken = CreateToken(ownerId, "Customer");

        using var firstResponse = await PostPayment(
            client,
            orderId,
            ownerToken,
            key);

        Assert.Equal(
            HttpStatusCode.ServiceUnavailable,
            firstResponse.StatusCode);

        using var repeatedResponse = await PostPayment(
            client,
            orderId,
            ownerToken,
            key);

        Assert.Equal(
            HttpStatusCode.Accepted,
            repeatedResponse.StatusCode);

        var pending = await repeatedResponse.Content
            .ReadFromJsonAsync<PaymentResponse>();

        Assert.NotNull(pending);

        factory.Gateway.SetResult(
            pending.PaymentId,
            PaymentGatewayResult.Approved("tx-owner"));

        var otherToken = CreateToken(
            otherCustomerId,
            "Customer");

        using var unauthorizedResponse = await PostReconcile(
            client,
            orderId,
            pending.PaymentId,
            otherToken);

        Assert.Equal(
            HttpStatusCode.NotFound,
            unauthorizedResponse.StatusCode);

        Assert.Equal(0, factory.Gateway.LookupCount);

        using var ownerResponse = await PostReconcile(
            client,
            orderId,
            pending.PaymentId,
            ownerToken);

        Assert.Equal(
            HttpStatusCode.OK,
            ownerResponse.StatusCode);

        var completed = await ownerResponse.Content
            .ReadFromJsonAsync<PaymentResponse>();

        Assert.NotNull(completed);
        Assert.Equal("Succeeded", completed.PaymentStatus);
        Assert.Equal(1, factory.Gateway.CallCount);
    }

    [Fact]
    public async Task ReconcileWithoutToken_ReturnsUnauthorized()
    {
        using var factory = new PaymentApiFactory();
        using var client = factory.CreateClient();

        using var response = await PostReconcile(
            client,
            Guid.NewGuid(),
            Guid.NewGuid(),
            null);

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            response.StatusCode);
    }

    [Fact]
    public async Task ReconcileUnknownPayment_ReturnsNotFound()
    {
        using var factory = new PaymentApiFactory();
        using var client = factory.CreateClient();

        var customerId = Guid.NewGuid();
        var orderId = Guid.NewGuid();

        factory.Store.SeedOrder(orderId, customerId);

        var token = CreateToken(customerId, "Customer");

        using var response = await PostReconcile(
            client,
            orderId,
            Guid.NewGuid(),
            token);

        Assert.Equal(
            HttpStatusCode.NotFound,
            response.StatusCode);

        Assert.Equal(0, factory.Gateway.LookupCount);
    }

    [Fact]
    public async Task ReconcileGatewayTimeout_ReturnsServiceUnavailable()
    {
        using var factory = new PaymentApiFactory();
        using var client = factory.CreateClient();

        var customerId = Guid.NewGuid();
        var orderId = Guid.NewGuid();
        var key = Guid.NewGuid().ToString();

        factory.Store.SeedOrder(orderId, customerId);
        factory.Gateway.ThrowTimeout = true;

        var token = CreateToken(customerId, "Customer");

        using var firstResponse = await PostPayment(
            client,
            orderId,
            token,
            key);

        Assert.Equal(
            HttpStatusCode.ServiceUnavailable,
            firstResponse.StatusCode);

        using var repeatedResponse = await PostPayment(
            client,
            orderId,
            token,
            key);

        Assert.Equal(
            HttpStatusCode.Accepted,
            repeatedResponse.StatusCode);

        var pending = await repeatedResponse.Content
            .ReadFromJsonAsync<PaymentResponse>();

        Assert.NotNull(pending);

        factory.Gateway.ThrowLookupTimeout = true;

        using var reconcileResponse = await PostReconcile(
            client,
            orderId,
            pending.PaymentId,
            token);

        Assert.Equal(
            HttpStatusCode.ServiceUnavailable,
            reconcileResponse.StatusCode);

        Assert.Equal(1, factory.Gateway.CallCount);
        Assert.Equal(1, factory.Gateway.LookupCount);

        var saved = await factory.Store.GetAsync(
            orderId,
            customerId,
            pending.PaymentId);

        Assert.NotNull(saved);
        Assert.Equal(PaymentStatus.Pending, saved.PaymentStatus);
    }

    private static async Task<HttpResponseMessage> PostPayment(
        HttpClient client,
        Guid orderId,
        string? token,
        string? key)
    {
        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            $"/api/orders/{orderId}/payments");

        if (token is not null)
        {
            request.Headers.Authorization =
                new AuthenticationHeaderValue("Bearer", token);
        }

        if (key is not null)
        {
            request.Headers.TryAddWithoutValidation(
                "Idempotency-Key",
                key);
        }

        return await client.SendAsync(request);
    }

    private static async Task<HttpResponseMessage> PostReconcile(
        HttpClient client,
        Guid orderId,
        Guid paymentId,
        string? token)
    {
        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            $"/api/orders/{orderId}/payments/{paymentId}/reconcile");

        if (token is not null)
        {
            request.Headers.Authorization =
                new AuthenticationHeaderValue("Bearer", token);
        }

        return await client.SendAsync(request);
    }

    private static string CreateToken(
        Guid customerId,
        string role)
    {
        var signingKey = new SymmetricSecurityKey(
            Encoding.UTF8.GetBytes(SigningKey));

        var credentials = new SigningCredentials(
            signingKey,
            SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: "GiftCardSystem",
            audience: "GiftCardApi",
            claims: new[]
            {
                new Claim(
                    JwtRegisteredClaimNames.Sub,
                    customerId.ToString()),
                new Claim("role", role)
            },
            notBefore: DateTime.UtcNow.AddMinutes(-1),
            expires: DateTime.UtcNow.AddMinutes(20),
            signingCredentials: credentials);

        return new JwtSecurityTokenHandler()
            .WriteToken(token);
    }

    private sealed class PaymentApiFactory
        : WebApplicationFactory<Program>
    {
        public FakePaymentStore Store { get; } = new();

        public FakeGateway Gateway { get; } = new();

        protected override void ConfigureWebHost(
            IWebHostBuilder builder)
        {
            builder.UseEnvironment("Testing");

            builder.ConfigureAppConfiguration(
                (_, configuration) =>
                {
                    configuration.AddInMemoryCollection(
                        new Dictionary<string, string?>
                        {
                            ["Jwt:SigningKey"] = SigningKey,
                            ["Jwt:Issuer"] = "GiftCardSystem",
                            ["Jwt:Audience"] = "GiftCardApi"
                        });
                });

            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IPaymentAttemptStore>();
                services.RemoveAll<IPaymentGateway>();
                services.RemoveAll<IPaymentGatewayResultReader>();

                services.AddSingleton<IPaymentAttemptStore>(Store);
                services.AddSingleton<IPaymentGateway>(Gateway);
                services.AddSingleton<IPaymentGatewayResultReader>(Gateway);
            });
        }
    }

    private sealed class FakeGateway :
        IPaymentGateway,
        IPaymentGatewayResultReader
    {
        private readonly ConcurrentDictionary<
            Guid,
            PaymentGatewayResult> _results = new();

        private int _callCount;
        private int _lookupCount;

        public bool ThrowTimeout { get; set; }

        public bool ThrowLookupTimeout { get; set; }

        public int CallCount =>
            Volatile.Read(ref _callCount);

        public int LookupCount =>
            Volatile.Read(ref _lookupCount);

        public Task<PaymentGatewayResult> ChargeAsync(
            PaymentGatewayRequest request,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            Interlocked.Increment(ref _callCount);

            if (ThrowTimeout)
            {
                throw new TimeoutException(
                    "Gateway timed out.");
            }

            var result = _results.GetOrAdd(
                request.PaymentId,
                id => PaymentGatewayResult.Approved(
                    $"tx-{id:N}"));

            return Task.FromResult(result);
        }

        public Task<PaymentGatewayResult?> GetResultAsync(
            Guid paymentId,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            Interlocked.Increment(ref _lookupCount);

            if (ThrowLookupTimeout)
            {
                throw new TimeoutException(
                    "Gateway lookup timed out.");
            }

            _results.TryGetValue(paymentId, out var result);

            return Task.FromResult(result);
        }

        public void SetResult(
            Guid paymentId,
            PaymentGatewayResult result)
        {
            _results[paymentId] = result;
        }
    }

    private sealed record TestOrder(
        Guid CustomerId,
        decimal AmountUsd,
        OrderStatus Status);

    private sealed class FakePaymentStore : IPaymentAttemptStore
    {
        private readonly object _sync = new();

        private readonly Dictionary<Guid, TestOrder> _orders = new();

        private readonly Dictionary<
            (Guid OrderId, Guid Key),
            PaymentAttemptSnapshot> _attempts = new();

        private readonly Dictionary<
            Guid,
            (Guid OrderId, Guid Key)> _paymentIndex = new();

        public void SeedOrder(
            Guid orderId,
            Guid customerId)
        {
            lock (_sync)
            {
                _orders[orderId] = new TestOrder(
                    customerId,
                    25m,
                    OrderStatus.PendingPayment);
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
                if (!_orders.TryGetValue(
                        orderId,
                        out var order) ||
                    order.CustomerId != customerId)
                {
                    throw new KeyNotFoundException(
                        "Order not found.");
                }

                var key = (orderId, idempotencyKey);

                if (_attempts.TryGetValue(
                    key,
                    out var existing))
                {
                    return Task.FromResult(
                        existing with
                        {
                            OrderStatus = order.Status,
                            IsNewAttempt = false
                        });
                }

                if (order.Status != OrderStatus.PendingPayment &&
                    order.Status != OrderStatus.PaymentFailed)
                {
                    throw new InvalidOperationException(
                        "Order is not eligible for payment.");
                }

                if (_attempts.Values.Any(x =>
                    x.OrderId == orderId &&
                    x.PaymentStatus == PaymentStatus.Pending))
                {
                    throw new PaymentAttemptConflictException(
                        "Another payment attempt is still pending.");
                }

                var payment = new PaymentAttemptSnapshot(
                    Guid.NewGuid(),
                    orderId,
                    order.AmountUsd,
                    PaymentStatus.Pending,
                    order.Status,
                    null,
                    null,
                    true);

                _attempts[key] = payment;
                _paymentIndex[payment.PaymentId] = key;

                return Task.FromResult(payment);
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
                if (!_paymentIndex.TryGetValue(
                        paymentId,
                        out var key) ||
                    key.OrderId != orderId)
                {
                    throw new KeyNotFoundException(
                        "Payment not found.");
                }

                var payment = _attempts[key];
                var order = _orders[orderId];

                if (payment.PaymentStatus != PaymentStatus.Pending)
                {
                    return Task.FromResult(
                        payment with
                        {
                            IsNewAttempt = false
                        });
                }

                var paymentStatus = gatewayResult.IsSuccessful
                    ? PaymentStatus.Succeeded
                    : PaymentStatus.Failed;

                var orderStatus = gatewayResult.IsSuccessful
                    ? OrderStatus.Paid
                    : OrderStatus.PaymentFailed;

                var updated = payment with
                {
                    PaymentStatus = paymentStatus,
                    OrderStatus = orderStatus,
                    GatewayTransactionId =
                        gatewayResult.TransactionId,
                    FailureReason =
                        gatewayResult.FailureReason,
                    IsNewAttempt = false
                };

                _attempts[key] = updated;

                _orders[orderId] = order with
                {
                    Status = orderStatus
                };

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
                if (!_orders.TryGetValue(
                        orderId,
                        out var order) ||
                    order.CustomerId != customerId)
                {
                    return Task.FromResult<PaymentAttemptSnapshot?>(
                        null);
                }

                if (!_paymentIndex.TryGetValue(
                        paymentId,
                        out var key) ||
                    key.OrderId != orderId)
                {
                    return Task.FromResult<PaymentAttemptSnapshot?>(
                        null);
                }

                var payment = _attempts[key];

                return Task.FromResult<PaymentAttemptSnapshot?>(
                    payment with
                    {
                        OrderStatus = order.Status,
                        IsNewAttempt = false
                    });
            }
        }
    }
}