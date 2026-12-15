using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SOPDB.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class PurchaseRfq20261103 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<decimal>(
                name: "UnitPrice",
                table: "PurchaseOrderLines",
                type: "numeric(22,6)",
                precision: 22,
                scale: 6,
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "numeric(19,4)",
                oldPrecision: 19,
                oldScale: 4);

            migrationBuilder.CreateTable(
                name: "PurchaseRfqDecisions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PurchaseRfqId = table.Column<Guid>(type: "uuid", nullable: false),
                    SupplierBidId = table.Column<Guid>(type: "uuid", nullable: true),
                    WorkflowInstanceId = table.Column<Guid>(type: "uuid", nullable: true),
                    ActorId = table.Column<Guid>(type: "uuid", nullable: false),
                    Action = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    Reason = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    SnapshotJson = table.Column<string>(type: "text", nullable: false),
                    IdempotencyKey = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    RequestHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    OccurredAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    DocumentVersion = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PurchaseRfqDecisions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PurchaseRfqDecisions_Users_ActorId",
                        column: x => x.ActorId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PurchaseRfqDecisions_WorkflowInstances_WorkflowInstanceId",
                        column: x => x.WorkflowInstanceId,
                        principalTable: "WorkflowInstances",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PurchaseRfqLines",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PurchaseRfqId = table.Column<Guid>(type: "uuid", nullable: false),
                    LineNumber = table.Column<int>(type: "integer", nullable: false),
                    PurchaseRequestLineId = table.Column<Guid>(type: "uuid", nullable: false),
                    ProductId = table.Column<Guid>(type: "uuid", nullable: false),
                    NeedType = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    Uom = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    ConversionFactorToBase = table.Column<decimal>(type: "numeric(19,6)", precision: 19, scale: 6, nullable: false),
                    RequestedQuantity = table.Column<decimal>(type: "numeric(19,6)", precision: 19, scale: 6, nullable: false),
                    OrderedQuantity = table.Column<decimal>(type: "numeric(19,6)", precision: 19, scale: 6, nullable: false),
                    RequiredDate = table.Column<DateOnly>(type: "date", nullable: false),
                    SourceLineVersion = table.Column<long>(type: "bigint", nullable: false),
                    Version = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PurchaseRfqLines", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PurchaseRfqLines_Products_ProductId",
                        column: x => x.ProductId,
                        principalTable: "Products",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PurchaseRfqLines_PurchaseRequestLines_PurchaseRequestLineId",
                        column: x => x.PurchaseRequestLineId,
                        principalTable: "PurchaseRequestLines",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PurchaseRfqs",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Number = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    Title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    BranchId = table.Column<Guid>(type: "uuid", nullable: false),
                    DepartmentId = table.Column<Guid>(type: "uuid", nullable: false),
                    WarehouseId = table.Column<Guid>(type: "uuid", nullable: true),
                    BaseCurrencyId = table.Column<Guid>(type: "uuid", nullable: false),
                    RequestDate = table.Column<DateOnly>(type: "date", nullable: false),
                    ResponseDeadline = table.Column<DateOnly>(type: "date", nullable: false),
                    Status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    SelectedBidId = table.Column<Guid>(type: "uuid", nullable: true),
                    SelectionReason = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    ComparisonSnapshotJson = table.Column<string>(type: "text", nullable: false),
                    Note = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    IdempotencyKey = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    RequestHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uuid", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedBy = table.Column<Guid>(type: "uuid", nullable: false),
                    SubmittedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    SubmittedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    DecidedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DecidedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    Version = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PurchaseRfqs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PurchaseRfqs_Branches_BranchId",
                        column: x => x.BranchId,
                        principalTable: "Branches",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PurchaseRfqs_Currencies_BaseCurrencyId",
                        column: x => x.BaseCurrencyId,
                        principalTable: "Currencies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PurchaseRfqs_Departments_DepartmentId",
                        column: x => x.DepartmentId,
                        principalTable: "Departments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PurchaseRfqs_Users_CreatedBy",
                        column: x => x.CreatedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PurchaseRfqs_Users_DecidedBy",
                        column: x => x.DecidedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PurchaseRfqs_Users_SubmittedBy",
                        column: x => x.SubmittedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PurchaseRfqs_Users_UpdatedBy",
                        column: x => x.UpdatedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PurchaseRfqs_Warehouses_WarehouseId",
                        column: x => x.WarehouseId,
                        principalTable: "Warehouses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "RfqSupplierInvitations",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PurchaseRfqId = table.Column<Guid>(type: "uuid", nullable: false),
                    SupplierId = table.Column<Guid>(type: "uuid", nullable: false),
                    InvitedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    InvitedBy = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RfqSupplierInvitations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RfqSupplierInvitations_BusinessPartners_SupplierId",
                        column: x => x.SupplierId,
                        principalTable: "BusinessPartners",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RfqSupplierInvitations_PurchaseRfqs_PurchaseRfqId",
                        column: x => x.PurchaseRfqId,
                        principalTable: "PurchaseRfqs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RfqSupplierInvitations_Users_InvitedBy",
                        column: x => x.InvitedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SupplierBids",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PurchaseRfqId = table.Column<Guid>(type: "uuid", nullable: false),
                    SupplierId = table.Column<Guid>(type: "uuid", nullable: false),
                    Number = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    SupplierReference = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    RevisionNumber = table.Column<int>(type: "integer", nullable: false),
                    PreviousBidId = table.Column<Guid>(type: "uuid", nullable: true),
                    CurrencyId = table.Column<Guid>(type: "uuid", nullable: false),
                    CurrencyCodeSnapshot = table.Column<string>(type: "character varying(12)", maxLength: 12, nullable: false),
                    CurrencyDigitsSnapshot = table.Column<int>(type: "integer", nullable: false),
                    ExchangeRateToBase = table.Column<decimal>(type: "numeric(28,12)", precision: 28, scale: 12, nullable: false),
                    ExchangeRateSourceId = table.Column<Guid>(type: "uuid", nullable: true),
                    RateDate = table.Column<DateOnly>(type: "date", nullable: false),
                    PaymentTermId = table.Column<Guid>(type: "uuid", nullable: true),
                    PaymentTermSnapshot = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    QuotationDate = table.Column<DateOnly>(type: "date", nullable: false),
                    ValidUntil = table.Column<DateOnly>(type: "date", nullable: false),
                    LeadTimeDays = table.Column<int>(type: "integer", nullable: false),
                    FreightAmount = table.Column<decimal>(type: "numeric(19,6)", precision: 19, scale: 6, nullable: false),
                    NetAmount = table.Column<decimal>(type: "numeric(19,6)", precision: 19, scale: 6, nullable: false),
                    TaxAmount = table.Column<decimal>(type: "numeric(19,6)", precision: 19, scale: 6, nullable: false),
                    TotalAmount = table.Column<decimal>(type: "numeric(19,6)", precision: 19, scale: 6, nullable: false),
                    TaxSnapshotJson = table.Column<string>(type: "text", nullable: false),
                    Status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    Note = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    IdempotencyKey = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    RequestHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uuid", nullable: false),
                    SubmittedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    SubmittedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    Version = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SupplierBids", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SupplierBids_BusinessPartners_SupplierId",
                        column: x => x.SupplierId,
                        principalTable: "BusinessPartners",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SupplierBids_Currencies_CurrencyId",
                        column: x => x.CurrencyId,
                        principalTable: "Currencies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SupplierBids_ExchangeRates_ExchangeRateSourceId",
                        column: x => x.ExchangeRateSourceId,
                        principalTable: "ExchangeRates",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SupplierBids_PaymentTerms_PaymentTermId",
                        column: x => x.PaymentTermId,
                        principalTable: "PaymentTerms",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SupplierBids_PurchaseRfqs_PurchaseRfqId",
                        column: x => x.PurchaseRfqId,
                        principalTable: "PurchaseRfqs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SupplierBids_SupplierBids_PreviousBidId",
                        column: x => x.PreviousBidId,
                        principalTable: "SupplierBids",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SupplierBids_Users_CreatedBy",
                        column: x => x.CreatedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SupplierBids_Users_SubmittedBy",
                        column: x => x.SubmittedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "RfqPurchaseOrderLinks",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PurchaseRfqId = table.Column<Guid>(type: "uuid", nullable: false),
                    SupplierBidId = table.Column<Guid>(type: "uuid", nullable: false),
                    PurchaseOrderId = table.Column<Guid>(type: "uuid", nullable: false),
                    LinkedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    LinkedBy = table.Column<Guid>(type: "uuid", nullable: false),
                    IdempotencyKey = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    RequestHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RfqPurchaseOrderLinks", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RfqPurchaseOrderLinks_PurchaseOrders_PurchaseOrderId",
                        column: x => x.PurchaseOrderId,
                        principalTable: "PurchaseOrders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RfqPurchaseOrderLinks_PurchaseRfqs_PurchaseRfqId",
                        column: x => x.PurchaseRfqId,
                        principalTable: "PurchaseRfqs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RfqPurchaseOrderLinks_SupplierBids_SupplierBidId",
                        column: x => x.SupplierBidId,
                        principalTable: "SupplierBids",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RfqPurchaseOrderLinks_Users_LinkedBy",
                        column: x => x.LinkedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SupplierBidLines",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SupplierBidId = table.Column<Guid>(type: "uuid", nullable: false),
                    PurchaseRfqLineId = table.Column<Guid>(type: "uuid", nullable: false),
                    UnitOfMeasureId = table.Column<Guid>(type: "uuid", nullable: false),
                    Uom = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    ConversionFactorToBase = table.Column<decimal>(type: "numeric(19,6)", precision: 19, scale: 6, nullable: false),
                    Quantity = table.Column<decimal>(type: "numeric(19,6)", precision: 19, scale: 6, nullable: false),
                    UnitPrice = table.Column<decimal>(type: "numeric(19,6)", precision: 19, scale: 6, nullable: false),
                    DiscountAmount = table.Column<decimal>(type: "numeric(19,6)", precision: 19, scale: 6, nullable: false),
                    TaxAmount = table.Column<decimal>(type: "numeric(19,6)", precision: 19, scale: 6, nullable: false),
                    LineTotal = table.Column<decimal>(type: "numeric(19,6)", precision: 19, scale: 6, nullable: false),
                    LeadTimeDays = table.Column<int>(type: "integer", nullable: false),
                    Note = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SupplierBidLines", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SupplierBidLines_PurchaseRfqLines_PurchaseRfqLineId",
                        column: x => x.PurchaseRfqLineId,
                        principalTable: "PurchaseRfqLines",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SupplierBidLines_SupplierBids_SupplierBidId",
                        column: x => x.SupplierBidId,
                        principalTable: "SupplierBids",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SupplierBidLines_UnitsOfMeasure_UnitOfMeasureId",
                        column: x => x.UnitOfMeasureId,
                        principalTable: "UnitsOfMeasure",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseRfqDecisions_ActorId_IdempotencyKey",
                table: "PurchaseRfqDecisions",
                columns: new[] { "ActorId", "IdempotencyKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseRfqDecisions_PurchaseRfqId",
                table: "PurchaseRfqDecisions",
                column: "PurchaseRfqId");

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseRfqDecisions_SupplierBidId",
                table: "PurchaseRfqDecisions",
                column: "SupplierBidId");

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseRfqDecisions_WorkflowInstanceId",
                table: "PurchaseRfqDecisions",
                column: "WorkflowInstanceId");

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseRfqLines_ProductId",
                table: "PurchaseRfqLines",
                column: "ProductId");

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseRfqLines_PurchaseRequestLineId",
                table: "PurchaseRfqLines",
                column: "PurchaseRequestLineId");

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseRfqLines_PurchaseRfqId_LineNumber",
                table: "PurchaseRfqLines",
                columns: new[] { "PurchaseRfqId", "LineNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseRfqLines_PurchaseRfqId_PurchaseRequestLineId",
                table: "PurchaseRfqLines",
                columns: new[] { "PurchaseRfqId", "PurchaseRequestLineId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseRfqs_BaseCurrencyId",
                table: "PurchaseRfqs",
                column: "BaseCurrencyId");

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseRfqs_BranchId",
                table: "PurchaseRfqs",
                column: "BranchId");

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseRfqs_CreatedBy_IdempotencyKey",
                table: "PurchaseRfqs",
                columns: new[] { "CreatedBy", "IdempotencyKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseRfqs_DecidedBy",
                table: "PurchaseRfqs",
                column: "DecidedBy");

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseRfqs_DepartmentId",
                table: "PurchaseRfqs",
                column: "DepartmentId");

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseRfqs_Number",
                table: "PurchaseRfqs",
                column: "Number",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseRfqs_SelectedBidId",
                table: "PurchaseRfqs",
                column: "SelectedBidId");

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseRfqs_SubmittedBy",
                table: "PurchaseRfqs",
                column: "SubmittedBy");

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseRfqs_UpdatedBy",
                table: "PurchaseRfqs",
                column: "UpdatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseRfqs_WarehouseId",
                table: "PurchaseRfqs",
                column: "WarehouseId");

            migrationBuilder.CreateIndex(
                name: "IX_RfqPurchaseOrderLinks_LinkedBy_IdempotencyKey",
                table: "RfqPurchaseOrderLinks",
                columns: new[] { "LinkedBy", "IdempotencyKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RfqPurchaseOrderLinks_PurchaseOrderId",
                table: "RfqPurchaseOrderLinks",
                column: "PurchaseOrderId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RfqPurchaseOrderLinks_PurchaseRfqId",
                table: "RfqPurchaseOrderLinks",
                column: "PurchaseRfqId");

            migrationBuilder.CreateIndex(
                name: "IX_RfqPurchaseOrderLinks_SupplierBidId",
                table: "RfqPurchaseOrderLinks",
                column: "SupplierBidId");

            migrationBuilder.CreateIndex(
                name: "IX_RfqSupplierInvitations_InvitedBy",
                table: "RfqSupplierInvitations",
                column: "InvitedBy");

            migrationBuilder.CreateIndex(
                name: "IX_RfqSupplierInvitations_PurchaseRfqId_SupplierId",
                table: "RfqSupplierInvitations",
                columns: new[] { "PurchaseRfqId", "SupplierId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RfqSupplierInvitations_SupplierId",
                table: "RfqSupplierInvitations",
                column: "SupplierId");

            migrationBuilder.CreateIndex(
                name: "IX_SupplierBidLines_PurchaseRfqLineId",
                table: "SupplierBidLines",
                column: "PurchaseRfqLineId");

            migrationBuilder.CreateIndex(
                name: "IX_SupplierBidLines_SupplierBidId_PurchaseRfqLineId",
                table: "SupplierBidLines",
                columns: new[] { "SupplierBidId", "PurchaseRfqLineId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SupplierBidLines_UnitOfMeasureId",
                table: "SupplierBidLines",
                column: "UnitOfMeasureId");

            migrationBuilder.CreateIndex(
                name: "IX_SupplierBids_CreatedBy_IdempotencyKey",
                table: "SupplierBids",
                columns: new[] { "CreatedBy", "IdempotencyKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SupplierBids_CurrencyId",
                table: "SupplierBids",
                column: "CurrencyId");

            migrationBuilder.CreateIndex(
                name: "IX_SupplierBids_ExchangeRateSourceId",
                table: "SupplierBids",
                column: "ExchangeRateSourceId");

            migrationBuilder.CreateIndex(
                name: "IX_SupplierBids_Number",
                table: "SupplierBids",
                column: "Number",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SupplierBids_PaymentTermId",
                table: "SupplierBids",
                column: "PaymentTermId");

            migrationBuilder.CreateIndex(
                name: "IX_SupplierBids_PreviousBidId",
                table: "SupplierBids",
                column: "PreviousBidId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SupplierBids_PurchaseRfqId_SupplierId_RevisionNumber",
                table: "SupplierBids",
                columns: new[] { "PurchaseRfqId", "SupplierId", "RevisionNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SupplierBids_SubmittedBy",
                table: "SupplierBids",
                column: "SubmittedBy");

            migrationBuilder.CreateIndex(
                name: "IX_SupplierBids_SupplierId",
                table: "SupplierBids",
                column: "SupplierId");

            migrationBuilder.AddForeignKey(
                name: "FK_PurchaseRfqDecisions_PurchaseRfqs_PurchaseRfqId",
                table: "PurchaseRfqDecisions",
                column: "PurchaseRfqId",
                principalTable: "PurchaseRfqs",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PurchaseRfqDecisions_SupplierBids_SupplierBidId",
                table: "PurchaseRfqDecisions",
                column: "SupplierBidId",
                principalTable: "SupplierBids",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PurchaseRfqLines_PurchaseRfqs_PurchaseRfqId",
                table: "PurchaseRfqLines",
                column: "PurchaseRfqId",
                principalTable: "PurchaseRfqs",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PurchaseRfqs_SupplierBids_SelectedBidId",
                table: "PurchaseRfqs",
                column: "SelectedBidId",
                principalTable: "SupplierBids",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_SupplierBids_PurchaseRfqs_PurchaseRfqId",
                table: "SupplierBids");

            migrationBuilder.DropTable(
                name: "PurchaseRfqDecisions");

            migrationBuilder.DropTable(
                name: "RfqPurchaseOrderLinks");

            migrationBuilder.DropTable(
                name: "RfqSupplierInvitations");

            migrationBuilder.DropTable(
                name: "SupplierBidLines");

            migrationBuilder.DropTable(
                name: "PurchaseRfqLines");

            migrationBuilder.DropTable(
                name: "PurchaseRfqs");

            migrationBuilder.DropTable(
                name: "SupplierBids");

            migrationBuilder.AlterColumn<decimal>(
                name: "UnitPrice",
                table: "PurchaseOrderLines",
                type: "numeric(19,4)",
                precision: 19,
                scale: 4,
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "numeric(22,6)",
                oldPrecision: 22,
                oldScale: 6);
        }
    }
}
