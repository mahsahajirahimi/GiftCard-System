using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;

using GiftCard.Api.Controllers;
using GiftCard.Storefront.Application.Catalog.UseCases;
using GiftCard.Storefront.Application.Identity.Contracts;

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

using Xunit;

namespace GiftCard.Api.Tests;

public sealed class OrderEndpointsTests
{
    private const string CustomerPassword =
        "StrongPassword123!";

    private sealed record RegisterResult(Guid UserId);

    private sealed class TestApiFactory
        : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(
            IWebHostBuilder builder)
        {
            builder.UseEnvironment("Testing");
        }

        protected override IHost CreateHost(
            IHostBuilder builder)
        {
            builder.ConfigureHostConfiguration(config =>
            {
                config.AddInMemoryCollection(
                    new Dictionary<string, string?>
                    {
                        ["Jwt:SigningKey"] =
                            "TestOnlySigningKeyForGiftCardSystem123456789",
                        ["Jwt:Issuer"] = "GiftCardSystem",
                        ["Jwt:Audience"] = "GiftCardApi"
                    });
            });

            return base.CreateHost(builder);
        }
    }

    private static async Task<Guid> AuthenticateCustomerAsync(
        HttpClient client,
        string email)
    {
        var register = await client.PostAsJsonAsync(
            "/api/auth/register",
            new
            {
                Email = email,
                Password = CustomerPassword
            });

        Assert.Equal(
            HttpStatusCode.Created,
            register.StatusCode);

        var registered = await register.Content
            .ReadFromJsonAsync<RegisterResult>();

        Assert.NotNull(registered);

        var login = await client.PostAsJsonAsync(
            "/api/auth/login",
            new
            {
                Email = email,
                Password = CustomerPassword
            });

        Assert.Equal(HttpStatusCode.OK, login.StatusCode);

        var token = await login.Content
            .ReadFromJsonAsync<AccessToken>();

        Assert.NotNull(token);

        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue(
                "Bearer",
                token.Token);

        return registered.UserId;
    }

    private static async Task<Guid> SeedProductAsync(
        TestApiFactory factory)
    {
        using var scope = factory.Services.CreateScope();

        var catalog = scope.ServiceProvider
            .GetRequiredService<CatalogProductManagementUseCase>();

        var product = await catalog.CreateAsync(
            "Steam Gift Card",
            20m,
            25m);

        return product.ProductId;
    }

    [Fact]
    public async Task Create_WithoutToken_ShouldReturn401()
    {
        using var factory = new TestApiFactory();
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync(
            "/api/orders",
            new
            {
                Items = new[]
                {
                    new
                    {
                        ProductId = Guid.NewGuid(),
                        Quantity = 1
                    }
                }
            });

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            response.StatusCode);
    }

    [Fact]
    public async Task Get_WithoutToken_ShouldReturn401()
    {
        using var factory = new TestApiFactory();
        using var client = factory.CreateClient();

        var response = await client.GetAsync(
            $"/api/orders/{Guid.NewGuid()}");

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            response.StatusCode);
    }

    [Fact]
    public async Task Create_AsCustomer_ShouldReturn201()
    {
        using var factory = new TestApiFactory();
        using var client = factory.CreateClient();

        var productId = await SeedProductAsync(factory);

        var customerId = await AuthenticateCustomerAsync(
            client,
            "customer@example.com");

        var response = await client.PostAsJsonAsync(
            "/api/orders",
            new
            {
                CustomerId = Guid.NewGuid(),
                PriceUsd = 1m,

                Items = new[]
                {
                    new
                    {
                        ProductId = productId,
                        Quantity = 2,
                        UnitPriceUsd = 1m
                    }
                }
            });

        Assert.Equal(
            HttpStatusCode.Created,
            response.StatusCode);

        var order = await response.Content
            .ReadFromJsonAsync<OrderDetailsResponse>();

        Assert.NotNull(order);

        Assert.NotEqual(Guid.Empty, order.OrderId);
        Assert.Equal(customerId, order.CustomerId);

        Assert.Equal("PendingPayment", order.Status);

        Assert.Equal(40m, order.SubtotalUsd);
        Assert.Equal(0m, order.DiscountUsd);
        Assert.Equal(40m, order.TotalUsd);

        Assert.Single(order.Items);

        Assert.Equal(productId, order.Items[0].ProductId);
        Assert.Equal(2, order.Items[0].Quantity);
        Assert.Equal(20m, order.Items[0].UnitPriceUsd);
        Assert.Equal(25m, order.Items[0].FaceValueUsd);
        Assert.Equal(40m, order.Items[0].LineTotalUsd);

        Assert.NotNull(response.Headers.Location);

        var get = await client.GetAsync(
            $"/api/orders/{order.OrderId}");

        Assert.Equal(HttpStatusCode.OK, get.StatusCode);

        var restored = await get.Content
            .ReadFromJsonAsync<OrderDetailsResponse>();

        Assert.NotNull(restored);
        Assert.Equal(order.OrderId, restored.OrderId);
        Assert.Equal(customerId, restored.CustomerId);
    }

    [Fact]
    public async Task Get_OtherCustomersOrder_ShouldReturn404()
    {
        using var factory = new TestApiFactory();
        using var client = factory.CreateClient();

        var productId = await SeedProductAsync(factory);

        await AuthenticateCustomerAsync(
            client,
            "first@example.com");

        var create = await client.PostAsJsonAsync(
            "/api/orders",
            new
            {
                Items = new[]
                {
                    new
                    {
                        ProductId = productId,
                        Quantity = 1
                    }
                }
            });

        Assert.Equal(
            HttpStatusCode.Created,
            create.StatusCode);

        var order = await create.Content
            .ReadFromJsonAsync<OrderDetailsResponse>();

        Assert.NotNull(order);

        await AuthenticateCustomerAsync(
            client,
            "second@example.com");

        var response = await client.GetAsync(
            $"/api/orders/{order.OrderId}");

        Assert.Equal(
            HttpStatusCode.NotFound,
            response.StatusCode);
    }

    [Fact]
    public async Task Create_EmptyOrder_ShouldReturn400()
    {
        using var factory = new TestApiFactory();
        using var client = factory.CreateClient();

        await AuthenticateCustomerAsync(
            client,
            "customer@example.com");

        var response = await client.PostAsJsonAsync(
            "/api/orders",
            new
            {
                Items = Array.Empty<object>()
            });

        Assert.Equal(
            HttpStatusCode.BadRequest,
            response.StatusCode);
    }

    [Fact]
    public async Task Create_InvalidQuantity_ShouldReturn400()
    {
        using var factory = new TestApiFactory();
        using var client = factory.CreateClient();

        var productId = await SeedProductAsync(factory);

        await AuthenticateCustomerAsync(
            client,
            "customer@example.com");

        var response = await client.PostAsJsonAsync(
            "/api/orders",
            new
            {
                Items = new[]
                {
                    new
                    {
                        ProductId = productId,
                        Quantity = 0
                    }
                }
            });

        Assert.Equal(
            HttpStatusCode.BadRequest,
            response.StatusCode);
    }

    [Fact]
    public async Task Create_UnavailableProduct_ShouldReturn400()
    {
        using var factory = new TestApiFactory();
        using var client = factory.CreateClient();

        await AuthenticateCustomerAsync(
            client,
            "customer@example.com");

        var response = await client.PostAsJsonAsync(
            "/api/orders",
            new
            {
                Items = new[]
                {
                    new
                    {
                        ProductId = Guid.NewGuid(),
                        Quantity = 1
                    }
                }
            });

        Assert.Equal(
            HttpStatusCode.BadRequest,
            response.StatusCode);
    }

    [Fact]
    public async Task Get_UnknownOrder_ShouldReturn404()
    {
        using var factory = new TestApiFactory();
        using var client = factory.CreateClient();

        await AuthenticateCustomerAsync(
            client,
            "customer@example.com");

        var response = await client.GetAsync(
            $"/api/orders/{Guid.NewGuid()}");

        Assert.Equal(
            HttpStatusCode.NotFound,
            response.StatusCode);
    }
}