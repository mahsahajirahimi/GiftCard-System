using GiftCard.Checkout.Application.Ordering.Abstractions;
using GiftCard.Checkout.Application.Ordering.Models;
using GiftCard.Checkout.Application.Ordering.UseCases;
using GiftCard.Checkout.Domain.Exceptions;
using GiftCard.Checkout.Domain.Ordering.Aggregates;
using GiftCard.Checkout.Domain.Ordering.Enums;
using Xunit;

namespace GiftCard.Checkout.Application.Tests.Ordering;

public sealed class PlaceOrderUseCaseTests
{
    private static readonly Guid ProductId = Guid.NewGuid();

    private static CatalogProductSnapshot Product(
        decimal price = 25m,
        bool isActive = true)
    {
        return new CatalogProductSnapshot(
            ProductId,
            "Gift Card",
            price,
            25m,
            isActive);
    }

    private static PlaceOrderCommand Command(
        int quantity = 1)
    {
        return new PlaceOrderCommand(
            Guid.NewGuid(),
            new[] { new PlaceOrderLine(ProductId, quantity) });
    }

    [Fact]
    public async Task Place_ShouldCreateAndSaveOrder()
    {
        var catalog = new FakeCatalog(Product());
        var repository = new FakeOrders();
        var useCase = new PlaceOrderUseCase(catalog, repository);

        var order = await useCase.ExecuteAsync(Command(2));

        Assert.Equal(OrderStatus.PendingPayment, order.Status);
        Assert.Equal(50m, order.TotalUsd);
        Assert.Single(repository.Orders);
        Assert.Same(order, repository.Orders[0]);
    }

    [Fact]
    public async Task Place_ShouldPreservePriceSnapshot()
    {
        var catalog = new FakeCatalog(Product(25m));
        var repository = new FakeOrders();
        var useCase = new PlaceOrderUseCase(catalog, repository);

        var order = await useCase.ExecuteAsync(Command());

        catalog.SetProduct(Product(40m));

        Assert.Equal(25m, order.Items[0].UnitPriceUsd);
        Assert.Equal(25m, order.TotalUsd);
    }

    [Fact]
    public async Task Place_ShouldRejectInactiveProduct()
    {
        var catalog = new FakeCatalog(Product(isActive: false));
        var repository = new FakeOrders();
        var useCase = new PlaceOrderUseCase(catalog, repository);

        await Assert.ThrowsAsync<DomainException>(
            () => useCase.ExecuteAsync(Command()));

        Assert.Empty(repository.Orders);
    }

    [Fact]
    public async Task Place_ShouldRejectMissingProduct()
    {
        var catalog = new FakeCatalog();
        var repository = new FakeOrders();
        var useCase = new PlaceOrderUseCase(catalog, repository);

        await Assert.ThrowsAsync<DomainException>(
            () => useCase.ExecuteAsync(Command()));

        Assert.Empty(repository.Orders);
    }

    [Fact]
    public async Task Place_ShouldRejectEmptyOrder()
    {
        var catalog = new FakeCatalog(Product());
        var repository = new FakeOrders();
        var useCase = new PlaceOrderUseCase(catalog, repository);

        var command = new PlaceOrderCommand(
            Guid.NewGuid(),
            Array.Empty<PlaceOrderLine>());

        await Assert.ThrowsAsync<DomainException>(
            () => useCase.ExecuteAsync(command));

        Assert.Empty(repository.Orders);
    }

    [Fact]
    public async Task Place_ShouldRejectInvalidQuantity()
    {
        var catalog = new FakeCatalog(Product());
        var repository = new FakeOrders();
        var useCase = new PlaceOrderUseCase(catalog, repository);

        await Assert.ThrowsAsync<DomainException>(
            () => useCase.ExecuteAsync(Command(0)));

        Assert.Empty(repository.Orders);
    }

    private sealed class FakeCatalog : ICatalogProductReader
    {
        private readonly Dictionary<Guid, CatalogProductSnapshot>
            _products = new();

        public FakeCatalog(params CatalogProductSnapshot[] products)
        {
            foreach (var product in products)
                SetProduct(product);
        }

        public void SetProduct(CatalogProductSnapshot product)
        {
            _products[product.ProductId] = product;
        }

        public Task<CatalogProductSnapshot?> GetByIdAsync(
            Guid productId,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult<CatalogProductSnapshot?>(
                _products.GetValueOrDefault(productId));
        }
    }

    private sealed class FakeOrders : IOrderRepository
    {
        public List<Order> Orders { get; } = new();

        public Task AddAsync(
            Order order,
            CancellationToken cancellationToken = default)
        {
            Orders.Add(order);
            return Task.CompletedTask;
        }

        public Task<Order?> GetByIdAsync(
            Guid orderId,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult(
                Orders.FirstOrDefault(x => x.Id == orderId));
        }

        public Task SaveAsync(
            Order order,
            CancellationToken cancellationToken = default)
        {
            return Task.CompletedTask;
        }
    }
}