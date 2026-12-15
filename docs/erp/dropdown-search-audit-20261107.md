# Audit pencarian dropdown — 7 November 2026

Source release yang diperiksa: `20261107-product-overview-search-1`. Semua template yang diperiksa dicocokkan dengan hash manifest deployment.

Pemeriksaan ini berbasis source, bukan penelusuran browser pada setiap kombinasi role, status dokumen, dan data. Angka menghitung lokasi template `<select>`; loop detail dan partial dapat menghasilkan lebih dari satu dropdown saat runtime.

## Ringkasan

- 199 template Razor diperiksa; 390 lokasi dropdown pada 112 file.
- 13 lokasi mempunyai pencarian server dan 10 mempunyai pencarian lokal.
- 1 template Profil Distribusi mempunyai pencarian bersyarat: aktif untuk produk, belum untuk Business Partner.
- 223 lokasi dropdown referensi pada 83 file belum mempunyai pencarian ketik; 9 di antaranya multi-select.
- 8 pilihan konfigurasi/dataset/kolom juga belum mempunyai pencarian ketik.
- 134 pilihan tetap/kategori diperiksa terpisah, termasuk status, tipe, prioritas, Ya/Tidak, bahasa, dan bulan.
- 1 shared runtime partial menghasilkan dropdown custom Select, Reference, Attachment, dan Boolean. Select/Reference/Attachment belum mempunyai pencarian; Boolean dapat tetap sederhana.

## Jumlah referensi tanpa pencarian per modul

| Modul | Lokasi template |
|---|---:|
| Purchasing | 31 |
| Inventory | 23 |
| Finance | 18 |
| Payments | 16 |
| MasterData | 12 |
| Distribution | 11 |
| FinanceAccounts | 10 |
| BusinessPartnerGroups | 9 |
| GeneralJournals | 9 |
| PriceLists | 7 |
| Positions | 6 |
| ProductCatalog | 6 |
| PartnerBankAccounts | 5 |
| Returns | 5 |
| SalesOrders | 5 |
| Cases | 4 |
| HolidayCalendars | 4 |
| Reports | 4 |
| SalesInvoices | 4 |
| TaxCodes | 4 |
| Users | 4 |
| WorkOrderLineItems | 4 |
| WorkOrders | 4 |
| Opportunities | 3 |
| FinanceReferences | 2 |
| Leads | 2 |
| Quotations | 2 |
| ServiceAssignments | 2 |
| Shared | 2 |
| Tasks | 2 |
| Banks | 1 |
| Company | 1 |
| FormConfigurations | 1 |

## Temuan penting

- Create Lead dan Create Opportunity belum searchable untuk owner/customer/currency, walaupun beberapa editor Overview-nya sudah memakai pencarian server.
- Product baru/edit sudah searchable, tetapi relasi katalog Product (UOM, supplier, kategori induk), Assign Warehouse Product, serta master Referensi Distribusi masih native.
- Pencarian multi-select diperlukan untuk supplier RFQ, pajak, serta serial/IMEI pada invoice, goods issue, dan retur.
- Pilihan Company/Cabang pada pemilih konteks kerja serta default cabang/gudang, primary role dan filter role user masih native.
- `form-designer.js` membuat pilihan Parent secara dinamis melalui JavaScript. Ini berada di luar hitungan template Razor dan belum searchable.
- Template Workflow menggunakan datalist approver yang sudah dapat diketik; jangan dihitung sebagai dropdown tanpa pencarian.
- Daftar besar memerlukan pencarian server yang tetap memakai permission/scope. Filter lokal saja tidak menemukan data yang sudah dipotong oleh batas pengambilan awal.
- Contoh batas data awal: pilihan unit inventory hingga 2.000, serta rate/partner pada FX Valuation hingga 500. Batas ini perlu diperiksa saat implementasi pencarian server.

## Daftar lengkap referensi tanpa pencarian

| File dan baris pada source release | Field | Sumber pilihan | Multi-select |
|---|---|---|---|
| [Banks/Edit.cshtml:146](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Banks/Edit.cshtml:146) | `MergeTargetBankId` | `Model.MergeTargets)` | Tidak |
| [BusinessPartnerGroups/AssignPartner.cshtml:68](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/BusinessPartnerGroups/AssignPartner.cshtml:68) | `Input.BusinessPartnerId` | `Model.Partners)` | Tidak |
| [BusinessPartnerGroups/AssignPartner.cshtml:90](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/BusinessPartnerGroups/AssignPartner.cshtml:90) | `Input.CustomerGroupId` | `Model.CustomerGroups)` | Tidak |
| [BusinessPartnerGroups/AssignPartner.cshtml:100](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/BusinessPartnerGroups/AssignPartner.cshtml:100) | `Input.SupplierGroupId` | `Model.SupplierGroups)` | Tidak |
| [BusinessPartnerGroups/Create.cshtml:65](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/BusinessPartnerGroups/Create.cshtml:65) | `Input.SalesPriceListId` | `Model.SalesPriceLists)` | Tidak |
| [BusinessPartnerGroups/Create.cshtml:75](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/BusinessPartnerGroups/Create.cshtml:75) | `Input.PurchasePriceListId` | `Model.PurchasePriceLists)` | Tidak |
| [BusinessPartnerGroups/Create.cshtml:85](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/BusinessPartnerGroups/Create.cshtml:85) | `Input.PaymentTermId` | `Model.PaymentTerms)` | Tidak |
| [BusinessPartnerGroups/Edit.cshtml:89](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/BusinessPartnerGroups/Edit.cshtml:89) | `Input.SalesPriceListId` | `Model.SalesPriceLists)` | Tidak |
| [BusinessPartnerGroups/Edit.cshtml:101](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/BusinessPartnerGroups/Edit.cshtml:101) | `Input.PurchasePriceListId` | `Model.PurchasePriceLists)` | Tidak |
| [BusinessPartnerGroups/Edit.cshtml:113](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/BusinessPartnerGroups/Edit.cshtml:113) | `Input.PaymentTermId` | `Model.PaymentTerms)` | Tidak |
| [Cases/Create.cshtml:23](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Cases/Create.cshtml:23) | `Input.BusinessPartnerId` | `Model.BusinessPartnerOptions` | Tidak |
| [Cases/Create.cshtml:27](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Cases/Create.cshtml:27) | `Input.OwnerUserId` | `Model.OwnerOptions` | Tidak |
| [Cases/Overview.cshtml:55](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Cases/Overview.cshtml:55) | `EditBusinessPartnerId` | `Model.BusinessPartnerOptions` | Tidak |
| [Cases/Overview.cshtml:96](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Cases/Overview.cshtml:96) | `NewOwnerUserId` | `Model.OwnerOptions` | Tidak |
| [Company/Index.cshtml:130](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Company/Index.cshtml:130) | `Input.BaseCurrencyId` | `Model.CurrencyOptions)` | Tidak |
| [Distribution/References.cshtml:15](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Distribution/References.cshtml:15) | `Input.ParentId` | `Model.Parents) ` | Tidak |
| [Distribution/References.cshtml:18](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Distribution/References.cshtml:18) | `Input.BranchId` | `Model.Branches) ` | Tidak |
| [Distribution/References.cshtml:19](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Distribution/References.cshtml:19) | `Input.UserId` | `Model.Users) ` | Tidak |
| [Distribution/References.cshtml:22](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Distribution/References.cshtml:22) | `Input.BrandId` | `Model.Brands) ` | Tidak |
| [Distribution/Swap.cshtml:11](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Distribution/Swap.cshtml:11) | `InvoiceLineId` | `Model.InvoiceLines` | Tidak |
| [Distribution/Swap.cshtml:14](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Distribution/Swap.cshtml:14) | `ReplacementToken` | `Model.ReplacementUnits` | Tidak |
| [Distribution/Swap.cshtml:14](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Distribution/Swap.cshtml:14) | `ReturnedConditionId` | `Model.Conditions` | Tidak |
| [Distribution/Swap.cshtml:18](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Distribution/Swap.cshtml:18) | `ConditionCode` | `Model.ConditionCodes` | Tidak |
| [Distribution/Units.cshtml:16](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Distribution/Units.cshtml:16) | `WarehouseId` | `Model.Warehouses` | Tidak |
| [Distribution/Units.cshtml:16](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Distribution/Units.cshtml:16) | `ConditionId` | `Model.Conditions` | Tidak |
| [Distribution/Units.cshtml:16](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Distribution/Units.cshtml:16) | `ServicePartnerId` | `Model.Partners` | Tidak |
| [Finance/Budgets.cshtml:22](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Finance/Budgets.cshtml:22) | `Input.BranchId` | `Model.Branches)` | Tidak |
| [Finance/Budgets.cshtml:23](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Finance/Budgets.cshtml:23) | `Input.FiscalYearId` | `Model.Years)` | Tidak |
| [Finance/Budgets.cshtml:29](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Finance/Budgets.cshtml:29) | `Input.Lines[i].FiscalPeriodId` | `Model.Periods)` | Tidak |
| [Finance/Budgets.cshtml:30](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Finance/Budgets.cshtml:30) | `Input.Lines[i].FinanceAccountId` | `Model.Accounts)` | Tidak |
| [Finance/Budgets.cshtml:31](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Finance/Budgets.cshtml:31) | `Input.Lines[i].DepartmentId` | `Model.Departments)` | Tidak |
| [Finance/Budgets.cshtml:55](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Finance/Budgets.cshtml:55) | `budgetLineId` | `doc.Lines)` | Tidak |
| [Finance/Budgets.cshtml:73](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Finance/Budgets.cshtml:73) | `counterAccountId` | `Model.CounterAccounts.Where(x=>x.Id!=budgetLine.FinanceAccountId))` | Tidak |
| [Finance/FxValuations.cshtml:19](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Finance/FxValuations.cshtml:19) | `BranchId` | `Model.Branches)` | Tidak |
| [Finance/FxValuations.cshtml:20](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Finance/FxValuations.cshtml:20) | `GainAccountId` | `Model.Accounts.Where(x=>x.Type=="Revenue"))` | Tidak |
| [Finance/FxValuations.cshtml:21](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Finance/FxValuations.cshtml:21) | `LossAccountId` | `Model.Accounts.Where(x=>x.Type=="Expense"))` | Tidak |
| [Finance/FxValuations.cshtml:22](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Finance/FxValuations.cshtml:22) | `EquityAccountId` | `Model.Accounts.Where(x=>x.Type=="Equity"))` | Tidak |
| [Finance/FxValuations.cshtml:31](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Finance/FxValuations.cshtml:31) | `BranchId` | `Model.Branches)` | Tidak |
| [Finance/FxValuations.cshtml:32](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Finance/FxValuations.cshtml:32) | `RateId` | `Model.Rates)` | Tidak |
| [Finance/FxValuations.cshtml:36](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Finance/FxValuations.cshtml:36) | `BusinessPartnerId` | `Model.Partners)` | Tidak |
| [Finance/JournalSchedules.cshtml:28](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Finance/JournalSchedules.cshtml:28) | `Input.BranchId` | `Model.Branches)` | Tidak |
| [Finance/JournalSchedules.cshtml:29](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Finance/JournalSchedules.cshtml:29) | `Input.CurrencyId` | `Model.Currencies)` | Tidak |
| [Finance/JournalSchedules.cshtml:44](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Finance/JournalSchedules.cshtml:44) | `Input.Lines[i].FinanceAccountId` | `Model.Accounts)` | Tidak |
| [Finance/JournalSchedules.cshtml:45](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Finance/JournalSchedules.cshtml:45) | `Input.Lines[i].DepartmentId` | `Model.Departments)` | Tidak |
| [FinanceAccounts/Create.cshtml:54](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/FinanceAccounts/Create.cshtml:54) | `Input.ParentAccountId` | `Model.ParentAccounts)` | Tidak |
| [FinanceAccounts/Create.cshtml:64](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/FinanceAccounts/Create.cshtml:64) | `Input.AccountTypeId` | `Model.AccountTypes)` | Tidak |
| [FinanceAccounts/Create.cshtml:77](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/FinanceAccounts/Create.cshtml:77) | `Input.AccountSubtypeId` | `Model.AccountSubtypes)` | Tidak |
| [FinanceAccounts/Create.cshtml:95](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/FinanceAccounts/Create.cshtml:95) | `Input.CurrencyId` | `Model.Currencies)` | Tidak |
| [FinanceAccounts/CreateSubtype.cshtml:45](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/FinanceAccounts/CreateSubtype.cshtml:45) | `Input.AccountTypeId` | `Model.AccountTypes)` | Tidak |
| [FinanceAccounts/Edit.cshtml:164](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/FinanceAccounts/Edit.cshtml:164) | `parentAccountId` | `Model.ParentAccounts)` | Tidak |
| [FinanceAccounts/Edit.cshtml:178](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/FinanceAccounts/Edit.cshtml:178) | `accountTypeId` | `Model.AccountTypes)` | Tidak |
| [FinanceAccounts/Edit.cshtml:193](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/FinanceAccounts/Edit.cshtml:193) | `accountSubtypeId` | `Model.AccountSubtypes)` | Tidak |
| [FinanceAccounts/Edit.cshtml:214](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/FinanceAccounts/Edit.cshtml:214) | `currencyId` | `Model.Currencies)` | Tidak |
| [FinanceAccounts/EditSubtype.cshtml:57](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/FinanceAccounts/EditSubtype.cshtml:57) | `subtype.accountTypeId` | `Model.AccountTypes)` | Tidak |
| [FinanceReferences/CreateExchangeRate.cshtml:43](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/FinanceReferences/CreateExchangeRate.cshtml:43) | `Input.CurrencyId` | `Model.Currencies)` | Tidak |
| [FinanceReferences/CreateExchangeRate.cshtml:52](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/FinanceReferences/CreateExchangeRate.cshtml:52) | `Input.CurrencyId` | `Model.Currencies)` | Tidak |
| [FormConfigurations/Overview.cshtml:58](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/FormConfigurations/Overview.cshtml:58) | `Preview.RoleId` | `Model.Roles) ` | Tidak |
| [GeneralJournals/AddLine.cshtml:24](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/GeneralJournals/AddLine.cshtml:24) | `Input.FinanceAccountId` | `Model.Accounts)` | Tidak |
| [GeneralJournals/AddLine.cshtml:48](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/GeneralJournals/AddLine.cshtml:48) | `Input.CurrencyId` | `Model.Currencies)` | Tidak |
| [GeneralJournals/AddLine.cshtml:65](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/GeneralJournals/AddLine.cshtml:65) | `Input.DepartmentId` | `Model.Departments)` | Tidak |
| [GeneralJournals/AddLine.cshtml:76](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/GeneralJournals/AddLine.cshtml:76) | `Input.BusinessPartnerId` | `Model.Partners)` | Tidak |
| [GeneralJournals/AddLine.cshtml:87](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/GeneralJournals/AddLine.cshtml:87) | `Input.ProductId` | `Model.Products)` | Tidak |
| [GeneralJournals/Create.cshtml:25](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/GeneralJournals/Create.cshtml:25) | `Input.BranchId` | `Model.Branches)` | Tidak |
| [GeneralJournals/Create.cshtml:37](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/GeneralJournals/Create.cshtml:37) | `Input.CurrencyId` | `Model.Currencies)` | Tidak |
| [GeneralJournals/Overview.cshtml:80](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/GeneralJournals/Overview.cshtml:80) | `EditBranchId` | `Model.Branches) ` | Tidak |
| [GeneralJournals/Overview.cshtml:81](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/GeneralJournals/Overview.cshtml:81) | `EditCurrencyId` | `Model.Currencies) ` | Tidak |
| [HolidayCalendars/Create.cshtml:50](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/HolidayCalendars/Create.cshtml:50) | `Input.CompanyId` | `Model.Companies)` | Tidak |
| [HolidayCalendars/Create.cshtml:60](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/HolidayCalendars/Create.cshtml:60) | `Input.BranchId` | `Model.Branches)` | Tidak |
| [HolidayCalendars/Edit.cshtml:78](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/HolidayCalendars/Edit.cshtml:78) | `Input.CompanyId` | `Model.Companies)` | Tidak |
| [HolidayCalendars/Edit.cshtml:88](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/HolidayCalendars/Edit.cshtml:88) | `Input.BranchId` | `Model.Branches)` | Tidak |
| [Inventory/AddLine.cshtml:17](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Inventory/AddLine.cshtml:17) | `Input.ProductId` | `Model.Products) ` | Tidak |
| [Inventory/AddLine.cshtml:21](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Inventory/AddLine.cshtml:21) | `Input.StockLotSerialId` | `Model.Units) ` | Tidak |
| [Inventory/Create.cshtml:31](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Inventory/Create.cshtml:31) | `Input.ProductId` | `Model.Products) ` | Tidak |
| [Inventory/Create.cshtml:32](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Inventory/Create.cshtml:32) | `Input.WarehouseId` | `Model.Warehouses) ` | Tidak |
| [Inventory/Create.cshtml:35](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Inventory/Create.cshtml:35) | `Input.DestinationWarehouseId` | `Model.Warehouses) ` | Tidak |
| [Inventory/Create.cshtml:45](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Inventory/Create.cshtml:45) | `Input.ProductId` | `Model.Products) ` | Tidak |
| [Inventory/Create.cshtml:46](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Inventory/Create.cshtml:46) | `Input.WarehouseId` | `Model.Warehouses) ` | Tidak |
| [Inventory/Create.cshtml:48](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Inventory/Create.cshtml:48) | `Input.StockLotSerialId` | `Model.Lots) ` | Tidak |
| [Inventory/Create.cshtml:56](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Inventory/Create.cshtml:56) | `Input.WarehouseId` | `Model.Warehouses) ` | Tidak |
| [Inventory/Create.cshtml:57](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Inventory/Create.cshtml:57) | `Input.DestinationWarehouseId` | `Model.Warehouses) ` | Tidak |
| [Inventory/Create.cshtml:58](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Inventory/Create.cshtml:58) | `Input.ReasonId` | `Model.Reasons) ` | Tidak |
| [Inventory/Create.cshtml:79](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Inventory/Create.cshtml:79) | `Input.Lines[index].ProductId` | `Model.Products) ` | Tidak |
| [Inventory/Create.cshtml:80](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Inventory/Create.cshtml:80) | `Input.Lines[index].StockLotSerialId` | `Model.CountUnits) ` | Tidak |
| [Inventory/Overview.cshtml:61](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Inventory/Overview.cshtml:61) | `Edit.WarehouseId` | `Model.EditWarehouses) ` | Tidak |
| [Inventory/Overview.cshtml:62](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Inventory/Overview.cshtml:62) | `Edit.DestinationWarehouseId` | `Model.EditWarehouses) ` | Tidak |
| [Inventory/Overview.cshtml:68](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Inventory/Overview.cshtml:68) | `Edit.WarehouseId` | `Model.EditWarehouses) ` | Tidak |
| [Inventory/Overview.cshtml:69](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Inventory/Overview.cshtml:69) | `Edit.ReasonId` | `Model.EditReasons) ` | Tidak |
| [Inventory/Overview.cshtml:75](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Inventory/Overview.cshtml:75) | `Edit.WarehouseId` | `Model.EditWarehouses) ` | Tidak |
| [Inventory/Overview.cshtml:90](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Inventory/Overview.cshtml:90) | `Edit.ProductId` | `Model.EditProducts) ` | Tidak |
| [Inventory/Overview.cshtml:91](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Inventory/Overview.cshtml:91) | `Edit.WarehouseId` | `Model.EditWarehouses) ` | Tidak |
| [Inventory/Overview.cshtml:100](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Inventory/Overview.cshtml:100) | `Edit.DestinationWarehouseId` | `Model.EditWarehouses) ` | Tidak |
| [Inventory/TransferDemo.cshtml:36](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Inventory/TransferDemo.cshtml:36) | `SourceBalanceId` | `Model.Sources) ` | Tidak |
| [Inventory/TransferDemo.cshtml:48](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Inventory/TransferDemo.cshtml:48) | `DestinationWarehouseId` | `Model.Destinations) ` | Tidak |
| [Leads/Create.cshtml:23](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Leads/Create.cshtml:23) | `Input.OwnerUserId` | `Model.OwnerOptions` | Tidak |
| [Leads/Create.cshtml:24](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Leads/Create.cshtml:24) | `Input.CurrencyId` | `Model.CurrencyOptions` | Tidak |
| [MasterData/AssignWarehouseProduct.cshtml:55](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/MasterData/AssignWarehouseProduct.cshtml:55) | `Input.WarehouseId` | `Model.Warehouses)` | Tidak |
| [MasterData/AssignWarehouseProduct.cshtml:73](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/MasterData/AssignWarehouseProduct.cshtml:73) | `Input.ProductId` | `Model.Products)` | Tidak |
| [MasterData/CreateCompany.cshtml:44](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/MasterData/CreateCompany.cshtml:44) | `Input.BaseCurrencyId` | `Model.CurrencyOptions) ` | Tidak |
| [MasterData/CreateCurrency.cshtml:94](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/MasterData/CreateCurrency.cshtml:94) | `Input.IsoCode` | `Model.IsoCurrencies)` | Tidak |
| [MasterData/CreateDepartment.cshtml:65](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/MasterData/CreateDepartment.cshtml:65) | `Input.CompanyId` | `Model.Companies) ` | Tidak |
| [MasterData/CreateDepartment.cshtml:73](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/MasterData/CreateDepartment.cshtml:73) | `Input.BranchId` | `Model.Branches) ` | Tidak |
| [MasterData/CreateWarehouse.cshtml:59](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/MasterData/CreateWarehouse.cshtml:59) | `Input.BranchId` | `Model.Branches) ` | Tidak |
| [MasterData/Edit.cshtml:49](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/MasterData/Edit.cshtml:49) | `Input.CompanyId` | `Model.Companies) ` | Tidak |
| [MasterData/Edit.cshtml:58](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/MasterData/Edit.cshtml:58) | `Input.BranchId` | `Model.Branches) ` | Tidak |
| [MasterData/Edit.cshtml:67](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/MasterData/Edit.cshtml:67) | `Input.CompanyId` | `Model.Companies) ` | Tidak |
| [MasterData/Edit.cshtml:68](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/MasterData/Edit.cshtml:68) | `Input.OptionalBranchId` | `Model.Branches) ` | Tidak |
| [MasterData/EditCurrency.cshtml:71](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/MasterData/EditCurrency.cshtml:71) | `Input.IsoCode` | `Model.IsoCurrencies)` | Tidak |
| [Opportunities/Create.cshtml:23](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Opportunities/Create.cshtml:23) | `Input.BusinessPartnerId` | `Model.BusinessPartnerOptions` | Tidak |
| [Opportunities/Create.cshtml:27](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Opportunities/Create.cshtml:27) | `Input.OwnerUserId` | `Model.OwnerOptions` | Tidak |
| [Opportunities/Create.cshtml:31](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Opportunities/Create.cshtml:31) | `Input.CurrencyId` | `Model.CurrencyOptions` | Tidak |
| [PartnerBankAccounts/Create.cshtml:58](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/PartnerBankAccounts/Create.cshtml:58) | `Input.BusinessPartnerId` | `Model.Partners)` | Tidak |
| [PartnerBankAccounts/Create.cshtml:69](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/PartnerBankAccounts/Create.cshtml:69) | `Input.BankId` | `Model.Banks)` | Tidak |
| [PartnerBankAccounts/Create.cshtml:84](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/PartnerBankAccounts/Create.cshtml:84) | `Input.CurrencyId` | `Model.Currencies)` | Tidak |
| [PartnerBankAccounts/Overview.cshtml:140](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/PartnerBankAccounts/Overview.cshtml:140) | `bankId` | `Model.Banks)` | Tidak |
| [PartnerBankAccounts/Overview.cshtml:176](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/PartnerBankAccounts/Overview.cshtml:176) | `currencyId` | `Model.Currencies)` | Tidak |
| [Payments/AddAllocation.cshtml:31](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Payments/AddAllocation.cshtml:31) | `Input.OpenItemId` | `Model.OpenItems)` | Tidak |
| [Payments/Advances.cshtml:16](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Payments/Advances.cshtml:16) | `TargetId` | `Model.Targets) ` | Tidak |
| [Payments/Create.cshtml:38](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Payments/Create.cshtml:38) | `Input.BranchId` | `Model.Branches)` | Tidak |
| [Payments/Create.cshtml:48](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Payments/Create.cshtml:48) | `Input.BusinessPartnerId` | `Model.Partners)` | Tidak |
| [Payments/Create.cshtml:58](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Payments/Create.cshtml:58) | `Input.CurrencyId` | `Model.Currencies)` | Tidak |
| [Payments/Create.cshtml:68](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Payments/Create.cshtml:68) | `Input.PaymentMethodId` | `Model.Methods)` | Tidak |
| [Payments/Create.cshtml:78](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Payments/Create.cshtml:78) | `Input.CashBankAccountId` | `Model.CashBankAccounts)` | Tidak |
| [Payments/Create.cshtml:88](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Payments/Create.cshtml:88) | `Input.PartnerBankAccountId` | `Model.PartnerBankAccounts)` | Tidak |
| [Payments/Details.cshtml:49](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Payments/Details.cshtml:49) | `Instrument.BankId` | `Model.Banks) ` | Tidak |
| [Payments/Overview.cshtml:170](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Payments/Overview.cshtml:170) | `branchId` | `Model.Branches)` | Tidak |
| [Payments/Overview.cshtml:180](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Payments/Overview.cshtml:180) | `businessPartnerId` | `Model.Partners)` | Tidak |
| [Payments/Overview.cshtml:191](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Payments/Overview.cshtml:191) | `currencyId` | `Model.Currencies)` | Tidak |
| [Payments/Overview.cshtml:201](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Payments/Overview.cshtml:201) | `paymentMethodId` | `Model.Methods)` | Tidak |
| [Payments/Overview.cshtml:211](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Payments/Overview.cshtml:211) | `cashBankAccountId` | `Model.CashBankAccounts)` | Tidak |
| [Payments/Overview.cshtml:222](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Payments/Overview.cshtml:222) | `partnerBankAccountId` | `Model.PartnerBankAccounts)` | Tidak |
| [Payments/Withholding.cshtml:44](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Payments/Withholding.cshtml:44) | `Input.TaxCodeId` | `d.TaxCodes) ` | Tidak |
| [Positions/Create.cshtml:36](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Positions/Create.cshtml:36) | `Input.CompanyId` | `Model.Companies) ` | Tidak |
| [Positions/Create.cshtml:37](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Positions/Create.cshtml:37) | `Input.DepartmentId` | `Model.Departments) ` | Tidak |
| [Positions/Overview.cshtml:62](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Positions/Overview.cshtml:62) | `userId` | `Model.UserOptions) ` | Tidak |
| [Positions/Overview.cshtml:63](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Positions/Overview.cshtml:63) | `departmentId` | `Model.DepartmentOptions) ` | Tidak |
| [Positions/Overview.cshtml:94](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Positions/Overview.cshtml:94) | `parentPositionId` | `Model.PositionOptions) ` | Tidak |
| [Positions/Overview.cshtml:123](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Positions/Overview.cshtml:123) | `childPositionId` | `Model.PositionOptions) ` | Tidak |
| [PriceLists/Create.cshtml:43](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/PriceLists/Create.cshtml:43) | `Input.CurrencyId` | `Model.Currencies` | Tidak |
| [PriceLists/Create.cshtml:51](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/PriceLists/Create.cshtml:51) | `Input.BranchId` | `Model.Branches` | Tidak |
| [PriceLists/CreateItem.cshtml:46](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/PriceLists/CreateItem.cshtml:46) | `Input.ProductSupplierId` | `Model.SupplierProducts)` | Tidak |
| [PriceLists/CreateItem.cshtml:71](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/PriceLists/CreateItem.cshtml:71) | `Input.ProductUomId` | `Model.ProductUoms)` | Tidak |
| [PriceLists/CreateVersion.cshtml:53](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/PriceLists/CreateVersion.cshtml:53) | `Input.SourceVersionId` | `Model.SourceVersions` | Tidak |
| [PriceLists/Edit.cshtml:74](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/PriceLists/Edit.cshtml:74) | `Input.CurrencyId` | `Model.Currencies` | Tidak |
| [PriceLists/Edit.cshtml:79](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/PriceLists/Edit.cshtml:79) | `Input.BranchId` | `Model.Branches` | Tidak |
| [ProductCatalog/Create.cshtml:25](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/ProductCatalog/Create.cshtml:25) | `Input.RelatedId` | `Model.ParentCategories) ` | Tidak |
| [ProductCatalog/Create.cshtml:39](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/ProductCatalog/Create.cshtml:39) | `Input.RelatedId` | `Model.UomCategories) ` | Tidak |
| [ProductCatalog/CreateRelation.cshtml:19](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/ProductCatalog/CreateRelation.cshtml:19) | `Input.RelatedId` | `Model.Units) ` | Tidak |
| [ProductCatalog/CreateRelation.cshtml:25](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/ProductCatalog/CreateRelation.cshtml:25) | `Input.RelatedId` | `Model.ProductUoms) ` | Tidak |
| [ProductCatalog/CreateRelation.cshtml:32](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/ProductCatalog/CreateRelation.cshtml:32) | `Input.RelatedId` | `Model.Suppliers) ` | Tidak |
| [ProductCatalog/CreateRelation.cshtml:33](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/ProductCatalog/CreateRelation.cshtml:33) | `Input.ProductUomId` | `Model.ProductUoms) ` | Tidak |
| [Purchasing/AddRequestLine.cshtml:20](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Purchasing/AddRequestLine.cshtml:20) | `Input.ProductId` | `Model.Products` | Tidak |
| [Purchasing/AddRequestLine.cshtml:29](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Purchasing/AddRequestLine.cshtml:29) | `Input.SuggestedSupplierId` | `Model.Suppliers` | Tidak |
| [Purchasing/CreateInvoice.cshtml:24](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Purchasing/CreateInvoice.cshtml:24) | `Input.TaxCodeIds` | `Model.TaxOptions` | Ya |
| [Purchasing/CreateInvoice.cshtml:62](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Purchasing/CreateInvoice.cshtml:62) | `Input.Lines[i].SerialUnitIds` | `choices.Items` | Ya |
| [Purchasing/CreateOrder.cshtml:29](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Purchasing/CreateOrder.cshtml:29) | `Input.SupplierId` | `Model.Suppliers` | Tidak |
| [Purchasing/CreateOrder.cshtml:30](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Purchasing/CreateOrder.cshtml:30) | `Input.PaymentTermId` | `Model.PaymentTerms` | Tidak |
| [Purchasing/CreateRequest.cshtml:19](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Purchasing/CreateRequest.cshtml:19) | `Input.BranchId` | `Model.Branches` | Tidak |
| [Purchasing/CreateRequest.cshtml:20](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Purchasing/CreateRequest.cshtml:20) | `Input.DepartmentId` | `Model.Departments` | Tidak |
| [Purchasing/CreateRequest.cshtml:21](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Purchasing/CreateRequest.cshtml:21) | `Input.WarehouseId` | `Model.Warehouses` | Tidak |
| [Purchasing/CreateRequest.cshtml:22](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Purchasing/CreateRequest.cshtml:22) | `Input.CurrencyId` | `Model.Currencies` | Tidak |
| [Purchasing/Overview.cshtml:186](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Purchasing/Overview.cshtml:186) | `branchId` | `Model.Branches)` | Tidak |
| [Purchasing/Overview.cshtml:196](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Purchasing/Overview.cshtml:196) | `departmentId` | `Model.Departments)` | Tidak |
| [Purchasing/Overview.cshtml:206](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Purchasing/Overview.cshtml:206) | `warehouseId` | `Model.Warehouses)` | Tidak |
| [Purchasing/Overview.cshtml:217](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Purchasing/Overview.cshtml:217) | `currencyId` | `Model.Currencies)` | Tidak |
| [Purchasing/Overview.cshtml:227](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Purchasing/Overview.cshtml:227) | `requesterUserId` | `Model.Requesters)` | Tidak |
| [Purchasing/Overview.cshtml:280](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Purchasing/Overview.cshtml:280) | `supplierId` | `Model.Suppliers)` | Tidak |
| [Purchasing/Overview.cshtml:290](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Purchasing/Overview.cshtml:290) | `branchId` | `Model.Branches)` | Tidak |
| [Purchasing/Overview.cshtml:300](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Purchasing/Overview.cshtml:300) | `departmentId` | `Model.Departments)` | Tidak |
| [Purchasing/Overview.cshtml:310](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Purchasing/Overview.cshtml:310) | `warehouseId` | `Model.Warehouses)` | Tidak |
| [Purchasing/Overview.cshtml:321](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Purchasing/Overview.cshtml:321) | `currencyId` | `Model.Currencies)` | Tidak |
| [Purchasing/Overview.cshtml:331](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Purchasing/Overview.cshtml:331) | `paymentTermId` | `Model.PaymentTerms)` | Tidak |
| [Purchasing/Overview.cshtml:475](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Purchasing/Overview.cshtml:475) | `@(lineFieldPrefix + ` | `Model.Products)` | Tidak |
| [Purchasing/Overview.cshtml:511](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Purchasing/Overview.cshtml:511) | `@(lineFieldPrefix + ` | `Model.Suppliers)` | Tidak |
| [Purchasing/Rfqs/Create.cshtml:5](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Purchasing/Rfqs/Create.cshtml:5) | `PurchaseRequestId` | `Model.Requests) ` | Tidak |
| [Purchasing/Rfqs/Create.cshtml:13](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Purchasing/Rfqs/Create.cshtml:13) | `Input.SupplierIds` | `Model.Suppliers) ` | Ya |
| [Purchasing/Rfqs/Overview.cshtml:53](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Purchasing/Rfqs/Overview.cshtml:53) | `BidId` | `Model.Responses.Where(x => x.Comparison.Comparable)) ` | Tidak |
| [Purchasing/Rfqs/Response.cshtml:5](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Purchasing/Rfqs/Response.cshtml:5) | `SupplierId` | `Model.Suppliers) ` | Tidak |
| [Purchasing/Rfqs/Response.cshtml:9](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Purchasing/Rfqs/Response.cshtml:9) | `Input.CurrencyId` | `Model.Currencies) ` | Tidak |
| [Purchasing/Rfqs/Response.cshtml:12](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Purchasing/Rfqs/Response.cshtml:12) | `Input.PaymentTermId` | `Model.PaymentTerms) ` | Tidak |
| [Purchasing/Rfqs/Response.cshtml:15](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Purchasing/Rfqs/Response.cshtml:15) | `Input.TaxCodeIds` | `Model.TaxCodes) ` | Ya |
| [Purchasing/Rfqs/Response.cshtml:20](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Purchasing/Rfqs/Response.cshtml:20) | `Input.Lines[i].UnitId` | `units) ` | Tidak |
| [Quotations/Overview.cshtml:248](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Quotations/Overview.cshtml:248) | `UnitOfMeasureId` | `Model.UnitOfMeasureOptions` | Tidak |
| [Quotations/Overview.cshtml:295](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Quotations/Overview.cshtml:295) | `UnitOfMeasureId` | `Model.UnitOfMeasureOptions` | Tidak |
| [Reports/Financial.cshtml:12](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Reports/Financial.cshtml:12) | `BudgetVersionId` | `Model.BudgetVersions) ` | Tidak |
| [Reports/Financial.cshtml:15](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Reports/Financial.cshtml:15) | `BranchId` | `Model.Branches) ` | Tidak |
| [Reports/Financial.cshtml:16](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Reports/Financial.cshtml:16) | `DepartmentId` | `Model.Departments) ` | Tidak |
| [Reports/Overview.cshtml:43](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Reports/Overview.cshtml:43) | `SelectedViewId` | `Model.AvailableViews)` | Tidak |
| [Returns/Create.cshtml:5](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Returns/Create.cshtml:5) | `SourceInvoiceId` | `Model.Invoices` | Tidak |
| [Returns/Create.cshtml:9](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Returns/Create.cshtml:9) | `WarehouseId` | `Model.Warehouses` | Tidak |
| [Returns/Create.cshtml:14](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Returns/Create.cshtml:14) | `Lines[i].SerialIds` | `Model.Units.GetValueOrDefault(line.Id)` | Ya |
| [Returns/Create.cshtml:14](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Returns/Create.cshtml:14) | `Lines[i].ConditionId` | `Model.Conditions` | Tidak |
| [Returns/Overview.cshtml:34](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Returns/Overview.cshtml:34) | `TargetOpenItemId` | `Model.Targets` | Tidak |
| [SalesInvoices/Create.cshtml:22](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/SalesInvoices/Create.cshtml:22) | `SalesOrderId` | `Model.SalesOrderOptions` | Tidak |
| [SalesInvoices/Create.cshtml:85](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/SalesInvoices/Create.cshtml:85) | `Input.TaxCodeIds` | `Model.TaxOptions` | Ya |
| [SalesInvoices/Create.cshtml:93](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/SalesInvoices/Create.cshtml:93) | `Input.BranchId` | `Model.BranchOptions` | Tidak |
| [SalesInvoices/Create.cshtml:188](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/SalesInvoices/Create.cshtml:188) | `Input.Lines[i].SerialUnitIds` | `serialChoices.Items` | Ya |
| [SalesOrders/Create.cshtml:22](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/SalesOrders/Create.cshtml:22) | `QuotationId` | `Model.QuotationOptions` | Tidak |
| [SalesOrders/Create.cshtml:82](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/SalesOrders/Create.cshtml:82) | `Input.WarehouseId` | `Model.WarehouseOptions` | Tidak |
| [SalesOrders/CreateGoodsIssue.cshtml:89](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/SalesOrders/CreateGoodsIssue.cshtml:89) | `Input.Lines[i].SerialUnitIds` | `serialChoices.Items` | Ya |
| [SalesOrders/Overview.cshtml:88](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/SalesOrders/Overview.cshtml:88) | `EditSalesPriceListId` | `Model.SalesPriceListOptions` | Tidak |
| [SalesOrders/Overview.cshtml:92](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/SalesOrders/Overview.cshtml:92) | `EditPaymentTermId` | `Model.PaymentTermOptions` | Tidak |
| [ServiceAssignments/Create.cshtml:24](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/ServiceAssignments/Create.cshtml:24) | `Input.TechnicianUserId` | `Model.TechnicianOptions` | Tidak |
| [ServiceAssignments/Overview.cshtml:48](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/ServiceAssignments/Overview.cshtml:48) | `EditTechnicianUserId` | `Model.TechnicianOptions` | Tidak |
| [Shared/_WorkspaceSelector.cshtml:6](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Shared/_WorkspaceSelector.cshtml:6) | `companyId` | `Model.Companies) ` | Tidak |
| [Shared/_WorkspaceSelector.cshtml:12](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Shared/_WorkspaceSelector.cshtml:12) | `branchId` | `Model.Branches)` | Tidak |
| [Tasks/Create.cshtml:98](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Tasks/Create.cshtml:98) | `Input.Checklist[index].AssignedUserId` | `Model.Users) ` | Tidak |
| [Tasks/Create.cshtml:110](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Tasks/Create.cshtml:110) | `(dynamic/unnamed)` | `Model.Users) ` | Tidak |
| [TaxCodes/Calculator.cshtml:8](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/TaxCodes/Calculator.cshtml:8) | `Input.CurrencyId` | `Model.Currencies` | Tidak |
| [TaxCodes/Calculator.cshtml:11](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/TaxCodes/Calculator.cshtml:11) | `Input.TaxCodeIds` | `Model.Taxes` | Ya |
| [TaxCodes/Create.cshtml:38](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/TaxCodes/Create.cshtml:38) | `Input.@field` | `Model.Accounts) ` | Tidak |
| [TaxCodes/Edit.cshtml:49](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/TaxCodes/Edit.cshtml:49) | `@mapping.Item2` | `Model.Accounts)` | Tidak |
| [Users/_UserForm.cshtml:53](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Users/_UserForm.cshtml:53) | `Input.DefaultBranchId` | `Model.Branches) ` | Tidak |
| [Users/_UserForm.cshtml:60](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Users/_UserForm.cshtml:60) | `Input.DefaultWarehouseId` | `Model.Warehouses) ` | Tidak |
| [Users/_UserForm.cshtml:118](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Users/_UserForm.cshtml:118) | `Input.PrimaryRoleId` | `Model.Roles) ` | Tidak |
| [Users/Index.cshtml:47](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Users/Index.cshtml:47) | `RoleId` | `Model.RoleFilters) ` | Tidak |
| [WorkOrderLineItems/Create.cshtml:25](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/WorkOrderLineItems/Create.cshtml:25) | `Input.ProductId` | `Model.ProductOptions` | Tidak |
| [WorkOrderLineItems/Overview.cshtml:46](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/WorkOrderLineItems/Overview.cshtml:46) | `EditProductId` | `Model.ProductOptions` | Tidak |
| [WorkOrderLineItems/Overview.cshtml:68](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/WorkOrderLineItems/Overview.cshtml:68) | `MaterialWarehouseId` | `Model.MaterialWarehouses` | Tidak |
| [WorkOrderLineItems/Overview.cshtml:73](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/WorkOrderLineItems/Overview.cshtml:73) | `MaterialStockLotSerialId` | `Model.MaterialUnits` | Tidak |
| [WorkOrders/Create.cshtml:24](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/WorkOrders/Create.cshtml:24) | `Input.BranchId` | `Model.BranchOptions` | Tidak |
| [WorkOrders/Create.cshtml:25](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/WorkOrders/Create.cshtml:25) | `Input.OwnerUserId` | `Model.OwnerOptions` | Tidak |
| [WorkOrders/Overview.cshtml:58](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/WorkOrders/Overview.cshtml:58) | `EditBranchId` | `Model.BranchOptions` | Tidak |
| [WorkOrders/Overview.cshtml:59](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/WorkOrders/Overview.cshtml:59) | `EditOwnerUserId` | `Model.OwnerOptions` | Tidak |

## Shared dan konfigurasi yang perlu ditinjau

| File | Field | Catatan |
|---|---|---|
| [CustomFields/Create.cshtml:26](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/CustomFields/Create.cshtml:26) | `Input.Resource` | configuration_choice |
| [CustomFields/Create.cshtml:74](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/CustomFields/Create.cshtml:74) | `Input.ReferenceResource` | configuration_choice |
| [Distribution/Profile.cshtml:24](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Distribution/Profile.cshtml:24) | `Values[@spec.Name]` | conditional_search |
| [FormConfigurations/Create.cshtml:31](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/FormConfigurations/Create.cshtml:31) | `Input.Resource` | configuration_choice |
| [Reports/Create.cshtml:26](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Reports/Create.cshtml:26) | `Input.DatasetCode` | configuration_choice |
| [Reports/Financial.cshtml:11](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Reports/Financial.cshtml:11) | `Report` | configuration_choice |
| [Reports/Operational.cshtml:7](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Reports/Operational.cshtml:7) | `Dataset` | configuration_choice |
| [Reports/Operational.cshtml:9](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Reports/Operational.cshtml:9) | `Group` | configuration_choice |
| [Reports/Operational.cshtml:14](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Reports/Operational.cshtml:14) | `Filters[@i].Field` | configuration_choice |
| [Shared/_RuntimeFieldControl.cshtml:7](D:/Codexa/Project/sop_new/artifacts/deployment-20261107-product/source/SOP/Pages/Shared/_RuntimeFieldControl.cshtml:7) | `@field.Name` | shared_runtime |

## Arah perubahan

1. Gunakan pencarian ketik pada referensi data dengan pilihan kode/nama, dan pertahankan pilihan tetap yang pendek.
2. Sediakan komponen multi-select searchable; komponen searchable produk saat ini dirancang untuk pilihan tunggal.
3. Tangani field dependent (company → cabang → gudang, supplier → rekening, produk → UOM/serial), perubahan realtime, dan baris form yang ditambah secara dinamis.
4. Gunakan pencarian server untuk katalog besar; validasi pilihan, hak akses, dan scope tetap di server.
5. Uji label aksesibilitas, keyboard, pengosongan nilai, penyimpanan GUID, autosave, dan pemuatan ulang pilihan.
