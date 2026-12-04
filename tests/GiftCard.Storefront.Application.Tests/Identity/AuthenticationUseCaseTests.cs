using GiftCard.Storefront.Application.Identity.Abstractions;
using GiftCard.Storefront.Application.Identity.Contracts;
using GiftCard.Storefront.Application.Identity.UseCases;
using GiftCard.Storefront.Domain.Exceptions;
using GiftCard.Storefront.Domain.Identity.Aggregates;
using GiftCard.Storefront.Domain.Identity.Enums;
using GiftCard.Storefront.Infrastructure.Identity;
using Xunit;

namespace GiftCard.Storefront.Application.Tests.Identity;

public sealed class AuthenticationUseCaseTests
{
    private sealed class FakeTokenIssuer : IAccessTokenIssuer
    {
        public AccessToken Issue(UserAccount user)
        {
            return new AccessToken(
                $"test-token-{user.Role}",
                DateTimeOffset.UtcNow.AddMinutes(30));
        }
    }

    private static (
        AuthenticationUseCase Auth,
        InMemoryUserAccountRepository Users,
        IdentityPasswordHashService Passwords
    ) CreateSystem()
    {
        var users = new InMemoryUserAccountRepository();
        var passwords = new IdentityPasswordHashService();

        return (
            new AuthenticationUseCase(
                users,
                passwords,
                new FakeTokenIssuer()),
            users,
            passwords);
    }

    [Fact]
    public async Task Register_ShouldCreateCustomerWithHashedPassword()
    {
        var (auth, users, passwords) = CreateSystem();

        var id = await auth.RegisterAsync(
            "Customer@example.com",
            "StrongPassword123!");

        var user = await users.GetByEmailAsync(
            "customer@example.com");

        Assert.NotNull(user);
        Assert.Equal(id, user.Id);
        Assert.Equal(UserRole.Customer, user.Role);
        Assert.NotEqual("StrongPassword123!", user.PasswordHash);

        Assert.True(passwords.Verify(
            user.PasswordHash,
            "StrongPassword123!"));
    }

    [Fact]
    public async Task Register_ShouldRejectWeakPassword()
    {
        var (auth, _, _) = CreateSystem();

        await Assert.ThrowsAsync<DomainException>(
            () => auth.RegisterAsync(
                "customer@example.com",
                "short"));
    }

    [Fact]
    public async Task Register_ShouldRejectDuplicateEmail()
    {
        var (auth, _, _) = CreateSystem();

        await auth.RegisterAsync(
            "Customer@example.com",
            "StrongPassword123!");

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => auth.RegisterAsync(
                "customer@example.com",
                "AnotherPassword123!"));
    }

    [Fact]
    public async Task Login_ShouldReturnTokenForValidCredentials()
    {
        var (auth, _, _) = CreateSystem();

        await auth.RegisterAsync(
            "customer@example.com",
            "StrongPassword123!");

        var result = await auth.LoginAsync(
            "customer@example.com",
            "StrongPassword123!");

        Assert.NotNull(result);
        Assert.Equal("test-token-Customer", result.Token);
    }

    [Fact]
    public async Task Login_ShouldRejectWrongPassword()
    {
        var (auth, _, _) = CreateSystem();

        await auth.RegisterAsync(
            "customer@example.com",
            "StrongPassword123!");

        var result = await auth.LoginAsync(
            "customer@example.com",
            "WrongPassword123!");

        Assert.Null(result);
    }

    [Fact]
    public async Task Login_ShouldRejectUnknownEmail()
    {
        var (auth, _, _) = CreateSystem();

        var result = await auth.LoginAsync(
            "unknown@example.com",
            "StrongPassword123!");

        Assert.Null(result);
    }

    [Fact]
    public async Task ProvisionAdmin_ShouldAssignAdminRole()
    {
        var (auth, users, _) = CreateSystem();

        await auth.ProvisionAdminAsync(
            "admin@example.com",
            "StrongAdminPassword123!");

        var user = await users.GetByEmailAsync(
            "admin@example.com");

        Assert.NotNull(user);
        Assert.Equal(UserRole.Admin, user.Role);
    }
}