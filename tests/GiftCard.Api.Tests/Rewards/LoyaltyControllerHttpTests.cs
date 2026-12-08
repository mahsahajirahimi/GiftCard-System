using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Encodings.Web;
using GiftCard.Rewards.Application.Loyalty.Abstractions;
using GiftCard.Rewards.Application.Loyalty.Models;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Xunit;

namespace GiftCard.Api.Tests.Rewards;

public sealed class LoyaltyControllerHttpTests
{
    [Fact]
    public async Task Customer_ShouldReadOwnBalance()
    {
        var customerId = Guid.NewGuid();
        var service = new FakeLoyaltyReadService();

        using var factory = CreateFactory(service);
        using var client = factory.CreateClient();

        Authenticate(client, customerId, "Customer");

        var response = await client.GetAsync(
            "/api/loyalty/balance");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var balance = await response.Content
            .ReadFromJsonAsync<LoyaltyBalance>();

        Assert.NotNull(balance);
        Assert.Equal(120, balance.AvailablePoints);
        Assert.Equal(30, balance.ReservedPoints);
        Assert.Equal(200, balance.LifetimeEarnedPoints);
        Assert.Equal(50, balance.LifetimeRedeemedPoints);

        Assert.Equal(
            customerId,
            service.LastBalanceCustomerId);
    }

    [Fact]
    public async Task Customer_ShouldReadOwnHistoryWithPagination()
    {
        var customerId = Guid.NewGuid();
        var service = new FakeLoyaltyReadService();

        using var factory = CreateFactory(service);
        using var client = factory.CreateClient();

        Authenticate(client, customerId, "Customer");

        var response = await client.GetAsync(
            "/api/loyalty/history?page=2&pageSize=5");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var history = await response.Content
            .ReadFromJsonAsync<LoyaltyHistoryPage>();

        Assert.NotNull(history);
        Assert.Equal(2, history.Page);
        Assert.Equal(5, history.PageSize);
        Assert.Equal(0, history.TotalCount);
        Assert.Empty(history.Items);

        Assert.Equal(
            customerId,
            service.LastHistoryCustomerId);
    }

    [Fact]
    public async Task UnauthenticatedRequest_ShouldReturnUnauthorized()
    {
        var service = new FakeLoyaltyReadService();

        using var factory = CreateFactory(service);
        using var client = factory.CreateClient();

        var balance = await client.GetAsync(
            "/api/loyalty/balance");

        var history = await client.GetAsync(
            "/api/loyalty/history");

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            balance.StatusCode);

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            history.StatusCode);

        Assert.Null(service.LastBalanceCustomerId);
        Assert.Null(service.LastHistoryCustomerId);
    }

    [Fact]
    public async Task Admin_ShouldBeForbidden()
    {
        var service = new FakeLoyaltyReadService();

        using var factory = CreateFactory(service);
        using var client = factory.CreateClient();

        Authenticate(client, Guid.NewGuid(), "Admin");

        var response = await client.GetAsync(
            "/api/loyalty/balance");

        Assert.Equal(
            HttpStatusCode.Forbidden,
            response.StatusCode);

        Assert.Null(service.LastBalanceCustomerId);
    }

    [Fact]
    public async Task InvalidPagination_ShouldReturnBadRequest()
    {
        var service = new FakeLoyaltyReadService();

        using var factory = CreateFactory(service);
        using var client = factory.CreateClient();

        Authenticate(client, Guid.NewGuid(), "Customer");

        var response = await client.GetAsync(
            "/api/loyalty/history?page=0&pageSize=101");

        Assert.Equal(
            HttpStatusCode.BadRequest,
            response.StatusCode);

        Assert.Null(service.LastHistoryCustomerId);
    }

    [Fact]
    public async Task InvalidCustomerId_ShouldReturnUnauthorized()
    {
        var service = new FakeLoyaltyReadService();

        using var factory = CreateFactory(service);
        using var client = factory.CreateClient();

        client.DefaultRequestHeaders.Add(
            "X-Test-Customer-Id",
            "invalid-guid");

        client.DefaultRequestHeaders.Add(
            "X-Test-Role",
            "Customer");

        var response = await client.GetAsync(
            "/api/loyalty/balance");

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            response.StatusCode);

        Assert.Null(service.LastBalanceCustomerId);
    }

    private static WebApplicationFactory<Program> CreateFactory(
        FakeLoyaltyReadService readService)
    {
        return new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
            {
                builder.UseEnvironment("Testing");

                builder.ConfigureTestServices(services =>
                {
                    services.RemoveAll<ILoyaltyReadService>();

                    services.AddSingleton<ILoyaltyReadService>(
                        readService);

                    services
                        .AddAuthentication(options =>
                        {
                            options.DefaultAuthenticateScheme =
                                "LoyaltyTest";

                            options.DefaultChallengeScheme =
                                "LoyaltyTest";

                            options.DefaultForbidScheme =
                                "LoyaltyTest";
                        })
                        .AddScheme<
                            AuthenticationSchemeOptions,
                            LoyaltyTestAuthenticationHandler>(
                            "LoyaltyTest",
                            _ => { });
                });
            });
    }

    private static void Authenticate(
        HttpClient client,
        Guid customerId,
        string role)
    {
        client.DefaultRequestHeaders.Add(
            "X-Test-Customer-Id",
            customerId.ToString());

        client.DefaultRequestHeaders.Add(
            "X-Test-Role",
            role);
    }

    private sealed class FakeLoyaltyReadService :
        ILoyaltyReadService
    {
        public Guid? LastBalanceCustomerId { get; private set; }

        public Guid? LastHistoryCustomerId { get; private set; }

        public Task<LoyaltyBalance> GetBalanceAsync(
            Guid customerId,
            CancellationToken cancellationToken = default)
        {
            LastBalanceCustomerId = customerId;

            return Task.FromResult(
                new LoyaltyBalance(
                    120,
                    30,
                    200,
                    50));
        }

        public Task<LoyaltyHistoryPage> GetHistoryAsync(
            Guid customerId,
            int page,
            int pageSize,
            CancellationToken cancellationToken = default)
        {
            LastHistoryCustomerId = customerId;

            return Task.FromResult(
                new LoyaltyHistoryPage(
                    page,
                    pageSize,
                    0,
                    Array.Empty<LoyaltyHistoryEntry>()));
        }
    }

    private sealed class LoyaltyTestAuthenticationHandler :
        AuthenticationHandler<AuthenticationSchemeOptions>
    {
        public LoyaltyTestAuthenticationHandler(
            IOptionsMonitor<AuthenticationSchemeOptions> options,
            ILoggerFactory logger,
            UrlEncoder encoder)
            : base(options, logger, encoder)
        {
        }

        protected override Task<AuthenticateResult>
            HandleAuthenticateAsync()
        {
            if (!Request.Headers.TryGetValue(
                    "X-Test-Customer-Id",
                    out var customerId))
            {
                return Task.FromResult(
                    AuthenticateResult.NoResult());
            }

            var role = Request.Headers.TryGetValue(
                "X-Test-Role",
                out var roleHeader)
                ? roleHeader.ToString()
                : "Customer";

            var claims = new[]
            {
                new Claim(
                    JwtRegisteredClaimNames.Sub,
                    customerId.ToString()),

                new Claim(
                    ClaimTypes.Role,
                    role)
            };

            var identity = new ClaimsIdentity(
                claims,
                Scheme.Name);

            var principal = new ClaimsPrincipal(identity);

            var ticket = new AuthenticationTicket(
                principal,
                Scheme.Name);

            return Task.FromResult(
                AuthenticateResult.Success(ticket));
        }
    }
}