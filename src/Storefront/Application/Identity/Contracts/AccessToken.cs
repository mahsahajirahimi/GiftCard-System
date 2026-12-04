namespace GiftCard.Storefront.Application.Identity.Contracts;

public sealed record AccessToken(
    string Token,
    DateTimeOffset ExpiresAtUtc);