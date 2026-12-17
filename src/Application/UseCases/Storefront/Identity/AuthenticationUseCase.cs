using GiftCard.Storefront.Application.Identity.Abstractions;
using GiftCard.Storefront.Application.Identity.Contracts;
using GiftCard.Storefront.Domain.Exceptions;
using GiftCard.Storefront.Domain.Identity.Aggregates;

namespace GiftCard.Storefront.Application.Identity.UseCases;

public sealed class AuthenticationUseCase
{
    private readonly IUserAccountRepository _users;
    private readonly IPasswordHashService _passwords;
    private readonly IAccessTokenIssuer _tokens;

    public AuthenticationUseCase(
        IUserAccountRepository users,
        IPasswordHashService passwords,
        IAccessTokenIssuer tokens)
    {
        _users = users;
        _passwords = passwords;
        _tokens = tokens;
    }

    public async Task<Guid> RegisterAsync(
        string email,
        string password,
        CancellationToken cancellationToken = default)
    {
        ValidatePassword(password);

        var user = UserAccount.RegisterCustomer(
            email,
            _passwords.Hash(password));

        await _users.AddAsync(user, cancellationToken);

        return user.Id;
    }

    public async Task<AccessToken?> LoginAsync(
        string email,
        string password,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(password))
            return null;

        string normalizedEmail;

        try
        {
            normalizedEmail = UserAccount.NormalizeEmail(email);
        }
        catch (DomainException)
        {
            return null;
        }

        var user = await _users.GetByEmailAsync(
            normalizedEmail,
            cancellationToken);

        if (user is null ||
            !_passwords.Verify(user.PasswordHash, password))
        {
            return null;
        }

        return _tokens.Issue(user);
    }
    public async Task ProvisionAdminAsync(
        string email,
        string password,
        CancellationToken cancellationToken = default)
    {
        ValidatePassword(password);

        var admin = UserAccount.ProvisionAdmin(
            email,
            _passwords.Hash(password));

        await _users.AddAsync(admin, cancellationToken);
    }

    private static void ValidatePassword(string password)
    {
        if (string.IsNullOrWhiteSpace(password) ||
            password.Length < 12 ||
            password.Length > 128)
        {
            throw new DomainException(
                "Password must contain 12 to 128 characters.");
        }
    }
}