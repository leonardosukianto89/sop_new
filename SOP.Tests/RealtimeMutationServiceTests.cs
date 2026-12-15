using System.Security.Claims;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Realtime;
using SOPAPPLICATION.Security;
using SOPAPPLICATION.MasterData;
using SOPDB.MasterData;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Core;
using SOPMODEL.Entities.Finance;
using SOPMODEL.Entities.MasterData;
using SOPMODEL.Entities.Purchasing;
using SOPMODEL.Entities.Workflow;

namespace SOP.Tests;

public sealed class RealtimeMutationServiceTests
{
    [Fact]
    public async Task Task_patch_autosaves_field_with_version_and_audit()
    {
        await using var db = CreateDatabase();
        var principal = CreatePrincipal();
        var actorId = Guid.Parse(
            principal.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var task = new WorkTask
        {
            Number = "TSK000001",
            Title = "Task awal",
            CreatedBy = actorId,
            Version = 1
        };
        db.WorkTasks.Add(task);
        await db.SaveChangesAsync();
        var service = CreateService(db);

        var accepted = await service.ApplyAsync(
            principal,
            new RealtimeMutation(
                PermissionResources.Task,
                task.Id,
                "title",
                JsonSerializer.SerializeToElement("Task autosave"),
                1,
                Guid.NewGuid().ToString("N")));

        Assert.True(accepted.Succeeded, accepted.Error);
        Assert.Equal("Task autosave", task.Title);
        Assert.Equal(2, task.Version);
        Assert.Contains(
            db.AuditLogs,
            x => x.Resource == PermissionResources.Task &&
                 x.Action == "AUTOSAVE" &&
                 x.EntityId == task.Id.ToString());

        var conflict = await service.ApplyAsync(
            principal,
            new RealtimeMutation(
                PermissionResources.Task,
                task.Id,
                "description",
                JsonSerializer.SerializeToElement("Perubahan stale"),
                1,
                Guid.NewGuid().ToString("N")));

        Assert.False(conflict.Succeeded);
        Assert.True(conflict.IsConflict);
        Assert.Null(task.Description);
    }

    [Fact]
    public async Task Finance_account_patch_updates_only_draft()
    {
        await using var db = CreateDatabase();
        var (type, subtype) = FinanceClassification();
        var draft = FinanceAccount(
            type,
            subtype,
            FinanceAccountStatuses.Draft);
        db.AddRange(type, subtype, draft);
        await db.SaveChangesAsync();
        var service = CreateService(db);

        var accepted = await service.ApplyAsync(
            CreatePrincipal(),
            new RealtimeMutation(
                PermissionResources.FinanceAccount,
                draft.Id,
                "name",
                JsonSerializer.SerializeToElement("Draft Updated"),
                draft.Version,
                Guid.NewGuid().ToString("N")));
        Assert.True(accepted.Succeeded, accepted.Error);
        Assert.Equal("Draft Updated", draft.Name);
        Assert.Equal(2, draft.Version);

        draft.Status = FinanceAccountStatuses.Active;
        await db.SaveChangesAsync();
        var rejected = await service.ApplyAsync(
            CreatePrincipal(),
            new RealtimeMutation(
                PermissionResources.FinanceAccount,
                draft.Id,
                "name",
                JsonSerializer.SerializeToElement("Bypass Current"),
                draft.Version,
                Guid.NewGuid().ToString("N")));
        Assert.False(rejected.Succeeded);
        Assert.Equal("Draft Updated", draft.Name);
    }

    [Fact]
    public async Task Finance_account_revision_patch_does_not_mutate_current()
    {
        await using var db = CreateDatabase();
        var (type, subtype) = FinanceClassification();
        var account = FinanceAccount(
            type,
            subtype,
            FinanceAccountStatuses.Active);
        var proposal = new FinanceAccountDraftData(
            account.ReferenceCode,
            account.AccountNumber,
            account.Name,
            null,
            type.Id,
            subtype.Id,
            false,
            false,
            false,
            false,
            null,
            null,
            FinanceAccountStatuses.Active,
            null);
        var request = new FinanceAccountChangeRequest
        {
            FinanceAccountId = account.Id,
            RevisionNo = 1,
            ChangeType = FinanceAccountChangeTypes.Update,
            Status = FinanceAccountApprovalStatuses.Draft,
            ProposedDataJson =
                FinanceAccountService.Serialize(proposal)
        };
        db.AddRange(type, subtype, account, request);
        await db.SaveChangesAsync();
        var service = CreateService(db);

        var result = await service.ApplyAsync(
            CreatePrincipal(),
            new RealtimeMutation(
                PermissionResources.FinanceAccount,
                request.Id,
                "name",
                JsonSerializer.SerializeToElement("Proposed Name"),
                request.Version,
                Guid.NewGuid().ToString("N")));

        Assert.True(result.Succeeded, result.Error);
        Assert.Equal("Current Name", account.Name);
        Assert.Equal(
            "Proposed Name",
            FinanceAccountService.Deserialize(
                request.ProposedDataJson).Name);
        Assert.Equal(2, request.Version);
    }

    [Fact]
    public async Task Finance_account_subtype_metadata_is_realtime_editable()
    {
        await using var db = CreateDatabase();
        var (type, subtype) = FinanceClassification();
        db.AddRange(type, subtype);
        await db.SaveChangesAsync();
        var service = CreateService(db);

        var result = await service.ApplyAsync(
            CreatePrincipal(),
            new RealtimeMutation(
                PermissionResources.FinanceAccount,
                subtype.Id,
                "subtype.name",
                JsonSerializer.SerializeToElement("Cash and Bank"),
                subtype.Version,
                Guid.NewGuid().ToString("N")));

        Assert.True(result.Succeeded, result.Error);
        Assert.Equal("Cash and Bank", subtype.Name);
        Assert.Equal(2, subtype.Version);
    }

    [Fact]
    public async Task Company_patch_updates_value_and_increments_version()
    {
        await using var db = CreateDatabase();
        var company = CreateCompany();
        db.Companies.Add(company);
        await db.SaveChangesAsync();
        var service = CreateService(db);

        var result = await service.ApplyAsync(
            CreatePrincipal(),
            new RealtimeMutation(
                PermissionResources.Company,
                company.Id,
                "displayName",
                JsonSerializer.SerializeToElement("Company Baru"),
                1,
                Guid.NewGuid().ToString("N")));

        Assert.True(result.Succeeded);
        Assert.False(result.IsConflict);
        Assert.Equal(2, result.Version);
        Assert.Equal("Company Baru", company.DisplayName);
        Assert.Single(db.AuditLogs);
    }

    [Fact]
    public async Task Company_patch_rejects_stale_version_without_overwriting_value()
    {
        await using var db = CreateDatabase();
        var company = CreateCompany();
        company.Version = 2;
        db.Companies.Add(company);
        await db.SaveChangesAsync();
        var service = CreateService(db);

        var result = await service.ApplyAsync(
            CreatePrincipal(),
            new RealtimeMutation(
                PermissionResources.Company,
                company.Id,
                "displayName",
                JsonSerializer.SerializeToElement("Nilai Stale"),
                1,
                Guid.NewGuid().ToString("N")));

        Assert.False(result.Succeeded);
        Assert.True(result.IsConflict);
        Assert.Equal(2, result.Version);
        Assert.Equal("Company Awal", company.DisplayName);
        Assert.Empty(db.AuditLogs);
    }

    [Fact]
    public async Task Company_patch_rejects_field_that_is_hidden_or_read_only()
    {
        await using var db = CreateDatabase();
        var company = CreateCompany();
        db.Companies.Add(company);
        await db.SaveChangesAsync();
        var service = CreateService(
            db,
            new DenyAllFieldAccessService());

        var result = await service.ApplyAsync(
            CreatePrincipal(),
            new RealtimeMutation(
                PermissionResources.Company,
                company.Id,
                "displayName",
                JsonSerializer.SerializeToElement("Unauthorized Change"),
                1,
                Guid.NewGuid().ToString("N")));

        Assert.False(result.Succeeded);
        Assert.False(result.IsConflict);
        Assert.Equal("Company Awal", company.DisplayName);
        Assert.Equal(1, company.Version);
    }

    [Fact]
    public async Task Company_base_currency_patch_accepts_active_iso_or_custom_currency()
    {
        await using var db = CreateDatabase();
        var activeCurrency = CreateCurrency("IDR", true, true);
        var inactiveCurrency = CreateCurrency("USD", true, false);
        var customCurrency = CreateCurrency("PTS", false, true);
        var company = CreateCompany();
        company.BaseCurrencyId = activeCurrency.Id;
        db.AddRange(
            activeCurrency,
            inactiveCurrency,
            customCurrency,
            company);
        await db.SaveChangesAsync();
        var service = CreateService(db);

        var acceptedResult = await service.ApplyAsync(
            CreatePrincipal(),
            new RealtimeMutation(
                PermissionResources.Company,
                company.Id,
                "baseCurrencyId",
                JsonSerializer.SerializeToElement(customCurrency.Id),
                1,
                Guid.NewGuid().ToString("N")));
        var inactiveResult = await service.ApplyAsync(
            CreatePrincipal(),
            new RealtimeMutation(
                PermissionResources.Company,
                company.Id,
                "baseCurrencyId",
                JsonSerializer.SerializeToElement(inactiveCurrency.Id),
                2,
                Guid.NewGuid().ToString("N")));
        Assert.True(acceptedResult.Succeeded);
        Assert.False(inactiveResult.Succeeded);
        Assert.Equal(customCurrency.Id, company.BaseCurrencyId);
        Assert.Equal(2, company.Version);
        Assert.Single(db.AuditLogs);
    }

    [Fact]
    public async Task Currency_iso_catalog_patch_updates_financial_metadata_atomically()
    {
        await using var db = CreateDatabase();
        var idr = CreateCurrency("IDR", true, true);
        var usd = CreateCurrency("USD", true, true);
        var company = CreateCompany();
        company.BaseCurrencyId = idr.Id;
        db.AddRange(idr, usd, company);
        await db.SaveChangesAsync();
        var service = CreateService(db);

        var result = await service.ApplyAsync(
            CreatePrincipal(),
            new RealtimeMutation(
                PermissionResources.Currency,
                usd.Id,
                "isoCode",
                JsonSerializer.SerializeToElement("JPY"),
                1,
                Guid.NewGuid().ToString("N")));

        Assert.True(result.Succeeded, result.Error);
        Assert.Equal(2, result.Version);
        Assert.Equal("JPY", usd.CurrencyCode);
        Assert.Equal("JPY", usd.IsoCode);
        Assert.Equal("392", usd.IsoNumericCode);
        Assert.Equal(0, usd.MinorUnitDigits);
        Assert.Equal(1m, usd.RoundingIncrement);
        Assert.Single(db.AuditLogs);
    }

    [Fact]
    public async Task Currency_patch_rejects_field_without_edit_access()
    {
        await using var db = CreateDatabase();
        var currency = CreateCurrency("USD", true, true);
        db.Currencies.Add(currency);
        await db.SaveChangesAsync();
        var service = CreateService(
            db,
            new DenyAllFieldAccessService());

        var result = await service.ApplyAsync(
            CreatePrincipal(),
            new RealtimeMutation(
                PermissionResources.Currency,
                currency.Id,
                "name",
                JsonSerializer.SerializeToElement("Unauthorized"),
                1,
                Guid.NewGuid().ToString("N")));

        Assert.False(result.Succeeded);
        Assert.Equal("USD", currency.Name);
        Assert.Equal(1, currency.Version);
        Assert.Empty(db.AuditLogs);
    }

    [Fact]
    public async Task Price_list_header_patch_autosaves_and_enforces_field_access()
    {
        await using var db = CreateDatabase();
        var currency = CreateCurrency("IDR", true, true);
        var priceList = new SalesPriceList
        {
            Code = "SPL0001",
            Name = "Retail",
            CurrencyId = currency.Id,
            CreatedBy = Guid.NewGuid(),
            UpdatedBy = Guid.NewGuid()
        };
        db.AddRange(currency, priceList);
        await db.SaveChangesAsync();
        var service = CreateService(db);

        var accepted = await service.ApplyAsync(
            CreatePrincipal(),
            new RealtimeMutation(
                PermissionResources.SalesPriceList,
                priceList.Id,
                "name",
                JsonSerializer.SerializeToElement("Retail Baru"),
                1,
                Guid.NewGuid().ToString("N")));

        Assert.True(accepted.Succeeded, accepted.Error);
        Assert.Equal(2, accepted.Version);
        Assert.Equal("Retail Baru", priceList.Name);
        Assert.Single(db.AuditLogs);

        var deniedService = CreateService(
            db,
            new DenyAllFieldAccessService());
        var denied = await deniedService.ApplyAsync(
            CreatePrincipal(),
            new RealtimeMutation(
                PermissionResources.SalesPriceList,
                priceList.Id,
                "name",
                JsonSerializer.SerializeToElement("Unauthorized"),
                2,
                Guid.NewGuid().ToString("N")));

        Assert.False(denied.Succeeded);
        Assert.Equal("Retail Baru", priceList.Name);
        Assert.Equal(2, priceList.Version);
    }

    [Fact]
    public async Task Draft_price_list_version_and_item_patch_autosave()
    {
        await using var db = CreateDatabase();
        var header = new SalesPriceList
        {
            Code = "SPL0001",
            Name = "Retail",
            CurrencyId = Guid.NewGuid(),
            CreatedBy = Guid.NewGuid(),
            UpdatedBy = Guid.NewGuid()
        };
        var version = new SalesPriceListVersion
        {
            SalesPriceListId = header.Id,
            VersionNo = 1,
            ValidFrom = new DateOnly(2026, 1, 1),
            ValidTo = DateOnly.MaxValue,
            CreatedBy = Guid.NewGuid()
        };
        var item = new SalesPriceListItem
        {
            SalesPriceListVersionId = version.Id,
            ProductId = Guid.NewGuid(),
            UnitOfMeasureId = Guid.NewGuid(),
            UnitPrice = 100,
            CreatedBy = Guid.NewGuid(),
            UpdatedBy = Guid.NewGuid()
        };
        db.AddRange(header, version, item);
        await db.SaveChangesAsync();
        var service = CreateService(db);

        var dateResult = await service.ApplyAsync(
            CreatePrincipal(),
            new RealtimeMutation(
                PermissionResources.SalesPriceList,
                version.Id,
                "version.validFrom",
                JsonSerializer.SerializeToElement("2026-02-01"),
                1,
                Guid.NewGuid().ToString("N")));
        var priceResult = await service.ApplyAsync(
            CreatePrincipal(),
            new RealtimeMutation(
                PermissionResources.SalesPriceList,
                item.Id,
                "item.unitPrice",
                JsonSerializer.SerializeToElement(125.5m),
                1,
                Guid.NewGuid().ToString("N")));

        Assert.True(dateResult.Succeeded, dateResult.Error);
        Assert.True(priceResult.Succeeded, priceResult.Error);
        Assert.Equal(new DateOnly(2026, 2, 1), version.ValidFrom);
        Assert.Equal(125.5m, item.UnitPrice);
        Assert.Equal(2, version.Version);
        Assert.Equal(2, item.Version);
        Assert.Equal(2, await db.AuditLogs.CountAsync());
    }

    [Fact]
    public async Task Published_price_list_item_rejects_realtime_patch()
    {
        await using var db = CreateDatabase();
        var header = new PurchasePriceList
        {
            Code = "PPL0001",
            Name = "Supplier",
            CurrencyId = Guid.NewGuid(),
            CreatedBy = Guid.NewGuid(),
            UpdatedBy = Guid.NewGuid()
        };
        var version = new PurchasePriceListVersion
        {
            PurchasePriceListId = header.Id,
            VersionNo = 1,
            ValidFrom = new DateOnly(2026, 1, 1),
            ValidTo = DateOnly.MaxValue,
            Status = PriceListVersionStatuses.Draft,
            CreatedBy = Guid.NewGuid()
        };
        db.AddRange(header, version);
        await db.SaveChangesAsync();
        var item = new PurchasePriceListItem
        {
            PurchasePriceListVersionId = version.Id,
            ProductSupplierId = Guid.NewGuid(),
            UnitOfMeasureId = Guid.NewGuid(),
            UnitPrice = 80,
            CreatedBy = Guid.NewGuid(),
            UpdatedBy = Guid.NewGuid()
        };
        // Persist through a Draft state to exercise the same immutable guard
        // used by production publish.
        db.PurchasePriceListItems.Add(item);
        await db.SaveChangesAsync();
        version.Status = PriceListVersionStatuses.Published;
        version.PublishedAt = DateTime.UtcNow;
        version.Version++;
        await db.SaveChangesAsync();
        var service = CreateService(db);

        var result = await service.ApplyAsync(
            CreatePrincipal(),
            new RealtimeMutation(
                PermissionResources.PurchasePriceList,
                item.Id,
                "item.unitPrice",
                JsonSerializer.SerializeToElement(90m),
                1,
                Guid.NewGuid().ToString("N")));

        Assert.False(result.Succeeded);
        Assert.Contains("immutable", result.Error);
        Assert.Equal(80m, item.UnitPrice);
        Assert.Equal(1, item.Version);
    }

    [Fact]
    public async Task Bank_patch_updates_metadata_and_checks_composite_code()
    {
        await using var db = CreateDatabase();
        var bank = new Bank
        {
            Code = "BNK0001",
            BankCode = "001",
            Name = "Bank Awal",
            BankType = BankTypes.Commercial,
            CountryCode = "ID"
        };
        db.Banks.AddRange(
            bank,
            new Bank
            {
                Code = "BNK0002",
                BankCode = "002",
                Name = "Bank Kedua",
                BankType = BankTypes.Commercial,
                CountryCode = "ID"
            });
        await db.SaveChangesAsync();
        var service = CreateService(db);

        var renamed = await service.ApplyAsync(
            CreatePrincipal(),
            new RealtimeMutation(
                PermissionResources.Bank,
                bank.Id,
                "name",
                JsonSerializer.SerializeToElement("Bank Baru"),
                bank.Version,
                Guid.NewGuid().ToString("N")));
        var duplicateCode = await service.ApplyAsync(
            CreatePrincipal(),
            new RealtimeMutation(
                PermissionResources.Bank,
                bank.Id,
                "bankCode",
                JsonSerializer.SerializeToElement("002"),
                bank.Version,
                Guid.NewGuid().ToString("N")));

        Assert.True(renamed.Succeeded, renamed.Error);
        Assert.Equal("Bank Baru", bank.Name);
        Assert.Equal(2, bank.Version);
        Assert.False(duplicateCode.Succeeded);
        Assert.Contains("sudah digunakan", duplicateCode.Error);
        Assert.Equal("001", bank.BankCode);
    }

    [Fact]
    public async Task Partner_bank_account_patch_is_realtime_and_primary_blocks_deactivation()
    {
        await using var db = CreateDatabase();
        var actorId = Guid.NewGuid();
        var partner = new BusinessPartner
        {
            Code = "BP0001",
            Name = "Partner",
            PartnerType = "Both"
        };
        var currency = CreateCurrency("IDR", true, true);
        var bank = new Bank
        {
            Code = "BNK0001",
            BankCode = "001",
            Name = "Bank",
            BankType = BankTypes.Commercial,
            CountryCode = "ID"
        };
        var account = new PartnerBankAccount
        {
            BusinessPartnerId = partner.Id,
            Code = "PBA00001",
            BankId = bank.Id,
            AccountNumberEncrypted = [1, 2, 3],
            EncryptionKeyReference = "test:v1",
            AccountNumberHash = new string('A', 64),
            AccountNumberLast4 = "0001",
            AccountHolderName = "Holder Awal",
            CurrencyId = currency.Id,
            Purpose = BankAccountPurposes.Both,
            CreatedBy = actorId,
            UpdatedBy = actorId
        };
        db.AddRange(partner, currency, bank, account);
        await db.SaveChangesAsync();
        db.PartnerBankAccountPrimaries.Add(
            new PartnerBankAccountPrimary
            {
                BusinessPartnerId = partner.Id,
                CurrencyId = currency.Id,
                Direction = BankAccountDirections.Payment,
                PartnerBankAccountId = account.Id,
                CreatedBy = actorId,
                UpdatedBy = actorId
            });
        await db.SaveChangesAsync();
        var service = CreateService(db);

        var renamed = await service.ApplyAsync(
            CreatePrincipal(),
            new RealtimeMutation(
                PermissionResources.PartnerBankAccount,
                account.Id,
                "accountHolderName",
                JsonSerializer.SerializeToElement("Holder Baru"),
                account.Version,
                Guid.NewGuid().ToString("N")));
        var deactivated = await service.ApplyAsync(
            CreatePrincipal(),
            new RealtimeMutation(
                PermissionResources.PartnerBankAccount,
                account.Id,
                "isActive",
                JsonSerializer.SerializeToElement(false),
                account.Version,
                Guid.NewGuid().ToString("N")));

        Assert.True(renamed.Succeeded, renamed.Error);
        Assert.Equal("Holder Baru", account.AccountHolderName);
        Assert.False(deactivated.Succeeded);
        Assert.Contains("primary mapping", deactivated.Error);
        Assert.True(account.IsActive);
        Assert.Contains(
            await db.AuditLogs.ToListAsync(),
            x => x.Resource ==
                 PermissionResources.PartnerBankAccount &&
                 x.IsSensitive);
    }

    [Fact]
    public async Task Payment_term_header_and_line_autosave_enforce_complete_schedule()
    {
        await using var db = CreateDatabase();
        var actorId = Guid.NewGuid();
        var term = new PaymentTerm
        {
            Code = "PTM0001",
            Name = "Term Test",
            AppliesTo = PaymentTermAppliesTo.Both,
            BusinessDayAdjustment =
                PaymentTermBusinessDayAdjustments.NextBusinessDay,
            IsActive = false,
            CreatedBy = actorId,
            UpdatedBy = actorId
        };
        var line = new PaymentTermLine
        {
            PaymentTermId = term.Id,
            SequenceNo = 1,
            Percentage = 60m,
            DueBasis = PaymentTermDueBases.InvoiceDate,
            DueDays = 30,
            CreatedBy = actorId,
            UpdatedBy = actorId
        };
        db.AddRange(term, line);
        await db.SaveChangesAsync();
        var service = CreateService(db);
        var principal = CreatePrincipal();

        var incomplete = await service.ApplyAsync(
            principal,
            new RealtimeMutation(
                PermissionResources.PaymentTerm,
                term.Id,
                "isActive",
                JsonSerializer.SerializeToElement(true),
                term.Version,
                Guid.NewGuid().ToString("N")));
        var completed = await service.ApplyAsync(
            principal,
            new RealtimeMutation(
                PermissionResources.PaymentTerm,
                line.Id,
                "line.percentage",
                JsonSerializer.SerializeToElement(100m),
                line.Version,
                Guid.NewGuid().ToString("N")));
        var activated = await service.ApplyAsync(
            principal,
            new RealtimeMutation(
                PermissionResources.PaymentTerm,
                term.Id,
                "isActive",
                JsonSerializer.SerializeToElement(true),
                term.Version,
                Guid.NewGuid().ToString("N")));

        Assert.False(incomplete.Succeeded);
        Assert.Contains("tepat 100%", incomplete.Error);
        Assert.True(completed.Succeeded, completed.Error);
        Assert.Equal(100m, line.Percentage);
        Assert.True(activated.Succeeded, activated.Error);
        Assert.True(term.IsActive);
        Assert.Contains(
            await db.AuditLogs.ToListAsync(),
            x => x.Resource == PermissionResources.PaymentTerm &&
                 x.Action == "AUTOSAVE_LINE");
    }

    [Fact]
    public async Task Tax_code_header_autosave_updates_metadata()
    {
        await using var db = CreateDatabase();
        var actorId = Guid.NewGuid();
        var code = new TaxCode
        {
            Code = "TAX0001",
            Name = "PPN",
            TaxType = TaxTypes.Ppn,
            AppliesTo = TaxAppliesTo.Purchase,
            CalculationMethod = TaxCalculationMethods.Percentage,
            RoundingLevel = TaxRoundingLevels.Line,
            CreatedBy = actorId,
            UpdatedBy = actorId
        };
        db.Add(code);
        await db.SaveChangesAsync();

        var result = await CreateService(db).ApplyAsync(
            CreatePrincipal(),
            new RealtimeMutation(
                PermissionResources.TaxCode,
                code.Id,
                "name",
                JsonSerializer.SerializeToElement("PPN Keluaran"),
                code.Version,
                Guid.NewGuid().ToString("N")));

        Assert.True(result.Succeeded, result.Error);
        Assert.Equal("PPN Keluaran", code.Name);
        Assert.Equal(2, code.Version);
        Assert.Contains(db.AuditLogs,
            x => x.Resource == PermissionResources.TaxCode);
    }

    [Fact]
    public async Task Tax_rate_autosave_only_accepts_draft()
    {
        await using var db = CreateDatabase();
        var actorId = Guid.NewGuid();
        var code = new TaxCode
        {
            Code = "TAX0001",
            Name = "PPN",
            TaxType = TaxTypes.Ppn,
            AppliesTo = TaxAppliesTo.Purchase,
            CalculationMethod = TaxCalculationMethods.Percentage,
            RoundingLevel = TaxRoundingLevels.Line,
            CreatedBy = actorId,
            UpdatedBy = actorId
        };
        var rate = new TaxRateVersion
        {
            TaxCodeId = code.Id,
            VersionNo = 1,
            RatePercentage = 11m,
            ValidFrom = new DateOnly(2025, 1, 1),
            CreatedBy = actorId,
            UpdatedBy = actorId
        };
        db.AddRange(code, rate);
        await db.SaveChangesAsync();
        var service = CreateService(db);

        var accepted = await service.ApplyAsync(
            CreatePrincipal(),
            new RealtimeMutation(
                PermissionResources.TaxCode,
                rate.Id,
                "ratePercentage",
                JsonSerializer.SerializeToElement(12m),
                rate.Version,
                Guid.NewGuid().ToString("N")));
        Assert.True(accepted.Succeeded, accepted.Error);
        Assert.Equal(12m, rate.RatePercentage);

        rate.Status = TaxRateStatuses.PendingApproval;
        rate.SubmittedAt = DateTime.UtcNow;
        rate.SubmittedBy = actorId;
        rate.Version++;
        await db.SaveChangesAsync();
        var rejected = await service.ApplyAsync(
            CreatePrincipal(),
            new RealtimeMutation(
                PermissionResources.TaxCode,
                rate.Id,
                "ratePercentage",
                JsonSerializer.SerializeToElement(13m),
                rate.Version,
                Guid.NewGuid().ToString("N")));
        Assert.False(rejected.Succeeded);
        Assert.Contains("Draft", rejected.Error!);
        Assert.Equal(12m, rate.RatePercentage);
    }

    [Fact]
    public async Task Fiscal_year_patch_updates_metadata()
    {
        await using var db = CreateDatabase();
        var year = new FiscalYear
        {
            Code = "FY0001",
            Name = "Fiscal Year 2026",
            CalendarType = FiscalCalendarTypes.Monthly,
            StartDate = new DateOnly(2026, 1, 1),
            EndDate = new DateOnly(2026, 12, 31)
        };
        db.FiscalYears.Add(year);
        await db.SaveChangesAsync();

        var result = await CreateService(db).ApplyAsync(
            CreatePrincipal(),
            new RealtimeMutation(
                PermissionResources.FiscalPeriod,
                year.Id,
                "name",
                JsonSerializer.SerializeToElement("Fiscal Year 2026 Updated"),
                year.Version,
                Guid.NewGuid().ToString("N")));

        Assert.True(result.Succeeded, result.Error);
        await db.Entry(year).ReloadAsync();
        Assert.Equal("Fiscal Year 2026 Updated", year.Name);
        Assert.Equal(2, year.Version);
    }

    [Fact]
    public async Task Fiscal_period_patch_is_allowed_only_for_draft_year()
    {
        await using var db = CreateDatabase();
        var year = new FiscalYear
        {
            Code = "FY0001",
            Name = "Fiscal Year 2026",
            CalendarType = FiscalCalendarTypes.Monthly,
            StartDate = new DateOnly(2026, 1, 1),
            EndDate = new DateOnly(2026, 12, 31)
        };
        var period = new FiscalPeriod
        {
            FiscalYearId = year.Id,
            PeriodNo = 1,
            Name = "Period 01",
            StartDate = new DateOnly(2026, 1, 1),
            EndDate = new DateOnly(2026, 1, 31)
        };
        db.AddRange(year, period);
        await db.SaveChangesAsync();

        var accepted = await CreateService(db).ApplyAsync(
            CreatePrincipal(),
            new RealtimeMutation(
                PermissionResources.FiscalPeriod,
                period.Id,
                "period.name",
                JsonSerializer.SerializeToElement("January"),
                period.Version,
                Guid.NewGuid().ToString("N")));

        Assert.True(accepted.Succeeded, accepted.Error);
        await db.Entry(period).ReloadAsync();
        Assert.Equal("January", period.Name);

        year.Status = FiscalYearStatuses.Open;
        year.Version++;
        await db.SaveChangesAsync();
        var rejected = await CreateService(db).ApplyAsync(
            CreatePrincipal(),
            new RealtimeMutation(
                PermissionResources.FiscalPeriod,
                period.Id,
                "period.name",
                JsonSerializer.SerializeToElement("Locked January"),
                period.Version,
                Guid.NewGuid().ToString("N")));

        Assert.False(rejected.Succeeded);
        Assert.Contains("Draft", rejected.Error!);
    }

    [Fact]
    public async Task Business_partner_group_patch_updates_name_and_rejects_wrong_payment_term()
    {
        await using var db = CreateDatabase();
        var currency = CreateCurrency("IDR", true, true);
        var salesPriceList = new SalesPriceList
        {
            Code = "SPL0001",
            Name = "Sales Retail",
            CurrencyId = currency.Id,
            IsActive = true
        };
        var salesTerm = new PaymentTerm
        {
            Code = "PTM0001",
            Name = "Sales Net 30",
            AppliesTo = PaymentTermAppliesTo.Sales,
            BusinessDayAdjustment =
                PaymentTermBusinessDayAdjustments.NextBusinessDay,
            IsActive = true
        };
        var purchaseTerm = new PaymentTerm
        {
            Code = "PTM0002",
            Name = "Purchase Net 30",
            AppliesTo = PaymentTermAppliesTo.Purchase,
            BusinessDayAdjustment =
                PaymentTermBusinessDayAdjustments.NextBusinessDay,
            IsActive = true
        };
        var group = new BusinessPartnerGroup
        {
            Code = "CG0001",
            Name = "Customer Retail",
            GroupKind = BusinessPartnerGroupKinds.Customer,
            SalesPriceListId = salesPriceList.Id,
            PaymentTermId = salesTerm.Id,
            IsActive = true
        };
        var salesLine = new PaymentTermLine
        {
            PaymentTermId = salesTerm.Id,
            SequenceNo = 1,
            Percentage = 100m,
            DueBasis = PaymentTermDueBases.InvoiceDate,
            DueDays = 30
        };
        var purchaseLine = new PaymentTermLine
        {
            PaymentTermId = purchaseTerm.Id,
            SequenceNo = 1,
            Percentage = 100m,
            DueBasis = PaymentTermDueBases.InvoiceDate,
            DueDays = 30
        };
        db.AddRange(
            currency,
            salesPriceList,
            salesTerm,
            purchaseTerm,
            salesLine,
            purchaseLine,
            group);
        await db.SaveChangesAsync();
        var service = CreateService(db);

        var accepted = await service.ApplyAsync(
            CreatePrincipal(),
            new RealtimeMutation(
                PermissionResources.BusinessPartnerGroup,
                group.Id,
                "name",
                JsonSerializer.SerializeToElement("Retail Customer"),
                group.Version,
                Guid.NewGuid().ToString("N")));
        Assert.True(accepted.Succeeded, accepted.Error);
        await db.Entry(group).ReloadAsync();
        Assert.Equal("Retail Customer", group.Name);
        Assert.Equal(2, group.Version);

        var rejected = await service.ApplyAsync(
            CreatePrincipal(),
            new RealtimeMutation(
                PermissionResources.BusinessPartnerGroup,
                group.Id,
                "paymentTermId",
                JsonSerializer.SerializeToElement(
                    purchaseTerm.Id.ToString()),
                group.Version,
                Guid.NewGuid().ToString("N")));

        Assert.False(rejected.Succeeded);
        Assert.Contains("Payment Term", rejected.Error!);
        await db.Entry(group).ReloadAsync();
        Assert.Equal(salesTerm.Id, group.PaymentTermId);
    }

    [Fact]
    public async Task Holiday_calendar_patch_updates_date_and_rejects_wrong_branch()
    {
        await using var db = CreateDatabase();
        var company = new Company
        {
            Code = "CMP0001",
            DisplayName = "Demo Company",
            LegalName = "Demo Company Legal",
            BaseCurrencyId = Guid.NewGuid()
        };
        var branch = new Branch
        {
            CompanyId = company.Id,
            Code = "BR0001",
            Name = "Jakarta",
            Address = "Jakarta"
        };
        var otherCompany = new Company
        {
            Code = "CMP0002",
            DisplayName = "Other Company",
            LegalName = "Other Company Legal",
            BaseCurrencyId = Guid.NewGuid()
        };
        var wrongBranch = new Branch
        {
            CompanyId = otherCompany.Id,
            Code = "BR0002",
            Name = "Other Branch",
            Address = "Other"
        };
        var holiday = new HolidayCalendarEvent
        {
            Code = "HLD0001",
            Name = "Tahun Baru",
            CompanyId = company.Id,
            HolidayDate = new DateOnly(2026, 1, 1),
            HolidayType = HolidayCalendarEventTypes.PublicHoliday,
            IsActive = true
        };
        db.AddRange(company, branch, otherCompany, wrongBranch, holiday);
        await db.SaveChangesAsync();
        var service = CreateService(db);

        var accepted = await service.ApplyAsync(
            CreatePrincipal(),
            new RealtimeMutation(
                PermissionResources.HolidayCalendar,
                holiday.Id,
                "holidayDate",
                JsonSerializer.SerializeToElement("2026-01-02"),
                holiday.Version,
                Guid.NewGuid().ToString("N")));
        Assert.True(accepted.Succeeded, accepted.Error);
        await db.Entry(holiday).ReloadAsync();
        Assert.Equal(new DateOnly(2026, 1, 2), holiday.HolidayDate);

        var rejected = await service.ApplyAsync(
            CreatePrincipal(),
            new RealtimeMutation(
                PermissionResources.HolidayCalendar,
                holiday.Id,
                "branchId",
                JsonSerializer.SerializeToElement(wrongBranch.Id.ToString()),
                holiday.Version,
                Guid.NewGuid().ToString("N")));

        Assert.False(rejected.Succeeded);
        Assert.Contains("Company yang sama", rejected.Error!);
        await db.Entry(holiday).ReloadAsync();
        Assert.Null(holiday.BranchId);
    }

    [Fact]
    public async Task Payment_draft_header_patch_autosaves_and_rejects_amount_below_applied()
    {
        await using var db = CreateDatabase();
        var company = new Company { Code = "CO-TEST", LegalName = "Test Company", DisplayName = "Test Company" };
        db.Add(company);
        var branch = new Branch
        {
            CompanyId = company.Id,
            Code = "BR0001",
            Name = "Jakarta",
            Address = "Jakarta"
        };
        var partner = new BusinessPartner
        {
            Code = "BP0001",
            Name = "Customer Demo",
            PartnerType = "Customer"
        };
        var currency = CreateCurrency("IDR", true, true);
        var method = new PaymentMethod
        {
            Code = "PM0001",
            Name = "Cash",
            MethodType = PaymentMethodTypes.Cash,
            SupportsInbound = true,
            SupportsOutbound = true
        };
        var payment = new Payment
        {
            Number = "PAY00001",
            Direction = PaymentDirections.Inbound,
            BranchId = branch.Id,
            BusinessPartnerId = partner.Id,
            CurrencyId = currency.Id,
            PaymentMethodId = method.Id,
            TransactionDate = new DateOnly(2026, 8, 1),
            ValueDate = new DateOnly(2026, 8, 1),
            Amount = 100m,
            AppliedAmount = 25m,
            ExchangeRateSnapshot = 1m
        };
        db.AddRange(branch, partner, currency, method, payment);
        await db.SaveChangesAsync();
        var service = CreateService(db);
        var principal = CreatePrincipal();

        var rejected = await service.ApplyAsync(
            principal,
            new RealtimeMutation(
                PermissionResources.Payment,
                payment.Id,
                "amount",
                JsonSerializer.SerializeToElement(10m),
                payment.Version,
                Guid.NewGuid().ToString("N")));
        Assert.False(rejected.Succeeded);
        Assert.Contains("applied amount", rejected.Error);
        Assert.Equal(100m, payment.Amount);
        Assert.Equal(1, payment.Version);

        var accepted = await service.ApplyAsync(
            principal,
            new RealtimeMutation(
                PermissionResources.Payment,
                payment.Id,
                "referenceNumber",
                JsonSerializer.SerializeToElement("REF-NEW"),
                payment.Version,
                Guid.NewGuid().ToString("N")));

        Assert.True(accepted.Succeeded, accepted.Error);
        Assert.Equal("REF-NEW", payment.ReferenceNumber);
        Assert.Equal(2, payment.Version);
        Assert.Contains(
            db.AuditLogs,
            x => x.Resource == PermissionResources.Payment &&
                 x.Action == "AUTOSAVE_DRAFT");
    }

    [Fact]
    public async Task Payment_realtime_patch_rejects_non_draft_and_stale_version()
    {
        await using var db = CreateDatabase();
        var company = new Company { Code = "CO-TEST", LegalName = "Test Company", DisplayName = "Test Company" };
        db.Add(company);
        var branch = new Branch
        {
            CompanyId = company.Id,
            Code = "BR0001",
            Name = "Jakarta",
            Address = "Jakarta"
        };
        var partner = new BusinessPartner
        {
            Code = "BP0001",
            Name = "Customer Demo",
            PartnerType = "Customer"
        };
        var currency = CreateCurrency("IDR", true, true);
        var method = new PaymentMethod
        {
            Code = "PM0001",
            Name = "Transfer",
            MethodType = PaymentMethodTypes.BankTransfer,
            SupportsInbound = true,
            SupportsOutbound = true
        };
        var pending = new Payment
        {
            Number = "PAY00001",
            Direction = PaymentDirections.Inbound,
            BranchId = branch.Id,
            BusinessPartnerId = partner.Id,
            CurrencyId = currency.Id,
            PaymentMethodId = method.Id,
            TransactionDate = new DateOnly(2026, 8, 1),
            ValueDate = new DateOnly(2026, 8, 1),
            Amount = 100m,
            ExchangeRateSnapshot = 1m,
            Status = PaymentStatuses.PendingApproval,
            Note = "Pending note"
        };
        var draft = new Payment
        {
            Number = "PAY00002",
            Direction = PaymentDirections.Inbound,
            BranchId = branch.Id,
            BusinessPartnerId = partner.Id,
            CurrencyId = currency.Id,
            PaymentMethodId = method.Id,
            TransactionDate = new DateOnly(2026, 8, 1),
            ValueDate = new DateOnly(2026, 8, 1),
            Amount = 100m,
            ExchangeRateSnapshot = 1m,
            Note = "Draft note",
            Version = 3
        };
        db.AddRange(branch, partner, currency, method, pending, draft);
        await db.SaveChangesAsync();
        var service = CreateService(db);
        var principal = CreatePrincipal();

        var locked = await service.ApplyAsync(
            principal,
            new RealtimeMutation(
                PermissionResources.Payment,
                pending.Id,
                "note",
                JsonSerializer.SerializeToElement("Should fail"),
                pending.Version,
                Guid.NewGuid().ToString("N")));
        var stale = await service.ApplyAsync(
            principal,
            new RealtimeMutation(
                PermissionResources.Payment,
                draft.Id,
                "note",
                JsonSerializer.SerializeToElement("Should conflict"),
                2,
                Guid.NewGuid().ToString("N")));

        Assert.False(locked.Succeeded);
        Assert.Contains("Draft Payment", locked.Error);
        Assert.Equal("Pending note", pending.Note);
        Assert.False(stale.Succeeded);
        Assert.True(stale.IsConflict);
        Assert.Equal("Draft note", draft.Note);
        Assert.Empty(db.AuditLogs);
    }

    [Fact]
    public async Task Purchasing_purchase_request_draft_patch_autosaves_and_validates_dates()
    {
        await using var db = CreateDatabase();
        var requester = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = "requester.demo",
            Email = "requester.demo@example.com",
            EmailCanonical = "requester.demo@example.com",
            FullName = "Requester Demo",
            Status = UserStatuses.Active
        };
        var company = new Company { Code = "CO-TEST", LegalName = "Test Company", DisplayName = "Test Company" };
        db.Add(company);
        var branch = new Branch
        {
            CompanyId = company.Id,
            Code = "BR0001",
            Name = "Jakarta",
            Address = "Jakarta"
        };
        var department = new Department
        {
            CompanyId = branch.CompanyId,
            BranchId = branch.Id,
            Code = "DEP0001",
            Name = "Purchasing"
        };
        var warehouse = new Warehouse
        {
            BranchId = branch.Id,
            Code = "WH0001",
            Name = "Main Warehouse",
            Address = "Jakarta"
        };
        var currency = CreateCurrency("IDR", true, true);
        var request = new PurchaseRequest
        {
            Number = "PR00001",
            BranchId = branch.Id,
            DepartmentId = department.Id,
            WarehouseId = warehouse.Id,
            CurrencyId = currency.Id,
            RequesterUserId = requester.Id,
            RequestDate = new DateOnly(2026, 8, 1),
            RequiredDate = new DateOnly(2026, 8, 5),
            SourceType = "Manual",
            Note = "Draft note"
        };
        db.AddRange(requester, branch, department, warehouse, currency, request);
        await db.SaveChangesAsync();
        var service = CreateService(db);
        var principal = CreatePrincipal();

        var rejected = await service.ApplyAsync(
            principal,
            new RealtimeMutation(
                PermissionResources.Purchasing,
                request.Id,
                "requiredDate",
                JsonSerializer.SerializeToElement("2026-07-31"),
                request.Version,
                Guid.NewGuid().ToString("N")));
        Assert.False(rejected.Succeeded);
        Assert.Contains("Required Date", rejected.Error);
        Assert.Equal(new DateOnly(2026, 8, 5), request.RequiredDate);
        Assert.Equal(1, request.Version);

        var accepted = await service.ApplyAsync(
            principal,
            new RealtimeMutation(
                PermissionResources.Purchasing,
                request.Id,
                "sourceReference",
                JsonSerializer.SerializeToElement("MRP-RUN-001"),
                request.Version,
                Guid.NewGuid().ToString("N")));

        Assert.True(accepted.Succeeded, accepted.Error);
        Assert.Equal("MRP-RUN-001", request.SourceReference);
        Assert.Equal(2, request.Version);
        Assert.Contains(
            db.AuditLogs,
            x => x.Resource == PermissionResources.Purchasing &&
                 x.Action == "AUTOSAVE_DRAFT");
    }

    [Fact]
    public async Task Purchasing_purchase_request_line_patch_autosaves_and_recalculates_header_total()
    {
        await using var db = CreateDatabase();
        var requester = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = "requester.line",
            Email = "requester.line@example.com",
            EmailCanonical = "requester.line@example.com",
            FullName = "Requester Line",
            Status = UserStatuses.Active
        };
        var company = new Company { Code = "CO-TEST", LegalName = "Test Company", DisplayName = "Test Company" };
        db.Add(company);
        var branch = new Branch
        {
            CompanyId = company.Id,
            Code = "BR0001",
            Name = "Jakarta",
            Address = "Jakarta"
        };
        var department = new Department
        {
            CompanyId = branch.CompanyId,
            BranchId = branch.Id,
            Code = "DEP0001",
            Name = "Purchasing"
        };
        var warehouse = new Warehouse
        {
            BranchId = branch.Id,
            Code = "WH0001",
            Name = "Main Warehouse",
            Address = "Jakarta"
        };
        var currency = CreateCurrency("IDR", true, true);
        var product = new Product
        {
            Code = "PRD0001",
            Name = "Inventory Product",
            DefaultUom = "PCS",
            IsPurchasable = true,
            IsInventoryItem = true
        };
        var supplier = new BusinessPartner
        {
            Code = "SUP0001",
            Name = "Supplier Demo",
            PartnerType = "Supplier"
        };
        var request = new PurchaseRequest
        {
            Number = "PR00001",
            BranchId = branch.Id,
            DepartmentId = department.Id,
            WarehouseId = warehouse.Id,
            CurrencyId = currency.Id,
            RequesterUserId = requester.Id,
            RequestDate = new DateOnly(2026, 8, 1),
            RequiredDate = new DateOnly(2026, 8, 5),
            EstimatedTotal = 20m
        };
        var line = new PurchaseRequestLine
        {
            PurchaseRequestId = request.Id,
            LineNumber = 1,
            ProductId = product.Id,
            NeedType = PurchaseNeedTypes.Stock,
            Uom = "PCS",
            RequestedQuantity = 2m,
            RequiredDate = new DateOnly(2026, 8, 5),
            SuggestedSupplierId = supplier.Id,
            EstimatedUnitPrice = 10m,
            Note = "Initial"
        };
        db.AddRange(
            requester,
            branch,
            department,
            warehouse,
            currency,
            product,
            supplier,
            request,
            line);
        await db.SaveChangesAsync();
        var service = CreateService(db);
        var principal = CreatePrincipal();

        var rejected = await service.ApplyAsync(
            principal,
            new RealtimeMutation(
                PermissionResources.Purchasing,
                request.Id,
                $"line.{line.Id}.requiredDate",
                JsonSerializer.SerializeToElement("2026-07-31"),
                request.Version,
                Guid.NewGuid().ToString("N")));
        Assert.False(rejected.Succeeded);
        Assert.Contains("Required date line", rejected.Error);
        Assert.Equal(new DateOnly(2026, 8, 5), line.RequiredDate);
        Assert.Equal(20m, request.EstimatedTotal);
        Assert.Equal(1, request.Version);
        Assert.Equal(1, line.Version);

        var accepted = await service.ApplyAsync(
            principal,
            new RealtimeMutation(
                PermissionResources.Purchasing,
                request.Id,
                $"line.{line.Id}.requestedQuantity",
                JsonSerializer.SerializeToElement(3m),
                request.Version,
                Guid.NewGuid().ToString("N")));

        Assert.True(accepted.Succeeded, accepted.Error);
        Assert.Equal(3m, line.RequestedQuantity);
        Assert.Equal(30m, request.EstimatedTotal);
        Assert.Equal(2, request.Version);
        Assert.Equal(2, line.Version);
        Assert.Contains(
            db.AuditLogs,
            x => x.Resource == PermissionResources.Purchasing &&
                 x.Action == "AUTOSAVE_LINE");
    }

    [Fact]
    public async Task Purchasing_purchase_order_draft_patch_updates_total_and_rejects_non_draft()
    {
        await using var db = CreateDatabase();
        var company = new Company { Code = "CO-TEST", LegalName = "Test Company", DisplayName = "Test Company" };
        db.Add(company);
        var branch = new Branch
        {
            CompanyId = company.Id,
            Code = "BR0001",
            Name = "Jakarta",
            Address = "Jakarta"
        };
        var department = new Department
        {
            CompanyId = branch.CompanyId,
            BranchId = branch.Id,
            Code = "DEP0001",
            Name = "Purchasing"
        };
        var warehouse = new Warehouse
        {
            BranchId = branch.Id,
            Code = "WH0001",
            Name = "Main Warehouse",
            Address = "Jakarta"
        };
        var supplier = new BusinessPartner
        {
            Code = "SUP0001",
            Name = "Supplier Demo",
            PartnerType = "Supplier"
        };
        var currency = CreateCurrency("IDR", true, true);
        var paymentTerm = new PaymentTerm
        {
            Code = "PTM0001",
            Name = "Net 30 Purchase",
            AppliesTo = PaymentTermAppliesTo.Purchase,
            IsActive = true
        };
        var paymentTermLine = new PaymentTermLine
        {
            PaymentTermId = paymentTerm.Id,
            SequenceNo = 1,
            Percentage = 100m,
            DueBasis = PaymentTermDueBases.InvoiceDate,
            DueDays = 30
        };
        var order = new PurchaseOrder
        {
            Number = "PO00001",
            SupplierId = supplier.Id,
            BranchId = branch.Id,
            DepartmentId = department.Id,
            WarehouseId = warehouse.Id,
            CurrencyId = currency.Id,
            PaymentTermId = paymentTerm.Id,
            OrderDate = new DateOnly(2026, 8, 1),
            RequiredDate = new DateOnly(2026, 8, 7),
            ExchangeRateSnapshot = 1m,
            SubtotalAmount = 100m,
            TaxAmount = 11m,
            FreightAmount = 10m,
            TotalAmount = 121m
        };
        db.AddRange(
            branch,
            department,
            warehouse,
            supplier,
            currency,
            paymentTerm,
            paymentTermLine,
            order);
        await db.SaveChangesAsync();
        var service = CreateService(db);
        var principal = CreatePrincipal();

        var accepted = await service.ApplyAsync(
            principal,
            new RealtimeMutation(
                PermissionResources.Purchasing,
                order.Id,
                "freightAmount",
                JsonSerializer.SerializeToElement(25m),
                order.Version,
                Guid.NewGuid().ToString("N")));

        Assert.True(accepted.Succeeded, accepted.Error);
        Assert.Equal(25m, order.FreightAmount);
        Assert.Equal(136m, order.TotalAmount);
        Assert.Equal(2, order.Version);

        order.Status = PurchaseOrderStatuses.PendingApproval;
        order.Version++;
        await db.SaveChangesAsync();
        var rejected = await service.ApplyAsync(
            principal,
            new RealtimeMutation(
                PermissionResources.Purchasing,
                order.Id,
                "note",
                JsonSerializer.SerializeToElement("Should fail"),
                order.Version,
                Guid.NewGuid().ToString("N")));

        Assert.False(rejected.Succeeded);
        Assert.Contains("Draft Purchase Order", rejected.Error);
        Assert.Null(order.Note);
        Assert.Equal(3, order.Version);
    }

    [Fact]
    public async Task Purchasing_purchase_order_line_patch_autosaves_and_adjusts_source_request()
    {
        await using var db = CreateDatabase();
        var requester = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = "requester.po.line",
            Email = "requester.po.line@example.com",
            EmailCanonical = "requester.po.line@example.com",
            FullName = "Requester PO Line",
            Status = UserStatuses.Active
        };
        var company = new Company { Code = "CO-TEST", LegalName = "Test Company", DisplayName = "Test Company" };
        db.Add(company);
        var branch = new Branch
        {
            CompanyId = company.Id,
            Code = "BR0001",
            Name = "Jakarta",
            Address = "Jakarta"
        };
        var department = new Department
        {
            CompanyId = branch.CompanyId,
            BranchId = branch.Id,
            Code = "DEP0001",
            Name = "Purchasing"
        };
        var warehouse = new Warehouse
        {
            BranchId = branch.Id,
            Code = "WH0001",
            Name = "Main Warehouse",
            Address = "Jakarta"
        };
        var currency = CreateCurrency("IDR", true, true);
        var supplier = new BusinessPartner
        {
            Code = "SUP0001",
            Name = "Supplier Demo",
            PartnerType = "Supplier"
        };
        var product = new Product
        {
            Code = "PRD0001",
            Name = "Inventory Product",
            IsPurchasable = true,
            IsInventoryItem = true
        };
        var request = new PurchaseRequest
        {
            Number = "PR00001",
            BranchId = branch.Id,
            DepartmentId = department.Id,
            WarehouseId = warehouse.Id,
            CurrencyId = currency.Id,
            RequesterUserId = requester.Id,
            RequestDate = new DateOnly(2026, 8, 1),
            RequiredDate = new DateOnly(2026, 8, 5),
            Status = PurchaseRequestStatuses.PartiallySourced
        };
        var requestLine = new PurchaseRequestLine
        {
            PurchaseRequestId = request.Id,
            LineNumber = 1,
            ProductId = product.Id,
            NeedType = PurchaseNeedTypes.Stock,
            Uom = "PCS",
            RequestedQuantity = 5m,
            SourcedQuantity = 2m,
            RequiredDate = new DateOnly(2026, 8, 5),
            EstimatedUnitPrice = 10m
        };
        var order = new PurchaseOrder
        {
            Number = "PO00001",
            SupplierId = supplier.Id,
            BranchId = branch.Id,
            DepartmentId = department.Id,
            WarehouseId = warehouse.Id,
            CurrencyId = currency.Id,
            OrderDate = new DateOnly(2026, 8, 1),
            RequiredDate = new DateOnly(2026, 8, 7),
            SubtotalAmount = 20m,
            TaxAmount = 2m,
            TotalAmount = 22m
        };
        var orderLine = new PurchaseOrderLine
        {
            PurchaseOrderId = order.Id,
            LineNumber = 1,
            PurchaseRequestLineId = requestLine.Id,
            ProductId = product.Id,
            NeedType = PurchaseNeedTypes.Stock,
            Uom = "PCS",
            OrderedQuantity = 2m,
            UnitPrice = 10m,
            TaxAmount = 2m,
            LineTotal = 22m
        };
        db.AddRange(
            requester,
            branch,
            department,
            warehouse,
            currency,
            supplier,
            product,
            request,
            requestLine,
            order,
            orderLine);
        await db.SaveChangesAsync();
        var service = CreateService(db);
        var principal = CreatePrincipal();

        var rejected = await service.ApplyAsync(
            principal,
            new RealtimeMutation(
                PermissionResources.Purchasing,
                order.Id,
                $"line.{orderLine.Id}.discountAmount",
                JsonSerializer.SerializeToElement(100m),
                order.Version,
                Guid.NewGuid().ToString("N")));
        Assert.False(rejected.Succeeded);
        Assert.Contains("Diskon line PO", rejected.Error);
        Assert.Equal(2m, orderLine.OrderedQuantity);
        Assert.Equal(2m, requestLine.SourcedQuantity);
        Assert.Equal(1, order.Version);
        Assert.Equal(1, orderLine.Version);

        var accepted = await service.ApplyAsync(
            principal,
            new RealtimeMutation(
                PermissionResources.Purchasing,
                order.Id,
                $"line.{orderLine.Id}.orderedQuantity",
                JsonSerializer.SerializeToElement(3m),
                order.Version,
                Guid.NewGuid().ToString("N")));

        Assert.True(accepted.Succeeded, accepted.Error);
        Assert.Equal(3m, orderLine.OrderedQuantity);
        Assert.Equal(32m, orderLine.LineTotal);
        Assert.Equal(30m, order.SubtotalAmount);
        Assert.Equal(2m, order.TaxAmount);
        Assert.Equal(32m, order.TotalAmount);
        Assert.Equal(3m, requestLine.SourcedQuantity);
        Assert.Equal(2, order.Version);
        Assert.Equal(2, orderLine.Version);
        Assert.Equal(2, requestLine.Version);
        Assert.Contains(
            db.AuditLogs,
            x => x.Resource == PermissionResources.Purchasing &&
                 x.Action == "AUTOSAVE_LINE");
    }

    private static ApplicationDbContext CreateDatabase()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        return new ApplicationDbContext(options);
    }

    private static RealtimeMutationService CreateService(
        ApplicationDbContext db,
        IFieldAccessService? fieldAccessService = null)
    {
        var permissionChecker = new AllowAllPermissionChecker();
        var currencyService = new SOPDB.MasterData.CurrencyService(
            db,
            permissionChecker,
            new MasterCodeService(db),
            new AuditService(db));
        var priceListService = new SOPDB.MasterData.PriceListService(
            db,
            permissionChecker,
            new MasterCodeService(db),
            new AuditService(db));
        return new RealtimeMutationService(
            db,
            permissionChecker,
            fieldAccessService ?? new AllowAllFieldAccessService(),
            currencyService,
            priceListService);
    }

    private static Company CreateCompany() => new()
    {
        Code = "CMP0001",
        LegalName = "PT Company Awal",
        DisplayName = "Company Awal",
        BaseCurrencyId = Guid.NewGuid(),
        Version = 1
    };

    private static Currency CreateCurrency(
        string code,
        bool isIsoCurrency,
        bool isActive) => new()
    {
        Code = $"CUR-{code}",
        CurrencyCode = code,
        IsoCode = isIsoCurrency ? code : null,
        Name = code,
        Symbol = code,
        IsIsoCurrency = isIsoCurrency,
        IsActive = isActive
    };

    private static (
        FinanceAccountType Type,
        FinanceAccountSubtype Subtype) FinanceClassification()
    {
        var type = new FinanceAccountType
        {
            Code = "AST",
            Name = "Assets",
            SystemType = FinanceAccountSystemTypes.Asset,
            NormalBalance = FinanceAccountNormalBalances.Debit
        };
        var subtype = new FinanceAccountSubtype
        {
            Code = "CASH",
            Name = "Cash",
            AccountTypeId = type.Id,
            SystemBehaviorKey = "CASH",
            IsSystem = false
        };
        return (type, subtype);
    }

    private static FinanceAccount FinanceAccount(
        FinanceAccountType type,
        FinanceAccountSubtype subtype,
        string status) => new()
    {
        Code = "ACC00001",
        AccountNumber = "1100",
        Name = "Current Name",
        AccountTypeId = type.Id,
        AccountSubtypeId = subtype.Id,
        NormalBalance = type.NormalBalance,
        Status = status
    };

    private static ClaimsPrincipal CreatePrincipal()
    {
        var userId = Guid.NewGuid().ToString();
        return new ClaimsPrincipal(new ClaimsIdentity(
        [
            new Claim(ClaimTypes.NameIdentifier, userId),
            new Claim(ClaimTypes.Name, "Test User")
        ], "Test"));
    }

    private sealed class AllowAllPermissionChecker : IPermissionChecker
    {
        public Task<bool> HasPermissionAsync(
            ClaimsPrincipal principal,
            string resource,
            string action) => Task.FromResult(true);
    }

    private sealed class AllowAllFieldAccessService : IFieldAccessService
    {
        public Task<FieldAccessPolicy> GetPolicyAsync(
            ClaimsPrincipal principal,
            string resource,
            bool auditUnmasked = false,
            string? contextEntityId = null,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new FieldAccessPolicy(
                new Dictionary<string, FieldAccessRule>()));

        public Task<bool> CanEditAsync(
            ClaimsPrincipal principal,
            string resource,
            string fieldKey,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(true);
    }

    private sealed class DenyAllFieldAccessService : IFieldAccessService
    {
        public Task<FieldAccessPolicy> GetPolicyAsync(
            ClaimsPrincipal principal,
            string resource,
            bool auditUnmasked = false,
            string? contextEntityId = null,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new FieldAccessPolicy(
                new Dictionary<string, FieldAccessRule>()));

        public Task<bool> CanEditAsync(
            ClaimsPrincipal principal,
            string resource,
            string fieldKey,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(false);
    }
}
