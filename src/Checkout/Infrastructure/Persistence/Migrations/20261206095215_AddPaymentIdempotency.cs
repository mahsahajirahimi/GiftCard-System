using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GiftCard.Checkout.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPaymentIdempotency : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_payments_OrderId",
                schema: "checkout",
                table: "payments");

            migrationBuilder.AddColumn<string>(
                name: "IdempotencyKey",
                schema: "checkout",
                table: "payments",
                type: "character varying(128)",
                maxLength: 128,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_payments_OrderId",
                schema: "checkout",
                table: "payments",
                column: "OrderId",
                unique: true,
                filter: "\"Status\" = 'Pending'");

            migrationBuilder.CreateIndex(
                name: "IX_payments_OrderId_IdempotencyKey",
                schema: "checkout",
                table: "payments",
                columns: new[] { "OrderId", "IdempotencyKey" },
                unique: true,
                filter: "\"IdempotencyKey\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_payments_OrderId_Status",
                schema: "checkout",
                table: "payments",
                columns: new[] { "OrderId", "Status" },
                unique: true,
                filter: "\"Status\" = 'Succeeded'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_payments_OrderId",
                schema: "checkout",
                table: "payments");

            migrationBuilder.DropIndex(
                name: "IX_payments_OrderId_IdempotencyKey",
                schema: "checkout",
                table: "payments");

            migrationBuilder.DropIndex(
                name: "IX_payments_OrderId_Status",
                schema: "checkout",
                table: "payments");

            migrationBuilder.DropColumn(
                name: "IdempotencyKey",
                schema: "checkout",
                table: "payments");

            migrationBuilder.CreateIndex(
                name: "IX_payments_OrderId",
                schema: "checkout",
                table: "payments",
                column: "OrderId");
        }
    }
}
