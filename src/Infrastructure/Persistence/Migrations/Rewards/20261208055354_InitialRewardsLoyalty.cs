using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GiftCard.Rewards.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialRewardsLoyalty : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "rewards");

            migrationBuilder.CreateTable(
                name: "loyalty_accounts",
                schema: "rewards",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    CustomerId = table.Column<Guid>(type: "uuid", nullable: false),
                    AvailablePoints = table.Column<int>(type: "integer", nullable: false),
                    ReservedPoints = table.Column<int>(type: "integer", nullable: false),
                    LifetimeEarnedPoints = table.Column<int>(type: "integer", nullable: false),
                    LifetimeRedeemedPoints = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_loyalty_accounts", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "loyalty_entries",
                schema: "rewards",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    OrderId = table.Column<Guid>(type: "uuid", nullable: false),
                    Type = table.Column<int>(type: "integer", nullable: false),
                    Status = table.Column<int>(type: "integer", nullable: false),
                    Points = table.Column<int>(type: "integer", nullable: false),
                    PaidAmountUsd = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                    LoyaltyAccountId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_loyalty_entries", x => x.Id);
                    table.ForeignKey(
                        name: "FK_loyalty_entries_loyalty_accounts_LoyaltyAccountId",
                        column: x => x.LoyaltyAccountId,
                        principalSchema: "rewards",
                        principalTable: "loyalty_accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_loyalty_accounts_CustomerId",
                schema: "rewards",
                table: "loyalty_accounts",
                column: "CustomerId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_loyalty_entries_LoyaltyAccountId",
                schema: "rewards",
                table: "loyalty_entries",
                column: "LoyaltyAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_loyalty_entries_OrderId_Type",
                schema: "rewards",
                table: "loyalty_entries",
                columns: new[] { "OrderId", "Type" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "loyalty_entries",
                schema: "rewards");

            migrationBuilder.DropTable(
                name: "loyalty_accounts",
                schema: "rewards");
        }
    }
}
