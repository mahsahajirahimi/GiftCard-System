using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GiftCard.Checkout.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddRewardRedemptionReleaseOutbox : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "reward_redemption_release_outbox",
                schema: "checkout",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    OrderId = table.Column<Guid>(type: "uuid", nullable: false),
                    CustomerId = table.Column<Guid>(type: "uuid", nullable: false),
                    Points = table.Column<int>(type: "integer", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ProcessedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_reward_redemption_release_outbox", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_reward_redemption_release_outbox_OrderId",
                schema: "checkout",
                table: "reward_redemption_release_outbox",
                column: "OrderId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_reward_redemption_release_outbox_ProcessedAtUtc",
                schema: "checkout",
                table: "reward_redemption_release_outbox",
                column: "ProcessedAtUtc");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "reward_redemption_release_outbox",
                schema: "checkout");
        }
    }
}
