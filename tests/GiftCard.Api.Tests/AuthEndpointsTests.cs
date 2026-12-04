using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using GiftCard.Storefront.Application.Identity.Contracts;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Configuration;
using Xunit;


namespace GiftCard.Api.Tests;

public sealed class AuthEndpointsTests
{
    private sealed class TestApiFactory
        : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(
            IWebHostBuilder builder)
        {
            builder.UseEnvironment("Testing");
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


    [Fact]
    public async Task Register_ShouldReturnCreated()
    {
        using var factory = new TestApiFactory();
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync(
            "/api/auth/register",
            new
            {
                Email = "customer@example.com",
                Password = "StrongPassword123!"
            });

        Assert.Equal(
            HttpStatusCode.Created,
            response.StatusCode);
    }

    [Fact]
    public async Task Login_ShouldReturnValidToken()
    {
        using var factory = new TestApiFactory();
        using var client = factory.CreateClient();

        await client.PostAsJsonAsync(
            "/api/auth/register",
            new
            {
                Email = "customer@example.com",
                Password = "StrongPassword123!"
            });

        var login = await client.PostAsJsonAsync(
            "/api/auth/login",
            new
            {
                Email = "customer@example.com",
                Password = "StrongPassword123!"
            });

        Assert.Equal(HttpStatusCode.OK, login.StatusCode);

        var token = await login.Content
            .ReadFromJsonAsync<AccessToken>();

        Assert.NotNull(token);
        Assert.False(string.IsNullOrWhiteSpace(token.Token));

        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue(
                "Bearer", token.Token);

        var me = await client.GetAsync("/api/auth/me");

        Assert.Equal(HttpStatusCode.OK, me.StatusCode);
    }

    [Fact]
    public async Task Me_WithoutToken_ShouldReturnUnauthorized()
    {
        using var factory = new TestApiFactory();
        using var client = factory.CreateClient();

        var response = await client.GetAsync(
            "/api/auth/me");

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            response.StatusCode);
    }

    [Fact]
    public async Task Login_WithWrongPassword_ShouldReturnUnauthorized()
    {
        using var factory = new TestApiFactory();
        using var client = factory.CreateClient();

        await client.PostAsJsonAsync(
            "/api/auth/register",
            new
            {
                Email = "customer@example.com",
                Password = "StrongPassword123!"
            });

        var response = await client.PostAsJsonAsync(
            "/api/auth/login",
            new
            {
                Email = "customer@example.com",
                Password = "WrongPassword123!"
            });

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            response.StatusCode);
    }
}