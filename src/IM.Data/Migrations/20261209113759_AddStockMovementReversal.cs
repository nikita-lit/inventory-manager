using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IM.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddStockMovementReversal : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "ReversedMovementId",
                table: "StockMovements",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_StockMovements_ReversedMovementId",
                table: "StockMovements",
                column: "ReversedMovementId",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_StockMovements_StockMovements_ReversedMovementId",
                table: "StockMovements",
                column: "ReversedMovementId",
                principalTable: "StockMovements",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_StockMovements_StockMovements_ReversedMovementId",
                table: "StockMovements");

            migrationBuilder.DropIndex(
                name: "IX_StockMovements_ReversedMovementId",
                table: "StockMovements");

            migrationBuilder.DropColumn(
                name: "ReversedMovementId",
                table: "StockMovements");
        }
    }
}
