using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPMODEL.Entities;
using SOPMODEL.Entities.MasterData;
using SOPMODEL.Entities.Workflow;

namespace SOPDB.Seeding;

/// <summary>Adds a bounded demo tax configuration once, without financial transactions or a data reset.</summary>
public static class DemoWithholdingSeedData
{
    public const string UpgradeKey = "demo.withholding.configuration.20261104";
    public const string TaxCode = "DEMO-PPH23-MAINT";
    public const string ApprovalUpgradeKey = "demo.withholding.approval.20261105";

    public static async Task EnsureAsync(ApplicationDbContext db, CancellationToken token = default)
    {
        if (!await db.SystemSettings.AnyAsync(x => x.SettingKey == "setup.mode" && x.Value == "Demo", token) ||
            await db.SystemSettings.AnyAsync(x => x.SettingKey == UpgradeKey, token)) return;
        var actor = await db.Users.SingleOrDefaultAsync(x => x.IsBuiltinAdmin && !x.IsDeleted && x.Status == UserStatuses.Active, token);
        var currency = await db.Currencies.SingleOrDefaultAsync(x => x.CurrencyCode == "IDR" && x.IsActive && !x.IsDeleted, token);
        var asset = await db.FinanceAccountTypes.Where(x => x.SystemType == "Asset" && x.IsActive).OrderBy(x => x.Code).FirstOrDefaultAsync(token);
        var liability = await db.FinanceAccountTypes.Where(x => x.SystemType == "Liability" && x.IsActive).OrderBy(x => x.Code).FirstOrDefaultAsync(token);
        if (actor is null || currency is null || asset is null || liability is null) return;
        await using var transaction = db.Database.IsRelational() && db.Database.CurrentTransaction is null ? await db.Database.BeginTransactionAsync(token) : null;
        var created = new List<object>();
        async Task<FinanceAccount> AccountAsync(string code, string number, string name, string behavior, FinanceAccountType type)
        {
            var existing = await db.FinanceAccounts.SingleOrDefaultAsync(x => x.Code == code, token);
            if (existing is not null) throw new InvalidOperationException("The unprepared demo withholding account code already exists. Review its configuration before applying this upgrade.");
            if (await db.FinanceAccounts.AnyAsync(x => x.AccountNumber == number, token))
                throw new InvalidOperationException("The demo withholding account number is already in use. Review its configuration before applying this upgrade.");
            var subtype = new FinanceAccountSubtype { Code = behavior, Name = name, SystemBehaviorKey = behavior, AccountTypeId = type.Id,
                CreatedBy = actor.Id, UpdatedBy = actor.Id };
            var account = new FinanceAccount { Code = code, AccountNumber = number, Name = name, AccountTypeId = type.Id, AccountSubtypeId = subtype.Id,
                NormalBalance = type.NormalBalance, CurrencyId = currency.Id, IsPostable = true, Status = FinanceAccountStatuses.Active, CreatedBy = actor.Id, UpdatedBy = actor.Id };
            db.AddRange(subtype, account); created.Add(new { Kind = "FinanceAccount", account.Id, account.Code, account.AccountNumber }); return account;
        }
        var receivable = await AccountAsync("ACC-DEMO-WHT-AR", "1289", "PPh withheld by customers", "WHT_RECEIVABLE", asset);
        var payable = await AccountAsync("ACC-DEMO-WHT-AP", "2289", "PPh withheld from suppliers", "WHT_PAYABLE", liability);
        if (await db.TaxCodes.AnyAsync(x => x.Code == TaxCode, token))
            throw new InvalidOperationException("The unprepared demo withholding Tax Code already exists. Review its configuration before applying this upgrade.");
        var code = new SOPMODEL.Entities.MasterData.TaxCode { Code = TaxCode, ReferenceCode = "DEMO-PPH23-24-104-24", GovernmentCode = "24-104-24",
            Name = "PPh 23 — computer hardware/software maintenance", TaxType = "PPh", AppliesTo = "Both", IsWithholding = true,
            RoundingLevel = "Document", ReceivableAccountId = receivable.Id, PayableAccountId = payable.Id,
            InternalNote = "Demo fixture for domestic computer hardware/software maintenance services. 2% of consideration excluding VAT; no tax facility. DPP is rounded to whole rupiah before applying the rate; PPh is rounded to whole rupiah under PER-11/PJ/2025 Article 129. DJP BPPU converter v3, September 2025, object 24-104-24. Actual certificates are issued externally in Coretax.",
            CreatedBy = actor.Id, UpdatedBy = actor.Id };
        var rate = new TaxRateVersion { TaxCodeId = code.Id, VersionNo = 1, RatePercentage = 2, ValidFrom = new(2025, 1, 1), Status = TaxRateStatuses.Published,
            CreatedBy = actor.Id, UpdatedBy = actor.Id, PublishedAt = DateTime.UtcNow, PublishedBy = actor.Id };
        db.AddRange(code, rate); created.Add(new { Kind = "TaxCode", code.Id, code.Code, code.GovernmentCode, Rate = 2m });
        // Only the established Finance demo role receives the taxpayer identity
        // access needed by this new flow. No branch/ownership scope is broadened.
        var role = await db.Roles.SingleOrDefaultAsync(x => x.Code == "RL0008" && x.Name == "Finance Manager" && !x.IsDeleted, token);
        if (role is not null && await (from user in db.Users join assignment in db.UserRoles on user.Id equals assignment.UserId
            where user.UserName == "demo.user05" && user.Email == "demo.user05@example.co.id" && !user.IsDeleted && assignment.RoleId == role.Id select user.Id).AnyAsync(token))
        {
            var identityFields = await db.FieldDefinitions.Where(x => x.IsActive &&
                (x.Resource == PermissionResources.Payment && x.FieldKey == "withholding.taxId" ||
                 (x.Resource == PermissionResources.Company || x.Resource == PermissionResources.BusinessPartner) && x.FieldKey == "taxId")).ToArrayAsync(token);
            foreach (var field in identityFields)
            {
                var access = await db.RoleFieldAccesses.SingleOrDefaultAsync(x => x.RoleId == role.Id && x.FieldDefinitionId == field.Id, token);
                if (access is null) continue; // Existing explicit absence remains authoritative.
                if (access.CanViewUnmasked) continue;
                created.Add(new { Kind = "RoleFieldAccess", role.Id, field.Resource, field.FieldKey, PreviousCanViewUnmasked = access.CanViewUnmasked, CanViewUnmasked = true });
                access.CanViewUnmasked = true;
            }
        }
        db.SystemSettings.Add(new SystemSetting { Module = "Demo", SettingKey = UpgradeKey, Label = "Demo withholding configuration prepared", Value = "true", IsSystem = true });
        db.AuditLogs.Add(new AuditLog { ActorUserId = actor.Id, ActorName = actor.FullName, Action = "DEMO_WITHHOLDING_CONFIGURATION", Resource = PermissionResources.Setting,
            EntityId = UpgradeKey, Summary = "Prepared dedicated withholding accounts, dated PPh 23 demo Tax Code and Finance demo taxpayer identity access. No financial transactions or reset.",
            AfterJson = JsonSerializer.Serialize(created) });
        await db.SaveChangesAsync(token);
        if (transaction is not null) await transaction.CommitAsync(token);
    }

    public static async Task EnsureApprovalAsync(ApplicationDbContext db, CancellationToken token = default)
    {
        if (!await db.SystemSettings.AnyAsync(x => x.SettingKey == "setup.mode" && x.Value == "Demo", token) ||
            await db.SystemSettings.AnyAsync(x => x.SettingKey == ApprovalUpgradeKey, token)) return;
        var actor = await db.Users.SingleOrDefaultAsync(x => x.IsBuiltinAdmin && !x.IsDeleted && x.Status == UserStatuses.Active, token);
        var definition = await db.WorkflowDefinitions.SingleOrDefaultAsync(x => x.Code == "WF-DEMO-PAYMENT" && x.Resource == "PAYMENT" && x.EventCode == "SUBMIT" && x.IsActive, token);
        if (actor is null || definition is null) return;
        var versions = await db.WorkflowVersions.Where(x => x.WorkflowDefinitionId == definition.Id).ToArrayAsync(token);
        var original = versions.SingleOrDefault(x => x.Status == "Published");
        if (original is null || versions.Length != 1 || original.VersionNumber != 1 || original.Version != 1 || original.MatchConditionJson != "{}") return;
        var steps = await db.WorkflowSteps.Where(x => x.WorkflowVersionId == original.Id).ToArrayAsync(token);
        if (steps.Length != 1 || steps[0].Code != "APPROVAL" || steps[0].Name != "Manager approval" || steps[0].ConditionJson != "{}" ||
            steps[0].ApproverType != "User" || steps[0].DecisionMethod != "AnyOne" ||
            !Guid.TryParse(steps[0].ApproverReference, out var approver) || !await db.Users.AnyAsync(x => x.Id == approver && x.UserName == "demo.user01", token)) return;
        if (await db.WorkflowDefinitions.AnyAsync(x => x.Code == "WF-DEMO-WHT-PAYMENT", token))
            throw new InvalidOperationException("Review the existing withholding approval configuration before applying the bounded demo upgrade.");
        await using var transaction = db.Database.IsRelational() && db.Database.CurrentTransaction is null ? await db.Database.BeginTransactionAsync(token) : null;
        var now = DateTime.UtcNow;
        original.Status = "Retired"; original.RetiredAt = now; original.RetiredBy = actor.Id; original.Version++;
        var ordinary = new WorkflowVersion { WorkflowDefinitionId = definition.Id, VersionNumber = 2, Status = "Published",
            MatchConditionJson = "{\"field\":\"withholdingAmount\",\"operator\":\"Equals\",\"value\":0}",
            CreatedBy = actor.Id, TestedAt = now, TestedBy = actor.Id, PublishedAt = now, PublishedBy = actor.Id };
        var taxDefinition = new WorkflowDefinition { Code = "WF-DEMO-WHT-PAYMENT", Resource = "PAYMENT", EventCode = "SUBMIT", Name = "Withholding payment approval",
            Description = "One-level demo approval by the built-in administrator, who can inspect taxpayer evidence. Existing operational scopes and ordinary payment approval remain authoritative.", CreatedBy = actor.Id, UpdatedBy = actor.Id };
        var taxVersion = new WorkflowVersion { WorkflowDefinitionId = taxDefinition.Id, VersionNumber = 1, Status = "Published",
            MatchConditionJson = "{\"field\":\"withholdingAmount\",\"operator\":\"GreaterThan\",\"value\":0}",
            CreatedBy = actor.Id, TestedAt = now, TestedBy = actor.Id, PublishedAt = now, PublishedBy = actor.Id };
        db.AddRange(ordinary, taxDefinition, taxVersion);
        db.WorkflowSteps.Add(new() { WorkflowVersionId = ordinary.Id, Sequence = 1, Code = "APPROVAL", Name = steps[0].Name, ConditionJson = "{}",
            ApproverType = "User", ApproverReference = steps[0].ApproverReference, DecisionMethod = "AnyOne", DueMinutes = 1440 });
        db.WorkflowSteps.Add(new() { WorkflowVersionId = taxVersion.Id, Sequence = 1, Code = "APPROVAL", Name = "Administrator tax evidence approval", ConditionJson = "{}",
            ApproverType = "User", ApproverReference = actor.Id.ToString(), DecisionMethod = "AnyOne", DueMinutes = 1440 });
        db.SystemSettings.Add(new SystemSetting { Module = "Demo", SettingKey = ApprovalUpgradeKey, Label = "Demo withholding approval prepared", Value = "true", IsSystem = true });
        db.AuditLogs.Add(new AuditLog { ActorUserId = actor.Id, ActorName = actor.FullName, Resource = PermissionResources.Setting, EntityId = ApprovalUpgradeKey,
            Action = "DEMO_WITHHOLDING_APPROVAL", Summary = "Versioned the untouched default payment workflow: ordinary payment approval unchanged; withholding approval requires an administrator with taxpayer evidence access. Existing workflow instances retain their original version.",
            AfterJson = JsonSerializer.Serialize(new { OriginalVersion = original.Id, OrdinaryVersion = ordinary.Id, WithholdingVersion = taxVersion.Id, TaxApprover = actor.Id }) });
        await db.SaveChangesAsync(token);
        if (transaction is not null) await transaction.CommitAsync(token);
    }
}
