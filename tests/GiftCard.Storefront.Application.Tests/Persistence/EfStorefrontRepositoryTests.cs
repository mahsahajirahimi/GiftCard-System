using GiftCard.Storefront.Domain.Catalog.Aggregates;
using GiftCard.Storefront.Domain.Identity.Aggregates;
using GiftCard.Storefront.Domain.Identity.Enums;
using GiftCard.Storefront.Infrastructure.Catalog;
using GiftCard.Storefront.Infrastructure.Identity;
using GiftCard.Storefront.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace GiftCard.Storefront.Application.Tests.Persistence;

public sealed class EfStorefrontRepositoryTests
{
    [Fact]
    public async Task Product_ShouldSurviveDbContextRecreation()
    {
        await using var connection =
            new SqliteConnection("Data Source=:memory:");

        await connection.OpenAsync();

        var options =
            new DbContextOptionsBuilder<StorefrontDbContext>()
                .UseSqlite(connection)
                .Options;

        Guid productId;

        await using (var db = new StorefrontDbContext(options))
        {
            await db.Database.EnsureCreatedAsync();

            var repository =
                new EfGiftCardProductRepository(db);

            var product = GiftCardProduct.Create(
                "Steam Gift Card",
                20m,
                25m);

            productId = product.Id;

            await repository.AddAsync(product);
        }

        await using (var db = new StorefrontDbContext(options))
        {
            var repository =
                new EfGiftCardProductRepository(db);

            var product = await repository.GetByIdAsync(
                productId);

            Assert.NotNull(product);
            Assert.Equal(20m, product.PriceUsd);
            Assert.Equal(25m, product.FaceValueUsd);

            product.ChangePrice(22.50m);
            product.Deactivate();

            await repository.SaveAsync(product);
        }

        await using (var db = new StorefrontDbContext(options))
        {
            var repository =
                new EfGiftCardProductRepository(db);

            var product = await repository.GetByIdAsync(
                productId);

            Assert.NotNull(product);
            Assert.Equal(22.50m, product.PriceUsd);
            Assert.False(product.IsActive);
        }
    }

    [Fact]
    public async Task User_ShouldSurviveDbContextRecreation()
    {
        await using var connection =
            new SqliteConnection("Data Source=:memory:");

        await connection.OpenAsync();

        var options =
            new DbContextOptionsBuilder<StorefrontDbContext>()
                .UseSqlite(connection)
                .Options;

        Guid userId;

        await using (var db = new StorefrontDbContext(options))
        {
            await db.Database.EnsureCreatedAsync();

            var repository = new EfUserAccountRepository(db);

            var user = UserAccount.RegisterCustomer(
                "Customer@Example.com",
                "stored-password-hash");

            userId = user.Id;

            await repository.AddAsync(user);
        }

        await using (var db = new StorefrontDbContext(options))
        {
            var repository = new EfUserAccountRepository(db);

            var user = await repository.GetByEmailAsync(
                "customer@example.com");

            Assert.NotNull(user);
            Assert.Equal(userId, user.Id);
            Assert.Equal(
                "customer@example.com",
                user.Email);
            Assert.Equal(UserRole.Customer, user.Role);
            Assert.Equal(
                "stored-password-hash",
                user.PasswordHash);
        }
    }
}