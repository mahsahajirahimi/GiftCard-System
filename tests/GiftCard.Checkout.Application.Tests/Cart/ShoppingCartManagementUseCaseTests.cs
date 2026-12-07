using GiftCard.Checkout.Application.Cart.Abstractions;
using GiftCard.Checkout.Application.Cart.UseCases;
using GiftCard.Checkout.Application.Ordering.Abstractions;
using GiftCard.Checkout.Application.Ordering.Models;
using GiftCard.Checkout.Domain.Cart.Aggregates;
using GiftCard.Checkout.Domain.Exceptions;

namespace GiftCard.Checkout.Application.Tests.Cart;

public sealed class ShoppingCartManagementUseCaseTests
{
    [Fact]
    public async Task AddItem_ShouldCreateCart()
    {
        var customerId = Guid.NewGuid();
        var productId = Guid.NewGuid();

        var repository = new FakeCartRepository();
        var catalog = new FakeCatalog(productId);
        var useCase = new ShoppingCartManagementUseCase(
            repository,
            catalog);

        var cart = await useCase.AddItemAsync(
            customerId,
            productId,
            2);

        Assert.Equal(customerId, cart.CustomerId);
        Assert.Equal(2, Assert.Single(cart.Items).Quantity);

        var saved = await repository.GetByCustomerIdAsync(
            customerId);

        Assert.Same(cart, saved);
    }

    [Fact]
    public async Task AddSameProduct_ShouldIncreaseQuantity()
    {
        var customerId = Guid.NewGuid();
        var productId = Guid.NewGuid();

        var useCase = new ShoppingCartManagementUseCase(
            new FakeCartRepository(),
            new FakeCatalog(productId));

        await useCase.AddItemAsync(customerId, productId, 2);

        var cart = await useCase.AddItemAsync(
            customerId,
            productId,
            3);

        Assert.Single(cart.Items);
        Assert.Equal(5, cart.Items.Single().Quantity);
    }

    [Fact]
    public async Task AddUnavailableProduct_ShouldFail()
    {
        var useCase = new ShoppingCartManagementUseCase(
            new FakeCartRepository(),
            new FakeCatalog(Guid.NewGuid()));

        await Assert.ThrowsAsync<DomainException>(
            () => useCase.AddItemAsync(
                Guid.NewGuid(),
                Guid.NewGuid(),
                1));
    }

    [Fact]
    public async Task AddInactiveProduct_ShouldFail()
    {
        var productId = Guid.NewGuid();

        var useCase = new ShoppingCartManagementUseCase(
            new FakeCartRepository(),
            new FakeCatalog(productId, false));

        await Assert.ThrowsAsync<DomainException>(
            () => useCase.AddItemAsync(
                Guid.NewGuid(),
                productId,
                1));
    }

    [Fact]
    public async Task UpdateQuantity_ShouldPersistNewQuantity()
    {
        var customerId = Guid.NewGuid();
        var productId = Guid.NewGuid();

        var useCase = new ShoppingCartManagementUseCase(
            new FakeCartRepository(),
            new FakeCatalog(productId));

        await useCase.AddItemAsync(customerId, productId, 2);

        var cart = await useCase.UpdateQuantityAsync(
            customerId,
            productId,
            5);

        Assert.Equal(5, cart.Items.Single().Quantity);
    }

    [Fact]
    public async Task RemoveItem_ShouldRemoveProduct()
    {
        var customerId = Guid.NewGuid();
        var productId = Guid.NewGuid();

        var useCase = new ShoppingCartManagementUseCase(
            new FakeCartRepository(),
            new FakeCatalog(productId));

        await useCase.AddItemAsync(customerId, productId, 2);

        var removed = await useCase.RemoveItemAsync(
            customerId,
            productId);

        var cart = await useCase.GetAsync(customerId);

        Assert.True(removed);
        Assert.NotNull(cart);
        Assert.True(cart.IsEmpty);
    }

    [Fact]
    public async Task GetCart_WhenMissing_ShouldReturnNull()
    {
        var useCase = new ShoppingCartManagementUseCase(
            new FakeCartRepository(),
            new FakeCatalog(Guid.NewGuid()));

        var cart = await useCase.GetAsync(Guid.NewGuid());

        Assert.Null(cart);
    }

    private sealed class FakeCatalog : ICatalogProductReader
    {
        private readonly Guid _productId;
        private readonly bool _active;

        public FakeCatalog(
            Guid productId,
            bool active = true)
        {
            _productId = productId;
            _active = active;
        }

        public Task<CatalogProductSnapshot?> GetByIdAsync(
            Guid productId,
            CancellationToken cancellationToken = default)
        {
            if (productId != _productId)
            {
                return Task.FromResult<CatalogProductSnapshot?>(
                    null);
            }

            return Task.FromResult<CatalogProductSnapshot?>(
                new CatalogProductSnapshot(
                    productId,
                    "Digital Gift Card",
                    25m,
                    25m,
                    _active));
        }
    }

    private sealed class FakeCartRepository : IShoppingCartRepository
    {
        private readonly Dictionary<Guid, ShoppingCart> _carts = new();

        public Task<ShoppingCart?> GetByCustomerIdAsync(
            Guid customerId,
            CancellationToken cancellationToken = default)
        {
            _carts.TryGetValue(customerId, out var cart);

            return Task.FromResult(cart);
        }

        public Task AddAsync(
            ShoppingCart cart,
            CancellationToken cancellationToken = default)
        {
            _carts.Add(cart.CustomerId, cart);

            return Task.CompletedTask;
        }

        public Task SaveAsync(
            ShoppingCart cart,
            CancellationToken cancellationToken = default)
        {
            if (!_carts.TryGetValue(
                    cart.CustomerId,
                    out var existing) ||
                !ReferenceEquals(existing, cart))
            {
                throw new InvalidOperationException(
                    "Cart not found.");
            }

            return Task.CompletedTask;
        }
    }
}