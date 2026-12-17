using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GiftCard.Checkout.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddLoyaltyPointsUsedToRewardOutbox : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "LoyaltyPointsUsed",
                schema: "checkout",
                table: "reward_earning_outbox",
                type: "integer",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "LoyaltyPointsUsed",
                schema: "checkout",
                table: "reward_earning_outbox");
        }
    }
}
