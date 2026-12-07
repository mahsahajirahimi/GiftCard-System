using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GiftCard.Checkout.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddIssuedGiftCards : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "issued_gift_cards",
                schema: "checkout",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    OrderId = table.Column<Guid>(type: "uuid", nullable: false),
                    OrderItemId = table.Column<Guid>(type: "uuid", nullable: false),
                    UnitNumber = table.Column<int>(type: "integer", nullable: false),
                    Code = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    FaceValueUsd = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    Status = table.Column<int>(type: "integer", nullable: false),
                    IssuedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ExpiresAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    DeliveredAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_issued_gift_cards", x => x.Id);
                    table.ForeignKey(
                        name: "FK_issued_gift_cards_order_items_OrderItemId",
                        column: x => x.OrderItemId,
                        principalSchema: "checkout",
                        principalTable: "order_items",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_issued_gift_cards_orders_OrderId",
                        column: x => x.OrderId,
                        principalSchema: "checkout",
                        principalTable: "orders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_issued_gift_cards_Code",
                schema: "checkout",
                table: "issued_gift_cards",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_issued_gift_cards_OrderId",
                schema: "checkout",
                table: "issued_gift_cards",
                column: "OrderId");

            migrationBuilder.CreateIndex(
                name: "IX_issued_gift_cards_OrderItemId_UnitNumber",
                schema: "checkout",
                table: "issued_gift_cards",
                columns: new[] { "OrderItemId", "UnitNumber" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "issued_gift_cards",
                schema: "checkout");
        }
    }
}
