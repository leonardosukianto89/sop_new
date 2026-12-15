using Microsoft.EntityFrameworkCore.Migrations;

namespace SOPDB.Migrations;

// This backfill is specific to the first transaction ownership migrations.
internal static class TransactionOwnershipBackfill
{
    public static void Apply(MigrationBuilder migration)
    {
        var postgres = migration.ActiveProvider == "Npgsql.EntityFrameworkCore.PostgreSQL";
        var delimiter = postgres ? '"' : '`';
        string Q(string identifier) => $"{delimiter}{identifier}{delimiter}";
        string Col(string alias, string column) => $"{alias}.{Q(column)}";

        void Branch(string table, string select) =>
            migration.Sql($"UPDATE {Q(table)} AS t SET {Q("BranchId")} = ({select}) WHERE {Col("t", "BranchId")} IS NULL");

        void From(string table, string source, string key) =>
            Branch(table, $"SELECT {Col("s", "BranchId")} FROM {Q(source)} s WHERE {Col("s", "Id")} = {Col("t", key)}");

        string Unique(string column) =>
            $"CASE WHEN COUNT(DISTINCT {column}) = 1 THEN " +
            (postgres ? $"CAST(MIN(CAST({column} AS text)) AS uuid) END" : $"MIN({column}) END");

        // Warehouse and explicit parent links have priority over any fallback.
        Branch("SalesOrders", $"SELECT {Unique(Col("w", "BranchId"))} FROM {Q("SalesOrderLines")} l " +
            $"JOIN {Q("Warehouses")} w ON {Col("w", "Id")} = {Col("l", "WarehouseId")} WHERE {Col("l", "SalesOrderId")} = {Col("t", "Id")}");
        foreach (var (table, key) in new[]
        {
            ("InventoryTransfers", "SourceWarehouseId"), ("InventoryAdjustments", "WarehouseId"),
            ("InventoryStockCounts", "WarehouseId"), ("InventoryReservations", "WarehouseId"),
            ("StockLedgerEntries", "WarehouseId")
        })
            From(table, "Warehouses", key);
        Branch("StockUnitEvents", $"SELECT {Col("w", "BranchId")} FROM {Q("Warehouses")} w " +
            $"WHERE {Col("w", "Id")} = COALESCE({Col("t", "ToWarehouseId")}, {Col("t", "FromWarehouseId")})");

        // A single Branch in the database resolves records with no source context.
        // Multi-branch records without evidence are kept available for classification.
        var singleBranch = $"SELECT {Unique(Col("b", "Id"))} FROM {Q("Branches")} b";
        Branch("Leads", singleBranch);
        From("Opportunities", "Leads", "LeadId");
        From("Opportunities", "BusinessPartners", "BusinessPartnerId");
        Branch("Opportunities", singleBranch);
        From("OpportunityActivities", "Opportunities", "OpportunityId");
        From("Quotations", "Opportunities", "OpportunityId");
        From("Quotations", "BusinessPartners", "CustomerId");
        Branch("Quotations", singleBranch);

        // A historical Sales Order with multiple warehouse branches has no single owner to infer.
        migration.Sql($"UPDATE {Q("SalesOrders")} AS t SET {Q("BranchId")} = (" +
            $"SELECT {Col("q", "BranchId")} FROM {Q("Quotations")} q WHERE {Col("q", "Id")} = {Col("t", "QuotationId")}) " +
            $"WHERE {Col("t", "BranchId")} IS NULL AND NOT EXISTS (SELECT 1 FROM {Q("SalesOrderLines")} l " +
            $"WHERE {Col("l", "SalesOrderId")} = {Col("t", "Id")} AND {Col("l", "WarehouseId")} IS NOT NULL)");
        Branch("SalesOrders", singleBranch);
        From("SalesGoodsIssues", "SalesOrders", "SalesOrderId");
        Branch("OrderDeliveries", $"SELECT {Unique(Col("o", "BranchId"))} FROM {Q("SalesOrderDeliveries")} l " +
            $"JOIN {Q("SalesOrders")} o ON {Col("o", "Id")} = {Col("l", "SalesOrderId")} WHERE {Col("l", "OrderDeliveryId")} = {Col("t", "Id")} " +
            $"HAVING COUNT({Col("o", "BranchId")}) = COUNT(*)");

        From("ServiceCases", "BusinessPartners", "BusinessPartnerId");
        Branch("ServiceCases", singleBranch);
        From("ServiceAssignments", "WorkOrders", "WorkOrderId");
        From("SupplierQualificationReviews", "BusinessPartners", "SupplierId");
        Branch("SupplierQualificationReviews", singleBranch);
        From("SupplierBids", "PurchaseRfqs", "PurchaseRfqId");
        Branch("SupplierRefunds", $"SELECT {Col("r", "BranchId")} FROM {Q("PurchaseReceiptLines")} l " +
            $"JOIN {Q("PurchaseReceipts")} r ON {Col("r", "Id")} = {Col("l", "PurchaseReceiptId")} " +
            $"WHERE {Col("l", "Id")} = {Col("t", "PurchaseReceiptLineId")}");
        From("SupplierRefundOffsets", "SupplierRefunds", "SupplierRefundId");
        From("PaymentInstruments", "Payments", "PaymentId");
        From("PaymentWithholdings", "Payments", "PaymentId");
        From("AdvanceApplications", "OpenItems", "CreditOpenItemId");
        From("ReturnOffsets", "TradeReturns", "TradeReturnId");
        From("JournalScheduleOccurrences", "JournalSchedules", "JournalScheduleId");
        Branch("BudgetCommitments", $"SELECT {Col("v", "BranchId")} FROM {Q("BudgetLines")} l " +
            $"JOIN {Q("BudgetVersions")} v ON {Col("v", "Id")} = {Col("l", "BudgetVersionId")} " +
            $"WHERE {Col("l", "Id")} = {Col("t", "BudgetLineId")}");
        From("BudgetJournalApplications", "JournalEntries", "JournalEntryId");

        foreach (var table in new[]
        {
            "Leads", "Opportunities", "OpportunityActivities", "Quotations", "SalesOrders", "SalesGoodsIssues",
            "OrderDeliveries", "SalesInvoices", "PurchaseRequests", "PurchaseOrders", "PurchaseReceipts", "SupplierInvoices",
            "PurchaseRfqs", "SupplierBids", "SupplierQualificationReviews", "SupplierRefunds", "SupplierRefundOffsets",
            "Payments", "OpenItems", "PaymentInstruments", "PaymentWithholdings", "AdvanceApplications", "ReturnOffsets",
            "TradeReturns", "JournalEntries", "JournalSchedules", "JournalScheduleOccurrences", "ForeignCurrencyOpenings",
            "FxValuationRuns", "BudgetVersions", "BudgetCommitments", "BudgetJournalApplications", "StockUnitEvents",
            "StockLedgerEntries", "InventoryReservations", "InventoryTransfers", "InventoryAdjustments", "InventoryStockCounts",
            "ServiceCases", "WorkOrders", "ServiceAssignments"
        })
            migration.Sql($"UPDATE {Q(table)} AS t SET {Q("CompanyId")} = (SELECT {Col("b", "CompanyId")} FROM {Q("Branches")} b " +
                $"WHERE {Col("b", "Id")} = {Col("t", "BranchId")}) WHERE {Col("t", "BranchId")} IS NOT NULL");
    }
}
