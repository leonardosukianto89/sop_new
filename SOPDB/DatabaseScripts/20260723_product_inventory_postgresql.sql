-- Product & Inventory vertical slice
-- PostgreSQL 14+
-- Jalankan satu kali pada database existing sebelum aplikasi versi ini dijalankan.

BEGIN;

CREATE TABLE IF NOT EXISTS "ProductCategories" (
    "Id" uuid PRIMARY KEY,
    "ParentId" uuid NULL REFERENCES "ProductCategories"("Id") ON DELETE RESTRICT,
    "Code" varchar(30) NOT NULL,
    "Name" varchar(200) NOT NULL,
    "Description" varchar(1000) NULL,
    "IsActive" boolean NOT NULL DEFAULT true,
    "CreatedAt" timestamp with time zone NOT NULL DEFAULT CURRENT_TIMESTAMP
);
CREATE UNIQUE INDEX IF NOT EXISTS "IX_ProductCategories_Code" ON "ProductCategories" ("Code");

CREATE TABLE IF NOT EXISTS "ProductBrands" (
    "Id" uuid PRIMARY KEY,
    "Code" varchar(30) NOT NULL,
    "Name" varchar(200) NOT NULL,
    "Description" varchar(1000) NULL,
    "IsActive" boolean NOT NULL DEFAULT true,
    "CreatedAt" timestamp with time zone NOT NULL DEFAULT CURRENT_TIMESTAMP
);
CREATE UNIQUE INDEX IF NOT EXISTS "IX_ProductBrands_Code" ON "ProductBrands" ("Code");

CREATE TABLE IF NOT EXISTS "ProductTypes" (
    "Id" uuid PRIMARY KEY,
    "Code" varchar(30) NOT NULL,
    "Name" varchar(200) NOT NULL,
    "AllowedItemKind" varchar(30) NULL,
    "DefaultSellable" boolean NOT NULL DEFAULT true,
    "DefaultPurchasable" boolean NOT NULL DEFAULT true,
    "DefaultInventoryItem" boolean NOT NULL DEFAULT true,
    "IsActive" boolean NOT NULL DEFAULT true,
    "CreatedAt" timestamp with time zone NOT NULL DEFAULT CURRENT_TIMESTAMP
);
CREATE UNIQUE INDEX IF NOT EXISTS "IX_ProductTypes_Code" ON "ProductTypes" ("Code");

CREATE TABLE IF NOT EXISTS "UomCategories" (
    "Id" uuid PRIMARY KEY,
    "Code" varchar(30) NOT NULL,
    "Name" varchar(100) NOT NULL,
    "IsActive" boolean NOT NULL DEFAULT true,
    "CreatedAt" timestamp with time zone NOT NULL DEFAULT CURRENT_TIMESTAMP
);
CREATE UNIQUE INDEX IF NOT EXISTS "IX_UomCategories_Code" ON "UomCategories" ("Code");

CREATE TABLE IF NOT EXISTS "UnitsOfMeasure" (
    "Id" uuid PRIMARY KEY,
    "UomCategoryId" uuid NOT NULL REFERENCES "UomCategories"("Id") ON DELETE RESTRICT,
    "Code" varchar(30) NOT NULL,
    "Name" varchar(100) NOT NULL,
    "Symbol" varchar(20) NOT NULL,
    "DecimalPrecision" integer NOT NULL DEFAULT 0,
    "AllowFraction" boolean NOT NULL DEFAULT false,
    "IsReferenceUom" boolean NOT NULL DEFAULT false,
    "FactorToReference" numeric(28,12) NULL,
    "IsActive" boolean NOT NULL DEFAULT true,
    "CreatedAt" timestamp with time zone NOT NULL DEFAULT CURRENT_TIMESTAMP
);
CREATE UNIQUE INDEX IF NOT EXISTS "IX_UnitsOfMeasure_Code" ON "UnitsOfMeasure" ("Code");

ALTER TABLE "Products" ADD COLUMN IF NOT EXISTS "CategoryId" uuid NULL;
ALTER TABLE "Products" ADD COLUMN IF NOT EXISTS "BrandId" uuid NULL;
ALTER TABLE "Products" ADD COLUMN IF NOT EXISTS "ProductTypeMasterId" uuid NULL;
ALTER TABLE "Products" ADD COLUMN IF NOT EXISTS "ValuationMethod" varchar(30) NOT NULL DEFAULT 'FIFO';
ALTER TABLE "Products" ADD COLUMN IF NOT EXISTS "PickingStrategy" varchar(30) NOT NULL DEFAULT 'FIFO';
ALTER TABLE "Products" ADD COLUMN IF NOT EXISTS "Description" varchar(1000) NULL;
ALTER TABLE "Products" ADD COLUMN IF NOT EXISTS "IsSellable" boolean NOT NULL DEFAULT true;
ALTER TABLE "Products" ADD COLUMN IF NOT EXISTS "IsPurchasable" boolean NOT NULL DEFAULT true;
ALTER TABLE "Products" ADD COLUMN IF NOT EXISTS "IsInventoryItem" boolean NOT NULL DEFAULT true;
ALTER TABLE "Products" ADD COLUMN IF NOT EXISTS "UpdatedAt" timestamp with time zone NOT NULL DEFAULT CURRENT_TIMESTAMP;
ALTER TABLE "Products" ADD COLUMN IF NOT EXISTS "Version" bigint NOT NULL DEFAULT 1;

DO $$
BEGIN
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'FK_Products_ProductCategories_CategoryId') THEN
        ALTER TABLE "Products" ADD CONSTRAINT "FK_Products_ProductCategories_CategoryId"
            FOREIGN KEY ("CategoryId") REFERENCES "ProductCategories"("Id") ON DELETE SET NULL;
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'FK_Products_ProductBrands_BrandId') THEN
        ALTER TABLE "Products" ADD CONSTRAINT "FK_Products_ProductBrands_BrandId"
            FOREIGN KEY ("BrandId") REFERENCES "ProductBrands"("Id") ON DELETE SET NULL;
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'FK_Products_ProductTypes_ProductTypeMasterId') THEN
        ALTER TABLE "Products" ADD CONSTRAINT "FK_Products_ProductTypes_ProductTypeMasterId"
            FOREIGN KEY ("ProductTypeMasterId") REFERENCES "ProductTypes"("Id") ON DELETE SET NULL;
    END IF;
END $$;

CREATE TABLE IF NOT EXISTS "ProductUoms" (
    "Id" uuid PRIMARY KEY,
    "ProductId" uuid NOT NULL REFERENCES "Products"("Id") ON DELETE CASCADE,
    "UnitOfMeasureId" uuid NOT NULL REFERENCES "UnitsOfMeasure"("Id") ON DELETE RESTRICT,
    "ConversionFactorToBase" numeric(28,12) NOT NULL DEFAULT 1,
    "IsBaseUom" boolean NOT NULL DEFAULT false,
    "IsSalesUom" boolean NOT NULL DEFAULT false,
    "IsPurchaseUom" boolean NOT NULL DEFAULT false,
    "IsInventoryUom" boolean NOT NULL DEFAULT false,
    "VersionNo" integer NOT NULL DEFAULT 1,
    "EffectiveFrom" timestamp with time zone NOT NULL DEFAULT CURRENT_TIMESTAMP,
    "IsCurrent" boolean NOT NULL DEFAULT true,
    "IsActive" boolean NOT NULL DEFAULT true
);
CREATE UNIQUE INDEX IF NOT EXISTS "IX_ProductUoms_ProductId_UnitOfMeasureId_VersionNo"
    ON "ProductUoms" ("ProductId", "UnitOfMeasureId", "VersionNo");

CREATE TABLE IF NOT EXISTS "ProductIdentifiers" (
    "Id" uuid PRIMARY KEY,
    "ProductId" uuid NOT NULL REFERENCES "Products"("Id") ON DELETE CASCADE,
    "ProductUomId" uuid NOT NULL REFERENCES "ProductUoms"("Id") ON DELETE RESTRICT,
    "IdentifierType" varchar(30) NOT NULL,
    "Value" varchar(100) NOT NULL,
    "IsPrimary" boolean NOT NULL DEFAULT false,
    "IsActive" boolean NOT NULL DEFAULT true,
    "CreatedAt" timestamp with time zone NOT NULL DEFAULT CURRENT_TIMESTAMP
);
CREATE UNIQUE INDEX IF NOT EXISTS "IX_ProductIdentifiers_Value" ON "ProductIdentifiers" ("Value");

CREATE TABLE IF NOT EXISTS "ProductSuppliers" (
    "Id" uuid PRIMARY KEY,
    "ProductId" uuid NOT NULL REFERENCES "Products"("Id") ON DELETE CASCADE,
    "BusinessPartnerId" uuid NOT NULL REFERENCES "BusinessPartners"("Id") ON DELETE RESTRICT,
    "ProductUomId" uuid NOT NULL REFERENCES "ProductUoms"("Id") ON DELETE RESTRICT,
    "SupplierProductCode" varchar(100) NULL,
    "LeadTimeDays" integer NOT NULL DEFAULT 0,
    "MinimumOrderQuantity" numeric(19,6) NOT NULL DEFAULT 0,
    "Priority" integer NOT NULL DEFAULT 1,
    "IsPreferred" boolean NOT NULL DEFAULT false,
    "IsActive" boolean NOT NULL DEFAULT true,
    "CreatedAt" timestamp with time zone NOT NULL DEFAULT CURRENT_TIMESTAMP
);
CREATE UNIQUE INDEX IF NOT EXISTS "IX_ProductSuppliers_ProductId_BusinessPartnerId"
    ON "ProductSuppliers" ("ProductId", "BusinessPartnerId");

CREATE TABLE IF NOT EXISTS "StockBalances" (
    "Id" uuid PRIMARY KEY,
    "ProductId" uuid NOT NULL REFERENCES "Products"("Id") ON DELETE RESTRICT,
    "WarehouseId" uuid NOT NULL REFERENCES "Warehouses"("Id") ON DELETE RESTRICT,
    "OnHandQuantity" numeric(19,6) NOT NULL DEFAULT 0,
    "ReservedQuantity" numeric(19,6) NOT NULL DEFAULT 0,
    "InTransitQuantity" numeric(19,6) NOT NULL DEFAULT 0,
    "QuarantineQuantity" numeric(19,6) NOT NULL DEFAULT 0,
    "BlockedQuantity" numeric(19,6) NOT NULL DEFAULT 0,
    "UpdatedAt" timestamp with time zone NOT NULL DEFAULT CURRENT_TIMESTAMP,
    "Version" bigint NOT NULL DEFAULT 1
);
CREATE UNIQUE INDEX IF NOT EXISTS "IX_StockBalances_ProductId_WarehouseId"
    ON "StockBalances" ("ProductId", "WarehouseId");

CREATE TABLE IF NOT EXISTS "StockLotSerials" (
    "Id" uuid PRIMARY KEY,
    "ProductId" uuid NOT NULL REFERENCES "Products"("Id") ON DELETE RESTRICT,
    "WarehouseId" uuid NOT NULL REFERENCES "Warehouses"("Id") ON DELETE RESTRICT,
    "TrackingType" varchar(20) NOT NULL,
    "Number" varchar(100) NOT NULL,
    "ManufactureDate" date NULL,
    "ExpiryDate" date NULL,
    "Quantity" numeric(19,6) NOT NULL DEFAULT 0,
    "Status" varchar(20) NOT NULL DEFAULT 'Available',
    "CreatedAt" timestamp with time zone NOT NULL DEFAULT CURRENT_TIMESTAMP
);
CREATE UNIQUE INDEX IF NOT EXISTS "IX_StockLotSerials_ProductId_Number"
    ON "StockLotSerials" ("ProductId", "Number");

CREATE TABLE IF NOT EXISTS "StockSerialIdentifiers" (
    "Id" uuid PRIMARY KEY,
    "StockLotSerialId" uuid NOT NULL REFERENCES "StockLotSerials"("Id") ON DELETE CASCADE,
    "IdentifierType" varchar(20) NOT NULL,
    "SlotNo" integer NULL,
    "Value" varchar(100) NOT NULL,
    "IsPrimary" boolean NOT NULL DEFAULT false
);
CREATE UNIQUE INDEX IF NOT EXISTS "IX_StockSerialIdentifiers_Value"
    ON "StockSerialIdentifiers" ("Value");

CREATE TABLE IF NOT EXISTS "StockLedgerEntries" (
    "Id" uuid PRIMARY KEY,
    "ProductId" uuid NOT NULL REFERENCES "Products"("Id") ON DELETE RESTRICT,
    "WarehouseId" uuid NOT NULL REFERENCES "Warehouses"("Id") ON DELETE RESTRICT,
    "StockLotSerialId" uuid NULL REFERENCES "StockLotSerials"("Id") ON DELETE RESTRICT,
    "MovementType" varchar(30) NOT NULL,
    "SourceType" varchar(30) NOT NULL,
    "SourceNumber" varchar(50) NOT NULL,
    "Quantity" numeric(19,6) NOT NULL,
    "UnitCost" numeric(19,6) NOT NULL DEFAULT 0,
    "PostedAt" timestamp with time zone NOT NULL,
    "IdempotencyKey" varchar(100) NOT NULL
);
CREATE UNIQUE INDEX IF NOT EXISTS "IX_StockLedgerEntries_IdempotencyKey"
    ON "StockLedgerEntries" ("IdempotencyKey");

CREATE TABLE IF NOT EXISTS "InventoryReservations" (
    "Id" uuid PRIMARY KEY,
    "Number" varchar(30) NOT NULL,
    "ProductId" uuid NOT NULL REFERENCES "Products"("Id") ON DELETE RESTRICT,
    "WarehouseId" uuid NOT NULL REFERENCES "Warehouses"("Id") ON DELETE RESTRICT,
    "StockLotSerialId" uuid NULL REFERENCES "StockLotSerials"("Id") ON DELETE RESTRICT,
    "SourceType" varchar(30) NOT NULL,
    "SourceNumber" varchar(50) NOT NULL,
    "RequestedQuantity" numeric(19,6) NOT NULL,
    "ReservedQuantity" numeric(19,6) NOT NULL,
    "ConsumedQuantity" numeric(19,6) NOT NULL DEFAULT 0,
    "ReleasedQuantity" numeric(19,6) NOT NULL DEFAULT 0,
    "Status" varchar(30) NOT NULL DEFAULT 'Active',
    "ExpiresAt" timestamp with time zone NULL,
    "CreatedAt" timestamp with time zone NOT NULL DEFAULT CURRENT_TIMESTAMP
);
CREATE UNIQUE INDEX IF NOT EXISTS "IX_InventoryReservations_Number"
    ON "InventoryReservations" ("Number");

CREATE TABLE IF NOT EXISTS "InventoryTransfers" (
    "Id" uuid PRIMARY KEY,
    "Number" varchar(30) NOT NULL,
    "SourceWarehouseId" uuid NOT NULL REFERENCES "Warehouses"("Id") ON DELETE RESTRICT,
    "DestinationWarehouseId" uuid NOT NULL REFERENCES "Warehouses"("Id") ON DELETE RESTRICT,
    "TransferDate" date NOT NULL,
    "Status" varchar(30) NOT NULL DEFAULT 'Draft',
    "Note" varchar(1000) NULL,
    "CreatedAt" timestamp with time zone NOT NULL DEFAULT CURRENT_TIMESTAMP,
    "Version" bigint NOT NULL DEFAULT 1
);
CREATE UNIQUE INDEX IF NOT EXISTS "IX_InventoryTransfers_Number" ON "InventoryTransfers" ("Number");

CREATE TABLE IF NOT EXISTS "InventoryTransferLines" (
    "Id" uuid PRIMARY KEY,
    "InventoryTransferId" uuid NOT NULL REFERENCES "InventoryTransfers"("Id") ON DELETE CASCADE,
    "LineNumber" integer NOT NULL,
    "ProductId" uuid NOT NULL REFERENCES "Products"("Id") ON DELETE RESTRICT,
    "Uom" varchar(30) NOT NULL,
    "RequestedQuantity" numeric(19,6) NOT NULL,
    "ShippedQuantity" numeric(19,6) NOT NULL DEFAULT 0,
    "ReceivedQuantity" numeric(19,6) NOT NULL DEFAULT 0
);
CREATE UNIQUE INDEX IF NOT EXISTS "IX_InventoryTransferLines_InventoryTransferId_LineNumber"
    ON "InventoryTransferLines" ("InventoryTransferId", "LineNumber");

CREATE TABLE IF NOT EXISTS "InventoryAdjustmentReasons" (
    "Id" uuid PRIMARY KEY,
    "Code" varchar(30) NOT NULL,
    "Name" varchar(200) NOT NULL,
    "AllowedType" varchar(30) NOT NULL,
    "RequiresAttachment" boolean NOT NULL DEFAULT false,
    "RequiresApproval" boolean NOT NULL DEFAULT true,
    "IsActive" boolean NOT NULL DEFAULT true
);
CREATE UNIQUE INDEX IF NOT EXISTS "IX_InventoryAdjustmentReasons_Code"
    ON "InventoryAdjustmentReasons" ("Code");

CREATE TABLE IF NOT EXISTS "InventoryAdjustments" (
    "Id" uuid PRIMARY KEY,
    "Number" varchar(30) NOT NULL,
    "WarehouseId" uuid NOT NULL REFERENCES "Warehouses"("Id") ON DELETE RESTRICT,
    "ReasonId" uuid NOT NULL REFERENCES "InventoryAdjustmentReasons"("Id") ON DELETE RESTRICT,
    "AdjustmentDate" date NOT NULL,
    "AdjustmentType" varchar(30) NOT NULL,
    "Status" varchar(30) NOT NULL DEFAULT 'Draft',
    "Note" varchar(1000) NULL,
    "CreatedAt" timestamp with time zone NOT NULL DEFAULT CURRENT_TIMESTAMP,
    "Version" bigint NOT NULL DEFAULT 1
);
CREATE UNIQUE INDEX IF NOT EXISTS "IX_InventoryAdjustments_Number"
    ON "InventoryAdjustments" ("Number");

CREATE TABLE IF NOT EXISTS "InventoryAdjustmentLines" (
    "Id" uuid PRIMARY KEY,
    "InventoryAdjustmentId" uuid NOT NULL REFERENCES "InventoryAdjustments"("Id") ON DELETE CASCADE,
    "LineNumber" integer NOT NULL,
    "ProductId" uuid NOT NULL REFERENCES "Products"("Id") ON DELETE RESTRICT,
    "StockLotSerialId" uuid NULL REFERENCES "StockLotSerials"("Id") ON DELETE RESTRICT,
    "SystemQuantity" numeric(19,6) NOT NULL,
    "AdjustedQuantity" numeric(19,6) NOT NULL,
    "UnitCost" numeric(19,6) NOT NULL DEFAULT 0
);
CREATE UNIQUE INDEX IF NOT EXISTS "IX_InventoryAdjustmentLines_InventoryAdjustmentId_LineNumber"
    ON "InventoryAdjustmentLines" ("InventoryAdjustmentId", "LineNumber");

CREATE TABLE IF NOT EXISTS "InventoryStockCounts" (
    "Id" uuid PRIMARY KEY,
    "Number" varchar(30) NOT NULL,
    "WarehouseId" uuid NOT NULL REFERENCES "Warehouses"("Id") ON DELETE RESTRICT,
    "CountDate" date NOT NULL,
    "CountType" varchar(20) NOT NULL,
    "FreezePolicy" varchar(20) NOT NULL,
    "IsBlindCount" boolean NOT NULL DEFAULT true,
    "Status" varchar(30) NOT NULL DEFAULT 'Draft',
    "CreatedAt" timestamp with time zone NOT NULL DEFAULT CURRENT_TIMESTAMP,
    "Version" bigint NOT NULL DEFAULT 1
);
CREATE UNIQUE INDEX IF NOT EXISTS "IX_InventoryStockCounts_Number"
    ON "InventoryStockCounts" ("Number");

CREATE TABLE IF NOT EXISTS "InventoryStockCountLines" (
    "Id" uuid PRIMARY KEY,
    "InventoryStockCountId" uuid NOT NULL REFERENCES "InventoryStockCounts"("Id") ON DELETE CASCADE,
    "LineNumber" integer NOT NULL,
    "ProductId" uuid NOT NULL REFERENCES "Products"("Id") ON DELETE RESTRICT,
    "StockLotSerialId" uuid NULL REFERENCES "StockLotSerials"("Id") ON DELETE RESTRICT,
    "SystemQuantity" numeric(19,6) NOT NULL,
    "CountedQuantity" numeric(19,6) NOT NULL,
    "RecountNo" integer NOT NULL DEFAULT 0
);
CREATE UNIQUE INDEX IF NOT EXISTS "IX_InventoryStockCountLines_InventoryStockCountId_LineNumber"
    ON "InventoryStockCountLines" ("InventoryStockCountId", "LineNumber");

CREATE TABLE IF NOT EXISTS "ReorderPolicies" (
    "Id" uuid PRIMARY KEY,
    "ProductId" uuid NOT NULL REFERENCES "Products"("Id") ON DELETE CASCADE,
    "WarehouseId" uuid NOT NULL REFERENCES "Warehouses"("Id") ON DELETE CASCADE,
    "Method" varchar(30) NOT NULL,
    "MinimumQuantity" numeric(19,6) NOT NULL DEFAULT 0,
    "MaximumQuantity" numeric(19,6) NOT NULL DEFAULT 0,
    "ReorderPoint" numeric(19,6) NOT NULL DEFAULT 0,
    "SafetyStock" numeric(19,6) NOT NULL DEFAULT 0,
    "OrderMultiple" numeric(19,6) NOT NULL DEFAULT 1,
    "LeadTimeDays" integer NOT NULL DEFAULT 0,
    "SourceType" varchar(30) NOT NULL,
    "SourceWarehouseId" uuid NULL REFERENCES "Warehouses"("Id") ON DELETE RESTRICT,
    "IsActive" boolean NOT NULL DEFAULT true,
    "UpdatedAt" timestamp with time zone NOT NULL DEFAULT CURRENT_TIMESTAMP
);
CREATE UNIQUE INDEX IF NOT EXISTS "IX_ReorderPolicies_ProductId_WarehouseId"
    ON "ReorderPolicies" ("ProductId", "WarehouseId");

COMMIT;
