using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SOPDB.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class WarehouseProductShelfSalesGoodsIssue20260827 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Shelf",
                table: "StockLedgerEntries",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Shelf",
                table: "StockBalances",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Shelf",
                table: "PurchaseReceiptLines",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "SalesGoodsIssues",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SalesOrderId = table.Column<Guid>(type: "uuid", nullable: false),
                    CustomerId = table.Column<Guid>(type: "uuid", nullable: false),
                    Number = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    IssueDate = table.Column<DateOnly>(type: "date", nullable: false),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    IdempotencyKey = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    Note = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uuid", nullable: false),
                    PostedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    PostedBy = table.Column<Guid>(type: "uuid", nullable: false),
                    Version = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SalesGoodsIssues", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SalesGoodsIssues_BusinessPartners_CustomerId",
                        column: x => x.CustomerId,
                        principalTable: "BusinessPartners",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SalesGoodsIssues_SalesOrders_SalesOrderId",
                        column: x => x.SalesOrderId,
                        principalTable: "SalesOrders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SalesGoodsIssues_Users_CreatedBy",
                        column: x => x.CreatedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SalesGoodsIssues_Users_PostedBy",
                        column: x => x.PostedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "WarehouseProductLocations",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    WarehouseId = table.Column<Guid>(type: "uuid", nullable: false),
                    ProductId = table.Column<Guid>(type: "uuid", nullable: false),
                    Shelf = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    IsDefaultReceipt = table.Column<bool>(type: "boolean", nullable: false),
                    IsDefaultIssue = table.Column<bool>(type: "boolean", nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    Version = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WarehouseProductLocations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_WarehouseProductLocations_Products_ProductId",
                        column: x => x.ProductId,
                        principalTable: "Products",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WarehouseProductLocations_Users_UpdatedBy",
                        column: x => x.UpdatedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WarehouseProductLocations_Warehouses_WarehouseId",
                        column: x => x.WarehouseId,
                        principalTable: "Warehouses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SalesGoodsIssueLines",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SalesGoodsIssueId = table.Column<Guid>(type: "uuid", nullable: false),
                    SalesOrderLineId = table.Column<Guid>(type: "uuid", nullable: false),
                    ProductId = table.Column<Guid>(type: "uuid", nullable: false),
                    WarehouseId = table.Column<Guid>(type: "uuid", nullable: false),
                    LineNumber = table.Column<int>(type: "integer", nullable: false),
                    Uom = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    Shelf = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Quantity = table.Column<decimal>(type: "numeric(19,6)", precision: 19, scale: 6, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SalesGoodsIssueLines", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SalesGoodsIssueLines_Products_ProductId",
                        column: x => x.ProductId,
                        principalTable: "Products",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SalesGoodsIssueLines_SalesGoodsIssues_SalesGoodsIssueId",
                        column: x => x.SalesGoodsIssueId,
                        principalTable: "SalesGoodsIssues",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_SalesGoodsIssueLines_SalesOrderLines_SalesOrderLineId",
                        column: x => x.SalesOrderLineId,
                        principalTable: "SalesOrderLines",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SalesGoodsIssueLines_Warehouses_WarehouseId",
                        column: x => x.WarehouseId,
                        principalTable: "Warehouses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_SalesGoodsIssueLines_ProductId",
                table: "SalesGoodsIssueLines",
                column: "ProductId");

            migrationBuilder.CreateIndex(
                name: "IX_SalesGoodsIssueLines_SalesGoodsIssueId_LineNumber",
                table: "SalesGoodsIssueLines",
                columns: new[] { "SalesGoodsIssueId", "LineNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SalesGoodsIssueLines_SalesOrderLineId",
                table: "SalesGoodsIssueLines",
                column: "SalesOrderLineId");

            migrationBuilder.CreateIndex(
                name: "IX_SalesGoodsIssueLines_WarehouseId",
                table: "SalesGoodsIssueLines",
                column: "WarehouseId");

            migrationBuilder.CreateIndex(
                name: "IX_SalesGoodsIssues_CreatedBy",
                table: "SalesGoodsIssues",
                column: "CreatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_SalesGoodsIssues_CustomerId",
                table: "SalesGoodsIssues",
                column: "CustomerId");

            migrationBuilder.CreateIndex(
                name: "IX_SalesGoodsIssues_IdempotencyKey",
                table: "SalesGoodsIssues",
                column: "IdempotencyKey",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SalesGoodsIssues_Number",
                table: "SalesGoodsIssues",
                column: "Number",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SalesGoodsIssues_PostedBy",
                table: "SalesGoodsIssues",
                column: "PostedBy");

            migrationBuilder.CreateIndex(
                name: "IX_SalesGoodsIssues_SalesOrderId_IssueDate",
                table: "SalesGoodsIssues",
                columns: new[] { "SalesOrderId", "IssueDate" });

            migrationBuilder.CreateIndex(
                name: "IX_WarehouseProductLocations_ProductId",
                table: "WarehouseProductLocations",
                column: "ProductId");

            migrationBuilder.CreateIndex(
                name: "IX_WarehouseProductLocations_UpdatedBy",
                table: "WarehouseProductLocations",
                column: "UpdatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_WarehouseProductLocations_WarehouseId_ProductId",
                table: "WarehouseProductLocations",
                columns: new[] { "WarehouseId", "ProductId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WarehouseProductLocations_WarehouseId_Shelf",
                table: "WarehouseProductLocations",
                columns: new[] { "WarehouseId", "Shelf" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SalesGoodsIssueLines");

            migrationBuilder.DropTable(
                name: "WarehouseProductLocations");

            migrationBuilder.DropTable(
                name: "SalesGoodsIssues");

            migrationBuilder.DropColumn(
                name: "Shelf",
                table: "StockLedgerEntries");

            migrationBuilder.DropColumn(
                name: "Shelf",
                table: "StockBalances");

            migrationBuilder.DropColumn(
                name: "Shelf",
                table: "PurchaseReceiptLines");
        }
    }
}
