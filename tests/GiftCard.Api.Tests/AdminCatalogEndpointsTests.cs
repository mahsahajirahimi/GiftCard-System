using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using GiftCard.Storefront.Application.Catalog.Contracts;
using GiftCard.Storefront.Application.Identity.Abstractions;
using GiftCard.Storefront.Application.Identity.Contracts;
using GiftCard.Storefront.Domain.Identity.Aggregates;
using GiftCard.Storefront.Infrastructure.Identity;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Xunit;

namespace GiftCard.Api.Tests;

public sealed class AdminCatalogEndpointsTests
{
    private const string AdminEmail = "admin@example.com";
    private const string AdminPassword = "TestAdminPassword123!";

    private sealed class TestApiFactory
        : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(
            IWebHostBuilder builder)
        {
            builder.UseEnvironment("Testing");

            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IUserAccountRepository>();

                var users = new InMemoryUserAccountRepository();
                var passwords = new IdentityPasswordHashService();

                var admin = UserAccount.ProvisionAdmin(
                    AdminEmail,
                    passwords.Hash(AdminPassword));

                users.AddAsync(admin).GetAwaiter().GetResult();

                services.AddSingleton<IUserAccountRepository>(users);
            });
        }

        protected override IHost CreateHost(IHostBuilder builder)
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

    private static async Task<string> LoginAsync(
        HttpClient client,
        string email,
        string password)
    {
        var response = await client.PostAsJsonAsync(
            "/api/auth/login",
            new { Email = email, Password = password });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var token = await response.Content
            .ReadFromJsonAsync<AccessToken>();

        Assert.NotNull(token);

        return token.Token;
    }

    private static async Task AuthenticateAdminAsync(
        HttpClient client)
    {
        var token = await LoginAsync(
            client,
            AdminEmail,
            AdminPassword);

        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", token);
    }

    private static async Task<CatalogProductDetails> CreateProductAsync(
        HttpClient client)
    {
        var response = await client.PostAsJsonAsync(
            "/api/admin/catalog/products",
            new
            {
                Name = "Steam Gift Card",
                PriceUsd = 20m,
                FaceValueUsd = 25m
            });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var product = await response.Content
            .ReadFromJsonAsync<CatalogProductDetails>();

        Assert.NotNull(product);

        return product;
    }

    [Fact]
    public async Task Create_WithoutToken_ShouldReturn401()
    {
        using var factory = new TestApiFactory();
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync(
            "/api/admin/catalog/products",
            new
            {
                Name = "Steam Gift Card",
                PriceUsd = 20m,
                FaceValueUsd = 25m
            });

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            response.StatusCode);
    }

    [Fact]
    public async Task Create_AsCustomer_ShouldReturn403()
    {
        using var factory = new TestApiFactory();
        using var client = factory.CreateClient();

        var register = await client.PostAsJsonAsync(
            "/api/auth/register",
            new
            {
                Email = "customer@example.com",
                Password = "StrongPassword123!"
            });

        Assert.Equal(
            HttpStatusCode.Created,
            register.StatusCode);

        var token = await LoginAsync(
            client,
            "customer@example.com",
            "StrongPassword123!");

        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", token);

        var response = await client.PostAsJsonAsync(
            "/api/admin/catalog/products",
            new
            {
                Name = "Steam Gift Card",
                PriceUsd = 20m,
                FaceValueUsd = 25m
            });

        Assert.Equal(
            HttpStatusCode.Forbidden,
            response.StatusCode);
    }

    [Fact]
    public async Task Create_AsAdmin_ShouldReturn201()
    {
        using var factory = new TestApiFactory();
        using var client = factory.CreateClient();

        await AuthenticateAdminAsync(client);

        var product = await CreateProductAsync(client);

        Assert.Equal("Steam Gift Card", product.Name);
        Assert.Equal(20m, product.PriceUsd);
        Assert.Equal(25m, product.FaceValueUsd);
        Assert.True(product.IsActive);

        var response = await client.GetAsync(
            $"/api/catalog/products/{product.ProductId}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Admin_ShouldUpdateProduct()
    {
        using var factory = new TestApiFactory();
        using var client = factory.CreateClient();

        await AuthenticateAdminAsync(client);

        var product = await CreateProductAsync(client);
        var url = $"/api/admin/catalog/products/{product.ProductId}";

        var priceResponse = await client.PatchAsJsonAsync(
            $"{url}/price",
            new { PriceUsd = 22.50m });

        Assert.Equal(
            HttpStatusCode.OK,
            priceResponse.StatusCode);

        var nameResponse = await client.PatchAsJsonAsync(
            $"{url}/name",
            new { Name = "Updated Gift Card" });

        Assert.Equal(
            HttpStatusCode.OK,
            nameResponse.StatusCode);

        var statusResponse = await client.PatchAsJsonAsync(
            $"{url}/status",
            new { IsActive = false });

        Assert.Equal(
            HttpStatusCode.OK,
            statusResponse.StatusCode);

        var updated = await statusResponse.Content
            .ReadFromJsonAsync<CatalogProductDetails>();

        Assert.NotNull(updated);
        Assert.Equal("Updated Gift Card", updated.Name);
        Assert.Equal(22.50m, updated.PriceUsd);
        Assert.False(updated.IsActive);

        var publicResponse = await client.GetAsync(
            $"/api/catalog/products/{product.ProductId}");

        Assert.Equal(
            HttpStatusCode.NotFound,
            publicResponse.StatusCode);
    }

    [Fact]
    public async Task InvalidPrice_ShouldReturn400()
    {
        using var factory = new TestApiFactory();
        using var client = factory.CreateClient();

        await AuthenticateAdminAsync(client);

        var product = await CreateProductAsync(client);

        var response = await client.PatchAsJsonAsync(
            $"/api/admin/catalog/products/{product.ProductId}/price",
            new { PriceUsd = -10m });

        Assert.Equal(
            HttpStatusCode.BadRequest,
            response.StatusCode);
    }

    [Fact]
    public async Task MissingProduct_ShouldReturn404()
    {
        using var factory = new TestApiFactory();
        using var client = factory.CreateClient();

        await AuthenticateAdminAsync(client);

        var response = await client.PatchAsJsonAsync(
            $"/api/admin/catalog/products/{Guid.NewGuid()}/price",
            new { PriceUsd = 30m });

        Assert.Equal(
            HttpStatusCode.NotFound,
            response.StatusCode);
    }
}