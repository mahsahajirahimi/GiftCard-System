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

    protected override void OnModelCreating(
        ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.HasDefaultSchema(Schema);
    }
}