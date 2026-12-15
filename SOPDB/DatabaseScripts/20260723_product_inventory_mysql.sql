-- Product & Inventory vertical slice
-- MySQL 8.0+
-- Jalankan satu kali pada database existing sebelum aplikasi versi ini dijalankan.

CREATE TABLE IF NOT EXISTS `ProductCategories` (
  `Id` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `ParentId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NULL,
  `Code` varchar(30) NOT NULL,
  `Name` varchar(200) NOT NULL,
  `Description` varchar(1000) NULL,
  `IsActive` tinyint(1) NOT NULL DEFAULT 1,
  `CreatedAt` datetime(6) NOT NULL DEFAULT CURRENT_TIMESTAMP(6),
  PRIMARY KEY (`Id`), UNIQUE KEY `UX_ProductCategories_Code` (`Code`),
  CONSTRAINT `FK_ProductCategories_Parent` FOREIGN KEY (`ParentId`) REFERENCES `ProductCategories` (`Id`) ON DELETE RESTRICT
) ENGINE=InnoDB;

CREATE TABLE IF NOT EXISTS `ProductBrands` (
  `Id` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL, `Code` varchar(30) NOT NULL, `Name` varchar(200) NOT NULL,
  `Description` varchar(1000) NULL, `IsActive` tinyint(1) NOT NULL DEFAULT 1,
  `CreatedAt` datetime(6) NOT NULL DEFAULT CURRENT_TIMESTAMP(6),
  PRIMARY KEY (`Id`), UNIQUE KEY `UX_ProductBrands_Code` (`Code`)
) ENGINE=InnoDB;

CREATE TABLE IF NOT EXISTS `ProductTypes` (
  `Id` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL, `Code` varchar(30) NOT NULL, `Name` varchar(200) NOT NULL,
  `AllowedItemKind` varchar(30) NULL,
  `DefaultSellable` tinyint(1) NOT NULL DEFAULT 1,
  `DefaultPurchasable` tinyint(1) NOT NULL DEFAULT 1,
  `DefaultInventoryItem` tinyint(1) NOT NULL DEFAULT 1,
  `IsActive` tinyint(1) NOT NULL DEFAULT 1,
  `CreatedAt` datetime(6) NOT NULL DEFAULT CURRENT_TIMESTAMP(6),
  PRIMARY KEY (`Id`), UNIQUE KEY `UX_ProductTypes_Code` (`Code`)
) ENGINE=InnoDB;

CREATE TABLE IF NOT EXISTS `UomCategories` (
  `Id` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL, `Code` varchar(30) NOT NULL, `Name` varchar(100) NOT NULL,
  `IsActive` tinyint(1) NOT NULL DEFAULT 1,
  `CreatedAt` datetime(6) NOT NULL DEFAULT CURRENT_TIMESTAMP(6),
  PRIMARY KEY (`Id`), UNIQUE KEY `UX_UomCategories_Code` (`Code`)
) ENGINE=InnoDB;

CREATE TABLE IF NOT EXISTS `UnitsOfMeasure` (
  `Id` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL, `UomCategoryId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `Code` varchar(30) NOT NULL, `Name` varchar(100) NOT NULL, `Symbol` varchar(20) NOT NULL,
  `DecimalPrecision` int NOT NULL DEFAULT 0, `AllowFraction` tinyint(1) NOT NULL DEFAULT 0,
  `IsReferenceUom` tinyint(1) NOT NULL DEFAULT 0, `FactorToReference` decimal(28,12) NULL,
  `IsActive` tinyint(1) NOT NULL DEFAULT 1,
  `CreatedAt` datetime(6) NOT NULL DEFAULT CURRENT_TIMESTAMP(6),
  PRIMARY KEY (`Id`), UNIQUE KEY `UX_UnitsOfMeasure_Code` (`Code`),
  CONSTRAINT `FK_UnitsOfMeasure_Category` FOREIGN KEY (`UomCategoryId`) REFERENCES `UomCategories` (`Id`) ON DELETE RESTRICT
) ENGINE=InnoDB;

DELIMITER $$
DROP PROCEDURE IF EXISTS `add_column_if_missing`$$
CREATE PROCEDURE `add_column_if_missing`(
  IN p_table varchar(64), IN p_column varchar(64), IN p_definition text)
BEGIN
  IF NOT EXISTS (
    SELECT 1 FROM information_schema.columns
    WHERE table_schema = DATABASE() AND table_name = p_table AND column_name = p_column
  ) THEN
    SET @ddl = CONCAT('ALTER TABLE `', p_table, '` ADD COLUMN `', p_column, '` ', p_definition);
    PREPARE stmt FROM @ddl;
    EXECUTE stmt;
    DEALLOCATE PREPARE stmt;
  END IF;
END$$
DELIMITER ;

CALL `add_column_if_missing`('Products', 'CategoryId', 'char(36) CHARACTER SET ascii COLLATE ascii_general_ci NULL');
CALL `add_column_if_missing`('Products', 'BrandId', 'char(36) CHARACTER SET ascii COLLATE ascii_general_ci NULL');
CALL `add_column_if_missing`('Products', 'ProductTypeMasterId', 'char(36) CHARACTER SET ascii COLLATE ascii_general_ci NULL');
CALL `add_column_if_missing`('Products', 'ValuationMethod', 'varchar(30) NOT NULL DEFAULT ''FIFO''');
CALL `add_column_if_missing`('Products', 'PickingStrategy', 'varchar(30) NOT NULL DEFAULT ''FIFO''');
CALL `add_column_if_missing`('Products', 'Description', 'varchar(1000) NULL');
CALL `add_column_if_missing`('Products', 'IsSellable', 'tinyint(1) NOT NULL DEFAULT 1');
CALL `add_column_if_missing`('Products', 'IsPurchasable', 'tinyint(1) NOT NULL DEFAULT 1');
CALL `add_column_if_missing`('Products', 'IsInventoryItem', 'tinyint(1) NOT NULL DEFAULT 1');
CALL `add_column_if_missing`('Products', 'UpdatedAt', 'datetime(6) NOT NULL DEFAULT CURRENT_TIMESTAMP(6)');
CALL `add_column_if_missing`('Products', 'Version', 'bigint NOT NULL DEFAULT 1');
DROP PROCEDURE `add_column_if_missing`;

CREATE TABLE IF NOT EXISTS `ProductUoms` (
  `Id` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL, `ProductId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL, `UnitOfMeasureId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `ConversionFactorToBase` decimal(28,12) NOT NULL DEFAULT 1,
  `IsBaseUom` tinyint(1) NOT NULL DEFAULT 0, `IsSalesUom` tinyint(1) NOT NULL DEFAULT 0,
  `IsPurchaseUom` tinyint(1) NOT NULL DEFAULT 0, `IsInventoryUom` tinyint(1) NOT NULL DEFAULT 0,
  `VersionNo` int NOT NULL DEFAULT 1, `EffectiveFrom` datetime(6) NOT NULL DEFAULT CURRENT_TIMESTAMP(6),
  `IsCurrent` tinyint(1) NOT NULL DEFAULT 1, `IsActive` tinyint(1) NOT NULL DEFAULT 1,
  PRIMARY KEY (`Id`), UNIQUE KEY `UX_ProductUoms_Product_Unit_Version` (`ProductId`,`UnitOfMeasureId`,`VersionNo`),
  CONSTRAINT `FK_ProductUoms_Product` FOREIGN KEY (`ProductId`) REFERENCES `Products` (`Id`) ON DELETE CASCADE,
  CONSTRAINT `FK_ProductUoms_Unit` FOREIGN KEY (`UnitOfMeasureId`) REFERENCES `UnitsOfMeasure` (`Id`) ON DELETE RESTRICT
) ENGINE=InnoDB;

CREATE TABLE IF NOT EXISTS `ProductIdentifiers` (
  `Id` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL, `ProductId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL, `ProductUomId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `IdentifierType` varchar(30) NOT NULL, `Value` varchar(100) NOT NULL,
  `IsPrimary` tinyint(1) NOT NULL DEFAULT 0, `IsActive` tinyint(1) NOT NULL DEFAULT 1,
  `CreatedAt` datetime(6) NOT NULL DEFAULT CURRENT_TIMESTAMP(6),
  PRIMARY KEY (`Id`), UNIQUE KEY `UX_ProductIdentifiers_Value` (`Value`),
  CONSTRAINT `FK_ProductIdentifiers_Product` FOREIGN KEY (`ProductId`) REFERENCES `Products` (`Id`) ON DELETE CASCADE,
  CONSTRAINT `FK_ProductIdentifiers_Uom` FOREIGN KEY (`ProductUomId`) REFERENCES `ProductUoms` (`Id`) ON DELETE RESTRICT
) ENGINE=InnoDB;

CREATE TABLE IF NOT EXISTS `ProductSuppliers` (
  `Id` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL, `ProductId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `BusinessPartnerId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL, `ProductUomId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `SupplierProductCode` varchar(100) NULL, `LeadTimeDays` int NOT NULL DEFAULT 0,
  `MinimumOrderQuantity` decimal(19,6) NOT NULL DEFAULT 0, `Priority` int NOT NULL DEFAULT 1,
  `IsPreferred` tinyint(1) NOT NULL DEFAULT 0, `IsActive` tinyint(1) NOT NULL DEFAULT 1,
  `CreatedAt` datetime(6) NOT NULL DEFAULT CURRENT_TIMESTAMP(6),
  PRIMARY KEY (`Id`), UNIQUE KEY `UX_ProductSuppliers_Product_Partner` (`ProductId`,`BusinessPartnerId`),
  CONSTRAINT `FK_ProductSuppliers_Product` FOREIGN KEY (`ProductId`) REFERENCES `Products` (`Id`) ON DELETE CASCADE,
  CONSTRAINT `FK_ProductSuppliers_Partner` FOREIGN KEY (`BusinessPartnerId`) REFERENCES `BusinessPartners` (`Id`) ON DELETE RESTRICT,
  CONSTRAINT `FK_ProductSuppliers_Uom` FOREIGN KEY (`ProductUomId`) REFERENCES `ProductUoms` (`Id`) ON DELETE RESTRICT
) ENGINE=InnoDB;

CREATE TABLE IF NOT EXISTS `StockBalances` (
  `Id` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL, `ProductId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL, `WarehouseId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `OnHandQuantity` decimal(19,6) NOT NULL DEFAULT 0, `ReservedQuantity` decimal(19,6) NOT NULL DEFAULT 0,
  `InTransitQuantity` decimal(19,6) NOT NULL DEFAULT 0, `QuarantineQuantity` decimal(19,6) NOT NULL DEFAULT 0,
  `BlockedQuantity` decimal(19,6) NOT NULL DEFAULT 0,
  `UpdatedAt` datetime(6) NOT NULL DEFAULT CURRENT_TIMESTAMP(6), `Version` bigint NOT NULL DEFAULT 1,
  PRIMARY KEY (`Id`), UNIQUE KEY `UX_StockBalances_Product_Warehouse` (`ProductId`,`WarehouseId`),
  CONSTRAINT `FK_StockBalances_Product` FOREIGN KEY (`ProductId`) REFERENCES `Products` (`Id`) ON DELETE RESTRICT,
  CONSTRAINT `FK_StockBalances_Warehouse` FOREIGN KEY (`WarehouseId`) REFERENCES `Warehouses` (`Id`) ON DELETE RESTRICT
) ENGINE=InnoDB;

CREATE TABLE IF NOT EXISTS `StockLotSerials` (
  `Id` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL, `ProductId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL, `WarehouseId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `TrackingType` varchar(20) NOT NULL, `Number` varchar(100) NOT NULL,
  `ManufactureDate` date NULL, `ExpiryDate` date NULL, `Quantity` decimal(19,6) NOT NULL DEFAULT 0,
  `Status` varchar(20) NOT NULL DEFAULT 'Available',
  `CreatedAt` datetime(6) NOT NULL DEFAULT CURRENT_TIMESTAMP(6),
  PRIMARY KEY (`Id`), UNIQUE KEY `UX_StockLotSerials_Product_Number` (`ProductId`,`Number`),
  CONSTRAINT `FK_StockLotSerials_Product` FOREIGN KEY (`ProductId`) REFERENCES `Products` (`Id`) ON DELETE RESTRICT,
  CONSTRAINT `FK_StockLotSerials_Warehouse` FOREIGN KEY (`WarehouseId`) REFERENCES `Warehouses` (`Id`) ON DELETE RESTRICT
) ENGINE=InnoDB;

CREATE TABLE IF NOT EXISTS `StockSerialIdentifiers` (
  `Id` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL, `StockLotSerialId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `IdentifierType` varchar(20) NOT NULL, `SlotNo` int NULL, `Value` varchar(100) NOT NULL,
  `IsPrimary` tinyint(1) NOT NULL DEFAULT 0,
  PRIMARY KEY (`Id`), UNIQUE KEY `UX_StockSerialIdentifiers_Value` (`Value`),
  CONSTRAINT `FK_StockSerialIdentifiers_Lot` FOREIGN KEY (`StockLotSerialId`) REFERENCES `StockLotSerials` (`Id`) ON DELETE CASCADE
) ENGINE=InnoDB;

CREATE TABLE IF NOT EXISTS `StockLedgerEntries` (
  `Id` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL, `ProductId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL, `WarehouseId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `StockLotSerialId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NULL, `MovementType` varchar(30) NOT NULL,
  `SourceType` varchar(30) NOT NULL, `SourceNumber` varchar(50) NOT NULL,
  `Quantity` decimal(19,6) NOT NULL, `UnitCost` decimal(19,6) NOT NULL DEFAULT 0,
  `PostedAt` datetime(6) NOT NULL, `IdempotencyKey` varchar(100) NOT NULL,
  PRIMARY KEY (`Id`), UNIQUE KEY `UX_StockLedgerEntries_Idempotency` (`IdempotencyKey`),
  CONSTRAINT `FK_StockLedgerEntries_Product` FOREIGN KEY (`ProductId`) REFERENCES `Products` (`Id`) ON DELETE RESTRICT,
  CONSTRAINT `FK_StockLedgerEntries_Warehouse` FOREIGN KEY (`WarehouseId`) REFERENCES `Warehouses` (`Id`) ON DELETE RESTRICT,
  CONSTRAINT `FK_StockLedgerEntries_Lot` FOREIGN KEY (`StockLotSerialId`) REFERENCES `StockLotSerials` (`Id`) ON DELETE RESTRICT
) ENGINE=InnoDB;

CREATE TABLE IF NOT EXISTS `InventoryReservations` (
  `Id` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL, `Number` varchar(30) NOT NULL,
  `ProductId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL, `WarehouseId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL, `StockLotSerialId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NULL,
  `SourceType` varchar(30) NOT NULL, `SourceNumber` varchar(50) NOT NULL,
  `RequestedQuantity` decimal(19,6) NOT NULL, `ReservedQuantity` decimal(19,6) NOT NULL,
  `ConsumedQuantity` decimal(19,6) NOT NULL DEFAULT 0, `ReleasedQuantity` decimal(19,6) NOT NULL DEFAULT 0,
  `Status` varchar(30) NOT NULL DEFAULT 'Active', `ExpiresAt` datetime(6) NULL,
  `CreatedAt` datetime(6) NOT NULL DEFAULT CURRENT_TIMESTAMP(6),
  PRIMARY KEY (`Id`), UNIQUE KEY `UX_InventoryReservations_Number` (`Number`),
  CONSTRAINT `FK_InventoryReservations_Product` FOREIGN KEY (`ProductId`) REFERENCES `Products` (`Id`) ON DELETE RESTRICT,
  CONSTRAINT `FK_InventoryReservations_Warehouse` FOREIGN KEY (`WarehouseId`) REFERENCES `Warehouses` (`Id`) ON DELETE RESTRICT,
  CONSTRAINT `FK_InventoryReservations_Lot` FOREIGN KEY (`StockLotSerialId`) REFERENCES `StockLotSerials` (`Id`) ON DELETE RESTRICT
) ENGINE=InnoDB;

CREATE TABLE IF NOT EXISTS `InventoryTransfers` (
  `Id` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL, `Number` varchar(30) NOT NULL,
  `SourceWarehouseId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL, `DestinationWarehouseId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `TransferDate` date NOT NULL, `Status` varchar(30) NOT NULL DEFAULT 'Draft',
  `Note` varchar(1000) NULL, `CreatedAt` datetime(6) NOT NULL DEFAULT CURRENT_TIMESTAMP(6),
  `Version` bigint NOT NULL DEFAULT 1,
  PRIMARY KEY (`Id`), UNIQUE KEY `UX_InventoryTransfers_Number` (`Number`),
  CONSTRAINT `FK_InventoryTransfers_Source` FOREIGN KEY (`SourceWarehouseId`) REFERENCES `Warehouses` (`Id`) ON DELETE RESTRICT,
  CONSTRAINT `FK_InventoryTransfers_Destination` FOREIGN KEY (`DestinationWarehouseId`) REFERENCES `Warehouses` (`Id`) ON DELETE RESTRICT
) ENGINE=InnoDB;

CREATE TABLE IF NOT EXISTS `InventoryTransferLines` (
  `Id` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL, `InventoryTransferId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `LineNumber` int NOT NULL, `ProductId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL, `Uom` varchar(30) NOT NULL,
  `RequestedQuantity` decimal(19,6) NOT NULL, `ShippedQuantity` decimal(19,6) NOT NULL DEFAULT 0,
  `ReceivedQuantity` decimal(19,6) NOT NULL DEFAULT 0,
  PRIMARY KEY (`Id`), UNIQUE KEY `UX_TransferLines_Header_Line` (`InventoryTransferId`,`LineNumber`),
  CONSTRAINT `FK_TransferLines_Header` FOREIGN KEY (`InventoryTransferId`) REFERENCES `InventoryTransfers` (`Id`) ON DELETE CASCADE,
  CONSTRAINT `FK_TransferLines_Product` FOREIGN KEY (`ProductId`) REFERENCES `Products` (`Id`) ON DELETE RESTRICT
) ENGINE=InnoDB;

CREATE TABLE IF NOT EXISTS `InventoryAdjustmentReasons` (
  `Id` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL, `Code` varchar(30) NOT NULL, `Name` varchar(200) NOT NULL,
  `AllowedType` varchar(30) NOT NULL, `RequiresAttachment` tinyint(1) NOT NULL DEFAULT 0,
  `RequiresApproval` tinyint(1) NOT NULL DEFAULT 1, `IsActive` tinyint(1) NOT NULL DEFAULT 1,
  PRIMARY KEY (`Id`), UNIQUE KEY `UX_AdjustmentReasons_Code` (`Code`)
) ENGINE=InnoDB;

CREATE TABLE IF NOT EXISTS `InventoryAdjustments` (
  `Id` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL, `Number` varchar(30) NOT NULL, `WarehouseId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `ReasonId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL, `AdjustmentDate` date NOT NULL,
  `AdjustmentType` varchar(30) NOT NULL, `Status` varchar(30) NOT NULL DEFAULT 'Draft',
  `Note` varchar(1000) NULL, `CreatedAt` datetime(6) NOT NULL DEFAULT CURRENT_TIMESTAMP(6),
  `Version` bigint NOT NULL DEFAULT 1,
  PRIMARY KEY (`Id`), UNIQUE KEY `UX_InventoryAdjustments_Number` (`Number`),
  CONSTRAINT `FK_Adjustments_Warehouse` FOREIGN KEY (`WarehouseId`) REFERENCES `Warehouses` (`Id`) ON DELETE RESTRICT,
  CONSTRAINT `FK_Adjustments_Reason` FOREIGN KEY (`ReasonId`) REFERENCES `InventoryAdjustmentReasons` (`Id`) ON DELETE RESTRICT
) ENGINE=InnoDB;

CREATE TABLE IF NOT EXISTS `InventoryAdjustmentLines` (
  `Id` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL, `InventoryAdjustmentId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `LineNumber` int NOT NULL, `ProductId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL, `StockLotSerialId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NULL,
  `SystemQuantity` decimal(19,6) NOT NULL, `AdjustedQuantity` decimal(19,6) NOT NULL,
  `UnitCost` decimal(19,6) NOT NULL DEFAULT 0,
  PRIMARY KEY (`Id`), UNIQUE KEY `UX_AdjustmentLines_Header_Line` (`InventoryAdjustmentId`,`LineNumber`),
  CONSTRAINT `FK_AdjustmentLines_Header` FOREIGN KEY (`InventoryAdjustmentId`) REFERENCES `InventoryAdjustments` (`Id`) ON DELETE CASCADE,
  CONSTRAINT `FK_AdjustmentLines_Product` FOREIGN KEY (`ProductId`) REFERENCES `Products` (`Id`) ON DELETE RESTRICT,
  CONSTRAINT `FK_AdjustmentLines_Lot` FOREIGN KEY (`StockLotSerialId`) REFERENCES `StockLotSerials` (`Id`) ON DELETE RESTRICT
) ENGINE=InnoDB;

CREATE TABLE IF NOT EXISTS `InventoryStockCounts` (
  `Id` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL, `Number` varchar(30) NOT NULL, `WarehouseId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `CountDate` date NOT NULL, `CountType` varchar(20) NOT NULL, `FreezePolicy` varchar(20) NOT NULL,
  `IsBlindCount` tinyint(1) NOT NULL DEFAULT 1, `Status` varchar(30) NOT NULL DEFAULT 'Draft',
  `CreatedAt` datetime(6) NOT NULL DEFAULT CURRENT_TIMESTAMP(6), `Version` bigint NOT NULL DEFAULT 1,
  PRIMARY KEY (`Id`), UNIQUE KEY `UX_InventoryStockCounts_Number` (`Number`),
  CONSTRAINT `FK_StockCounts_Warehouse` FOREIGN KEY (`WarehouseId`) REFERENCES `Warehouses` (`Id`) ON DELETE RESTRICT
) ENGINE=InnoDB;

CREATE TABLE IF NOT EXISTS `InventoryStockCountLines` (
  `Id` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL, `InventoryStockCountId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `LineNumber` int NOT NULL, `ProductId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL, `StockLotSerialId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NULL,
  `SystemQuantity` decimal(19,6) NOT NULL, `CountedQuantity` decimal(19,6) NOT NULL,
  `RecountNo` int NOT NULL DEFAULT 0,
  PRIMARY KEY (`Id`), UNIQUE KEY `UX_StockCountLines_Header_Line` (`InventoryStockCountId`,`LineNumber`),
  CONSTRAINT `FK_StockCountLines_Header` FOREIGN KEY (`InventoryStockCountId`) REFERENCES `InventoryStockCounts` (`Id`) ON DELETE CASCADE,
  CONSTRAINT `FK_StockCountLines_Product` FOREIGN KEY (`ProductId`) REFERENCES `Products` (`Id`) ON DELETE RESTRICT,
  CONSTRAINT `FK_StockCountLines_Lot` FOREIGN KEY (`StockLotSerialId`) REFERENCES `StockLotSerials` (`Id`) ON DELETE RESTRICT
) ENGINE=InnoDB;

CREATE TABLE IF NOT EXISTS `ReorderPolicies` (
  `Id` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL, `ProductId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL, `WarehouseId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `Method` varchar(30) NOT NULL, `MinimumQuantity` decimal(19,6) NOT NULL DEFAULT 0,
  `MaximumQuantity` decimal(19,6) NOT NULL DEFAULT 0, `ReorderPoint` decimal(19,6) NOT NULL DEFAULT 0,
  `SafetyStock` decimal(19,6) NOT NULL DEFAULT 0, `OrderMultiple` decimal(19,6) NOT NULL DEFAULT 1,
  `LeadTimeDays` int NOT NULL DEFAULT 0, `SourceType` varchar(30) NOT NULL,
  `SourceWarehouseId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NULL, `IsActive` tinyint(1) NOT NULL DEFAULT 1,
  `UpdatedAt` datetime(6) NOT NULL DEFAULT CURRENT_TIMESTAMP(6),
  PRIMARY KEY (`Id`), UNIQUE KEY `UX_ReorderPolicies_Product_Warehouse` (`ProductId`,`WarehouseId`),
  CONSTRAINT `FK_ReorderPolicies_Product` FOREIGN KEY (`ProductId`) REFERENCES `Products` (`Id`) ON DELETE CASCADE,
  CONSTRAINT `FK_ReorderPolicies_Warehouse` FOREIGN KEY (`WarehouseId`) REFERENCES `Warehouses` (`Id`) ON DELETE CASCADE,
  CONSTRAINT `FK_ReorderPolicies_SourceWarehouse` FOREIGN KEY (`SourceWarehouseId`) REFERENCES `Warehouses` (`Id`) ON DELETE RESTRICT
) ENGINE=InnoDB;
