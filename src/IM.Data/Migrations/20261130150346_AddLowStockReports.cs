using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IM.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddLowStockReports : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "LowStockReports",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LowStockReports", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "LowStockReportItems",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ReportId = table.Column<Guid>(type: "uuid", nullable: false),
                    Sku = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    ProductName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Stock = table.Column<long>(type: "bigint", nullable: false),
                    MinimumStock = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LowStockReportItems", x => x.Id);
                    table.ForeignKey(
                        name: "FK_LowStockReportItems_LowStockReports_ReportId",
                        column: x => x.ReportId,
                        principalTable: "LowStockReports",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_LowStockReportItems_ReportId",
                table: "LowStockReportItems",
                column: "ReportId");

            migrationBuilder.CreateIndex(
                name: "IX_LowStockReports_CreatedAt",
                table: "LowStockReports",
                column: "CreatedAt");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "LowStockReportItems");

            migrationBuilder.DropTable(
                name: "LowStockReports");
        }
    }
}
