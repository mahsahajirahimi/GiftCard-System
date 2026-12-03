using GiftCard.Storefront.Application.Catalog.UseCases;
using GiftCard.Storefront.Domain.Catalog.Aggregates;
using GiftCard.Storefront.Infrastructure.Catalog;
using Xunit;

namespace GiftCard.Storefront.Application.Tests.Catalog;

public sealed class GetCatalogProductsUseCaseTests
{
    [Fact]
    public async Task GetActive_ShouldReturnOnlyActiveProducts()
    {
        var repository = new InMemoryGiftCardProductRepository();

        var active = GiftCardProduct.Create(
            "Active Card", 20m, 25m);

        var inactive = GiftCardProduct.Create(
            "Inactive Card", 30m, 30m);

        inactive.Deactivate();

        await repository.AddAsync(active);
        await repository.AddAsync(inactive);

        var useCase = new GetCatalogProductsUseCase(repository);

        var result = await useCase.GetActiveAsync();

        Assert.Single(result);
        Assert.Equal(active.Id, result[0].ProductId);
        Assert.True(result[0].IsActive);
    }

    [Fact]
    public async Task GetActive_ShouldReturnEmptyWhenCatalogIsEmpty()
    {
        var repository = new InMemoryGiftCardProductRepository();
        var useCase = new GetCatalogProductsUseCase(repository);

        var result = await useCase.GetActiveAsync();

        Assert.Empty(result);
    }

    [Fact]
    public async Task GetById_ShouldReturnActiveProduct()
    {
        var repository = new InMemoryGiftCardProductRepository();

        var product = GiftCardProduct.Create(
            "Steam Gift Card", 20m, 25m);

        await repository.AddAsync(product);

        var useCase = new GetCatalogProductsUseCase(repository);

        var result = await useCase.GetByIdAsync(product.Id);

        Assert.NotNull(result);
        Assert.Equal(product.Id, result.ProductId);
        Assert.Equal("Steam Gift Card", result.Name);
        Assert.Equal(20m, result.PriceUsd);
        Assert.Equal(25m, result.FaceValueUsd);
    }

    [Fact]
    public async Task GetById_ShouldHideInactiveProduct()
    {
        var repository = new InMemoryGiftCardProductRepository();

        var product = GiftCardProduct.Create(
            "Inactive Gift Card", 20m, 25m);

        product.Deactivate();

        await repository.AddAsync(product);

        var useCase = new GetCatalogProductsUseCase(repository);

        var result = await useCase.GetByIdAsync(product.Id);

        Assert.Null(result);
    }

    [Fact]
    public async Task GetById_ShouldReturnNullWhenProductDoesNotExist()
    {
        var repository = new InMemoryGiftCardProductRepository();
        var useCase = new GetCatalogProductsUseCase(repository);

        var result = await useCase.GetByIdAsync(Guid.NewGuid());

        Assert.Null(result);
    }
}