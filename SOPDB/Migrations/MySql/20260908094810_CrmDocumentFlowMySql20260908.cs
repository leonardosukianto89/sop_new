using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SOPDB.Migrations.MySql
{
    /// <inheritdoc />
    public partial class CrmDocumentFlowMySql20260908 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "LeadId",
                table: "Opportunities",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.CreateTable(
                name: "Leads",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    Number = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Name = table.Column<string>(type: "varchar(200)", maxLength: 200, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    CompanyName = table.Column<string>(type: "varchar(200)", maxLength: 200, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Email = table.Column<string>(type: "varchar(254)", maxLength: 254, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Phone = table.Column<string>(type: "varchar(50)", maxLength: 50, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    OwnerUserId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    CurrencyId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    Status = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Source = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Score = table.Column<int>(type: "int", nullable: false),
                    EstimatedValue = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    ExpectedCloseDate = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    ConvertedBusinessPartnerId = table.Column<Guid>(type: "char(36)", nullable: true, collation: "ascii_general_ci"),
                    ConvertedOpportunityId = table.Column<Guid>(type: "char(36)", nullable: true, collation: "ascii_general_ci"),
                    ConvertedAt = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    ConvertedBy = table.Column<Guid>(type: "char(36)", nullable: true, collation: "ascii_general_ci"),
                    CustomData = table.Column<string>(type: "longtext", nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    IsDeleted = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    UpdatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    UpdatedBy = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    Version = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Leads", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Leads_BusinessPartners_ConvertedBusinessPartnerId",
                        column: x => x.ConvertedBusinessPartnerId,
                        principalTable: "BusinessPartners",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Leads_Currencies_CurrencyId",
                        column: x => x.CurrencyId,
                        principalTable: "Currencies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Leads_Opportunities_ConvertedOpportunityId",
                        column: x => x.ConvertedOpportunityId,
                        principalTable: "Opportunities",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Leads_Users_ConvertedBy",
                        column: x => x.ConvertedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Leads_Users_CreatedBy",
                        column: x => x.CreatedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Leads_Users_OwnerUserId",
                        column: x => x.OwnerUserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Leads_Users_UpdatedBy",
                        column: x => x.UpdatedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "OrderDeliveries",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    Number = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    CustomerId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    DeliveryDate = table.Column<DateOnly>(type: "date", nullable: false),
                    Status = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    IdempotencyKey = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Note = table.Column<string>(type: "varchar(1000)", maxLength: 1000, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    CreatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    UpdatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    UpdatedBy = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    Version = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OrderDeliveries", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OrderDeliveries_BusinessPartners_CustomerId",
                        column: x => x.CustomerId,
                        principalTable: "BusinessPartners",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_OrderDeliveries_Users_CreatedBy",
                        column: x => x.CreatedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_OrderDeliveries_Users_UpdatedBy",
                        column: x => x.UpdatedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "PurchaseOrderPayments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    PurchaseOrderId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    PaymentId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    AllocatedAmount = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    LinkedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    LinkedBy = table.Column<Guid>(type: "char(36)", nullable: true, collation: "ascii_general_ci")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PurchaseOrderPayments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PurchaseOrderPayments_Payments_PaymentId",
                        column: x => x.PaymentId,
                        principalTable: "Payments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_PurchaseOrderPayments_PurchaseOrders_PurchaseOrderId",
                        column: x => x.PurchaseOrderId,
                        principalTable: "PurchaseOrders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_PurchaseOrderPayments_Users_LinkedBy",
                        column: x => x.LinkedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "PurchaseOrderReceipts",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    PurchaseOrderId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    PurchaseReceiptId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    LinkedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    LinkedBy = table.Column<Guid>(type: "char(36)", nullable: true, collation: "ascii_general_ci")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PurchaseOrderReceipts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PurchaseOrderReceipts_PurchaseOrders_PurchaseOrderId",
                        column: x => x.PurchaseOrderId,
                        principalTable: "PurchaseOrders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_PurchaseOrderReceipts_PurchaseReceipts_PurchaseReceiptId",
                        column: x => x.PurchaseReceiptId,
                        principalTable: "PurchaseReceipts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_PurchaseOrderReceipts_Users_LinkedBy",
                        column: x => x.LinkedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "PurchaseRequestPurchaseOrders",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    PurchaseRequestId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    PurchaseOrderId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    LinkedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    LinkedBy = table.Column<Guid>(type: "char(36)", nullable: true, collation: "ascii_general_ci")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PurchaseRequestPurchaseOrders", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PurchaseRequestPurchaseOrders_PurchaseOrders_PurchaseOrderId",
                        column: x => x.PurchaseOrderId,
                        principalTable: "PurchaseOrders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_PurchaseRequestPurchaseOrders_PurchaseRequests_PurchaseReque~",
                        column: x => x.PurchaseRequestId,
                        principalTable: "PurchaseRequests",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_PurchaseRequestPurchaseOrders_Users_LinkedBy",
                        column: x => x.LinkedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "SalesOrderPayments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    SalesOrderId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    PaymentId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    AllocatedAmount = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    LinkedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    LinkedBy = table.Column<Guid>(type: "char(36)", nullable: true, collation: "ascii_general_ci")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SalesOrderPayments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SalesOrderPayments_Payments_PaymentId",
                        column: x => x.PaymentId,
                        principalTable: "Payments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_SalesOrderPayments_SalesOrders_SalesOrderId",
                        column: x => x.SalesOrderId,
                        principalTable: "SalesOrders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_SalesOrderPayments_Users_LinkedBy",
                        column: x => x.LinkedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "SalesOrderPurchaseRequests",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    SalesOrderId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    PurchaseRequestId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    LinkedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    LinkedBy = table.Column<Guid>(type: "char(36)", nullable: true, collation: "ascii_general_ci")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SalesOrderPurchaseRequests", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SalesOrderPurchaseRequests_PurchaseRequests_PurchaseRequestId",
                        column: x => x.PurchaseRequestId,
                        principalTable: "PurchaseRequests",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_SalesOrderPurchaseRequests_SalesOrders_SalesOrderId",
                        column: x => x.SalesOrderId,
                        principalTable: "SalesOrders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_SalesOrderPurchaseRequests_Users_LinkedBy",
                        column: x => x.LinkedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "SalesOrderQuotations",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    SalesOrderId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    QuotationId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    IsPrimary = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    LinkedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    LinkedBy = table.Column<Guid>(type: "char(36)", nullable: true, collation: "ascii_general_ci")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SalesOrderQuotations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SalesOrderQuotations_Quotations_QuotationId",
                        column: x => x.QuotationId,
                        principalTable: "Quotations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SalesOrderQuotations_SalesOrders_SalesOrderId",
                        column: x => x.SalesOrderId,
                        principalTable: "SalesOrders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_SalesOrderQuotations_Users_LinkedBy",
                        column: x => x.LinkedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "OrderDeliveryGoodsIssues",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    OrderDeliveryId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    SalesGoodsIssueId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    LinkedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    LinkedBy = table.Column<Guid>(type: "char(36)", nullable: true, collation: "ascii_general_ci")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OrderDeliveryGoodsIssues", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OrderDeliveryGoodsIssues_OrderDeliveries_OrderDeliveryId",
                        column: x => x.OrderDeliveryId,
                        principalTable: "OrderDeliveries",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_OrderDeliveryGoodsIssues_SalesGoodsIssues_SalesGoodsIssueId",
                        column: x => x.SalesGoodsIssueId,
                        principalTable: "SalesGoodsIssues",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_OrderDeliveryGoodsIssues_Users_LinkedBy",
                        column: x => x.LinkedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "OrderDeliveryLines",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    OrderDeliveryId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    SalesOrderLineId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    ProductId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    LineNumber = table.Column<int>(type: "int", nullable: false),
                    Quantity = table.Column<decimal>(type: "decimal(19,6)", precision: 19, scale: 6, nullable: false),
                    IssuedQuantity = table.Column<decimal>(type: "decimal(19,6)", precision: 19, scale: 6, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OrderDeliveryLines", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OrderDeliveryLines_OrderDeliveries_OrderDeliveryId",
                        column: x => x.OrderDeliveryId,
                        principalTable: "OrderDeliveries",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_OrderDeliveryLines_Products_ProductId",
                        column: x => x.ProductId,
                        principalTable: "Products",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_OrderDeliveryLines_SalesOrderLines_SalesOrderLineId",
                        column: x => x.SalesOrderLineId,
                        principalTable: "SalesOrderLines",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "SalesOrderDeliveries",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    SalesOrderId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    OrderDeliveryId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    LinkedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    LinkedBy = table.Column<Guid>(type: "char(36)", nullable: true, collation: "ascii_general_ci")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SalesOrderDeliveries", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SalesOrderDeliveries_OrderDeliveries_OrderDeliveryId",
                        column: x => x.OrderDeliveryId,
                        principalTable: "OrderDeliveries",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_SalesOrderDeliveries_SalesOrders_SalesOrderId",
                        column: x => x.SalesOrderId,
                        principalTable: "SalesOrders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_SalesOrderDeliveries_Users_LinkedBy",
                        column: x => x.LinkedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_Opportunities_LeadId",
                table: "Opportunities",
                column: "LeadId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Leads_ConvertedBusinessPartnerId",
                table: "Leads",
                column: "ConvertedBusinessPartnerId");

            migrationBuilder.CreateIndex(
                name: "IX_Leads_ConvertedBy",
                table: "Leads",
                column: "ConvertedBy");

            migrationBuilder.CreateIndex(
                name: "IX_Leads_ConvertedOpportunityId",
                table: "Leads",
                column: "ConvertedOpportunityId");

            migrationBuilder.CreateIndex(
                name: "IX_Leads_CreatedBy",
                table: "Leads",
                column: "CreatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_Leads_CurrencyId",
                table: "Leads",
                column: "CurrencyId");

            migrationBuilder.CreateIndex(
                name: "IX_Leads_Email",
                table: "Leads",
                column: "Email");

            migrationBuilder.CreateIndex(
                name: "IX_Leads_Number",
                table: "Leads",
                column: "Number",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Leads_OwnerUserId_Status",
                table: "Leads",
                columns: new[] { "OwnerUserId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_Leads_Phone",
                table: "Leads",
                column: "Phone");

            migrationBuilder.CreateIndex(
                name: "IX_Leads_UpdatedBy",
                table: "Leads",
                column: "UpdatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_OrderDeliveries_CreatedBy",
                table: "OrderDeliveries",
                column: "CreatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_OrderDeliveries_CustomerId_Status_DeliveryDate",
                table: "OrderDeliveries",
                columns: new[] { "CustomerId", "Status", "DeliveryDate" });

            migrationBuilder.CreateIndex(
                name: "IX_OrderDeliveries_IdempotencyKey",
                table: "OrderDeliveries",
                column: "IdempotencyKey",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_OrderDeliveries_Number",
                table: "OrderDeliveries",
                column: "Number",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_OrderDeliveries_UpdatedBy",
                table: "OrderDeliveries",
                column: "UpdatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_OrderDeliveryGoodsIssues_LinkedBy",
                table: "OrderDeliveryGoodsIssues",
                column: "LinkedBy");

            migrationBuilder.CreateIndex(
                name: "IX_OrderDeliveryGoodsIssues_OrderDeliveryId_SalesGoodsIssueId",
                table: "OrderDeliveryGoodsIssues",
                columns: new[] { "OrderDeliveryId", "SalesGoodsIssueId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_OrderDeliveryGoodsIssues_SalesGoodsIssueId",
                table: "OrderDeliveryGoodsIssues",
                column: "SalesGoodsIssueId");

            migrationBuilder.CreateIndex(
                name: "IX_OrderDeliveryLines_OrderDeliveryId_LineNumber",
                table: "OrderDeliveryLines",
                columns: new[] { "OrderDeliveryId", "LineNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_OrderDeliveryLines_ProductId",
                table: "OrderDeliveryLines",
                column: "ProductId");

            migrationBuilder.CreateIndex(
                name: "IX_OrderDeliveryLines_SalesOrderLineId",
                table: "OrderDeliveryLines",
                column: "SalesOrderLineId");

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseOrderPayments_LinkedBy",
                table: "PurchaseOrderPayments",
                column: "LinkedBy");

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseOrderPayments_PaymentId",
                table: "PurchaseOrderPayments",
                column: "PaymentId");

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseOrderPayments_PurchaseOrderId_PaymentId",
                table: "PurchaseOrderPayments",
                columns: new[] { "PurchaseOrderId", "PaymentId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseOrderReceipts_LinkedBy",
                table: "PurchaseOrderReceipts",
                column: "LinkedBy");

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseOrderReceipts_PurchaseOrderId_PurchaseReceiptId",
                table: "PurchaseOrderReceipts",
                columns: new[] { "PurchaseOrderId", "PurchaseReceiptId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseOrderReceipts_PurchaseReceiptId",
                table: "PurchaseOrderReceipts",
                column: "PurchaseReceiptId");

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseRequestPurchaseOrders_LinkedBy",
                table: "PurchaseRequestPurchaseOrders",
                column: "LinkedBy");

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseRequestPurchaseOrders_PurchaseOrderId",
                table: "PurchaseRequestPurchaseOrders",
                column: "PurchaseOrderId");

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseRequestPurchaseOrders_PurchaseRequestId_PurchaseOrde~",
                table: "PurchaseRequestPurchaseOrders",
                columns: new[] { "PurchaseRequestId", "PurchaseOrderId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SalesOrderDeliveries_LinkedBy",
                table: "SalesOrderDeliveries",
                column: "LinkedBy");

            migrationBuilder.CreateIndex(
                name: "IX_SalesOrderDeliveries_OrderDeliveryId",
                table: "SalesOrderDeliveries",
                column: "OrderDeliveryId");

            migrationBuilder.CreateIndex(
                name: "IX_SalesOrderDeliveries_SalesOrderId_OrderDeliveryId",
                table: "SalesOrderDeliveries",
                columns: new[] { "SalesOrderId", "OrderDeliveryId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SalesOrderPayments_LinkedBy",
                table: "SalesOrderPayments",
                column: "LinkedBy");

            migrationBuilder.CreateIndex(
                name: "IX_SalesOrderPayments_PaymentId",
                table: "SalesOrderPayments",
                column: "PaymentId");

            migrationBuilder.CreateIndex(
                name: "IX_SalesOrderPayments_SalesOrderId_PaymentId",
                table: "SalesOrderPayments",
                columns: new[] { "SalesOrderId", "PaymentId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SalesOrderPurchaseRequests_LinkedBy",
                table: "SalesOrderPurchaseRequests",
                column: "LinkedBy");

            migrationBuilder.CreateIndex(
                name: "IX_SalesOrderPurchaseRequests_PurchaseRequestId",
                table: "SalesOrderPurchaseRequests",
                column: "PurchaseRequestId");

            migrationBuilder.CreateIndex(
                name: "IX_SalesOrderPurchaseRequests_SalesOrderId_PurchaseRequestId",
                table: "SalesOrderPurchaseRequests",
                columns: new[] { "SalesOrderId", "PurchaseRequestId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SalesOrderQuotations_LinkedBy",
                table: "SalesOrderQuotations",
                column: "LinkedBy");

            migrationBuilder.CreateIndex(
                name: "IX_SalesOrderQuotations_QuotationId",
                table: "SalesOrderQuotations",
                column: "QuotationId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SalesOrderQuotations_SalesOrderId_QuotationId",
                table: "SalesOrderQuotations",
                columns: new[] { "SalesOrderId", "QuotationId" },
                unique: true);

            migrationBuilder.Sql(
                """
                INSERT IGNORE INTO `SalesOrderQuotations`
                    (`Id`, `SalesOrderId`, `QuotationId`, `IsPrimary`, `LinkedAt`, `LinkedBy`)
                SELECT so.`Id`, so.`Id`, so.`QuotationId`, TRUE, so.`CreatedAt`, so.`CreatedBy`
                FROM `SalesOrders` so;

                INSERT IGNORE INTO `PurchaseRequestPurchaseOrders`
                    (`Id`, `PurchaseRequestId`, `PurchaseOrderId`, `LinkedAt`, `LinkedBy`)
                SELECT UUID(), source_rows.`PurchaseRequestId`, source_rows.`PurchaseOrderId`,
                       source_rows.`CreatedAt`, source_rows.`CreatedBy`
                FROM (
                    SELECT DISTINCT prl.`PurchaseRequestId`, pol.`PurchaseOrderId`,
                           po.`CreatedAt`, po.`CreatedBy`
                    FROM `PurchaseOrderLines` pol
                    INNER JOIN `PurchaseRequestLines` prl
                        ON prl.`Id` = pol.`PurchaseRequestLineId`
                    INNER JOIN `PurchaseOrders` po
                        ON po.`Id` = pol.`PurchaseOrderId`
                    WHERE pol.`PurchaseRequestLineId` IS NOT NULL
                ) source_rows;

                INSERT IGNORE INTO `PurchaseOrderReceipts`
                    (`Id`, `PurchaseOrderId`, `PurchaseReceiptId`, `LinkedAt`, `LinkedBy`)
                SELECT receipt.`Id`, receipt.`PurchaseOrderId`, receipt.`Id`,
                       receipt.`CreatedAt`, receipt.`CreatedBy`
                FROM `PurchaseReceipts` receipt;
                """);

            migrationBuilder.AddForeignKey(
                name: "FK_Opportunities_Leads_LeadId",
                table: "Opportunities",
                column: "LeadId",
                principalTable: "Leads",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Opportunities_Leads_LeadId",
                table: "Opportunities");

            migrationBuilder.DropTable(
                name: "Leads");

            migrationBuilder.DropTable(
                name: "OrderDeliveryGoodsIssues");

            migrationBuilder.DropTable(
                name: "OrderDeliveryLines");

            migrationBuilder.DropTable(
                name: "PurchaseOrderPayments");

            migrationBuilder.DropTable(
                name: "PurchaseOrderReceipts");

            migrationBuilder.DropTable(
                name: "PurchaseRequestPurchaseOrders");

            migrationBuilder.DropTable(
                name: "SalesOrderDeliveries");

            migrationBuilder.DropTable(
                name: "SalesOrderPayments");

            migrationBuilder.DropTable(
                name: "SalesOrderPurchaseRequests");

            migrationBuilder.DropTable(
                name: "SalesOrderQuotations");

            migrationBuilder.DropTable(
                name: "OrderDeliveries");

            migrationBuilder.DropIndex(
                name: "IX_Opportunities_LeadId",
                table: "Opportunities");

            migrationBuilder.DropColumn(
                name: "LeadId",
                table: "Opportunities");
        }
    }
}
