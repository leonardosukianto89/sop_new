using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SOP.Services;
using SOPAPPLICATION.Finance;
using SOPDB.Finance;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities.MasterData;

namespace SOP.Pages.Finance;

public sealed class FxValuationsModel(IFxValuationService fx, ApplicationDbContext db, IPermissionChecker permissions) : PageModel
{
    [BindProperty(SupportsGet=true)] public Guid? Id { get; set; }
    [BindProperty(SupportsGet=true)] public Guid? OpeningId { get; set; }
    [BindProperty(SupportsGet=true)] public bool CreateOpening { get; set; }
    [BindProperty(SupportsGet=true)] public Guid? ReplaceOpeningId { get; set; }
    [BindProperty(SupportsGet=true)] public bool Preview { get; set; }
    [BindProperty(SupportsGet=true)] public bool Configure { get; set; }
    [BindProperty(SupportsGet=true)] public Guid BranchId { get; set; }
    [BindProperty] public Guid CurrencyId { get; set; }
    [BindProperty] public Guid RateId { get; set; }
    [BindProperty] public Guid BusinessPartnerId { get; set; }
    [BindProperty] public DateOnly Date { get; set; }
    [BindProperty] public DateOnly DueDate { get; set; }
    [BindProperty] public decimal Amount { get; set; } = 100;
    [BindProperty] public string? Description { get; set; }
    [BindProperty] public string? Side { get; set; } = "AR";
    [BindProperty] public Guid GainAccountId { get; set; }
    [BindProperty] public Guid LossAccountId { get; set; }
    [BindProperty] public Guid EquityAccountId { get; set; }
    [BindProperty] public long BaseVersion { get; set; }
    [BindProperty] public Guid RequestId { get; set; } = Guid.NewGuid();
    [BindProperty] public DateOnly ReversalDate { get; set; }
    [BindProperty] public string? Reason { get; set; }
    public FxValuationView? Document { get; private set; }
    public ForeignCurrencyOpeningView? Opening { get; private set; }
    public FxFinanceConfigurationView? Configuration { get; private set; }
    public IReadOnlyList<FxValuationSummary> Items { get; private set; } = [];
    public IReadOnlyList<ForeignCurrencyOpeningView> Openings { get; private set; } = [];
    public IReadOnlyList<Option> Branches { get; private set; } = [];
    public IReadOnlyList<Option> Partners { get; private set; } = [];
    public IReadOnlyList<AccountOption> Accounts { get; private set; } = [];
    public IReadOnlyList<RateOption> Rates { get; private set; } = [];
    public bool CanConfigure { get; private set; }
    public Guid? ReplacementForeignCurrencyId { get; private set; }
    public bool CanGenerate { get; private set; }
    public bool CanReverse { get; private set; }
    public DateOnly Today { get; private set; }
    public string Text(string id,string en) => CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "id" ? id : en;
    public string Label(string value) => value switch
    {
        "Preview"=>Text("Pratinjau","Preview"),"PendingApproval"=>Text("Menunggu persetujuan","Pending approval"),
        "Approved"=>Text("Disetujui","Approved"),"Posted"=>Text("Diposting","Posted"),"Reversed"=>Text("Direversal","Reversed"),
        "Cancelled"=>Text("Dibatalkan","Cancelled"),_=>value
    };
    public async Task<IActionResult> OnGetAsync(CancellationToken token)
    {
        try
        {
            await LoadAsync(token);
            if (Id.HasValue && Document is null || OpeningId.HasValue && Opening is null) return NotFound();
            if ((CreateOpening || Configure) && !CanConfigure || Preview && !CanGenerate) return Forbid();
            var example = Openings.Where(x=>x.BranchId==BranchId).OrderByDescending(x=>x.Date).FirstOrDefault();
            var preferredRates = Rates.Where(x=>example is null || x.Currency==example.Currency).ToArray();
            var defaultRate = (CreateOpening && example is not null ? preferredRates.FirstOrDefault(x=>x.Date==example.Date) : null)
                ?? preferredRates.FirstOrDefault() ?? Rates.FirstOrDefault();
            if (Date == default) Date = defaultRate?.Date ?? Today;
            if (RateId == Guid.Empty && (defaultRate?.Date==Date ? defaultRate : Rates.FirstOrDefault(x=>x.Date==Date)) is {} rate) {RateId=rate.Id;CurrencyId=rate.CurrencyId;}
            if (DueDate == default) DueDate = Date.AddDays(30);
            if (CreateOpening && ReplaceOpeningId is { } sourceId)
            {
                var source = await fx.GetOpeningAsync(sourceId, User, token);
                if (source is null || !source.ReversalJournalId.HasValue || source.BranchId != BranchId)
                    return NotFound();

                BusinessPartnerId = source.BusinessPartnerId;
                Side = source.Side;
                Date = Today;
                DueDate = source.DueDate >= Date ? source.DueDate : Date;
                if (source.Currency != source.BaseCurrency)
                    ReplacementForeignCurrencyId = source.CurrencyId;
                var replacementRate = Rates.FirstOrDefault(x =>
                    x.CurrencyId == ReplacementForeignCurrencyId && x.Date == Date);
                CurrencyId = ReplacementForeignCurrencyId ?? Guid.Empty;
                RateId = replacementRate?.Id ?? Guid.Empty;
            }
            if (ReversalDate == default) ReversalDate = Today;
            if (Configure && Configuration is {} config) { GainAccountId=config.GainAccountId;LossAccountId=config.LossAccountId;EquityAccountId=config.OpeningEquityAccountId;BaseVersion=config.Version; }
            return Page();
        }
        catch(UnauthorizedAccessException) {return Forbid();}
        catch(InvalidOperationException error) { ModelState.AddModelError("",error.Message); return Page(); }
    }
    public Task<IActionResult> OnPostConfigureAsync(CancellationToken token) => ExecuteAsync(
        ()=>fx.ConfigureAsync(new(BranchId,BaseVersion,GainAccountId,LossAccountId,EquityAccountId,RequestId),User,token),"configure",token);
    public Task<IActionResult> OnPostOpeningAsync(CancellationToken token) => ExecuteAsync(
        ()=>fx.CreateOpeningAsync(new(BranchId,BusinessPartnerId,Side??"",CurrencyId,Date,DueDate,Amount,RateId,Description??"",RequestId),User,token),"opening",token);
    public Task<IActionResult> OnPostPreviewAsync(CancellationToken token) => ExecuteAsync(
        ()=>fx.PreviewAsync(new(BranchId,CurrencyId,Date,RateId,RequestId),User,token),"preview",token);
    public Task<IActionResult> OnPostGenerateAsync(CancellationToken token) => ExecuteAsync(
        ()=>fx.GenerateJournalAsync(new(Id??Guid.Empty,BaseVersion,RequestId),User,token),"generate",token);
    public Task<IActionResult> OnPostReverseAsync(CancellationToken token) => ExecuteAsync(
        ()=>fx.ReverseAsync(new(Id??Guid.Empty,BaseVersion,ReversalDate,Reason??"",RequestId),User,token),"reverse",token);
    public Task<IActionResult> OnPostReverseOpeningAsync(CancellationToken token) => ExecuteAsync(
        ()=>fx.ReverseOpeningAsync(new(OpeningId??Guid.Empty,BaseVersion,ReversalDate,Reason??"",RequestId),User,token),"reverse-opening",token);
    private async Task<IActionResult> ExecuteAsync(Func<Task<FxValuationResult>> operation,string mode,CancellationToken token)
    {
        CreateOpening=mode=="opening";Preview=mode=="preview";Configure=mode=="configure";
        try
        {
            if(!ModelState.IsValid) {await LoadAsync(token);return Page();}
            var result=await operation();
            if(!result.Succeeded) {ModelState.AddModelError("",SOP.Localization.UiText.Message(result.Error??"Review the monetary source before continuing."));await LoadAsync(token);return Page();}
            if (mode is "opening" or "generate")
                return await this.ToTransactionAsync<SOPMODEL.Entities.Finance.JournalEntry>(
                    db, result.JournalId, "/GeneralJournals/Overview", "/Finance/FxValuations");
            if (mode == "preview")
                return await this.ToTransactionAsync<SOPMODEL.Entities.Finance.FxValuationRun>(
                    db, result.Id, "/Finance/FxValuations", "/Finance/FxValuations");
            if(mode=="configure") return RedirectToPage(new{branchId=BranchId});
            return mode=="reverse-opening"?RedirectToPage(new{openingId=OpeningId}):RedirectToPage(new{id=result.Id});
        }
        catch(UnauthorizedAccessException) {return Forbid();}
    }
    private async Task LoadAsync(CancellationToken token)
    {
        Items=await fx.ListAsync(User,token);Openings=await fx.ListOpeningsAsync(User,token);
        Document=Id.HasValue?await fx.GetAsync(Id.Value,User,token):null;
        Opening=OpeningId.HasValue?await fx.GetOpeningAsync(OpeningId.Value,User,token):null;
        using var entry = Preview || CreateOpening ? db.BeginTransactionEntry() : null;
        Branches=await db.Branches.AsNoTracking().Where(x=>x.IsActive).OrderBy(x=>x.Code).Select(x=>new Option(x.Id,x.Code+" · "+x.Name)).ToArrayAsync(token);
        if (BranchId == Guid.Empty)
            BranchId = Document?.Header.BranchId ?? Opening?.BranchId ??
                (entry is null ? Branches.FirstOrDefault()?.Id : (await db.ReadTransactionDefaultsAsync(User, token))?.BranchId) ?? Guid.Empty;
        Today=BranchId==Guid.Empty?await BusinessDateClock.CompanyTodayAsync(db,token):await BusinessDateClock.TodayAsync(db,BranchId,token);
        CanGenerate=await permissions.HasPermissionAsync(User,PermissionResources.GeneralJournal,PermissionActions.Create);
        CanReverse=await permissions.HasPermissionAsync(User,PermissionResources.GeneralJournal,PermissionActions.Reverse);
        CanConfigure=CanGenerate&&await permissions.HasPermissionAsync(User,PermissionResources.Setting,PermissionActions.Edit);
        if(CanConfigure&&await db.FieldDefinitions.AnyAsync(x=>x.Resource==PermissionResources.GeneralJournal,token))
            CanConfigure=FxValuationService.RequiredFieldKeys.All((await new FieldAccessService(db).GetPolicyAsync(User,PermissionResources.GeneralJournal,cancellationToken:token)).CanEdit);
        if(BranchId==Guid.Empty)return;
        Configuration=await fx.GetConfigurationAsync(BranchId,User,token);
        var currency=await(from b in db.Branches join c in db.Companies on b.CompanyId equals c.Id where b.Id==BranchId select c.BaseCurrencyId).SingleAsync(token);
        Rates=await(from r in db.ExchangeRates.AsNoTracking() join c in db.Currencies.AsNoTracking() on r.CurrencyId equals c.Id
            where r.BaseCurrencyId==currency&&r.CurrencyId!=currency&&r.IsCurrent&&r.RateDate<=Today&&c.IsActive&&!c.IsDeleted
            orderby r.RateDate descending,c.CurrencyCode select new RateOption(r.Id,r.CurrencyId,c.CurrencyCode,r.RateDate,r.Rate,r.VersionNo)).Take(500).ToArrayAsync(token);
        if(CreateOpening)Partners=await db.BusinessPartners.AsNoTracking().Where(x=>x.IsActive).OrderBy(x=>x.Code).Select(x=>new Option(x.Id,x.Code+" · "+x.Name)).Take(500).ToArrayAsync(token);
        if(Configure)Accounts=await(from a in db.FinanceAccounts.AsNoTracking() join t in db.FinanceAccountTypes.AsNoTracking() on a.AccountTypeId equals t.Id
            where a.Status==FinanceAccountStatuses.Active&&!a.IsDeleted&&a.IsPostable&&!a.IsControlAccount&&(!a.CurrencyId.HasValue||a.CurrencyId==currency)
            orderby a.AccountNumber select new AccountOption(a.Id,a.AccountNumber+" · "+a.Name,t.SystemType)).ToArrayAsync(token);
    }
    public sealed record Option(Guid Id,string Label);
    public sealed record AccountOption(Guid Id,string Label,string Type);
    public sealed record RateOption(Guid Id,Guid CurrencyId,string Currency,DateOnly Date,decimal Rate,int Revision);
}
