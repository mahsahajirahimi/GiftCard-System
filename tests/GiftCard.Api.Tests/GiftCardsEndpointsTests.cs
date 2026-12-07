using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using GiftCard.Api.Controllers;
using GiftCard.Checkout.Application.GiftCards.Abstractions;
using GiftCard.Checkout.Application.GiftCards.Models;
using GiftCard.Checkout.Domain.GiftCards.Enums;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.IdentityModel.Tokens;
using Xunit;

namespace GiftCard.Api.Tests;

public sealed class GiftCardsEndpointsTests
{
    private const string SigningKey =
        "GiftCardHttpIntegrationTestSigningKey2026Secure";

    [Fact]
    public async Task WithoutToken_ShouldReturnUnauthorized()
    {
        using var factory = new GiftCardsApiFactory();

        using var client = factory.CreateClient();

        var cardId = Guid.NewGuid();

        using var listResponse =
            await client.GetAsync("/api/gift-cards");

        using var revealResponse =
            await client.PostAsync(
                $"/api/gift-cards/{cardId}/reveal",
                null);

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            listResponse.StatusCode);

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            revealResponse.StatusCode);
    }

    [Fact]
    public async Task Admin_ShouldBeForbidden()
    {
        using var factory = new GiftCardsApiFactory();

        using var client = CreateClient(
            factory,
            Guid.NewGuid(),
            "Admin");

        using var listResponse =
            await client.GetAsync("/api/gift-cards");

        using var revealResponse =
            await client.PostAsync(
                $"/api/gift-cards/{Guid.NewGuid()}/reveal",
                null);

        Assert.Equal(
            HttpStatusCode.Forbidden,
            listResponse.StatusCode);

        Assert.Equal(
            HttpStatusCode.Forbidden,
            revealResponse.StatusCode);
    }

    [Fact]
    public async Task NewCustomer_ShouldHaveEmptyGiftCardList()
    {
        using var factory = new GiftCardsApiFactory();

        using var client = CreateClient(
            factory,
            Guid.NewGuid());

        using var response =
            await client.GetAsync("/api/gift-cards");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var cards = await response.Content
            .ReadFromJsonAsync<CustomerGiftCardResponse[]>();

        Assert.NotNull(cards);
        Assert.Empty(cards);
    }

    [Fact]
    public async Task List_ShouldReturnOnlyOwnedCardsWithoutCodes()
    {
        using var factory = new GiftCardsApiFactory();

        var customerId = Guid.NewGuid();

        var cardId = factory.Store.Add(
            customerId,
            "OWNER-SECRET-CODE");

        factory.Store.Add(
            Guid.NewGuid(),
            "OTHER-SECRET-CODE");

        using var client = CreateClient(
            factory,
            customerId);

        using var response =
            await client.GetAsync("/api/gift-cards");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var cards = await response.Content
            .ReadFromJsonAsync<CustomerGiftCardResponse[]>();

        Assert.NotNull(cards);

        var card = Assert.Single(cards);

        Assert.Equal(cardId, card.Id);
        Assert.Equal("Issued", card.Status);
        Assert.Equal(25m, card.FaceValueUsd);
        Assert.Null(card.DeliveredAtUtc);

        var json = await response.Content.ReadAsStringAsync();

        Assert.DoesNotContain("OWNER-SECRET-CODE", json);
        Assert.DoesNotContain("OTHER-SECRET-CODE", json);
    }

    [Fact]
    public async Task Reveal_ShouldReturnCodeAndMarkCardDelivered()
    {
        using var factory = new GiftCardsApiFactory();

        var customerId = Guid.NewGuid();

        var cardId = factory.Store.Add(
            customerId,
            "MY-GIFT-CARD-CODE");

        using var client = CreateClient(
            factory,
            customerId);

        using var response = await RevealAsync(
            client,
            cardId);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var revealed = await response.Content
            .ReadFromJsonAsync<RevealedGiftCardResponse>();

        Assert.NotNull(revealed);

        Assert.Equal(
            "MY-GIFT-CARD-CODE",
            revealed.Code);

        Assert.Equal(cardId, revealed.GiftCard.Id);

        Assert.Equal(
            "Delivered",
            revealed.GiftCard.Status);

        Assert.NotNull(
            revealed.GiftCard.DeliveredAtUtc);

        using var listResponse =
            await client.GetAsync("/api/gift-cards");

        var cards = await listResponse.Content
            .ReadFromJsonAsync<CustomerGiftCardResponse[]>();

        Assert.NotNull(cards);

        var card = Assert.Single(cards);

        Assert.Equal("Delivered", card.Status);
        Assert.NotNull(card.DeliveredAtUtc);

        var listJson =
            await listResponse.Content.ReadAsStringAsync();

        Assert.DoesNotContain(
            "MY-GIFT-CARD-CODE",
            listJson);
    }

    [Fact]
    public async Task RepeatedReveal_ShouldKeepCodeAndDeliveryTime()
    {
        using var factory = new GiftCardsApiFactory();

        var customerId = Guid.NewGuid();

        var cardId = factory.Store.Add(
            customerId,
            "SAME-GIFT-CARD-CODE");

        using var client = CreateClient(
            factory,
            customerId);

        using var firstResponse =
            await RevealAsync(client, cardId);

        Assert.Equal(
            HttpStatusCode.OK,
            firstResponse.StatusCode);

        var first = await firstResponse.Content
            .ReadFromJsonAsync<RevealedGiftCardResponse>();

        Assert.NotNull(first);

        using var secondResponse =
            await RevealAsync(client, cardId);

        Assert.Equal(
            HttpStatusCode.OK,
            secondResponse.StatusCode);

        var second = await secondResponse.Content
            .ReadFromJsonAsync<RevealedGiftCardResponse>();

        Assert.NotNull(second);

        Assert.Equal(first.Code, second.Code);

        Assert.Equal(
            first.GiftCard.DeliveredAtUtc,
            second.GiftCard.DeliveredAtUtc);

        Assert.Equal("Delivered", second.GiftCard.Status);
    }

    [Fact]
    public async Task OtherCustomer_ShouldNotRevealGiftCard()
    {
        using var factory = new GiftCardsApiFactory();

        var ownerId = Guid.NewGuid();
        var otherCustomerId = Guid.NewGuid();

        var cardId = factory.Store.Add(
            ownerId,
            "PRIVATE-GIFT-CARD-CODE");

        using var otherClient = CreateClient(
            factory,
            otherCustomerId);

        using var response = await RevealAsync(
            otherClient,
            cardId);

        Assert.Equal(
            HttpStatusCode.NotFound,
            response.StatusCode);

        var body = await response.Content.ReadAsStringAsync();

        Assert.DoesNotContain(
            "PRIVATE-GIFT-CARD-CODE",
            body);

        using var ownerClient = CreateClient(
            factory,
            ownerId);

        using var listResponse =
            await ownerClient.GetAsync("/api/gift-cards");

        var cards = await listResponse.Content
            .ReadFromJsonAsync<CustomerGiftCardResponse[]>();

        Assert.NotNull(cards);

        var card = Assert.Single(cards);

        Assert.Equal("Issued", card.Status);
        Assert.Null(card.DeliveredAtUtc);
    }

    [Fact]
    public async Task ExpiredCard_ShouldReturnGoneWithoutCode()
    {
        using var factory = new GiftCardsApiFactory();

        var customerId = Guid.NewGuid();

        var cardId = factory.Store.Add(
            customerId,
            "EXPIRED-SECRET-CODE",
            DateTimeOffset.UtcNow.AddHours(-1));

        using var client = CreateClient(
            factory,
            customerId);

        using var response = await RevealAsync(
            client,
            cardId);

        Assert.Equal(
            HttpStatusCode.Gone,
            response.StatusCode);

        var body = await response.Content.ReadAsStringAsync();

        Assert.DoesNotContain(
            "EXPIRED-SECRET-CODE",
            body);

        using var listResponse =
            await client.GetAsync("/api/gift-cards");

        var cards = await listResponse.Content
            .ReadFromJsonAsync<CustomerGiftCardResponse[]>();

        Assert.NotNull(cards);

        var card = Assert.Single(cards);

        Assert.Equal(cardId, card.Id);
        Assert.Equal("Expired", card.Status);
    }

    [Fact]
    public async Task UnknownGiftCard_ShouldReturnNotFound()
    {
        using var factory = new GiftCardsApiFactory();

        using var client = CreateClient(
            factory,
            Guid.NewGuid());

        using var response = await RevealAsync(
            client,
            Guid.NewGuid());

        Assert.Equal(
            HttpStatusCode.NotFound,
            response.StatusCode);
    }

    [Fact]
    public async Task EmptyGiftCardId_ShouldReturnBadRequest()
    {
        using var factory = new GiftCardsApiFactory();

        using var client = CreateClient(
            factory,
            Guid.NewGuid());

        using var response = await RevealAsync(
            client,
            Guid.Empty);

        Assert.Equal(
            HttpStatusCode.BadRequest,
            response.StatusCode);
    }

    private static Task<HttpResponseMessage> RevealAsync(
        HttpClient client,
        Guid giftCardId)
    {
        return client.PostAsync(
            $"/api/gift-cards/{giftCardId}/reveal",
            null);
    }

    private static HttpClient CreateClient(
        GiftCardsApiFactory factory,
        Guid customerId,
        string role = "Customer")
    {
        var client = factory.CreateClient();

        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue(
                "Bearer",
                CreateToken(customerId, role));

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

        return new JwtSecurityTokenHandler()
            .WriteToken(token);
    }

    private sealed class GiftCardsApiFactory :
        WebApplicationFactory<Program>
    {
        public FakeCustomerGiftCardStore Store { get; } = new();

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
                services.RemoveAll<ICustomerGiftCardStore>();

                services.AddSingleton<ICustomerGiftCardStore>(
                    Store);
            });
        }
    }

    private sealed class FakeCustomerGiftCardStore :
        ICustomerGiftCardStore
    {
        private readonly object _gate = new();

        private readonly Dictionary<Guid, Entry> _cards = new();

        public Guid Add(
            Guid customerId,
            string code,
            DateTimeOffset? expiresAtUtc = null)
        {
            var id = Guid.NewGuid();

            var view = new CustomerGiftCardView(
                id,
                Guid.NewGuid(),
                Guid.NewGuid(),
                1,
                25m,
                GiftCardStatus.Issued,
                DateTimeOffset.UtcNow.AddDays(-2),
                expiresAtUtc ?? DateTimeOffset.UtcNow.AddDays(30),
                null);

            lock (_gate)
            {
                _cards.Add(
                    id,
                    new Entry(customerId, code, view));
            }

            return id;
        }

        public Task<IReadOnlyList<CustomerGiftCardView>> ListAsync(
            Guid customerId,
            DateTimeOffset nowUtc,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            lock (_gate)
            {
                foreach (var id in _cards.Keys.ToArray())
                {
                    var entry = _cards[id];

                    if (entry.CustomerId != customerId)
                        continue;

                    if (entry.View.Status != GiftCardStatus.Expired &&
                        nowUtc >= entry.View.ExpiresAtUtc)
                    {
                        var expired = entry.View with
                        {
                            Status = GiftCardStatus.Expired
                        };

                        _cards[id] = entry with
                        {
                            View = expired
                        };
                    }
                }

                IReadOnlyList<CustomerGiftCardView> results =
                    _cards.Values
                        .Where(x => x.CustomerId == customerId)
                        .Select(x => x.View)
                        .OrderByDescending(x => x.IssuedAtUtc)
                        .ToArray();

                return Task.FromResult(results);
            }
        }

        public Task<RevealedGiftCardView?> RevealAsync(
            Guid customerId,
            Guid giftCardId,
            DateTimeOffset nowUtc,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            lock (_gate)
            {
                if (!_cards.TryGetValue(
                        giftCardId,
                        out var entry) ||
                    entry.CustomerId != customerId)
                {
                    return Task.FromResult<
                        RevealedGiftCardView?>(null);
                }

                var view = entry.View;

                if (view.Status == GiftCardStatus.Expired ||
                    nowUtc >= view.ExpiresAtUtc)
                {
                    view = view with
                    {
                        Status = GiftCardStatus.Expired
                    };

                    _cards[giftCardId] = entry with
                    {
                        View = view
                    };

                    return Task.FromResult<
                        RevealedGiftCardView?>(
                        new RevealedGiftCardView(
                            view,
                            null));
                }

                if (view.Status == GiftCardStatus.Issued)
                {
                    view = view with
                    {
                        Status = GiftCardStatus.Delivered,
                        DeliveredAtUtc = nowUtc
                    };

                    _cards[giftCardId] = entry with
                    {
                        View = view
                    };
                }

                return Task.FromResult<
                    RevealedGiftCardView?>(
                    new RevealedGiftCardView(
                        view,
                        entry.Code));
            }
        }

        private sealed record Entry(
            Guid CustomerId,
            string Code,
            CustomerGiftCardView View);
    }
}