using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using GiftCard.Storefront.Application.Identity.Abstractions;
using GiftCard.Storefront.Application.Identity.Contracts;
using GiftCard.Storefront.Domain.Identity.Aggregates;
using Microsoft.IdentityModel.Tokens;

namespace GiftCard.Api.Security;

public sealed class JwtTokenIssuer : IAccessTokenIssuer
{
    private readonly SymmetricSecurityKey _key;
    private readonly string _issuer;
    private readonly string _audience;

    public JwtTokenIssuer(IConfiguration configuration)
    {
        var secret = configuration["Jwt:SigningKey"];

        if (string.IsNullOrWhiteSpace(secret) ||
            Encoding.UTF8.GetByteCount(secret) < 32)
        {
            throw new InvalidOperationException(
                "JWT signing key must contain at least 32 bytes.");
        }

        _key = new SymmetricSecurityKey(
            Encoding.UTF8.GetBytes(secret));

        _issuer = configuration["Jwt:Issuer"]
            ?? "GiftCardSystem";

        _audience = configuration["Jwt:Audience"]
            ?? "GiftCardApi";
    }

    public AccessToken Issue(UserAccount user)
    {
        var now = DateTimeOffset.UtcNow;
        var expiresAt = now.AddMinutes(30);

        var claims = new[]
        {
            new Claim(
                JwtRegisteredClaimNames.Sub,
                user.Id.ToString()),

            new Claim(
                JwtRegisteredClaimNames.Email,
                user.Email),

            new Claim(
                JwtRegisteredClaimNames.Jti,
                Guid.NewGuid().ToString()),

            new Claim("role", user.Role.ToString())
        };

        var credentials = new SigningCredentials(
            _key,
            SecurityAlgorithms.HmacSha256);

        var jwt = new JwtSecurityToken(
            issuer: _issuer,
            audience: _audience,
            claims: claims,
            notBefore: now.UtcDateTime,
            expires: expiresAt.UtcDateTime,
            signingCredentials: credentials);

        var token = new JwtSecurityTokenHandler()
            .WriteToken(jwt);

        return new AccessToken(token, expiresAt);
    }
}