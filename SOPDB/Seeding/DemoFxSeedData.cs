using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SOPDB.Finance;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Finance;
using SOPMODEL.Entities.MasterData;

namespace SOPDB.Seeding;

/// <summary>One-time zero-posting configuration and Draft sources; no monetary open item is created at startup.</summary>
public static class DemoFxSeedData
{
    public const string UpgradeKey="demo.fx.configuration.20261105";
    public static async Task EnsureAsync(ApplicationDbContext db,CancellationToken token=default)
    {
        if(!await db.SystemSettings.AnyAsync(x=>x.SettingKey=="setup.mode"&&x.Value=="Demo",token)||await db.SystemSettings.AnyAsync(x=>x.SettingKey==UpgradeKey,token))return;
        var admin=await db.Users.SingleOrDefaultAsync(x=>x.IsBuiltinAdmin&&!x.IsDeleted&&x.Status==UserStatuses.Active,token);
        var currency=await db.Currencies.SingleOrDefaultAsync(x=>x.CurrencyCode=="IDR"&&x.IsActive&&!x.IsDeleted,token);
        if(admin is null||currency is null)return;
        var branch=await db.Branches.Where(x=>x.IsActive&&db.Companies.Any(c=>c.Id==x.CompanyId&&c.Code=="CMP0001"&&c.BaseCurrencyId==currency.Id)).OrderBy(x=>x.Code).FirstOrDefaultAsync(token);
        if(branch is null||await db.FxFinanceConfigurations.AnyAsync(x=>x.CompanyId==branch.CompanyId,token))return;
        await using var transaction=db.Database.IsRelational()&&db.Database.CurrentTransaction is null?await db.Database.BeginTransactionAsync(token):null;
        var foreign=await db.Currencies.SingleOrDefaultAsync(x=>x.CurrencyCode=="USD"&&!x.IsDeleted,token);
        if(foreign is null)
        {
            foreign=new(){Code="CUR-DEMO-FX-USD",CurrencyCode="USD",IsoCode="USD",IsoNumericCode="840",Name="US Dollar",Symbol="$",CreatedBy=admin.Id,UpdatedBy=admin.Id};db.Currencies.Add(foreign);await db.SaveChangesAsync(token);
        }
        if(!foreign.IsActive)return; // Existing administrator master state is authoritative.
        async Task<FinanceAccount> Account(string role,string number,string name,string typeKey,Guid fixedCurrency,string? behavior=null)
        {
            var code="ACC-DEMO-FX-"+role;
            if(await db.FinanceAccounts.AnyAsync(x=>x.Code==code||x.AccountNumber==number,token))throw new InvalidOperationException("Review conflicting demo FX account codes before applying the one-time configuration upgrade.");
            var type=await db.FinanceAccountTypes.Where(x=>x.SystemType==typeKey&&x.IsActive).OrderBy(x=>x.Code).FirstAsync(token);
            FinanceAccountSubtype subtype;
            if(behavior=="CASH")subtype=await db.FinanceAccountSubtypes.Where(x=>x.SystemBehaviorKey=="CASH"&&x.AccountTypeId==type.Id&&x.IsActive).OrderBy(x=>x.Code).FirstAsync(token);
            else
            {
                subtype=new(){Code=code,Name=name,AccountTypeId=type.Id,SystemBehaviorKey="DEMO_FX_"+role,CreatedBy=admin.Id,UpdatedBy=admin.Id};db.FinanceAccountSubtypes.Add(subtype);
            }
            var account=new FinanceAccount {Code=code,AccountNumber=number,Name=name,AccountTypeId=type.Id,AccountSubtypeId=subtype.Id,
                CurrencyId=fixedCurrency,NormalBalance=type.NormalBalance,IsPostable=true,AllowManualJournal=true,Status=FinanceAccountStatuses.Active,CreatedBy=admin.Id,UpdatedBy=admin.Id};db.FinanceAccounts.Add(account);return account;
        }
        var gain=await Account("GAIN","7988","Demo FX gain",FinanceAccountSystemTypes.Revenue,currency.Id);
        var loss=await Account("LOSS","6989","Demo FX loss",FinanceAccountSystemTypes.Expense,currency.Id);
        var equity=await Account("EQUITY","3988","Demo foreign monetary opening equity",FinanceAccountSystemTypes.Equity,currency.Id);
        var cash=await Account("CASH","1188","Demo USD cash / bank",FinanceAccountSystemTypes.Asset,foreign.Id,"CASH");
        db.FxFinanceConfigurations.Add(new(){CompanyId=branch.CompanyId,BaseCurrencyId=currency.Id,GainAccountId=gain.Id,LossAccountId=loss.Id,OpeningEquityAccountId=equity.Id,
            LastRequestId=Guid.NewGuid(),LastRequestHash=MonetaryOpenItemReader.Hash(new{UpgradeKey,branch.CompanyId}),UpdatedBy=admin.Id});
        await db.SaveChangesAsync(token);
        var today=await BusinessDateClock.TodayAsync(db,branch.Id,token);var date=today.AddDays(-3);
        if(!await db.FiscalPeriods.AnyAsync(x=>x.StartDate<=date&&x.EndDate>=today&&x.Status==FiscalPeriodStatuses.Open&&db.FiscalYears.Any(y=>y.Id==x.FiscalYearId&&y.Status==FiscalYearStatuses.Open),token))date=today;
        var rates=new List<ExchangeRate>();
        foreach(var pair in new[]{(date,16000m),(date.AddDays(1),16500m),(date.AddDays(2),17000m),(date.AddDays(3),16800m)}.Where(x=>x.Item1<=today))
        {
            var rate=await db.ExchangeRates.SingleOrDefaultAsync(x=>x.CurrencyId==foreign.Id&&x.BaseCurrencyId==currency.Id&&x.RateDate==pair.Item1&&x.IsCurrent,token);
            if(rate is null)
            {
                rate=new(){CurrencyId=foreign.Id,BaseCurrencyId=currency.Id,RateDate=pair.Item1,Rate=pair.Item2,CurrentKey=$"{foreign.Id:N}:{currency.Id:N}:{pair.Item1:yyyyMMdd}",
                    InternalNote="Local simulated demo rate; not a market quote.",CreatedBy=admin.Id};db.ExchangeRates.Add(rate);
            }
            rates.Add(rate);
        }
        await db.SaveChangesAsync(token);
        var created=new List<object>();var initial=rates[0];
        foreach(var side in new[]{"AR","AP"})
        {
            var partner=await db.BusinessPartners.Where(x=>x.IsActive&&(x.PartnerType==(side=="AR"?"Customer":"Supplier")||x.PartnerType=="Both")).OrderBy(x=>x.Code).FirstOrDefaultAsync(token);
            var control=await db.OperationalAccountMappings.Where(x=>x.Role==side).Select(x=>x.FinanceAccountId).SingleOrDefaultAsync(token);
            var period=await db.FiscalPeriods.Where(x=>x.StartDate<=date&&x.EndDate>=date&&x.Status==FiscalPeriodStatuses.Open).FirstOrDefaultAsync(token);
            if(partner is null||period is null||control==Guid.Empty)continue;
            var opening=new ForeignCurrencyOpening{Number="FOP-DEMO-"+side,BranchId=branch.Id,BusinessPartnerId=partner.Id,CurrencyId=foreign.Id,BaseCurrencyId=currency.Id,
                Side=side,DocumentDate=date,DueDate=date.AddDays(30),ForeignAmount=100,ExchangeRateId=initial.Id,ExchangeRateVersion=initial.Version,RateSnapshot=initial.Rate,
                OriginalBaseAmount=MonetaryItemCarryingValue.Money(100*initial.Rate),ControlAccountId=control,EquityAccountId=equity.Id,RequestId=Guid.NewGuid(),
                RequestHash=MonetaryOpenItemReader.Hash(new{UpgradeKey,Side=side}),Description="Demo foreign monetary opening; approve and post this Draft before valuation.",CreatedBy=admin.Id};
            var journal=FxValuationService.NewJournal("FX-DEMO-OPEN-"+side,branch.Id,period.Id,currency.Id,date,JournalEntrySources.Opening,opening.Id,opening.Number,
                MonetaryOpenItemReader.OpeningKey(opening.Id),opening.Description,admin.Id);opening.JournalEntryId=journal.Id;journal.TotalDebit=journal.TotalCredit=opening.OriginalBaseAmount;
            db.AddRange(opening,journal);db.JournalEntryLines.AddRange(FxValuationService.BaseLine(journal,1,control,side=="AR"?opening.OriginalBaseAmount:0,side=="AP"?opening.OriginalBaseAmount:0,partner.Id,opening.Id,admin.Id),
                FxValuationService.BaseLine(journal,2,equity.Id,side=="AP"?opening.OriginalBaseAmount:0,side=="AR"?opening.OriginalBaseAmount:0,partner.Id,opening.Id,admin.Id));
            created.Add(new{opening.Id,opening.Number,JournalId=journal.Id,Status="Draft"});
        }
        db.SystemSettings.Add(new(){Module="Demo",SettingKey=UpgradeKey,Label="Demo foreign monetary Draft sources prepared",Value="true",IsSystem=true});
        db.AuditLogs.Add(new AuditLog{ActorUserId=admin.Id,ActorName=admin.FullName,Action="DEMO_FX_CONFIGURATION",Resource=PermissionResources.Setting,EntityId=UpgradeKey,
            Summary="Added zero-balance FX accounts, simulated dated rates, and monetary opening Drafts. No financial journal or monetary open item was posted; existing administrator configuration and balances are retained.",
            AfterJson=JsonSerializer.Serialize(new{Accounts=new[]{gain.Id,loss.Id,equity.Id,cash.Id},Rates=rates.Select(x=>x.Id),Sources=created})});
        await db.SaveChangesAsync(token);if(transaction is not null)await transaction.CommitAsync(token);
    }
}
