using GiftCard.Checkout.Domain.Ordering.Aggregates;
using GiftCard.Checkout.Domain.Ordering.Entities;
using GiftCard.Checkout.Domain.Ordering.Enums;
using GiftCard.Checkout.Infrastructure.Ordering;
using Xunit;

namespace GiftCard.Checkout.Infrastructure.Tests.Ordering;

public sealed class InMemoryOrderRepositoryTests
{
    private static Order CreateOrder()
    {
        return Order.Place(
            Guid.NewGuid(),
            new[]
            {
                new OrderItem(
                    Guid.NewGuid(),
                    "Digital Gift Card",
                    1,
                    25m,
                    25m)
            });
    }

    [Fact]
    public async Task Add_ShouldStoreOrder()
    {
        var repository = new InMemoryOrderRepository();
        var order = CreateOrder();

        await repository.AddAsync(order);

        var result = await repository.GetByIdAsync(order.Id);

        Assert.Same(order, result);
    }

    [Fact]
    public async Task Add_ShouldRejectDuplicateOrder()
    {
        var repository = new InMemoryOrderRepository();
        var order = CreateOrder();

        await repository.AddAsync(order);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => repository.AddAsync(order));
    }

    [Fact]
    public async Task Save_ShouldPreserveUpdatedStatus()
    {
        var repository = new InMemoryOrderRepository();
        var order = CreateOrder();

        await repository.AddAsync(order);

        order.MarkPaid();

        await repository.SaveAsync(order);

        var result = await repository.GetByIdAsync(order.Id);

        Assert.NotNull(result);
        Assert.Equal(OrderStatus.Paid, result.Status);
    }
}
