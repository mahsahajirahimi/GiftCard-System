using GiftCard.Storefront.Application.Catalog.UseCases;
using GiftCard.Storefront.Domain.Exceptions;
using GiftCard.Storefront.Infrastructure.Catalog;
using Xunit;

namespace GiftCard.Storefront.Application.Tests.Catalog;

public sealed class CatalogProductManagementTests
{
    private static (
        CatalogProductManagementUseCase Service,
        InMemoryGiftCardProductRepository Repository,
        InMemoryCatalogProductQueries Queries
    ) CreateSystem()
    {
        var repository = new InMemoryGiftCardProductRepository();

        return (
            new CatalogProductManagementUseCase(repository),
            repository,
            new InMemoryCatalogProductQueries(repository)
        );
    }

    [Fact]
    public async Task Create_ShouldPersistProduct()
    {
        var (service, repository, _) = CreateSystem();

        var created = await service.CreateAsync(
            "Steam Gift Card",
            20m,
            25m);

        var stored = await repository.GetByIdAsync(
            created.ProductId);

        Assert.NotNull(stored);
        Assert.Equal(created.ProductId, stored.Id);
        Assert.Equal(20m, stored.PriceUsd);
        Assert.Equal(25m, stored.FaceValueUsd);
        Assert.True(stored.IsActive);
    }

    [Fact]
    public async Task Create_ShouldRejectInvalidPrice()
    {
        var (service, _, _) = CreateSystem();

        await Assert.ThrowsAsync<DomainException>(
            () => service.CreateAsync(
                "Steam Gift Card",
                -5m,
                25m));
    }

    [Fact]
    public async Task ChangePrice_ShouldUpdateProduct()
    {
        var (service, _, queries) = CreateSystem();

        var created = await service.CreateAsync(
            "Gift Card", 20m, 25m);

        await service.ChangePriceAsync(
            created.ProductId, 22.50m);

        var result = await queries.GetByIdAsync(
            created.ProductId);

        Assert.NotNull(result);
        Assert.Equal(22.50m, result.PriceUsd);
        Assert.Equal(25m, result.FaceValueUsd);
    }

    [Fact]
    public async Task ChangePrice_ShouldRejectInvalidValue()
    {
        var (service, _, _) = CreateSystem();

        var created = await service.CreateAsync(
            "Gift Card", 20m, 25m);

        await Assert.ThrowsAsync<DomainException>(
            () => service.ChangePriceAsync(
                created.ProductId, 10.123m));

        var result = await service.GetByIdAsync(
            created.ProductId);

        Assert.NotNull(result);
        Assert.Equal(20m, result.PriceUsd);
    }

    [Fact]
    public async Task Rename_ShouldUpdateProductName()
    {
        var (service, _, _) = CreateSystem();

        var created = await service.CreateAsync(
            "Old Name", 20m, 25m);

        var updated = await service.RenameAsync(
            created.ProductId,
            "New Name");

        Assert.Equal("New Name", updated.Name);
    }

    [Fact]
    public async Task Deactivate_ShouldUpdateCatalogQueries()
    {
        var (service, _, queries) = CreateSystem();

        var created = await service.CreateAsync(
            "Gift Card", 20m, 25m);

        await service.SetActiveAsync(
            created.ProductId, false);

        var result = await queries.GetByIdAsync(
            created.ProductId);

        Assert.NotNull(result);
        Assert.False(result.IsActive);
    }

    [Fact]
    public async Task Activate_ShouldEnableProductAgain()
    {
        var (service, _, _) = CreateSystem();

        var created = await service.CreateAsync(
            "Gift Card", 20m, 25m);

        await service.SetActiveAsync(
            created.ProductId, false);

        var updated = await service.SetActiveAsync(
            created.ProductId, true);

        Assert.True(updated.IsActive);
    }

    [Fact]
    public async Task ChangePrice_ShouldRejectMissingProduct()
    {
        var (service, _, _) = CreateSystem();

        await Assert.ThrowsAsync<KeyNotFoundException>(
            () => service.ChangePriceAsync(
                Guid.NewGuid(), 30m));
    }

    [Fact]
    public async Task Queries_ShouldReturnNullForMissingProduct()
    {
        var (_, _, queries) = CreateSystem();

        var result = await queries.GetByIdAsync(
            Guid.NewGuid());

        Assert.Null(result);
    }

    [Fact]
    public async Task QuerySnapshot_ShouldNotChangeAfterPriceUpdate()
    {
        var (service, _, queries) = CreateSystem();

        var created = await service.CreateAsync(
            "Gift Card", 20m, 25m);

        var oldSnapshot = await queries.GetByIdAsync(
            created.ProductId);

        await service.ChangePriceAsync(
            created.ProductId, 30m);

        var newSnapshot = await queries.GetByIdAsync(
            created.ProductId);

        Assert.NotNull(oldSnapshot);
        Assert.NotNull(newSnapshot);

        Assert.Equal(20m, oldSnapshot.PriceUsd);
        Assert.Equal(30m, newSnapshot.PriceUsd);
    }
}