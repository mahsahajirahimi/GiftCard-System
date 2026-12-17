using GiftCard.Storefront.Application.Identity.Abstractions;
using Microsoft.AspNetCore.Identity;

namespace GiftCard.Storefront.Infrastructure.Identity;

public sealed class IdentityPasswordHashService
    : IPasswordHashService
{
    private readonly PasswordHasher<string> _hasher = new();

    public string Hash(string password)
    {
        return _hasher.HashPassword("GiftCard", password);
    }

    public bool Verify(
        string passwordHash,
        string password)
    {
        var result = _hasher.VerifyHashedPassword(
            "GiftCard",
            passwordHash,
            password);

        return result != PasswordVerificationResult.Failed;
    }
}