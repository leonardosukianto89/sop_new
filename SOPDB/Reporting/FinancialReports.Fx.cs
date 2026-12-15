using System.Data;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SOPDB.Finance;
using SOPDB.Security;
using SOPDB.Services;

namespace SOPDB.Reporting;

public sealed partial class FinancialReports
{
    private async Task<ReportTable> FxAsync(FinancialReportRequest request,ClaimsPrincipal user,bool export,CancellationToken token)
    {
        if(request.From==default||request.To==default||request.From>request.To||request.DepartmentId.HasValue)
            throw new InvalidOperationException("Choose a valid FX reporting date range and a complete branch; clear the department filter.");
        foreach(var resource in new[]{PermissionResources.Reporting,PermissionResources.GeneralJournal})
            if(!await permissions.HasPermissionAsync(user,resource,export?PermissionActions.Export:PermissionActions.View))throw new UnauthorizedAccessException();
        if(export&&!await permissions.HasPermissionAsync(user,PermissionResources.Payment,PermissionActions.Export))throw new UnauthorizedAccessException();
        await using var transaction=db.Database.IsRelational()&&db.Database.CurrentTransaction is null?await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead,token):null;
        var reader=new FxValuationService(db,permissions,new TransactionNumberService(db),new AuditService(db));
        await reader.AccessAsync(user,PermissionActions.View,false,token);
        if(export)
        {
            var required=new Dictionary<string,string[]>
            {
                [PermissionResources.GeneralJournal]=FxValuationService.RequiredFieldKeys.ToArray(),
                [PermissionResources.Payment]=["openItem.number","openItem.type","openItem.date","openItem.currency","openItem.amount","openItem.settled","openItem.outstanding"],
                [PermissionResources.Branch]=["code","name"],[PermissionResources.Currency]=["currencyCode"],
                [PermissionResources.BusinessPartner]=["code","name"],[PermissionResources.FinanceAccount]=["accountNumber","name"],
                [PermissionResources.ExchangeRate]=["currencyId","baseCurrencyId","rateDate","rate"]
            };
            foreach(var fields in required)
                if(await db.FieldDefinitions.AnyAsync(x=>x.Resource==fields.Key&&fields.Value.Contains(x.FieldKey)&&(!x.IsActive||!x.IsExportable),token))throw new UnauthorizedAccessException("A required FX source field cannot be exported.");
        }
        using var scope=new RecordCommandScope(db,PermissionResources.GeneralJournal,export?PermissionActions.Export:PermissionActions.View);
        var runs=await db.FxValuationRuns.AsNoTracking().Where(x=>x.ValuationDate>=request.From&&x.ValuationDate<=request.To&&(!request.BranchId.HasValue||x.BranchId==request.BranchId))
            .OrderBy(x=>x.ValuationDate).ThenBy(x=>x.Number).Take(501).ToArrayAsync(token);
        if(runs.Length>500)throw new InvalidOperationException("Narrow the FX report to at most 500 previews.");
        foreach(var branch in runs.Select(x=>x.BranchId).Distinct())await reader.CompleteScopeAsync(branch,token,export?PermissionActions.Export:PermissionActions.View);
        if(export)
        {
            using var paymentScope=new RecordCommandScope(db,PermissionResources.Payment,PermissionActions.Export);
            foreach(var branch in runs.Select(x=>x.BranchId).Distinct())
            {
                var visible=await db.OpenItems.Where(x=>x.BranchId==branch).Select(x=>x.Id).Take(10001).ToArrayAsync(token);
                if(visible.Length>10000||await db.OpenItems.IgnoreQueryFilters().AnyAsync(x=>x.BranchId==branch&&!visible.Contains(x.Id),token))throw new UnauthorizedAccessException();
            }
        }
        var ids=runs.Select(x=>x.Id).ToArray();
        var records=await(from line in db.FxValuationLines.AsNoTracking() join run in db.FxValuationRuns.AsNoTracking() on line.FxValuationRunId equals run.Id
            join branch in db.Branches.AsNoTracking() on run.BranchId equals branch.Id join currency in db.Currencies.AsNoTracking() on run.CurrencyId equals currency.Id
            join baseCurrency in db.Currencies.AsNoTracking() on run.BaseCurrencyId equals baseCurrency.Id join item in db.OpenItems.AsNoTracking() on line.OpenItemId equals item.Id
            join partner in db.BusinessPartners.AsNoTracking() on line.BusinessPartnerId equals partner.Id
            join journal in db.JournalEntries.AsNoTracking() on run.JournalEntryId equals journal.Id into journals from journal in journals.DefaultIfEmpty()
            where ids.Contains(run.Id)&&(!run.JournalEntryId.HasValue||journal!=null) orderby run.ValuationDate,run.Number,line.LineNumber
            select new {Run=run,Line=line,Branch=branch.Code,Currency=currency.CurrencyCode,BaseCurrency=baseCurrency.CurrencyCode,Source=item.SourceNumber,
                Partner=partner.Code+" · "+partner.Name,Status=journal==null?"Preview":journal.Status,Journal=journal==null?null:journal.Number}).Take(10001).ToArrayAsync(token);
        var allCount=await db.FxValuationLines.IgnoreQueryFilters().CountAsync(x=>ids.Contains(x.FxValuationRunId),token);
        if(records.Length>10000)throw new InvalidOperationException("Narrow the FX report to at most 10,000 monetary snapshots.");
        if(records.Length!=allCount)throw new UnauthorizedAccessException("FX report snapshots require complete source and journal access.");
        var rows=records.Select(x=>new Dictionary<string,object?>
        {
            ["Valuation"]=x.Run.Number,["Date"]=x.Run.ValuationDate,["Branch"]=x.Branch,["Currency"]=x.Currency,["Base currency"]=x.BaseCurrency,
            ["Closing rate"]=x.Run.ClosingRate,["Rate revision"]=x.Run.RateRevisionNo,["Document"]=x.Source,["Business partner"]=x.Partner,["Type"]=x.Line.Side,
            ["Foreign outstanding"]=x.Line.ForeignOutstanding,["Carrying before"]=x.Line.BaseCarryingBefore,["Translated base"]=x.Line.TranslatedBase,["FX adjustment"]=x.Line.BaseDelta,
            ["Effective adjustment"]=(x.Status is "Posted" or "Reversed")&&(!x.Run.ReversalDate.HasValue||x.Run.ReversalDate>request.To)?x.Line.BaseDelta:0m,
            ["Journal status"]=x.Status,["Journal"]=x.Journal,["Reversal Date"]=x.Run.ReversalDate,
            ["FxValuationId"]=x.Run.Id,["JournalId"]=x.Run.JournalEntryId,["OpenItemId"]=x.Line.OpenItemId
        }).ToArray();
        await new AuditService(db).WriteAsync(user,export?"EXPORT":"PREVIEW",PermissionResources.Reporting,null,"Dated FX valuation register",
            after:new{request.From,request.To,request.BranchId,Rows=rows.Length},cancellationToken:token);
        return new(["Valuation","Date","Branch","Currency","Base currency","Closing rate","Rate revision","Document","Business partner","Type","Foreign outstanding",
            "Carrying before","Translated base","FX adjustment","Effective adjustment","Journal status","Journal","Reversal Date"],rows);
    }
}
