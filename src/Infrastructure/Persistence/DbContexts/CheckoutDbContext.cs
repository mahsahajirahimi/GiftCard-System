using GiftCard.Checkout.Domain.Cart.Aggregates;
using GiftCard.Checkout.Domain.Cart.Entities;
using GiftCard.Checkout.Domain.GiftCards.Aggregates;
using GiftCard.Checkout.Domain.Ordering.Aggregates;
using GiftCard.Checkout.Domain.Ordering.Entities;
using GiftCard.Checkout.Domain.Payments.Aggregates;
using GiftCard.Checkout.Infrastructure.Payments;
using GiftCard.Checkout.Infrastructure.Ordering;
using Microsoft.EntityFrameworkCore;

namespace GiftCard.Checkout.Infrastructure.Persistence;

public sealed class CheckoutDbContext : DbContext
{
    public const string Schema = "checkout";

    public CheckoutDbContext(
        DbContextOptions<CheckoutDbContext> options)
        : base(options)
    {
    }

    public DbSet<Order> Orders => Set<Order>();

    public DbSet<OrderItem> OrderItems => Set<OrderItem>();

    public DbSet<Payment> Payments => Set<Payment>();

    public DbSet<ShoppingCart> ShoppingCarts =>
        Set<ShoppingCart>();

    public DbSet<ShoppingCartItem> ShoppingCartItems =>
        Set<ShoppingCartItem>();

    public DbSet<IssuedGiftCard> IssuedGiftCards =>
        Set<IssuedGiftCard>();

    public DbSet<RewardEarningOutboxMessage> RewardEarningOutboxMessages =>
        Set<RewardEarningOutboxMessage>();
    
    public DbSet<RewardRedemptionReleaseOutboxMessage>
        RewardRedemptionReleaseOutboxMessages =>
            Set<RewardRedemptionReleaseOutboxMessage>();

    protected override void OnModelCreating(
        ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.HasDefaultSchema(Schema);

        modelBuilder.ApplyConfigurationsFromAssembly(
            typeof(CheckoutDbContext).Assembly,
            type => type.Namespace?.StartsWith(
                "GiftCard.Checkout.Infrastructure.",
                StringComparison.Ordinal) == true);
    }
}