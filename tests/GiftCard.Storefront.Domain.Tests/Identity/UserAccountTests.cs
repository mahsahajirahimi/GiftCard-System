using GiftCard.Storefront.Domain.Exceptions;
using GiftCard.Storefront.Domain.Identity.Aggregates;
using GiftCard.Storefront.Domain.Identity.Enums;
using Xunit;

namespace GiftCard.Storefront.Domain.Tests.Identity;

public sealed class UserAccountTests
{
    [Fact]
    public void RegisterCustomer_ShouldCreateCustomer()
    {
        var user = UserAccount.RegisterCustomer(
            "customer@example.com",
            "stored-password-hash");

        Assert.NotEqual(Guid.Empty, user.Id);
        Assert.Equal(UserRole.Customer, user.Role);
        Assert.Equal(
            "customer@example.com", user.Email);
        Assert.Equal(
            "stored-password-hash", user.PasswordHash);
    }

    [Fact]
    public void RegisterCustomer_ShouldNormalizeEmail()
    {
        var user = UserAccount.RegisterCustomer(
            "  Customer@Example.COM  ",
            "stored-password-hash");

        Assert.Equal(
            "customer@example.com", user.Email);
    }

    [Fact]
    public void ProvisionAdmin_ShouldAssignAdminRole()
    {
        var admin = UserAccount.ProvisionAdmin(
            "admin@example.com",
            "stored-password-hash");

        Assert.Equal(UserRole.Admin, admin.Role);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("invalid-email")]
    public void RegisterCustomer_ShouldRejectInvalidEmail(
        string email)
    {
        Assert.Throws<DomainException>(() =>
            UserAccount.RegisterCustomer(
                email, "stored-password-hash"));
    }

    [Fact]
    public void RegisterCustomer_ShouldRejectEmptyHash()
    {
        Assert.Throws<DomainException>(() =>
            UserAccount.RegisterCustomer(
                "customer@example.com", ""));
    }
}