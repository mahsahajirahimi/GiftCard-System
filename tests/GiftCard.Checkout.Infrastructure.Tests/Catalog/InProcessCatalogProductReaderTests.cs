using GiftCard.Checkout.Infrastructure.Catalog;
using GiftCard.Storefront.Application.Catalog.Contracts;
using Xunit;

namespace GiftCard.Checkout.Infrastructure.Tests.Catalog;

public sealed class InProcessCatalogProductReaderTests
{
    [Fact]
    public async Task GetById_ShouldMapProductCorrectly()
    {
        var productId = Guid.NewGuid();

        var catalog = new FakeCatalog
        {
            Product = new CatalogProductDetails(
                productId,
                "Amazon Gift Card",
                25m,
                25m,
                true)
        };

        var reader = new InProcessCatalogProductReader(catalog);

        var result = await reader.GetByIdAsync(productId);

        Assert.NotNull(result);
        Assert.Equal(productId, result.ProductId);
        Assert.Equal("Amazon Gift Card", result.Name);
        Assert.Equal(25m, result.PriceUsd);
        Assert.Equal(25m, result.FaceValueUsd);
        Assert.True(result.IsActive);
    }

    [Fact]
    public async Task GetById_ShouldReturnNullForMissingProduct()
    {
        var catalog = new FakeCatalog();
        var reader = new InProcessCatalogProductReader(catalog);

        var result = await reader.GetByIdAsync(Guid.NewGuid());

        Assert.Null(result);
    }

    [Fact]
    public async Task GetById_ShouldPreserveInactiveStatus()
    {
        var productId = Guid.NewGuid();

        var catalog = new FakeCatalog
        {
            Product = new CatalogProductDetails(
                productId,
                "Inactive Card",
                10m,
                10m,
                false)
        };

        var reader = new InProcessCatalogProductReader(catalog);

        var result = await reader.GetByIdAsync(productId);

        Assert.NotNull(result);
        Assert.False(result.IsActive);
    }

    private sealed class FakeCatalog : ICatalogProductQueries
    {
        public CatalogProductDetails? Product { get; set; }

        public Task<CatalogProductDetails?> GetByIdAsync(
            Guid productId,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult(
                Product?.ProductId == productId
                    ? Product
                    : null);
        }
    }
}