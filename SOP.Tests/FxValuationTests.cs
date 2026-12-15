using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using SOPAPPLICATION.Finance;
using SOPDB.Finance;
using SOPDB.Persistence;
using SOPDB.Services;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Finance;
using SOPMODEL.Entities.MasterData;

namespace SOP.Tests;

public sealed partial class GeneralJournalServiceTests
{
    [Theory]
    [InlineData("AR")]
    [InlineData("AP")]
    public async Task Fx_opening_valuation_partial_cash_and_dated_corrections_reconcile(string side)
    {
        await using var db = CreateDatabase(); await FxNormalFlowAsync(db, side);
    }

    [Theory]
    [InlineData("AR")]
    [InlineData("AP")]
    public async Task Base_currency_opening_posts_without_exchange_rate(string side)
    {
        await using var db = CreateDatabase();
        var seed = await FxSeedAsync(db);
        var user = Principal(seed.Core.User);
        var fx = DomainIntegrationEventAssertions.Atomic<IFxValuationService>(db, Fx(db));
        var command = new CreateForeignCurrencyOpeningCommand(seed.Core.Branch.Id, seed.Core.Partner.Id, side,
            seed.Core.Currency.Id, new(2026, 7, 10), new(2026, 7, 30), 250m, Guid.Empty,
            "Base currency opening test", Guid.NewGuid());
        var invalid = await fx.CreateOpeningAsync(command with { ForeignAmount = 0m }, user);
        Assert.False(invalid.Succeeded);
        Assert.Empty(await db.ForeignCurrencyOpenings.ToListAsync());
        var result = await fx.CreateOpeningAsync(command, user);
        Assert.True(result.Succeeded, result.Error);
        Assert.Empty(await db.OpenItems.ToArrayAsync());

        await FxPostAsync(db, result.JournalId!.Value, seed.Core.User);
        var opening = await db.ForeignCurrencyOpenings.SingleAsync(x => x.Id == result.Id);
        var item = await db.OpenItems.SingleAsync(x => x.Id == opening.OpenItemId);
        Assert.Null(opening.ExchangeRateId);
        Assert.Equal(1m, opening.RateSnapshot);
        Assert.Equal(seed.Core.Currency.Id, item.CurrencyId);
        Assert.Equal(250m, item.OriginalAmount);
        var context = new Microsoft.AspNetCore.Mvc.RazorPages.PageContext
        {
            HttpContext = new Microsoft.AspNetCore.Http.DefaultHttpContext { User = user }
        };
        var permissions = new AllowAllPermissionChecker();
        var source = new SOP.Pages.Payments.OpenItemSourceModel(permissions) { PageContext = context };
        Assert.IsType<Microsoft.AspNetCore.Mvc.RazorPages.PageResult>(await source.OnGetAsync());
        Assert.True(source.CanCreateForeignOpening);
        var list = new SOP.Pages.Payments.IndexModel(db, permissions, new UiPreferenceService(db))
        {
            PageContext = context,
            Type = "open-item"
        };
        Assert.IsType<Microsoft.AspNetCore.Mvc.RazorPages.PageResult>(await list.OnGetAsync());
        var row = Assert.Single(list.Items, row => row.Id == item.Id);
        Assert.Equal(item.Number, row.Code);
        Assert.Equal(item.Status, row.Status);
        Assert.Equal(250m, await FxControlAsync(db, opening.ControlAccountId, side, new(2026, 7, 10)));
        var reversal = await fx.ReverseOpeningAsync(new(opening.Id, opening.Version, new(2026, 7, 15),
            "Correct base currency opening balance", Guid.NewGuid()), user);
        Assert.True(reversal.Succeeded, reversal.Error);
        var replacement = await fx.CreateOpeningAsync(new(seed.Core.Branch.Id, seed.Core.Partner.Id, side,
            seed.Core.Currency.Id, new(2026, 7, 15), new(2026, 7, 30), 180m, Guid.Empty,
            "Replacement base currency opening", Guid.NewGuid()), user);
        Assert.True(replacement.Succeeded, replacement.Error);
        await FxPostAsync(db, replacement.JournalId!.Value, seed.Core.User);
        Assert.Equal(250m, await FxControlAsync(db, opening.ControlAccountId, side, new(2026, 7, 10)));
        Assert.Equal(180m, await FxControlAsync(db, opening.ControlAccountId, side, new(2026, 7, 15)));
        Assert.Equal(180m, (await db.OpenItems.ToListAsync()).Sum(x => x.OutstandingAmount));
    }

    [ScratchDatabaseFact, Trait("Category", "Relational")]
    public async Task Fx_native_AR_and_AP_sources_settlement_and_corrections_reconcile()
    {
        foreach(var side in new[] { "AR", "AP" })
        {
            await using var db = SspRelationalTestDatabase.TryCreate()!;
            try { await FxNormalFlowAsync(db, side); }
            finally { await db.Database.EnsureDeletedAsync(); }
        }
    }

    private static async Task FxNormalFlowAsync(ApplicationDbContext db, string side)
    {
        var seed = await FxSeedAsync(db); var user = Principal(seed.Core.User);
        var fx = DomainIntegrationEventAssertions.Atomic<IFxValuationService>(db, Fx(db));
        var openingCommand = new CreateForeignCurrencyOpeningCommand(seed.Core.Branch.Id, seed.Core.Partner.Id, side, seed.Foreign.Id,
            new(2026,7,10), new(2026,7,30), 100, seed.InitialRate.Id, "Source-backed test monetary opening", Guid.NewGuid());
        var openingResult = await fx.CreateOpeningAsync(openingCommand, user); Assert.True(openingResult.Succeeded, openingResult.Error);
        Assert.Equal(openingResult, await fx.CreateOpeningAsync(openingCommand, user)); Assert.Empty(await db.OpenItems.ToArrayAsync());
        var journal = await db.JournalEntries.SingleAsync(x => x.Id == openingResult.JournalId);
        Assert.False((await Service(db).AddLineAsync(new(journal.Id, seed.Core.ExpenseAccount.Id, null, null, null, seed.Core.Currency.Id, 1, 0, 1, null), user)).Succeeded);
        await FxPostAsync(db, journal.Id, seed.Core.User);
        var opening = await db.ForeignCurrencyOpenings.SingleAsync(x => x.Id == openingResult.Id); var item = await db.OpenItems.SingleAsync(x => x.Id == opening.OpenItemId);
        Assert.Equal(100, item.OriginalAmount); Assert.Equal(1600000, await FxControlAsync(db, opening.ControlAccountId, side, new(2026,7,10)));
        var previewCommand = new PreviewFxValuationCommand(seed.Core.Branch.Id, seed.Foreign.Id, new(2026,7,11), seed.ClosingRate.Id, Guid.NewGuid());
        var preview = await fx.PreviewAsync(previewCommand, user); Assert.True(preview.Succeeded, preview.Error); Assert.Equal(preview, await fx.PreviewAsync(previewCommand, user));
        var view = (await fx.GetAsync(preview.Id!.Value, user))!; Assert.Equal((100m,1600000m,1650000m,50000m),
            (view.Lines[0].ForeignOutstanding,view.Lines[0].BaseCarrying,view.Lines[0].TranslatedBase,view.Lines[0].BaseDelta));
        var generated = await fx.GenerateJournalAsync(new(view.Header.Id, view.Header.Version, Guid.NewGuid()), user); Assert.True(generated.Succeeded, generated.Error);
        await FxPostAsync(db, generated.JournalId!.Value, seed.Core.User);
        Assert.Equal(1650000, await FxControlAsync(db, opening.ControlAccountId, side, new(2026,7,11)));
        var payments = DomainIntegrationEventAssertions.Atomic<IPaymentService>(db, FxPayments(db));
        var created = await payments.CreateAsync(new(side == "AR" ? PaymentDirections.Inbound : PaymentDirections.Outbound,
            seed.Core.Branch.Id, seed.Core.Partner.Id, seed.Foreign.Id, seed.Method.Id, seed.ForeignCash.Id, null, new(2026,7,12), new(2026,7,12),
            40, 17000, "FX partial settlement", null, "fx-test-cash:"+Guid.NewGuid().ToString("N")), user); Assert.True(created.Succeeded, string.Join(";",created.Errors!));
        var payment = await db.Payments.SingleAsync(x => x.Id == created.Id);
        Assert.True((await payments.AddAllocationAsync(new(payment.Id, item.Id, 40, 0, 0, 0, 17000, null, BaseVersion:payment.Version), user)).Succeeded);
        Assert.True((await payments.SubmitAsync(payment.Id, payment.Version, user)).Succeeded); Assert.True((await payments.ApproveAsync(payment.Id, payment.Version, user)).Succeeded);
        var posted = await payments.PostAsync(payment.Id, payment.Version, user); Assert.True(posted.Succeeded, string.Join(";",posted.Errors!));
        Assert.Equal(side=="AR"?20000m:-20000m,(await db.PaymentAllocations.SingleAsync(x=>x.PaymentId==payment.Id)).RealizedFxGainLoss);
        Assert.Equal(40, item.SettledAmount); Assert.Equal(660000, (await db.OpenItemSettlementEvents.SingleAsync(x => x.SourceType == "Payment" && x.SourceId == payment.Id)).BaseAmount);
        Assert.Equal(990000, await FxControlAsync(db, opening.ControlAccountId, side, new(2026,7,12)));
        var realized = await db.JournalEntries.SingleAsync(x => x.IdempotencyKey == "payment-fx:"+payment.Id.ToString("N"));
        Assert.Equal(20000, realized.TotalDebit); Assert.Equal(20000, realized.TotalCredit);
        view = (await fx.GetAsync(preview.Id.Value, user))!;
        Assert.False((await fx.ReverseAsync(new(view.Header.Id, view.Header.Version, new(2026,7,13), "Blocked by active cash settlement", Guid.NewGuid()), user)).Succeeded);
        db.ChangeTracker.Clear(); payment = await db.Payments.SingleAsync(x => x.Id == created.Id);
        var reversed = await payments.ReverseAsync(new(payment.Id, payment.Version, new(2026,7,13), "Restore original monetary exposure"), user);
        Assert.True(reversed.Succeeded, string.Join(";",reversed.Errors!));
        Assert.Equal(1650000, await FxControlAsync(db, opening.ControlAccountId, side, new(2026,7,13)));
        Assert.Equal(0, await db.OpenItemSettlementEvents.Where(x => x.OpenItemId == opening.OpenItemId).SumAsync(x => x.BaseAmount));
        view = (await fx.GetAsync(preview.Id.Value, user))!;
        var reverseCommand = new ReverseFxValuationCommand(view.Header.Id, view.Header.Version, new(2026,7,14), "Reverse after cash corrections", Guid.NewGuid());
        var corrected = await fx.ReverseAsync(reverseCommand, user); Assert.True(corrected.Succeeded, corrected.Error); Assert.Equal(corrected, await fx.ReverseAsync(reverseCommand, user));
        Assert.Equal(1600000, await FxControlAsync(db, opening.ControlAccountId, side, new(2026,7,14)));
        opening = await db.ForeignCurrencyOpenings.SingleAsync(x => x.Id == openingResult.Id);
        var closed = await fx.ReverseOpeningAsync(new(opening.Id, opening.Version, new(2026,7,15), "Close restored test source through dated correction", Guid.NewGuid()), user);
        Assert.True(closed.Succeeded, closed.Error);
        Assert.Equal(0, await FxControlAsync(db, opening.ControlAccountId, side, new(2026,7,15)));
        Assert.Equal(1650000, await FxControlAsync(db, opening.ControlAccountId, side, new(2026,7,11)));
        var all = await db.JournalEntries.ToArrayAsync(); Assert.Equal(8, all.Length); Assert.All(all, x => Assert.Equal(x.TotalDebit,x.TotalCredit));
        var ids = all.Select(x=>x.Id).ToArray();
        var final = await db.JournalEntryLines.Where(x=>ids.Contains(x.JournalEntryId)).GroupBy(x=>x.FinanceAccountId).Select(x=>x.Sum(l=>l.BaseDebitAmount-l.BaseCreditAmount)).ToArrayAsync();
        Assert.All(final,x=>Assert.Equal(0,x));
        Assert.Equal(OpenItemStatuses.Settled,(await db.OpenItems.SingleAsync()).Status);
        var reconciliation = new FinanceControlReconciliationService(db,new AllowAllPermissionChecker());
        foreach(var pair in new[] { (new DateOnly(2026,7,10),1600000m), (new DateOnly(2026,7,11),1650000m),
            (new DateOnly(2026,7,12),990000m), (new DateOnly(2026,7,13),1650000m), (new DateOnly(2026,7,14),1600000m), (new DateOnly(2026,7,15),0m) })
        {
            var report=await reconciliation.ReadAsync(pair.Item1,user,seed.Core.Branch.Id);
            Assert.True(report.Reconciled);var control=report.Rows.Single(x=>x.Balance.Side==side);
            Assert.Equal(pair.Item2,control.Balance.SubledgerAmount);Assert.Equal(pair.Item2,control.Balance.LedgerAmount);
            var source=Assert.Single(report.Sources);Assert.Equal("IDR",source.Currency);Assert.Equal("USD",source.ForeignCurrency);
            Assert.Equal(pair.Item2,source.Outstanding);Assert.Equal("SourceMatches",source.Status);
        }
        var reports=new SOPDB.Reporting.FinancialReports(db,new AllowAllPermissionChecker());
        var historical=await reports.RunAsync(new("fx-valuations",new(2026,7,1),new(2026,7,11),seed.Core.Branch.Id),user);
        var snapshot=Assert.Single(historical.Rows);Assert.Equal(50000m,snapshot["Effective adjustment"]);Assert.Equal(100m,snapshot["Foreign outstanding"]);
        Assert.Equal(1600000m,snapshot["Carrying before"]);Assert.Equal(1650000m,snapshot["Translated base"]);
        var correctedRegister=await reports.RunAsync(new("fx-valuations",new(2026,7,1),new(2026,7,14),seed.Core.Branch.Id),user);
        Assert.Equal(0m,Assert.Single(correctedRegister.Rows)["Effective adjustment"]);
    }

    private static async Task FxPostAsync(ApplicationDbContext db, Guid id, ApplicationUser actor)
    {
        var service = DomainIntegrationEventAssertions.Atomic<IGeneralJournalService>(db,Service(db)); var user=Principal(actor);
        var journal=await db.JournalEntries.SingleAsync(x=>x.Id==id);
        var submitted=await service.SubmitAsync(id,journal.Version,user); Assert.True(submitted.Succeeded,string.Join(";",submitted.Errors!));
        var approved=await service.ApproveAsync(id,journal.Version,user); Assert.True(approved.Succeeded,string.Join(";",approved.Errors!));
        var posted=await service.PostAsync(id,journal.Version,user); Assert.True(posted.Succeeded,string.Join(";",posted.Errors!));
    }
    private static async Task<decimal> FxControlAsync(ApplicationDbContext db,Guid account,string side,DateOnly asOf) =>
        (await (from l in db.JournalEntryLines join j in db.JournalEntries on l.JournalEntryId equals j.Id where l.FinanceAccountId==account &&
            j.PostingDate<=asOf && (j.Status==JournalEntryStatuses.Posted||j.Status==JournalEntryStatuses.Reversed) select (decimal?)(l.BaseDebitAmount-l.BaseCreditAmount)).SumAsync()??0)*(side=="AR"?1:-1);
    private static FxValuationService Fx(ApplicationDbContext db)=>new(db,new AllowAllPermissionChecker(),new TransactionNumberService(db),new AuditService(db));
    private static PaymentService FxPayments(ApplicationDbContext db)=>new(db,new AllowAllPermissionChecker(),new MasterCodeService(db),new TransactionNumberService(db),new AuditService(db));

    private static async Task<FxSeedState> FxSeedAsync(ApplicationDbContext db,bool configure=true)
    {
        var core=await BudgetSeedAsync(db); core.Partner.PartnerType="Both";
        var usd=new Currency {Code="CUR-USD",CurrencyCode="USD",IsoCode="USD",IsoNumericCode="840",Name="US Dollar",Symbol="$",CreatedBy=core.User.Id,UpdatedBy=core.User.Id};
        var equity=new FinanceAccountType {Code="EQT",Name="Equity",SystemType=FinanceAccountSystemTypes.Equity,NormalBalance="Credit",CreatedBy=core.User.Id,UpdatedBy=core.User.Id};
        var liability=new FinanceAccountType {Code="LIA",Name="Liabilities",SystemType=FinanceAccountSystemTypes.Liability,NormalBalance="Credit",CreatedBy=core.User.Id,UpdatedBy=core.User.Id};
        var eqSubtype=new FinanceAccountSubtype {Code="FX-EQUITY",Name="FX opening equity",AccountTypeId=equity.Id,SystemBehaviorKey="FX_OPENING_EQUITY",CreatedBy=core.User.Id,UpdatedBy=core.User.Id};
        var apSubtype=new FinanceAccountSubtype {Code="FX-AP",Name="Payables",AccountTypeId=liability.Id,SystemBehaviorKey="AP",CreatedBy=core.User.Id,UpdatedBy=core.User.Id};
        var asset=await db.FinanceAccountTypes.SingleAsync(x=>x.Id==core.CashAccount.AccountTypeId);
        var arSubtype=new FinanceAccountSubtype {Code="FX-AR",Name="Receivables",AccountTypeId=asset.Id,SystemBehaviorKey="AR",CreatedBy=core.User.Id,UpdatedBy=core.User.Id};
        var cashSubtype=await db.FinanceAccountSubtypes.SingleAsync(x=>x.Id==core.CashAccount.AccountSubtypeId);
        var eq=Account("FX-OPEN","3990","Monetary opening equity",equity,eqSubtype,core.Currency.Id,core.User.Id);
        var ar=Account("FX-AR","1200","Receivables",asset,arSubtype,core.Currency.Id,core.User.Id);ar.IsControlAccount=true;ar.AllowManualJournal=false;ar.SystemAccountKey="AR";
        var ap=Account("FX-AP","2100","Payables",liability,apSubtype,core.Currency.Id,core.User.Id);ap.IsControlAccount=true;ap.AllowManualJournal=false;ap.SystemAccountKey="AP";
        var cash=Account("FX-CASH","1101","Foreign cash",asset,cashSubtype,usd.Id,core.User.Id);
        var method=new PaymentMethod {Code="FX-BANK",Name="Foreign bank transfer",MethodType=PaymentMethodTypes.BankTransfer,RequiresBankAccount=true,CreatedBy=core.User.Id,UpdatedBy=core.User.Id};
        var initial=new ExchangeRate {CurrencyId=usd.Id,BaseCurrencyId=core.Currency.Id,RateDate=new(2026,7,10),Rate=16000,CreatedBy=core.User.Id,CurrentKey=usd.Id+":2026-07-10"};
        var closing=new ExchangeRate {CurrencyId=usd.Id,BaseCurrencyId=core.Currency.Id,RateDate=new(2026,7,11),Rate=16500,CreatedBy=core.User.Id,CurrentKey=usd.Id+":2026-07-11"};
        db.AddRange(usd,equity,liability,eqSubtype,arSubtype,apSubtype,eq,ar,ap,cash,method,initial,closing);
        foreach(var pair in new[]{("AR",ar.Id),("AP",ap.Id),("CASH",cash.Id),("ADJUSTMENT",core.ExpenseAccount.Id)})db.OperationalAccountMappings.Add(new(){Role=pair.Item1,FinanceAccountId=pair.Item2});
        await db.SaveChangesAsync();
        if(configure){var configured=await Fx(db).ConfigureAsync(new(core.Branch.Id,0,core.RevenueAccount.Id,core.ExpenseAccount.Id,eq.Id,Guid.NewGuid()),Principal(core.User));Assert.True(configured.Succeeded,configured.Error);}
        return new(core,usd,cash,method,initial,closing);
    }
    private sealed record FxSeedState(SeedState Core,Currency Foreign,FinanceAccount ForeignCash,PaymentMethod Method,ExchangeRate InitialRate,ExchangeRate ClosingRate);
}
