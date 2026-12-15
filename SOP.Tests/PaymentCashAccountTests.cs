using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using System.Text.Json;
using SOPAPPLICATION.Finance;
using SOPAPPLICATION.Integration;
using SOPAPPLICATION.Realtime;
using SOPAPPLICATION.Security;
using SOPDB.Finance;
using SOPDB.Integration;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities.Finance;
using SOPMODEL.Entities.MasterData;

namespace SOP.Tests;

public sealed partial class PaymentServiceTests
{
    [Theory]
    [InlineData("Revenue")]
    [InlineData("AR")]
    [InlineData("Inventory")]
    [InlineData("LegacyInventory")]
    [InlineData("LegacyAR")]
    [InlineData("LegacyInputTax")]
    [InlineData("LegacyAdvance")]
    [InlineData("Control")]
    [InlineData("Inactive")]
    [InlineData("NonPostable")]
    [InlineData("Currency")]
    [InlineData("Deleted")]
    public async Task Payment_cash_selection_rejects_noneligible_accounts_in_domain_and_form(string kind)
    {
        await using var db=CreateDatabase();var seed=await SeedAsync(db);
        var bad=await AddInvalidCashAccountAsync(db,seed,kind);
        var auditCount=await db.AuditLogs.CountAsync();
        var created=await Service(db).CreateAsync(CashCommand(seed,bad.Id),Principal(seed.User));
        Assert.False(created.Succeeded);Assert.Contains(CashBankAccountPolicy.InvalidAccount,created.Errors!);
        Assert.Empty(await db.Payments.AsNoTracking().ToListAsync());Assert.Equal(auditCount,await db.AuditLogs.CountAsync());
        Assert.DoesNotContain(await CashBankAccountPolicy.Eligible(db,seed.Currency.Id).Select(x=>x.Id).ToListAsync(),id=>id==bad.Id);
        var page=new SOP.Pages.Payments.CreateModel(db,Service(db),new AllowAllPermissionChecker())
            {PageContext=new PageContext {HttpContext=new DefaultHttpContext {User=Principal(seed.User)}}};
        page.Input.CurrencyId=seed.Currency.Id;
        Assert.IsType<PageResult>(await page.OnGetAsync());Assert.DoesNotContain(page.CashBankAccounts,x=>x.Id==bad.Id);
        Assert.Contains(page.CashBankAccounts,x=>x.Id==seed.CashAccount.Id);
    }

    [Fact]
    public async Task Payment_cash_policy_uses_subtype_and_currency_instead_of_number_name_or_mapping_key()
    {
        await using var db=CreateDatabase();var seed=await SeedAsync(db);
        var extra=new FinanceAccount {Code="SECOND-CASH",AccountNumber="9999",Name="Secondary ledger",AccountTypeId=seed.CashAccount.AccountTypeId,
            AccountSubtypeId=seed.CashAccount.AccountSubtypeId,IsPostable=true,Status=FinanceAccountStatuses.Active,CurrencyId=null,CreatedBy=seed.User.Id,UpdatedBy=seed.User.Id};
        db.FinanceAccounts.Add(extra);await db.SaveChangesAsync();
        Assert.Null(await CashBankAccountPolicy.ValidateAsync(db,extra.Id,seed.Currency.Id));
        Assert.True((await Service(db).CreateAsync(CashCommand(seed,extra.Id),Principal(seed.User))).Succeeded);
        var subtype=await db.FinanceAccountSubtypes.SingleAsync(x=>x.Id==extra.AccountSubtypeId);subtype.IsActive=false;
        Assert.Equal(CashBankAccountPolicy.InvalidAccount,await CashBankAccountPolicy.ValidateAsync(db,extra.Id,seed.Currency.Id));
        subtype.IsActive=true;var type=await db.FinanceAccountTypes.SingleAsync(x=>x.Id==extra.AccountTypeId);type.IsActive=false;
        Assert.Equal(CashBankAccountPolicy.InvalidAccount,await CashBankAccountPolicy.ValidateAsync(db,extra.Id,seed.Currency.Id));
    }

    [Theory]
    [InlineData(PaymentStatuses.Draft)]
    [InlineData(PaymentStatuses.PendingApproval)]
    [InlineData(PaymentStatuses.Approved)]
    public async Task Payment_rechecks_cash_eligibility_before_each_transition(string status)
    {
        await using var db=CreateDatabase();var seed=await SeedAsync(db);
        var payment=new Payment {Number="CASH-TRANSITION",BranchId=seed.Branch.Id,CurrencyId=seed.Currency.Id,BusinessPartnerId=seed.Partner.Id,
            PaymentMethodId=seed.Method.Id,CashBankAccountId=seed.CashAccount.Id,Amount=100,Status=status,TransactionDate=new(2026,7,28),ValueDate=new(2026,7,28),CreatedBy=seed.User.Id};
        db.Payments.Add(payment);await db.SaveChangesAsync();
        var subtype=await db.FinanceAccountSubtypes.SingleAsync(x=>x.Id==seed.CashAccount.AccountSubtypeId);subtype.IsActive=false;await db.SaveChangesAsync();
        var service=Service(db);var principal=Principal(seed.User);
        var result=status switch {PaymentStatuses.Draft=>await service.SubmitAsync(payment.Id,1,principal),PaymentStatuses.PendingApproval=>await service.ApproveAsync(payment.Id,1,principal),_=>await service.PostAsync(payment.Id,1,principal)};
        Assert.False(result.Succeeded);Assert.Contains(CashBankAccountPolicy.InvalidAccount,result.Errors!);
        Assert.Equal(status,(await db.Payments.AsNoTracking().SingleAsync()).Status);Assert.Empty(await db.OpenItemSettlementEvents.ToListAsync());Assert.Empty(await db.JournalEntries.ToListAsync());
    }

    [Fact]
    public async Task Payment_api_update_and_direct_save_reject_non_cash_account_without_changing_draft()
    {
        await using var db=CreateDatabase();var seed=await SeedAsync(db);var bad=await AddInvalidCashAccountAsync(db,seed,"Revenue");
        var created=await Service(db).CreateAsync(CashCommand(seed,seed.CashAccount.Id),Principal(seed.User));Assert.True(created.Succeeded);
        var payment=await db.Payments.SingleAsync();var principal=Principal(seed.User);var permissions=new AllowAllPermissionChecker();
        var api=new IntegrationTransactionUpdateService(db,permissions,new AuditService(db),new IntegrationTransactionReadService(db,permissions,new FieldAccessService(db)));
        var command=new IntegrationTransactionUpdateCommand("payments",payment.Id,payment.Version,null,payment.Direction,payment.BranchId,payment.BusinessPartnerId,payment.CurrencyId,
            payment.PaymentMethodId,bad.Id,null,payment.TransactionDate,payment.ValueDate,payment.Amount,payment.ExchangeRateSnapshot,null,null,null,null,null,null,null,null,null);
        var result=await api.UpdateAsync(command,principal);Assert.False(result.Succeeded);Assert.Equal(400,result.StatusCode);Assert.Equal(CashBankAccountPolicy.InvalidAccount,result.ErrorMessage);
        payment.CashBankAccountId=bad.Id;payment.Version++;await Assert.ThrowsAsync<InvalidOperationException>(()=>db.SaveChangesAsync());
        var persisted=await db.Payments.AsNoTracking().SingleAsync();Assert.Equal(seed.CashAccount.Id,persisted.CashBankAccountId);Assert.Equal(1,persisted.Version);
    }

    private static CreatePaymentCommand CashCommand(SeedState seed,Guid account)=>new(PaymentDirections.Inbound,seed.Branch.Id,seed.Partner.Id,seed.Currency.Id,seed.Method.Id,account,null,
        new(2026,7,28),new(2026,7,28),100,1,null,null,"cash-eligibility-test");

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Payment_posting_engine_rejects_non_cash_selected_or_fallback_mapping_before_journal(bool selected)
    {
        await using var db=CreateDatabase();var seed=await SeedAsync(db);var bad=await AddInvalidCashAccountAsync(db,seed,"Revenue");
        db.OperationalAccountMappings.Add(new OperationalAccountMapping {Role="CASH",FinanceAccountId=bad.Id});
        var payment=new Payment {Number="CASH-ENGINE",BranchId=seed.Branch.Id,BusinessPartnerId=seed.Partner.Id,CurrencyId=seed.Currency.Id,PaymentMethodId=seed.Method.Id,
            CashBankAccountId=selected?seed.CashAccount.Id:null,Status=PaymentStatuses.Approved,Amount=100,TransactionDate=new(2026,7,28),ValueDate=new(2026,7,28),CreatedBy=seed.User.Id};
        db.Payments.Add(payment);await db.SaveChangesAsync();payment.Status=PaymentStatuses.Posted;if(selected)payment.CashBankAccountId=bad.Id;
        var error=await Assert.ThrowsAsync<OperationalPostingException>(()=>new OperationalPostingProcessor(db).ApplyAsync(default));
        Assert.Equal(CashBankAccountPolicy.InvalidAccount,error.Message);Assert.Empty(db.ChangeTracker.Entries<JournalEntry>());
        Assert.Equal(PaymentStatuses.Approved,(await db.Payments.AsNoTracking().SingleAsync()).Status);
    }

    [Fact]
    public async Task Payment_realtime_edit_rejects_non_cash_account_without_version_or_audit_change()
    {
        await using var db=CreateDatabase();var seed=await SeedAsync(db);var bad=await AddInvalidCashAccountAsync(db,seed,"Inventory");
        Assert.True((await Service(db).CreateAsync(CashCommand(seed,seed.CashAccount.Id),Principal(seed.User))).Succeeded);
        var payment=await db.Payments.SingleAsync();var auditCount=await db.AuditLogs.CountAsync();
        var realtime=new RealtimeMutationService(db,new AllowAllPermissionChecker(),new CashTestFieldAccess(),null!,null!);
        var result=await realtime.ApplyAsync(Principal(seed.User),new RealtimeMutation(PermissionResources.Payment,payment.Id,"cashBankAccountId",JsonSerializer.SerializeToElement(bad.Id),payment.Version,"cash-test-edit"));
        Assert.False(result.Succeeded);Assert.Equal(CashBankAccountPolicy.InvalidAccount,result.Error);Assert.Equal(1,payment.Version);
        Assert.Equal(seed.CashAccount.Id,payment.CashBankAccountId);Assert.Equal(auditCount,await db.AuditLogs.CountAsync());
    }

    private sealed class CashTestFieldAccess:IFieldAccessService
    {
        public Task<FieldAccessPolicy> GetPolicyAsync(ClaimsPrincipal principal,string resource,bool auditUnmasked=false,string? contextEntityId=null,CancellationToken cancellationToken=default)=>
            Task.FromResult(new FieldAccessPolicy(new Dictionary<string,FieldAccessRule>()));
        public Task<bool> CanEditAsync(ClaimsPrincipal principal,string resource,string fieldKey,CancellationToken cancellationToken=default)=>Task.FromResult(true);
    }

    private static async Task<FinanceAccount> AddInvalidCashAccountAsync(ApplicationDbContext db,SeedState seed,string kind)
    {
        var account=new FinanceAccount {Code="BAD-CASH",AccountNumber="9000",Name="Cash label must not grant eligibility",AccountTypeId=seed.CashAccount.AccountTypeId,
            AccountSubtypeId=seed.CashAccount.AccountSubtypeId,Status=FinanceAccountStatuses.Active,IsPostable=true,CurrencyId=seed.Currency.Id,CreatedBy=seed.User.Id,UpdatedBy=seed.User.Id};
        if(kind is "Revenue" or "AR" or "Inventory"){
            var type=await db.FinanceAccountTypes.SingleAsync(x=>x.Id==account.AccountTypeId);
            if(kind=="Revenue"){type=new FinanceAccountType {Code="REV",Name="Revenue",SystemType=FinanceAccountSystemTypes.Revenue,NormalBalance=FinanceAccountNormalBalances.Credit,CreatedBy=seed.User.Id,UpdatedBy=seed.User.Id};db.FinanceAccountTypes.Add(type);}
            var subtype=new FinanceAccountSubtype {Code="BAD-SUB",Name=kind,AccountTypeId=type.Id,SystemBehaviorKey=kind.ToUpperInvariant(),CreatedBy=seed.User.Id,UpdatedBy=seed.User.Id};db.FinanceAccountSubtypes.Add(subtype);
            account.AccountTypeId=type.Id;account.AccountSubtypeId=subtype.Id;account.NormalBalance=type.NormalBalance;
        }
        if(kind=="Control"){account.IsControlAccount=true;account.AllowManualJournal=false;}
        if(kind.StartsWith("Legacy"))account.SystemAccountKey=kind switch {"LegacyInventory"=>"INVENTORY","LegacyAR"=>"AR","LegacyInputTax"=>"INPUT_TAX",_=>"ADVANCE_PAID"};
        if(kind=="Inactive")account.Status=FinanceAccountStatuses.Inactive;
        if(kind=="NonPostable")account.IsPostable=false;
        if(kind=="Deleted")account.IsDeleted=true;
        if(kind=="Currency"){var currency=new Currency {CurrencyCode="USD",Name="US Dollar",IsActive=true};db.Currencies.Add(currency);account.CurrencyId=currency.Id;}
        db.FinanceAccounts.Add(account);await db.SaveChangesAsync();return account;
    }
}
