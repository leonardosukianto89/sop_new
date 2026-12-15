using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SOPDB.Persistence;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Finance;
using SOPMODEL.Entities.MasterData;

namespace SOPDB.Seeding;

public static class DemoReleaseSeedData
{
    // Add prerequisites to an existing demo. Never clear or rewrite its transactions.
    public static async Task EnsureAsync(ApplicationDbContext db, CancellationToken token = default)
    {
        if (!await db.SystemSettings.AnyAsync(x => x.SettingKey == "setup.mode" && x.Value == "Demo", token)) return;
        await DemoRoleAccessSeedData.EnsureAsync(db, token);
        await DemoWorkspaceSeedData.EnsureAsync(db, token);
        await DemoPresenceSeedData.EnsureAsync(db, token);
        await DemoOrganizationSeedData.EnsureAsync(db, token);
        var admin = await db.Users.SingleAsync(x => x.IsBuiltinAdmin && !x.IsDeleted, token);
        if (!await EnsurePostingPrerequisitesAsync(db, admin, token)) return;
        await DemoWithholdingSeedData.EnsureAsync(db, token);
        await DemoJournalScheduleSeedData.EnsureAsync(db, token);
        var balances = await db.StockBalances.IgnoreQueryFilters().AsNoTracking().Where(x => x.OnHandQuantity > 0).ToListAsync(token);
        foreach (var balance in balances)
        {
            if (await db.InventoryCostLayers.AnyAsync(x => x.ProductId == balance.ProductId && x.WarehouseId == balance.WarehouseId, token)) continue;
            var receipts = await db.StockLedgerEntries.IgnoreQueryFilters().AsNoTracking().Where(x => x.ProductId == balance.ProductId &&
                x.WarehouseId == balance.WarehouseId && x.Quantity > 0 && x.UnitCost > 0).ToListAsync(token);
            if (receipts.Count == 0) continue; // Uncosted opening stock requires explicit reconciliation, never invented prices.
            db.InventoryCostLayers.Add(new InventoryCostLayer
            {
                ProductId = balance.ProductId, WarehouseId = balance.WarehouseId,
                SourceKey = "opening:" + balance.Id.ToString("N"), ReceivedQuantity = balance.OnHandQuantity,
                RemainingQuantity = balance.OnHandQuantity, UnitCost = receipts.Sum(x => x.Quantity * x.UnitCost) / receipts.Sum(x => x.Quantity),
                ReceivedAt = receipts.Min(x => x.PostedAt)
            });
        }
        const string baselineKey = "demo.baseline.20261029";
        if (!await db.SystemSettings.AnyAsync(x => x.SettingKey == baselineKey, token))
        {
            var workingDate = await SOPDB.Services.BusinessDateClock.CompanyTodayAsync(db, token);
            foreach (var year in await db.FiscalYears.Where(x => x.Status == FiscalYearStatuses.Draft && !x.IsDeleted &&
                x.StartDate <= workingDate && x.EndDate >= workingDate &&
                db.FiscalPeriods.Any(p => p.FiscalYearId == x.Id && p.StartDate <= workingDate && p.EndDate >= workingDate && p.Status == FiscalPeriodStatuses.Open)).ToListAsync(token))
            { year.Status = FiscalYearStatuses.Open; year.UpdatedAt = DateTime.UtcNow; year.UpdatedBy = admin.Id; year.Version++; }
            var demoIds = await db.Users.Where(x => x.Email != null && x.Email.StartsWith("demo.user") && x.Email.EndsWith("@example.co.id"))
                .Select(x => x.Id).ToListAsync(token);
            foreach (var policy in await db.UserRoleScopePolicies.Where(x => demoIds.Contains(x.UserId) && x.ScopeMode == "NONE").ToListAsync(token))
            { policy.ScopeMode = "ALL"; policy.Version++; policy.UpdatedAt = DateTime.UtcNow; }
            await EnsureDocumentWorkflowsAsync(db, admin.Id, token);
            db.SystemSettings.Add(new SystemSetting { Module = "Demo", SettingKey = baselineKey, Label = "Demo baseline prepared", Value = "true", IsSystem = true });
        }
        await db.SaveChangesAsync(token);
        await EnsureTaxExampleAsync(db, admin.Id, token);
        await DemoWithholdingSeedData.EnsureApprovalAsync(db, token);
        await DemoJournalApprovalSeedData.EnsureAsync(db, token);
        await DemoBudgetSeedData.EnsureAsync(db, token);
        await DemoFxSeedData.EnsureAsync(db, token);
        await DemoLocationSeedData.EnsureAsync(db, token);
    }

    internal static async Task<bool> EnsurePostingPrerequisitesAsync(ApplicationDbContext db, ApplicationUser admin, CancellationToken token = default)
    {
        var cash = await db.FinanceAccounts.SingleOrDefaultAsync(x => x.SystemAccountKey == "CASH" && !x.IsDeleted, token);
        var payable = await db.FinanceAccounts.SingleOrDefaultAsync(x => x.SystemAccountKey == "AP" && !x.IsDeleted, token);
        if (cash is null || payable is null) return false;
        var revenue = await db.FinanceAccounts.SingleAsync(x => x.SystemAccountKey == "SALES_REVENUE" && !x.IsDeleted, token);
        var roles = new[]
        {
            ("AR", "1200", "Accounts Receivable", cash, true), ("INVENTORY", "1300", "Inventory", cash, false),
            ("INPUT_TAX", "1400", "Input Tax", cash, false), ("ADVANCE_PAID", "1500", "Supplier Advances", cash, false),
            ("IN_TRANSIT", "1600", "Inventory in Transit", cash, false), ("GRNI", "2200", "Goods Received Not Invoiced", payable, false),
            ("OUTPUT_TAX", "2300", "Output Tax", payable, false), ("ADVANCE_RECEIVED", "2400", "Customer Advances", payable, false),
            ("SUPPLIER_REFUND", "4905", "Supplier Price Refunds", revenue, false)
        };
        foreach (var (role, number, name, template, control) in roles)
        {
            var account = await db.FinanceAccounts.SingleOrDefaultAsync(x => x.SystemAccountKey == role && !x.IsDeleted, token);
            if (account is not null) continue;
            if (await db.FinanceAccounts.AnyAsync(x => x.AccountNumber == number, token))
                throw new InvalidOperationException("Demo accounting number already used; configure account mapping for " + role);
            account = new FinanceAccount
            {
                Code = "DEMO-" + role, AccountNumber = number, Name = name, ParentAccountId = template.ParentAccountId,
                AccountTypeId = template.AccountTypeId, AccountSubtypeId = template.AccountSubtypeId, NormalBalance = template.NormalBalance,
                IsPostable = true, IsControlAccount = control, AllowManualJournal = !control, RequiresReconciliation = control,
                SystemAccountKey = role, Status = FinanceAccountStatuses.Active, CreatedBy = admin.Id, UpdatedBy = admin.Id
            };
            db.FinanceAccounts.Add(account);
            db.FinanceAccountChangeRequests.Add(new FinanceAccountChangeRequest
            {
                FinanceAccountId = account.Id, ChangeType = FinanceAccountChangeTypes.Create,
                Status = FinanceAccountApprovalStatuses.Approved, ProposedDataJson = JsonSerializer.Serialize(account),
                CreatedBy = admin.Id, UpdatedBy = admin.Id, SubmittedBy = admin.Id, SubmittedAt = DateTime.UtcNow,
                DecidedBy = admin.Id, DecidedAt = DateTime.UtcNow, DecisionNote = "Demo release prerequisite"
            });
        }
        await db.SaveChangesAsync(token);
        foreach (var (role, accountRole) in new[] { ("CASH", "CASH"), ("AR", "AR"), ("AP", "AP"), ("INVENTORY", "INVENTORY"),
            ("INPUT_TAX", "INPUT_TAX"), ("OUTPUT_TAX", "OUTPUT_TAX"), ("GRNI", "GRNI"), ("IN_TRANSIT", "IN_TRANSIT"),
            ("ADVANCE_PAID", "ADVANCE_PAID"), ("ADVANCE_RECEIVED", "ADVANCE_RECEIVED"), ("REVENUE", "SALES_REVENUE"),
            ("COGS", "COGS"), ("ADJUSTMENT", "COGS"), ("SERVICE_MATERIAL", "COGS") })
        {
            if (await db.OperationalAccountMappings.AnyAsync(x => x.Role == role, token)) continue;
            var account = await db.FinanceAccounts.SingleAsync(x => x.SystemAccountKey == accountRole && !x.IsDeleted, token);
            db.OperationalAccountMappings.Add(new OperationalAccountMapping { Role = role, FinanceAccountId = account.Id });
        }
        await db.SaveChangesAsync(token);
        return true;
    }

    private static async Task EnsureTaxExampleAsync(ApplicationDbContext db, Guid actor, CancellationToken token)
    {
        if (await db.TaxCodes.AnyAsync(x => x.Code == "DEMO-PPN-NL", token)) return;
        var input = await db.OperationalAccountMappings.SingleAsync(x => x.Role == "INPUT_TAX", token);
        var output = await db.OperationalAccountMappings.SingleAsync(x => x.Role == "OUTPUT_TAX", token);
        var tax = new TaxCode
        {
            Code = "DEMO-PPN-NL", Name = "PPN non-luxury · DPP 11/12", TaxType = "PPN", AppliesTo = "Both",
            CalculationMethod = "Percentage", RoundingLevel = "Document", CalculationSequence = 1, IsRecoverable = true,
            InputTaxAccountId = input.FinanceAccountId, OutputTaxAccountId = output.FinanceAccountId,
            InternalNote = "Demo scenario: standard non-luxury supply under PMK 131/2024. Special DPP and exemptions require their own Tax Codes.",
            CreatedBy = actor, UpdatedBy = actor
        };
        var rate = new TaxRateVersion
        {
            TaxCodeId = tax.Id, VersionNo = 1, RatePercentage = 12m, TaxableBaseNumerator = 11m, TaxableBaseDenominator = 12m,
            ValidFrom = new(2025, 1, 1), ValidTo = new(9999, 12, 31), Status = TaxRateStatuses.Published,
            CreatedBy = actor, UpdatedBy = actor, SubmittedBy = actor, SubmittedAt = DateTime.UtcNow, PublishedBy = actor, PublishedAt = DateTime.UtcNow
        };
        db.AddRange(tax, rate);
        db.AuditLogs.Add(new AuditLog { ActorUserId = actor, ActorName = "Demo baseline", Action = "SEED", Resource = "TAX_CODE", EntityId = tax.Id.ToString(), Summary = "Added versioned PPN 12% with DPP 11/12 demo example; existing taxes preserved." });
        await db.SaveChangesAsync(token);
    }

    private static async Task EnsureDocumentWorkflowsAsync(ApplicationDbContext db, Guid administratorId, CancellationToken token)
    {
        foreach (var resource in new[] { "QUOTATION", "SALES_ORDER", "PAYMENT", "PURCHASING", "GENERAL_JOURNAL" })
        {
            if (await db.WorkflowDefinitions.AnyAsync(x => x.Resource == resource && x.EventCode == "SUBMIT", token)) continue;
            var approverId = await (from user in db.Users join assignment in db.UserRoles on user.Id equals assignment.UserId
                where user.Status == UserStatuses.Active && !user.IsDeleted && !user.IsBuiltinAdmin &&
                    db.RolePermissions.Any(p => p.RoleId == assignment.RoleId && p.Resource == resource && p.Action == "APPROVE" && p.IsAllowed)
                orderby user.UserName select user.Id).FirstOrDefaultAsync(token);
            if (approverId == Guid.Empty) approverId = administratorId;
            var definition = new SOPMODEL.Entities.Workflow.WorkflowDefinition
            {
                Code = "WF-DEMO-" + resource, Resource = resource, EventCode = "SUBMIT", Name = resource + " approval",
                Description = "One-step approval for operational demo documents.", CreatedBy = administratorId, UpdatedBy = administratorId
            };
            var version = new SOPMODEL.Entities.Workflow.WorkflowVersion
            {
                WorkflowDefinitionId = definition.Id, VersionNumber = 1, Status = "Published", MatchConditionJson = "{}",
                CreatedBy = administratorId, TestedBy = administratorId, TestedAt = DateTime.UtcNow,
                PublishedBy = administratorId, PublishedAt = DateTime.UtcNow
            };
            db.WorkflowDefinitions.Add(definition);
            db.WorkflowVersions.Add(version);
            db.WorkflowSteps.Add(new SOPMODEL.Entities.Workflow.WorkflowStep
            {
                WorkflowVersionId = version.Id, Sequence = 1, Code = "APPROVAL", Name = "Manager approval",
                ApproverType = "User", ApproverReference = approverId.ToString(), DecisionMethod = "AnyOne", ConditionJson = "{}", DueMinutes = 1440
            });
        }
        await db.SaveChangesAsync(token);
    }
}
