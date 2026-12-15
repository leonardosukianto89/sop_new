using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SOPDB.Migrations.MySql
{
    /// <inheritdoc />
    public partial class TransactionOwnershipMySql20261109 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "CompanyId",
                table: "WorkOrders",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<Guid>(
                name: "CompanyId",
                table: "TradeReturns",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<Guid>(
                name: "BranchId",
                table: "SupplierRefunds",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<Guid>(
                name: "CompanyId",
                table: "SupplierRefunds",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<Guid>(
                name: "BranchId",
                table: "SupplierRefundOffsets",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<Guid>(
                name: "CompanyId",
                table: "SupplierRefundOffsets",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<Guid>(
                name: "CompanyId",
                table: "SupplierQualificationReviews",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<Guid>(
                name: "CompanyId",
                table: "SupplierInvoices",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<Guid>(
                name: "BranchId",
                table: "SupplierBids",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<Guid>(
                name: "CompanyId",
                table: "SupplierBids",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<Guid>(
                name: "CompanyId",
                table: "StockUnitEvents",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<Guid>(
                name: "BranchId",
                table: "StockLedgerEntries",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<Guid>(
                name: "CompanyId",
                table: "StockLedgerEntries",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<Guid>(
                name: "BranchId",
                table: "ServiceCases",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<Guid>(
                name: "CompanyId",
                table: "ServiceCases",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<Guid>(
                name: "BranchId",
                table: "ServiceAssignments",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<Guid>(
                name: "CompanyId",
                table: "ServiceAssignments",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<Guid>(
                name: "BranchId",
                table: "SalesOrders",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<Guid>(
                name: "CompanyId",
                table: "SalesOrders",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<Guid>(
                name: "CompanyId",
                table: "SalesInvoices",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<Guid>(
                name: "BranchId",
                table: "SalesGoodsIssues",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<Guid>(
                name: "CompanyId",
                table: "SalesGoodsIssues",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<Guid>(
                name: "BranchId",
                table: "ReturnOffsets",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<Guid>(
                name: "CompanyId",
                table: "ReturnOffsets",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<Guid>(
                name: "BranchId",
                table: "Quotations",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<Guid>(
                name: "CompanyId",
                table: "Quotations",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<Guid>(
                name: "CompanyId",
                table: "PurchaseRfqs",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<Guid>(
                name: "CompanyId",
                table: "PurchaseRequests",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<Guid>(
                name: "CompanyId",
                table: "PurchaseReceipts",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<Guid>(
                name: "CompanyId",
                table: "PurchaseOrders",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<Guid>(
                name: "BranchId",
                table: "PaymentWithholdings",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<Guid>(
                name: "CompanyId",
                table: "PaymentWithholdings",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<Guid>(
                name: "CompanyId",
                table: "Payments",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<Guid>(
                name: "BranchId",
                table: "PaymentInstruments",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<Guid>(
                name: "CompanyId",
                table: "PaymentInstruments",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<Guid>(
                name: "BranchId",
                table: "OrderDeliveries",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<Guid>(
                name: "CompanyId",
                table: "OrderDeliveries",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<Guid>(
                name: "BranchId",
                table: "OpportunityActivities",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<Guid>(
                name: "CompanyId",
                table: "OpportunityActivities",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<Guid>(
                name: "BranchId",
                table: "Opportunities",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<Guid>(
                name: "CompanyId",
                table: "Opportunities",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<Guid>(
                name: "CompanyId",
                table: "OpenItems",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<Guid>(
                name: "BranchId",
                table: "Leads",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<Guid>(
                name: "CompanyId",
                table: "Leads",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<Guid>(
                name: "CompanyId",
                table: "JournalSchedules",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<Guid>(
                name: "BranchId",
                table: "JournalScheduleOccurrences",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<Guid>(
                name: "CompanyId",
                table: "JournalScheduleOccurrences",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<Guid>(
                name: "CompanyId",
                table: "JournalEntries",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<Guid>(
                name: "BranchId",
                table: "InventoryTransfers",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<Guid>(
                name: "CompanyId",
                table: "InventoryTransfers",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<Guid>(
                name: "BranchId",
                table: "InventoryStockCounts",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<Guid>(
                name: "CompanyId",
                table: "InventoryStockCounts",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<Guid>(
                name: "BranchId",
                table: "InventoryReservations",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<Guid>(
                name: "CompanyId",
                table: "InventoryReservations",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<Guid>(
                name: "BranchId",
                table: "InventoryAdjustments",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<Guid>(
                name: "CompanyId",
                table: "InventoryAdjustments",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<Guid>(
                name: "CompanyId",
                table: "FxValuationRuns",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<Guid>(
                name: "CompanyId",
                table: "ForeignCurrencyOpenings",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<Guid>(
                name: "CompanyId",
                table: "BudgetVersions",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<Guid>(
                name: "BranchId",
                table: "BudgetJournalApplications",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<Guid>(
                name: "CompanyId",
                table: "BudgetJournalApplications",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<Guid>(
                name: "BranchId",
                table: "BudgetCommitments",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<Guid>(
                name: "CompanyId",
                table: "BudgetCommitments",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<Guid>(
                name: "BranchId",
                table: "AdvanceApplications",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<Guid>(
                name: "CompanyId",
                table: "AdvanceApplications",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddUniqueConstraint(
                name: "AK_Branches_CompanyId_Id",
                table: "Branches",
                columns: new[] { "CompanyId", "Id" });

            migrationBuilder.DropIndex(
                name: "IX_Branches_CompanyId",
                table: "Branches");

            migrationBuilder.CreateIndex(
                name: "IX_WorkOrders_CompanyId_BranchId",
                table: "WorkOrders",
                columns: new[] { "CompanyId", "BranchId" });

            migrationBuilder.CreateIndex(
                name: "IX_TradeReturns_CompanyId_BranchId",
                table: "TradeReturns",
                columns: new[] { "CompanyId", "BranchId" });

            migrationBuilder.CreateIndex(
                name: "IX_SupplierRefunds_BranchId",
                table: "SupplierRefunds",
                column: "BranchId");

            migrationBuilder.CreateIndex(
                name: "IX_SupplierRefunds_CompanyId_BranchId",
                table: "SupplierRefunds",
                columns: new[] { "CompanyId", "BranchId" });

            migrationBuilder.CreateIndex(
                name: "IX_SupplierRefundOffsets_BranchId",
                table: "SupplierRefundOffsets",
                column: "BranchId");

            migrationBuilder.CreateIndex(
                name: "IX_SupplierRefundOffsets_CompanyId_BranchId",
                table: "SupplierRefundOffsets",
                columns: new[] { "CompanyId", "BranchId" });

            migrationBuilder.CreateIndex(
                name: "IX_SupplierQualificationReviews_CompanyId_BranchId",
                table: "SupplierQualificationReviews",
                columns: new[] { "CompanyId", "BranchId" });

            migrationBuilder.CreateIndex(
                name: "IX_SupplierInvoices_CompanyId_BranchId",
                table: "SupplierInvoices",
                columns: new[] { "CompanyId", "BranchId" });

            migrationBuilder.CreateIndex(
                name: "IX_SupplierBids_BranchId",
                table: "SupplierBids",
                column: "BranchId");

            migrationBuilder.CreateIndex(
                name: "IX_SupplierBids_CompanyId_BranchId",
                table: "SupplierBids",
                columns: new[] { "CompanyId", "BranchId" });

            migrationBuilder.CreateIndex(
                name: "IX_StockUnitEvents_BranchId",
                table: "StockUnitEvents",
                column: "BranchId");

            migrationBuilder.CreateIndex(
                name: "IX_StockUnitEvents_CompanyId_BranchId",
                table: "StockUnitEvents",
                columns: new[] { "CompanyId", "BranchId" });

            migrationBuilder.CreateIndex(
                name: "IX_StockLedgerEntries_BranchId",
                table: "StockLedgerEntries",
                column: "BranchId");

            migrationBuilder.CreateIndex(
                name: "IX_StockLedgerEntries_CompanyId_BranchId",
                table: "StockLedgerEntries",
                columns: new[] { "CompanyId", "BranchId" });

            migrationBuilder.CreateIndex(
                name: "IX_ServiceCases_BranchId",
                table: "ServiceCases",
                column: "BranchId");

            migrationBuilder.CreateIndex(
                name: "IX_ServiceCases_CompanyId_BranchId",
                table: "ServiceCases",
                columns: new[] { "CompanyId", "BranchId" });

            migrationBuilder.CreateIndex(
                name: "IX_ServiceAssignments_BranchId",
                table: "ServiceAssignments",
                column: "BranchId");

            migrationBuilder.CreateIndex(
                name: "IX_ServiceAssignments_CompanyId_BranchId",
                table: "ServiceAssignments",
                columns: new[] { "CompanyId", "BranchId" });

            migrationBuilder.CreateIndex(
                name: "IX_SalesOrders_BranchId",
                table: "SalesOrders",
                column: "BranchId");

            migrationBuilder.CreateIndex(
                name: "IX_SalesOrders_CompanyId_BranchId",
                table: "SalesOrders",
                columns: new[] { "CompanyId", "BranchId" });

            migrationBuilder.CreateIndex(
                name: "IX_SalesInvoices_CompanyId_BranchId",
                table: "SalesInvoices",
                columns: new[] { "CompanyId", "BranchId" });

            migrationBuilder.CreateIndex(
                name: "IX_SalesGoodsIssues_BranchId",
                table: "SalesGoodsIssues",
                column: "BranchId");

            migrationBuilder.CreateIndex(
                name: "IX_SalesGoodsIssues_CompanyId_BranchId",
                table: "SalesGoodsIssues",
                columns: new[] { "CompanyId", "BranchId" });

            migrationBuilder.CreateIndex(
                name: "IX_ReturnOffsets_BranchId",
                table: "ReturnOffsets",
                column: "BranchId");

            migrationBuilder.CreateIndex(
                name: "IX_ReturnOffsets_CompanyId_BranchId",
                table: "ReturnOffsets",
                columns: new[] { "CompanyId", "BranchId" });

            migrationBuilder.CreateIndex(
                name: "IX_Quotations_BranchId",
                table: "Quotations",
                column: "BranchId");

            migrationBuilder.CreateIndex(
                name: "IX_Quotations_CompanyId_BranchId",
                table: "Quotations",
                columns: new[] { "CompanyId", "BranchId" });

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseRfqs_CompanyId_BranchId",
                table: "PurchaseRfqs",
                columns: new[] { "CompanyId", "BranchId" });

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseRequests_CompanyId_BranchId",
                table: "PurchaseRequests",
                columns: new[] { "CompanyId", "BranchId" });

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseReceipts_CompanyId_BranchId",
                table: "PurchaseReceipts",
                columns: new[] { "CompanyId", "BranchId" });

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseOrders_CompanyId_BranchId",
                table: "PurchaseOrders",
                columns: new[] { "CompanyId", "BranchId" });

            migrationBuilder.CreateIndex(
                name: "IX_PaymentWithholdings_BranchId",
                table: "PaymentWithholdings",
                column: "BranchId");

            migrationBuilder.CreateIndex(
                name: "IX_PaymentWithholdings_CompanyId_BranchId",
                table: "PaymentWithholdings",
                columns: new[] { "CompanyId", "BranchId" });

            migrationBuilder.CreateIndex(
                name: "IX_Payments_CompanyId_BranchId",
                table: "Payments",
                columns: new[] { "CompanyId", "BranchId" });

            migrationBuilder.CreateIndex(
                name: "IX_PaymentInstruments_BranchId",
                table: "PaymentInstruments",
                column: "BranchId");

            migrationBuilder.CreateIndex(
                name: "IX_PaymentInstruments_CompanyId_BranchId",
                table: "PaymentInstruments",
                columns: new[] { "CompanyId", "BranchId" });

            migrationBuilder.CreateIndex(
                name: "IX_OrderDeliveries_BranchId",
                table: "OrderDeliveries",
                column: "BranchId");

            migrationBuilder.CreateIndex(
                name: "IX_OrderDeliveries_CompanyId_BranchId",
                table: "OrderDeliveries",
                columns: new[] { "CompanyId", "BranchId" });

            migrationBuilder.CreateIndex(
                name: "IX_OpportunityActivities_BranchId",
                table: "OpportunityActivities",
                column: "BranchId");

            migrationBuilder.CreateIndex(
                name: "IX_OpportunityActivities_CompanyId_BranchId",
                table: "OpportunityActivities",
                columns: new[] { "CompanyId", "BranchId" });

            migrationBuilder.CreateIndex(
                name: "IX_Opportunities_BranchId",
                table: "Opportunities",
                column: "BranchId");

            migrationBuilder.CreateIndex(
                name: "IX_Opportunities_CompanyId_BranchId",
                table: "Opportunities",
                columns: new[] { "CompanyId", "BranchId" });

            migrationBuilder.CreateIndex(
                name: "IX_OpenItems_CompanyId_BranchId",
                table: "OpenItems",
                columns: new[] { "CompanyId", "BranchId" });

            migrationBuilder.CreateIndex(
                name: "IX_Leads_BranchId",
                table: "Leads",
                column: "BranchId");

            migrationBuilder.CreateIndex(
                name: "IX_Leads_CompanyId_BranchId",
                table: "Leads",
                columns: new[] { "CompanyId", "BranchId" });

            migrationBuilder.CreateIndex(
                name: "IX_JournalSchedules_CompanyId_BranchId",
                table: "JournalSchedules",
                columns: new[] { "CompanyId", "BranchId" });

            migrationBuilder.CreateIndex(
                name: "IX_JournalScheduleOccurrences_BranchId",
                table: "JournalScheduleOccurrences",
                column: "BranchId");

            migrationBuilder.CreateIndex(
                name: "IX_JournalScheduleOccurrences_CompanyId_BranchId",
                table: "JournalScheduleOccurrences",
                columns: new[] { "CompanyId", "BranchId" });

            migrationBuilder.CreateIndex(
                name: "IX_JournalEntries_CompanyId_BranchId",
                table: "JournalEntries",
                columns: new[] { "CompanyId", "BranchId" });

            migrationBuilder.CreateIndex(
                name: "IX_InventoryTransfers_BranchId",
                table: "InventoryTransfers",
                column: "BranchId");

            migrationBuilder.CreateIndex(
                name: "IX_InventoryTransfers_CompanyId_BranchId",
                table: "InventoryTransfers",
                columns: new[] { "CompanyId", "BranchId" });

            migrationBuilder.CreateIndex(
                name: "IX_InventoryStockCounts_BranchId",
                table: "InventoryStockCounts",
                column: "BranchId");

            migrationBuilder.CreateIndex(
                name: "IX_InventoryStockCounts_CompanyId_BranchId",
                table: "InventoryStockCounts",
                columns: new[] { "CompanyId", "BranchId" });

            migrationBuilder.CreateIndex(
                name: "IX_InventoryReservations_BranchId",
                table: "InventoryReservations",
                column: "BranchId");

            migrationBuilder.CreateIndex(
                name: "IX_InventoryReservations_CompanyId_BranchId",
                table: "InventoryReservations",
                columns: new[] { "CompanyId", "BranchId" });

            migrationBuilder.CreateIndex(
                name: "IX_InventoryAdjustments_BranchId",
                table: "InventoryAdjustments",
                column: "BranchId");

            migrationBuilder.CreateIndex(
                name: "IX_InventoryAdjustments_CompanyId_BranchId",
                table: "InventoryAdjustments",
                columns: new[] { "CompanyId", "BranchId" });

            migrationBuilder.CreateIndex(
                name: "IX_FxValuationRuns_CompanyId_BranchId",
                table: "FxValuationRuns",
                columns: new[] { "CompanyId", "BranchId" });

            migrationBuilder.CreateIndex(
                name: "IX_ForeignCurrencyOpenings_CompanyId_BranchId",
                table: "ForeignCurrencyOpenings",
                columns: new[] { "CompanyId", "BranchId" });

            migrationBuilder.CreateIndex(
                name: "IX_BudgetVersions_CompanyId_BranchId",
                table: "BudgetVersions",
                columns: new[] { "CompanyId", "BranchId" });

            migrationBuilder.CreateIndex(
                name: "IX_BudgetJournalApplications_BranchId",
                table: "BudgetJournalApplications",
                column: "BranchId");

            migrationBuilder.CreateIndex(
                name: "IX_BudgetJournalApplications_CompanyId_BranchId",
                table: "BudgetJournalApplications",
                columns: new[] { "CompanyId", "BranchId" });

            migrationBuilder.CreateIndex(
                name: "IX_BudgetCommitments_BranchId",
                table: "BudgetCommitments",
                column: "BranchId");

            migrationBuilder.CreateIndex(
                name: "IX_BudgetCommitments_CompanyId_BranchId",
                table: "BudgetCommitments",
                columns: new[] { "CompanyId", "BranchId" });

            migrationBuilder.CreateIndex(
                name: "IX_AdvanceApplications_BranchId",
                table: "AdvanceApplications",
                column: "BranchId");

            migrationBuilder.CreateIndex(
                name: "IX_AdvanceApplications_CompanyId_BranchId",
                table: "AdvanceApplications",
                columns: new[] { "CompanyId", "BranchId" });

            migrationBuilder.AddForeignKey(
                name: "FK_AdvanceApplications_Branches_BranchId",
                table: "AdvanceApplications",
                column: "BranchId",
                principalTable: "Branches",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_AdvanceApplications_Branches_CompanyId_BranchId",
                table: "AdvanceApplications",
                columns: new[] { "CompanyId", "BranchId" },
                principalTable: "Branches",
                principalColumns: new[] { "CompanyId", "Id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_BudgetCommitments_Branches_BranchId",
                table: "BudgetCommitments",
                column: "BranchId",
                principalTable: "Branches",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_BudgetCommitments_Branches_CompanyId_BranchId",
                table: "BudgetCommitments",
                columns: new[] { "CompanyId", "BranchId" },
                principalTable: "Branches",
                principalColumns: new[] { "CompanyId", "Id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_BudgetJournalApplications_Branches_BranchId",
                table: "BudgetJournalApplications",
                column: "BranchId",
                principalTable: "Branches",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_BudgetJournalApplications_Branches_CompanyId_BranchId",
                table: "BudgetJournalApplications",
                columns: new[] { "CompanyId", "BranchId" },
                principalTable: "Branches",
                principalColumns: new[] { "CompanyId", "Id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_BudgetVersions_Branches_CompanyId_BranchId",
                table: "BudgetVersions",
                columns: new[] { "CompanyId", "BranchId" },
                principalTable: "Branches",
                principalColumns: new[] { "CompanyId", "Id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ForeignCurrencyOpenings_Branches_CompanyId_BranchId",
                table: "ForeignCurrencyOpenings",
                columns: new[] { "CompanyId", "BranchId" },
                principalTable: "Branches",
                principalColumns: new[] { "CompanyId", "Id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_FxValuationRuns_Branches_CompanyId_BranchId",
                table: "FxValuationRuns",
                columns: new[] { "CompanyId", "BranchId" },
                principalTable: "Branches",
                principalColumns: new[] { "CompanyId", "Id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_InventoryAdjustments_Branches_BranchId",
                table: "InventoryAdjustments",
                column: "BranchId",
                principalTable: "Branches",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_InventoryAdjustments_Branches_CompanyId_BranchId",
                table: "InventoryAdjustments",
                columns: new[] { "CompanyId", "BranchId" },
                principalTable: "Branches",
                principalColumns: new[] { "CompanyId", "Id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_InventoryReservations_Branches_BranchId",
                table: "InventoryReservations",
                column: "BranchId",
                principalTable: "Branches",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_InventoryReservations_Branches_CompanyId_BranchId",
                table: "InventoryReservations",
                columns: new[] { "CompanyId", "BranchId" },
                principalTable: "Branches",
                principalColumns: new[] { "CompanyId", "Id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_InventoryStockCounts_Branches_BranchId",
                table: "InventoryStockCounts",
                column: "BranchId",
                principalTable: "Branches",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_InventoryStockCounts_Branches_CompanyId_BranchId",
                table: "InventoryStockCounts",
                columns: new[] { "CompanyId", "BranchId" },
                principalTable: "Branches",
                principalColumns: new[] { "CompanyId", "Id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_InventoryTransfers_Branches_BranchId",
                table: "InventoryTransfers",
                column: "BranchId",
                principalTable: "Branches",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_InventoryTransfers_Branches_CompanyId_BranchId",
                table: "InventoryTransfers",
                columns: new[] { "CompanyId", "BranchId" },
                principalTable: "Branches",
                principalColumns: new[] { "CompanyId", "Id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_JournalEntries_Branches_CompanyId_BranchId",
                table: "JournalEntries",
                columns: new[] { "CompanyId", "BranchId" },
                principalTable: "Branches",
                principalColumns: new[] { "CompanyId", "Id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_JournalScheduleOccurrences_Branches_BranchId",
                table: "JournalScheduleOccurrences",
                column: "BranchId",
                principalTable: "Branches",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_JournalScheduleOccurrences_Branches_CompanyId_BranchId",
                table: "JournalScheduleOccurrences",
                columns: new[] { "CompanyId", "BranchId" },
                principalTable: "Branches",
                principalColumns: new[] { "CompanyId", "Id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_JournalSchedules_Branches_CompanyId_BranchId",
                table: "JournalSchedules",
                columns: new[] { "CompanyId", "BranchId" },
                principalTable: "Branches",
                principalColumns: new[] { "CompanyId", "Id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Leads_Branches_BranchId",
                table: "Leads",
                column: "BranchId",
                principalTable: "Branches",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Leads_Branches_CompanyId_BranchId",
                table: "Leads",
                columns: new[] { "CompanyId", "BranchId" },
                principalTable: "Branches",
                principalColumns: new[] { "CompanyId", "Id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_OpenItems_Branches_CompanyId_BranchId",
                table: "OpenItems",
                columns: new[] { "CompanyId", "BranchId" },
                principalTable: "Branches",
                principalColumns: new[] { "CompanyId", "Id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Opportunities_Branches_BranchId",
                table: "Opportunities",
                column: "BranchId",
                principalTable: "Branches",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Opportunities_Branches_CompanyId_BranchId",
                table: "Opportunities",
                columns: new[] { "CompanyId", "BranchId" },
                principalTable: "Branches",
                principalColumns: new[] { "CompanyId", "Id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_OpportunityActivities_Branches_BranchId",
                table: "OpportunityActivities",
                column: "BranchId",
                principalTable: "Branches",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_OpportunityActivities_Branches_CompanyId_BranchId",
                table: "OpportunityActivities",
                columns: new[] { "CompanyId", "BranchId" },
                principalTable: "Branches",
                principalColumns: new[] { "CompanyId", "Id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_OrderDeliveries_Branches_BranchId",
                table: "OrderDeliveries",
                column: "BranchId",
                principalTable: "Branches",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_OrderDeliveries_Branches_CompanyId_BranchId",
                table: "OrderDeliveries",
                columns: new[] { "CompanyId", "BranchId" },
                principalTable: "Branches",
                principalColumns: new[] { "CompanyId", "Id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PaymentInstruments_Branches_BranchId",
                table: "PaymentInstruments",
                column: "BranchId",
                principalTable: "Branches",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PaymentInstruments_Branches_CompanyId_BranchId",
                table: "PaymentInstruments",
                columns: new[] { "CompanyId", "BranchId" },
                principalTable: "Branches",
                principalColumns: new[] { "CompanyId", "Id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Payments_Branches_CompanyId_BranchId",
                table: "Payments",
                columns: new[] { "CompanyId", "BranchId" },
                principalTable: "Branches",
                principalColumns: new[] { "CompanyId", "Id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PaymentWithholdings_Branches_BranchId",
                table: "PaymentWithholdings",
                column: "BranchId",
                principalTable: "Branches",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PaymentWithholdings_Branches_CompanyId_BranchId",
                table: "PaymentWithholdings",
                columns: new[] { "CompanyId", "BranchId" },
                principalTable: "Branches",
                principalColumns: new[] { "CompanyId", "Id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PurchaseOrders_Branches_CompanyId_BranchId",
                table: "PurchaseOrders",
                columns: new[] { "CompanyId", "BranchId" },
                principalTable: "Branches",
                principalColumns: new[] { "CompanyId", "Id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PurchaseReceipts_Branches_CompanyId_BranchId",
                table: "PurchaseReceipts",
                columns: new[] { "CompanyId", "BranchId" },
                principalTable: "Branches",
                principalColumns: new[] { "CompanyId", "Id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PurchaseRequests_Branches_CompanyId_BranchId",
                table: "PurchaseRequests",
                columns: new[] { "CompanyId", "BranchId" },
                principalTable: "Branches",
                principalColumns: new[] { "CompanyId", "Id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PurchaseRfqs_Branches_CompanyId_BranchId",
                table: "PurchaseRfqs",
                columns: new[] { "CompanyId", "BranchId" },
                principalTable: "Branches",
                principalColumns: new[] { "CompanyId", "Id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Quotations_Branches_BranchId",
                table: "Quotations",
                column: "BranchId",
                principalTable: "Branches",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Quotations_Branches_CompanyId_BranchId",
                table: "Quotations",
                columns: new[] { "CompanyId", "BranchId" },
                principalTable: "Branches",
                principalColumns: new[] { "CompanyId", "Id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ReturnOffsets_Branches_BranchId",
                table: "ReturnOffsets",
                column: "BranchId",
                principalTable: "Branches",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ReturnOffsets_Branches_CompanyId_BranchId",
                table: "ReturnOffsets",
                columns: new[] { "CompanyId", "BranchId" },
                principalTable: "Branches",
                principalColumns: new[] { "CompanyId", "Id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SalesGoodsIssues_Branches_BranchId",
                table: "SalesGoodsIssues",
                column: "BranchId",
                principalTable: "Branches",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SalesGoodsIssues_Branches_CompanyId_BranchId",
                table: "SalesGoodsIssues",
                columns: new[] { "CompanyId", "BranchId" },
                principalTable: "Branches",
                principalColumns: new[] { "CompanyId", "Id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SalesInvoices_Branches_CompanyId_BranchId",
                table: "SalesInvoices",
                columns: new[] { "CompanyId", "BranchId" },
                principalTable: "Branches",
                principalColumns: new[] { "CompanyId", "Id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SalesOrders_Branches_BranchId",
                table: "SalesOrders",
                column: "BranchId",
                principalTable: "Branches",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SalesOrders_Branches_CompanyId_BranchId",
                table: "SalesOrders",
                columns: new[] { "CompanyId", "BranchId" },
                principalTable: "Branches",
                principalColumns: new[] { "CompanyId", "Id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ServiceAssignments_Branches_BranchId",
                table: "ServiceAssignments",
                column: "BranchId",
                principalTable: "Branches",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ServiceAssignments_Branches_CompanyId_BranchId",
                table: "ServiceAssignments",
                columns: new[] { "CompanyId", "BranchId" },
                principalTable: "Branches",
                principalColumns: new[] { "CompanyId", "Id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ServiceCases_Branches_BranchId",
                table: "ServiceCases",
                column: "BranchId",
                principalTable: "Branches",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ServiceCases_Branches_CompanyId_BranchId",
                table: "ServiceCases",
                columns: new[] { "CompanyId", "BranchId" },
                principalTable: "Branches",
                principalColumns: new[] { "CompanyId", "Id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_StockLedgerEntries_Branches_BranchId",
                table: "StockLedgerEntries",
                column: "BranchId",
                principalTable: "Branches",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_StockLedgerEntries_Branches_CompanyId_BranchId",
                table: "StockLedgerEntries",
                columns: new[] { "CompanyId", "BranchId" },
                principalTable: "Branches",
                principalColumns: new[] { "CompanyId", "Id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_StockUnitEvents_Branches_BranchId",
                table: "StockUnitEvents",
                column: "BranchId",
                principalTable: "Branches",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_StockUnitEvents_Branches_CompanyId_BranchId",
                table: "StockUnitEvents",
                columns: new[] { "CompanyId", "BranchId" },
                principalTable: "Branches",
                principalColumns: new[] { "CompanyId", "Id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SupplierBids_Branches_BranchId",
                table: "SupplierBids",
                column: "BranchId",
                principalTable: "Branches",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SupplierBids_Branches_CompanyId_BranchId",
                table: "SupplierBids",
                columns: new[] { "CompanyId", "BranchId" },
                principalTable: "Branches",
                principalColumns: new[] { "CompanyId", "Id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SupplierInvoices_Branches_CompanyId_BranchId",
                table: "SupplierInvoices",
                columns: new[] { "CompanyId", "BranchId" },
                principalTable: "Branches",
                principalColumns: new[] { "CompanyId", "Id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SupplierQualificationReviews_Branches_CompanyId_BranchId",
                table: "SupplierQualificationReviews",
                columns: new[] { "CompanyId", "BranchId" },
                principalTable: "Branches",
                principalColumns: new[] { "CompanyId", "Id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SupplierRefundOffsets_Branches_BranchId",
                table: "SupplierRefundOffsets",
                column: "BranchId",
                principalTable: "Branches",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SupplierRefundOffsets_Branches_CompanyId_BranchId",
                table: "SupplierRefundOffsets",
                columns: new[] { "CompanyId", "BranchId" },
                principalTable: "Branches",
                principalColumns: new[] { "CompanyId", "Id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SupplierRefunds_Branches_BranchId",
                table: "SupplierRefunds",
                column: "BranchId",
                principalTable: "Branches",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SupplierRefunds_Branches_CompanyId_BranchId",
                table: "SupplierRefunds",
                columns: new[] { "CompanyId", "BranchId" },
                principalTable: "Branches",
                principalColumns: new[] { "CompanyId", "Id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_TradeReturns_Branches_CompanyId_BranchId",
                table: "TradeReturns",
                columns: new[] { "CompanyId", "BranchId" },
                principalTable: "Branches",
                principalColumns: new[] { "CompanyId", "Id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_WorkOrders_Branches_CompanyId_BranchId",
                table: "WorkOrders",
                columns: new[] { "CompanyId", "BranchId" },
                principalTable: "Branches",
                principalColumns: new[] { "CompanyId", "Id" },
                onDelete: ReferentialAction.Restrict);

            TransactionOwnershipBackfill.Apply(migrationBuilder);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_AdvanceApplications_Branches_BranchId",
                table: "AdvanceApplications");

            migrationBuilder.DropForeignKey(
                name: "FK_AdvanceApplications_Branches_CompanyId_BranchId",
                table: "AdvanceApplications");

            migrationBuilder.DropForeignKey(
                name: "FK_BudgetCommitments_Branches_BranchId",
                table: "BudgetCommitments");

            migrationBuilder.DropForeignKey(
                name: "FK_BudgetCommitments_Branches_CompanyId_BranchId",
                table: "BudgetCommitments");

            migrationBuilder.DropForeignKey(
                name: "FK_BudgetJournalApplications_Branches_BranchId",
                table: "BudgetJournalApplications");

            migrationBuilder.DropForeignKey(
                name: "FK_BudgetJournalApplications_Branches_CompanyId_BranchId",
                table: "BudgetJournalApplications");

            migrationBuilder.DropForeignKey(
                name: "FK_BudgetVersions_Branches_CompanyId_BranchId",
                table: "BudgetVersions");

            migrationBuilder.DropForeignKey(
                name: "FK_ForeignCurrencyOpenings_Branches_CompanyId_BranchId",
                table: "ForeignCurrencyOpenings");

            migrationBuilder.DropForeignKey(
                name: "FK_FxValuationRuns_Branches_CompanyId_BranchId",
                table: "FxValuationRuns");

            migrationBuilder.DropForeignKey(
                name: "FK_InventoryAdjustments_Branches_BranchId",
                table: "InventoryAdjustments");

            migrationBuilder.DropForeignKey(
                name: "FK_InventoryAdjustments_Branches_CompanyId_BranchId",
                table: "InventoryAdjustments");

            migrationBuilder.DropForeignKey(
                name: "FK_InventoryReservations_Branches_BranchId",
                table: "InventoryReservations");

            migrationBuilder.DropForeignKey(
                name: "FK_InventoryReservations_Branches_CompanyId_BranchId",
                table: "InventoryReservations");

            migrationBuilder.DropForeignKey(
                name: "FK_InventoryStockCounts_Branches_BranchId",
                table: "InventoryStockCounts");

            migrationBuilder.DropForeignKey(
                name: "FK_InventoryStockCounts_Branches_CompanyId_BranchId",
                table: "InventoryStockCounts");

            migrationBuilder.DropForeignKey(
                name: "FK_InventoryTransfers_Branches_BranchId",
                table: "InventoryTransfers");

            migrationBuilder.DropForeignKey(
                name: "FK_InventoryTransfers_Branches_CompanyId_BranchId",
                table: "InventoryTransfers");

            migrationBuilder.DropForeignKey(
                name: "FK_JournalEntries_Branches_CompanyId_BranchId",
                table: "JournalEntries");

            migrationBuilder.DropForeignKey(
                name: "FK_JournalScheduleOccurrences_Branches_BranchId",
                table: "JournalScheduleOccurrences");

            migrationBuilder.DropForeignKey(
                name: "FK_JournalScheduleOccurrences_Branches_CompanyId_BranchId",
                table: "JournalScheduleOccurrences");

            migrationBuilder.DropForeignKey(
                name: "FK_JournalSchedules_Branches_CompanyId_BranchId",
                table: "JournalSchedules");

            migrationBuilder.DropForeignKey(
                name: "FK_Leads_Branches_BranchId",
                table: "Leads");

            migrationBuilder.DropForeignKey(
                name: "FK_Leads_Branches_CompanyId_BranchId",
                table: "Leads");

            migrationBuilder.DropForeignKey(
                name: "FK_OpenItems_Branches_CompanyId_BranchId",
                table: "OpenItems");

            migrationBuilder.DropForeignKey(
                name: "FK_Opportunities_Branches_BranchId",
                table: "Opportunities");

            migrationBuilder.DropForeignKey(
                name: "FK_Opportunities_Branches_CompanyId_BranchId",
                table: "Opportunities");

            migrationBuilder.DropForeignKey(
                name: "FK_OpportunityActivities_Branches_BranchId",
                table: "OpportunityActivities");

            migrationBuilder.DropForeignKey(
                name: "FK_OpportunityActivities_Branches_CompanyId_BranchId",
                table: "OpportunityActivities");

            migrationBuilder.DropForeignKey(
                name: "FK_OrderDeliveries_Branches_BranchId",
                table: "OrderDeliveries");

            migrationBuilder.DropForeignKey(
                name: "FK_OrderDeliveries_Branches_CompanyId_BranchId",
                table: "OrderDeliveries");

            migrationBuilder.DropForeignKey(
                name: "FK_PaymentInstruments_Branches_BranchId",
                table: "PaymentInstruments");

            migrationBuilder.DropForeignKey(
                name: "FK_PaymentInstruments_Branches_CompanyId_BranchId",
                table: "PaymentInstruments");

            migrationBuilder.DropForeignKey(
                name: "FK_Payments_Branches_CompanyId_BranchId",
                table: "Payments");

            migrationBuilder.DropForeignKey(
                name: "FK_PaymentWithholdings_Branches_BranchId",
                table: "PaymentWithholdings");

            migrationBuilder.DropForeignKey(
                name: "FK_PaymentWithholdings_Branches_CompanyId_BranchId",
                table: "PaymentWithholdings");

            migrationBuilder.DropForeignKey(
                name: "FK_PurchaseOrders_Branches_CompanyId_BranchId",
                table: "PurchaseOrders");

            migrationBuilder.DropForeignKey(
                name: "FK_PurchaseReceipts_Branches_CompanyId_BranchId",
                table: "PurchaseReceipts");

            migrationBuilder.DropForeignKey(
                name: "FK_PurchaseRequests_Branches_CompanyId_BranchId",
                table: "PurchaseRequests");

            migrationBuilder.DropForeignKey(
                name: "FK_PurchaseRfqs_Branches_CompanyId_BranchId",
                table: "PurchaseRfqs");

            migrationBuilder.DropForeignKey(
                name: "FK_Quotations_Branches_BranchId",
                table: "Quotations");

            migrationBuilder.DropForeignKey(
                name: "FK_Quotations_Branches_CompanyId_BranchId",
                table: "Quotations");

            migrationBuilder.DropForeignKey(
                name: "FK_ReturnOffsets_Branches_BranchId",
                table: "ReturnOffsets");

            migrationBuilder.DropForeignKey(
                name: "FK_ReturnOffsets_Branches_CompanyId_BranchId",
                table: "ReturnOffsets");

            migrationBuilder.DropForeignKey(
                name: "FK_SalesGoodsIssues_Branches_BranchId",
                table: "SalesGoodsIssues");

            migrationBuilder.DropForeignKey(
                name: "FK_SalesGoodsIssues_Branches_CompanyId_BranchId",
                table: "SalesGoodsIssues");

            migrationBuilder.DropForeignKey(
                name: "FK_SalesInvoices_Branches_CompanyId_BranchId",
                table: "SalesInvoices");

            migrationBuilder.DropForeignKey(
                name: "FK_SalesOrders_Branches_BranchId",
                table: "SalesOrders");

            migrationBuilder.DropForeignKey(
                name: "FK_SalesOrders_Branches_CompanyId_BranchId",
                table: "SalesOrders");

            migrationBuilder.DropForeignKey(
                name: "FK_ServiceAssignments_Branches_BranchId",
                table: "ServiceAssignments");

            migrationBuilder.DropForeignKey(
                name: "FK_ServiceAssignments_Branches_CompanyId_BranchId",
                table: "ServiceAssignments");

            migrationBuilder.DropForeignKey(
                name: "FK_ServiceCases_Branches_BranchId",
                table: "ServiceCases");

            migrationBuilder.DropForeignKey(
                name: "FK_ServiceCases_Branches_CompanyId_BranchId",
                table: "ServiceCases");

            migrationBuilder.DropForeignKey(
                name: "FK_StockLedgerEntries_Branches_BranchId",
                table: "StockLedgerEntries");

            migrationBuilder.DropForeignKey(
                name: "FK_StockLedgerEntries_Branches_CompanyId_BranchId",
                table: "StockLedgerEntries");

            migrationBuilder.DropForeignKey(
                name: "FK_StockUnitEvents_Branches_BranchId",
                table: "StockUnitEvents");

            migrationBuilder.DropForeignKey(
                name: "FK_StockUnitEvents_Branches_CompanyId_BranchId",
                table: "StockUnitEvents");

            migrationBuilder.DropForeignKey(
                name: "FK_SupplierBids_Branches_BranchId",
                table: "SupplierBids");

            migrationBuilder.DropForeignKey(
                name: "FK_SupplierBids_Branches_CompanyId_BranchId",
                table: "SupplierBids");

            migrationBuilder.DropForeignKey(
                name: "FK_SupplierInvoices_Branches_CompanyId_BranchId",
                table: "SupplierInvoices");

            migrationBuilder.DropForeignKey(
                name: "FK_SupplierQualificationReviews_Branches_CompanyId_BranchId",
                table: "SupplierQualificationReviews");

            migrationBuilder.DropForeignKey(
                name: "FK_SupplierRefundOffsets_Branches_BranchId",
                table: "SupplierRefundOffsets");

            migrationBuilder.DropForeignKey(
                name: "FK_SupplierRefundOffsets_Branches_CompanyId_BranchId",
                table: "SupplierRefundOffsets");

            migrationBuilder.DropForeignKey(
                name: "FK_SupplierRefunds_Branches_BranchId",
                table: "SupplierRefunds");

            migrationBuilder.DropForeignKey(
                name: "FK_SupplierRefunds_Branches_CompanyId_BranchId",
                table: "SupplierRefunds");

            migrationBuilder.DropForeignKey(
                name: "FK_TradeReturns_Branches_CompanyId_BranchId",
                table: "TradeReturns");

            migrationBuilder.DropForeignKey(
                name: "FK_WorkOrders_Branches_CompanyId_BranchId",
                table: "WorkOrders");

            migrationBuilder.DropIndex(
                name: "IX_WorkOrders_CompanyId_BranchId",
                table: "WorkOrders");

            migrationBuilder.DropIndex(
                name: "IX_TradeReturns_CompanyId_BranchId",
                table: "TradeReturns");

            migrationBuilder.DropIndex(
                name: "IX_SupplierRefunds_BranchId",
                table: "SupplierRefunds");

            migrationBuilder.DropIndex(
                name: "IX_SupplierRefunds_CompanyId_BranchId",
                table: "SupplierRefunds");

            migrationBuilder.DropIndex(
                name: "IX_SupplierRefundOffsets_BranchId",
                table: "SupplierRefundOffsets");

            migrationBuilder.DropIndex(
                name: "IX_SupplierRefundOffsets_CompanyId_BranchId",
                table: "SupplierRefundOffsets");

            migrationBuilder.DropIndex(
                name: "IX_SupplierQualificationReviews_CompanyId_BranchId",
                table: "SupplierQualificationReviews");

            migrationBuilder.DropIndex(
                name: "IX_SupplierInvoices_CompanyId_BranchId",
                table: "SupplierInvoices");

            migrationBuilder.DropIndex(
                name: "IX_SupplierBids_BranchId",
                table: "SupplierBids");

            migrationBuilder.DropIndex(
                name: "IX_SupplierBids_CompanyId_BranchId",
                table: "SupplierBids");

            migrationBuilder.DropIndex(
                name: "IX_StockUnitEvents_BranchId",
                table: "StockUnitEvents");

            migrationBuilder.DropIndex(
                name: "IX_StockUnitEvents_CompanyId_BranchId",
                table: "StockUnitEvents");

            migrationBuilder.DropIndex(
                name: "IX_StockLedgerEntries_BranchId",
                table: "StockLedgerEntries");

            migrationBuilder.DropIndex(
                name: "IX_StockLedgerEntries_CompanyId_BranchId",
                table: "StockLedgerEntries");

            migrationBuilder.DropIndex(
                name: "IX_ServiceCases_BranchId",
                table: "ServiceCases");

            migrationBuilder.DropIndex(
                name: "IX_ServiceCases_CompanyId_BranchId",
                table: "ServiceCases");

            migrationBuilder.DropIndex(
                name: "IX_ServiceAssignments_BranchId",
                table: "ServiceAssignments");

            migrationBuilder.DropIndex(
                name: "IX_ServiceAssignments_CompanyId_BranchId",
                table: "ServiceAssignments");

            migrationBuilder.DropIndex(
                name: "IX_SalesOrders_BranchId",
                table: "SalesOrders");

            migrationBuilder.DropIndex(
                name: "IX_SalesOrders_CompanyId_BranchId",
                table: "SalesOrders");

            migrationBuilder.DropIndex(
                name: "IX_SalesInvoices_CompanyId_BranchId",
                table: "SalesInvoices");

            migrationBuilder.DropIndex(
                name: "IX_SalesGoodsIssues_BranchId",
                table: "SalesGoodsIssues");

            migrationBuilder.DropIndex(
                name: "IX_SalesGoodsIssues_CompanyId_BranchId",
                table: "SalesGoodsIssues");

            migrationBuilder.DropIndex(
                name: "IX_ReturnOffsets_BranchId",
                table: "ReturnOffsets");

            migrationBuilder.DropIndex(
                name: "IX_ReturnOffsets_CompanyId_BranchId",
                table: "ReturnOffsets");

            migrationBuilder.DropIndex(
                name: "IX_Quotations_BranchId",
                table: "Quotations");

            migrationBuilder.DropIndex(
                name: "IX_Quotations_CompanyId_BranchId",
                table: "Quotations");

            migrationBuilder.DropIndex(
                name: "IX_PurchaseRfqs_CompanyId_BranchId",
                table: "PurchaseRfqs");

            migrationBuilder.DropIndex(
                name: "IX_PurchaseRequests_CompanyId_BranchId",
                table: "PurchaseRequests");

            migrationBuilder.DropIndex(
                name: "IX_PurchaseReceipts_CompanyId_BranchId",
                table: "PurchaseReceipts");

            migrationBuilder.DropIndex(
                name: "IX_PurchaseOrders_CompanyId_BranchId",
                table: "PurchaseOrders");

            migrationBuilder.DropIndex(
                name: "IX_PaymentWithholdings_BranchId",
                table: "PaymentWithholdings");

            migrationBuilder.DropIndex(
                name: "IX_PaymentWithholdings_CompanyId_BranchId",
                table: "PaymentWithholdings");

            migrationBuilder.DropIndex(
                name: "IX_Payments_CompanyId_BranchId",
                table: "Payments");

            migrationBuilder.DropIndex(
                name: "IX_PaymentInstruments_BranchId",
                table: "PaymentInstruments");

            migrationBuilder.DropIndex(
                name: "IX_PaymentInstruments_CompanyId_BranchId",
                table: "PaymentInstruments");

            migrationBuilder.DropIndex(
                name: "IX_OrderDeliveries_BranchId",
                table: "OrderDeliveries");

            migrationBuilder.DropIndex(
                name: "IX_OrderDeliveries_CompanyId_BranchId",
                table: "OrderDeliveries");

            migrationBuilder.DropIndex(
                name: "IX_OpportunityActivities_BranchId",
                table: "OpportunityActivities");

            migrationBuilder.DropIndex(
                name: "IX_OpportunityActivities_CompanyId_BranchId",
                table: "OpportunityActivities");

            migrationBuilder.DropIndex(
                name: "IX_Opportunities_BranchId",
                table: "Opportunities");

            migrationBuilder.DropIndex(
                name: "IX_Opportunities_CompanyId_BranchId",
                table: "Opportunities");

            migrationBuilder.DropIndex(
                name: "IX_OpenItems_CompanyId_BranchId",
                table: "OpenItems");

            migrationBuilder.DropIndex(
                name: "IX_Leads_BranchId",
                table: "Leads");

            migrationBuilder.DropIndex(
                name: "IX_Leads_CompanyId_BranchId",
                table: "Leads");

            migrationBuilder.DropIndex(
                name: "IX_JournalSchedules_CompanyId_BranchId",
                table: "JournalSchedules");

            migrationBuilder.DropIndex(
                name: "IX_JournalScheduleOccurrences_BranchId",
                table: "JournalScheduleOccurrences");

            migrationBuilder.DropIndex(
                name: "IX_JournalScheduleOccurrences_CompanyId_BranchId",
                table: "JournalScheduleOccurrences");

            migrationBuilder.DropIndex(
                name: "IX_JournalEntries_CompanyId_BranchId",
                table: "JournalEntries");

            migrationBuilder.DropIndex(
                name: "IX_InventoryTransfers_BranchId",
                table: "InventoryTransfers");

            migrationBuilder.DropIndex(
                name: "IX_InventoryTransfers_CompanyId_BranchId",
                table: "InventoryTransfers");

            migrationBuilder.DropIndex(
                name: "IX_InventoryStockCounts_BranchId",
                table: "InventoryStockCounts");

            migrationBuilder.DropIndex(
                name: "IX_InventoryStockCounts_CompanyId_BranchId",
                table: "InventoryStockCounts");

            migrationBuilder.DropIndex(
                name: "IX_InventoryReservations_BranchId",
                table: "InventoryReservations");

            migrationBuilder.DropIndex(
                name: "IX_InventoryReservations_CompanyId_BranchId",
                table: "InventoryReservations");

            migrationBuilder.DropIndex(
                name: "IX_InventoryAdjustments_BranchId",
                table: "InventoryAdjustments");

            migrationBuilder.DropIndex(
                name: "IX_InventoryAdjustments_CompanyId_BranchId",
                table: "InventoryAdjustments");

            migrationBuilder.DropIndex(
                name: "IX_FxValuationRuns_CompanyId_BranchId",
                table: "FxValuationRuns");

            migrationBuilder.DropIndex(
                name: "IX_ForeignCurrencyOpenings_CompanyId_BranchId",
                table: "ForeignCurrencyOpenings");

            migrationBuilder.DropIndex(
                name: "IX_BudgetVersions_CompanyId_BranchId",
                table: "BudgetVersions");

            migrationBuilder.DropIndex(
                name: "IX_BudgetJournalApplications_BranchId",
                table: "BudgetJournalApplications");

            migrationBuilder.DropIndex(
                name: "IX_BudgetJournalApplications_CompanyId_BranchId",
                table: "BudgetJournalApplications");

            migrationBuilder.DropIndex(
                name: "IX_BudgetCommitments_BranchId",
                table: "BudgetCommitments");

            migrationBuilder.DropIndex(
                name: "IX_BudgetCommitments_CompanyId_BranchId",
                table: "BudgetCommitments");

            migrationBuilder.CreateIndex(
                name: "IX_Branches_CompanyId",
                table: "Branches",
                column: "CompanyId");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_Branches_CompanyId_Id",
                table: "Branches");

            migrationBuilder.DropIndex(
                name: "IX_AdvanceApplications_BranchId",
                table: "AdvanceApplications");

            migrationBuilder.DropIndex(
                name: "IX_AdvanceApplications_CompanyId_BranchId",
                table: "AdvanceApplications");

            migrationBuilder.DropColumn(
                name: "CompanyId",
                table: "WorkOrders");

            migrationBuilder.DropColumn(
                name: "CompanyId",
                table: "TradeReturns");

            migrationBuilder.DropColumn(
                name: "BranchId",
                table: "SupplierRefunds");

            migrationBuilder.DropColumn(
                name: "CompanyId",
                table: "SupplierRefunds");

            migrationBuilder.DropColumn(
                name: "BranchId",
                table: "SupplierRefundOffsets");

            migrationBuilder.DropColumn(
                name: "CompanyId",
                table: "SupplierRefundOffsets");

            migrationBuilder.DropColumn(
                name: "CompanyId",
                table: "SupplierQualificationReviews");

            migrationBuilder.DropColumn(
                name: "CompanyId",
                table: "SupplierInvoices");

            migrationBuilder.DropColumn(
                name: "BranchId",
                table: "SupplierBids");

            migrationBuilder.DropColumn(
                name: "CompanyId",
                table: "SupplierBids");

            migrationBuilder.DropColumn(
                name: "CompanyId",
                table: "StockUnitEvents");

            migrationBuilder.DropColumn(
                name: "BranchId",
                table: "StockLedgerEntries");

            migrationBuilder.DropColumn(
                name: "CompanyId",
                table: "StockLedgerEntries");

            migrationBuilder.DropColumn(
                name: "BranchId",
                table: "ServiceCases");

            migrationBuilder.DropColumn(
                name: "CompanyId",
                table: "ServiceCases");

            migrationBuilder.DropColumn(
                name: "BranchId",
                table: "ServiceAssignments");

            migrationBuilder.DropColumn(
                name: "CompanyId",
                table: "ServiceAssignments");

            migrationBuilder.DropColumn(
                name: "BranchId",
                table: "SalesOrders");

            migrationBuilder.DropColumn(
                name: "CompanyId",
                table: "SalesOrders");

            migrationBuilder.DropColumn(
                name: "CompanyId",
                table: "SalesInvoices");

            migrationBuilder.DropColumn(
                name: "BranchId",
                table: "SalesGoodsIssues");

            migrationBuilder.DropColumn(
                name: "CompanyId",
                table: "SalesGoodsIssues");

            migrationBuilder.DropColumn(
                name: "BranchId",
                table: "ReturnOffsets");

            migrationBuilder.DropColumn(
                name: "CompanyId",
                table: "ReturnOffsets");

            migrationBuilder.DropColumn(
                name: "BranchId",
                table: "Quotations");

            migrationBuilder.DropColumn(
                name: "CompanyId",
                table: "Quotations");

            migrationBuilder.DropColumn(
                name: "CompanyId",
                table: "PurchaseRfqs");

            migrationBuilder.DropColumn(
                name: "CompanyId",
                table: "PurchaseRequests");

            migrationBuilder.DropColumn(
                name: "CompanyId",
                table: "PurchaseReceipts");

            migrationBuilder.DropColumn(
                name: "CompanyId",
                table: "PurchaseOrders");

            migrationBuilder.DropColumn(
                name: "BranchId",
                table: "PaymentWithholdings");

            migrationBuilder.DropColumn(
                name: "CompanyId",
                table: "PaymentWithholdings");

            migrationBuilder.DropColumn(
                name: "CompanyId",
                table: "Payments");

            migrationBuilder.DropColumn(
                name: "BranchId",
                table: "PaymentInstruments");

            migrationBuilder.DropColumn(
                name: "CompanyId",
                table: "PaymentInstruments");

            migrationBuilder.DropColumn(
                name: "BranchId",
                table: "OrderDeliveries");

            migrationBuilder.DropColumn(
                name: "CompanyId",
                table: "OrderDeliveries");

            migrationBuilder.DropColumn(
                name: "BranchId",
                table: "OpportunityActivities");

            migrationBuilder.DropColumn(
                name: "CompanyId",
                table: "OpportunityActivities");

            migrationBuilder.DropColumn(
                name: "BranchId",
                table: "Opportunities");

            migrationBuilder.DropColumn(
                name: "CompanyId",
                table: "Opportunities");

            migrationBuilder.DropColumn(
                name: "CompanyId",
                table: "OpenItems");

            migrationBuilder.DropColumn(
                name: "BranchId",
                table: "Leads");

            migrationBuilder.DropColumn(
                name: "CompanyId",
                table: "Leads");

            migrationBuilder.DropColumn(
                name: "CompanyId",
                table: "JournalSchedules");

            migrationBuilder.DropColumn(
                name: "BranchId",
                table: "JournalScheduleOccurrences");

            migrationBuilder.DropColumn(
                name: "CompanyId",
                table: "JournalScheduleOccurrences");

            migrationBuilder.DropColumn(
                name: "CompanyId",
                table: "JournalEntries");

            migrationBuilder.DropColumn(
                name: "BranchId",
                table: "InventoryTransfers");

            migrationBuilder.DropColumn(
                name: "CompanyId",
                table: "InventoryTransfers");

            migrationBuilder.DropColumn(
                name: "BranchId",
                table: "InventoryStockCounts");

            migrationBuilder.DropColumn(
                name: "CompanyId",
                table: "InventoryStockCounts");

            migrationBuilder.DropColumn(
                name: "BranchId",
                table: "InventoryReservations");

            migrationBuilder.DropColumn(
                name: "CompanyId",
                table: "InventoryReservations");

            migrationBuilder.DropColumn(
                name: "BranchId",
                table: "InventoryAdjustments");

            migrationBuilder.DropColumn(
                name: "CompanyId",
                table: "InventoryAdjustments");

            migrationBuilder.DropColumn(
                name: "CompanyId",
                table: "FxValuationRuns");

            migrationBuilder.DropColumn(
                name: "CompanyId",
                table: "ForeignCurrencyOpenings");

            migrationBuilder.DropColumn(
                name: "CompanyId",
                table: "BudgetVersions");

            migrationBuilder.DropColumn(
                name: "BranchId",
                table: "BudgetJournalApplications");

            migrationBuilder.DropColumn(
                name: "CompanyId",
                table: "BudgetJournalApplications");

            migrationBuilder.DropColumn(
                name: "BranchId",
                table: "BudgetCommitments");

            migrationBuilder.DropColumn(
                name: "CompanyId",
                table: "BudgetCommitments");

            migrationBuilder.DropColumn(
                name: "BranchId",
                table: "AdvanceApplications");

            migrationBuilder.DropColumn(
                name: "CompanyId",
                table: "AdvanceApplications");
        }
    }
}
