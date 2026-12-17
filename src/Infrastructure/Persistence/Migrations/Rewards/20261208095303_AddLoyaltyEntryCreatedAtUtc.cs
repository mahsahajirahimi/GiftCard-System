using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GiftCard.Rewards.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddLoyaltyEntryCreatedAtUtc : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_loyalty_entries_LoyaltyAccountId",
                schema: "rewards",
                table: "loyalty_entries");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "CreatedAtUtc",
                schema: "rewards",
                table: "loyalty_entries",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_loyalty_entries_LoyaltyAccountId_CreatedAtUtc_Id",
                schema: "rewards",
                table: "loyalty_entries",
                columns: new[] { "LoyaltyAccountId", "CreatedAtUtc", "Id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_loyalty_entries_LoyaltyAccountId_CreatedAtUtc_Id",
                schema: "rewards",
                table: "loyalty_entries");

            migrationBuilder.DropColumn(
                name: "CreatedAtUtc",
                schema: "rewards",
                table: "loyalty_entries");

            migrationBuilder.CreateIndex(
                name: "IX_loyalty_entries_LoyaltyAccountId",
                schema: "rewards",
                table: "loyalty_entries",
                column: "LoyaltyAccountId");
        }
    }
}
