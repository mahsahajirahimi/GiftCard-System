using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using GiftCard.Api.Controllers;
using GiftCard.Checkout.Application.Ordering.Abstractions;
using GiftCard.Checkout.Application.Ordering.Models;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.IdentityModel.Tokens;

namespace GiftCard.Api.Tests;

public sealed class CartEndpointsTests
{
    private const string SigningKey =
        "GiftCardCartIntegrationTestSigningKey2026";

    [Fact]
    public async Task CartWithoutToken_ShouldReturnUnauthorized()
    {
        using var factory = new CartApiFactory();
        using var client = factory.CreateClient();

        using var getResponse = await client.GetAsync("/api/cart");
        using var checkoutResponse = await client.PostAsync(
            "/api/cart/checkout",
            null);

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            getResponse.StatusCode);

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            checkoutResponse.StatusCode);
    }

    [Fact]
    public async Task AdminCannotAccessCustomerCart()
    {
        using var factory = new CartApiFactory();
        using var client = factory.CreateClient();

        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue(
                "Bearer",
                CreateToken(Guid.NewGuid(), "Admin"));

        using var response = await client.GetAsync("/api/cart");

        Assert.Equal(
            HttpStatusCode.Forbidden,
            response.StatusCode);
    }

    [Fact]
    public async Task NewCustomer_ShouldHaveEmptyCart()
    {
        using var factory = new CartApiFactory();
        var customerId = Guid.NewGuid();

        using var client = CreateCustomerClient(
            factory,
            customerId);

        using var response = await client.GetAsync("/api/cart");

        var cart = await ReadCartAsync(response);

        Assert.Equal(customerId, cart.CustomerId);
        Assert.Empty(cart.Items);
    }

    [Fact]
    public async Task AddingSameProduct_ShouldIncreaseQuantity()
    {
        using var factory = new CartApiFactory();
        using var client = CreateCustomerClient(
            factory,
            Guid.NewGuid());

        var productId = factory.Catalog.ProductId;

        using var firstResponse = await AddItemAsync(
            client,
            productId,
            2);

        using var secondResponse = await AddItemAsync(
            client,
            productId,
            3);

        Assert.Equal(
            HttpStatusCode.OK,
            firstResponse.StatusCode);

        var cart = await ReadCartAsync(secondResponse);

        var item = Assert.Single(cart.Items);

        Assert.Equal(productId, item.ProductId);
        Assert.Equal(5, item.Quantity);

        using var getResponse = await client.GetAsync("/api/cart");

        var persistedCart = await ReadCartAsync(getResponse);

        Assert.Equal(
            5,
            Assert.Single(persistedCart.Items).Quantity);
    }

    [Fact]
    public async Task UpdateAndRemove_ShouldChangeCart()
    {
        using var factory = new CartApiFactory();
        using var client = CreateCustomerClient(
            factory,
            Guid.NewGuid());

        var productId = factory.Catalog.ProductId;

        using var addResponse = await AddItemAsync(
            client,
            productId,
            2);

        Assert.Equal(
            HttpStatusCode.OK,
            addResponse.StatusCode);

        using var updateResponse = await client.PutAsJsonAsync(
            $"/api/cart/items/{productId}",
            new UpdateCartItemRequest(7));

        var updatedCart = await ReadCartAsync(updateResponse);

        Assert.Equal(
            7,
            Assert.Single(updatedCart.Items).Quantity);

        using var deleteResponse = await client.DeleteAsync(
            $"/api/cart/items/{productId}");

        Assert.Equal(
            HttpStatusCode.NoContent,
            deleteResponse.StatusCode);

        using var getResponse = await client.GetAsync("/api/cart");

        var cart = await ReadCartAsync(getResponse);

        Assert.Empty(cart.Items);

        using var repeatDeleteResponse = await client.DeleteAsync(
            $"/api/cart/items/{productId}");

        Assert.Equal(
            HttpStatusCode.NotFound,
            repeatDeleteResponse.StatusCode);
    }

    [Fact]
    public async Task InvalidQuantity_ShouldReturnBadRequest()
    {
        using var factory = new CartApiFactory();
        using var client = CreateCustomerClient(
            factory,
            Guid.NewGuid());

        var productId = factory.Catalog.ProductId;

        using var addResponse = await AddItemAsync(
            client,
            productId,
            0);

        Assert.Equal(
            HttpStatusCode.BadRequest,
            addResponse.StatusCode);

        using var validResponse = await AddItemAsync(
            client,
            productId,
            1);

        Assert.Equal(
            HttpStatusCode.OK,
            validResponse.StatusCode);

        using var updateResponse = await client.PutAsJsonAsync(
            $"/api/cart/items/{productId}",
            new UpdateCartItemRequest(-1));

        Assert.Equal(
            HttpStatusCode.BadRequest,
            updateResponse.StatusCode);

        using var getResponse = await client.GetAsync("/api/cart");

        var cart = await ReadCartAsync(getResponse);

        Assert.Equal(
            1,
            Assert.Single(cart.Items).Quantity);
    }

    [Fact]
    public async Task UnknownOrInactiveProduct_ShouldBeRejected()
    {
        using var factory = new CartApiFactory();
        using var client = CreateCustomerClient(
            factory,
            Guid.NewGuid());

        using var unknownResponse = await AddItemAsync(
            client,
            Guid.NewGuid(),
            1);

        Assert.Equal(
            HttpStatusCode.BadRequest,
            unknownResponse.StatusCode);

        factory.Catalog.IsActive = false;

        using var inactiveResponse = await AddItemAsync(
            client,
            factory.Catalog.ProductId,
            1);

        Assert.Equal(
            HttpStatusCode.BadRequest,
            inactiveResponse.StatusCode);

        using var getResponse = await client.GetAsync("/api/cart");

        var cart = await ReadCartAsync(getResponse);

        Assert.Empty(cart.Items);
    }

    [Fact]
    public async Task Customers_ShouldHaveSeparateCarts()
    {
        using var factory = new CartApiFactory();

        var firstCustomerId = Guid.NewGuid();
        var secondCustomerId = Guid.NewGuid();

        using var firstClient = CreateCustomerClient(
            factory,
            firstCustomerId);

        using var secondClient = CreateCustomerClient(
            factory,
            secondCustomerId);

        using var addResponse = await AddItemAsync(
            firstClient,
            factory.Catalog.ProductId,
            3);

        Assert.Equal(
            HttpStatusCode.OK,
            addResponse.StatusCode);

        using var firstResponse = await firstClient.GetAsync(
            "/api/cart");

        using var secondResponse = await secondClient.GetAsync(
            "/api/cart");

        var firstCart = await ReadCartAsync(firstResponse);
        var secondCart = await ReadCartAsync(secondResponse);

        Assert.Equal(firstCustomerId, firstCart.CustomerId);
        Assert.Equal(secondCustomerId, secondCart.CustomerId);

        Assert.Equal(
            3,
            Assert.Single(firstCart.Items).Quantity);

        Assert.Empty(secondCart.Items);
    }

    [Fact]
    public async Task CheckoutEmptyCart_ShouldReturnBadRequest()
    {
        using var factory = new CartApiFactory();
        using var client = CreateCustomerClient(
            factory,
            Guid.NewGuid());

        using var response = await CheckoutAsync(client);

        Assert.Equal(
            HttpStatusCode.BadRequest,
            response.StatusCode);
    }

    [Fact]
    public async Task Checkout_ShouldCreateOrderAndClearCart()
    {
        using var factory = new CartApiFactory();
        var customerId = Guid.NewGuid();

        using var client = CreateCustomerClient(
            factory,
            customerId);

        using var addResponse = await AddItemAsync(
            client,
            factory.Catalog.ProductId,
            2);

        Assert.Equal(
            HttpStatusCode.OK,
            addResponse.StatusCode);

        using var checkoutResponse = await CheckoutAsync(client);

        Assert.Equal(
            HttpStatusCode.Created,
            checkoutResponse.StatusCode);

        var order = await checkoutResponse.Content
            .ReadFromJsonAsync<OrderDetailsResponse>();

        Assert.NotNull(order);
        Assert.NotEqual(Guid.Empty, order.OrderId);
        Assert.Equal(customerId, order.CustomerId);
        Assert.Equal("PendingPayment", order.Status);
        Assert.Equal(50m, order.TotalUsd);

        var item = Assert.Single(order.Items);

        Assert.Equal(factory.Catalog.ProductId, item.ProductId);
        Assert.Equal(2, item.Quantity);
        Assert.Equal(25m, item.UnitPriceUsd);

        using var cartResponse = await client.GetAsync("/api/cart");

        var cart = await ReadCartAsync(cartResponse);

        Assert.Empty(cart.Items);

        using var orderResponse = await client.GetAsync(
            $"/api/orders/{order.OrderId}");

        Assert.Equal(
            HttpStatusCode.OK,
            orderResponse.StatusCode);

        var savedOrder = await orderResponse.Content
            .ReadFromJsonAsync<OrderDetailsResponse>();

        Assert.NotNull(savedOrder);
        Assert.Equal(order.OrderId, savedOrder.OrderId);
        Assert.Equal(50m, savedOrder.TotalUsd);
    }

    [Fact]
    public async Task RepeatedCheckout_ShouldNotCreateAnotherOrder()
    {
        using var factory = new CartApiFactory();
        using var client = CreateCustomerClient(
            factory,
            Guid.NewGuid());

        using var addResponse = await AddItemAsync(
            client,
            factory.Catalog.ProductId,
            1);

        Assert.Equal(
            HttpStatusCode.OK,
            addResponse.StatusCode);

        using var firstResponse = await CheckoutAsync(client);
        using var secondResponse = await CheckoutAsync(client);

        Assert.Equal(
            HttpStatusCode.Created,
            firstResponse.StatusCode);

        Assert.Equal(
            HttpStatusCode.BadRequest,
            secondResponse.StatusCode);
    }

    [Fact]
    public async Task Checkout_ShouldUseCurrentPriceAndSnapshotIt()
    {
        using var factory = new CartApiFactory();
        using var client = CreateCustomerClient(
            factory,
            Guid.NewGuid());

        using var addResponse = await AddItemAsync(
            client,
            factory.Catalog.ProductId,
            2);

        Assert.Equal(
            HttpStatusCode.OK,
            addResponse.StatusCode);

        factory.Catalog.PriceUsd = 40m;

        using var checkoutResponse = await CheckoutAsync(client);

        Assert.Equal(
            HttpStatusCode.Created,
            checkoutResponse.StatusCode);

        var order = await checkoutResponse.Content
            .ReadFromJsonAsync<OrderDetailsResponse>();

        Assert.NotNull(order);
        Assert.Equal(80m, order.TotalUsd);
        Assert.Equal(40m, Assert.Single(order.Items).UnitPriceUsd);

        factory.Catalog.PriceUsd = 90m;

        using var getResponse = await client.GetAsync(
            $"/api/orders/{order.OrderId}");

        Assert.Equal(
            HttpStatusCode.OK,
            getResponse.StatusCode);

        var savedOrder = await getResponse.Content
            .ReadFromJsonAsync<OrderDetailsResponse>();

        Assert.NotNull(savedOrder);
        Assert.Equal(80m, savedOrder.TotalUsd);
        Assert.Equal(40m, Assert.Single(savedOrder.Items).UnitPriceUsd);
    }

    [Fact]
    public async Task CheckoutWithUnavailableProduct_ShouldKeepCart()
    {
        using var factory = new CartApiFactory();
        using var client = CreateCustomerClient(
            factory,
            Guid.NewGuid());

        using var addResponse = await AddItemAsync(
            client,
            factory.Catalog.ProductId,
            2);

        Assert.Equal(
            HttpStatusCode.OK,
            addResponse.StatusCode);

        factory.Catalog.IsActive = false;

        using var checkoutResponse = await CheckoutAsync(client);

        Assert.Equal(
            HttpStatusCode.BadRequest,
            checkoutResponse.StatusCode);

        using var getResponse = await client.GetAsync("/api/cart");

        var cart = await ReadCartAsync(getResponse);

        Assert.Equal(
            2,
            Assert.Single(cart.Items).Quantity);
    }

    [Fact]
    public async Task OtherCustomer_CannotReadCheckoutOrder()
    {
        using var factory = new CartApiFactory();

        using var ownerClient = CreateCustomerClient(
            factory,
            Guid.NewGuid());

        using var otherClient = CreateCustomerClient(
            factory,
            Guid.NewGuid());

        using var addResponse = await AddItemAsync(
            ownerClient,
            factory.Catalog.ProductId,
            1);

        Assert.Equal(
            HttpStatusCode.OK,
            addResponse.StatusCode);

        using var checkoutResponse = await CheckoutAsync(
            ownerClient);

        Assert.Equal(
            HttpStatusCode.Created,
            checkoutResponse.StatusCode);

        var order = await checkoutResponse.Content
            .ReadFromJsonAsync<OrderDetailsResponse>();

        Assert.NotNull(order);

        using var response = await otherClient.GetAsync(
            $"/api/orders/{order.OrderId}");

        Assert.Equal(
            HttpStatusCode.NotFound,
            response.StatusCode);
    }

    [Fact]
    public async Task ConcurrentCheckout_ShouldOnlyCreateOneOrder()
    {
        using var factory = new CartApiFactory();
        using var client = CreateCustomerClient(
            factory,
            Guid.NewGuid());

        using var addResponse = await AddItemAsync(
            client,
            factory.Catalog.ProductId,
            1);

        Assert.Equal(
            HttpStatusCode.OK,
            addResponse.StatusCode);

        var responses = await Task.WhenAll(
            CheckoutAsync(client),
            CheckoutAsync(client));

        try
        {
            Assert.Single(
                responses,
                response => response.StatusCode == HttpStatusCode.Created);

            Assert.Single(
                responses,
                response => response.StatusCode == HttpStatusCode.BadRequest);
        }
        finally
        {
            foreach (var response in responses)
                response.Dispose();
        }
    }

    private static async Task<ShoppingCartResponse> ReadCartAsync(
        HttpResponseMessage response)
    {
        Assert.Equal(
            HttpStatusCode.OK,
            response.StatusCode);

        var cart = await response.Content
            .ReadFromJsonAsync<ShoppingCartResponse>();

        return Assert.IsType<ShoppingCartResponse>(cart);
    }

    private static Task<HttpResponseMessage> AddItemAsync(
        HttpClient client,
        Guid productId,
        int quantity)
    {
        return client.PostAsJsonAsync(
            "/api/cart/items",
            new AddCartItemRequest(productId, quantity));
    }

    private static Task<HttpResponseMessage> CheckoutAsync(
        HttpClient client)
    {
        return client.PostAsync("/api/cart/checkout", null);
    }

    private static HttpClient CreateCustomerClient(
        CartApiFactory factory,
        Guid customerId)
    {
        var client = factory.CreateClient();

        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue(
                "Bearer",
                CreateToken(customerId, "Customer"));

        return client;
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

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    private sealed class CartApiFactory :
        WebApplicationFactory<Program>
    {
        public FakeCatalog Catalog { get; } = new();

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
                services.RemoveAll<ICatalogProductReader>();

                services.AddSingleton<ICatalogProductReader>(
                    Catalog);
            });
        }
    }

    private sealed class FakeCatalog : ICatalogProductReader
    {
        public Guid ProductId { get; } = Guid.NewGuid();

        public decimal PriceUsd { get; set; } = 25m;

        public bool IsActive { get; set; } = true;

        public Task<CatalogProductSnapshot?> GetByIdAsync(
            Guid productId,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (productId != ProductId)
            {
                return Task.FromResult<CatalogProductSnapshot?>(
                    null);
            }

            return Task.FromResult<CatalogProductSnapshot?>(
                new CatalogProductSnapshot(
                    ProductId,
                    "Digital Gift Card",
                    PriceUsd,
                    100m,
                    IsActive));
        }
    }
}