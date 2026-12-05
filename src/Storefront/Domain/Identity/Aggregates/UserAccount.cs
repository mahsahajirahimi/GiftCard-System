using System.Net.Mail;
using GiftCard.Storefront.Domain.Exceptions;
using GiftCard.Storefront.Domain.Identity.Enums;

namespace GiftCard.Storefront.Domain.Identity.Aggregates;

public sealed class UserAccount
{
    public Guid Id { get; private set; }
    public string Email { get; private set; }
    public string PasswordHash { get; private set; }
    public UserRole Role { get; private set; }

    private UserAccount(
        string email,
        string passwordHash,
        UserRole role)
    {
        Id = Guid.NewGuid();
        Email = NormalizeEmail(email);

        if (string.IsNullOrWhiteSpace(passwordHash))
            throw new DomainException("Password hash is required.");

        PasswordHash = passwordHash;
        Role = role;
    }

    public static UserAccount RegisterCustomer(
        string email,
        string passwordHash)
    {
        return new UserAccount(
            email, passwordHash, UserRole.Customer);
    }
    public static UserAccount ProvisionAdmin(
        string email,
        string passwordHash)
    {
        return new UserAccount(
            email, passwordHash, UserRole.Admin);
    }

    public static string NormalizeEmail(string email)
    {
        if (string.IsNullOrWhiteSpace(email))
            throw new DomainException("Email is required.");

        var normalized = email.Trim();

        if (normalized.Length > 254 ||
            !MailAddress.TryCreate(normalized, out var parsed) ||
            !string.Equals(
                parsed.Address,
                normalized,
                StringComparison.OrdinalIgnoreCase))
        {
            throw new DomainException("Invalid email address.");
        }

        return normalized.ToLowerInvariant();
    }
}