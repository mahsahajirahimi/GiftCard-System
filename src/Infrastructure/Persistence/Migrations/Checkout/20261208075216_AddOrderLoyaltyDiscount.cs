using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GiftCard.Checkout.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddOrderLoyaltyDiscount : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "LoyaltyDiscountUsd",
                schema: "checkout",
                table: "orders",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<int>(
                name: "LoyaltyPointsUsed",
                schema: "checkout",
                table: "orders",
                type: "integer",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "LoyaltyDiscountUsd",
                schema: "checkout",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "LoyaltyPointsUsed",
                schema: "checkout",
                table: "orders");
        }
    }
}
