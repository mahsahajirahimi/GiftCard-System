using GiftCard.Storefront.Domain.Identity.Aggregates;
using GiftCard.Storefront.Infrastructure.Identity;
using Xunit;

namespace GiftCard.Storefront.Application.Tests.Identity;

public sealed class IdentityInfrastructureTests
{
    [Fact]
    public async Task Repository_ShouldStoreAndRetrieveUser()
    {
        var repository = new InMemoryUserAccountRepository();

        var user = UserAccount.RegisterCustomer(
            "customer@example.com",
            "stored-password-hash");

        await repository.AddAsync(user);

        var result = await repository.GetByEmailAsync(
            "customer@example.com");

        Assert.Same(user, result);
    }

    [Fact]
    public async Task Repository_ShouldFindEmailCaseInsensitively()
    {
        var repository = new InMemoryUserAccountRepository();

        var user = UserAccount.RegisterCustomer(
            "customer@example.com",
            "stored-password-hash");

        await repository.AddAsync(user);

        var result = await repository.GetByEmailAsync(
            "CUSTOMER@EXAMPLE.COM");

        Assert.NotNull(result);
        Assert.Equal(user.Id, result.Id);
    }

    [Fact]
    public async Task Repository_ShouldRejectDuplicateEmail()
    {
        var repository = new InMemoryUserAccountRepository();

        var first = UserAccount.RegisterCustomer(
            "customer@example.com", "first-hash");

        var second = UserAccount.RegisterCustomer(
            "CUSTOMER@example.com", "second-hash");

        await repository.AddAsync(first);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => repository.AddAsync(second));
    }

    [Fact]
    public async Task Repository_ShouldReturnNullForUnknownEmail()
    {
        var repository = new InMemoryUserAccountRepository();

        var result = await repository.GetByEmailAsync(
            "unknown@example.com");

        Assert.Null(result);
    }

    [Fact]
    public void PasswordHasher_ShouldVerifyCorrectPassword()
    {
        var service = new IdentityPasswordHashService();

        const string password = "StrongPassword123!";

        var hash = service.Hash(password);

        Assert.NotEqual(password, hash);
        Assert.True(service.Verify(hash, password));
    }

    [Fact]
    public void PasswordHasher_ShouldRejectWrongPassword()
    {
        var service = new IdentityPasswordHashService();

        var hash = service.Hash("CorrectPassword123!");

        Assert.False(
            service.Verify(hash, "WrongPassword123!"));
    }

    [Fact]
    public void PasswordHasher_ShouldGenerateDifferentHashes()
    {
        var service = new IdentityPasswordHashService();

        var first = service.Hash("StrongPassword123!");
        var second = service.Hash("StrongPassword123!");

        Assert.NotEqual(first, second);

        Assert.True(service.Verify(
            first, "StrongPassword123!"));

        Assert.True(service.Verify(
            second, "StrongPassword123!"));
    }
}